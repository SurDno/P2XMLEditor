using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using static P2XMLEditor.Helper.XmlParsingHelper;

namespace P2XMLEditor.Writing.Element.ReleaseXElementWriters;

public class ReleaseXElementGameObjectWriter : ReleaseXElementParameterHolderWriter<GameObject> {
	public override XElement ToXml(GameObject element, WriterSettings settings) {
		var xElement = base.ToXml(element, settings);
		
		// Reverse order here since we're using AddFirst.
		if (!settings.RemoveDefaultValueTypes || element.Instantiated)
			xElement.AddFirst(CreateBoolElement("Instantiated", element.Instantiated));
		// Every Release game object carries all three, self-closing when empty.
		xElement.AddFirst(CreateSelfClosingElement("EngineBaseTemplateID", element.EngineBaseTemplateId));
		xElement.AddFirst(CreateSelfClosingElement("EngineTemplateID", element.EngineTemplateId));
		xElement.AddFirst(CreateSelfClosingElement("WorldPositionGuid", element.WorldPositionGuid));
		return EnsureFullClosingTag(xElement);
	}
}
