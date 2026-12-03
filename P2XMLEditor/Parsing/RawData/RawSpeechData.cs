namespace P2XMLEditor.Parsing.RawData;

public struct RawSpeechData {
	public ulong Id;
	public ulong[] ReplyIds;
	public ulong TextId;
	public ulong AuthorGuidId;
	public bool OnlyOnce;
	public bool IsTrade;
	public int? SpeechIndex;
	public ulong[] EntryPointIds;
	public bool IgnoreBlock;
	public ulong OwnerId;
	public ulong[]? InputLinkIds;
	public ulong[]? OutputLinkIds;
	public bool Initial;
	public (int X, int Y)? GraphPosition;
	public string? GraphPlacement;
	public string Name;
	public ulong ParentId;
	public string? CommentsList; // Demo/Alpha: inner XML of Comments.List; "" when present but empty

	public override int GetHashCode() => Id.GetHashCode();
}
