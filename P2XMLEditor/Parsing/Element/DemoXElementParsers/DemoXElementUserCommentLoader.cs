using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using P2XMLEditor.Logging;
using P2XMLEditor.Parsing.Helpers;
using P2XMLEditor.Parsing.RawData;

namespace P2XMLEditor.Parsing.Element.DemoXElementParsers;

/// <summary>
/// Reads the editor's comment store, <c>USERCOMMENT/UserComment.xml</c> — plain (ungzipped) xml,
/// one &lt;object&gt; per comment with the id in a &lt;Guid&gt; child. Only the Sandbox demo ships it, so a
/// missing file is normal and silently skipped.
/// </summary>
public class DemoXElementUserCommentLoader : IParser<RawUserCommentData> {

	[PerformanceLogHook]
	public void ProcessFile(string filePath, List<RawUserCommentData> raws) {
		if (!File.Exists(filePath)) return;

		using var xr = XmlReaderExtensions.InitializeFullFileReader(filePath);
		xr.MoveToContent();
		xr.ReadStartElement();

		while (xr.NodeType == XmlNodeType.Element) {
			var e = (XElement)XNode.ReadFrom(xr);

			var notify = e.Element("NotifyTargetsInfo")?.Value;
			var targets = string.IsNullOrEmpty(notify)
				? null
				: notify.Split(',').Where(s => s.Length > 0).Select(ulong.Parse).ToList();

			raws.Add(new RawUserCommentData {
				Id = ulong.Parse(e.Element("Guid")!.Value),
				CommentText = e.Element("CommentText")?.Value ?? "",
				AuthorUserGuid = ulong.Parse(e.Element("AuthorUserGuid")!.Value),
				CreationTime = e.Element("CreationTime")?.Value ?? "",
				TextColor = e.Element("TextColor")?.Value ?? "",
				Hidden = bool.TryParse(e.Element("Hidden")?.Value, out var h) && h,
				Active = !bool.TryParse(e.Element("Active")?.Value, out var a) || a,
				NotifyTargets = targets,
				ParentId = e.Element("Parent") is { } p ? ulong.Parse(p.Value) : null,
				ReplayCommentToId = e.Element("ReplayCommentTo") is { } r ? ulong.Parse(r.Value) : null
			});
		}
	}
}
