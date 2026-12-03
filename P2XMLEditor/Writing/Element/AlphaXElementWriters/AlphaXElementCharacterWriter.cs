using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.AlphaXElementWriters;

public class AlphaXElementCharacterWriter : IAlphaXElementWriter<Character> {
	public XElement ToXml(Character element, WriterSettings settings) {
		var obj = new XElement("object");

		// Every game object in the Demo and Alpha files carries these three, empty when unset.
		obj.Add(
			CreateDemoVerbatimElement("WorldPositionGuid", element.WorldPositionGuid ?? ""),
			CreateDemoVerbatimElement("EngineTemplateID", element.EngineTemplateId ?? ""),
			CreateDemoVerbatimElement("EngineBaseTemplateID", element.EngineBaseTemplateId ?? "")
		);
		obj.Add(CreateDemoVerbatimElement("EngineBaseTemplatePath", element.EngineBaseTemplatePath));
		obj.Add(CreateDemoVerbatimElement("EngineChildsData", element.EngineChildsData));

		if (!settings.RemoveDefaultValueTypes || element.Instantiated) obj.Add(CreateDemoBoolElement("Instantiated", element.Instantiated));

		if (element.Static.HasValue && (!settings.RemoveDefaultValueTypes || element.Static.Value)) obj.Add(CreateDemoBoolElement("Static", element.Static.Value));
		// Alpha writes InheritanceInfo on every object, empty when there is none.
		obj.Add(CreateDemoVerbatimElement("InheritanceInfo", string.Join("%", element.InheritanceInfo ?? [])));
		obj.Add(CreateDemoVerbatimElement("BlueprintCategory", element.BlueprintCategory));

		obj.Add(CreateDemoListElementAsLong("FunctionalComponents", element.FunctionalComponents?.Select(c => c.Id) ?? []));

		if (element.EventGraph != null)
			obj.Add(new XElement("EventGraph", element.EventGraph.Id));

		obj.Add(CreateDemoListElementAsLong("ChildObjects", element.ChildObjects?.Select(c => c.Id) ?? []));
		obj.Add(CreateDemoListElementAsLong("Events", element.Events?.Select(e => e.Id) ?? []));
		obj.Add(CreateDemoDictAsLong("CustomParams", element.CustomParams?.ToDictionary(k => k.Key, v => v.Value.Id)));
		obj.Add(CreateDemoDictAsLong("StandartParams", element.StandartParams?.ToDictionary(k => k.Key, v => v.Value.Id)));
		if (element.GameTextObjects != null)
			obj.Add(new XElement("GameTextObjects.List",
				XElement.Parse("<r>" + element.GameTextObjects + "</r>").Nodes()));

		obj.Add(CreateDemoVerbatimElement("GameTimeContext", element.GameTimeContext));
		obj.Add(CreateDemoStringElement("Name", element.Name));

		if (element.Parent != null)
			obj.Add(new XElement("Parent", element.Parent.Id));
		obj.Add(CreateDemoVerbatimElement("ParentFolder", element.ParentFolder));

		obj.Add(CreateGuidElement(element.Id));
		return obj;
	}

	private XElement CreateDemoDictAsLong(string name, Dictionary<string, ulong>? items) {
		var dictName = name + ".Dict";
		if (items == null || !items.Any()) return new XElement(dictName);
		return new XElement(dictName, items.Select(x => new XElement(x.Key, x.Value)));
	}
}
