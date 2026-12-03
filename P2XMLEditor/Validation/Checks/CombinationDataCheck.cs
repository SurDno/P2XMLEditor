using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.Forms.MainForm.Combinations;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models GlobalStorageManager.AddCombinationToStorage and Storage.DoPickUpCombinationByTemplate:
/// - a variant with MinCount &gt; MaxCount logs "Invalid adding combination ..." and aborts the whole combination;
/// - a variant whose template is missing or not a world object (VMWorldObject) is silently skipped;
/// - a referenced object with a Combination component but no CombinationData param logs "Invalid inner combination";
/// - inner combinations recurse; more than 10 levels logs "Items inner combination cycling".
/// A CombinationData param that is not ObjectCombinationDataStruct is ignored by the engine's type check.
/// </summary>
public sealed class CombinationDataCheck : VmCheck {
	private const int EngineMaxDepth = 10;

	public override string Name => "Combination: data valid";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var issues = new List<ValidationIssue>();
		// Edges between combination holders for cycle detection (inner combinations).
		var edges = new Dictionary<ParameterHolder, List<ParameterHolder>>();

		foreach (var holder in vm.AllElements().OfType<ParameterHolder>()) {
			if (holder is IPlaceholder || holder.StandartParams == null) continue;
			if (!holder.StandartParams.TryGetValue(CombinationHelper.CombinationKey, out var param)) continue;

			if (param.Value == null) {
				issues.Add(Error(holder, "CombinationData param has no value; the engine logs \"combination param value not defined\"."));
				continue;
			}
			if (param.Value is not CombinationDataValue combo) {
				issues.Add(Warning(holder, $"CombinationData param has type {param.Value.XmlType}, not ObjectCombinationDataStruct; the engine ignores it."));
				continue;
			}

			var targets = new List<ParameterHolder>();
			edges[holder] = targets;
			var groupIndex = 0;
			foreach (var part in combo.TypedValue) {
				groupIndex++;
				List<CombinationEntry> variants = part switch {
					CombinationGroup g => g.Items,
					CombinationEntry e => new List<CombinationEntry> { e },
					_ => new List<CombinationEntry> { null! }
				};
				foreach (var v in variants)
					CheckVariant(holder, groupIndex, v, variants.Count, targets, issues);
			}
		}

		// Cycle detection over inner combinations: the engine recurses until depth > 10, then logs cycling.
		var state = new Dictionary<ParameterHolder, int>();
		var reported = new HashSet<ParameterHolder>();
		foreach (var start in edges.Keys)
			if (!state.ContainsKey(start)) Dfs(start, edges, state, new List<ParameterHolder>(), reported, issues);

		return issues;
	}

	private void CheckVariant(ParameterHolder holder, int groupIndex, CombinationEntry? v, int variantCount,
		List<ParameterHolder> targets, List<ValidationIssue> issues) {
		if (v == null) {
			issues.Add(Warning(holder, $"Combination element #{groupIndex} contains a variant that could not be parsed."));
			return;
		}
		var target = v.Target.Element;
		var label = target is ParameterHolder tph && target is not IPlaceholder ? $"{tph.Name} ({v.ItemId})" : v.ItemId.ToString();

		if (v.MinAmount > v.MaxAmount)
			issues.Add(Error(holder, $"Combination element #{groupIndex}, variant {label}: min count {v.MinAmount} > max count {v.MaxAmount}; " +
			                         "the engine logs \"Invalid adding combination\" and aborts the rest of the combination."));

		if (v.Weight <= 0 && variantCount > 1)
			issues.Add(Info(holder, $"Combination element #{groupIndex}, variant {label}: weight {v.Weight} means it is (almost) never chosen."));

		if (target is IPlaceholder) {
			issues.Add(Warning(holder, $"Combination element #{groupIndex} references missing object {v.ItemId}; the engine skips it silently."));
			return;
		}
		if (target is not GameObject go) {
			issues.Add(Warning(holder, $"Combination element #{groupIndex} references {target.GetType().Name} {v.ItemId}, which is not a world object; the engine skips it silently."));
			return;
		}

		var hasComponent = go.FunctionalComponents?.Any(c => c.Name == "Combination") == true;
		if (!hasComponent) return;
		if (go.StandartParams == null || !go.StandartParams.TryGetValue(CombinationHelper.CombinationKey, out var inner)) {
			issues.Add(Error(holder, $"Combination element #{groupIndex}: inner combination {label} has a Combination component but no CombinationData param " +
			                         "(engine: \"Invalid inner combination ... combination param not defined\")."));
			return;
		}
		if (inner.Value == null) {
			issues.Add(Error(holder, $"Combination element #{groupIndex}: inner combination {label} has no CombinationData value " +
			                         "(engine: \"Invalid inner combination ... combination param value not defined\")."));
			return;
		}
		if (inner.Value is CombinationDataValue)
			targets.Add(go);
	}

	private void Dfs(ParameterHolder node, Dictionary<ParameterHolder, List<ParameterHolder>> edges,
		Dictionary<ParameterHolder, int> state, List<ParameterHolder> path, HashSet<ParameterHolder> reported,
		List<ValidationIssue> issues) {
		state[node] = 1;
		path.Add(node);
		if (edges.TryGetValue(node, out var next)) {
			foreach (var n in next) {
				if (!state.TryGetValue(n, out var s)) {
					Dfs(n, edges, state, path, reported, issues);
				} else if (s == 1 && reported.Add(n)) {
					var cycle = path.Skip(path.IndexOf(n)).Select(p => p.Name).Append(n.Name);
					issues.Add(Error(n, $"Inner combinations form a cycle ({string.Join(" -> ", cycle)}); the engine recurses past depth {EngineMaxDepth} " +
					                    "and logs \"Items inner combination cycling\"."));
				}
			}
		}
		path.RemoveAt(path.Count - 1);
		state[node] = 2;
	}
}
