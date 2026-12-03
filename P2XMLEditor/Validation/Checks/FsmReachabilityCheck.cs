using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models how <c>FSMGraphManager</c> enters the nodes of a graph:
///
/// * <c>FiniteStateMachine.InitState</c> is the first node marked Initial (after following
///   SubstituteGraph); with none it logs "Init state not found". A graph with nodes but no
///   initial node is a Warning.
/// * The other way in is an enter link — a link with no Source (<c>EnterLinks</c>,
///   subscribed by <c>SubscribeToNullSourceGraphEvents</c>), which fires from any state of the
///   graph when its event is raised. From a node, its outgoing links (with Source = it) move on.
///   A link with Enabled = false is skipped by <c>ProcessLink</c>.
/// * A node that none of these reaches never runs. Not counted: Talking nodes (started by the
///   dialog system, not by links), and graphs that some other graph names as its
///   SubstituteGraph (they run in that graph's place). A link from another container into the
///   node also counts as a way in. Reported as Info: vanilla Release PathologicSandbox has
///   ~300 such nodes (≈235 states, 34 branches, 28 graphs), mostly abandoned or debug states
///   like "Player: event graph"/TeleportTo that nobody links to.
/// * The engine has no final state: a state with no way out in an event graph is simply a
///   stable state. In a GRAPH_TYPE_PROCEDURE graph, though, the FSM must return before event
///   processing ends ("FSM must return from procedure"), so a State there with no outgoing
///   link at all (a return is a link with no destination) is a Warning. Vanilla: zero.
///
/// Vanilla Release PathologicSandbox: no graph without an initial node, no procedure dead end.
/// </summary>
public sealed class FsmReachabilityCheck : VmCheck {
	public override string Name => "FSM: reachability";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var graphs = vm.GetElementsByType<Graph>().Where(g => g is not IPlaceholder).ToList();

		var substitutes = new HashSet<VmElement>();
		foreach (var g in graphs)
			if (g.SubstituteGraph?.Element is { } sub) substitutes.Add(sub);

		// Destinations of links, keyed to the containers the links live in.
		var enteredFrom = new Dictionary<VmElement, HashSet<VmElement>>();
		foreach (var container in graphs.Cast<VmElement>().Concat(vm.GetElementsByType<Talking>())) {
			var containerLinks = container switch {
				Graph g => g.EventLinks,
				Talking t => t.EventLinks,
				_ => null
			};
			foreach (var link in containerLinks ?? []) {
				if (link?.Destination?.Element is not { } d) continue;
				if (!enteredFrom.TryGetValue(d, out var set)) enteredFrom[d] = set = [];
				set.Add(container);
			}
		}

		foreach (var graph in graphs) {
			if (graph.SubstituteGraph != null) continue; // its own nodes never run
			var nodes = (graph.States ?? []).Select(s => (VmElement?)s.Element).Where(n => n != null).Cast<VmElement>().ToList();
			if (nodes.Count == 0) continue; // abstract graph
			var links = (graph.EventLinks ?? []).Where(l => l != null).ToList();
			var name = GraphTopology.NameOf(graph);

			var init = nodes.FirstOrDefault(GraphTopology.IsInitial);
			if (init == null)
				yield return Warning(graph, $"Graph '{name}' has {nodes.Count} node(s) but none is marked initial; "
					+ "the engine reports \"Init state not found\" on entering it.");

			var roots = new HashSet<VmElement>();
			if (init != null) roots.Add(init);
			var adjacency = new Dictionary<VmElement, List<VmElement>>();
			var hasExit = new HashSet<VmElement>();
			foreach (var link in links) {
				var src = link.Source?.Element;
				var dst = link.Destination?.Element;
				if (src != null) hasExit.Add(src);
				if (!link.Enabled || dst == null) continue;
				if (src == null) roots.Add(dst);
				else {
					if (!adjacency.TryGetValue(src, out var list)) adjacency[src] = list = [];
					list.Add(dst);
				}
			}

			var reached = new HashSet<VmElement>();
			var stack = new Stack<VmElement>(roots);
			while (stack.Count > 0) {
				var n = stack.Pop();
				if (!reached.Add(n)) continue;
				if (adjacency.TryGetValue(n, out var next))
					foreach (var m in next) stack.Push(m);
			}

			foreach (var node in nodes) {
				if (reached.Contains(node) || node is IPlaceholder or Talking || substitutes.Contains(node)) continue;
				if (enteredFrom.TryGetValue(node, out var from) && from.Any(c => !ReferenceEquals(c, graph))) continue;
				var what = node switch { Graph => "Subgraph", Branch => "Branch", _ => "State" };
				yield return Info(node, $"{what} '{GraphTopology.NameOf(node)}' in '{name}' cannot be reached from "
					+ "the initial node or any enter link, so it never runs.");
			}

			if (graph.GraphType != GraphType.Procedure) continue;
			foreach (var node in nodes) {
				if (node is not State state || state is IPlaceholder || hasExit.Contains(state)) continue;
				yield return Warning(state, $"State '{GraphTopology.NameOf(state)}' in procedure '{name}' has no outgoing "
					+ "link; the procedure cannot return and the engine reports \"FSM must return from procedure\".");
			}
		}
	}
}
