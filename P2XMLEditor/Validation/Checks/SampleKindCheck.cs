using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// A sample slot names the sample kind it holds ("ISampleRef%IModel", "ISampleRef%ILipSyncObject",
/// ...); the engine resolves the sample through that kind's loader, so a sample of another kind
/// does not load. Checked: parameter values, action/expression source literals against their
/// slot type, and mind-map content pictures (which must be MindMap2.IPlaceholder samples).
///
/// Deliberately not reported: a plain "ISampleRef" slot (no kind pinned), slots whose type
/// cannot be worked out, and empty references.
/// </summary>
public class SampleKindCheck : VmCheck {
	public override string Name => "Sample: kind matches slot";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var parameter in vm.GetElementsByType<Parameter>()) {
			if (parameter.Value is not IElementValue { Element: Sample sample }) continue;
			var required = Required(VmTypeHelper.GetVmTypeInfo(parameter.Type, vm));
			if (required is { } kind && sample.SampleType != kind)
				yield return Error(parameter,
					$"Parameter '{parameter.Name}' of type {parameter.Type} holds sample {sample.Id} " +
					$"of kind {sample.SampleType}; the slot requires {kind}.");
		}

		foreach (var action in vm.GetElementsByType<Action>()) {
			if (action.Source is { } source) {
				var slot = source.TypeInfo;
				if (Required(slot) == null && action.TargetParam.Parameter?.Element is Parameter target
				    and not ParameterPlaceholder)
					slot = VmTypeHelper.GetVmTypeInfo(target.Type, vm);
				foreach (var issue in CheckSource(action, source, slot, "source")) yield return issue;
			}
			if (action.EventParams != null)
				for (var i = 0; i < action.EventParams.Count; i++)
					foreach (var issue in CheckSource(action, action.EventParams[i], action.EventParams[i].TypeInfo,
						         $"event argument {i + 1}"))
						yield return issue;
			foreach (var issue in CheckFunction(action, action.Function)) yield return issue;
		}

		foreach (var expression in vm.GetElementsByType<Expression>())
			foreach (var issue in CheckFunction(expression, expression.Function)) yield return issue;

		foreach (var content in vm.GetElementsByType<MindMapNodeContent>()) {
			if (content.ContentPicture is { } picture && picture.SampleType != SampleType.MindMapPicture)
				yield return Error(content,
					$"Mind map content '{content.Name}' uses sample {picture.Id} of kind {picture.SampleType} " +
					$"as its picture; it must be a {SampleType.MindMapPicture} sample.");
		}
	}

	private IEnumerable<ValidationIssue> CheckFunction(VmElement owner, VmFunction? function) {
		if (function == null) yield break;
		foreach (var property in FunctionSignature.SlotProperties(function.GetType())) {
			if (FunctionSignature.LiveSource(property, function) is not { } source) continue;
			foreach (var issue in CheckSource(owner, source, source.TypeInfo, $"argument '{property.Name}'"))
				yield return issue;
		}
	}

	private IEnumerable<ValidationIssue> CheckSource(VmElement owner, ParameterSource source, VmTypeInfo? slot,
		string where) {
		var sample = source.ElementReference as Sample
		             ?? (source.LiteralValue as IElementValue)?.Element as Sample;
		if (sample == null) yield break;
		if (Required(slot) is not { } kind || sample.SampleType == kind) yield break;
		yield return Error(owner,
			$"The {where} references sample {sample.Id} of kind {sample.SampleType}, " +
			$"but the slot ({slot}) requires {kind}.");
	}

	private static SampleType? Required(VmTypeInfo? type) =>
		type is { BaseType: not VmType.Unknown } ? VmTypeHelper.RequiredSampleType(type) : null;
}
