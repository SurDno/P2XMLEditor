using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

/// <summary>
/// Writes one comment as the editor stores it: a bare &lt;object&gt; (id lives in the &lt;Guid&gt; child, not
/// an attribute), fields in the order the corpus uses, with the reply link and parent emitted only
/// when present. Parent and reply are written from the raw ids so a comment on an element the demo
/// later cut is preserved exactly rather than dropped.
/// </summary>
public class DemoXElementUserCommentWriter : IDemoXElementWriter<UserComment> {
	public XElement ToXml(UserComment element, WriterSettings settings) {
		return new XElement("object",
			new XElement("CommentText", element.CommentText),
			new XElement("AuthorUserGuid", element.Author),
			element.ReplyToRawId.HasValue ? new XElement("ReplayCommentTo", element.ReplyToRawId.Value) : null,
			new XElement("CreationTime", element.CreationTime),
			new XElement("TextColor", element.TextColor),
			CreateDemoBoolElement("Hidden", element.Hidden),
			CreateDemoBoolElement("Active", element.Active),
			new XElement("NotifyTargetsInfo", string.Join(",", element.NotifyTargets)),
			element.ParentRawId.HasValue ? new XElement("Parent", element.ParentRawId.Value) : null,
			CreateGuidElement(element.Id)
		);
	}
}
