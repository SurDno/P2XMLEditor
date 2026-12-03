using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using P2XMLEditor.Core;
using P2XMLEditor.Forms.MainForm.Actions;
using P2XMLEditor.Forms.MainForm.Combinations;
using P2XMLEditor.Forms.MainForm.Dialogs;
using P2XMLEditor.Forms.MainForm.Expressions;
using P2XMLEditor.Forms.MainForm.Folders;
using P2XMLEditor.Forms.MainForm.Graphs;
using P2XMLEditor.Forms.MainForm.Hierarchy;
using P2XMLEditor.Forms.MainForm.Holders;
using P2XMLEditor.Forms.MainForm.MindMapViewer;
using P2XMLEditor.Forms.MainForm.Templates;
using P2XMLEditor.Forms.PathSelection;
using P2XMLEditor.Logging;
using P2XMLEditor.Services;
using P2XMLEditor.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;

namespace P2XMLEditor.Forms.MainForm;

public class MainForm : Form {
	private VirtualMachine? _virtualMachine;
	private PathSelectionForm.Paths? _paths;
	private readonly TabControl _tabControl;
	private MenuStripManager? _menuStripManager;
	
	private readonly Dictionary<string, TabPage> _loadedTabs = new();
	
	private readonly Dictionary<string, Func<Control>> _tabFactories = new();
	
	public VirtualMachine? VirtualMachine => _virtualMachine;
	public PathSelectionForm.Paths? Paths => _paths;
	
	private StatusStrip _statusStrip;
	private ToolStripStatusLabel _logStatusLabel;
	private LogViewerForm? _logViewerForm;

	public MainForm() {
		StartPosition = FormStartPosition.CenterScreen;
		_tabControl = new TabControl { Dock = DockStyle.Fill }; 
		_tabControl.Height = Height - 25; 
		Controls.Add(_tabControl); 
		_statusStrip = new StatusStrip { Height = 25 };
		_logStatusLabel = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
		_logStatusLabel.Click += OnLogStatusClick;
		Logger.LogMessageAdded += OnLogMessageAdded;
		_statusStrip.Items.Add(_logStatusLabel);
		Controls.Add(_statusStrip);
		InitializeTabs();
		_menuStripManager = new MenuStripManager(this);
		ShowPathSelection();
	}
	
	private void ShowPathSelection() {
		var pathForm = new PathSelectionForm();
		if (pathForm.ShowDialog() != DialogResult.OK) {
			Logger.Log(LogLevel.Info, $"Closing P2XMLEditor as paths were not specified.");
			Environment.Exit(0);
		}
		if (pathForm.SelectedPaths != null) 
			LoadVirtualMachine(pathForm.SelectedPaths!);
	}

	public void LoadVirtualMachine(PathSelectionForm.Paths paths) {
		_paths = paths;
		var reader = new VirtualMachineReader(_paths!.VmPath, _paths.TemplatesPath, _paths.Mode, _paths.Parallel);
		_virtualMachine = reader.LoadVirtualMachine();
		PreviewLanguageService.Initialise(languages: _virtualMachine.Languages);
		
		Logger.Log(LogLevel.Info, $"DataCapacity: {_virtualMachine.GetDataCapacity()}");
		
		_tabControl.TabPages.Clear();
		_loadedTabs.Clear();
		_tabFactories.Clear();
		
		RegisterTabFactory("Mind Maps", () => new MindMapTabControl(_virtualMachine) { Dock = DockStyle.Fill });
		RegisterTabFactory("Graphs", () => new GraphsBrowser(_virtualMachine) { Dock = DockStyle.Fill });
		RegisterTabFactory("Combinations", () => new CombinationsBrowser(_virtualMachine) { Dock = DockStyle.Fill });
		RegisterTabFactory("Templates", () => new TemplatesViewer(_virtualMachine.TemplateManagerInst) { Dock = DockStyle.Fill });
		RegisterTabFactory("Dialogs", () => new DialogBrowser(_virtualMachine) { Dock = DockStyle.Fill });
		RegisterTabFactory("Objects", () => {
			var browser = new ParameterHoldersBrowser(_virtualMachine!) { Dock = DockStyle.Fill };
			browser.OpenGraphRequested += (_, graph) => ShowGraph(graph);
			return browser;
		});
		RegisterTabFactory("Hierarchy", () => new HierarchyBrowser(_virtualMachine) { Dock = DockStyle.Fill });
		RegisterTabFactory("Folders", () => new FoldersBrowser(_virtualMachine, ShowElement) { Dock = DockStyle.Fill });

		foreach (var type in _virtualMachine.ElementsByType.Keys) {
			if (type == typeof(VmElement) || type == typeof(object)) continue;
			RegisterTabFactory($"Raw {type.Name}s", () => new P2XMLEditor.Forms.MainForm.Raw.RawBrowser(_virtualMachine, type) { Dock = DockStyle.Fill });
		}

		ShowTab("Mind Maps");
	}

	/// <summary>
	/// Brings a graph up in the graph editor, from wherever it was named. The tab is created on
	/// demand, so this also covers the case where the graph editor has never been opened.
	/// </summary>
	public void ShowGraph(GameData.VirtualMachineElements.Graph graph) {
		ShowTab("Graphs");
		if (_loadedTabs.TryGetValue("Graphs", out var tab))
			foreach (var control in tab.Controls)
				if (control is GraphsBrowser browser) {
					browser.Open(graph, reset: true);
					return;
				}
	}
	
	/// <summary>
	/// Opens the raw tab for the element's most specific listed type and navigates it there.
	/// </summary>
	public void ShowInRaw(VmElement element) {
		if (_virtualMachine == null) return;
		var t = element.GetType();
		while (t != null && t != typeof(VmElement) && !_virtualMachine.ElementsByType.ContainsKey(t)) t = t.BaseType;
		if (t == null || t == typeof(VmElement)) return;
		var name = $"Raw {t.Name}s";
		ShowTab(name);
		if (_loadedTabs.TryGetValue(name, out var tab))
			foreach (var control in tab.Controls)
				if (control is P2XMLEditor.Forms.MainForm.Raw.RawBrowser raw) {
					raw.Navigate(element);
					return;
				}
	}

	/// <summary>
	/// Shows a graph-placed element (state, branch, speech, talking, link) selected in the graph
	/// editor, a graph itself opened there, and anything else in its raw tab.
	/// </summary>
	public void ShowElement(VmElement element) {
		if (element is GameData.VirtualMachineElements.Graph graph) {
			ShowGraph(graph);
			return;
		}
		ShowTab("Graphs");
		if (_loadedTabs.TryGetValue("Graphs", out var tab))
			foreach (var control in tab.Controls)
				if (control is GraphsBrowser browser && browser.Reveal(element)) return;
		ShowInRaw(element);
	}

	private void RegisterTabFactory(string name, Func<Control> factory) {
		_tabFactories[name] = factory;
	}

	/// <summary>
	/// Rebuilds every open tab from its factory. Called after a refactoring or cleanup runs, which
	/// deletes and rewires elements underneath whatever is on screen: a graph browser still lists
	/// graphs a merge removed and its canvas may hold one, a dialog viewer points at replies that
	/// are gone. Every tab factory reads the current VM and nothing else, so recreating the content
	/// is the one refresh guaranteed to leave nothing stale — at the cost of the open selection,
	/// which is not worth tracking element by element across passes that can move anything.
	///
	/// The <see cref="TabPage"/> is kept, so which tabs are shown and which is selected survive;
	/// only the control inside it is replaced.
	/// </summary>
	public void RefreshLoadedTabs() {
		if (_virtualMachine == null) return;

		foreach (var (name, tabPage) in _loadedTabs) {
			if (!_tabFactories.TryGetValue(name, out var factory)) continue;

			var old = new List<Control>(tabPage.Controls.Count);
			foreach (Control control in tabPage.Controls) old.Add(control);
			tabPage.Controls.Clear();
			foreach (var control in old) control.Dispose();

			tabPage.Controls.Add(factory());
		}
	}
	
	public void ShowTab(string tabName) {
		if (!_tabFactories.ContainsKey(tabName)) return;
		
		if (!_loadedTabs.ContainsKey(tabName)) {
			Logger.Log(LogLevel.Info, $"Loading tab: {tabName}");
			var tabPage = new TabPage(tabName);
			var content = _tabFactories[tabName]();
			tabPage.Controls.Add(content);
			_loadedTabs[tabName] = tabPage;
		}
		
		var tab = _loadedTabs[tabName];
		if (!_tabControl.TabPages.Contains(tab)) {
			_tabControl.TabPages.Add(tab);
		}
		_tabControl.SelectedTab = tab;
	}
	
	public void HideTab(string tabName) {
		if (!_loadedTabs.ContainsKey(tabName)) return;
		
		var tabPage = _loadedTabs[tabName];
		if (_tabControl.TabPages.Contains(tabPage)) {
			_tabControl.TabPages.Remove(tabPage);
		}
	}
	
	public bool IsTabVisible(string tabName) {
		if (!_loadedTabs.ContainsKey(tabName)) return false;
		return _tabControl.TabPages.Contains(_loadedTabs[tabName]);
	}
	
	public bool IsTabLoaded(string tabName) {
		return _loadedTabs.ContainsKey(tabName);
	}
	
	public IEnumerable<string> GetAvailableTabNames() {
		return _tabFactories.Keys;
	}
	
	private void InitializeTabs() {
		var versionInfo = Assembly.GetExecutingAssembly().GetName().Version!;
		var currentVersion = $"{versionInfo.Major}.{versionInfo.Minor}.{versionInfo.Build}";
		Text = $"P2XMLEditor {currentVersion}";
		Size = new(1920, 1080);
		MinimumSize = new(600, 600); 
	}
	
	private void OnLogMessageAdded(string message) {
		if (InvokeRequired) {
			BeginInvoke(() => OnLogMessageAdded(message));
			return;
		}
	
		var displayMessage = message;
		if (message.Contains("] ")) 
			displayMessage = message[(message.IndexOf("] ", StringComparison.Ordinal) + 2)..];
	
		_logStatusLabel.Text = displayMessage.Length > 100 ? $"{displayMessage[..97]}..." : displayMessage;
	}

	private void OnLogStatusClick(object? sender, EventArgs e) {
		if (_logViewerForm == null || _logViewerForm.IsDisposed) 
			_logViewerForm = new LogViewerForm();

		_logViewerForm.Show();
	}
	
	protected override void Dispose(bool disposing) {
		if (disposing) 
			Logger.LogMessageAdded -= OnLogMessageAdded;
		base.Dispose(disposing);
	}
}
