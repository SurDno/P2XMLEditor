using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// A speech's replies must be listed in strictly increasing OrderIndex.
///
/// Modelled on <c>VMSpeech.OnAfterLoad</c>, which calls
/// <c>VMBaseObjectUtility.CheckOrders(exitPoints)</c> on the replies in the order they are
/// listed and logs "Speech line id={0} has invalid replyes ordering" when any reply's Order is
/// not less than the next one's (duplicates included).
///
/// The shipped Release corpora (PathologicSandbox, MarbleNest, both intros) have no speech that trips this.
/// </summary>
public class SpeechReplyOrderCheck : VmCheck {
	public override string Name => "Dialogue: speech replies ordered";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var speech in vm.GetElementsByType<Speech>()) {
			var replies = speech.Replies?.Where(r => r != null).ToList();
			if (replies == null || replies.Count < 2) continue;
			for (var i = 0; i < replies.Count - 1; i++) {
				if (replies[i].OrderIndex < replies[i + 1].OrderIndex) continue;
				var orders = string.Join(", ", replies.Select(r => r.OrderIndex));
				yield return Error(speech,
					$"Speech '{speech.Name}' lists replies with OrderIndex {orders}, which is not strictly " +
					"increasing; the engine logs \"has invalid replyes ordering\".");
				break;
			}
		}
	}
}
