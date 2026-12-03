using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementGameModeWriter : IDemoXElementWriter<GameMode> {
	public XElement ToXml(GameMode element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		if (!settings.RemoveDefaultValueTypes || element.IsMain) obj.Add(CreateDemoBoolElement("IsMain", element.IsMain));

		obj.Add(new XElement("StartGameTime", $"{element.StartGameTime.Days}:{element.StartGameTime.Hours}:{element.StartGameTime.Minutes}:{element.StartGameTime.Seconds}"));
		obj.Add(new XElement("GameTimeSpeed", element.GameTimeSpeed));
		obj.Add(new XElement("StartSolarTime", $"{element.StartSolarTime.Days}:{element.StartSolarTime.Hours}:{element.StartSolarTime.Minutes}:{element.StartSolarTime.Seconds}"));
		obj.Add(new XElement("SolarTimeSpeed", element.SolarTimeSpeed));
		obj.Add(CreateDemoStringElement("PlayerRef", element.PlayerRef));
		obj.Add(CreateDemoStringElement("Name", element.Name));
		obj.Add(new XElement("Parent", element.Parent.Id));

		obj.Add(CreateGuidElement(element.Id));
		return obj;
	}
}
