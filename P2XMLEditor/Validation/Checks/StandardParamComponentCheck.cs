using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// A standard parameter is keyed "&lt;Component&gt;.&lt;Property&gt;" and is bound at runtime to
/// that property of the holder's component instance (VMParameter / DynamicParameter). A key whose
/// component the holder does not have (own or inherited, see ActionScope.ComponentsOf) has nothing
/// to bind to, and a key naming a property its component does not declare cannot be resolved.
///
/// Membership is only checked on concrete holders that declare at least one component on their
/// inheritance chain. Property names are only checked for components the generated
/// ComponentPropertyRegistry knows (it omits some, e.g. OutdoorCrowdComponent).
/// Release corpora: 0 hits over 67392 standard params (Sandbox 47760).
/// </summary>
public sealed class StandardParamComponentCheck : VmCheck {
	public override string Name => "Parameter: standard param matches component";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var knownComponents = new HashSet<string>(ComponentPropertyRegistry.Components);

		foreach (var holder in vm.AllElements().OfType<ParameterHolder>().ToList()) {
			if (holder is IPlaceholder || holder.StandartParams is not { Count: > 0 }) continue;
			var components = ActionScope.ComponentsOf(holder, vm);

			foreach (var (key, param) in holder.StandartParams) {
				if (string.IsNullOrEmpty(key)) continue;
				var dot = key.IndexOf('.');
				if (dot <= 0 || dot == key.Length - 1) {
					yield return Warning(param ?? (VmElement)holder,
						$"Standard parameter key '{key}' is not of the form Component.Property.");
					continue;
				}
				var component = key[..dot];

				if (components.Count > 0 && !components.Contains(component))
					yield return Error(param ?? (VmElement)holder,
						$"Standard parameter '{key}' names component '{component}', which the holder does not have.");
				else if (knownComponents.Contains(component) && !ComponentPropertyRegistry.TryGet(key, out _))
					yield return Warning(param ?? (VmElement)holder,
						$"Standard parameter '{key}': component '{component}' declares no such property.");
			}
		}
	}
}
