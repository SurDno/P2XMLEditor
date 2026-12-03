using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementBranchWriter : IDemoXElementWriter<Branch> {
	public XElement ToXml(Branch element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		obj.Add(CreateDemoListElementAsLong("BranchConditions", element.BranchConditions.Select(c => c.Id)));
		if (element.DefaultName != null) obj.Add(new XElement("DefaultName", element.DefaultName));
		obj.Add(new XElement("BranchType", element.BranchType.Serialize()));

		if (element.BranchVariantInfo != null)
			obj.Add(new XElement("BranchVariantInfo.List",
				element.BranchVariantInfo.Select(info => new XElement("value", info.Name + "MESS&CAST&INFO" + info.Type))));

		obj.Add(CreateDemoListElementAsLong("EntryPoints", element.EntryPoints.Select(e => e.Id)));

		if (!settings.RemoveDefaultValueTypes || element.IgnoreBlock) obj.Add(CreateDemoBoolElement("IgnoreBlock", element.IgnoreBlock));

		obj.Add(new XElement("Owner", element.Owner.Id));
		obj.Add(CreateGraphPointElement("GraphPosition", element.GraphPosition));

		obj.Add(
			CreateDemoListElementAsLong("InputLinks", element.InputLinks?.Select(l => l.Id) ?? []),
			CreateDemoListElementAsLong("OutputLinks", element.OutputLinks?.Select(l => l.Id) ?? [])
		);

		if (!settings.RemoveDefaultValueTypes || element.Initial) obj.Add(CreateDemoBoolElement("Initial", element.Initial));

		obj.Add(Helper.InnerXmlHelper.CreateInnerListElement("Comments", element.CommentsList));

		obj.Add(
			settings.StripNames ? null : CreateDemoStringElement("Name", element.Name),
			new XElement("Parent", element.Parent.Id),
			CreateGuidElement(element.Id)
		);

		return obj;
	}
}
