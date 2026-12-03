using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models how <c>FSMTalkingManager</c> runs a Talking graph (<c>VMTalkingGraph</c>), which
/// <see cref="FsmReachabilityCheck"/> leaves out:
///
/// * <c>MoveIntoTalking</c> enters <c>InitState</c>, the first node marked Initial. A Talking
///   with nodes but none initial logs "Init state not found" and then "New state not defined":
///   the dialogue cannot start. Error. (A Talking with no nodes is abstract: the engine uses the
///   current talking instead, so it is skipped.)
/// * From there the dialogue only moves along enabled links leaving a node (a speech by the
///   reply's exit index, <c>GetOutputLinkBySourceExitPointIndex</c>). A node none of them reaches
///   from the initial node is never said. Info: vanilla Release has ~74 such nodes (52 speeches
///   and 2 branches in PathologicSandbox, 19 speeches in MarbleNest, 3 in the intros), mostly
///   leftover copies.
/// * A reply with no link, or whose link has no destination, calls <c>StopTalking</c>: that is
///   the normal way a dialogue ends (≈3450 replies in vanilla), so it is not reported.
/// * <c>ProcessSpeech</c> sends the speech with whatever replies are enabled. A speech with no
///   replies at all gives the player nothing to answer and no way to leave. Warning; vanilla: 0.
/// * Default: the last reply marked Default (the loop overwrites the index) is offered only when
///   no other reply is available, and its EnableCondition is not evaluated on that path. More
///   than one Default is a Warning (vanilla: 0); a Default with an EnableCondition is Info
///   (vanilla: 1, MarbleNest).
/// * OnlyOnce cancels a reply as soon as it is shown; OnlyOneReply cancels it when picked. A
///   reply with both flags behaves as OnlyOnce, so OnlyOneReply is redundant. Info; vanilla: 0.
/// </summary>
public sealed class DialogueFlowCheck : VmCheck {
	public override string Name => "Dialogue: talking flow";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var talking in vm.GetElementsByType<Talking>()) {
			if (talking is IPlaceholder) continue;
			var nodes = (talking.States ?? []).Select(s => (VmElement?)s?.Element).Where(n => n != null)
				.Cast<VmElement>().ToList();
			if (nodes.Count == 0) continue;
			var name = GraphTopology.NameOf(talking);

			var init = nodes.FirstOrDefault(GraphTopology.IsInitial);
			if (init == null)
				yield return Error(talking, $"Talking '{name}' has {nodes.Count} node(s) but none is marked initial; "
					+ "the engine reports \"Init state not found\" and the dialogue cannot start.");

			var adjacency = new Dictionary<VmElement, List<VmElement>>();
			foreach (var link in talking.EventLinks ?? []) {
				if (link == null || !link.Enabled) continue;
				var src = link.Source?.Element;
				var dst = link.Destination?.Element;
				if (src == null || dst == null) continue;
				if (!adjacency.TryGetValue(src, out var list)) adjacency[src] = list = [];
				list.Add(dst);
			}

			if (init != null) {
				var reached = new HashSet<VmElement>();
				var stack = new Stack<VmElement>();
				stack.Push(init);
				while (stack.Count > 0) {
					var n = stack.Pop();
					if (!reached.Add(n)) continue;
					if (adjacency.TryGetValue(n, out var next))
						foreach (var m in next) stack.Push(m);
				}
				foreach (var node in nodes) {
					if (reached.Contains(node) || node is IPlaceholder) continue;
					var what = node switch { Speech => "Speech", Branch => "Branch", _ => "State" };
					yield return Info(node, $"{what} '{GraphTopology.NameOf(node)}' in talking '{name}' cannot be "
						+ "reached from the initial node, so it is never said.");
				}
			}

			foreach (var speech in nodes.OfType<Speech>()) {
				if (speech is IPlaceholder) continue;
				var replies = (speech.Replies ?? []).Where(r => r != null).ToList();
				var speechName = GraphTopology.NameOf(speech);
				if (replies.Count == 0) {
					yield return Warning(speech, $"Speech '{speechName}' in talking '{name}' has no replies; the "
						+ "player is shown it with nothing to answer and no way to end the dialogue.");
					continue;
				}

				var defaults = replies.Where(r => r.Default).ToList();
				if (defaults.Count > 1)
					yield return Warning(speech, $"Speech '{speechName}' has {defaults.Count} replies marked Default; "
						+ $"the engine only falls back to the last one ('{defaults[^1].Name}').");

				foreach (var reply in replies) {
					if (reply.Default && reply.EnableCondition != null)
						yield return Info(reply, $"Default reply '{reply.Name}' of speech '{speechName}' has an "
							+ "enable condition, which the engine ignores when it falls back to the default reply.");
					if (reply.OnlyOnce && reply.OnlyOneReply)
						yield return Info(reply, $"Reply '{reply.Name}' of speech '{speechName}' is both OnlyOnce and "
							+ "OnlyOneReply; OnlyOnce already hides it after it is first shown, so OnlyOneReply has no effect.");
				}
			}
		}
	}
}
