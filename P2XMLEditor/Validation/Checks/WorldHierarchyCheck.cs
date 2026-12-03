using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using VmAction = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models the engine's world-hierarchy loading (VMGameRoot / VMWorldGroup /
/// VMWorldHierarchyObject): the builder descends GameRoot.HierarchyScenesStructure from the
/// engine root, and an action or graph link naming an object by hierarchy guid is looked up in
/// the dictionary that walk fills (GetWorldHierarhyObjectByGuid).
///
/// Two things are reported:
///  - a cycle in the structure (the builder would recurse forever) — Error;
///  - a hierarchy-guid path on an action source or event owner that the walk never produces,
///    so the engine resolves it to nothing — Warning.
///
/// Deliberately NOT reported, because the shipped Release corpora do all of them legitimately:
/// structure ids that name no loaded object (most entries are engine-side scene contents),
/// Scenes edges to non-Scene objects and Childs edges to scenes, and a plain child listed under
/// several parents (a scene mounted in several places is one node with several parents).
/// </summary>
public sealed class WorldHierarchyCheck : VmCheck {
	public override string Name => "Hierarchy: scene structure and hierarchy guids resolve";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var root = vm.GetElementsByType<GameRoot>().FirstOrDefault();
		var structure = root?.HierarchyScenesStructure;
		if (structure == null || structure.Count == 0) yield break;

		foreach (var node in FindCycleNodes(structure))
			yield return Error(root, $"HierarchyScenesStructure contains a cycle through {Describe(vm, node)}; the engine's hierarchy builder would never terminate.");

		var hierarchy = WorldHierarchy.For(vm);
		if (!hierarchy.IsAvailable || hierarchy.Truncated) yield break;

		foreach (var action in vm.GetElementsByType<VmAction>()) {
			var src = action.Source;
			if (src == null) continue;
			foreach (var issue in CheckPath(hierarchy, action, src.HierarchyReference, "source"))
				yield return issue;
			foreach (var issue in CheckPath(hierarchy, action, src.PrefixHierarchy, "source prefix"))
				yield return issue;
		}

		foreach (var link in vm.GetElementsByType<GraphLink>())
			foreach (var issue in CheckPath(hierarchy, link, link.EventObject?.Hierarchy, "event owner"))
				yield return issue;
	}

	private IEnumerable<ValidationIssue> CheckPath(WorldHierarchy hierarchy, VmElement owner, HierarchyGuid? guid, string slot) {
		if (guid == null || !guid.IsHierarchy) yield break;
		var ids = guid.Elements.Select(e => e.Id).ToList();
		if (!hierarchy.IsRegistrable(ids))
			yield return Warning(owner, $"Hierarchy guid '{guid.Write()}' ({slot}) is not a path the engine's hierarchy builder produces from HierarchyScenesStructure; GetWorldHierarhyObjectByGuid would return nothing.");
	}

	/// <summary>Nodes at which an edge closes a cycle (iterative three-colour DFS).</summary>
	private static List<ulong> FindCycleNodes(Dictionary<ulong, Dictionary<GameData.VirtualMachineElements.Enums.ChildContainerType, ulong[]>> structure) {
		var colour = new Dictionary<ulong, byte>(); // 1 = on stack, 2 = done
		var result = new List<ulong>();
		foreach (var start in structure.Keys) {
			if (colour.ContainsKey(start)) continue;
			var stack = new Stack<(ulong Node, IEnumerator<ulong> Kids)>();
			colour[start] = 1;
			stack.Push((start, Kids(structure, start).GetEnumerator()));
			while (stack.Count > 0) {
				var (node, kids) = stack.Peek();
				if (kids.MoveNext()) {
					var child = kids.Current;
					if (!colour.TryGetValue(child, out var c)) {
						colour[child] = 1;
						stack.Push((child, Kids(structure, child).GetEnumerator()));
					} else if (c == 1) {
						result.Add(child);
					}
				} else {
					colour[node] = 2;
					stack.Pop();
				}
			}
		}
		return result;
	}

	private static IEnumerable<ulong> Kids(Dictionary<ulong, Dictionary<GameData.VirtualMachineElements.Enums.ChildContainerType, ulong[]>> structure, ulong node) {
		if (!structure.TryGetValue(node, out var byKind)) yield break;
		foreach (var ids in byKind.Values)
			foreach (var id in ids)
				yield return id;
	}

	private static string Describe(VirtualMachine vm, ulong id) =>
		vm.ElementsById.TryGetValue(id, out var e) && e is INamedElement n ? $"'{n.Name}' ({id})" : id.ToString();
}
