using System.Linq;
using System.Xml.Linq;

namespace P2XMLEditor.Helper;

/// <summary>
/// Keeps a Demo/Alpha "&lt;Name&gt;.List" element verbatim as its inner XML so it survives a roundtrip
/// without being modelled (e.g. Comments.List, which is always empty in the shipped corpora).
/// </summary>
public static class InnerXmlHelper {
	/// <summary>Inner XML of <c>&lt;name&gt;.List</c>; "" when present but empty, null when absent.</summary>
	public static string? ReadInnerList(XElement parent, string name) =>
		parent.Element(name + ".List") is { } list
			? string.Concat(list.Nodes().Select(n => n.ToString(SaveOptions.DisableFormatting)))
			: null;

	/// <summary>Rebuilds <c>&lt;name&gt;.List</c> from its inner XML; null (nothing added) when absent.</summary>
	public static XElement? CreateInnerListElement(string name, string? inner) =>
		inner == null ? null : new XElement(name + ".List", XElement.Parse("<r>" + inner + "</r>").Nodes());
}
