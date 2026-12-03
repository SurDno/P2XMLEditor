using System;
using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using Action = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Loop action-line rules from the engine's VMActionLine.Update / LoopInfo / FSMGraphManager:
/// <list type="bullet">
/// <item>A loop line without ActionLoopInfo logs "Invalid action line info for action loop" and
/// never iterates.</item>
/// <item>The list source (Name), unless empty/"none", is read as a CommonVariable and must name a
/// list; otherwise Start/End are either "const_N" or read as CommonVariables, so a bare literal
/// there resolves to nothing.</item>
/// <item>Loop variables (local_&lt;lineId&gt;_Loop_Index / _Loop_List_..._Element) only exist while
/// that loop line runs, so a reference inside a line (including the action's SourceExpression tree)
/// must name that line or an enclosing loop line; an expression outside actions sees none.</item>
/// </list>
/// </summary>
public sealed class LoopActionLineCheck : VmCheck {
	public override string Name => "Actions: loop line rules";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var lines = vm.GetElementsByType<ActionLine>().Where(l => l is not IPlaceholder).ToList();

		// Parent of each nested line, and the line owning each action.
		var parentOf = new Dictionary<ActionLine, ActionLine>();
		var ownerOf = new Dictionary<Action, ActionLine>();
		foreach (var line in lines)
			foreach (var item in line.Actions ?? []) {
				switch (item.Element) {
					case ActionLine nested: parentOf[nested] = line; break;
					case Action action: ownerOf[action] = line; break;
				}
			}

		foreach (var line in lines) {
			if (line.ActionLineType != ActionLineType.Loop) continue;
			if (line.LoopInfo is not { } info) {
				yield return Error(line,
					$"Loop line '{line.Name}' has no loop info (engine logs \"Invalid action line info for action loop\"); it never iterates.");
				continue;
			}

			var listText = info.Name.Write();
			if (listText.Length > 0 && !string.Equals(listText, "none", StringComparison.OrdinalIgnoreCase)) {
				if (!ResolvesToVariable(info.Name))
					yield return Warning(line,
						$"Loop line '{line.Name}': list source '{listText}' does not resolve to a list variable; the loop has nothing to iterate.");
			} else {
				foreach (var (label, bound) in new[] { ("start", info.Start), ("end", info.End) }) {
					if (bound.IsConstant || ResolvesToVariable(bound)) continue;
					yield return Warning(line,
						$"Loop line '{line.Name}' has no list and its {label} bound '{bound.Write()}' is neither a const_ number nor a variable.");
				}
			}

			// The loop info itself may use an enclosing loop's variables, but not its own.
			var outer = parentOf.TryGetValue(line, out var p) ? EnclosingLoops(p, parentOf) : new HashSet<ActionLine>();
			foreach (var src in new[] { info.Name, info.Start, info.End })
				if (BadLoopRef(src.LoopActionLine, src.IsLoopIndex || src.IsLoopElement, outer) is { } bad)
					yield return Error(line,
						$"Loop line '{line.Name}' bounds use loop variable of line {bad}, which is not an enclosing loop.");
		}

		foreach (var (action, owner) in ownerOf) {
			var scope = EnclosingLoops(owner, parentOf);
			var refs = new List<(ActionLine?, bool)>();
			if (action.Source is { } s) refs.Add((s.LoopActionLine, s.IsLoopIndex || s.IsLoopElement));
			foreach (var ep in action.EventParams ?? []) refs.Add((ep.LoopActionLine, ep.IsLoopIndex || ep.IsLoopElement));
			if (action.TargetObject.Loop is { } lp) refs.Add((lp.ActionLine, true));

			foreach (var (target, isLoop) in refs)
				if (BadLoopRef(target, isLoop, scope) is { } bad)
					yield return Error(action,
						$"Action '{action.Name}' in line '{owner.Name}' uses a loop variable of line {bad}, " +
						"which is not this line or an enclosing loop line; the variable does not exist there.");
		}

		// Expressions: a SourceExpression tree evaluates in its action's context, so loop variables
		// of the action's line and enclosing loops are visible there. Any other expression (event,
		// branch, reply, mind-map conditions) runs outside every loop line, where none exist.
		var reached = new HashSet<Expression>();
		foreach (var (action, owner) in ownerOf) {
			if (action.SourceExpression is not { } root) continue;
			var scope = EnclosingLoops(owner, parentOf);
			foreach (var expr in ExpressionTree(root)) {
				reached.Add(expr);
				if (expr.TargetObject.Loop is { } lp && BadLoopRef(lp.ActionLine, true, scope) is { } bad)
					yield return Error(expr,
						$"Expression in action '{action.Name}' (line '{owner.Name}') uses a loop variable of line {bad}, " +
						"which is not that line or an enclosing loop line; the variable does not exist there.");
			}
		}
		var none = new HashSet<ActionLine>();
		foreach (var expr in vm.GetElementsByType<Expression>()) {
			if (expr is IPlaceholder || reached.Contains(expr)) continue;
			if (expr.TargetObject.Loop is { } lp && BadLoopRef(lp.ActionLine, true, none) is { } bad)
				yield return Error(expr,
					$"Expression uses a loop variable of line {bad} but is not evaluated inside an action of that loop; " +
					"the variable does not exist there.");
		}
	}

	private static IEnumerable<Expression> ExpressionTree(Expression root) {
		var seen = new HashSet<Expression>();
		var stack = new Stack<Expression>();
		stack.Push(root);
		while (stack.Count > 0) {
			var e = stack.Pop();
			if (e is IPlaceholder || !seen.Add(e)) continue;
			yield return e;
			foreach (var c in e.FormulaChilds ?? []) stack.Push(c);
		}
	}

	private static HashSet<ActionLine> EnclosingLoops(ActionLine line, Dictionary<ActionLine, ActionLine> parentOf) {
		var set = new HashSet<ActionLine>();
		var guard = 0;
		for (var cur = line; cur != null && guard++ < 64; cur = parentOf.TryGetValue(cur, out var p) ? p : null)
			if (cur.ActionLineType == ActionLineType.Loop) set.Add(cur);
		return set;
	}

	/// <summary>Display id of an out-of-scope loop line, or null when fine or not a loop reference.
	/// Unresolved (placeholder) lines are left to the unresolved-reference check.</summary>
	private static string? BadLoopRef(ActionLine? target, bool isLoop, HashSet<ActionLine> scope) {
		if (!isLoop || target == null || target is IPlaceholder) return null;
		return scope.Contains(target) ? null : $"'{target.Name}' ({target.Id})";
	}

	private static bool ResolvesToVariable(ParameterSource s) =>
		s.ParameterReference != null || s.DynamicObjectReference != null || s.GlobalListName != null ||
		s.IsLoopIndex || s.IsLoopElement || s.MessageReference != null || s.InputParamReference != null ||
		s.ElementReference != null || s.HierarchyReference != null;
}
