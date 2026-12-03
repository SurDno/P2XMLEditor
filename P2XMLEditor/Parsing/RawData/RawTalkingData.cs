namespace P2XMLEditor.Parsing.RawData;

public struct RawTalkingData {
	public ulong Id;
	public ulong[] StateIds;
	public ulong[] EventLinkIds;
	public ulong[] EntryPointIds;
	public ulong[] InputLinkIds;
	public bool IgnoreBlock;
	public ulong OwnerId;
	public bool Initial;
	public (int X, int Y)? GraphPosition;
	public string Name;
	public ulong ParentId;

	public override int GetHashCode() => Id.GetHashCode();
}
