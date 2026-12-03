using System;
using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models DynamicEvent.InitCustomEvent / DynamicEventBody.Init. Only manual events get a custom
/// event body (non-manual ones are registered as engine API events and ignore these fields):
/// <list type="bullet">
/// <item>Condition: a null Condition logs "Invalid dynamic event body" and the event never fires.</item>
/// <item>ParamChange: EventParameter is dereferenced (BaseGuid); null throws "Cannot create event body".</item>
/// <item>Time: an absolute game timer is started at EventTime; a zero/negative time is suspicious.</item>
/// <item>GameTimeContext must name a GameMode (VMEvent reads it as a reference to IGameMode).</item>
/// </list>
/// </summary>
public class EventRaisingConfigCheck : VmCheck {
	public override string Name => "Events: raising configuration";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var gameModeIds = new HashSet<ulong>(vm.GetElementsByType<GameMode>().Select(g => g.Id));

		foreach (var ev in vm.GetElementsByType<Event>()) {
			if (!string.IsNullOrWhiteSpace(ev.GameTimeContext) &&
			    (!ulong.TryParse(ev.GameTimeContext.Trim(), out var gtcId) || !gameModeIds.Contains(gtcId)))
				yield return Error(ev,
					$"Event '{ev.Name}' has GameTimeContext '{ev.GameTimeContext}' which is not a GameMode.");

			if (!ev.Manual) continue;

			switch (ev.EventRaisingType) {
				case EventRaisingType.Condition:
					if (ev.Condition == null)
						yield return Error(ev,
							$"Condition-raised event '{ev.Name}' has no Condition; the engine logs an invalid event body and it never fires.");
					break;
				case EventRaisingType.ParamChange:
					if (ev.EventParameter == null)
						yield return Error(ev,
							$"Param-change event '{ev.Name}' has no EventParameter; the engine fails to create its event body.");
					break;
				case EventRaisingType.Time:
					if (ev.EventTime <= TimeSpan.Zero)
						yield return Warning(ev,
							$"Time-raised event '{ev.Name}' has a zero or negative EventTime.");
					break;
			}
			// Fields not used by the raising type (e.g. a Condition on a Time event) are silently
			// ignored by the engine; vanilla data has hundreds of these, so they are not reported.
		}
	}
}
