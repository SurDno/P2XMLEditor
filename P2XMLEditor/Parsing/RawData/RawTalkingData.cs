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
	// Demo/Alpha-only tags, carried verbatim; null when the element is absent.
	public string? SpeechIndexMax;
	public string? InputParamsInfo;
	public string[]? NotifyUsersInfo;
	public ulong[]? OutputLinkIds;
	public string? CommentsList; // Demo/Alpha: inner XML of Comments.List; "" when present but empty

	public override int GetHashCode() => Id.GetHashCode();
}
