using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using P2XMLEditor.Core;
using P2XMLEditor.Logging;

namespace P2XMLEditor.Validation;

/// <summary>Progress report for one step of <see cref="VmValidator.RunAll(VirtualMachine, IProgress{ValidationProgress}?, CancellationToken)"/>.</summary>
public readonly record struct ValidationProgress(int Index, int Total, string CheckName);

public static class VmValidator {
	public static IReadOnlyList<VmCheck> AllChecks() =>
		typeof(VmCheck).Assembly.GetTypes()
			.Where(t => typeof(VmCheck).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
			.Select(t => (VmCheck)Activator.CreateInstance(t)!)
			.OrderBy(c => c.Name, StringComparer.Ordinal)
			.ToList();

	/// <summary>Runs every check; a check that throws reports that as an error instead of aborting the run.</summary>
	public static List<ValidationIssue> RunAll(VirtualMachine vm) => RunAll(vm, null, CancellationToken.None);

	/// <summary>
	/// Runs every check, reporting progress before each one and honouring <paramref name="token"/>
	/// between checks (throws <see cref="OperationCanceledException"/>). Safe to call off the UI thread:
	/// checks only read the VM, and the VM's lazily built indexes are warmed first so no check
	/// builds one mid-run. Per-check durations go to the log at <see cref="LogLevel.Performance"/>.
	/// </summary>
	public static List<ValidationIssue> RunAll(VirtualMachine vm, IProgress<ValidationProgress>? progress, CancellationToken token) {
		// Checks the user switched off in the results window are skipped entirely.
		var disabled = SettingsManager.Settings.DisabledValidationChecks;
		var checks = disabled is { Count: > 0 }
			? (IReadOnlyList<VmCheck>)AllChecks().Where(c => !disabled.Contains(c.Name)).ToList()
			: AllChecks();
		var total = checks.Count;
		var issues = new List<ValidationIssue>();
		var overall = Stopwatch.StartNew();

		progress?.Report(new ValidationProgress(0, total, "Building indexes"));
		var sw = Stopwatch.StartNew();
		WarmCaches(vm);
		Logger.Log(LogLevel.Performance, $"Validation: index warm-up took {sw.ElapsedMilliseconds} ms");

		for (var i = 0; i < total; i++) {
			token.ThrowIfCancellationRequested();
			var check = checks[i];
			progress?.Report(new ValidationProgress(i + 1, total, check.Name));
			sw.Restart();
			var before = issues.Count;
			try {
				foreach (var issue in check.Run(vm)) {
					issues.Add(issue);
				}
			} catch (Exception ex) {
				Logger.Log(LogLevel.Error, $"Check '{check.Name}' failed: {ex}");
				issues.Add(new ValidationIssue(IssueSeverity.Error, check.Name, null, $"Check crashed: {ex.Message}"));
			}
			Logger.Log(LogLevel.Performance,
				$"Validation: '{check.Name}' took {sw.ElapsedMilliseconds} ms, {issues.Count - before} issue(s)");
		}
		Logger.Log(LogLevel.Performance, $"Validation: {total} checks took {overall.ElapsedMilliseconds} ms, {issues.Count} issue(s)");
		return issues;
	}

	/// <summary>
	/// Forces the VM's lazy indexes (reference map, standard param types, engine-template and message
	/// lookups) to build now, once, rather than inside whichever check touches them first.
	/// </summary>
	private static void WarmCaches(VirtualMachine vm) {
		try {
			vm.GetReferrers(0);
			_ = vm.StandartParamTypes;
			vm.GetByEngineTemplateId(string.Empty);
			vm.TryResolveMessage(string.Empty, out _);
		} catch (Exception ex) {
			// A check that needs a broken index will report its own crash; don't abort the run here.
			Logger.Log(LogLevel.Warning, $"Validation: index warm-up failed: {ex.Message}");
		}
	}
}
