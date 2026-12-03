using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using P2XMLEditor.Core;
using P2XMLEditor.Forms.Editors.Actions;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Forms.MainForm.Raw;

/// <summary>
/// Raw view of one element type: a virtual, debounced-filter list of every element of the type,
/// and for the selected element its properties, its referrers (lazy tree) and what it references.
/// Double-clicking any element anywhere navigates here (switching type if needed), with Back.
/// </summary>
public class RawBrowser : Panel {
    private const int FilterDelayMs = 250;
    private const int MaxListItemsShown = 50;
    private static readonly object LazyMarker = new();

    private readonly VirtualMachine _vm;
    private Type _elementType;
    private List<VmElement> _allElements = [];
    private List<VmElement> _filtered = [];
    private readonly Stack<VmElement> _history = new();
    private VmElement? _current;

    private readonly System.Windows.Forms.Timer _filterTimer = new() { Interval = FilterDelayMs };
    private ComboBox _typeBox = null!;
    private TextBox _filterBox = null!;
    private ListView _list = null!;
    private Label _statusLabel = null!;
    private Button _backButton = null!;
    private Label _currentLabel = null!;
    private ListView _properties = null!;
    private TreeView _referrers = null!;
    private ListView _references = null!;
    private bool _suppressSelection;

    public RawBrowser(VirtualMachine vm, Type elementType) {
        _vm = vm;
        _elementType = elementType;
        Dock = DockStyle.Fill;

        SetupControls();
        _filterTimer.Tick += (_, _) => { _filterTimer.Stop(); ApplyFilter(); };
        LoadElements();
    }

    protected override void Dispose(bool disposing) {
        if (disposing) _filterTimer.Dispose();
        base.Dispose(disposing);
    }

    // --- Layout ----------------------------------------------------------------------------------

    private void SetupControls() {
        var split = new SplitContainer {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 450
        };
        Controls.Add(split);

        // Left: type + filter + virtual list.
        var topPanel = new TableLayoutPanel { Dock = DockStyle.Top, Height = 30, ColumnCount = 3, RowCount = 1 };
        topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 45));
        topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _typeBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var t in _vm.ElementsByType.Keys.Where(t => t != typeof(VmElement) && t != typeof(object))
                     .OrderBy(t => t.Name, StringComparer.Ordinal))
            _typeBox.Items.Add(new TypeItem(t));
        SelectTypeInBox(_elementType);
        _typeBox.SelectedIndexChanged += (_, _) => {
            if (_suppressSelection || _typeBox.SelectedItem is not TypeItem ti || ti.Type == _elementType) return;
            _elementType = ti.Type;
            LoadElements();
        };
        _filterBox = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Filter (regex on id / name / type)" };
        _filterBox.TextChanged += (_, _) => { _filterTimer.Stop(); _filterTimer.Start(); };
        topPanel.Controls.Add(_typeBox, 0, 0);
        topPanel.Controls.Add(new Label { Text = "Filter:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight }, 1, 0);
        topPanel.Controls.Add(_filterBox, 2, 0);

        _statusLabel = new Label { Dock = DockStyle.Bottom, Height = 20 };

        _list = new ListView {
            Dock = DockStyle.Fill, View = View.Details, VirtualMode = true,
            FullRowSelect = true, MultiSelect = false, HideSelection = false
        };
        _list.Columns.Add("Id", 150);
        _list.Columns.Add("Name", 200);
        _list.Columns.Add("Type", 100);
        _list.RetrieveVirtualItem += OnRetrieveVirtualItem;
        _list.SelectedIndexChanged += (_, _) => {
            if (_suppressSelection || _list.SelectedIndices.Count == 0) return;
            var idx = _list.SelectedIndices[0];
            if (idx >= 0 && idx < _filtered.Count) NavigateTo(_filtered[idx], pushHistory: true, syncList: false);
        };

        split.Panel1.Controls.Add(_list);
        split.Panel1.Controls.Add(topPanel);
        split.Panel1.Controls.Add(_statusLabel);

        // Right: nav bar + tabs.
        var navPanel = new Panel { Dock = DockStyle.Top, Height = 30 };
        _backButton = new Button { Text = "< Back", Dock = DockStyle.Left, Width = 70, Enabled = false };
        _backButton.Click += (_, _) => GoBack();
        _currentLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        navPanel.Controls.Add(_currentLabel);
        navPanel.Controls.Add(_backButton);

        _properties = new ListView {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false
        };
        _properties.Columns.Add("Property", 180);
        _properties.Columns.Add("Value", 600);
        _properties.DoubleClick += (_, _) => NavigateToTag(_properties.SelectedItems.Count > 0 ? _properties.SelectedItems[0].Tag : null);

        _referrers = new TreeView {
            Dock = DockStyle.Fill, FullRowSelect = true, HideSelection = false,
            ShowLines = true, ShowPlusMinus = true
        };
        _referrers.BeforeExpand += OnReferrerBeforeExpand;
        _referrers.NodeMouseDoubleClick += (_, e) => NavigateToTag(e.Node?.Tag);

        _references = new ListView {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false
        };
        _references.Columns.Add("Type", 140);
        _references.Columns.Add("Id", 150);
        _references.Columns.Add("Name", 400);
        _references.DoubleClick += (_, _) => NavigateToTag(_references.SelectedItems.Count > 0 ? _references.SelectedItems[0].Tag : null);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(MakePage("Properties", _properties));
        tabs.TabPages.Add(MakePage("Referenced by", _referrers));
        tabs.TabPages.Add(MakePage("References", _references));

        split.Panel2.Controls.Add(tabs);
        split.Panel2.Controls.Add(navPanel);
    }

    private static TabPage MakePage(string text, Control content) {
        var page = new TabPage(text);
        page.Controls.Add(content);
        return page;
    }

    private void SelectTypeInBox(Type type) {
        _suppressSelection = true;
        try {
            for (var i = 0; i < _typeBox.Items.Count; i++)
                if (_typeBox.Items[i] is TypeItem ti && ti.Type == type) { _typeBox.SelectedIndex = i; break; }
        } finally {
            _suppressSelection = false;
        }
    }

    private sealed class TypeItem(Type type) {
        public Type Type { get; } = type;
        public override string ToString() => Type.Name;
    }

    // --- List ------------------------------------------------------------------------------------

    private void LoadElements() {
        _allElements = _vm.ElementsByType.TryGetValue(_elementType, out var list) ? list : [];
        UpdateTabTitle();
        ApplyFilter();
    }

    private void UpdateTabTitle() {
        if (Parent is TabPage page) page.Text = $"Raw {_elementType.Name}s";
    }

    protected override void OnParentChanged(EventArgs e) {
        base.OnParentChanged(e);
        UpdateTabTitle();
    }

    private void ApplyFilter() {
        var text = _filterBox.Text;
        Func<string, bool>? match = null;
        if (!string.IsNullOrWhiteSpace(text)) {
            try {
                var regex = new Regex(text, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                    TimeSpan.FromMilliseconds(50));
                match = s => { try { return regex.IsMatch(s); } catch (RegexMatchTimeoutException) { return false; } };
            } catch (ArgumentException) {
                // Not a valid regex (yet): fall back to a plain substring match.
                match = s => s.Contains(text, StringComparison.OrdinalIgnoreCase);
            }
        }

        _filtered = match == null
            ? _allElements
            : _allElements.Where(el => match(RowText(el))).ToList();

        _suppressSelection = true;
        try {
            _list.SelectedIndices.Clear();
            _list.VirtualListSize = _filtered.Count;
            _list.Invalidate();
        } finally {
            _suppressSelection = false;
        }
        _statusLabel.Text = $"Displaying {_filtered.Count}/{_allElements.Count} {_elementType.Name} elements.";
        SyncListSelection();
    }

    private string RowText(VmElement el) => $"{el.Id} {VmElementPicker.Describe(el, _vm)} {el.GetType().Name}";

    private void OnRetrieveVirtualItem(object? sender, RetrieveVirtualItemEventArgs e) {
        if (e.ItemIndex < 0 || e.ItemIndex >= _filtered.Count) {
            e.Item = new ListViewItem("");
            return;
        }
        var el = _filtered[e.ItemIndex];
        var item = new ListViewItem(el.Id.ToString());
        item.SubItems.Add(VmElementPicker.Describe(el, _vm));
        item.SubItems.Add(el.GetType().Name);
        e.Item = item;
    }

    private void SyncListSelection() {
        if (_current == null) return;
        var idx = _filtered.IndexOf(_current);
        _suppressSelection = true;
        try {
            _list.SelectedIndices.Clear();
            if (idx >= 0) {
                _list.SelectedIndices.Add(idx);
                _list.EnsureVisible(idx);
            }
        } finally {
            _suppressSelection = false;
        }
    }

    // --- Navigation ------------------------------------------------------------------------------

    /// <summary>Shows <paramref name="element"/>, switching type and clearing the filter as needed; the previous element goes on the back history.</summary>
    public void Navigate(VmElement element) => NavigateTo(element, pushHistory: true, syncList: true);

    private void NavigateToTag(object? tag) {
        if (tag is VmElement el) NavigateTo(el, pushHistory: true, syncList: true);
    }

    private void NavigateTo(VmElement element, bool pushHistory, bool syncList) {
        if (ReferenceEquals(element, _current)) return;
        if (pushHistory && _current != null) _history.Push(_current);
        _current = element;
        _backButton.Enabled = _history.Count > 0;

        if (syncList) {
            if (!_allElements.Contains(element)) {
                // Switch to the most specific listed type the element belongs to.
                var t = element.GetType();
                while (t != null && t != typeof(VmElement) && !_vm.ElementsByType.ContainsKey(t)) t = t.BaseType;
                if (t != null && t != typeof(VmElement) && _vm.ElementsByType.ContainsKey(t)) {
                    _elementType = t;
                    SelectTypeInBox(t);
                    _allElements = _vm.ElementsByType[t];
                    UpdateTabTitle();
                }
            }
            if (!_filtered.Contains(element) && _allElements.Contains(element)) {
                _filterBox.Text = ""; // clears the filter so the target shows; TextChanged restarts the timer
                _filterTimer.Stop();
            }
            ApplyFilter(); // also re-syncs the selection
        }

        ShowDetails(element);
    }

    private void GoBack() {
        if (_history.Count == 0) return;
        NavigateTo(_history.Pop(), pushHistory: false, syncList: true);
        _backButton.Enabled = _history.Count > 0;
    }

    // --- Details ---------------------------------------------------------------------------------

    private void ShowDetails(VmElement element) {
        _currentLabel.Text = VmElementPicker.DescribeDetailed(element, _vm);
        ShowProperties(element);
        ShowReferrers(element);
        ShowReferences(element);
    }

    private void ShowProperties(VmElement element) {
        _properties.BeginUpdate();
        _properties.Items.Clear();
        var props = element.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .OrderBy(p => p.Name == nameof(VmElement.Id) ? 0 : 1)
            .ThenBy(p => p.Name, StringComparer.Ordinal);
        foreach (var p in props) {
            object? value;
            try {
                value = p.GetValue(element);
            } catch (Exception ex) {
                _properties.Items.Add(new ListViewItem(new[] { p.Name, $"<error: {(ex.InnerException ?? ex).Message}>" }));
                continue;
            }
            AddPropertyRows(p.Name, value);
        }
        _properties.EndUpdate();
    }

    private void AddPropertyRows(string name, object? value) {
        var single = AsElement(value);
        if (single != null || value is null or string || value.GetType().IsPrimitive || value is Enum) {
            var row = new ListViewItem(new[] { name, FormatScalar(value) }) { Tag = single };
            if (single != null) row.ForeColor = SystemColors.HotTrack;
            _properties.Items.Add(row);
            return;
        }

        if (value is IEnumerable enumerable) {
            var items = new List<object?>();
            var count = 0;
            foreach (var o in enumerable) {
                if (count < MaxListItemsShown) items.Add(o);
                count++;
            }
            _properties.Items.Add(new ListViewItem(new[] { name, $"{count} item(s)" }));
            for (var i = 0; i < items.Count; i++) {
                var el = AsElement(items[i]) ?? AsElement(ValueOfPair(items[i]));
                var row = new ListViewItem(new[] { $"    [{i}]", FormatScalar(items[i]) }) { Tag = el };
                if (el != null) row.ForeColor = SystemColors.HotTrack;
                _properties.Items.Add(row);
            }
            if (count > items.Count)
                _properties.Items.Add(new ListViewItem(new[] { "    …", $"{count - items.Count} more not shown" }));
            return;
        }

        _properties.Items.Add(new ListViewItem(new[] { name, FormatScalar(value) }));
    }

    /// <summary>A VmElement, or a wrapper struct exposing one through an <c>Element</c> property.</summary>
    private static VmElement? AsElement(object? value) {
        if (value is VmElement el) return el;
        if (value == null) return null;
        var prop = value.GetType().GetProperty("Element", BindingFlags.Public | BindingFlags.Instance);
        if (prop == null || !typeof(VmElement).IsAssignableFrom(prop.PropertyType) || prop.GetIndexParameters().Length > 0)
            return null;
        try { return prop.GetValue(value) as VmElement; } catch { return null; }
    }

    /// <summary>The Value of a KeyValuePair-like item, for dictionaries of elements.</summary>
    private static object? ValueOfPair(object? item) {
        if (item == null) return null;
        var t = item.GetType();
        if (!t.IsGenericType || t.GetGenericTypeDefinition() != typeof(KeyValuePair<,>)) return null;
        return t.GetProperty("Value")?.GetValue(item);
    }

    private string FormatScalar(object? value) {
        if (value == null) return "(null)";
        var el = AsElement(value);
        if (el != null) return VmElementPicker.DescribeDetailed(el, _vm);
        var pairValue = AsElement(ValueOfPair(value));
        if (pairValue != null) {
            var key = value.GetType().GetProperty("Key")?.GetValue(value);
            return $"{key} = {VmElementPicker.DescribeDetailed(pairValue, _vm)}";
        }
        if (value is string s) return s;
        if (value is IEnumerable e and not string) {
            var n = 0;
            foreach (var _ in e) n++;
            return $"{value.GetType().Name} ({n} item(s))";
        }
        try { return value.ToString() ?? ""; } catch { return value.GetType().Name; }
    }

    // --- Referenced by (lazy tree) ---------------------------------------------------------------

    private void ShowReferrers(VmElement element) {
        _referrers.BeginUpdate();
        _referrers.Nodes.Clear();
        var root = MakeElementNode(element, $"Referenced by → {VmElementPicker.DescribeDetailed(element, _vm)}");
        _referrers.Nodes.Add(root);
        root.Expand(); // fills via BeforeExpand
        _referrers.EndUpdate();
    }

    private TreeNode MakeElementNode(VmElement element, string? text = null) {
        var node = new TreeNode(text ?? $"{element.GetType().Name}: {element.Id} - {VmElementPicker.Describe(element, _vm)}") {
            Tag = element
        };
        if (_vm.GetReferrers(element.Id).Count > 0)
            node.Nodes.Add(new TreeNode("…") { Tag = LazyMarker });
        return node;
    }

    private void OnReferrerBeforeExpand(object? sender, TreeViewCancelEventArgs e) {
        var node = e.Node;
        if (node == null || node.Nodes.Count != 1 || node.Nodes[0].Tag != LazyMarker || node.Tag is not VmElement el)
            return;
        _referrers.BeginUpdate();
        node.Nodes.Clear();
        // Ancestors on this path are shown as leaves to break reference cycles.
        var ancestors = new HashSet<ulong>();
        for (var n = node; n != null; n = n.Parent)
            if (n.Tag is VmElement a) ancestors.Add(a.Id);
        foreach (var r in DomainReferenceFinder.GetDirectReferences(el, _vm)) {
            if (ancestors.Contains(r.Id)) {
                node.Nodes.Add(new TreeNode($"{r.GetType().Name}: {r.Id} - {VmElementPicker.Describe(r, _vm)} (cycle)") { Tag = r });
                continue;
            }
            node.Nodes.Add(MakeElementNode(r));
        }
        if (node.Nodes.Count == 0) node.Nodes.Add(new TreeNode("(no referrers)"));
        _referrers.EndUpdate();
    }

    // --- References (outgoing) -------------------------------------------------------------------

    private void ShowReferences(VmElement element) {
        _references.BeginUpdate();
        _references.Items.Clear();
        try {
            foreach (var r in DomainReferenceFinder.GetForwardReferences(element, _vm))
                _references.Items.Add(new ListViewItem(new[] { r.GetType().Name, r.Id.ToString(), VmElementPicker.Describe(r, _vm) }) { Tag = r });
        } catch (Exception ex) {
            _references.Items.Add(new ListViewItem(new[] { "<error>", "", ex.Message }));
        }
        _references.EndUpdate();
    }
}
