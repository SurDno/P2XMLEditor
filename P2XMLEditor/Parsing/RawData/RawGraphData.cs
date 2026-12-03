namespace P2XMLEditor.Parsing.RawData;

public struct RawGraphData {
	public ulong Id;
	public ulong[]? StateIds;
	public ulong[]? EventLinkIds;
	public ulong? SubstituteGraphId;
	public string GraphType;
	public (string, string)[]? InputParamsInfo;
	public ulong[]? EntryPointIds;
	public bool IgnoreBlock;
	public ulong OwnerId;
	public ulong[]? InputLinkIds;
	public ulong[]? OutputLinkIds;
	public bool Initial;
	public (int X, int Y)? GraphPosition;
	public string Name;
	public ulong ParentId;
	// Demo/Alpha-only tags, carried verbatim; null when the element is absent.
	public string? InputParamsInfoText;
	public string[]? NotifyUsersInfo;
	public string? ParentFolder;
	public string? CommentsList; // Demo/Alpha: inner XML of Comments.List; "" when present but empty

	public override int GetHashCode() => Id.GetHashCode();
}
