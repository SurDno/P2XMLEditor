using System;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Parsing.RawData;

public struct RawEventData {
	public ulong Id;
	public ulong? EventParameterId;
	public TimeSpan EventTime;
	public bool Manual;
	public EventRaisingType EventRaisingType;
	public bool ChangeTo;
	public bool Repeated;
	public (string, string)[]? MessagesInfo;
	public string Name;
	public ulong ParentId;
	public ulong? ConditionId;
	public string? GameTimeContext;
	// Demo/Alpha editor-side fields, kept verbatim so they survive a roundtrip.
	public string? DisplayName;
	public string? TimeLinePosition;
	public string? EventType;
	public string? Enabled;
	public string? ParentFolder;

	public override int GetHashCode() => Id.GetHashCode();
}
