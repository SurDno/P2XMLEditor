using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.DemoXmlParsingHelper;

namespace P2XMLEditor.Writing.Element.DemoXElementWriters;

public class DemoXElementExpressionWriter : IDemoXElementWriter<Expression> {
	public XElement ToXml(Expression element, WriterSettings settings) {
		var obj = CreateDemoBaseElement(element.Id);

		obj.Add(
			new XElement("ExpressionType", element.ExpressionType.Serialize()),
			CreateDemoStringElement("TargetFunctionName", element.Function?.Name ?? ""),
			CreateDemoStringElement("TargetObject", element.TargetObject.Write()),
			CreateDemoStringElement("TargetParam", element.TargetParam?.Write() ?? "")
		);

		obj.Add(CreateDemoListElement("SourceParams", element.Function?.GetParamStrings() ?? []));

		if (element.Const != null)
			obj.Add(new XElement("Const", element.Const.Id));

		obj.Add(new XElement("LocalContext", element.LocalContext.Id));

		obj.Add(
			CreateDemoListElementAsLong("FormulaChilds", element.FormulaChilds?.Select(c => c.Id) ?? []),
			CreateDemoListElement("FormulaOperations", element.FormulaOperations?.Select(o => o.Serialize()) ?? [])
		);

		if (element.RawParent != null)
			obj.Add(new XElement("Parent", element.RawParent));
		if (element.RawOrderIndex != null)
			obj.Add(new XElement("OrderIndex", element.RawOrderIndex));

		if (!settings.RemoveDefaultValueTypes || element.Inversion) obj.Add(CreateDemoBoolElement("Inversion", element.Inversion));

		obj.Add(CreateGuidElement(element.Id));

		return obj;
	}
}
