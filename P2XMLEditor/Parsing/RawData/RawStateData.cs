namespace P2XMLEditor.Parsing.RawData;

public struct RawStateData {
	public ulong Id;
	public ulong[] EntryPointIds;
	public bool IgnoreBlock;
	public ulong OwnerId;
	public ulong[]? InputLinkIds;
	public ulong[]? OutputLinkIds;
	public bool Initial;
	public (int X, int Y)? GraphPosition;
	public string Name;
	public ulong ParentId;

	public override int GetHashCode() => Id.GetHashCode();
}
