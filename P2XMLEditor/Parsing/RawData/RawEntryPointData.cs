namespace P2XMLEditor.Parsing.RawData;

public struct RawEntryPointData {
	public ulong Id;
	public string Name;
	// Demo and Alpha write <Default>True</Default> on every entry point; Release has no such tag.
	// Absent means true so a Release-loaded point still writes the Demo/Alpha shape.
	public bool Default;
	public ulong? ActionLineId;
	public ulong? ParentId;
	public string? AssociatedEntryPoint; // demo/alpha only, kept verbatim

	public override int GetHashCode() => Id.GetHashCode();
}
