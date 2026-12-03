using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models how the engine loads blueprint inheritance (VMBlueprint.InheritanceInfo → baseBlueprints):
/// <list type="bullet">
/// <item>Every base is cast to VMBlueprint (GetAllFunctionalComponents, GetClassHierarchy,
/// CustomEvents), so a base that is missing, a placeholder or the GameRoot breaks loading.</item>
/// <item>IsDerivedFrom / GetClassHierarchy / GetAllFunctionalComponents recurse with no visited
/// set, so an inheritance cycle is unbounded recursion.</item>
/// <item>MakeInheritanceMapping walks the class hierarchy with repeats; a base reached twice
/// (duplicate InheritanceInfo entry, or a diamond) whose component the derived object redeclares
/// maps the same event twice: "Inheritance mapped event with id=... is dublicated".</item>
/// <item>FiniteStateMachine.GetSubGraphStructure dereferences baseBlueprints[i].StateGraph without
/// a null check, so a base without an EventGraph throws when the derived graph is enumerated.</item>
/// <item>MergeContextParams appends base params then own params without de-duplicating by name,
/// so a derived custom param shadowing a base one of a different type is ambiguous.</item>
/// <item>A redeclared component overrides by name (MergeComponents/MergeInheritedComponents); base
/// events are remapped to the derived component's events by "Component.Event" name, so a
/// redeclaration lacking one of the base's events leaves base-graph links to it unmapped.</item>
/// </list>
/// </summary>
public sealed class InheritanceCheck : VmCheck {
	public override string Name => "Inheritance: base blueprints load and merge";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var holders = vm.AllElements().OfType<ParameterHolder>()
			.Where(h => h is not IPlaceholder).ToList();

		foreach (var holder in holders) {
			var inheritance = holder.InheritanceInfo;
			if (inheritance == null || inheritance.Count == 0) continue;

			var bases = new List<ParameterHolder>();
			var seenIds = new HashSet<string>();
			foreach (var raw in inheritance) {
				if (!seenIds.Add(raw)) {
					yield return Warning(holder, $"InheritanceInfo lists base '{raw}' more than once; the engine walks it twice and logs duplicated inheritance-mapped events.");
					continue;
				}
				var resolved = Resolve(vm, raw);
				if (resolved == null) {
					yield return Error(holder, $"InheritanceInfo base '{raw}' does not resolve to a loaded blueprint (engine casts every base to VMBlueprint).");
					continue;
				}
				if (resolved is GameRoot) {
					yield return Error(holder, $"InheritanceInfo base '{resolved.Name}' is the GameRoot, which is not a VMBlueprint.");
					continue;
				}
				if (ReferenceEquals(resolved, holder)) {
					yield return Error(holder, "Object lists itself in InheritanceInfo (infinite recursion in IsDerivedFrom/GetClassHierarchy).");
					continue;
				}
				bases.Add(resolved);
				if (resolved.EventGraph == null)
					yield return Warning(holder, $"Base '{resolved.Name}' has no EventGraph; the engine's GetSubGraphStructure dereferences each base's StateGraph unchecked.");
			}

			if (ReachesSelf(vm, holder)) {
				yield return Error(holder, "Inheritance cycle: this object is (indirectly) its own base; engine hierarchy walks recurse forever.");
				continue;
			}

			// Class hierarchy with repeats, as VMBlueprint.GetClassHierarchy yields it.
			var hierarchy = new List<ParameterHolder>();
			CollectHierarchy(vm, holder, hierarchy, 0);

			var ownComponents = new Dictionary<string, FunctionalComponent>();
			foreach (var fc in holder.FunctionalComponents ?? [])
				if (fc?.Name != null && !ownComponents.ContainsKey(fc.Name))
					ownComponents[fc.Name] = fc;
			var ownEventComponents = ownComponents.Where(kv => (kv.Value.Events?.Count ?? 0) > 0)
				.Select(kv => kv.Key).ToHashSet();

			foreach (var group in hierarchy.GroupBy(h => h)) {
				var ancestor = group.Key;
				// Repeats caused by a duplicate direct entry were already reported above.
				if (group.Count() > 1 && inheritance.Count == seenIds.Count &&
					(ancestor.FunctionalComponents ?? []).Any(c => c?.Name != null && ownEventComponents.Contains(c.Name))) {
					yield return Warning(holder, $"Ancestor '{ancestor.Name}' is reached {group.Count()} times through InheritanceInfo and shares components with this object; the engine logs duplicated inheritance-mapped events.");
				}
			}

			foreach (var ancestor in hierarchy.Distinct()) {
				if (holder.CustomParams != null && ancestor.CustomParams != null) {
					foreach (var (key, param) in holder.CustomParams) {
						if (param == null || !ancestor.CustomParams.TryGetValue(key, out var baseParam) || baseParam == null) continue;
						if (param.Type != baseParam.Type)
							yield return Warning(param, $"Custom param '{key}' is {param.Type} here but {baseParam.Type} on base '{ancestor.Name}'; the engine merges both into one param list.");
					}
				}
			}

			foreach (var b in bases) {
				foreach (var baseComp in b.FunctionalComponents ?? []) {
					if (baseComp?.Name == null || !ownComponents.TryGetValue(baseComp.Name, out var own)) continue;
					if (own.Main != baseComp.Main)
						yield return Warning(own, $"Component '{own.Name}' is redeclared with Main={own.Main} but base '{b.Name}' declares Main={baseComp.Main}.");
					var ownEvents = (own.Events ?? []).Where(e => e != null).Select(e => e.Name).ToHashSet();
					foreach (var ev in baseComp.Events ?? []) {
						if (ev?.Name != null && !ownEvents.Contains(ev.Name))
							yield return Warning(own, $"Component '{own.Name}' redeclares base '{b.Name}''s component but lacks its event '{ev.Name}'; base event links to it are not inheritance-mapped.");
					}
				}
			}
		}
	}

	private static ParameterHolder? Resolve(VirtualMachine vm, string raw) {
		if (!ulong.TryParse(raw, out var id)) return null;
		return vm.GetNullableElement(id) is ParameterHolder h and not IPlaceholder ? h : null;
	}

	private static bool ReachesSelf(VirtualMachine vm, ParameterHolder start) {
		var visited = new HashSet<ParameterHolder>();
		var pending = new Stack<ParameterHolder>();
		foreach (var raw in start.InheritanceInfo ?? [])
			if (Resolve(vm, raw) is { } b) pending.Push(b);
		while (pending.Count > 0) {
			var h = pending.Pop();
			if (ReferenceEquals(h, start)) return true;
			if (!visited.Add(h)) continue;
			foreach (var raw in h.InheritanceInfo ?? [])
				if (Resolve(vm, raw) is { } b) pending.Push(b);
		}
		return false;
	}

	private static void CollectHierarchy(VirtualMachine vm, ParameterHolder holder, List<ParameterHolder> into, int depth) {
		if (depth > 64) return;
		foreach (var raw in holder.InheritanceInfo ?? []) {
			if (Resolve(vm, raw) is not { } b || b is GameRoot) continue;
			into.Add(b);
			CollectHierarchy(vm, b, into, depth + 1);
		}
	}
}
