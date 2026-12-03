using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.Enums;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using Action = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Text references must name an existing GameString. The engine resolves every ITextRef through
/// <c>LocalizationService.GetVmTextImpl</c>, which prints the raw id on screen when the string is
/// missing, and loads Speech/Reply/MindMapNodeContent text with a typed reference read.
/// <list type="bullet">
/// <item>ITextRef parameter values: a hierarchy path, or a value that is not a GameString ref.</item>
/// <item>ITextRef function arguments (Storage/GlobalStorageManager Set*Title/Description/...):
/// a literal id that resolved to a non-GameString element, to nothing (the literal parser leaves
/// an empty GameString ref), or to a ParameterPlaceholder (a later occurrence of the same missing id).
/// A real Parameter there is the legal "holder%param" indirection.</item>
/// <item>Speech.Text, Reply.Text, MindMapNodeContent.ContentDescriptionText, MindMap.Title and
/// the Demo-only MindMap.TextObjects: null entries.</item>
/// <item>Info: a GameString whose text is blank in every inline language (skipped when the VM
/// carries no inline languages, as Release does — its texts live in Localizations/).</item>
/// <item>Warning: a literal whose typed parse threw and that <c>ParameterSource.Create</c>
/// preserved as a raw string (<c>BasicValue&lt;string&gt;</c> under a non-System.String type).</item>
/// </list>
/// Limitation: an ITextRef parameter whose id is missing loads as a null ref (CreateRef stores the
/// placeholder cast to GameString), indistinguishable from an empty value, so it is not reported.
/// Vanilla Release PathologicSandbox / MarbleNest: 0 expected (every literal ITextRef function
/// argument is a holder%parameter indirection or an input parameter, every text field resolves).
/// </summary>
public sealed class GameStringReferenceCheck : VmCheck {
	public override string Name => "Text: references point at existing GameStrings";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var issues = new List<ValidationIssue>();

		foreach (var p in vm.GetElementsByType<Parameter>()) {
			if (p.Value == null) continue;
			var owner = (VmElement?)(p.Parent?.Element) ?? p;
			if (p.Type == "ITextRef") {
				switch (p.Value) {
					case RefValue<GameString> r when r.TypedValue is IPlaceholder:
						issues.Add(Error(owner, $"ITextRef parameter '{p.Name}' points at a missing GameString."));
						break;
					case RefValue<GameString>:
						break;
					case IHierarchyValue:
						issues.Add(Error(owner, $"ITextRef parameter '{p.Name}' holds a hierarchy path '{p.SerializedValue}', not a GameString id."));
						break;
					default:
						issues.Add(Error(owner, $"ITextRef parameter '{p.Name}' value '{p.SerializedValue}' is not a GameString reference."));
						break;
				}
			}
			CheckRawFallback(owner, $"parameter '{p.Name}'", p.Value, issues);
		}

		foreach (var a in vm.GetElementsByType<Action>()) {
			if (a.Source is { } src) CheckSource(a, "action source", src, false, issues);
			if (a.EventParams != null)
				for (var i = 0; i < a.EventParams.Count; i++)
					CheckSource(a, $"event argument #{i}", a.EventParams[i], false, issues);
			CheckFunction(a, a.Function, issues);
		}
		foreach (var e in vm.GetElementsByType<Expression>())
			CheckFunction(e, e.Function, issues);

		foreach (var s in vm.GetElementsByType<Speech>())
			if (s.Text == null) issues.Add(Error(s, $"Speech '{s.Name}' has no text GameString."));
		foreach (var r in vm.GetElementsByType<Reply>())
			if (r.Text == null) issues.Add(Error(r, $"Reply '{r.Name}' has no text GameString."));
		foreach (var c in vm.GetElementsByType<MindMapNodeContent>())
			if (c.ContentDescriptionText == null)
				issues.Add(Error(c, $"Mind map node content '{c.Name}' has no description GameString."));
		foreach (var m in vm.GetElementsByType<MindMap>()) {
			if (m.Title == null) issues.Add(Warning(m, "Mind map has no title GameString."));
			if (m.TextObjects != null)
				for (var i = 0; i < m.TextObjects.Count; i++)
					if (m.TextObjects[i] == null)
						issues.Add(Error(m, $"Mind map text object #{i} does not resolve to a GameString."));
		}

		if (vm.Languages.Count > 0) {
			var langs = vm.Languages.ToList();
			foreach (var g in vm.GetElementsByType<GameString>())
				if (langs.All(l => string.IsNullOrWhiteSpace(g.GetText(l))))
					issues.Add(Info(g, $"GameString {g.Id} has no text in any inline language ({string.Join(", ", langs)})."));
		}

		return issues;
	}

	private void CheckFunction(VmElement owner, VmFunction? fn, List<ValidationIssue> issues) {
		if (fn == null) return;
		foreach (var prop in FunctionSignature.SlotProperties(fn.GetType())) {
			if (FunctionSignature.LiveSource(prop, fn) is not { } src) continue;
			var isText = prop.PropertyType.GetGenericArguments()[0] == typeof(GameString);
			CheckSource(owner, $"{fn.Name} argument '{prop.Name}'", src, isText, issues);
		}
	}

	private void CheckSource(VmElement owner, string what, ParameterSource src, bool isText, List<ValidationIssue> issues) {
		if (isText || src.TypeInfo?.BaseType == VmType.GameString) {
			if (src.ParameterReference is IPlaceholder)
				issues.Add(Error(owner, $"{what}: text id {src.ParameterReference.Id} does not resolve to any element."));
			else if (src.ElementReference != null && src.ElementReference is not GameString && src.ParameterReference == null)
				issues.Add(Error(owner, $"{what}: text id {src.ElementReference.Id} resolves to {src.ElementReference.GetType().Name}, not a GameString."));
			else if (src.LiteralValue is RefValue<GameString> { TypedValue: null })
				issues.Add(Error(owner, $"{what}: literal text id does not resolve to a GameString."));
		}
		if (src.LiteralValue != null) CheckRawFallback(owner, what, src.LiteralValue, issues);
	}

	private void CheckRawFallback(VmElement owner, string what, ParameterValue value, List<ValidationIssue> issues) {
		switch (value) {
			case BasicValue<string> s when s.XmlType != "System.String":
				issues.Add(Warning(owner, $"{what}: value '{s.TypedValue}' failed to parse as {s.XmlType} and was kept as a raw string."));
				break;
			case CommonListValue list:
				foreach (var item in list.TypedValue)
					if (item != null) CheckRawFallback(owner, what, item, issues);
				break;
		}
	}
}
