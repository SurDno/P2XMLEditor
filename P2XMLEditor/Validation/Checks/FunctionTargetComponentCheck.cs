using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using VmAction = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// A function call names "&lt;Component&gt;.&lt;Function&gt;" and runs on the target object's
/// instance of that component (FSMFunctionManager / VMEngineAPIManager). An object without the
/// component has nothing to dispatch to, so the call fails at runtime.
///
/// Only reported when the target names one concrete, defined object outright (an object id, not a
/// scene hierarchy, loop variable, message, input param or parameter reference) and that object
/// declares at least one component on its inheritance chain. Placeholders and component-less
/// objects are engine-imported or undefined here, so their real component set is unknown.
/// Release corpora: 0 hits over 12827 checked calls (Sandbox 11296).
///
/// Unknown function names load as UnknownFunction and are reported by UnknownFunctionCheck. A
/// DoFunction action with no function at all is still reported (0 in vanilla).
/// </summary>
public sealed class FunctionTargetComponentCheck : VmCheck {
	public override string Name => "Function: target has component";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var cache = new Dictionary<ParameterHolder, IReadOnlySet<string>>();

		foreach (var action in vm.GetElementsByType<VmAction>().ToList()) {
			if (action.ActionType != ActionType.DoFunction) continue;
			if (action.Function == null) {
				yield return Warning(action, "DoFunction action names no function.");
				continue;
			}
			var problem = Problem(action.Function.Name, action.TargetObject, vm, cache);
			if (problem != null) yield return Error(action, problem);
		}

		foreach (var expression in vm.GetElementsByType<Expression>().ToList()) {
			if (expression.Function == null) continue;
			var problem = Problem(expression.Function.Name, expression.TargetObject, vm, cache);
			if (problem != null) yield return Error(expression, problem);
		}
	}

	private static string? Problem(string functionName, TargetObject target, VirtualMachine vm,
		Dictionary<ParameterHolder, IReadOnlySet<string>> cache) {
		if (string.IsNullOrEmpty(functionName) || !functionName.Contains('.')) return null;
		if (target.Kind != TargetObjectKind.Holder) return null;
		var holder = target.Holder;
		if (holder == null || holder is IPlaceholder) return null;

		if (!cache.TryGetValue(holder, out var components)) {
			components = ActionScope.ComponentsOf(holder, vm);
			cache[holder] = components;
		}
		if (components.Count == 0) return null;

		var component = FunctionSignature.ComponentOf(functionName);
		if (components.Contains(component)) return null;

		return $"Calls {functionName} on '{holder.Name}' ({holder.Id}), which has no {component} component " +
			   $"(has: {string.Join(", ", components.OrderBy(c => c))}).";
	}
}
