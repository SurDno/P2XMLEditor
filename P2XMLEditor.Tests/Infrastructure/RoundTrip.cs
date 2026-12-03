using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.Data;

namespace P2XMLEditor.Tests.Infrastructure;

public sealed record FileDiff(string RelativePath, string Detail);

public sealed class RoundTripResult {
	public List<string> Compared { get; } = [];
	/// <summary>Files that differ after canonicalization, are missing from the output, or are extra.</summary>
	public List<FileDiff> CanonicalFailures { get; } = [];
	/// <summary>Files equal after canonicalization whose (decompressed) bytes still differ.</summary>
	public List<FileDiff> ByteDiffs { get; } = [];
	/// <summary>Files not compared on purpose, with the reason.</summary>
	public List<FileDiff> Skipped { get; } = [];
}

/// <summary>
/// Loads a corpus VM, saves it with default <see cref="WriterSettings"/> in its own format to a temp
/// directory, and compares every original file with its counterpart. Results are cached per VM so
/// the canonical and byte tests share one load and one save.
/// </summary>
public static class RoundTrip {
	private static readonly ConcurrentDictionary<string, Lazy<RoundTripResult>> Cache = new();

	// Not written by SaveVirtualMachine: the app writes Version.xml separately through
	// VersionXmlGenerator, which emits its own ProjectVersion and tag order.
	private static readonly Dictionary<string, string> KnownSkips = new(StringComparer.OrdinalIgnoreCase) {
		{ "Version.xml", "written by VersionXmlGenerator, not by SaveVirtualMachine" },
	};

	public static RoundTripResult Run(string vmPath) =>
		Cache.GetOrAdd(Path.GetFullPath(vmPath), p => new Lazy<RoundTripResult>(() => Execute(p))).Value;

	private static RoundTripResult Execute(string vmPath) {
		var vm = Corpus.Load(vmPath);
		var outDir = Corpus.NewTempDir(new DirectoryInfo(vmPath).Name);
		try {
			Save(vm, outDir);
			return Compare(vmPath, outDir);
		} finally {
			if (Environment.GetEnvironmentVariable("P2_KEEP_OUTPUT") == null) {
				try { Directory.Delete(outDir, true); } catch { /* best effort */ }
			}
		}
	}

	public static void Save(VirtualMachine vm, string outDir) {
		var format = vm.Type switch {
			GameType.Demo => WriterFormat.Demo,
			GameType.Alpha => WriterFormat.Alpha,
			_ => WriterFormat.Release
		};
		var settings = new WriterSettings {
			Format = format,
			VmMetadata = vm.VmMetadata != null ? vm.VmMetadata with { OutputPath = outDir } : null
		};
		VirtualMachineWriterBase writer = format switch {
			WriterFormat.Demo => new DemoVirtualMachineWriter(outDir, vm),
			WriterFormat.Alpha => new AlphaVirtualMachineWriter(outDir, vm),
			_ => new ReleaseVirtualMachineWriter(outDir, vm)
		};
		writer.SaveVirtualMachine(settings);
	}

	private static bool IsVmFile(string path) =>
		path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
		path.EndsWith(".xml.gz", StringComparison.OrdinalIgnoreCase) ||
		path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);

	private static Dictionary<string, string> Index(string root) =>
		Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
			.Where(IsVmFile)
			.ToDictionary(f => Path.GetRelativePath(root, f).Replace('\\', '/'), f => f, StringComparer.Ordinal);

	public static RoundTripResult Compare(string originalDir, string outputDir) {
		var result = new RoundTripResult();
		var originals = Index(originalDir);
		var outputs = Index(outputDir);

		foreach (var (rel, origPath) in originals.OrderBy(k => k.Key, StringComparer.Ordinal)) {
			if (KnownSkips.TryGetValue(Path.GetFileName(rel), out var reason)) {
				result.Skipped.Add(new FileDiff(rel, reason));
				continue;
			}
			if (!outputs.TryGetValue(rel, out var outPath)) {
				result.CanonicalFailures.Add(new FileDiff(rel, "missing from output"));
				continue;
			}
			result.Compared.Add(rel);

			string? diff;
			try {
				diff = rel.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
					? XmlCanon.FirstTextDifference(origPath, outPath)
					: XmlCanon.FirstDifference(XmlCanon.LoadRoot(origPath), XmlCanon.LoadRoot(outPath));
			} catch (Exception ex) {
				diff = $"comparison threw: {ex.GetType().Name}: {ex.Message}";
			}

			if (diff != null) {
				result.CanonicalFailures.Add(new FileDiff(rel, diff));
				continue;
			}

			var a = XmlCanon.ReadContentBytes(origPath);
			var b = XmlCanon.ReadContentBytes(outPath);
			if (!a.AsSpan().SequenceEqual(b))
				result.ByteDiffs.Add(new FileDiff(rel, $"{a.Length} vs {b.Length} bytes, first difference at offset {FirstMismatch(a, b)}"));
		}

		foreach (var rel in outputs.Keys.Where(k => !originals.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal))
			result.CanonicalFailures.Add(new FileDiff(rel, "extra file in output (not in original)"));

		return result;
	}

	private static int FirstMismatch(byte[] a, byte[] b) {
		var n = Math.Min(a.Length, b.Length);
		for (var i = 0; i < n; i++)
			if (a[i] != b[i]) return i;
		return n;
	}
}
