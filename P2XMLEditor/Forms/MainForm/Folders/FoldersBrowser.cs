using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.WindowsFormsExtensions;

namespace P2XMLEditor.Forms.MainForm.Folders;

/// <summary>
/// The designers' folder view of a Demo/Alpha VM. ParentFolder is an opaque numeric folder id
/// (e.g. 9570003178605862): the VM ships no folder element, no folder names and no nesting, so
/// folders are listed flat by id and labelled after what they hold (the shared owner when every
/// member has the same one). Release VMs carry no ParentFolder, and the view says so instead of
/// staying empty. Folder contents are built on expand: the Demo sandbox has ~9k folders and
/// ~38k foldered events.
/// </summary>
public class FoldersBrowser : Panel {
	private readonly VirtualMachine _vm;
	private readonly System.Action<VmElement> _show;
	private TreeView _treeView;
	private SearchControl _searchControl;
	private ContextMenuStrip _contextMenu;
	private Dictionary<string, List<VmElement>> _folders = new();
	private const string PendingKey = "__pending";

	public FoldersBrowser(VirtualMachine vm, System.Action<VmElement> show) {
		_vm = vm;
		_show = show;
		Dock = DockStyle.Fill;
		SetupControls();
		CollectFolders();
		LoadFolders();
	}

	private void SetupControls() {
		_searchControl = new SearchControl { Dock = DockStyle.Top };
		_searchControl.SearchChanged += delegate { LoadFolders(); };
		_treeView = new TreeView {
			Location = new Point(10, 45),
			Size = new Size(Width - 20, Height - 55),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
			FullRowSelect = true,
			HideSelection = false,
			ShowLines = true,
			ShowPlusMinus = true,
			ShowRootLines = true,
			ShowNodeToolTips = true,
			BorderStyle = BorderStyle.None,
			BackColor = Color.FromArgb(250, 250, 250),
			Font = new Font("Segoe UI", 9f)
		};
		_treeView.NodeMouseDoubleClick += OnNodeDoubleClick;
		_treeView.BeforeExpand += OnBeforeExpand;
		_contextMenu = new ContextMenuStrip();
		var collapse = new ToolStripMenuItem("Collapse All");
		collapse.Click += delegate { _treeView.CollapseAll(); };
		_contextMenu.Items.Add(collapse);
		_treeView.ContextMenuStrip = _contextMenu;
		Controls.AddRange([_searchControl, _treeView]);
	}

	private static string? FolderOf(VmElement element) => element switch {
		ParameterHolder h => h.ParentFolder,
		Parameter p => p.ParentFolder,
		Event e => e.ParentFolder,
		Graph g => g.ParentFolder,
		CustomType c => c.ParentFolder,
		MindMap m => m.ParentFolder?.ToString(),
		_ => null
	};

	private void CollectFolders() {
		_folders = new Dictionary<string, List<VmElement>>();
		foreach (var element in _vm.ElementsById.Values) {
			var folder = FolderOf(element);
			if (string.IsNullOrEmpty(folder)) continue;
			if (!_folders.TryGetValue(folder, out var list)) {
				list = [];
				_folders[folder] = list;
			}
			list.Add(element);
		}
	}

	private static string NameOf(VmElement element) => element switch {
		INamedElement n => n.Name,
		Parameter p => p.Name,
		Event e => e.Name,
		Graph g => g.Name,
		CustomType c => c.Name,
		MindMap m => m.Name,
		_ => element.GetType().Name
	} ?? string.Empty;

	private static string? DisplayNameOf(VmElement element) => element switch {
		Parameter p => p.DisplayName,
		Event e => e.DisplayName,
		_ => null
	};

	private static VmElement? OwnerOf(VmElement element) => element switch {
		Parameter p => p.Parent?.Element,
		Event e => e.Parent.Element,
		Graph g => g.Parent.Element,
		MindMap m => m.Parent.Element,
		ParameterHolder h => h.Parent,
		_ => null
	};

	/// <summary>Name, led by the designer DisplayName when it says something the Name does not.</summary>
	private static string Label(VmElement element) {
		var name = NameOf(element);
		var display = DisplayNameOf(element);
		return !string.IsNullOrEmpty(display) && display != name ? $"{display}  ({name})" : name;
	}

	private static string Tooltip(VmElement element) {
		var lines = new List<string> { $"{element.GetType().Name} {element.Id}", $"Name: {NameOf(element)}" };
		var display = DisplayNameOf(element);
		if (!string.IsNullOrEmpty(display)) lines.Add($"DisplayName: {display}");
		var owner = OwnerOf(element);
		if (owner != null) lines.Add($"Owner: {Label(owner)} [{owner.Id}]");
		var folder = FolderOf(element);
		if (!string.IsNullOrEmpty(folder)) lines.Add($"Folder: {folder}");
		return string.Join("\n", lines);
	}

	private static string FolderLabel(string folder, List<VmElement> members) {
		VmElement? shared = null;
		var single = true;
		foreach (var member in members) {
			var owner = OwnerOf(member);
			if (owner == null) continue;
			if (shared == null) shared = owner;
			else if (shared.Id != owner.Id) {
				single = false;
				break;
			}
		}
		var suffix = single && shared != null ? $" - in {Label(shared)}" : string.Empty;
		return $"Folder {folder}{suffix}  [{members.Count}]";
	}

	private bool Matches(VmElement element) =>
		_searchControl.IsMatchAny(NameOf(element), DisplayNameOf(element) ?? string.Empty, element.Id.ToString());

	private void LoadFolders() {
		_treeView.BeginUpdate();
		_treeView.Nodes.Clear();
		if (_folders.Count == 0) {
			_treeView.Nodes.Add(new TreeNode("No designer folders in this VM (Release VMs do not keep ParentFolder).") {
				ForeColor = Color.Gray
			});
			_treeView.EndUpdate();
			_searchControl.StatusText = "No folders.";
			return;
		}

		var searching = !string.IsNullOrEmpty(_searchControl.SearchText);
		var shown = 0;
		foreach (var folder in _folders.Keys.OrderBy(k => k.Length).ThenBy(k => k, StringComparer.Ordinal)) {
			var members = _folders[folder];
			var folderMatches = searching && _searchControl.IsMatch(folder);
			if (searching && !folderMatches && !members.Any(Matches)) continue;
			var node = new TreeNode(FolderLabel(folder, members)) {
				Tag = folder,
				ForeColor = Color.DarkGoldenrod,
				ToolTipText = $"Designer folder id {folder}\n{members.Count} element(s)"
			};
			if (folderMatches) node.BackColor = Color.Yellow;
			node.Nodes.Add(new TreeNode("...") { Name = PendingKey });
			_treeView.Nodes.Add(node);
			shown++;
		}
		_treeView.EndUpdate();
		_searchControl.StatusText = $"Displaying {shown} of {_folders.Count} folders.";
	}

	private void OnBeforeExpand(object? sender, TreeViewCancelEventArgs e) {
		var node = e.Node;
		if (node?.Tag is not string folder || node.Nodes.Count != 1 || node.Nodes[0].Name != PendingKey) return;
		if (!_folders.TryGetValue(folder, out var members)) return;
		var searching = !string.IsNullOrEmpty(_searchControl.SearchText);
		_treeView.BeginUpdate();
		node.Nodes.Clear();
		foreach (var group in members.GroupBy(m => m.GetType().Name).OrderBy(g => g.Key, StringComparer.Ordinal)) {
			var groupNode = new TreeNode($"{group.Key} ({group.Count()})") { ForeColor = Color.Gray };
			foreach (var element in group.OrderBy(Label, StringComparer.OrdinalIgnoreCase)) {
				var child = new TreeNode($"{Label(element)} [{element.Id}]") {
					Tag = element,
					ToolTipText = Tooltip(element)
				};
				if (searching && Matches(element)) child.BackColor = Color.Yellow;
				groupNode.Nodes.Add(child);
			}
			node.Nodes.Add(groupNode);
		}
		_treeView.EndUpdate();
	}

	private void OnNodeDoubleClick(object? sender, TreeNodeMouseClickEventArgs e) {
		if (e.Node?.Tag is VmElement element) _show(element);
	}
}
