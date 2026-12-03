using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.Enums;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models ExpressionUtility.CalculateConditionResult for a VMPartCondition: before comparing
/// two operands the engine runs <c>VMTypeUtility.IsTypesCompatible(resultType1, resultType2)</c>
/// and, on failure, logs "Condition expressions types are not compatible" and treats the
/// condition as false. The pair rules (integer-left/float-right, enum vs string, ordering on
/// booleans or references, ...) live in <see cref="ExpressionComparability"/>; this check only
/// applies them to the stored data.
///
/// Deliberately not reported:
/// * Operands whose type cannot be worked out (literal objects, unreadable signatures, the
///   System.Object wildcard) — <see cref="ExpressionTyping.TypeOf"/> returns null or Unknown.
/// * GameTime equality: it passes IsTypesCompatible, and the engine itself rewrites
///   "GetGameTime ==" into ">=", so it is a runtime subtlety rather than this error.
/// * Caveats (uint64 precision, list identity) — they load and run.
/// * VALUE_EXPRESSION with a non-boolean first operand: the engine would log "must be boolean"
///   if such a condition were evaluated as a predicate, but over a thousand vanilla ones hold
///   numbers (branch weights, priorities) and are read as values, not truth.
/// * CONST_TRUE/FALSE carrying operands: the engine returns before looking at them, and the
///   vanilla data has 25 such leftovers.
/// </summary>
public class ConditionOperandTypesCheck : VmCheck {
	public override string Name => "Condition: operand types compatible";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var condition in vm.GetElementsByType<PartCondition>()) {
			switch (condition.ConditionType) {
				case ConditionType.ConstTrue:
				case ConditionType.ConstFalse:
				case ConditionType.ValueExpression:
					continue;
			}

			if (condition.FirstExpression == null || condition.SecondExpression == null) continue;

			var left = ExpressionTyping.TypeOf(condition.FirstExpression, vm);
			var right = ExpressionTyping.TypeOf(condition.SecondExpression, vm);
			if (left == null || right == null) continue;
			if (left.BaseType == VmType.Unknown || right.BaseType == VmType.Unknown) continue;
			if (left.BaseType == VmType.GameTime && right.BaseType == VmType.GameTime) continue;

			var result = ExpressionComparability.Check(left, right, condition.ConditionType, vm);
			if (result.Verdict != ExpressionComparability.Verdict.Rejected) continue;

			yield return Error(condition,
				$"'{condition.Name}' ({condition.ConditionType}) compares incompatible operands: {result.Reason}. " +
				"The engine logs \"Condition expressions types are not compatible\" and evaluates it as false.");
		}
	}
}
