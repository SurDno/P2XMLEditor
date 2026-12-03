using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementEntryPointWriter : IDemoXElementWriter<EntryPoint> {
	public XElement ToXml(EntryPoint element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		if (element.AssociatedEntryPoint != null)
			obj.Add(new XElement("AssociatedEntryPoint", element.AssociatedEntryPoint.Id));
		else if (element.AssociatedEntryPointRaw != null)
			obj.Add(new XElement("AssociatedEntryPoint", element.AssociatedEntryPointRaw));
		// Corpus order: [AssociatedEntryPoint], Default, Name, ActionLine, Parent, Guid.
		if (!settings.RemoveDefaultValueTypes || element.Default)
			obj.Add(CreateDemoBoolElement("Default", element.Default));
		obj.Add(
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			element.ActionLine != null ? new XElement("ActionLine", element.ActionLine.Id) : null,
			element.Parent.HasValue && !element.ParentWasInferred ? new XElement("Parent", element.Parent.Value.Id) : null,
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
