using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementEventWriter : IDemoXElementWriter<Event> {
	public XElement ToXml(Event element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		if (element.DisplayName != null) obj.Add(new XElement("DisplayName", element.DisplayName));
		if (element.TimeLinePosition != null) obj.Add(new XElement("TimeLinePosition", element.TimeLinePosition));

		obj.Add(new XElement("EventTime", $"{element.EventTime.Days}:{element.EventTime.Hours}:{element.EventTime.Minutes}:{element.EventTime.Seconds}"));

		// The demo names this flag "Procedural", which is the tag the loader reads back; the writer
		// wrote "Manual" — the release format's name — so it round-tripped through neither reader.
		if (!settings.RemoveDefaultValueTypes || !element.Manual) obj.Add(CreateDemoBoolElement("Procedural", element.Manual));

		// Every demo/alpha event carries EventType; MANUAL exactly when the event has a Condition.
		obj.Add(new XElement("EventType", element.EventType ?? (element.Condition != null ? "EVENT_TYPE_MANUAL" : "EVENT_TYPE_STANDART")));
		obj.Add(new XElement("EventRaisingType", element.EventRaisingType.Serialize()));

		if (!settings.RemoveDefaultValueTypes || !element.ChangeTo) obj.Add(CreateDemoBoolElement("ChangeTo", element.ChangeTo));

		if (!settings.RemoveDefaultValueTypes || !element.Repeated) obj.Add(CreateDemoBoolElement("Repeated", element.Repeated));

		obj.Add(new XElement("Enabled", element.Enabled ?? "True"));

		obj.Add(CreateDemoStringElement("GameTimeContext", element.GameTimeContext));
		obj.Add(CreateDemoStringElement("Name", element.Name));
		obj.Add(new XElement("Parent", element.Parent.Id));
		if (element.ParentFolder != null) obj.Add(new XElement("ParentFolder", element.ParentFolder));

		if (element.EventParameter != null)
			obj.Add(new XElement("EventParameter", element.EventParameter.Id));
		if (element.Condition != null)
			obj.Add(new XElement("Condition", element.Condition.Id));

		if (element.MessagesToWrite.Count > 0) {
			var serialized = string.Join("MESS&PARAM", element.MessagesToWrite.Select(info => {
				var typeWithSuffix = info.Type.Contains('%') ? info.Type : info.Type + "%";
				return $"{info.Name}M&P&PM{typeWithSuffix}M&P&PM{info.Name}";
			}));
			obj.Add(new XElement("MessagesInfo", serialized));
		}

		obj.Add(CreateGuidElement(element.Id));
		return obj;
	}
}
