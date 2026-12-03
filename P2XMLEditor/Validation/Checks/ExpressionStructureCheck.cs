using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Expression shape rules from VMExpression.cs and ExpressionUtility.cs:
/// <list type="bullet">
/// <item>COMPLEX: ChildExpressionsCount is FormulaChilds.Count but GetChildExpression /
/// GetChildOperations bound the index by FormulaOperations.Count, so fewer operations than
/// children logs "Invalid formula child index" and Update() dereferences a null child.
/// No children logs "Invalid complex expression: no child expressions found".</item>
/// <item>CalculateExpressionValue: FORMULA_OP_NONE and the unary ops (LOG, LOG10, EXP, SIN, COS)
/// are only accepted on child 0; elsewhere the engine logs "Operation/Base operation on child
/// expression index = N not defined" and skips the child.</item>
/// <item>CONST without a constant (TargetConstant.Value throws), FUNCTION without a function,
/// PARAM without a target param ("target param is null").</item>
/// </list>
/// </summary>
public sealed class ExpressionStructureCheck : VmCheck {
	public override string Name => "Expression: formula structure";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var e in vm.GetElementsByType<Expression>()) {
			switch (e.ExpressionType) {
				case ExpressionType.Complex:
					foreach (var issue in CheckComplex(e))
						yield return issue;
					break;
				case ExpressionType.Const:
					// Vanilla Sandbox has a handful of these (apparently never evaluated), hence Warning.
					if (e.Const == null)
						yield return Warning(e, $"CONST expression {e.Id} has no constant; evaluating it throws in the engine.");
					break;
				case ExpressionType.Function:
					if (e.Function == null)
						yield return Error(e, $"FUNCTION expression {e.Id} has no target function.");
					break;
				case ExpressionType.Param:
					if (e.TargetParam == null)
						yield return Error(e, $"PARAM expression {e.Id} has no target param (engine: \"target param is null\").");
					break;
			}
		}
	}

	private IEnumerable<ValidationIssue> CheckComplex(Expression e) {
		var childs = e.FormulaChilds;
		var ops = e.FormulaOperations;
		var childCount = childs?.Count ?? 0;
		var opCount = ops?.Count ?? 0;

		if (childCount == 0) {
			yield return Error(e, $"Complex expression {e.Id} has no child expressions.");
			yield break;
		}
		if (opCount < childCount)
			yield return Error(e, $"Complex expression {e.Id} has {childCount} children but only {opCount} " +
			                      "operations (engine: \"Invalid formula child index\").");
		else if (opCount > childCount)
			yield return Info(e, $"Complex expression {e.Id} has {opCount - childCount} extra operation(s) " +
			                     "beyond its children; they are ignored.");

		for (var i = 0; i < childCount; i++) {
			if (childs![i] == null)
				yield return Error(e, $"Complex expression {e.Id}: child {i} is not defined.");
			if (i == 0 || i >= opCount)
				continue;
			var op = ops![i];
			if (op == FormulaOperation.None)
				yield return Error(e, $"Complex expression {e.Id}: child {i} has operation NONE, " +
				                      "which the engine only allows on the first child.");
			else if (op is FormulaOperation.Log or FormulaOperation.Log10 or FormulaOperation.Exp
			         or FormulaOperation.Sin or FormulaOperation.Cos)
				yield return Error(e, $"Complex expression {e.Id}: unary operation {op} on child {i}; " +
				                      "the engine only allows unary operations on the first child.");
		}
	}
}
