using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.AlphaXElementWriters;

public class AlphaXElementTalkingWriter : IAlphaXElementWriter<Talking> {
	public XElement ToXml(Talking element, WriterSettings settings) {
		var obj = new XElement("object");

		if (element.SpeechIndexMax != null) obj.Add(new XElement("SpeechIndexMax", element.SpeechIndexMax));
		obj.Add(
			CreateDemoListElementAsLong("States", element.States.Select(s => s.Id)),
			CreateDemoListElementAsLong("EventLinks", element.EventLinks.Select(l => l.Id)),
			new XElement("GraphType", "GRAPH_TYPE_TALKING")
		);
		// Every alpha talking carries InputParamsInfo (empty).
		obj.Add(new XElement("InputParamsInfo", element.InputParamsInfo ?? ""));
		if (element.NotifyUsersInfo != null) obj.Add(CreateDemoListElement("NotifyUsersInfo", element.NotifyUsersInfo));
		obj.Add(CreateDemoListElementAsLong("EntryPoints", element.EntryPoints.Select(e => e.Id)));

		if (!settings.RemoveDefaultValueTypes || element.IgnoreBlock) obj.Add(CreateDemoBoolElement("IgnoreBlock", element.IgnoreBlock));

		obj.Add(new XElement("Owner", element.Owner.Id));
		obj.Add(CreateGraphPointElement("GraphPosition", element.GraphPosition));

		if (element.InputLinks?.Any() == true)
			obj.Add(CreateDemoListElementAsLong("InputLinks", element.InputLinks.Select(l => l.Id)));
		if (element.OutputLinkIds != null) obj.Add(CreateDemoListElementAsLong("OutputLinks", element.OutputLinkIds));

		if (!settings.RemoveDefaultValueTypes || element.Initial) obj.Add(CreateDemoBoolElement("Initial", element.Initial));
		obj.Add(Helper.InnerXmlHelper.CreateInnerListElement("Comments", element.CommentsList ?? ""));

		obj.Add(
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			new XElement("Parent", element.Parent.Id),
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
