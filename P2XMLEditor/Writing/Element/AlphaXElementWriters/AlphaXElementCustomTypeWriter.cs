using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.AlphaXElementWriters;

public class AlphaXElementCustomTypeWriter : IAlphaXElementWriter<CustomType> {
	public XElement ToXml(CustomType element, WriterSettings settings) {
		var obj = new XElement("object");

		obj.Add(
			CreateDemoVerbatimElement("ParentType", element.ParentType),
			CreateDemoVerbatimElement("DefinitionType", element.DefinitionType),
			element.DefinitionData != null ? CreateDemoListElement("DefinitionData", element.DefinitionData) : null,
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			new XElement("Parent", element.Parent.Id),
			CreateDemoVerbatimElement("ParentFolder", element.ParentFolder),
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
