using System.Collections.Generic;
using P2XMLEditor.GameData.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;

namespace P2XMLEditor.GameData.VirtualMachineElements.Helper;

/// <summary>
/// Whether a value of one declared type may fill a slot of another.
///
/// The engine's rule is ported as <see cref="IsTypesCompatibleEngine"/>. Accepts agrees with
/// it on numbers (no float into an integer slot) and deliberately differs by being looser:
/// Unknown and null pass on either side (the engine refuses a null value type), cross-base
/// matches within the object, Sample and Blueprint families pass (the engine requires equal
/// base types and matching special types), and functional narrowing is ignored.
///
/// This is what stops the editor offering an object reference for a System.Boolean. It is
/// deliberately a little looser than exact equality, because the data is: the Sample family
/// (ISampleRef, IModel, ILipSyncObject, …) is one runtime type behind several declarations,
/// and IBlueprintRef and IBlueprintRefStorable are used interchangeably. Anything it cannot
/// prove — an Unknown on either side, a by-name lookup resolved at runtime — is allowed
/// through, so the filter never blocks an edit it merely fails to understand.
/// </summary>
public static class VmTypeCompatibility {
	private static readonly HashSet<VmType> Numeric = [VmType.Int32, VmType.Single, VmType.UInt64];
	private static readonly HashSet<VmType> Blueprint = [VmType.BlueprintRef, VmType.BlueprintRefStorable];

	public static bool Accepts(VmTypeInfo? expected, VmTypeInfo? declared) {
		if (expected == null || declared == null) return true;
		if (expected.BaseType == VmType.Unknown || declared.BaseType == VmType.Unknown) return true;

		if (expected.BaseType == declared.BaseType)
			return expected.BaseType != VmType.List || ElementTypesAgree(expected, declared);

		// Engine VMTypeUtility.cs:33-34: a float never fills an integer slot; integers fill either.
		if (Numeric.Contains(expected.BaseType) && Numeric.Contains(declared.BaseType))
			return expected.BaseType == VmType.Single || declared.BaseType != VmType.Single;
		if (Blueprint.Contains(expected.BaseType) && Blueprint.Contains(declared.BaseType)) return true;
		if (IsObjectFamily(expected) && IsObjectFamily(declared) &&
			(IsGenericObjectRef(expected) || IsGenericObjectRef(declared)))
			return true;

		// Several VmTypes are distinct declarations of one runtime type; those are the same
		// slot as far as a value is concerned.
		var expectedSystem = VmTypeHelper.GetSystemType(expected.BaseType);
		var declaredSystem = VmTypeHelper.GetSystemType(declared.BaseType);
		return expectedSystem != null && expectedSystem == declaredSystem;
	}

	/// <summary>
	/// Port of the engine's single compatibility rule, VMTypeUtility.IsTypesCompatible
	/// (VirtualMachine.Common/PLVirtualMachine/Common/EngineAPI/VMTypeUtility.cs:20-63), onto
	/// VmTypeInfo. <paramref name="expected"/> is the engine's firstType (the slot),
	/// <paramref name="declared"/> its secondType (the value). <paramref name="isWeak"/> is the
	/// mode CommonVariable.cs:264 uses for the literal "none".
	///
	/// Where our model is coarser than the engine's VMType the port is approximate, noted inline:
	/// blueprint ancestry is not modelled (functional dependencies come from the generated
	/// <see cref="VmFunctionalDependencies"/>), and VmTypes that are really "base%special" are split back apart.
	/// </summary>
	public static bool IsTypesCompatibleEngine(VmTypeInfo? expected, VmTypeInfo? declared, bool isWeak = false) {
		// :24-29
		if (expected == null) return true;
		if (declared == null) return false;
		// :31 - Unknown stands in for typeof(object).
		if (expected.BaseType == VmType.Unknown || declared.BaseType == VmType.Unknown) return true;
		// :33-34
		if (Numeric.Contains(expected.BaseType) && Numeric.Contains(declared.BaseType))
			return expected.BaseType == VmType.Single || declared.BaseType != VmType.Single;
		// :35-36 - each enum is its own VmType, so name equality is base equality.
		if (EnumTypeOf(expected) != null && EnumTypeOf(declared) != null)
			return expected.BaseType == declared.BaseType;
		var (expectedBase, expectedSpecial) = EngineBase(expected.BaseType);
		var (declaredBase, declaredSpecial) = EngineBase(declared.BaseType);
		// :37 with :62 - different base types never match.
		if (expectedBase != declaredBase) return false;
		// :39-40
		if (!IsEngineRef(expectedBase) && expectedBase != VmType.List || isWeak) return true;
		// :41-42 - the engine's GetListElementType never returns null (VMType.cs:137-140 falls
		// back to object), so a missing element type here behaves as Unknown.
		if (expectedBase == VmType.List)
			return IsTypesCompatibleEngine(expected.UnderlyingType ?? VmTypeInfo.Unknown,
				declared.UnderlyingType ?? VmTypeInfo.Unknown);
		// :43-46 - a special type is either a fixed suffix of the VmType or a functional mask
		// (plus ObjBlueprint for a blueprint-special IObjRef).
		var expectedFunctional = expected.RequiredComponents.Mask & ~VmComponent.Common;
		var declaredFunctional = declared.RequiredComponents.Mask & ~VmComponent.Common;
		var expectedPlain = expectedSpecial == "" && expectedFunctional == VmComponent.None &&
			expected.ObjBlueprint == null;
		var declaredPlain = declaredSpecial == "" && declaredFunctional == VmComponent.None &&
			declared.ObjBlueprint == null;
		if (expectedPlain) return true;
		if (expectedBase is VmType.GameObject or VmType.BlueprintRef or VmType.Sample && declaredPlain) return true;
		if (expectedSpecial != declaredSpecial) return false;
		if (expectedFunctional == declaredFunctional && ReferenceEquals(expected.ObjBlueprint, declared.ObjBlueprint))
			return true;
		// :47-49 - GetDependedFunctional(secondType.SpecialType). The table is keyed by bare
		// component names ("Gate") while a functional SpecialType always carries the "cf_" prefix
		// (VMType.cs:55,167,374), and the non-functional specials ("IModel", "TalkingGraph", …)
		// are not components, so this lookup returns "" and never matches a non-empty
		// specialType1. Nothing to port; the table is used where it does bite, below.
		// :50-55 - functional special; CompareFunctionalList :65-74, where the value's parts are
		// taken withDepended (VMType.cs:202-210): each part plus its one direct dependency.
		// Blueprint ancestry (:54) is approximated by the functional comparison alone.
		if (expectedFunctional != VmComponent.None) {
			if (expected.ObjBlueprint != null && declared.ObjBlueprint == null) return false;
			var declaredWithDepended = VmFunctionalDependencies.WithDepended(declaredFunctional);
			return (expectedFunctional & ~declaredWithDepended) == VmComponent.None;
		}
		return false;
	}

	/// <summary>VmTypes that the engine spells "base%special", split back into the two.</summary>
	private static (VmType Base, string Special) EngineBase(VmType type) => type switch {
		VmType.Talking => (VmType.State, "TalkingGraph"),
		VmType.SampleRefModel => (VmType.Sample, "IModel"),
		VmType.SampleRefLipSync => (VmType.Sample, "ILipSyncObject"),
		VmType.SampleRefSnapshot => (VmType.Sample, "ISnapshot"),
		VmType.SampleRefBlueprint => (VmType.Sample, "IBlueprintObject"),
		VmType.BlueprintRefStorable => (VmType.BlueprintRef, "cf_Storable"),
		_ => (type, "")
	};

	/// <summary>
	/// Types implementing the engine's IRef (IObjRef, IStateRef, ISampleRef, IBlueprintRef,
	/// ITextRef, IGameModeRef, ILogicMapRef). ISceneRef/ICharacterRef/IQuestRef/IBranchRef are
	/// not in the engine source; they are treated as references too.
	/// </summary>
	private static bool IsEngineRef(VmType type) => type is VmType.GameObject or VmType.State or VmType.Sample
		or VmType.BlueprintRef or VmType.GameString or VmType.GameMode or VmType.MindMap or VmType.Scene
		or VmType.Quest or VmType.Character or VmType.Branch;

	/// <summary>
	/// One world object under several declarations: IObjRef, IEntity, and the narrower
	/// ICharacterRef / ISceneRef.
	/// </summary>
	private static bool IsObjectFamily(VmTypeInfo type) {
		if (type.BaseType == VmType.EntityRef) return true;
		var systemType = VmTypeHelper.GetSystemType(type.BaseType);
		return systemType != null && typeof(GameObject).IsAssignableFrom(systemType);
	}

	/// <summary>
	/// The two declarations that name a world object without saying which kind: IObjRef, the
	/// general reference, and IEntity, the same object named as the engine entity it is placed
	/// as. Either fits against any specific object reference, and the shipped data relies on
	/// it — Position.GetRegion returns IEntity and is compared against IObjRef%cf_Region
	/// parameters and against hierarchy paths thirteen times across the two corpora.
	///
	/// Two *specific* references still have to agree, which is why this is a separate test:
	/// ICharacterRef against ISceneRef is a mistake, not a widening. Blueprint references are
	/// outside the family entirely — a blueprint is the template, not the object.
	/// </summary>
	private static bool IsGenericObjectRef(VmTypeInfo type) =>
		type.BaseType is VmType.EntityRef or VmType.GameObject;

	/// <summary>An untyped list fits any list; two typed lists have to agree on the element.</summary>
	private static bool ElementTypesAgree(VmTypeInfo expected, VmTypeInfo declared) =>
		expected.UnderlyingType == null || declared.UnderlyingType == null ||
		Accepts(expected.UnderlyingType, declared.UnderlyingType);

	/// <summary>Convenience for the many places holding an xml type string rather than a VmTypeInfo.</summary>
	public static bool Accepts(VmTypeInfo? expected, string? declaredXmlType, Core.VirtualMachine vm) {
		if (expected == null || string.IsNullOrEmpty(declaredXmlType)) return true;
		try {
			return Accepts(expected, VmTypeHelper.GetVmTypeInfo(declaredXmlType, vm));
		} catch {
			return true;
		}
	}

	/// <summary>
	/// Whether a value of the declared type demonstrably fits the slot.
	///
	/// The difference from <see cref="Accepts(VmTypeInfo?, VmTypeInfo?)"/> is what happens when
	/// the declared type cannot be worked out: Accepts lets it through, because it judges values
	/// already stored in the data and hiding one would be worse than showing a doubtful one.
	/// This one refuses, because it builds the lists the user picks from, and offering a
	/// candidate that cannot be shown to fit is how the wrong type gets chosen in the first
	/// place. An unknown *expected* type still filters nothing — there is no slot type to
	/// disagree with.
	/// </summary>
	public static bool Matches(VmTypeInfo? expected, VmTypeInfo? declared) {
		if (expected == null || expected.BaseType == VmType.Unknown) return true;
		if (declared == null || declared.BaseType == VmType.Unknown) return false;
		return Accepts(expected, declared);
	}

	public static bool Matches(VmTypeInfo? expected, string? declaredXmlType, Core.VirtualMachine vm) {
		if (expected == null || expected.BaseType == VmType.Unknown) return true;
		if (string.IsNullOrEmpty(declaredXmlType)) return false;
		try {
			return Matches(expected, VmTypeHelper.GetVmTypeInfo(declaredXmlType, vm));
		} catch {
			return false;
		}
	}

	/// <summary>
	/// True when a parameter's declared type really is an object reference. Unlike
	/// <see cref="Accepts(VmTypeInfo?, string?, Core.VirtualMachine)"/> this does not give an
	/// unresolvable type the benefit of the doubt: it backs the pickers that offer "the object
	/// held by this parameter", where anything that is not an IObjRef cannot hold one.
	/// </summary>
	public static bool IsObjectValued(string? declaredXmlType, Core.VirtualMachine vm) {
		if (string.IsNullOrEmpty(declaredXmlType)) return false;
		try {
			return VmTypeHelper.GetVmTypeInfo(declaredXmlType, vm).BaseType == VmType.GameObject;
		} catch {
			return false;
		}
	}

	/// <summary>True for slots that hold a reference to a VM element rather than a value.</summary>
	public static bool IsElementLike(VmTypeInfo? type) {
		if (type == null) return false;
		if (type.BaseType is VmType.GameObject or VmType.EntityRef or VmType.BlueprintRef
			or VmType.BlueprintRefStorable)
			return true;
		var systemType = VmTypeHelper.GetSystemType(type.BaseType);
		return systemType != null && typeof(Abstract.VmElement).IsAssignableFrom(systemType);
	}

	/// <summary>True for slots whose value is typed in, rather than chosen from the data.</summary>
	/// <summary>
	/// Types whose value is written out rather than referenced.
	///
	/// TypeValue is one of them: a VMType slot takes a type name, optionally narrowed by
	/// functional component — "IObjRef%cf_Building", or "IObjRef%cf_Common&amp;Gate" for a
	/// conjunction. That is a value the engine reads whole, not a reference to anything, so it
	/// belongs here; without it a VMType slot offers no way to fill it at all.
	/// </summary>
	public static bool IsLiteralLike(VmTypeInfo? type) =>
		type == null || type.BaseType is VmType.Unknown or VmType.Boolean or VmType.Int32 or VmType.Single
			or VmType.String or VmType.UInt64 or VmType.GameTime or VmType.TypeValue || EnumTypeOf(type) != null;

	public static System.Type? EnumTypeOf(VmTypeInfo? type) {
		if (type == null) return null;
		var systemType = VmTypeHelper.GetSystemType(type.BaseType);
		return systemType is { IsEnum: true } ? systemType : null;
	}
}
