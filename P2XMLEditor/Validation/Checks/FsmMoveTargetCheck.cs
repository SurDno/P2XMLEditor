using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models the move errors of <c>FSMGraphManager</c>:
///
/// * <c>ProcessMoveToState</c>: "State for moving to not defined in {0} !!!" and
///   <c>MoveIntoState</c>/<c>PushState</c>: "New state not defined in object {0}!". A link with no
///   destination is a legal return (<c>ReturnToOuterGraph</c>/<c>ReturnToPreviousState</c>), so
///   these only fire when a link enters a graph whose <c>FiniteStateMachine.InitState</c> is null
///   (no node marked Initial, after following <c>SubstituteGraph</c>) — <c>MoveIntoSubGraph</c>
///   then calls <c>MoveIntoState(subGraph.InitState, ...)</c> with null.
/// * <c>MoveIntoState</c>: "Invalid entry point index at move to {0} state" when
///   DestEntryPointIndex is outside the target's EntryPoints. For a link into a graph the index
///   is applied to the graph's initial state, not to the graph.
/// * A destination that does not resolve, or that is not a node of the link's own graph/talking
///   (the engine routes such moves through the cross-graph branches of <c>TryMoveByLink</c>,
///   which the editor never authors deliberately).
///
/// Vanilla Release PathologicSandbox and MarbleNest: zero hits.
/// </summary>
public sealed class FsmMoveTargetCheck : VmCheck {
	public override string Name => "FSM: move target defined";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var containers = vm.GetElementsByType<Graph>().Where(g => g is not IPlaceholder).Cast<VmElement>()
			.Concat(vm.GetElementsByType<Talking>());
		foreach (var container in containers) {
			var links = container switch {
				Graph g => g.EventLinks,
				Talking t => t.EventLinks,
				_ => null
			};
			if (links == null) continue;
			var nodes = new HashSet<VmElement>(NodesOfSafe(container));
			var containerName = GraphTopology.NameOf(container);

			foreach (var link in links) {
				if (link?.Destination is not { } destEither) continue;
				var dest = destEither.Element;
				if (dest == null || dest is IPlaceholder) {
					yield return Error(link, $"Link '{link.Name}' in '{containerName}' points at an undefined node; "
						+ "the engine reports \"State for moving to not defined\".");
					continue;
				}
				if (!nodes.Contains(dest))
					yield return Warning(link, $"Link '{link.Name}' in '{containerName}' leads to "
						+ $"'{GraphTopology.NameOf(dest)}', which is not a node of this graph.");

				VmElement target = dest;
				if (dest is Graph or Talking) {
					var effective = Effective(dest);
					if (effective == null) continue; // substitute is a placeholder: unknown
					var init = NodesOfSafe(effective).FirstOrDefault(GraphTopology.IsInitial);
					if (init == null) {
						yield return Error(link, $"Link '{link.Name}' in '{containerName}' enters "
							+ $"'{GraphTopology.NameOf(effective)}', which has no initial node; the engine reports "
							+ "\"Init state not found\" and \"New state not defined in object\".");
						continue;
					}
					if (init is Graph or Talking) continue; // nested entry: not modelled
					target = init;
				}

				var count = GraphTopology.EntryPointsOf(target).Count;
				if (link.DestEntryPointIndex < 0 || link.DestEntryPointIndex >= count)
					yield return Error(link, $"Link '{link.Name}' in '{containerName}' enters "
						+ $"'{GraphTopology.NameOf(target)}' at entry point {link.DestEntryPointIndex}, but it has {count}; "
						+ "the engine reports \"Invalid entry point index\".");
			}
		}
	}

	/// <summary>The graph the engine really runs: SubstituteGraph replaces InitState. Null if unknown.</summary>
	private static VmElement? Effective(VmElement node) {
		var seen = new HashSet<VmElement>();
		while (node is Graph { SubstituteGraph: { } sub } graph && seen.Add(graph)) {
			if (sub.Element is IPlaceholder or null) return null;
			node = sub.Element;
		}
		return node;
	}

	private static IEnumerable<VmElement> NodesOfSafe(VmElement container) => container switch {
		Graph g => g.States?.Select(s => s.Element) ?? [],
		Talking t => t.States?.Select(s => s.Element) ?? [],
		_ => []
	};
}
