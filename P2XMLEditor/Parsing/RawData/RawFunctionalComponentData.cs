namespace P2XMLEditor.Parsing.RawData;

public struct RawFunctionalComponentData {
	public ulong Id;
	public ulong[]? EventIds;
	public bool Main;
	public long LoadPriority;
	public string Name;
	public ulong ParentId;
	// Demo/Alpha editor-side fields, kept verbatim so they survive a roundtrip.
	public string? Required;
	public string? Enabled;
	public string? ObjectType;
	public string? EngineData;
	public string? UsingConditions; // inner XML of UsingConditions.List; "" when present but empty

	public override int GetHashCode() => Id.GetHashCode();
}
