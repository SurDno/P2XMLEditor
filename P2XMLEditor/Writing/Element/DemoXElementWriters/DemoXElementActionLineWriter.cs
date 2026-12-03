using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementActionLineWriter : IDemoXElementWriter<ActionLine> {
	public XElement ToXml(ActionLine element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		// 1. Actions.List goes FIRST
		obj.Add(CreateDemoListElementAsLong("Actions", element.Actions?.Select(a => a.Id) ?? []));

		// 2. Comments.List (always present in the corpora, empty) between Actions.List and ActionLineType
		obj.Add(Helper.InnerXmlHelper.CreateInnerListElement("Comments", element.CommentsList));

		obj.Add(new XElement("ActionLineType", element.ActionLineType.Serialize()));

		// ActionLineInfo.List sits between ActionLineType and ActionLoopInfo on every line: the
		// carried values, else the loop bounds for a loop line, else empty.
		obj.Add(CreateDemoListElement("ActionLineInfo", (System.Collections.Generic.IEnumerable<string>?)element.LineInfo
			?? (element.LoopInfo != null
				? new[] { element.LoopInfo.Name.Write(), element.LoopInfo.Start.Write(), element.LoopInfo.End.Write() }
				: null)));

		if (element.LoopInfo != null) {
			var loop = new XElement("ActionLoopInfo",
				settings.StripNames ? null : CreateDemoStringElement("Name", element.LoopInfo.Name.Write()),
				new XElement("Start", element.LoopInfo.Start.Write()),
				new XElement("End", element.LoopInfo.End.Write())
			);
			if (!settings.RemoveDefaultValueTypes || element.LoopInfo.Random != false)
				if (!settings.RemoveDefaultValueTypes || element.LoopInfo.Random) loop.Add(CreateDemoBoolElement("Random", element.LoopInfo.Random));
			obj.Add(loop);
		}

		obj.Add(
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			new XElement("LocalContext", element.LocalContext.Id),
			new XElement("OrderIndex", element.OrderIndex),
			// Always present per Demo format
			new XElement("Enabled", "True"),
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
