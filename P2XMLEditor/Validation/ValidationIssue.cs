using P2XMLEditor.GameData.VirtualMachineElements.Abstract;

namespace P2XMLEditor.Validation;

public enum IssueSeverity { Info, Warning, Error }

/// <summary>One problem a check found: what, where, and how bad. <paramref name="Element"/> may be null for VM-wide issues.</summary>
public sealed record ValidationIssue(IssueSeverity Severity, string Check, VmElement? Element, string Message);
