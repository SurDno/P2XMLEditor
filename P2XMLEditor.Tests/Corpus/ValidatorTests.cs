using System.Linq;
using P2XMLEditor.Validation;
using Xunit;
using Xunit.Abstractions;

namespace P2XMLEditor.Tests.CorpusTests;

[Collection(CorpusCollection.Name)]
public class ValidatorTests(ITestOutputHelper output) {
	[SkippableFact, Trait("Category", "Corpus"), Trait("Corpus", "Release")]
	public void Release_Sandbox_HasNoValidationErrors() {
		var path = Infrastructure.Corpus.VmPath(Infrastructure.Corpus.Release, "PathologicSandbox");
		Skip.If(path == null, "Release/PathologicSandbox not present (set P2_VM_ROOT).");

		var vm = Infrastructure.Corpus.Load(path!);
		Assert.NotEmpty(VmValidator.AllChecks());

		var issues = VmValidator.RunAll(vm);
		foreach (var group in issues.GroupBy(i => (i.Check, i.Severity)).OrderBy(g => g.Key.Check))
			output.WriteLine($"{group.Key.Severity,-7} {group.Key.Check}: {group.Count()}");

		// RunAll turns an exception inside a check into an Error issue with this message prefix.
		var crashed = issues.Where(i => i.Message.StartsWith("Check crashed:")).ToList();
		Assert.True(crashed.Count == 0,
			"Checks threw:\n" + string.Join("\n", crashed.Select(i => $"  {i.Check}: {i.Message}")));

		var errors = issues.Where(i => i.Severity == IssueSeverity.Error).ToList();
		Assert.True(errors.Count == 0,
			$"{errors.Count} Error issue(s):\n" + string.Join("\n", errors.Take(50).Select(i =>
				$"  [{i.Check}] {(i.Element != null ? i.Element.Id + ": " : "")}{i.Message}")));
	}
}
