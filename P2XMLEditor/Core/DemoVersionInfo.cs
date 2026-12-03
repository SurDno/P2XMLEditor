using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace P2XMLEditor.Core;

/// <summary>
/// The demo's Version.txt ("Key: Value" lines). Every line is kept raw and in order, unknown or
/// malformed ones included, along with the BOM, line ending and trailing newline, so writing it
/// back reproduces the file byte for byte.
/// </summary>
public sealed record DemoVersionInfo(IReadOnlyList<string> Lines, bool HasBom, string NewLine, bool TrailingNewLine) {
	public const string FileName = "Version.txt";

	/// <summary>Raw value of the first "Key: Value" line with this key, or null.</summary>
	public string? Get(string key) {
		var prefix = key + ":";
		var line = Lines.FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal));
		return line?.Substring(prefix.Length).TrimStart(' ');
	}

	public static DemoVersionInfo Read(string path) {
		var bytes = File.ReadAllBytes(path);
		var preamble = Encoding.UTF8.GetPreamble();
		var hasBom = bytes.AsSpan().StartsWith(preamble);
		var text = new UTF8Encoding(false).GetString(bytes, hasBom ? preamble.Length : 0,
			bytes.Length - (hasBom ? preamble.Length : 0));
		var newLine = text.Contains("\r\n") ? "\r\n" : "\n";
		var trailing = text.EndsWith(newLine, StringComparison.Ordinal);
		if (trailing) text = text.Substring(0, text.Length - newLine.Length);
		var lines = text.Length == 0 && trailing ? new[] { "" } : text.Split(newLine);
		if (text.Length == 0 && !trailing) lines = [];
		return new DemoVersionInfo(lines, hasBom, newLine, trailing);
	}

	public void Write(string path) {
		var body = string.Join(NewLine, Lines) + (TrailingNewLine ? NewLine : "");
		using var stream = File.Create(path);
		if (HasBom) stream.Write(Encoding.UTF8.GetPreamble());
		stream.Write(new UTF8Encoding(false).GetBytes(body));
	}
}
