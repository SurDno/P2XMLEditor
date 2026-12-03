using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementCustomTypeWriter : IDemoXElementWriter<CustomType> {
	public XElement ToXml(CustomType element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		obj.Add(
			element.ParentType != null ? new XElement("ParentType", element.ParentType) : null,
			element.DefinitionType != null ? new XElement("DefinitionType", element.DefinitionType) : null,
			element.DefinitionData != null ? CreateDemoListElement("DefinitionData", element.DefinitionData) : null,
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			new XElement("Parent", element.Parent.Id),
			element.ParentFolder != null ? new XElement("ParentFolder", element.ParentFolder) : null,
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
