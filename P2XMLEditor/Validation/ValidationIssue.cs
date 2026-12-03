using P2XMLEditor.GameData.VirtualMachineElements.Abstract;

namespace P2XMLEditor.Validation;

public enum IssueSeverity { Info, Warning, Error }

/// <summary>One problem a check found: what, where, and how bad. <paramref name="Element"/> may be null for VM-wide issues.</summary>
public sealed record ValidationIssue(IssueSeverity Severity, string Check, VmElement? Element, string Message) {
	/// <summary>Optional quick-fix, offered only where the repair is unambiguous. Mutates the VM in place.</summary>
	public System.Action<P2XMLEditor.Core.VirtualMachine>? Fix { get; init; }
	/// <summary>Short description of what <see cref="Fix"/> does, for menus.</summary>
	public string? FixLabel { get; init; }
}
