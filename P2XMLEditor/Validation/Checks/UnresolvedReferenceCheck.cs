using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Ids that could not be resolved on load are registered as placeholder elements. The engine
/// would fail to resolve them, so every element that references a placeholder is reported,
/// one issue per (referrer, placeholder) pair.
/// </summary>
public sealed class UnresolvedReferenceCheck : VmCheck {
	public override string Name => "References: unresolved id (placeholder)";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		// Snapshot first: building the referrer index must not race enumeration of the dictionary.
		var placeholders = vm.ElementsById.Values.Where(e => e is IPlaceholder).ToList();
		foreach (var p in placeholders) {
			var kind = p.GetType().Name;
			var isScene = p is ScenePlaceholder;
			var isError = p is ParameterPlaceholder or GraphPlaceholder or StatePlaceholder or ActionLinePlaceholder;
			var seen = new HashSet<ulong>();
			foreach (var referrer in vm.GetReferrers(p.Id)) {
				if (ReferenceEquals(referrer, p) || !seen.Add(referrer.Id)) continue;
				var msg = $"References unresolved id {p.Id} ({kind}); the engine cannot resolve it.";
				if (isError) yield return Error(referrer, msg);
				else if (isScene) yield return Warning(referrer, msg + " Hierarchy refs to cut scenes are common.");
				else yield return Warning(referrer, msg);
			}
		}
	}
}
