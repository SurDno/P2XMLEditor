using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// An enabled, source-less event link into a procedure graph needs that graph to have at least
/// one output link. FSMGraphManager.ProcessLink calls IsProcedureLink on every such link, and
/// IsProcedureLink reads <c>DestState.OutputLinks[0]</c> without a count check (to see whether the
/// procedure returns to the outer graph, i.e. its first exit has no destination). With no output
/// links that indexer throws, so the event never runs. When the procedure does return properly the
/// engine pushes a local state stack (STATESTACK_TYPE_LOCAL) and pops back on that exit; the
/// "After procedural event ... must be procedure" errors that follow are unreachable from data,
/// since IsProcedureLink already requires the destination to be a procedure graph.
/// </summary>
public sealed class ProcedureCallReturnCheck : VmCheck {
	public override string Name => "FSM: procedure call has a return link";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var link in vm.GetElementsByType<GraphLink>()) {
			if (!link.Enabled || link.Source.HasValue || link.Event == null || !link.Destination.HasValue)
				continue;
			if (link.Destination.Value.Element is not Graph dest || dest.GraphType != GraphType.Procedure)
				continue;
			if (dest.OutputLinks is { Count: > 0 })
				continue;
			yield return Error(link,
				$"Event link '{link.Name}' (event '{link.Event.Name}') calls procedure graph '{dest.Name}', " +
				"which has no output links; the engine indexes its first output link to decide how to " +
				"return and throws, so the event is never handled.");
		}
	}
}
