using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace P2XMLEditor.Tests.Infrastructure;

/// <summary>
/// Compares two XML files after canonicalization: the declaration, BOM, indentation/newlines,
/// comments and attribute order are ignored, and &lt;a/&gt; equals &lt;a&gt;&lt;/a&gt;. Element
/// order, names, attribute values and text content must match exactly.
/// </summary>
public static class XmlCanon {
	public static XElement LoadRoot(string path) {
		using var fs = File.OpenRead(path);
		Stream s = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
			? new GZipStream(fs, CompressionMode.Decompress)
			: fs;
		using var reader = XmlReader.Create(s, new XmlReaderSettings {
			IgnoreWhitespace = true,
			IgnoreComments = true,
			IgnoreProcessingInstructions = true,
			CheckCharacters = false,
			DtdProcessing = DtdProcessing.Ignore
		});
		return XDocument.Load(reader, LoadOptions.None).Root!;
	}

	/// <summary>Raw file content; .gz files are decompressed so compressor differences do not count.</summary>
	public static byte[] ReadContentBytes(string path) {
		if (!path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
			return File.ReadAllBytes(path);
		using var fs = File.OpenRead(path);
		using var gz = new GZipStream(fs, CompressionMode.Decompress);
		using var ms = new MemoryStream();
		gz.CopyTo(ms);
		return ms.ToArray();
	}

	/// <summary>Null when equal, else a description of the first difference (with an element path).</summary>
	public static string? FirstDifference(XElement expected, XElement actual) =>
		Compare(expected, actual, "/" + expected.Name.LocalName);

	private static string? Compare(XElement e, XElement a, string path) {
		if (e.Name != a.Name)
			return $"{path}: element name '{e.Name}' vs '{a.Name}'";

		var ea = e.Attributes().Where(x => !x.IsNamespaceDeclaration).OrderBy(x => x.Name.ToString(), StringComparer.Ordinal).ToList();
		var aa = a.Attributes().Where(x => !x.IsNamespaceDeclaration).OrderBy(x => x.Name.ToString(), StringComparer.Ordinal).ToList();
		var eAttrs = string.Join(" ", ea.Select(x => $"{x.Name}=\"{x.Value}\""));
		var aAttrs = string.Join(" ", aa.Select(x => $"{x.Name}=\"{x.Value}\""));
		if (eAttrs != aAttrs)
			return $"{path}: attributes [{eAttrs}] vs [{aAttrs}]";

		var eKids = e.Elements().ToList();
		var aKids = a.Elements().ToList();
		var eText = DirectText(e);
		var aText = DirectText(a);
		if (eText != aText)
			return $"{path}: text '{Trunc(eText)}' vs '{Trunc(aText)}'";

		var n = Math.Min(eKids.Count, aKids.Count);
		for (var i = 0; i < n; i++) {
			var d = Compare(eKids[i], aKids[i], ChildPath(path, eKids[i], i));
			if (d != null) return d;
		}
		if (eKids.Count != aKids.Count) {
			var extra = eKids.Count > aKids.Count
				? $"missing in output: <{eKids[n].Name}>{IdOf(eKids[n])}"
				: $"extra in output: <{aKids[n].Name}>{IdOf(aKids[n])}";
			return $"{path}: child count {eKids.Count} vs {aKids.Count} ({extra})";
		}
		return null;
	}

	private static string DirectText(XElement e) {
		var sb = new StringBuilder();
		foreach (var node in e.Nodes())
			if (node is XText t) sb.Append(t.Value); // XCData derives from XText
		return sb.ToString();
	}

	private static string ChildPath(string parent, XElement child, int index) =>
		$"{parent}/{child.Name.LocalName}[{index}]{IdOf(child)}";

	private static string IdOf(XElement e) {
		var id = e.Attribute("id")?.Value ?? e.Element("Guid")?.Value;
		return id != null ? $"(id={id})" : "";
	}

	private static string Trunc(string s) => s.Length <= 120 ? s : s[..120] + "...";

	/// <summary>
	/// Text files (localizations): equal when the line sequences match, ignoring a BOM, the newline
	/// style and a trailing newline. Null when equal.
	/// </summary>
	public static string? FirstTextDifference(string expectedPath, string actualPath) {
		var e = ReadLines(expectedPath);
		var a = ReadLines(actualPath);
		var n = Math.Min(e.Count, a.Count);
		for (var i = 0; i < n; i++)
			if (e[i] != a[i])
				return $"line {i + 1}: '{Trunc(e[i])}' vs '{Trunc(a[i])}'";
		return e.Count != a.Count ? $"line count {e.Count} vs {a.Count}" : null;
	}

	private static List<string> ReadLines(string path) {
		var text = File.ReadAllText(path, new UTF8Encoding(false)).TrimStart('﻿');
		var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
		if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
		return lines;
	}
}
