using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using P2XMLEditor.Logging;
using P2XMLEditor.Parsing.Helpers;
using P2XMLEditor.Parsing.RawData;
using static P2XMLEditor.Parsing.Helpers.XElementExtensions;

namespace P2XMLEditor.Parsing.Element.DemoXElementParsers;

public class DemoXElementFunctionalComponentLoader : IParser<RawFunctionalComponentData> {
	
	[PerformanceLogHook]
	public void ProcessFile(string filePath, List<RawFunctionalComponentData> raws) {
		using var xr = XmlReaderExtensions.InitializeFullFileReader(filePath);

		xr.MoveToContent();
		xr.ReadStartElement();
		
		while (xr.NodeType == XmlNodeType.Element) {
			var element = (XElement)XNode.ReadFrom(xr);
			var id = ulong.Parse(element.Attribute("id")!.Value);

			var raw = new RawFunctionalComponentData {
				Id = id,
				EventIds = ParseDemoListAsUlong(element, "Events").ToArray(),
				Main = element.Element("Main")?.Let(ParseBool) ?? false,
				Name = element.Element("Name")!.Value,
				ParentId = ulong.Parse(element.Element("Parent")!.Value),
				LoadPriority = long.Parse(element.Element("LoadPriority")!.Value),
				Required = element.Element("Required")?.Value,
				Enabled = element.Element("Enabled")?.Value,
				ObjectType = element.Element("ObjectType")?.Value,
				EngineData = element.Element("EngineData")?.Value,
				UsingConditions = element.Element("UsingConditions.List") is { } uc ?
					string.Concat(uc.Nodes().Select(n => n.ToString(SaveOptions.DisableFormatting))) : null
			};

			raws.Add(raw);
		}
	}
}
