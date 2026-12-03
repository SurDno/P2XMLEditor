using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.Logging;
using P2XMLEditor.Helper;
using P2XMLEditor.Parsing.Helpers;
using P2XMLEditor.Parsing.RawData;
using static P2XMLEditor.Parsing.Helpers.XElementExtensions;

namespace P2XMLEditor.Parsing.Element.DemoXElementParsers;

public class DemoXElementActionLineLoader : IParser<RawActionLineData> {
	private const string LoopInfoSeparator = "NEXT&LOOP&PARAM";
	
	[PerformanceLogHook]
	public void ProcessFile(string filePath, List<RawActionLineData> raws) {
		using var xr = XmlReaderExtensions.InitializeFullFileReader(filePath);

		xr.MoveToContent();
		xr.ReadStartElement();
		
		while (xr.NodeType == XmlNodeType.Element) {
			var element = (XElement)XNode.ReadFrom(xr);
			var id = ulong.Parse(element.Attribute("id")!.Value);

			var raw = new RawActionLineData {
				Id = id,
				ActionIds = ParseDemoListAsUlong(element, "Actions").ToArray(),
				ActionLineType = element.Element("ActionLineType")!.Value.Deserialize<ActionLineType>(),
				LineInfo = element.Element("ActionLineInfo.List") != null ? ParseDemoList(element, "ActionLineInfo").ToArray() : null,
				Name = element.Element("Name")?.Value ?? "",
				LocalContextId = ulong.Parse(element.Element("LocalContext")!.Value),
				OrderIndex = int.Parse(element.Element("OrderIndex")!.Value)
			};
			raw.CommentsList = Helper.InnerXmlHelper.ReadInnerList(element, "Comments");

			// ActionLoopInfo is a single text value on every line: "name<sep>start<sep>end" with
			// <sep> = "NEXT&LOOP&PARAM" on loop lines, whitespace-only on the rest. No Random flag.
			var loopText = element.Element("ActionLoopInfo")?.Value.Trim();
			if (!string.IsNullOrEmpty(loopText)) {
				var parts = loopText.Split(LoopInfoSeparator);
				raw.LoopInfoName = parts[0];
				raw.LoopInfoStart = parts.Length > 1 ? parts[1] : null;
				raw.LoopInfoEnd = parts.Length > 2 ? parts[2] : null;
			}

			raws.Add(raw);
		}
	}
}
