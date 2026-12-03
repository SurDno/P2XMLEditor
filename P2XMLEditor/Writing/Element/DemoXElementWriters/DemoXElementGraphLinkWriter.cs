using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementGraphLinkWriter : IDemoXElementWriter<GraphLink> {
	public XElement ToXml(GraphLink element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		// Event, Source and Destination are absent in the real files when unset, and the loader
		// reads any present one back as an element id — so a written 0 never round-tripped.
		if (element.Event != null) obj.Add(new XElement("Event", element.Event.Id));
		obj.Add(
			new XElement("EventObject", element.EventObject?.Write() ?? "%"),
			new XElement("SourceExitPointIndex", element.SourceExitPointIndex),
			new XElement("DestEntryPointIndex", element.DestEntryPointIndex),
			CreateGraphPointElement("FreePoint", element.FreePoint)
		);

		// The arguments the link carries into what it enters. The loader read them; the writer left
		// them out, so a link came back with none — every argument on it lost across a save.
		obj.Add(CreateDemoListElement("SourceParams", element.SourceParams ?? []));
		if (element.Source != null) obj.Add(new XElement("Source", element.Source.Value.Id));
		if (element.Destination != null) obj.Add(new XElement("Destination", element.Destination.Value.Id));

		if (!settings.RemoveDefaultValueTypes || !element.Enabled) obj.Add(CreateDemoBoolElement("Enabled", element.Enabled));

		obj.Add(
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			new XElement("Parent", element.Parent.Id),
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
