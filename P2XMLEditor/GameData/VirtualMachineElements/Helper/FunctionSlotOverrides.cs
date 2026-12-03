using System.Collections.Generic;
using P2XMLEditor.GameData.Enums;

namespace P2XMLEditor.GameData.VirtualMachineElements.Helper;

/// <summary>How a slot's value stands for the object it refers to.</summary>
public enum SlotValueForm {
	/// <summary>An id, an engine GUID or a hierarchy — the ordinary object reference.</summary>
	Reference,

	/// <summary>The object's name, written as a plain string.</summary>
	Name,

	/// <summary>
	/// The serialized name of a component kind ("Common", "Storage", ...), written as a plain
	/// string. The engine resolves it with VMBaseEntity.GetComponentByName.
	/// </summary>
	ComponentName,

	/// <summary>
	/// A custom event of the blueprint's FlowCanvas graph, written as a plain string. The VM
	/// does not declare these; suggestions come from <see cref="NameSlotSources"/>.
	/// </summary>
	EventName,

	/// <summary>A shared variable of the behavior tree asset, written as a plain string.</summary>
	BehaviorVariable,

	/// <summary>A key in the player profile (Saves/Profiles.xml), written as a plain string.</summary>
	ProfileKey,

	/// <summary>
	/// A string the engine splits into a list (template names, tags, roots, flags...). The
	/// constraint's <see cref="SlotConstraint.ListFormat"/> says exactly how.
	/// </summary>
	DelimitedList
}

/// <summary>
/// What a particular function parameter really accepts, beyond the type its declaration
/// happens to carry.
/// </summary>
/// <param name="Form">Whether the slot names its object or references it.</param>
/// <param name="RequiredComponent">
/// A component the object must have, or None for no restriction.
/// </param>
/// <param name="ListFormat">For <see cref="SlotValueForm.DelimitedList"/>, how the string splits.</param>
public sealed record SlotConstraint(SlotValueForm Form, VmComponent RequiredComponent = VmComponent.None,
	DelimitedListFormat? ListFormat = null);

/// <summary>
/// Per-function narrowing of what an argument accepts.
///
/// The generated function classes only carry a CLR type per parameter, and that type is often
/// wider than the truth: Market.SetMultiStorablesFixedPrices declares its first argument as a
/// string when it is the name of a storable object, and the ByTemplate family declares an
/// EntityRef when only a storable will do. The declaration cannot say so, and the classes are
/// generated, so the extra knowledge lives here rather than in an attribute a regeneration
/// would erase.
///
/// Each entry below is checked against the corpus before being added — see the remarks on the
/// table. Anything absent falls back to the declared type, so this can be filled in as more
/// functions are pinned down.
/// </summary>
public static class FunctionSlotOverrides {
	/// <summary>
	/// Keyed by function name and the slot's declared property name.
	///
	/// Storable-by-name: all 1109 uses of Market.SetMultiStorablesFixedPrices in
	/// PathologicSandbox pass an object name, and 1071 of those name an object carrying the
	/// Storable component. The remaining 38 pass "Pathologic", which is a real object without
	/// that component — so the list guides without being a hard gate, and the control stays
	/// editable.
	///
	/// Storable-by-reference: every one of the 381 ByTemplate calls whose Template argument is
	/// written as a plain object id points at an object carrying Storable; the rest are engine
	/// GUIDs for the same kinds of object.
	///
	/// Component-by-name: the GameComponent group operations (SetCustomTagsDistribution,
	/// ProcessCustomVarGroupObjectAction, SetCustom[Var]GroupObjectStatuses) take a component
	/// name which GameComponent passes straight to GetComponentByName as a filter over the
	/// objects under the root. The corpus only ever writes a known component name there.
	/// </summary>
	private static readonly Dictionary<(string Function, string Slot), SlotConstraint> Overrides = new() {
		[("Market.SetMultiStorablesFixedPrices", "StorageGroup")] = new(SlotValueForm.Name, VmComponent.Storable),
		[("Market.SetMultiStorablesPricesFactor", "StorageGroup")] = new(SlotValueForm.Name, VmComponent.Storable),

		[("Storage.PickUpByTemplate", "Template")] = new(SlotValueForm.Reference, VmComponent.Storable),
		[("Storage.PickUpByTemplate_v1", "Template")] = new(SlotValueForm.Reference, VmComponent.Storable),
		[("Storage.PickUpToInentoryByTemplate", "Template")] = new(SlotValueForm.Reference, VmComponent.Storable),
		[("Storage.AddItemOrDropByTemplate", "Template")] = new(SlotValueForm.Reference, VmComponent.Storable),

		[("GameComponent.SetCustomTagsDistribution", "Component")] = new(SlotValueForm.ComponentName),
		[("GameComponent.ProcessCustomVarGroupObjectAction", "ActionName")] = new(SlotValueForm.ComponentName),
		[("GameComponent.SetCustomGroupObjectStatuses", "FuncComponentName")] = new(SlotValueForm.ComponentName),
		[("GameComponent.SetCustomVarGroupObjectStatuses", "StatusName")] = new(SlotValueForm.ComponentName),

		// Template-by-name: GlobalMarketManager splits these on ';' and keys its trade price
		// table by each storable template's name, falling back to "Pathologic" — the same
		// convention as Market.SetMultiStorables*. Corpus: SetBaseItemTradePrices 223/223 names
		// are Storable objects (Sandbox 156, MarbleNest 67); SetBaseItemTradePriceFactors 1398 of
		// 1399 (the other is "Pathologic"). SetItemStackCount is unused but takes the same list.
		[("GlobalMarketManager.SetBaseItemTradePrices", "ItemEntity")] = new(SlotValueForm.Name, VmComponent.Storable),
		[("GlobalMarketManager.SetBaseItemTradePriceFactors", "ItemEntity")] = new(SlotValueForm.Name, VmComponent.Storable),
		[("GlobalMarketManager.SetItemStackCount", "ItemTemplatesNames")] = new(SlotValueForm.Name, VmComponent.Storable),
		// Free-text names forwarded outside the VM; see NameSlotSources for where each goes and
		// where its suggestions come from.
		[("BlueprintComponent.SendEvent", "EventName")] = new(SlotValueForm.EventName),
		[("BehaviorComponent.SetValue", "VariableName")] = new(SlotValueForm.BehaviorVariable),
		[("BehaviorComponent.SetBoolValue", "VariableName")] = new(SlotValueForm.BehaviorVariable),
		[("BehaviorComponent.SetIntValue", "VariableName")] = new(SlotValueForm.BehaviorVariable),
		[("BehaviorComponent.SetFloatValue", "VariableName")] = new(SlotValueForm.BehaviorVariable),
		[("GameComponent.GetProfileValue", "ProfileName")] = new(SlotValueForm.ProfileKey),
		[("GameComponent.GetProfileBoolValue", "ProfileName")] = new(SlotValueForm.ProfileKey),
		[("GameComponent.GetProfileIntValue", "ProfileName")] = new(SlotValueForm.ProfileKey),
		[("GameComponent.GetProfileFloatValue", "ProfileName")] = new(SlotValueForm.ProfileKey),
		[("GameComponent.SetProfileValue", "ProfileName")] = new(SlotValueForm.ProfileKey),
		[("GameComponent.SetProfileBoolValue", "ProfileName")] = new(SlotValueForm.ProfileKey),
		[("GameComponent.SetProfileIntValue", "ProfileName")] = new(SlotValueForm.ProfileKey),
		[("GameComponent.SetProfileFloatValue", "ProfileName")] = new(SlotValueForm.ProfileKey)
	};

	public static SlotConstraint? For(string functionName, string slotName) =>
		ListSlots.GetValueOrDefault((functionName, slotName)) ?? Overrides.GetValueOrDefault((functionName, slotName));

	private static SlotConstraint List(DelimitedListFormat format, VmComponent required = VmComponent.None) =>
		new(SlotValueForm.DelimitedList, required, format);

	/// <summary>
	/// String slots the engine splits into a list, keyed like <see cref="Overrides"/> and
	/// consulted first. The generated property names are not always the engine's — several
	/// functions carry names shifted off by one — so every entry was matched to the engine
	/// signature by position, not by name; the parse each format mirrors is documented on
	/// <see cref="DelimitedListFormat"/>. Every corpus value of every slot listed here splits
	/// and re-joins byte-identically.
	///
	/// The Market.SetMultiStorables* name slots are listed here too, and so take precedence
	/// over their Name entry above: the corpus writes several ';'-joined names there.
	/// </summary>
	private static readonly Dictionary<(string Function, string Slot), SlotConstraint> ListSlots = new() {
		// itemTemplatesNames
		[("GlobalMarketManager.SetBaseItemTradePrices", "ItemEntity")] = List(DelimitedListFormat.StorableNames, VmComponent.Storable),
		[("GlobalMarketManager.SetBaseItemTradePriceFactors", "ItemEntity")] = List(DelimitedListFormat.StorableNames, VmComponent.Storable),
		[("GlobalMarketManager.SetItemStackCount", "ItemTemplatesNames")] = List(DelimitedListFormat.StorableNames, VmComponent.Storable),
		[("Market.SetMultiStorablesFixedPrices", "StorageGroup")] = List(DelimitedListFormat.StorableNames, VmComponent.Storable),
		[("Market.SetMultiStorablesPricesFactor", "StorageGroup")] = List(DelimitedListFormat.StorableNames, VmComponent.Storable),

		// GlobalStorageManager: (storagesRootInfo, storageTags, storageTypes)
		[("GlobalStorageManager.FreeStorages", "StorageGroup")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.FreeStorages", "Probability")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.FreeStorages", "Source")] = List(DelimitedListFormat.TagList),
		[("GlobalStorageManager.FreeStoragesAssync", "StoragesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.FreeStoragesAssync", "StorageTags")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.FreeStoragesAssync", "StorageTypes")] = List(DelimitedListFormat.TagList),
		[("GlobalStorageManager.ResetTags", "StorageGroup")] = List(DelimitedListFormat.RootPathList),
		// (storagesRootInfo, storagTagDistributionInfo, storageTypes)
		[("GlobalStorageManager.SetTagsDistribution", "StoragesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.SetTagsDistribution", "StoragTagDistributionInfo")] = List(DelimitedListFormat.TagDistribution),
		[("GlobalStorageManager.SetTagsDistribution", "StorageTypes")] = List(DelimitedListFormat.TagList),
		// (storagesRootInfo, storageTags, containerTypes, storagTagDistributionInfo, storageTypes)
		[("GlobalStorageManager.SetContainerTagsDistribution", "StorageGroup")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.SetContainerTagsDistribution", "MinCount")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.SetContainerTagsDistribution", "MaxCount")] = List(DelimitedListFormat.TagList),
		[("GlobalStorageManager.SetContainerTagsDistribution", "Tags")] = List(DelimitedListFormat.TagDistribution),
		[("GlobalStorageManager.SetContainerTagsDistribution", "Weights")] = List(DelimitedListFormat.TagList),
		[("GlobalStorageManager.SetContainerTagsComplexDistribution", "StoragesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.SetContainerTagsComplexDistribution", "StorageTags")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.SetContainerTagsComplexDistribution", "ContainerTypes")] = List(DelimitedListFormat.TagList),
		[("GlobalStorageManager.SetContainerTagsComplexDistribution", "StoragTagDistributionInfo")] = List(DelimitedListFormat.TagDistribution),
		[("GlobalStorageManager.SetContainerTagsComplexDistribution", "StorageTypes")] = List(DelimitedListFormat.TagList),
		// (storagesRootInfo, storageTags, containerTypes, containerTags, containerParamsData, storageTypes)
		[("GlobalStorageManager.SetStorageContainerParams", "StorageGroup")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.SetStorageContainerParams", "MinItems")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.SetStorageContainerParams", "MaxItems")] = List(DelimitedListFormat.TagList),
		[("GlobalStorageManager.SetStorageContainerParams", "Title")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.SetStorageContainerParams", "OpenAction")] = List(DelimitedListFormat.ParamsArray),
		[("GlobalStorageManager.SetStorageContainerParams", "FurnitureTemplates")] = List(DelimitedListFormat.TagList),
		// (storagesRootInfo, storageTags, sMinValue, sMaxValue, itemTemplateGuidStr, storageTypes)
		[("GlobalStorageManager.AddItemsToStorages", "StoragesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.AddItemsToStorages", "StorageTags")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.AddItemsToStorages", "StorageTypes")] = List(DelimitedListFormat.TagList),
		// (storagesRootInfo, storageTags, containerTypes, containerTags, itemTemplateGuidStr, storageTypes)
		[("GlobalStorageManager.AddItemsToStoragesLinear", "StoragesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalStorageManager.AddItemsToStoragesLinear", "StorageTags")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.AddItemsToStoragesLinear", "ContainerTypes")] = List(DelimitedListFormat.TagList),
		[("GlobalStorageManager.AddItemsToStoragesLinear", "ContainerTags")] = List(DelimitedListFormat.MultiTagList),
		[("GlobalStorageManager.AddItemsToStoragesLinear", "StorageTypes")] = List(DelimitedListFormat.TagList),

		// GlobalDoorsManager: gatesRootInfo, and SetGatesAllStates' gateStatuses
		[("GlobalDoorsManager.SetGatesOpeningState", "GatesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalDoorsManager.SetGatesLockState", "GatesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalDoorsManager.SetGatesAllStates", "GatesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GlobalDoorsManager.SetGatesAllStates", "GateStatuses")] = List(DelimitedListFormat.BoolStatuses),

		// GameComponent group operations
		[("GameComponent.ResetCustomTags", "RootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GameComponent.ProcessCustomGroupObjectAction", "StoragesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GameComponent.SetCustomTagsDistribution", "Context")] = List(DelimitedListFormat.RootPathList),
		[("GameComponent.SetCustomTagsDistribution", "Distribution")] = List(DelimitedListFormat.TagDistribution),
		[("GameComponent.SetCustomGroupObjectStatuses", "StoragesRootInfo")] = List(DelimitedListFormat.RootPathList),
		[("GameComponent.SetCustomGroupObjectStatuses", "ObjectStatusesData")] = List(DelimitedListFormat.BoolStatuses),
		// (storagesRootInfo, funcComponentName, tags, customTags, actionInfo | objectStatusesData, operationVolume)
		[("GameComponent.ProcessCustomVarGroupObjectAction", "GroupName")] = List(DelimitedListFormat.RootPathList),
		[("GameComponent.ProcessCustomVarGroupObjectAction", "ParamA")] = List(DelimitedListFormat.MultiTagList),
		[("GameComponent.ProcessCustomVarGroupObjectAction", "ParamB")] = List(DelimitedListFormat.MultiTagList),
		[("GameComponent.SetCustomVarGroupObjectStatuses", "GroupName")] = List(DelimitedListFormat.RootPathList),
		[("GameComponent.SetCustomVarGroupObjectStatuses", "ParamA")] = List(DelimitedListFormat.MultiTagList),
		[("GameComponent.SetCustomVarGroupObjectStatuses", "ValueA")] = List(DelimitedListFormat.MultiTagList),
		[("GameComponent.SetCustomVarGroupObjectStatuses", "ParamB")] = List(DelimitedListFormat.BoolStatuses)
	};
}
