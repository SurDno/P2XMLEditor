using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.AlphaXElementWriters;

public class AlphaXElementEventWriter : IAlphaXElementWriter<Event> {
	public XElement ToXml(Event element, WriterSettings settings) {
		var obj = new XElement("object");

		obj.Add(CreateDemoVerbatimElement("DisplayName", element.DisplayName));
		obj.Add(CreateDemoVerbatimElement("TimeLinePosition", element.TimeLinePosition));
		obj.Add(CreateDemoVerbatimElement("GameTimeContext", element.GameTimeContext));

		// The demo names this flag "Procedural", which is the tag the loader reads back; the writer
		// wrote "Manual" — the release format's name — so it round-tripped through neither reader.
		if (!settings.RemoveDefaultValueTypes || !element.Manual) obj.Add(CreateDemoBoolElement("Procedural", element.Manual));

		if (element.EventParameter != null)
			obj.Add(new XElement("EventParameter", element.EventParameter.Id));

		obj.Add(new XElement("EventTime", $"{element.EventTime.Days}:{element.EventTime.Hours}:{element.EventTime.Minutes}:{element.EventTime.Seconds}"));

		// Every demo/alpha event carries EventType; MANUAL exactly when the event has a Condition.
		obj.Add(CreateDemoVerbatimElement("EventType", element.EventType ?? (element.Condition != null ? "EVENT_TYPE_MANUAL" : "EVENT_TYPE_STANDART")));
		obj.Add(new XElement("EventRaisingType", element.EventRaisingType.Serialize()));
		if (element.Condition != null)
			obj.Add(new XElement("Condition", element.Condition.Id));

		if (!settings.RemoveDefaultValueTypes || !element.ChangeTo) obj.Add(CreateDemoBoolElement("ChangeTo", element.ChangeTo));

		if (!settings.RemoveDefaultValueTypes || !element.Repeated) obj.Add(CreateDemoBoolElement("Repeated", element.Repeated));

		obj.Add(CreateDemoVerbatimElement("Enabled", element.Enabled ?? "True"));

		if (element.MessagesToWrite.Count > 0) {
			var serialized = string.Join("MESS&PARAM", element.MessagesToWrite.Select(info => {
				var typeWithSuffix = info.Type.Contains('%') ? info.Type : info.Type + "%";
				return $"{info.Name}M&P&PM{typeWithSuffix}M&P&PM{info.Name}";
			}));
			obj.Add(new XElement("MessagesInfo", serialized));
		} else {
			// Alpha writes MessagesInfo on every event, empty when there are none.
			obj.Add(CreateDemoVerbatimElement("MessagesInfo", ""));
		}

		obj.Add(CreateDemoStringElement("Name", element.Name));
		obj.Add(new XElement("Parent", element.Parent.Id));
		obj.Add(CreateDemoVerbatimElement("ParentFolder", element.ParentFolder));

		obj.Add(CreateGuidElement(element.Id));
		return obj;
	}
}
