using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Mind map (logic map) structure, modelled on the engine's dynamic mind map loading:
/// * <c>DynamicMindMap.LoadLinks</c> logs "Mind map link {0} source/destination not defined at mind
///   map {1}" for a link with no source/destination, and "invalid mm link source/destination id"
///   when the node was not registered as a mind map object, so the link is dropped. Nodes are
///   registered per loaded map, so an end in another map only works if that map happens to be
///   loaded; that is reported as a warning.
/// * <c>DynamicMindMapNodeContent</c> casts <c>ContentCondition</c> to <c>VMPartCondition</c> to
///   build the activation event, so content without a condition never activates (error).
///   Content without description text shows an empty entry (warning).
/// * A content picture is resolved with <c>TemplateService.GetTemplate&lt;IMMPlaceholder&gt;</c> on
///   the sample's engine GUID ("Mindmap placeholder with guid={0} not found"), so the sample must
///   be of type <see cref="SampleType.MindMapPicture"/>. A missing picture is allowed.
/// Node types are not constrained: the engine maps Initial and Mission alike to MMNodeKind.Mission.
/// The shipped Release corpora (PathologicSandbox, MarbleNest) trip none of these.
/// </summary>
public class MindMapCheck : VmCheck {
	public override string Name => "Mind map: links and node content";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var link in vm.GetElementsByType<MindMapLink>()) {
			var mapName = link.Parent?.Name ?? "?";
			if (link.Source == null) {
				yield return Error(link,
					$"Mind map link {link.Id} has no source in mind map '{mapName}'; the engine logs " +
					"\"Mind map link source not defined\" and drops the link.");
			} else if (link.Parent != null && link.Source.Parent != link.Parent) {
				yield return Warning(link,
					$"Mind map link {link.Id} in '{mapName}' starts at node '{link.Source.Name}' of another mind map " +
					$"('{link.Source.Parent?.Name}'); the engine drops it unless that map is loaded.");
			}
			if (link.Destination == null) {
				yield return Error(link,
					$"Mind map link {link.Id} has no destination in mind map '{mapName}'; the engine logs " +
					"\"Mind map link destination not defined\" and drops the link.");
			} else if (link.Parent != null && link.Destination.Parent != link.Parent) {
				yield return Warning(link,
					$"Mind map link {link.Id} in '{mapName}' ends at node '{link.Destination.Name}' of another mind map " +
					$"('{link.Destination.Parent?.Name}'); the engine drops it unless that map is loaded.");
			}
		}

		foreach (var content in vm.GetElementsByType<MindMapNodeContent>()) {
			var nodeName = content.Parent?.Name ?? "?";
			if (content.ContentCondition == null) {
				yield return Error(content,
					$"Content #{content.Number} of mind map node '{nodeName}' has no condition; the engine " +
					"cannot build its activation event, so it never becomes active.");
			}
			if (content.ContentDescriptionText == null) {
				yield return Warning(content,
					$"Content #{content.Number} of mind map node '{nodeName}' has no description text.");
			}
			var pic = content.ContentPicture;
			if (pic != null && pic.SampleType != SampleType.MindMapPicture) {
				yield return Error(content,
					$"Content #{content.Number} of mind map node '{nodeName}' uses sample {pic.Id} of type " +
					$"{pic.SampleType} as its picture; the engine looks it up as a mind map placeholder and logs " +
					"\"Mindmap placeholder with guid not found\".");
			}
		}
	}
}
