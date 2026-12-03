using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Fields that store element ids as strings and that the engine resolves by type:
/// GameTimeContext (ReadReference&lt;IGameMode&gt; in VMLogicObject/VMQuest, and on events),
/// InheritanceInfo (List&lt;IBlueprint&gt; baseBlueprints in VMBlueprint), GameMode.PlayerRef
/// (a CommonVariable "context%variable" naming the player object) and GameObject.WorldPositionGuid
/// (an 'H'-separated HierarchyGuid path). Placeholders count as unresolved.
/// WorldPositionGuid segments are often engine-side scene ids absent from the VM (vanilla has many),
/// so for it only malformed text and segments resolving to a non-world-object type are reported.
/// </summary>
public sealed class StringIdReferenceCheck : VmCheck {
	public override string Name => "References: string-stored ids resolve to the right type";

	private const string EngineRootMarker = "18446744073709551615";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var element in vm.AllElements()) {
			if (element is not ParameterHolder holder || element is IPlaceholder) continue;
			foreach (var issue in CheckGameMode(vm, holder, holder.GameTimeContext))
				yield return issue;

			foreach (var entry in holder.InheritanceInfo ?? []) {
				var el = Resolve(vm, entry, out var parsed);
				if (!parsed)
					yield return Error(holder, $"InheritanceInfo entry '{entry}' is not a numeric element id.");
				else if (el == null)
					yield return Error(holder, $"InheritanceInfo entry '{entry}' does not resolve to any element (engine expects a Blueprint).");
				else if (el is Blueprint) { }
				else if (el is GameObject)
					yield return Warning(el, $"InheritanceInfo of '{holder.Id}' names {el.GetType().Name} '{entry}'; vanilla data only inherits from Blueprint elements.");
				else
					yield return Error(holder, $"InheritanceInfo entry '{entry}' resolves to {el.GetType().Name}, not a Blueprint.");
			}

			if (holder is GameObject obj)
				foreach (var issue in CheckWorldPosition(vm, obj))
					yield return issue;
		}

		foreach (var ev in vm.GetElementsByType<Event>())
			foreach (var issue in CheckGameMode(vm, ev, ev.GameTimeContext))
				yield return issue;

		foreach (var mode in vm.GetElementsByType<GameMode>()) {
			var raw = mode.PlayerRef;
			if (string.IsNullOrWhiteSpace(raw)) continue;
			var target = raw[(raw.LastIndexOf('%') + 1)..];
			var el = Resolve(vm, target, out var parsed);
			if (!parsed)
				yield return Error(mode, $"PlayerRef '{raw}' does not end in a numeric element id.");
			else if (el == null)
				yield return Error(mode, $"PlayerRef '{raw}' names id {target}, which does not resolve to any element.");
			else if (el is not (Character or Blueprint))
				yield return Error(mode, $"PlayerRef '{raw}' resolves to {el.GetType().Name}, not a Character or Blueprint.");
		}
	}

	private IEnumerable<ValidationIssue> CheckGameMode(VirtualMachine vm, VmElement owner, string? value) {
		if (string.IsNullOrWhiteSpace(value)) yield break;
		var el = Resolve(vm, value, out var parsed);
		if (!parsed)
			yield return Error(owner, $"GameTimeContext '{value}' is not a numeric element id.");
		else if (el == null)
			yield return Error(owner, $"GameTimeContext '{value}' does not resolve to any element (engine expects a GameMode).");
		else if (el is not GameMode)
			yield return Error(owner, $"GameTimeContext '{value}' resolves to {el.GetType().Name}, not a GameMode.");
	}

	private IEnumerable<ValidationIssue> CheckWorldPosition(VirtualMachine vm, GameObject obj) {
		var value = obj.WorldPositionGuid;
		if (string.IsNullOrWhiteSpace(value) || value == EngineRootMarker) yield break;
		foreach (var segment in value.Split('H')) {
			if (segment.Length == 0 || segment == EngineRootMarker) continue;
			var el = Resolve(vm, segment, out var parsed);
			if (!parsed) {
				yield return Error(obj, $"WorldPositionGuid '{value}' has non-numeric segment '{segment}'.");
				yield break;
			}
			if (el != null && el is not GameObject)
				yield return Error(obj, $"WorldPositionGuid segment '{segment}' resolves to {el.GetType().Name}, not a scene/world object.");
		}
	}

	private static VmElement? Resolve(VirtualMachine vm, string? text, out bool parsed) {
		parsed = ulong.TryParse(text?.Trim(), out var id);
		if (!parsed) return null;
		var el = vm.GetNullableElement(id);
		return el is IPlaceholder ? null : el;
	}
}
