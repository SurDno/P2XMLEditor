using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Ids that could not be resolved on load are registered as placeholder elements. The engine
/// would fail to resolve them, so every element that references a placeholder is reported,
/// one issue per (referrer, placeholder) pair. When the dangling reference sits in a list on the
/// referrer (states, children, components, links...), a quick-fix removes those list entries.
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
				ValidationIssue issue;
				if (isError) issue = Error(referrer, msg);
				else if (isScene) issue = Warning(referrer, msg + " Hierarchy refs to cut scenes are common.");
				else issue = Warning(referrer, msg);
				if (ListEntries(referrer, p, remove: false) > 0) {
					var target = referrer;
					var placeholder = p;
					issue = issue with {
						FixLabel = $"Remove list entries pointing at unresolved id {p.Id}",
						Fix = _ => ListEntries(target, placeholder, remove: true)
					};
				}
				yield return issue;
			}
		}
	}

	/// <summary>
	/// Counts (and optionally removes) the entries of the referrer's public list properties that
	/// point at <paramref name="placeholder"/>, either directly or through a VmEither's Element.
	/// </summary>
	private static int ListEntries(VmElement referrer, VmElement placeholder, bool remove) {
		var count = 0;
		foreach (var prop in referrer.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)) {
			if (prop.GetIndexParameters().Length > 0 || !prop.CanRead) continue;
			if (!typeof(IList).IsAssignableFrom(prop.PropertyType)) continue;
			if (prop.GetValue(referrer) is not IList list || list.IsFixedSize || list.IsReadOnly) continue;
			for (var i = list.Count - 1; i >= 0; i--) {
				if (!PointsAt(list[i], placeholder)) continue;
				count++;
				if (remove) list.RemoveAt(i);
			}
		}
		return count;
	}

	private static bool PointsAt(object? item, VmElement placeholder) {
		if (item == null) return false;
		if (ReferenceEquals(item, placeholder)) return true;
		var element = item.GetType().GetProperty("Element", BindingFlags.Public | BindingFlags.Instance);
		return element != null && typeof(VmElement).IsAssignableFrom(element.PropertyType)
			&& ReferenceEquals(element.GetValue(item), placeholder);
	}
}
