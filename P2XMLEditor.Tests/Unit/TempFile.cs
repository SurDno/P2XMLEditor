using System;
using System.IO;
using System.Text;

namespace P2XMLEditor.Tests.Unit;

/// <summary>A uniquely named temp file holding the given text; deleted on dispose.</summary>
public sealed class TempFile : IDisposable {
	public string Path { get; }

	public TempFile(string content, string extension = ".xml") {
		var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "P2XMLEditor.Tests", "unit");
		Directory.CreateDirectory(dir);
		Path = System.IO.Path.Combine(dir, Guid.NewGuid().ToString("N") + extension);
		File.WriteAllText(Path, content, new UTF8Encoding(false));
	}

	public void Dispose() {
		try { File.Delete(Path); } catch { /* best effort */ }
	}
}
