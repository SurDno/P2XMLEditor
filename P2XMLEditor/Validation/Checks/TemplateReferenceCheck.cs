using P2XMLEditor.Helper;
using System.Linq;
using System;
using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Models the engine's template-lookup failures ("Template with guid ... not found",
/// "Object template for ...", "Weather snapshot with guid=... not found!"): a game object's
/// engine template / base template GUID, or a sample's engine GUID, that names no loaded template.
/// The editor only loads Entity/MMPlaceholder/SceneObject/WeatherSnapshot templates, so a miss is
/// reported as a Warning rather than an Error.
/// </summary>
public sealed class TemplateReferenceCheck : VmCheck {
	public override string Name => "Templates: engine template GUID resolves";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var templates = vm.TemplateManagerInst;
		if (templates == null || templates.Templates.Count == 0) {
			yield return Info(null, "No engine templates loaded; template references were not checked.");
			yield break;
		}

		foreach (var obj in vm.AllElements().OfType<GameObject>()) {
			if (IsUnresolved(templates, obj.EngineTemplateId))
				yield return Warning(obj, $"EngineTemplateID '{obj.EngineTemplateId}' does not match any loaded template (engine: \"Template with guid ... not found\").");
			if (IsUnresolved(templates, obj.EngineBaseTemplateId))
				yield return Warning(obj, $"EngineBaseTemplateID '{obj.EngineBaseTemplateId}' does not match any loaded template.");
		}

		foreach (var sample in vm.GetElementsByType<Sample>()) {
			if (IsUnresolved(templates, sample.EngineId))
				yield return Warning(sample, $"Sample ({sample.SampleType}) EngineID '{sample.EngineId}' does not match any loaded template (engine: \"Template guid ... not found\").");
		}
	}

	private static bool IsUnresolved(TemplateManager templates, string? guid) {
		if (string.IsNullOrWhiteSpace(guid) || IsAllZero(guid)) return false;
		return templates.FindByEngineGuid(guid) == null;
	}

	private static bool IsAllZero(string guid) {
		foreach (var c in guid)
			if (c != '0' && c != '-' && c != '{' && c != '}') return false;
		return true;
	}
}
