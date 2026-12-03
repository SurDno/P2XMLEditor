using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.Helper;
using Action = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models the engine's event-raising path:
/// <list type="bullet">
/// <item>ExpressionUtility (RaiseEvent action): "Action raising event not found" when the target
/// event does not resolve, and "source params count not equal to event messages count" when the
/// action's params do not match the static event's ReturnMessages.</item>
/// <item>DynamicEvent.Raise: every raised message must be VMTypeUtility.IsTypesCompatible with the
/// declared message. The action path converts each param to the declared type, so a param whose
/// own declared type (message / input param / parameter) is incompatible is converted at runtime.</item>
/// <item>VMEvent.LoadEventMessages: a non-manual event takes its messages from the API table of its
/// parent component and ignores MessagesInfo; a missing parent component or API entry is an error.</item>
/// </list>
/// </summary>
public class RaiseEventMessagesCheck : VmCheck {
	public override string Name => "Events: raised messages match event";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var ev in vm.GetElementsByType<Event>()) {
			if (ev.Manual) continue;
			if (ev.Parent.Element is not FunctionalComponent component) {
				yield return Error(ev,
					$"Non-manual event '{ev.Name}' is not owned by a functional component; the engine cannot load its API messages.");
				continue;
			}
			if (!ApiEventTable.TryGet(component.Name, ev.Name, out var api)) {
				yield return Error(ev,
					$"Component '{component.Name}' has no API info for non-manual event '{ev.Name}'.");
				continue;
			}
			// Vanilla data mirrors the API messages in MessagesInfo; the engine ignores them, so
			// only a disagreement is worth reporting (it would mislead anyone reading the XML).
			var raw = ev.RawMessagesInfo;
			if (raw is not { Length: > 0 }) continue;
			var agrees = raw.Length == api.Messages.Count;
			for (var i = 0; agrees && i < raw.Length; i++)
				// Names only: vanilla MessagesInfo often narrows the API type (e.g.
				// IObjRef%cf_Storable for IObjRef%cf_Detectable, ~400 events in Sandbox).
				agrees = raw[i].Name == ApiEventTable.MessageName(ev.Name, api.Messages[i].ParamName);
			if (!agrees)
				yield return Info(ev,
					$"Non-manual event '{ev.Name}' declares messages that differ from the API table; the engine ignores them and uses {api.Messages.Count} API message(s).");
		}

		foreach (var action in vm.GetElementsByType<Action>()) {
			if (action.ActionType != ActionType.RaiseEvent) continue;

			var ev = action.EventToRaise;
			if (ev == null || ev is IPlaceholder || !vm.ElementsById.ContainsKey(ev.Id)) {
				yield return Error(action, "RaiseEvent action has no (or an unresolved) event to raise.");
				continue;
			}

			var parms = action.EventParams ?? [];
			var messages = ev.Messages;
			if (parms.Count != messages.Count)
				yield return Error(action,
					$"RaiseEvent passes {parms.Count} param(s) but event '{ev.Name}' ({ev.Id}) declares {messages.Count} message(s).");

			var n = parms.Count < messages.Count ? parms.Count : messages.Count;
			for (var i = 0; i < n; i++) {
				var declared = DeclaredType(parms[i], vm);
				if (declared == null) continue;
				var expected = TypeOf(messages[i].Type, vm);
				if (expected == null) continue;
				if (!VmTypeCompatibility.Accepts(expected, declared))
					yield return Warning(action,
						$"RaiseEvent param {i} is {declared} but event '{ev.Name}' message '{messages[i].Name}' is {expected}.");
			}
		}
	}

	/// <summary>
	/// The source's own declared type, independent of the slot it was parsed for:
	/// <see cref="ParameterSource.TypeInfo"/> is set from the expected type on load, so it
	/// cannot be compared against it.
	/// </summary>
	private static VmTypeInfo? DeclaredType(ParameterSource source, VirtualMachine vm) {
		if (source.MessageReference != null) return TypeOf(source.MessageReference.Type, vm);
		if (source.InputParamReference != null) return TypeOf(source.InputParamReference.Type, vm);
		if (source.ParameterReference != null && source.DynamicObjectReference == null)
			return TypeOf(source.ParameterReference.Type, vm);
		return null;
	}

	private static VmTypeInfo? TypeOf(string? xmlType, VirtualMachine vm) {
		if (string.IsNullOrEmpty(xmlType)) return null;
		try {
			return VmTypeHelper.GetVmTypeInfo(xmlType, vm);
		} catch {
			return null;
		}
	}
}
