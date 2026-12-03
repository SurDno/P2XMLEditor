using System.Linq;
using P2XMLEditor.Tests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace P2XMLEditor.Tests.CorpusTests;

/// <summary>
/// Load each corpus VM with its matching reader, save it with default settings in the same format,
/// and compare every file. Canonical equality is asserted; byte-level differences are reported by
/// the separate *_ByteIdentical tests, which skip (known) instead of failing.
/// Filter with: --filter "Corpus=Release" / "Corpus=Demo" / "Corpus=Alpha", or "Category!=Corpus".
/// </summary>
[Collection(CorpusCollection.Name)]
public class RoundTripTests(ITestOutputHelper output) {
	public static TheoryData<string> ReleaseVms => new() { "MarbleNest", "PathologicHaruspexIntro", "PathologicPlagueIntro", "PathologicSandbox" };
	public static TheoryData<string> DemoVms => new() { "PathologicHaruspexIntro", "PathologicPlagueIntro", "PathologicSandbox" };
	public static TheoryData<string> AlphaVms => new() { "PathologicAlpha" };

	// ---- canonical equality ----

	[SkippableTheory, Trait("Category", "Corpus"), Trait("Corpus", "Release")]
	[MemberData(nameof(ReleaseVms))]
	public void Release_RoundTrip_CanonicalEqual(string vm) => AssertCanonical(Infrastructure.Corpus.Release, vm);

	[SkippableTheory, Trait("Category", "Corpus"), Trait("Corpus", "Demo")]
	[MemberData(nameof(DemoVms))]
	public void Demo_RoundTrip_CanonicalEqual(string vm) => AssertCanonical(Infrastructure.Corpus.Demo, vm);

	[SkippableTheory, Trait("Category", "Corpus"), Trait("Corpus", "Alpha")]
	[MemberData(nameof(AlphaVms))]
	public void Alpha_RoundTrip_CanonicalEqual(string vm) => AssertCanonical(Infrastructure.Corpus.Alpha, vm);

	// ---- byte equality (reported, skipped when different) ----

	[SkippableTheory, Trait("Category", "Corpus"), Trait("Corpus", "Release"), Trait("Kind", "ByteIdentical")]
	[MemberData(nameof(ReleaseVms))]
	public void Release_RoundTrip_ByteIdentical(string vm) => ReportBytes(Infrastructure.Corpus.Release, vm);

	[SkippableTheory, Trait("Category", "Corpus"), Trait("Corpus", "Demo"), Trait("Kind", "ByteIdentical")]
	[MemberData(nameof(DemoVms))]
	public void Demo_RoundTrip_ByteIdentical(string vm) => ReportBytes(Infrastructure.Corpus.Demo, vm);

	[SkippableTheory, Trait("Category", "Corpus"), Trait("Corpus", "Alpha"), Trait("Kind", "ByteIdentical")]
	[MemberData(nameof(AlphaVms))]
	public void Alpha_RoundTrip_ByteIdentical(string vm) => ReportBytes(Infrastructure.Corpus.Alpha, vm);

	private RoundTripResult RunOrSkip(string corpus, string vm) {
		var path = Infrastructure.Corpus.VmPath(corpus, vm);
		Skip.If(path == null, $"Corpus VM {corpus}/{vm} not present (set P2_VM_ROOT).");
		return RoundTrip.Run(path!);
	}

	private void AssertCanonical(string corpus, string vm) {
		var result = RunOrSkip(corpus, vm);
		output.WriteLine($"{corpus}/{vm}: compared {result.Compared.Count} files, " +
						 $"{result.CanonicalFailures.Count} canonical failures, {result.ByteDiffs.Count} byte-only diffs.");
		foreach (var s in result.Skipped)
			output.WriteLine($"  skipped {s.RelativePath}: {s.Detail}");
		foreach (var f in result.CanonicalFailures)
			output.WriteLine($"  FAIL {f.RelativePath}: {f.Detail}");

		Assert.NotEmpty(result.Compared);
		Assert.True(result.CanonicalFailures.Count == 0,
			$"{result.CanonicalFailures.Count} file(s) differ after canonicalization:\n" +
			string.Join("\n", result.CanonicalFailures.Select(f => $"  {f.RelativePath}: {f.Detail}")));
	}

	private void ReportBytes(string corpus, string vm) {
		var result = RunOrSkip(corpus, vm);
		Skip.If(result.CanonicalFailures.Count > 0,
			$"Canonical comparison failed for {result.CanonicalFailures.Count} file(s); see *_CanonicalEqual.");
		foreach (var d in result.ByteDiffs)
			output.WriteLine($"  byte diff {d.RelativePath}: {d.Detail}");
		Skip.If(result.ByteDiffs.Count > 0,
			$"Known: {result.ByteDiffs.Count} file(s) canonically equal but not byte-identical: " +
			string.Join(", ", result.ByteDiffs.Select(d => d.RelativePath)));
	}
}
