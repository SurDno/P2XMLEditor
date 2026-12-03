namespace P2XMLEditor.Parsing.RawData;

public struct RawBlueprintData {
	public ulong Id;
	public bool Static;
	public ulong[] FunctionalComponentIds;
	public ulong? EventGraphId;
	public (string, ulong)[] StandartParamIds;
	public (string, ulong)[] CustomParamIds;
	public string? GameTimeContext;
	public string Name;
	public ulong? ParentId;
	// Demo/Alpha editor-side fields, kept verbatim so they survive a roundtrip (null when absent).
	public string? BlueprintCategory;
	public string? GameTextObjects; // inner XML of GameTextObjects.List; "" when present but empty
	public string? ParentFolder;
	public string[]? InheritanceInfo;
	public ulong[]? EventIds;
	public ulong[]? ChildObjectIds;

	public override int GetHashCode() => Id.GetHashCode();
}
