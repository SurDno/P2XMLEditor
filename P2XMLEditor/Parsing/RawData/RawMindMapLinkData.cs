namespace P2XMLEditor.Parsing.RawData;

public struct RawMindMapLinkData {
	public ulong Id;
	public ulong SourceId;
	public ulong DestinationId;
	public ulong ParentId;
	public string? Name; // Alpha-only, verbatim (null when absent)

	public override int GetHashCode() => Id.GetHashCode();
}
