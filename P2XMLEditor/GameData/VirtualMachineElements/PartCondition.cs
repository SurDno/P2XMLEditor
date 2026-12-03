using System.Collections.Generic;
using System.Xml.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.Helper;
using P2XMLEditor.Parsing.RawData;
using static P2XMLEditor.Helper.XmlParsingHelper;

#pragma warning disable CS8618

namespace P2XMLEditor.GameData.VirtualMachineElements;

public class PartCondition(ulong id) : VmElement(id), IFiller<RawPartConditionData>, IVmCreator<PartCondition> {
	public string? Name { get; set; }
	public ConditionType ConditionType { get; set; }
	public Expression? FirstExpression { get; set; }
	public Expression? SecondExpression { get; set; }
	public int OrderIndex { get; set; }
	// Demo/Alpha editor field, kept verbatim for roundtrip
	public string? RawLocalContext { get; set; }
	

	public void FillFromRawData(RawPartConditionData data, VirtualMachine vm) {
		Name = data.Name;
		ConditionType = data.ConditionType.Deserialize<ConditionType>();
		OrderIndex = data.OrderIndex;
		RawLocalContext = data.LocalContext;
		FirstExpression = data.FirstExpressionId.HasValue
			? vm.GetElement<Expression>(data.FirstExpressionId.Value)
			: null;
		SecondExpression = data.SecondExpressionId.HasValue
			? vm.GetElement<Expression>(data.SecondExpressionId.Value)
			: null;
	}

	public static PartCondition New(VirtualMachine vm, ulong id, VmElement parent) => new PartCondition(id) {
		Name = "Always True",
		ConditionType = ConditionType.ConstTrue
	};

	public override void OnDestroy(VirtualMachine vm) {
		vm.RemoveElement(FirstExpression);
		vm.RemoveElement(SecondExpression);
	}
}
