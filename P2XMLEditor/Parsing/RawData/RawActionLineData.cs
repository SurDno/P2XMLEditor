using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Parsing.RawData;

public struct RawActionLineData {
	public ulong Id;
	public ulong[]? ActionIds;
	public ActionLineType ActionLineType;
	public string? LoopInfoName;
	public string? LoopInfoStart;
	public string? LoopInfoEnd;
	public bool LoopInfoRandom;
	public string[]? LineInfo;
	public string Name;
	public ulong LocalContextId;
	public int OrderIndex;
	public string? CommentsList; // Demo/Alpha: inner XML of Comments.List; "" when present but empty

	public override int GetHashCode() => Id.GetHashCode();
}
