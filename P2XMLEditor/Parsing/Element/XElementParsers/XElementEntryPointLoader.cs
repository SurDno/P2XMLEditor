using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using P2XMLEditor.Logging;
using P2XMLEditor.Parsing.Helpers;
using P2XMLEditor.Parsing.RawData;

namespace P2XMLEditor.Parsing.Element.XElementParsers;

public class XElementEntryPointLoader : IParser<RawEntryPointData> {

	[PerformanceLogHook]
	public void ProcessFile(string filePath, List<RawEntryPointData> raws) {
		using var xr = XmlReaderExtensions.InitializeFullFileReader(filePath);

		xr.MoveToContent();
		xr.ReadStartElement();
		
		while (xr.NodeType == XmlNodeType.Element) {
			var element = (XElement)XNode.ReadFrom(xr);
			var id = ulong.Parse(element.Attribute(XNameCache.IdAttribute)!.Value);

			var raw = new RawEntryPointData {
				Id = id,
				Default = true, // Release carries no Default tag
				Name = element.Element(XNameCache.Name)!.Value,
				ActionLineId = element.Element(XNameCache.ActionLine) != null ?
					ulong.Parse(element.Element(XNameCache.ActionLine)!.Value) : null,
				ParentId = element.Element(XNameCache.Parent) != null && !string.IsNullOrEmpty(element.Element(XNameCache.Parent)!.Value) ?
					ulong.Parse(element.Element(XNameCache.Parent)!.Value) : null
			};

			raws.Add(raw);
		}
	}
}
