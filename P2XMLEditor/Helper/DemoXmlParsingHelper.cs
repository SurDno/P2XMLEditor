using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace P2XMLEditor.Helper;

public static class DemoXmlParsingHelper {
	
	public static XElement CreateDemoBaseElement(ulong id) =>
		new("object", new XAttribute("id", id));

	public static XElement? CreateDemoStringElement(string name, string? value) =>
		string.IsNullOrEmpty(value) ? null : new(name, value);

	/// <summary>A layout point in the Demo/Alpha form "{X=32,Y=-41}"; null (nothing added) when the element had none.</summary>
	/// <summary>
	/// A string kept verbatim from the source: no element when null (the tag was absent), the value
	/// itself otherwise. An empty value is not written as &lt;X&gt;&lt;/X&gt;: the demo and alpha
	/// files store it as an open tag, a line break and the closing tag indented to the element's own
	/// depth, so the text written is that whitespace (the writer turns the '\n' into its NewLineChars
	/// and, the element now holding text, adds no indentation of its own before the closing tag).
	/// The readers ignore whitespace, so it reads back as "". <paramref name="depth"/> is the
	/// element's nesting below the file root: 2 for an object's own fields.
	/// </summary>
	public static XElement? CreateDemoVerbatimElement(string name, string? value, int depth = 2) =>
		value == null ? null : new(name, value.Length == 0 ? EmptyValueText(depth) : value);

	/// <summary>The whitespace an empty element holds in the demo/alpha files at the given depth.</summary>
	public static string EmptyValueText(int depth) => "\n" + new string(' ', depth * 2);

	public static XElement? CreateGraphPointElement(string name, (int X, int Y)? point) =>
		point is { } p ? new(name, FormattableString.Invariant($"{{X={p.X},Y={p.Y}}}")) : null;

	public static XElement CreateDemoBoolElement(string name, bool value) => 
		new(name, value ? "True" : "False");

	public static XElement CreateDemoFloatElement(string name, float value) =>
		new(name, value.ToString(CultureInfo.InvariantCulture).Replace('.', ','));

	public static XElement CreateDemoVector3Element(string name, Vector3 vec) => 
		new(name, $"{vec.X.ToString(CultureInfo.InvariantCulture).Replace('.', ',')} {vec.Y.ToString(CultureInfo.InvariantCulture).Replace('.', ',')} {vec.Z.ToString(CultureInfo.InvariantCulture).Replace('.', ',')}");

	public static XElement CreateDemoListElement(string name, IEnumerable<string>? items) {
		var listName = name + ".List";
		if (items == null || !items.Any()) return new XElement(listName);
		return new XElement(listName, items.Select(x => new XElement("value", x)));
	}

	public static XElement CreateDemoListElementAsLong(string name, IEnumerable<ulong>? items) {
		var listName = name + ".List";
		if (items == null || !items.Any()) return new XElement(listName);
		return new XElement(listName, items.Select(x => new XElement("value", x)));
	}

	public static XElement CreateDemoDictElement(string name, Dictionary<string, string>? items) {
		var dictName = name + ".Dict";
		if (items == null || !items.Any()) return new XElement(dictName);
		return new XElement(dictName, items.Select(x => new XElement(x.Key, x.Value)));
	}

	public static XElement CreateDemoDictElementAsLong(string name, (string Key, ulong Value)[]? items) {
		var dictName = name + ".Dict";
		if (items == null || !items.Any()) return new XElement(dictName);
		return new XElement(dictName, items.Select(x => new XElement(x.Key, x.Value)));
	}

	/// <summary>
	/// The write side of <see cref="Parsing.Helpers.XElementExtensions.ParseDemoScalarList"/>: a
	/// list emitted as one '%'-joined scalar, as the demo stores InheritanceInfo. Null — and so no
	/// element — when there is nothing, which is how the real files leave an object with no
	/// inheritance.
	/// </summary>
	public static XElement? CreateDemoScalarList(string name, IEnumerable<string>? items) {
		if (items == null) return null;
		var joined = string.Join("%", items);
		return string.IsNullOrEmpty(joined) ? null : new XElement(name, joined);
	}

	public static XElement CreateGuidElement(ulong id) => new("Guid", id.ToString());
}
