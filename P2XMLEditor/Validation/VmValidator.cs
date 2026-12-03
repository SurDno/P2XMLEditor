using System;
using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.Logging;

namespace P2XMLEditor.Validation;

public static class VmValidator {
	public static IReadOnlyList<VmCheck> AllChecks() =>
		typeof(VmCheck).Assembly.GetTypes()
			.Where(t => typeof(VmCheck).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
			.Select(t => (VmCheck)Activator.CreateInstance(t)!)
			.OrderBy(c => c.Name, StringComparer.Ordinal)
			.ToList();

	/// <summary>Runs every check; a check that throws reports that as an error instead of aborting the run.</summary>
	public static List<ValidationIssue> RunAll(VirtualMachine vm) {
		var issues = new List<ValidationIssue>();
		foreach (var check in AllChecks()) {
			try {
				issues.AddRange(check.Run(vm));
			} catch (Exception ex) {
				Logger.Log(LogLevel.Error, $"Check '{check.Name}' failed: {ex}");
				issues.Add(new ValidationIssue(IssueSeverity.Error, check.Name, null, $"Check crashed: {ex.Message}"));
			}
		}
		return issues;
	}
}
