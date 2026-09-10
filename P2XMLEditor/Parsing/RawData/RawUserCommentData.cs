using System.Collections.Generic;

namespace P2XMLEditor.Parsing.RawData;

public struct RawUserCommentData {
	public ulong Id;
	public string CommentText;
	public ulong AuthorUserGuid;
	public string CreationTime;
	public string TextColor;
	public bool Hidden;
	public bool Active;
	public List<ulong>? NotifyTargets;
	public ulong? ParentId;
	public ulong? ReplayCommentToId;

	public override int GetHashCode() => Id.GetHashCode();
}
