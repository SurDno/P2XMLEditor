using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Structural consistency the engine assumes when it builds objects (<c>VMLogicObject</c>,
/// <c>VMBlueprint</c>, <c>FSM/*</c>): containment lists and back-pointers agree, every State/Branch/Graph
/// reachable from a holder's EventGraph names that holder as Owner, and every EntryPoint is listed by
/// exactly one node. Each disagreement is reported once.
///
/// Vanilla Release PathologicSandbox: zero hits (estimated on the XML).
/// </summary>
public sealed class OwnershipConsistencyCheck : VmCheck {
	public override string Name => "Structure: ownership back-pointers agree";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var all = vm.ElementsById.Values.Where(e => e is not IPlaceholder).ToList();

		foreach (var graph in all.OfType<Graph>()) {
			foreach (var node in (graph.States ?? []).Select(s => s.Element)) {
				if (node == null || node is IPlaceholder) continue;
				var parent = node switch {
					State s => s.Parent,
					Graph g => g.Parent.Element,
					Branch b => b.Parent.Element,
					_ => (VmElement?)graph
				};
				if (parent != graph)
					yield return Warning(node, $"'{GraphTopology.NameOf(node)}' is listed in the states of "
						+ $"'{GraphTopology.NameOf(graph)}' but its Parent is '{Describe(parent)}'.") with {
						FixLabel = $"Set Parent to '{GraphTopology.NameOf(graph)}'",
						Fix = _ => SetGraphParent(node, graph)
					};
			}
			foreach (var link in graph.EventLinks ?? []) {
				if (link == null) continue;
				if (link.Parent.Element != graph)
					yield return Warning(link, $"Link '{link.Name}' is listed in the event links of "
						+ $"'{GraphTopology.NameOf(graph)}' but its Parent is '{Describe(link.Parent.Element)}'.") with {
						FixLabel = $"Set Parent to '{GraphTopology.NameOf(graph)}'",
						Fix = _ => link.Parent = new(graph)
					};
			}
		}

		foreach (var holder in all.OfType<ParameterHolder>()) {
			foreach (var child in holder.ChildObjects ?? []) {
				if (child == null || child is IPlaceholder) continue;
				if (child.Parent != holder)
					yield return Warning(child, $"'{child.Name}' is a child object of '{holder.Name}' "
						+ $"but its Parent is '{Describe(child.Parent)}'.") with {
						FixLabel = $"Set Parent to '{holder.Name}'",
						Fix = _ => child.Parent = holder
					};
			}
			foreach (var component in holder.FunctionalComponents ?? []) {
				if (component == null) continue;
				if (component.Parent != holder)
					yield return Warning(component, $"Component '{component.Name}' is listed by '{holder.Name}' "
						+ $"but its Parent is '{Describe(component.Parent)}'.") with {
						FixLabel = $"Set Parent to '{holder.Name}'",
						Fix = _ => component.Parent = holder
					};
			}
			foreach (var ev in holder.Events ?? []) {
				if (ev == null) continue;
				if (ev.Parent.Element != holder)
					yield return Warning(ev, $"Event '{ev.Name}' is listed by '{holder.Name}' "
						+ $"but its Parent is '{Describe(ev.Parent.Element)}'.") with {
						FixLabel = $"Set Parent to '{holder.Name}'",
						Fix = _ => ev.Parent = new(holder)
					};
			}

			// Owner of every graph node reachable from the root event graph.
			if (holder.EventGraph is not { } root || root is IPlaceholder) continue;
			var seen = new HashSet<VmElement>();
			var stack = new Stack<VmElement>();
			stack.Push(root);
			while (stack.Count > 0) {
				var node = stack.Pop();
				if (node is IPlaceholder || !seen.Add(node)) continue;
				if (node is IGraphElement ge && ge.Owner != holder)
					yield return Warning(node, $"'{GraphTopology.NameOf(node)}' belongs to the event graph of "
						+ $"'{holder.Name}' but its Owner is '{Describe(ge.Owner)}'.") with {
						FixLabel = $"Set Owner to '{holder.Name}'",
						Fix = _ => ge.Owner = holder
					};
				if (node is Graph g)
					foreach (var s in g.States ?? [])
						if (s.Element != null) stack.Push(s.Element);
			}
		}

		foreach (var component in all.OfType<FunctionalComponent>()) {
			foreach (var ev in component.Events ?? []) {
				if (ev == null) continue;
				if (ev.Parent.Element != component)
					yield return Warning(ev, $"Event '{ev.Name}' is listed by component '{component.Name}' "
						+ $"but its Parent is '{Describe(ev.Parent.Element)}'.") with {
						FixLabel = $"Set Parent to '{component.Name}'",
						Fix = _ => ev.Parent = new(component)
					};
			}
		}

		var listers = new Dictionary<EntryPoint, int>();
		foreach (var node in all.Where(e => e is IGraphElement or Talking or Speech))
			foreach (var point in GraphTopology.EntryPointsOf(node))
				if (point != null) listers[point] = listers.GetValueOrDefault(point) + 1;
		foreach (var point in all.OfType<EntryPoint>()) {
			var count = listers.GetValueOrDefault(point);
			if (count == 0)
				yield return Warning(point, $"Entry point '{point.Name}' is not listed by any node.") with {
					FixLabel = "Remove the unlisted entry point",
					Fix = v => { if (v.ElementsById.ContainsKey(point.Id)) v.RemoveElement(point); }
				};
			else if (count != 1)
				yield return Warning(point, $"Entry point '{point.Name}' is listed by {count} nodes.");
		}
	}

	private static void SetGraphParent(VmElement node, Graph graph) {
		switch (node) {
			case State s: s.Parent = graph; break;
			case Graph g: g.Parent = new(graph); break;
			case Branch b: b.Parent = new(graph); break;
		}
	}

	private static string Describe(VmElement? e) => e switch {
		null => "(none)",
		ParameterHolder h => h.Name,
		_ => GraphTopology.NameOf(e)
	};
}
