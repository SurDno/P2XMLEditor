using System;
using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models how FSMGraphManager subscribes an event link: DynamicFsmUtility.GetEventOwnerDynamicContext
/// resolves the link's EventObject (empty means the graph's own object), then
/// DynamicFSM.GetEventByStaticGuid looks the event up on that object, falling back to
/// VMBlueprint.GetInheritanceMappedEventGuid, which maps an engine event by
/// "&lt;Component&gt;.&lt;Event&gt;" across the class hierarchy. A miss logs "Event subscribing error:
/// event with name ... not found in object" and the link never fires.
/// <list type="bullet">
/// <item>The event must be one of the owner's own events or one of its components' events,
/// inherited ones included (InheritanceInfo, not scene Parent).</item>
/// <item>A non-manual (engine) event must sit on a component the owner actually has
/// (<see cref="ActionScope.ComponentsOf"/>).</item>
/// <item>A SourceParams entry that names a message ("..._message_...") must name one of the
/// link event's messages (VMEventLink reads them from linkEvent.ReturnMessages).</item>
/// </list>
/// Owners named by a parameter, or by an engine-only placeholder, are only known at runtime
/// and are skipped.
/// </summary>
public class EventLinkOwnerCheck : VmCheck {
	public override string Name => "Graph links: event belongs to its owner";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var accessibleCache = new Dictionary<ParameterHolder, HashSet<Event>>();

		foreach (var link in vm.GetElementsByType<GraphLink>()) {
			var ev = link.Event;
			if (ev == null || !vm.ElementsById.ContainsKey(ev.Id)) continue;

			var owner = ResolveOwner(link);
			if (owner != null && owner is not IPlaceholder) {
				if (!accessibleCache.TryGetValue(owner, out var accessible))
					accessibleCache[owner] = accessible = AccessibleEvents(owner, vm);

				if (!accessible.Contains(ev)) {
					var ownerName = Describe(owner);
					if (ev.Manual) {
						yield return Error(link,
							$"Link '{link.Name}' listens for event '{ev.Name}' ({ev.Id}) which is not declared on {ownerName} or its components; the engine cannot subscribe it.");
					} else if (ev.Parent.Element is FunctionalComponent component) {
						var components = ActionScope.ComponentsOf(owner, vm);
						if (!components.Contains(component.Name))
							yield return Error(link,
								$"Link '{link.Name}' listens for engine event '{component.Name}.{ev.Name}' but {ownerName} has no '{component.Name}' component.");
						else if (!accessible.Any(e => !e.Manual && e.Name == ev.Name &&
						                              e.Parent.Element is FunctionalComponent c && c.Name == component.Name))
							yield return Error(link,
								$"Link '{link.Name}' listens for engine event '{component.Name}.{ev.Name}' ({ev.Id}) which {ownerName} does not declare.");
					}
				}
			}

			foreach (var issue in CheckSourceParams(link, ev))
				yield return issue;
		}
	}

	private IEnumerable<ValidationIssue> CheckSourceParams(GraphLink link, Event ev) {
		if (link.SourceParams is not { Count: > 0 } parms) yield break;
		var names = new HashSet<string>(ev.Messages.Select(m => m.Name), StringComparer.Ordinal);
		for (var i = 0; i < parms.Count; i++) {
			var raw = parms[i];
			if (string.IsNullOrEmpty(raw) || !raw.Contains("_message_")) continue;
			var sep = raw.LastIndexOf('%');
			var reference = sep >= 0 ? raw[(sep + 1)..] : raw;
			if (!names.Contains(reference))
				yield return Error(link,
					$"Link '{link.Name}' source param {i} references message '{reference}', which is not a message of event '{ev.Name}' ({ev.Id}).");
		}
	}

	/// <summary>The object whose event the link subscribes to, or null when only known at runtime.</summary>
	private static ParameterHolder? ResolveOwner(GraphLink link) {
		if (link.EventObject is not { } eo) return GraphOwner(link.Parent.Element);
		return eo.Kind switch {
			EventOwnerKind.Holder => eo.Holder,
			EventOwnerKind.Hierarchy => eo.Hierarchy is { Elements.Count: > 0 } h
				? h.Elements[^1].Element as ParameterHolder
				: null,
			_ => null
		};
	}

	private static ParameterHolder? GraphOwner(VmElement? parent) => parent switch {
		Graph g => g.Owner,
		Talking t => t.Owner.Element as ParameterHolder,
		_ => null
	};

	private static HashSet<Event> AccessibleEvents(ParameterHolder target, VirtualMachine vm) {
		var events = new HashSet<Event>();
		var visited = new HashSet<ParameterHolder>();
		var pending = new Stack<ParameterHolder>();
		pending.Push(target);
		while (pending.Count > 0) {
			var holder = pending.Pop();
			if (!visited.Add(holder)) continue;
			foreach (var e in holder.Events ?? []) events.Add(e);
			foreach (var component in holder.FunctionalComponents ?? [])
				foreach (var e in component.Events ?? [])
					events.Add(e);
			foreach (var prototype in holder.InheritanceInfo ?? [])
				if (ulong.TryParse(prototype, out var id) &&
				    vm.GetNullableElement<ParameterHolder>(id) is { } inherited)
					pending.Push(inherited);
		}
		return events;
	}

	private static string Describe(ParameterHolder holder) => $"object {holder.Id}";
}
