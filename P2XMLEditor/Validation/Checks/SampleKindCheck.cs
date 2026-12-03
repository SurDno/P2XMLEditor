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
/// slot type, every element of a typed list (element type family, referenced
/// element class, sample kind; see CheckList), and mind-map content pictures (which must be MindMap2.IPlaceholder samples).
///
/// Deliberately not reported: a plain "ISampleRef" slot (no kind pinned), slots whose type
/// cannot be worked out, and empty references.
/// </summary>
public class SampleKindCheck : VmCheck {
	public override string Name => "Sample: kind matches slot";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		foreach (var parameter in vm.GetElementsByType<Parameter>()) {
			if (parameter.Value is CommonListValue list) {
				foreach (var issue in CheckList(vm, parameter, list)) yield return issue;
				continue;
			}
			if (Referenced(vm, parameter.Value) is not Sample sample) continue;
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

	/// <summary>
	/// A typed list ("CommonList%ISampleRef%IModel", "CommonList%IBlueprintRef", ...) pins the type
	/// of every element. Each element carries its own declared type, which must be of the same
	/// family as the list's element type (an IObjRef element may sit in an IObjRef%cf_Milestone
	/// list, an ISampleRef one may not sit in an IBlueprintRef list); the element it references must
	/// be the kind of element the list holds (no sample in an IObjRef list, no object in a sample
	/// list); and a sample must be of the kind the list's sample type names. An untyped
	/// "CommonList" pins nothing.
	/// </summary>
	private IEnumerable<ValidationIssue> CheckList(VirtualMachine vm, Parameter parameter, CommonListValue list) {
		if (VmTypeHelper.GetVmTypeInfo(parameter.Type, vm).UnderlyingType is not
		    { BaseType: not VmType.Unknown } inner) yield break;
		var expected = VmTypeHelper.GetSystemType(inner.BaseType);
		var kind = Required(inner);
		for (var i = 0; i < list.TypedValue.Count; i++) {
			var item = list.TypedValue[i];
			if (item == null) continue;
			if (!Compatible(ItemType(vm, item.XmlType), inner)) {
				yield return Error(parameter,
					$"List parameter '{parameter.Name}' of type {parameter.Type}: element {i + 1} is declared " +
					$"as {item.XmlType}, which is not a {inner} value.");
				continue;
			}
			var element = Referenced(vm, item);
			if (element == null || element is IPlaceholder) continue;
			if (expected != null && typeof(VmElement).IsAssignableFrom(expected) &&
			    !expected.IsInstanceOfType(element)) {
				yield return Error(parameter,
					$"List parameter '{parameter.Name}' of type {parameter.Type}: element {i + 1} references " +
					$"{element.GetType().Name} {element.Id}, but the list holds {inner} values.");
				continue;
			}
			if (element is Sample sample && kind is { } k && sample.SampleType != k)
				yield return Error(parameter,
					$"List parameter '{parameter.Name}' of type {parameter.Type}: element {i + 1} is sample " +
					$"{sample.Id} of kind {sample.SampleType}; the list requires {k}.");
		}
	}

	// Only the family matters for an element's own type, and an "IObjRef%cf_<id>" spec would register
	// a placeholder blueprint when parsed, so object references are read as plain IObjRef.
	private static VmTypeInfo ItemType(VirtualMachine vm, string? xmlType) =>
		string.IsNullOrEmpty(xmlType) ? VmTypeInfo.Unknown
		: xmlType.StartsWith("IObjRef") ? VmTypeInfo.GameObject
		: VmTypeHelper.GetVmTypeInfo(xmlType, vm);

	private static bool Compatible(VmTypeInfo item, VmTypeInfo inner) {
		if (item.BaseType == VmType.Unknown || inner.BaseType == VmType.Unknown) return true;
		var a = VmTypeHelper.GetSystemType(item.BaseType);
		var b = VmTypeHelper.GetSystemType(inner.BaseType);
		if (a == null || b == null) return true;
		return a == b || a.IsAssignableFrom(b) || b.IsAssignableFrom(a);
	}

	// The element a value points at. Kinded sample refs ("ISampleRef%IModel") and talking-graph refs
	// load as RefValues now; the UnknownValue arm covers any type still without a value class.
	private static VmElement? Referenced(VirtualMachine vm, ParameterValue? value) => value switch {
		IElementValue e => e.Element,
		UnknownValue u when ulong.TryParse(u.TypedValue, out var id) => vm.ElementsById.GetValueOrDefault(id),
		_ => null
	};

	private static SampleType? Required(VmTypeInfo? type) =>
		type is { BaseType: not VmType.Unknown } ? VmTypeHelper.RequiredSampleType(type) : null;
}
