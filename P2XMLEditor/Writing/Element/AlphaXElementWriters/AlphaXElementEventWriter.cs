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

		if (element.DisplayName != null) obj.Add(new XElement("DisplayName", element.DisplayName));
		if (element.TimeLinePosition != null) obj.Add(new XElement("TimeLinePosition", element.TimeLinePosition));
		obj.Add(CreateDemoStringElement("GameTimeContext", element.GameTimeContext));

		// The demo names this flag "Procedural", which is the tag the loader reads back; the writer
		// wrote "Manual" — the release format's name — so it round-tripped through neither reader.
		if (!settings.RemoveDefaultValueTypes || !element.Manual) obj.Add(CreateDemoBoolElement("Procedural", element.Manual));

		if (element.EventParameter != null)
			obj.Add(new XElement("EventParameter", element.EventParameter.Id));

		obj.Add(new XElement("EventTime", $"{element.EventTime.Days}:{element.EventTime.Hours}:{element.EventTime.Minutes}:{element.EventTime.Seconds}"));

		if (element.EventType != null) obj.Add(new XElement("EventType", element.EventType));
		obj.Add(new XElement("EventRaisingType", element.EventRaisingType.Serialize()));
		if (element.Condition != null)
			obj.Add(new XElement("Condition", element.Condition.Id));

		if (!settings.RemoveDefaultValueTypes || !element.ChangeTo) obj.Add(CreateDemoBoolElement("ChangeTo", element.ChangeTo));

		if (!settings.RemoveDefaultValueTypes || !element.Repeated) obj.Add(CreateDemoBoolElement("Repeated", element.Repeated));

		if (element.Enabled != null) obj.Add(new XElement("Enabled", element.Enabled));

		if (element.MessagesToWrite.Count > 0) {
			var serialized = string.Join("MESS&PARAM", element.MessagesToWrite.Select(info => {
				var typeWithSuffix = info.Type.Contains('%') ? info.Type : info.Type + "%";
				return $"{info.Name}M&P&PM{typeWithSuffix}M&P&PM{info.Name}";
			}));
			obj.Add(new XElement("MessagesInfo", serialized));
		} else {
			// Alpha writes MessagesInfo on every event, empty when there are none.
			obj.Add(new XElement("MessagesInfo", ""));
		}

		obj.Add(CreateDemoStringElement("Name", element.Name));
		obj.Add(new XElement("Parent", element.Parent.Id));
		if (element.ParentFolder != null) obj.Add(new XElement("ParentFolder", element.ParentFolder));

		obj.Add(CreateGuidElement(element.Id));
		return obj;
	}
}
