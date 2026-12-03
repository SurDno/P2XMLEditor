using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes.Abstract;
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
///  - a hierarchy-guid path the walk never produces, so the engine resolves it to nothing —
///    Warning. Every slot that stores one is checked: action source, event params, target
///    object and target-param context, function arguments, action-line loop info, expression
///    targets and arguments, parameter values, and graph-link event owners and source params.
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

		var issues = new List<ValidationIssue>();
		void Check(VmElement owner, HierarchyGuid? guid, string slot) {
			if (guid == null || !guid.IsHierarchy) return;
			if (!hierarchy.IsRegistrable(guid.Elements.Select(e => e.Id)))
				issues.Add(Warning(owner, $"Hierarchy guid '{guid.Write()}' ({slot}) is not a path the engine's hierarchy builder produces from HierarchyScenesStructure; GetWorldHierarhyObjectByGuid would return nothing."));
		}
		void CheckSource(VmElement owner, ParameterSource? source, string slot) {
			if (source is not { } src) return;
			Check(owner, src.HierarchyReference, slot);
			Check(owner, src.PrefixHierarchy, slot + " prefix");
			if (src.LiteralValue is IHierarchyValue hv) Check(owner, hv.Hierarchy, slot + " value");
		}
		void CheckParamTarget(VmElement owner, ParamTarget? target, string slot) {
			if (target is { } t) Check(owner, t.ContextHierarchy, slot + " context");
		}

		foreach (var action in vm.GetElementsByType<VmAction>()) {
			CheckSource(action, action.Source, "source");
			if (action.EventParams != null)
				for (var i = 0; i < action.EventParams.Count; i++)
					CheckSource(action, action.EventParams[i], $"event param {i + 1}");
			Check(action, action.TargetObject.Hierarchy, "target object");
			CheckParamTarget(action, action.TargetParam, "target param");
			CheckFunction(action, action.Function, Check, CheckSource);
		}

		foreach (var line in vm.GetElementsByType<ActionLine>()) {
			if (line.LoopInfo == null) continue;
			CheckSource(line, line.LoopInfo.Name, "loop list");
			CheckSource(line, line.LoopInfo.Start, "loop start");
			CheckSource(line, line.LoopInfo.End, "loop end");
		}

		foreach (var expression in vm.GetElementsByType<Expression>()) {
			Check(expression, expression.TargetObject.Hierarchy, "target object");
			if (expression.TargetParam is { } tp) {
				Check(expression, tp.LiteralHierarchy, "target param");
				CheckParamTarget(expression, tp.Param, "target param");
			}
			CheckFunction(expression, expression.Function, Check, CheckSource);
		}

		foreach (var parameter in vm.GetElementsByType<Parameter>())
			if (parameter.Value is IHierarchyValue hv)
				Check(parameter, hv.Hierarchy, "value");

		foreach (var link in vm.GetElementsByType<GraphLink>()) {
			Check(link, link.EventObject?.Hierarchy, "event owner");
			if (link.SourceParams == null) continue;
			for (var i = 0; i < link.SourceParams.Count; i++)
				foreach (var part in (link.SourceParams[i] ?? "").Split('%'))
					if (HierarchyGuid.LooksLikeHierarchy(part) && HierarchyGuid.TryParse(part, vm, out var g))
						Check(link, g, $"source param {i + 1}");
		}

		foreach (var issue in issues) yield return issue;
	}

	/// <summary>Every FunctionSourceParam slot of a function — the same enumeration ParameterUsages uses.</summary>
	private static void CheckFunction(VmElement owner, VmFunction? function,
		global::System.Action<VmElement, HierarchyGuid?, string> check,
		global::System.Action<VmElement, ParameterSource?, string> checkSource) {
		if (function == null) return;
		foreach (var property in FunctionSignature.SlotProperties(function.GetType())) {
			ParameterSource? source;
			try { source = FunctionSignature.LiveSource(property, function); }
			catch { continue; }
			checkSource(owner, source, $"{function.Name} {property.Name}");
		}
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
