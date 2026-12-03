namespace P2XMLEditor.Parsing.RawData;

public struct RawGameObjectData {
	public ulong Id;
	public string? WorldPositionGuid;
	public string? EngineTemplateId;
	public string? EngineBaseTemplateId;
	public bool Instantiated;
	public bool Static;
	public string[]? InheritanceInfo;
	public ulong[]? FunctionalComponentIds;
	public ulong? EventGraphId;
	public ulong[]? ChildObjectIds;
	public ulong[]? EventIds;
	public (string, ulong)[]? CustomParamIds;
	public (string, ulong)[]? StandartParamIds;
	public string? GameTimeContext;
	public string Name;
	public ulong ParentId;
	// Demo/Alpha editor-side fields, kept verbatim so they survive a roundtrip (null when absent).
	public string? BlueprintCategory;
	public string? GameTextObjects; // inner XML of GameTextObjects.List; "" when present but empty
	public string? ParentFolder;
	public string? EngineBaseTemplatePath;
	public string? EngineChildsData;

	public override int GetHashCode() => Id.GetHashCode();
}
