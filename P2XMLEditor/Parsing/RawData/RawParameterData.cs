namespace P2XMLEditor.Parsing.RawData;

public struct RawParameterData {
	public ulong Id;
	public string Name;
	public ulong? OwnerComponentId;
	public string Type;
	public string Value;
	public bool Implicit;
	public ulong? ParentId;
	public bool Custom;
	// Demo/Alpha-only fields, kept verbatim so they survive a roundtrip.
	public string? DisplayName;
	public string? Constant;
	public string? MinValue;
	public string? MaxValue;
	public string? ParentFolder;

	public override int GetHashCode() => Id.GetHashCode();
}
