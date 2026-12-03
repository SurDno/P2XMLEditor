using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.XmlParsingHelper;

namespace P2XMLEditor.Writing.Element.ReleaseXElementWriters;

public class ReleaseXElementMindMapNodeWriter : IReleaseXElementWriter<MindMapNode> {
	public XElement ToXml(MindMapNode element, WriterSettings settings) {
		var xElement = CreateBaseElement(element.Id);
		if (!settings.RemoveDefaultValueTypes || element.LogicMapNodeType != LogicMapNodeType.Common)
			xElement.Add(new XElement("LogicMapNodeType", element.LogicMapNodeType.Serialize()));
		if (element.Content?.Count > 0)
			xElement.Add(CreateListElementUnsorted("NodeContent", element.Content.Select(c => c.Id.ToString())));
		if (!settings.RemoveDefaultValueTypes || element.GameScreenPosX != 0f)
			xElement.Add(new XElement("GameScreenPosX", FormatPos(element.GameScreenPosX)));
		if (!settings.RemoveDefaultValueTypes || element.GameScreenPosY != 0f)
			xElement.Add(new XElement("GameScreenPosY", FormatPos(element.GameScreenPosY)));
		if (element.InputLinks?.Count > 0)
			xElement.Add(CreateListElement("InputLinks", element.InputLinks.Select(l => l.Id.ToString())));
		if (element.OutputLinks?.Count > 0)
			xElement.Add(CreateListElement("OutputLinks", element.OutputLinks.Select(l => l.Id.ToString())));
		if (!settings.StripNames)
			xElement.Add(new XElement("Name", element.Name));
		if (!settings.StripEditorOnlyTags)
			xElement.Add(new XElement("Parent", element.Parent.Id));
		return EnsureFullClosingTag(xElement);
	}

	private static string FormatPos(float value) {
		const float posStep = 0.0025f;
		var rounded = MathF.Round(value / posStep) * posStep;
		if (rounded == 0f) rounded = 0f; // never "-0"
		var str = rounded.ToString("0.#####", CultureInfo.InvariantCulture);
		return str.Contains('.') ? str.TrimEnd('0').TrimEnd('.') : str;
	}
}
