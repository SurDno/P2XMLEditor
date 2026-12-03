using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.Helper;
using static P2XMLEditor.Helper.XmlParsingHelper;

namespace P2XMLEditor.Writing.Element.ReleaseXElementWriters;

public class ReleaseXElementExpressionWriter : IReleaseXElementWriter<Expression> {
	public XElement ToXml(Expression element, WriterSettings settings) {
		var xElement = CreateBaseElement(element.Id);

		if (!settings.RemoveDefaultValueTypes || element.ExpressionType != ExpressionType.Const)
			xElement.Add(new XElement("ExpressionType", element.ExpressionType.Serialize()));

		// Release always carries TargetFunctionName (self-closing when there is no function) and
		// TargetParam ("%" when the expression reads no parameter), whatever the expression type.
		xElement.Add(CreateSelfClosingElement("TargetFunctionName", element.Function?.Name));
		xElement.Add( new XElement("TargetObject", element.TargetObject.Write()));
		xElement.Add(new XElement("TargetParam", element.TargetParam?.Write() ?? "%"));
		if (element.Function?.GetParamStrings() is { Count: > 0 } sourceParams)
			xElement.Add(CreateListElementUnsorted("SourceParams", sourceParams));
		if (element.Const != null)
			xElement.Add(new XElement("Const", element.Const.Id));

		xElement.Add(new XElement("LocalContext", element.LocalContext.Id));
		if (element.FormulaChilds?.Count > 0) {
			xElement.Add(CreateListElementUnsorted("FormulaChilds", element.FormulaChilds.Select(c => c.Id.ToString())));
			xElement.Add(CreateListElement("FormulaOperations", element.FormulaOperations!.Select(o => o.Serialize())));
		}

		if (!settings.RemoveDefaultValueTypes || element.Inversion)
			xElement.Add(CreateBoolElement("Inversion", element.Inversion));
		return EnsureFullClosingTag(xElement);
	}
}
