using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.AlphaXElementWriters;

public class AlphaXElementParameterWriter : IAlphaXElementWriter<Parameter> {
	public XElement ToXml(Parameter element, WriterSettings settings) {
		var obj = new XElement("object");

		obj.Add(new XElement("Name", element.Name ?? "")); // Alpha writes Name, ComponentName, DisplayName and Value even when empty
		// The owner component by name, which is how the demo records it — the id form the release
		// uses has no place here. Absent for a custom parameter, exactly as FindOwnerComponent
		// answers null for one, matching the real files.
		if (!settings.StripNames)
			obj.Add(new XElement("ComponentName", element.FindOwnerComponent()?.Name ?? ""));
		obj.Add(new XElement("DisplayName", element.DisplayName ?? ""));

		var styledType = element.Type;
		if (element.Type.StartsWith("System"))
			styledType += "%";
		obj.Add(CreateDemoStringElement("Type", styledType));
		obj.Add(new XElement("Value", element.SerializedValue ?? ""));
		if (element.ConstantFlag != null) obj.Add(new XElement("Constant", element.ConstantFlag));

		if (!settings.RemoveDefaultValueTypes || element.Implicit) obj.Add(CreateDemoBoolElement("Implicit", element.Implicit));
		if (element.MinValue != null) obj.Add(new XElement("MinValue", element.MinValue));
		if (element.MaxValue != null) obj.Add(new XElement("MaxValue", element.MaxValue));

		if (element.Parent != null) obj.Add(new XElement("Parent", element.Parent.Value.Id));
		// ParamType is the demo's Custom flag. It has to be written for the value to survive a
		// reload — the loader reads custom-ness back from here — so it is not gated on StripNames.
		obj.Add(new XElement("ParamType", element.IsCustom() ? "PARAM_TYPE_CUSTOM" : "PARAM_TYPE_STANDART"));
		if (element.ParentFolder != null) obj.Add(new XElement("ParentFolder", element.ParentFolder));
		obj.Add(CreateGuidElement(element.Id));

		return obj;
	}
}
