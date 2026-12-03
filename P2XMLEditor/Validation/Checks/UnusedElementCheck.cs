using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Probably-dead content, found through the reverse reference index
/// (<see cref="VirtualMachine.GetReferrers"/>). A referrer only counts as a use when it is not
/// structural: the element's own parent/owner (which lists it), anything nested inside the element
/// itself (its params, components, graphs…) and user comments are ignored. Everything here is Info:
/// the engine can still reach some things by name or from outside the VM, so these are hints.
///
/// Categories and what is excluded as engine-reachable:
/// * Custom parameters (holder.CustomParams) never read or written. Implicit parameters (engine
///   generated), dotted "Component.Property" names and keys that are also standard params are
///   skipped. Derived objects carry their own copy of an inherited parameter under the same name and
///   scripts may address either copy, so a name is only reported when no parameter of that name is
///   used anywhere.
/// * Manual events (raised by scripts) that nothing raises or links to. Engine events (Manual=False)
///   are never reported; the same per-name rule as parameters applies to inherited copies.
/// * GameStrings nothing names (demo mind map TextObjects count as a use).
/// * Samples no script, parameter or content names; GameRoot.Samples is the catalogue of every
///   sample and is not a use.
/// * Blueprints nobody inherits, instantiates or names (GameRoot's engine GUID tables count as a use).
/// * Quests with no StartEvent that nothing names (a StartEvent is raised by the engine).
/// * Mind maps not listed in GameRoot.LogicMaps (the engine loads those) and named by nothing.
///
/// Release corpora (python estimate over the XML, same rules):
///   PathologicSandbox: params 408/3461, manual events 203/2033, GameStrings 1841/21017,
///     samples 778/1643, blueprints 0/36, quests 0/473, mind maps 0/8.
///   MarbleNest: params 157/496, events 19/239, GameStrings 1545/4217, samples 1354/1642,
///     blueprints 0/14, quests 0/63, mind maps 0/1.
///   HaruspexIntro: params 12/75, events 21/49, GameStrings 251/535, samples 1576/1642, rest 0.
///   PlagueIntro: params 2/41, events 0/8, GameStrings 284/541, samples 1585/1642, rest 0.
/// </summary>
public sealed class UnusedElementCheck : VmCheck {
	public override string Name => "Unused: probably dead content";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var all = vm.AllElements();
		var issues = new List<ValidationIssue>();

		// --- Custom parameters ---
		var customParams = new List<Parameter>();
		foreach (var holder in all.OfType<ParameterHolder>()) {
			if (holder is IPlaceholder || holder.CustomParams == null) continue;
			foreach (var (key, p) in holder.CustomParams) {
				if (p == null || p.Implicit || string.IsNullOrEmpty(p.Name) || p.Name.Contains('.')) continue;
				if (holder.StandartParams != null && holder.StandartParams.ContainsKey(key)) continue;
				customParams.Add(p);
			}
		}
		var usedParamNames = new HashSet<string>(customParams.Where(p => IsUsed(p, vm)).Select(p => p.Name));
		foreach (var p in customParams) {
			if (usedParamNames.Contains(p.Name)) continue;
			issues.Add(Info(p,
				$"Custom parameter '{p.Name}' on '{HolderName(p.Parent?.Element)}' is never read or written."));
		}

		// --- Manual events ---
		var manualEvents = all.OfType<Event>().Where(e => e.Manual && e is not IPlaceholder).ToList();
		var usedEventNames = new HashSet<string>(manualEvents.Where(e => IsUsed(e, vm)).Select(e => e.Name ?? ""));
		foreach (var e in manualEvents) {
			if (usedEventNames.Contains(e.Name ?? "")) continue;
			issues.Add(Info(e,
				$"Manual event '{e.Name}' on '{HolderName(e.Parent.Element)}' is never raised nor linked."));
		}

		// --- GameStrings ---
		foreach (var gs in vm.GetElementsByType<GameString>()) {
			if (gs.Parent.Element is MindMap mm && mm.TextObjects != null && mm.TextObjects.Contains(gs)) continue;
			if (IsUsed(gs, vm)) continue;
			issues.Add(Info(gs, $"GameString {gs.Id} is not referenced by anything."));
		}

		// --- Samples ---
		foreach (var s in vm.GetElementsByType<Sample>()) {
			if (IsUsed(s, vm, ignoreGameRoot: true)) continue;
			issues.Add(Info(s, $"Sample {s.Id} ({s.SampleType}{(s.Name != null ? ", " + s.Name : "")}) is not used."));
		}

		// --- Blueprints ---
		foreach (var bp in vm.GetElementsByType<Blueprint>()) {
			if (IsUsed(bp, vm)) continue;
			issues.Add(Info(bp, $"Blueprint '{bp.Name}' is never inherited, instantiated or referenced."));
		}

		// --- Quests ---
		foreach (var q in vm.GetElementsByType<Quest>()) {
			if (q.StartEvent != null || IsUsed(q, vm)) continue;
			issues.Add(Info(q, $"Quest '{q.Name}' has no start event and is not referenced by anything."));
		}

		// --- Mind maps ---
		var listedMaps = new HashSet<MindMap>(vm.GetElementsByType<GameRoot>()
			.SelectMany(gr => gr.LogicMaps ?? []).Where(m => m != null));
		foreach (var mm in vm.GetElementsByType<MindMap>()) {
			if (listedMaps.Contains(mm) || IsUsed(mm, vm, ignoreGameRoot: true)) continue;
			issues.Add(Info(mm, $"Mind map '{mm.Name}' is not listed in GameRoot and not referenced by anything."));
		}

		return issues;
	}

	private static string HolderName(VmElement? e) => e switch {
		ParameterHolder ph => ph.Name,
		FunctionalComponent fc => fc.Parent?.Name ?? "?",
		_ => e?.Id.ToString() ?? "?"
	};

	/// <summary>True when some referrer is a real use: not the target's owner, not nested inside
	/// the target, not a user comment and (optionally) not the GameRoot.</summary>
	private static bool IsUsed(VmElement target, VirtualMachine vm, bool ignoreGameRoot = false) {
		var owner = OwnerOf(target);
		foreach (var r in vm.GetReferrers(target.Id)) {
			if (r is UserComment) continue;
			if (ReferenceEquals(r, owner)) continue;
			if (ignoreGameRoot && r is GameRoot) continue;
			if (IsInside(r, target)) continue;
			return true;
		}
		return false;
	}

	private static bool IsInside(VmElement r, VmElement target) {
		var cur = OwnerOf(r);
		for (var depth = 0; cur != null && depth < 64; depth++) {
			if (ReferenceEquals(cur, target)) return true;
			cur = OwnerOf(cur);
		}
		return false;
	}

	/// <summary>The structural parent of an element, where the data records one.</summary>
	private static VmElement? OwnerOf(VmElement e) => e switch {
		Parameter p => p.Parent?.Element,
		Event ev => ev.Parent.Element,
		FunctionalComponent fc => fc.Parent,
		ParameterHolder ph => ph.Parent,
		Graph g => g.Parent.Element ?? g.Owner,
		State s => (VmElement?)s.Parent ?? s.Owner,
		Branch b => b.Parent.Element ?? b.Owner,
		Talking t => (VmElement?)t.Parent ?? t.Owner.Element,
		Speech sp => (VmElement?)sp.Parent ?? sp.Owner.Element,
		GraphLink gl => gl.Parent.Element,
		EntryPoint ep => ep.Parent?.Element,
		Reply rp => rp.Parent,
		MindMapNode n => n.Parent,
		MindMapLink l => l.Parent,
		MindMapNodeContent c => c.Parent,
		GameString gs => gs.Parent.Element,
		_ => null
	};
}
