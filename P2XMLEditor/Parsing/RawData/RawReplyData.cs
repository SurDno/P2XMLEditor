namespace P2XMLEditor.Parsing.RawData;

public struct RawReplyData {
	public ulong Id;
	public string Name;
	public ulong TextId;
	public bool OnlyOnce;
	public bool OnlyOneReply;
	public bool Default;
	public ulong? EnableConditionId;
	public ulong? ActionLineId;
	public int OrderIndex;
	public ulong ParentId;
	public string? CommentsList; // Demo/Alpha: inner XML of Comments.List; "" when present but empty

	public override int GetHashCode() => Id.GetHashCode();
}
