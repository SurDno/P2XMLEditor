namespace P2XMLEditor.Parsing.RawData;

public struct RawCustomTypeData {
	public ulong Id;
	public string Name;
	public ulong ParentId;
	// Demo/Alpha editor-side fields, kept verbatim (null when absent).
	public string? ParentType;
	public string? DefinitionType;
	public string[]? DefinitionData;
	public string? ParentFolder;

	public override int GetHashCode() => Id.GetHashCode();
}
