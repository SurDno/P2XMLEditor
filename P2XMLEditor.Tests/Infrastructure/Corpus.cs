using System;
using System.Collections.Concurrent;
using System.IO;
using P2XMLEditor.Core;
using P2XMLEditor.Parsing;

namespace P2XMLEditor.Tests.Infrastructure;

/// <summary>
/// Locates the VM corpora (VirtualMachines/{Release,P2Demo,Alpha}) and loads them once per test run.
/// The root is P2_VM_ROOT if set, else the first "VirtualMachines" folder found walking up from the
/// test binaries. Templates come from P2_TEMPLATES_PATH (a folder of *.xml.gz); without it an empty
/// folder is used, which the reader accepts (no template lookups resolve).
/// </summary>
public static class Corpus {
	public const string Release = "Release";
	public const string Demo = "P2Demo";
	public const string Alpha = "Alpha";

	private static readonly Lazy<string?> RootLazy = new(FindRoot);
	private static readonly Lazy<string> TemplatesLazy = new(FindTemplates);
	private static readonly ConcurrentDictionary<string, Lazy<VirtualMachine>> Loaded = new();

	public static string? Root => RootLazy.Value;

	public static string? VmPath(string corpus, string vm) {
		if (Root == null) return null;
		var path = Path.Combine(Root, corpus, vm);
		return Directory.Exists(path) ? path : null;
	}

	public static string TemplatesPath => TemplatesLazy.Value;

	/// <summary>Loads (once, shared between tests) the VM at <paramref name="vmPath"/>.</summary>
	public static VirtualMachine Load(string vmPath) =>
		Loaded.GetOrAdd(Path.GetFullPath(vmPath), p => new Lazy<VirtualMachine>(() => LoadFresh(p))).Value;

	/// <summary>A fresh, unshared load. The reader picks the demo/alpha executor from the folder layout.</summary>
	public static VirtualMachine LoadFresh(string vmPath) =>
		new VirtualMachineReader(vmPath, TemplatesPath, ParsingMode.XmlReader).LoadVirtualMachine();

	public static string NewTempDir(string tag) {
		var dir = Path.Combine(Path.GetTempPath(), "P2XMLEditor.Tests", tag + "_" + Guid.NewGuid().ToString("N")[..8]);
		Directory.CreateDirectory(dir);
		return dir;
	}

	private static string? FindRoot() {
		var env = Environment.GetEnvironmentVariable("P2_VM_ROOT");
		if (!string.IsNullOrEmpty(env) && Directory.Exists(env)) return env;

		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir != null) {
			var candidate = Path.Combine(dir.FullName, "VirtualMachines");
			if (Directory.Exists(candidate)) return candidate;
			dir = dir.Parent;
		}
		return null;
	}

	private static string FindTemplates() {
		var env = Environment.GetEnvironmentVariable("P2_TEMPLATES_PATH");
		if (!string.IsNullOrEmpty(env) && Directory.Exists(env)) return env;
		var empty = Path.Combine(Path.GetTempPath(), "P2XMLEditor.Tests", "EmptyTemplates");
		Directory.CreateDirectory(empty);
		return empty;
	}
}
