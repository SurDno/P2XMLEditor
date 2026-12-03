using System;
using System.Collections.Generic;
using System.Linq;

namespace P2XMLEditor.GameData.VirtualMachineElements.Helper;

/// <summary>What one field of a list row holds, which decides how it is offered and checked.</summary>
public enum DelimitedFieldKind {
	/// <summary>Free text the engine compares verbatim (a tag, a component tag, a type name).</summary>
	Text,

	/// <summary>
	/// The name of a storable template, matched by GlobalMarketManager / Market against
	/// <c>IBlueprint.Name</c>. "Pathologic" is always present in the engine's price table.
	/// </summary>
	StorableName,

	/// <summary>Read with <c>StringUtility.ToInt32</c>: anything int.TryParse rejects becomes 0.</summary>
	Integer,

	/// <summary>An Int32 the engine reads as a boolean: greater than zero is true.</summary>
	Flag
}

/// <summary>One column of a list row.</summary>
public sealed record DelimitedField(string Label, DelimitedFieldKind Kind);

/// <summary>
/// One element of a list string as it was split: its exact text, the fields it breaks into,
/// and whether it is one of the format's marker tokens rather than a data row.
/// </summary>
public sealed class DelimitedRow {
	public DelimitedRow(string original, string[] fields, bool isMarker) {
		Original = original;
		Fields = fields;
		IsMarker = isMarker;
	}

	/// <summary>The element's text exactly as it sat between separators, or null for a new row.</summary>
	public string? Original { get; }

	public string[] Fields { get; }

	public bool IsMarker { get; }
}

/// <summary>A list string taken apart: an optional verbatim head, then its elements.</summary>
public sealed class DelimitedListValue {
	public DelimitedListValue(string head, List<DelimitedRow> rows, string emptyText) {
		Head = head;
		Rows = rows;
		EmptyText = emptyText;
	}

	/// <summary>Text before the list proper (through the head separator), kept verbatim.</summary>
	public string Head { get; }

	public List<DelimitedRow> Rows { get; }

	/// <summary>What an empty list is written as — the sentinel the value was loaded with.</summary>
	public string EmptyText { get; }
}

/// <summary>
/// How the engine takes a string argument apart into a list, mirrored so the editor can show
/// it as rows and put it back together.
///
/// Splitting here never drops anything: the elements are split with a plain
/// <c>string.Split(separator)</c>, keeping empty ones even where the engine passes
/// RemoveEmptyEntries, and every element remembers its own text. <see cref="Join"/> writes an
/// element whose fields were not changed as that original text, so an untouched value comes
/// back byte for byte, and an edited one only differs in the rows that were edited. What the
/// engine would make of the result is reported by <see cref="Validate"/>, not enforced.
/// </summary>
public sealed class DelimitedListFormat {
	private DelimitedListFormat(string name, string description, string separator, string? fieldSeparator,
		IReadOnlyList<DelimitedField> fields, int minFields, bool engineDropsEmpty, IReadOnlyList<string> emptySentinels,
		IReadOnlyList<string> markers, string? markerPrefix, string? headSeparator, string? unsupportedPrefix,
		bool uniqueFirstField) {
		Name = name;
		Description = description;
		Separator = separator;
		FieldSeparator = fieldSeparator;
		Fields = fields;
		MinFields = minFields;
		EngineDropsEmpty = engineDropsEmpty;
		EmptySentinels = emptySentinels;
		Markers = markers;
		MarkerPrefix = markerPrefix;
		HeadSeparator = headSeparator;
		UnsupportedPrefix = unsupportedPrefix;
		UniqueFirstField = uniqueFirstField;
	}

	public string Name { get; }
	public string Description { get; }

	/// <summary>Between elements.</summary>
	public string Separator { get; }

	/// <summary>Between the fields of one element, or null when an element is a single field.</summary>
	public string? FieldSeparator { get; }

	public IReadOnlyList<DelimitedField> Fields { get; }

	/// <summary>Fields an element must have; the rest are optional and trail.</summary>
	public int MinFields { get; }

	/// <summary>Whether the engine splits with RemoveEmptyEntries, so an empty element is skipped.</summary>
	public bool EngineDropsEmpty { get; }

	/// <summary>Whole values the engine reads as "no list at all" ("" and "0").</summary>
	public IReadOnlyList<string> EmptySentinels { get; }

	/// <summary>Elements that are flags for the whole list rather than data ("&amp;OP&amp;AND&amp;").</summary>
	public IReadOnlyList<string> Markers { get; }

	/// <summary>A prefix marking an element as a list-level setting ("SUB&amp;PERCENT100").</summary>
	public string? MarkerPrefix { get; }

	/// <summary>A separator after which the list proper starts ("&amp;ROOT&amp;PATH&amp;VAR").</summary>
	public string? HeadSeparator { get; }

	/// <summary>A prefix announcing a shape this editor does not take apart ("COMPLEX&amp;DISTRIB").</summary>
	public string? UnsupportedPrefix { get; }

	/// <summary>Whether two rows with the same first field break the engine (a Dictionary.Add).</summary>
	public bool UniqueFirstField { get; }

	public bool IsMarkerText(string element) =>
		Markers.Contains(element) || (MarkerPrefix != null && element.StartsWith(MarkerPrefix, StringComparison.Ordinal));

	/// <summary>Whether this editor can take the value apart at all.</summary>
	public bool CanSplit(string text) =>
		UnsupportedPrefix == null || !text.StartsWith(UnsupportedPrefix, StringComparison.Ordinal);

	public DelimitedListValue Split(string text) {
		if (EmptySentinels.Contains(text))
			return new DelimitedListValue("", [], text);

		var head = "";
		var body = text;
		if (HeadSeparator != null) {
			var at = text.IndexOf(HeadSeparator, StringComparison.Ordinal);
			if (at >= 0) {
				head = text[..(at + HeadSeparator.Length)];
				body = text[(at + HeadSeparator.Length)..];
			}
		}

		var rows = new List<DelimitedRow>();
		foreach (var element in body.Split(Separator)) {
			var isMarker = IsMarkerText(element);
			rows.Add(new DelimitedRow(element, isMarker ? [element] : SplitFields(element), isMarker));
		}
		return new DelimitedListValue(head, rows, EmptySentinels.Count > 0 ? EmptySentinels[0] : "");
	}

	public string[] SplitFields(string element) =>
		FieldSeparator == null ? [element] : element.Split(FieldSeparator);

	/// <summary>
	/// One element's text. Unchanged fields give back the original text exactly; changed ones
	/// are joined, leaving off optional trailing fields that are empty.
	/// </summary>
	public string JoinRow(DelimitedRow row, IReadOnlyList<string> fields) {
		if (row.Original != null && fields.SequenceEqual(row.Fields, StringComparer.Ordinal))
			return row.Original;
		if (row.IsMarker || FieldSeparator == null) return fields.Count > 0 ? fields[0] : "";
		var count = fields.Count;
		while (count > Math.Max(MinFields, 1) && fields[count - 1].Length == 0) count--;
		return string.Join(FieldSeparator, fields.Take(count));
	}

	/// <summary>Puts a list back together from its head and element texts.</summary>
	public string Join(string head, IReadOnlyList<string> elements, string emptyText) {
		if (elements.Count == 0) return head.Length == 0 ? emptyText : head;
		return head + string.Join(Separator, elements);
	}

	/// <summary>
	/// What the engine would object to in one element, or null. <paramref name="knownNames"/>
	/// answers whether a StorableName exists, and is skipped when null.
	/// </summary>
	public string? Validate(DelimitedRow row, IReadOnlyList<string> fields, Func<string, bool>? knownNames) {
		if (row.IsMarker) return null;
		var element = JoinRow(row, fields);
		if (element.Length == 0)
			return EngineDropsEmpty ? "Empty element: the engine skips it." : "Empty element: the engine reads it as an empty value.";
		if (IsMarkerText(element)) return null;

		var parts = SplitFields(element);
		if (parts.Length < MinFields)
			return $"Needs {MinFields} part(s) separated by \"{FieldSeparator}\", has {parts.Length}.";
		if (parts.Length > Fields.Count)
			return $"Has {parts.Length} parts; only {Fields.Count} are read.";

		for (var i = 0; i < parts.Length; i++) {
			var field = Fields[i];
			var value = parts[i];
			switch (field.Kind) {
				case DelimitedFieldKind.Integer:
				case DelimitedFieldKind.Flag:
					if (!int.TryParse(value, out _))
						return $"{field.Label}: \"{value}\" is not an integer; the engine reads 0.";
					break;
				case DelimitedFieldKind.StorableName:
					if (knownNames != null && !knownNames(value))
						return $"{field.Label}: no storable template named \"{value}\".";
					break;
				case DelimitedFieldKind.Text:
					if (value.Length == 0 && i < MinFields) return $"{field.Label} is empty.";
					break;
			}
		}
		return null;
	}

	/// <summary>Problems spanning rows: duplicate keys, where the engine adds them to a Dictionary.</summary>
	public IEnumerable<string> ValidateList(IReadOnlyList<string> elements) {
		if (!UniqueFirstField) yield break;
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (var element in elements) {
			if (element.Length == 0 || IsMarkerText(element)) continue;
			var key = SplitFields(element)[0];
			if (!seen.Add(key)) yield return $"\"{key}\" appears twice; the engine throws on the duplicate key.";
		}
	}

	// ------------------------------------------------------------------ the formats

	/// <summary>
	/// GlobalMarketManager.SetBaseItemTradePrices / SetBaseItemTradePriceFactors / SetItemStackCount
	/// and Market.SetMultiStorablesFixedPrices / SetMultiStorablesPricesFactor:
	/// <c>itemTemplatesNames.Split(';')</c>, no RemoveEmptyEntries, no sentinel. Each name is
	/// looked up in the trade price table, keyed by template name (InitTradePricesTable adds
	/// "Pathologic" plus every Item/Other template supporting Storable). The price arguments
	/// are split the same way, but only element [0] is ever read, applied to every name.
	/// </summary>
	public static readonly DelimitedListFormat StorableNames = new(
		"Storable template names", "Template names separated by ';'. Every name gets the same price/factor (only the first price value is read).",
		";", null, [new DelimitedField("Template", DelimitedFieldKind.StorableName)], 1,
		engineDropsEmpty: false, emptySentinels: [], markers: [], markerPrefix: null, headSeparator: null,
		unsupportedPrefix: null, uniqueFirstField: false);

	/// <summary>
	/// OperationTagsInfo.Read: "" and "0" are no filter; otherwise
	/// <c>Split(";", RemoveEmptyEntries)</c>, and each element is a tag compared verbatim
	/// (a storage component tag, or a container template's name). "&amp;OP&amp;AND&amp;" is
	/// skipped by the plain reader.
	/// </summary>
	public static readonly DelimitedListFormat TagList = new(
		"Tag list", "Tags separated by ';'. \"\" or \"0\" means no filter. Empty elements are skipped.",
		";", null, [new DelimitedField("Tag", DelimitedFieldKind.Text)], 1,
		engineDropsEmpty: true, emptySentinels: ["0", ""], markers: ["&OP&AND&"], markerPrefix: null,
		headSeparator: null, unsupportedPrefix: null, uniqueFirstField: false);

	/// <summary>
	/// OperationMultiTagsInfo.Read: as <see cref="TagList"/>, but an "&amp;OP&amp;AND&amp;"
	/// element switches CheckTags from any-of to all-of. (CheckTag, used for the custom tag,
	/// ignores the mode.)
	/// </summary>
	public static readonly DelimitedListFormat MultiTagList = new(
		"Multi-tag list", "Tags separated by ';'. \"\" or \"0\" means no filter. An \"&OP&AND&\" element makes all tags required.",
		";", null, [new DelimitedField("Tag", DelimitedFieldKind.Text)], 1,
		engineDropsEmpty: true, emptySentinels: ["0", ""], markers: ["&OP&AND&"], markerPrefix: null,
		headSeparator: null, unsupportedPrefix: null, uniqueFirstField: false);

	/// <summary>
	/// OperationPathInfo.Read: "" and "0" are empty; anything up to "&amp;ROOT&amp;PATH&amp;VAR"
	/// is dropped; the rest is <c>Split("END&amp;PATH", RemoveEmptyEntries)</c>, and each root
	/// is "&lt;variable&gt;" or "&lt;context&gt;CONTEXT&amp;PARAM&lt;variable&gt;" read as a
	/// CommonVariable.
	/// </summary>
	public static readonly DelimitedListFormat RootPathList = new(
		"Operation roots", "Roots separated by \"END&PATH\"; each is a context and a variable joined by \"CONTEXT&PARAM\".",
		"END&PATH", "CONTEXT&PARAM",
		[new DelimitedField("Context / root", DelimitedFieldKind.Text), new DelimitedField("Variable", DelimitedFieldKind.Text)], 1,
		engineDropsEmpty: true, emptySentinels: ["0", ""], markers: [], markerPrefix: null,
		headSeparator: "&ROOT&PATH&VAR", unsupportedPrefix: null, uniqueFirstField: false);

	/// <summary>
	/// TagDistributionInfo.Read: "" is empty; "COMPLEX&amp;DISTRIB..." is a nested form left
	/// alone here; otherwise <c>Split("END&amp;TAG", RemoveEmptyEntries)</c>, where
	/// "SUB&amp;PERCENT&lt;n&gt;" sets the share, "IN&amp;ABS" switches to absolute counts and
	/// any other element is TagInfo "&lt;tag&gt;&amp;=&amp;&lt;percent&gt;".
	/// </summary>
	public static readonly DelimitedListFormat TagDistribution = new(
		"Tag distribution", "\"tag&=&weight\" elements separated by \"END&TAG\", plus \"SUB&PERCENT<n>\" / \"IN&ABS\" settings.",
		"END&TAG", "&=&",
		[new DelimitedField("Tag", DelimitedFieldKind.Text), new DelimitedField("Weight", DelimitedFieldKind.Integer)], 2,
		engineDropsEmpty: true, emptySentinels: [""], markers: ["IN&ABS"], markerPrefix: "SUB&PERCENT",
		headSeparator: null, unsupportedPrefix: "COMPLEX&DISTRIB", uniqueFirstField: false);

	/// <summary>
	/// GameComponent.GetBoolStatusesParamInfo: "" and "0" are empty; otherwise
	/// <c>Split(',')</c> with empties kept, each "&lt;Component.Param&gt;PARAM&amp;VAL&lt;int&gt;"
	/// (true when &gt; 0) added to a Dictionary keyed by the part after the '.'.
	/// </summary>
	public static readonly DelimitedListFormat BoolStatuses = new(
		"Status flags", "\"Component.ParamPARAM&VAL<0|1>\" elements separated by ','.",
		",", "PARAM&VAL",
		[new DelimitedField("Component.Param", DelimitedFieldKind.Text), new DelimitedField("Value", DelimitedFieldKind.Flag)], 2,
		engineDropsEmpty: false, emptySentinels: ["", "0"], markers: [], markerPrefix: null,
		headSeparator: null, unsupportedPrefix: null, uniqueFirstField: true);

	/// <summary>
	/// ParamsArray.Read: "" and "0" are empty; otherwise <c>Split("&amp;NEXT&amp;PAR&amp;",
	/// RemoveEmptyEntries)</c>, each exactly three "&amp;PARAM&amp;INFO&amp;PART&amp;" parts —
	/// name, VM type, value — added to a Dictionary keyed by name.
	/// </summary>
	public static readonly DelimitedListFormat ParamsArray = new(
		"Parameter array", "\"name&PARAM&INFO&PART&type&PARAM&INFO&PART&value\" elements separated by \"&NEXT&PAR&\".",
		"&NEXT&PAR&", "&PARAM&INFO&PART&",
		[
			new DelimitedField("Name", DelimitedFieldKind.Text), new DelimitedField("Type", DelimitedFieldKind.Text),
			new DelimitedField("Value", DelimitedFieldKind.Text)
		], 3,
		engineDropsEmpty: true, emptySentinels: ["", "0"], markers: [], markerPrefix: null,
		headSeparator: null, unsupportedPrefix: null, uniqueFirstField: true);
}
