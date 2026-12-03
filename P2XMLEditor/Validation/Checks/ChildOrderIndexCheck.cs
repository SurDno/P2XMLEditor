using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using Action = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Ordered child lists must have strictly increasing OrderIndex values in list order.
///
/// Modelled on <c>VMBaseObjectUtility.CheckOrders</c>, which fails when any adjacent pair has
/// <c>list[i].Order &gt;= list[i + 1].Order</c> (so duplicates and descending order fail, while
/// gaps and a non-zero start are accepted). The engine applies it to exactly three lists, each
/// in the order the reference list was read from XML:
/// * <c>VMBranch.OnAfterLoad</c>: BranchConditions -> "Branch line id={0} has invalid conditions ordering"
///   (Condition and PartCondition both expose <c>VMPartCondition.orderIndex</c>).
/// * <c>VMActionLine.Update</c>: Actions (Action or nested ActionLine) -> "Action line id={0} has invalid actions ordering".
/// * <c>VMSpeech</c>: Replyes -> "Speech line id={0} has invalid replyes ordering".
/// Condition predicates are not order-checked by the engine, so they are not checked here.
/// Lists containing an unresolved (placeholder) reference are skipped; that is reported elsewhere.
///
/// The shipped Release corpora (PathologicSandbox, MarbleNest) have no list that trips this.
/// </summary>
public class ChildOrderIndexCheck : VmCheck {
	public override string Name => "Ordering: child OrderIndex strictly increasing";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var branch in vm.GetElementsByType<Branch>()) {
			if (branch is IPlaceholder || branch.BranchConditions == null) continue;
			var issue = Check(branch, branch.BranchConditions.Select(c => c.Element).ToList(), "conditions");
			if (issue != null) yield return issue;
		}
		foreach (var line in vm.GetElementsByType<ActionLine>()) {
			if (line is IPlaceholder || line.Actions == null) continue;
			var issue = Check(line, line.Actions.Select(a => a.Element).ToList(), "actions");
			if (issue != null) yield return issue;
		}
		foreach (var speech in vm.GetElementsByType<Speech>()) {
			if (speech is IPlaceholder || speech.Replies == null) continue;
			var issue = Check(speech, speech.Replies.Cast<VmElement>().ToList(), "replies");
			if (issue != null) yield return issue;
		}
	}

	private ValidationIssue? Check(VmElement owner, List<VmElement> children, string what) {
		if (children.Count < 2) return null;
		var orders = new List<int>(children.Count);
		foreach (var child in children) {
			if (child == null || child is IPlaceholder) return null;
			int? order = child switch {
				Condition c => c.OrderIndex,
				PartCondition p => p.OrderIndex,
				Action a => a.OrderIndex,
				ActionLine l => l.OrderIndex,
				Reply r => r.OrderIndex,
				_ => null
			};
			if (order == null) return null;
			orders.Add(order.Value);
		}
		for (var i = 0; i < orders.Count - 1; i++) {
			if (orders[i] >= orders[i + 1])
				return Error(owner,
					$"Invalid {what} ordering: OrderIndex at position {i} ({orders[i]}) is not less than at position {i + 1} ({orders[i + 1]}); order indexes [{string.Join(", ", orders)}] must strictly increase in list order.") with {
					FixLabel = $"Renumber {what} OrderIndex 0..{children.Count - 1} in list order",
					Fix = _ => Renumber(children)
				};
		}
		return null;
	}

	private static void Renumber(List<VmElement> children) {
		for (var i = 0; i < children.Count; i++) {
			switch (children[i]) {
				case Condition c: c.OrderIndex = (byte)i; break;
				case PartCondition p: p.OrderIndex = i; break;
				case Action a: a.OrderIndex = i; break;
				case ActionLine l: l.OrderIndex = i; break;
				case Reply r: r.OrderIndex = i; break;
			}
		}
	}
}
