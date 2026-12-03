using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.AlphaXElementWriters;

public class AlphaXElementConditionWriter : IAlphaXElementWriter<Condition> {
	public XElement ToXml(Condition element, WriterSettings settings) {
		var obj = new XElement("object");

		obj.Add(CreateDemoListElementAsLong("Predicates", element.Predicates.Select(p => p.Id)));
		
		obj.Add(
			new XElement("Operation", element.Operation.Serialize()),
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			element.RawConditionType != null ? new XElement("ConditionType", element.RawConditionType) : null,
			new XElement("OrderIndex", element.OrderIndex),
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
