using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Branch rules from the engine's VMBranch / FSMGraphManager:
/// <list type="bullet">
/// <item>A branch has BranchConditions.Count + 1 exits (VMBranch.GetExitPointsCount); an output
/// link whose SourceExitPointIndex is outside that range is never taken.</item>
/// <item>Min/Max branches cast every condition to VMPartCondition and read FirstExpression
/// (ProcessMinMaxBranch): a full Condition there is an invalid cast, a missing expression logs
/// "MinMax branch ... expression not defined".</item>
/// <item>Message-cast branches resolve each BranchVariantInfo against message context variables
/// (LoadMessageCastInfo): an unresolved one logs "Branch variant info ... not loaded".</item>
/// </list>
/// </summary>
public sealed class BranchRulesCheck : VmCheck {
	public override string Name => "FSM: branch type rules";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var branch in vm.ElementsByType[typeof(Branch)].OfType<Branch>()) {
			var conds = branch.BranchConditions ?? [];
			var exits = conds.Count + 1;

			foreach (var link in branch.OutputLinks ?? []) {
				if (link == null) continue;
				if (link.SourceExitPointIndex < 0 || link.SourceExitPointIndex >= exits)
					yield return Error(link,
						$"Link '{link.Name}' leaves branch '{branch.Name}' from exit {link.SourceExitPointIndex}, " +
						$"but the branch has only {exits} exit(s) ({conds.Count} condition(s) + default); the link is never taken.");
			}

			if (branch.BranchType is BranchType.MinValue or BranchType.MaxValue) {
				for (var i = 0; i < conds.Count; i++) {
					switch (conds[i].Element) {
						case Condition c:
							yield return Error(c,
								$"{branch.BranchType} branch '{branch.Name}' condition #{i} is a compound Condition; " +
								"the engine casts min/max branch conditions to a part condition (invalid cast at runtime).");
							break;
						case PartCondition pc when pc.FirstExpression == null:
							yield return Error(pc,
								$"MinMax branch '{branch.Name}' condition #{i} has no first expression " +
								"(engine logs \"MinMax branch ... expression not defined\").");
							break;
					}
				}
			}

			var infos = branch.BranchVariantInfo ?? [];
			if (branch.BranchType == BranchType.MessageCast) {
				foreach (var info in infos) {
					if (!info.IsResolved)
						yield return Warning(branch,
							$"Message-cast branch '{branch.Name}': variant info '{info.Name}' does not resolve to a message or input parameter " +
							"(engine logs \"Branch variant info ... not loaded\").");
				}
			} else if (infos.Count > 0) {
				yield return Info(branch,
					$"Branch '{branch.Name}' is {branch.BranchType} but has {infos.Count} BranchVariantInfo entr(ies); " +
					"they are only used by message-cast branches.");
			}
		}
	}
}
