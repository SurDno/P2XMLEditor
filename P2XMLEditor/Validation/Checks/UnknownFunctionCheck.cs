using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes.Abstract;
using VmAction = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// A function name the editor does not recognise is kept verbatim as an <see cref="UnknownFunction"/>
/// so the VM still loads; the game cannot dispatch a name it does not know either.
/// </summary>
public sealed class UnknownFunctionCheck : VmCheck {
	public override string Name => "Function: known function name";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var action in vm.GetElementsByType<VmAction>().ToList())
			if (action.Function is UnknownFunction f)
				yield return Error(action, $"Calls unknown function '{f.Name}' ({f.ParamCount} param(s)).");

		foreach (var expression in vm.GetElementsByType<Expression>().ToList())
			if (expression.Function is UnknownFunction f)
				yield return Error(expression, $"Calls unknown function '{f.Name}' ({f.ParamCount} param(s)).");
	}
}
