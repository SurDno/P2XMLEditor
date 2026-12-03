using System;
using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes.Abstract;

namespace P2XMLEditor.GameData.VirtualMachineElements.Helper;

/// <summary>
/// Where the suggestions for the free-text name slots come from: blueprint events, behavior
/// tree variables and profile keys.
///
/// None of these names are declared in the VM. The engine forwards each to something outside
/// it — BlueprintComponent.SendEvent to the FlowCanvas graph of the blueprint asset
/// (FlowScriptController.SendEvent), BehaviorComponent.Set*Value to a dictionary handed to the
/// behavior tree asset as shared variables (BehaviorComponent.UpdateData), and the profile
/// functions to ProfilesService, which reads and writes any key in Saves/Profiles.xml. So the
/// only authoritative lists are inside Unity assets the editor cannot see; what it can offer
/// is every literal the current VM already passes to the same family, plus the few profile
/// keys the engine itself reads by name. The box stays editable and its text is written as
/// typed.
/// </summary>
public static class NameSlotSources {
	private static readonly string[] EventFunctions = ["BlueprintComponent.SendEvent"];

	private static readonly string[] BehaviorFunctions = [
		"BehaviorComponent.SetValue", "BehaviorComponent.SetBoolValue",
		"BehaviorComponent.SetIntValue", "BehaviorComponent.SetFloatValue"
	];

	private static readonly string[] ProfileFunctions = [
		"GameComponent.GetProfileValue", "GameComponent.GetProfileBoolValue",
		"GameComponent.GetProfileIntValue", "GameComponent.GetProfileFloatValue",
		"GameComponent.SetProfileValue", "GameComponent.SetProfileBoolValue",
		"GameComponent.SetProfileIntValue", "GameComponent.SetProfileFloatValue"
	];

	/// <summary>
	/// Profile keys VMGameComponent reads through nameof() on its Deaths, SpokeMarkUM,
	/// MadeTheDeal and RefusedDeal properties.
	/// </summary>
	private static readonly string[] EngineProfileKeys = ["Deaths", "SpokeMarkUM", "MadeTheDeal", "RefusedDeal"];

	public static bool IsNameString(SlotValueForm? form) =>
		form is SlotValueForm.EventName or SlotValueForm.BehaviorVariable or SlotValueForm.ProfileKey;

	/// <summary>Suggested names for a slot of the given form, sorted and distinct.</summary>
	public static IEnumerable<string> For(SlotValueForm form, VirtualMachine vm) {
		var (functions, fixedNames) = form switch {
			SlotValueForm.EventName => (EventFunctions, Array.Empty<string>()),
			SlotValueForm.BehaviorVariable => (BehaviorFunctions, Array.Empty<string>()),
			SlotValueForm.ProfileKey => (ProfileFunctions, EngineProfileKeys),
			_ => (Array.Empty<string>(), Array.Empty<string>())
		};
		if (functions.Length == 0) return [];
		var family = new HashSet<string>(functions, StringComparer.Ordinal);
		var functionsInVm = vm.GetElementsByType<Action>().Select(a => a.Function)
			.Concat(vm.GetElementsByType<Expression>().Select(e => e.Function));
		return functionsInVm
			.Where(f => f != null && family.Contains(f.Name))
			.Select(f => FirstLiteral(f!))
			.OfType<string>()
			.Concat(fixedNames)
			.Distinct(StringComparer.Ordinal)
			.OrderBy(n => n, StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>
	/// The name argument when it is written as a plain literal ("%RunGait" or "RunGait"); null
	/// when it is read from a context, a parameter or anything else.
	/// </summary>
	private static string? FirstLiteral(VmFunction function) {
		List<string>? parameters;
		try {
			parameters = function.GetParamStrings();
		} catch {
			return null;
		}
		var text = parameters is { Count: > 0 } ? parameters[0] : null;
		if (string.IsNullOrEmpty(text)) return null;
		if (text[0] == '%') text = text[1..];
		return text.Length == 0 || text.Contains('%') ? null : text;
	}
}
