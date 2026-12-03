using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using Xunit;

namespace P2XMLEditor.Tests.Unit;

/// <summary>
/// VirtualMachineWriterBase.WriteLocalizationsFolderPreservingLayout: keeps each loaded file's line
/// order, keeps foreign/unparsed lines verbatim, drops lines of removed GameStrings, appends
/// GameStrings created after load, and writes a fresh file for a language that had none.
/// </summary>
[Trait("Category", "Unit")]
public sealed class LocalizationLayoutWriterTests : IDisposable {
	/// <summary>Exposes the protected layout writer.</summary>
	private sealed class LayoutWriter(string path, VirtualMachine vm) : DemoVirtualMachineWriter(path, vm) {
		public void Write(IEnumerable<GameString> strings, string newLine) =>
			WriteLocalizationsFolderPreservingLayout(strings, newLine);
	}

	private readonly string _dir;
	private readonly VirtualMachine _vm;

	public LocalizationLayoutWriterTests() {
		_dir = Path.Combine(Path.GetTempPath(), "P2XMLEditor.Tests", "loc_" + Guid.NewGuid().ToString("N")[..8]);
		Directory.CreateDirectory(_dir);
		var templates = Path.Combine(_dir, "_templates");
		Directory.CreateDirectory(templates);
		_vm = new VirtualMachine(16, new TemplateManager(templates), GameType.Demo);
	}

	public void Dispose() {
		try { Directory.Delete(_dir, true); } catch { /* best effort */ }
	}

	private static GameString Gs(ulong id, string lang, string text) {
		var gs = new GameString(id);
		gs.SetText(text, lang);
		return gs;
	}

	private string ReadOut(string lang, out bool hasBom) {
		var bytes = File.ReadAllBytes(Path.Combine(_dir, "Localizations", lang + ".txt"));
		var bom = Encoding.UTF8.GetPreamble();
		hasBom = bytes.Length >= 3 && bytes.AsSpan(0, 3).SequenceEqual(bom);
		return Encoding.UTF8.GetString(hasBom ? bytes[3..] : bytes);
	}

	[Fact]
	public void PreservesLayout_DropsRemoved_AppendsNew() {
		var one = Gs(100, "english", "one");
		var two = Gs(200, "english", "two");
		var fresh = Gs(300, "english", "three"); // created after load

		_vm.AddLanguage("english");
		_vm.LocalizationFileLines["english"] = [
			new LocalizationLine(0, "# header line"),
			new LocalizationLine(100, null),
			new LocalizationLine(999, "999 not a GameString of this VM"),
			new LocalizationLine(150, null), // GameString removed since load
			new LocalizationLine(200, null),
		];
		foreach (var id in new ulong[] { 100, 150, 200 })
			_vm.LocalizationLoadedIds.Add(id);

		new LayoutWriter(_dir, _vm).Write([one, two, fresh], "\n");

		var text = ReadOut("english", out var bom);
		Assert.True(bom, "localization files are written with a UTF-8 BOM");
		Assert.Equal("# header line\n100 one\n999 not a GameString of this VM\n200 two\n300 three\n", text);
	}

	[Fact]
	public void EditedText_IsWrittenInPlace() {
		var one = Gs(100, "english", "one");
		_vm.AddLanguage("english");
		_vm.LocalizationFileLines["english"] = [new LocalizationLine(100, null), new LocalizationLine(5, "5 tail")];
		_vm.LocalizationLoadedIds.Add(100);

		one.SetText("edited", "english");
		new LayoutWriter(_dir, _vm).Write([one], "\r\n");

		Assert.Equal("100 edited\r\n5 tail\r\n", ReadOut("english", out _));
	}

	[Fact]
	public void LanguageWithoutLoadedFile_GetsEveryStringInOrder() {
		var a = Gs(2, "german", "zwei");
		var b = Gs(1, "german", "eins");
		_vm.AddLanguage("german");

		new LayoutWriter(_dir, _vm).Write([a, b], "\n");

		Assert.Equal("2 zwei\n1 eins\n", ReadOut("german", out _));
	}

	[Fact]
	public void FileOnlyLanguage_IsStillRewritten() {
		// A loaded file whose language is not registered (e.g. Sandbox's france.txt) keeps its file.
		var one = Gs(100, "france", "un");
		_vm.LocalizationFileLines["france"] = [new LocalizationLine(100, null)];
		_vm.LocalizationLoadedIds.Add(100);

		new LayoutWriter(_dir, _vm).Write([one], "\n");

		Assert.Equal("100 un\n", ReadOut("france", out _));
		Assert.Equal(new[] { "france.txt" },
			Directory.GetFiles(Path.Combine(_dir, "Localizations")).Select(f => Path.GetFileName(f)).ToArray());
	}
}
