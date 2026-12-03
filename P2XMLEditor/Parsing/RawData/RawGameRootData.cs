using System.Collections.Generic;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;

namespace P2XMLEditor.Parsing.RawData;

public struct RawGameRootData {
	public ulong Id;
	public ulong[] SampleIds;
	public ulong[] LogicMapIds;
	public ulong[] GameModeIds;
	public Dictionary<string, string> BaseToEngineGuidsTable;
	public Dictionary<ulong, Dictionary<ChildContainerType, ulong[]>> HierarchyScenesStructure;
	public string[]? HierarchyEngineGuidsTable; // null when absent (Demo/Alpha)
	public bool WorldObjectSaveOptimizeMode;
	public ulong[] FunctionalComponentIds;
	public ulong? EventGraphId;
	public ulong[]? ChildObjectIds;
	public ulong[]? EventIds;
	public (string, ulong)[] CustomParamIds;
	public (string, ulong)[] StandartParamIds;
	public string Name;
	// Demo/Alpha editor-side fields, kept verbatim (null when absent).
	public string[]? CustomTypeIds;
	public string? SaveToXMLTime;
	public string[]? CacheInfo;
	public string[]? GameTextObjectIds;

	public override int GetHashCode() => Id.GetHashCode();
}
