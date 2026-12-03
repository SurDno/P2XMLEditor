using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Logging;
using Action = P2XMLEditor.GameData.VirtualMachineElements.Action;

namespace P2XMLEditor.Core;

/// <summary>
/// Shared element-type-to-filename mapping and localization saving, used by both concrete writers.
/// </summary>
public abstract class VirtualMachineWriterBase(string vmPath, VirtualMachine virtualMachine) {

	protected readonly VirtualMachine Vm = virtualMachine;
	protected readonly string VmPath = vmPath;

	protected static readonly Dictionary<Type, (string File, Func<VirtualMachine, IEnumerable<VmElement>> Elements)> TypeMapping = new() {
		{ typeof(Action),               ("Action.xml",               vm => vm.GetElementsByType<Action>()) },
		{ typeof(ActionLine),           ("ActionLine.xml",           vm => vm.GetElementsByType<ActionLine>()) },
		{ typeof(Blueprint),            ("Blueprint.xml",            vm => vm.GetElementsByType<Blueprint>()) },
		{ typeof(Branch),               ("Branch.xml",               vm => vm.GetElementsByType<Branch>()) },
		{ typeof(Character),            ("Character.xml",            vm => vm.GetElementsByType<Character>()) },
		{ typeof(Condition),            ("Condition.xml",            vm => vm.GetElementsByType<Condition>()) },
		{ typeof(CustomType),           ("CustomType.xml",           vm => vm.GetElementsByType<CustomType>()) },
		{ typeof(EntryPoint),           ("EntryPoint.xml",           vm => vm.GetElementsByType<EntryPoint>()) },
		{ typeof(Event),                ("Event.xml",                vm => vm.GetElementsByType<Event>()) },
		{ typeof(Expression),           ("Expression.xml",           vm => vm.GetElementsByType<Expression>()) },
		{ typeof(FunctionalComponent),  ("FunctionalComponent.xml",  vm => vm.GetElementsByType<FunctionalComponent>()) },
		{ typeof(GameMode),             ("GameMode.xml",             vm => vm.GetElementsByType<GameMode>()) },
		{ typeof(GameRoot),             ("GameRoot.xml",             vm => vm.GetElementsByType<GameRoot>()) },
		{ typeof(GameString),           ("GameString.xml",           vm => vm.GetElementsByType<GameString>()) },
		{ typeof(Geom),                 ("Geom.xml",                 vm => vm.GetElementsByType<Geom>()) },
		{ typeof(Graph),                ("Graph.xml",                vm => vm.GetElementsByType<Graph>()) },
		{ typeof(GraphLink),            ("GraphLink.xml",            vm => vm.GetElementsByType<GraphLink>()) },
		{ typeof(Item),                 ("Item.xml",                 vm => vm.GetElementsByType<Item>()) },
		{ typeof(MindMap),              ("MindMap.xml",              vm => vm.GetElementsByType<MindMap>()) },
		{ typeof(MindMapLink),          ("MindMapLink.xml",          vm => vm.GetElementsByType<MindMapLink>()) },
		{ typeof(MindMapNode),          ("MindMapNode.xml",          vm => vm.GetElementsByType<MindMapNode>()) },
		{ typeof(MindMapNodeContent),   ("MindMapNodeContent.xml",   vm => vm.GetElementsByType<MindMapNodeContent>()) },
		{ typeof(Other),                ("Other.xml",                vm => vm.GetElementsByType<Other>()) },
		{ typeof(Parameter),            ("Parameter.xml",            vm => vm.GetElementsByType<Parameter>()) },
		{ typeof(PartCondition),        ("PartCondition.xml",        vm => vm.GetElementsByType<PartCondition>()) },
		{ typeof(Quest),                ("Quest.xml",                vm => vm.GetElementsByType<Quest>()) },
		{ typeof(Reply),                ("Reply.xml",                vm => vm.GetElementsByType<Reply>()) },
		{ typeof(Sample),               ("Sample.xml",               vm => vm.GetElementsByType<Sample>()) },
		{ typeof(Scene),                ("Scene.xml",                vm => vm.GetElementsByType<Scene>()) },
		{ typeof(Speech),               ("Speech.xml",               vm => vm.GetElementsByType<Speech>()) },
		{ typeof(State),                ("State.xml",                vm => vm.GetElementsByType<State>()) },
		{ typeof(Talking),              ("Talking.xml",              vm => vm.GetElementsByType<Talking>()) },
	};

	protected static XmlWriterSettings XmlSettings => new() {
		Encoding = Encoding.UTF8,
		Indent = true,
		OmitXmlDeclaration = true,
		NewLineChars = "\r\n"
	};

	[PerformanceLogHook]
	public void SaveVirtualMachine(WriterSettings settings) {
		Logger.Log(LogLevel.Info, $"Saving virtual machine.");
		settings.Languages = Vm.Languages.ToList();
		foreach (var (type, (fileName, getElements)) in TypeMapping)
			SaveFile(fileName, getElements(Vm), type, settings);
		SaveLocalizations(settings);
		SaveExtras(settings);
	}

	/// <summary>
	/// Format-specific artifacts outside the per-type files (e.g. the demo's editor comment store).
	/// Nothing by default.
	/// </summary>
	protected virtual void SaveExtras(WriterSettings settings) { }

	/// <summary>Saves one element-type file. Implemented differently for Release vs Demo.</summary>
	protected abstract void SaveFile(string baseFileName, IEnumerable<VmElement> elements, Type elementType, WriterSettings settings);

	/// <summary>Saves language localization data. Override for Demo (inline) or Release (external files).</summary>
	protected abstract void SaveLocalizations(WriterSettings settings);

	/// <summary>
	/// Writes Localizations/&lt;lang&gt;.txt for every language: UTF-8 with BOM, one
	/// "&lt;id&gt; &lt;text&gt;" line per string in the given order, each terminated by <paramref name="newLine"/>.
	/// </summary>
	protected void WriteLocalizationsFolder(IEnumerable<GameString> strings, string newLine) {
		var locPath = Path.Combine(VmPath, "Localizations");
		Directory.CreateDirectory(locPath);

		var list = strings.ToList();
		foreach (var lang in Vm.Languages) {
			using var writer = new StreamWriter(Path.Combine(locPath, $"{lang}.txt"), false, new UTF8Encoding(true));
			writer.NewLine = newLine;
			foreach (var gs in list)
				writer.WriteLine($"{gs.Id} {gs.GetText(lang)}");
		}
	}

	/// <summary>
	/// Rewrites Localizations/ preserving each loaded file's layout: original line order, lines whose
	/// id is not a GameString of this VM kept verbatim, GameString lines re-read from the GameString
	/// (dropped if it was removed), and GameStrings created after loading appended in
	/// <paramref name="strings"/> order. An untouched VM reproduces every file byte-for-byte.
	/// Languages with no loaded file get a fresh file of every GameString.
	/// </summary>
	protected void WriteLocalizationsFolderPreservingLayout(IEnumerable<GameString> strings, string newLine) {
		var locPath = Path.Combine(VmPath, "Localizations");
		Directory.CreateDirectory(locPath);

		var list = strings.ToList();
		var byId = list.ToDictionary(gs => gs.Id);
		var langs = Vm.LocalizationFileLines.Keys.Concat(Vm.Languages).Distinct().ToList();
		foreach (var lang in langs) {
			using var writer = new StreamWriter(Path.Combine(locPath, $"{lang}.txt"), false, new UTF8Encoding(true));
			writer.NewLine = newLine;
			if (!Vm.LocalizationFileLines.TryGetValue(lang, out var lines)) {
				foreach (var gs in list)
					writer.WriteLine($"{gs.Id} {gs.GetText(lang)}");
				continue;
			}
			var written = new HashSet<ulong>();
			foreach (var line in lines) {
				if (line.Verbatim != null) {
					writer.WriteLine(line.Verbatim);
				} else if (byId.TryGetValue(line.Id, out var gs)) {
					writer.WriteLine($"{gs.Id} {gs.GetText(lang)}");
					written.Add(gs.Id);
				}
			}
			foreach (var gs in list)
				if (!written.Contains(gs.Id) && !Vm.LocalizationLoadedIds.Contains(gs.Id))
					writer.WriteLine($"{gs.Id} {gs.GetText(lang)}");
		}
	}

	/// <summary>Ensures the directory for a given file path exists.</summary>
	protected static void EnsureDirectory(string filePath) {
		var dir = Path.GetDirectoryName(filePath);
		if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
			Directory.CreateDirectory(dir);
	}
}
