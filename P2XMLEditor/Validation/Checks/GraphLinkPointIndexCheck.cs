using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// A link's entry and exit indices must name a point the nodes at its ends actually have.
///
/// Entry side, modelled on the engine:
/// * <c>FSMGraphManager.MoveIntoState</c> (and the same code in <c>FSMTalkingManager</c>) logs
///   "Invalid entry point index at move to {state} state" and does not enter the state when
///   <c>destEntryPoint &lt; 0 || destEntryPoint &gt;= newState.EntryPoints.Count</c>.
/// * <c>VMState.GetLocalContextVariables</c> logs "Wrong entry point index" for every input link
///   whose DestEntryPoint is outside the node's own EntryPoints.
/// * A link into a graph or talking is routed by <c>MoveIntoSubGraph</c> to
///   <c>MoveIntoState(subGraph.InitState, destEntryPoint)</c>, so the same index must also fit
///   the initial state's entry points.
/// A link with no destination is an exit link whose DestEntryPointIndex is an ELinkExitType,
/// not an entry index, so it is skipped.
///
/// Exit side: <c>VMState.GetOutputLinkBySourceExitPointIndex</c> looks a link up by equality with
/// the branch condition / reply index the engine chose, so a link whose index matches no exit
/// listed by <see cref="GraphTopology.ExitsOf"/> is simply never taken. That is dead data rather
/// than a logged error, so it is a warning.
///
/// The shipped Release corpora (PathologicSandbox, MarbleNest) have no link that trips any of these.
/// </summary>
public class GraphLinkPointIndexCheck : VmCheck {
	public override string Name => "FSM: link entry/exit point index in range";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var link in vm.GetElementsByType<GraphLink>()) {
			var dest = link.Destination?.Element;
			if (dest != null && dest is not IPlaceholder) {
				var count = GraphTopology.EntryPointsOf(dest).Count;
				var index = link.DestEntryPointIndex;
				if (index < 0 || index >= count) {
					yield return Error(link,
						$"Link '{link.Name}' enters '{GraphTopology.NameOf(dest)}' at entry point {index}, " +
						$"but it has {count} entry point(s); the engine logs \"Invalid entry point index at move to\" " +
						"and does not enter the state.");
				} else if (link.Enabled && GraphTopology.IsContainer(dest)
						&& !(dest is Graph { SubstituteGraph: not null })) {
					var init = GraphTopology.NodesOf(dest).FirstOrDefault(GraphTopology.IsInitial);
					if (init != null && init is not IPlaceholder) {
						var initCount = GraphTopology.EntryPointsOf(init).Count;
						if (index >= initCount) {
							yield return Error(link,
								$"Link '{link.Name}' enters '{GraphTopology.NameOf(dest)}' at entry point {index}, " +
								$"which is passed on to its initial node '{GraphTopology.NameOf(init)}' that has only " +
								$"{initCount} entry point(s); the engine logs \"Invalid entry point index at move to\".");
						}
					}
				}
			}

			var source = link.Source?.Element;
			if (source != null && source is not IPlaceholder) {
				var exits = GraphTopology.ExitsOf(source);
				var exitIndex = link.SourceExitPointIndex;
				if (!exits.Any(e => e.Index == exitIndex)) {
					var valid = string.Join(", ", exits.Select(e => e.Index));
					yield return Warning(link,
						$"Link '{link.Name}' leaves '{GraphTopology.NameOf(source)}' by exit {exitIndex}, " +
						$"which it does not have (valid: {valid}); the engine never takes this link.");
				}
			}
		}
	}
}
