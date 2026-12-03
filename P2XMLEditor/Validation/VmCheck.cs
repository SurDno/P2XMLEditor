using System.Collections.Generic;
using P2XMLEditor.Core;

namespace P2XMLEditor.Validation;

/// <summary>
/// A static check modelled on something the game's VM rejects or logs at runtime. Every
/// non-abstract subclass with a public parameterless constructor is discovered by
/// <see cref="VmValidator"/>, so a new check is just a new file under Validation/Checks.
/// </summary>
public abstract class VmCheck {
	/// <summary>Short display name, e.g. "FSM: move-to target defined".</summary>
	public abstract string Name { get; }

	public abstract IEnumerable<ValidationIssue> Run(VirtualMachine vm);

	protected ValidationIssue Error(GameData.VirtualMachineElements.Abstract.VmElement? e, string message) =>
		new(IssueSeverity.Error, Name, e, message);
	protected ValidationIssue Warning(GameData.VirtualMachineElements.Abstract.VmElement? e, string message) =>
		new(IssueSeverity.Warning, Name, e, message);
	protected ValidationIssue Info(GameData.VirtualMachineElements.Abstract.VmElement? e, string message) =>
		new(IssueSeverity.Info, Name, e, message);
}
