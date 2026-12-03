using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using P2XMLEditor.Core;
using P2XMLEditor.Forms.Editors.Actions;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.Validation;

namespace P2XMLEditor.Forms.MainForm.Validation;

/// <summary>
/// Lists the issues <see cref="VmValidator.RunAll"/> found. Supports severity toggles, text search,
/// per-check enable/disable (persisted via <see cref="SettingsManager"/>), grouping by check, CSV/TSV
/// export and copying rows. Double-clicking an issue opens its element via <see cref="MainForm.ShowElement"/>.
/// </summary>
public sealed class ValidationResultsForm : Form {
	private readonly MainForm _mainForm;
	private readonly VirtualMachine _vm;
	private readonly List<ValidationIssue> _issues;
	private readonly Dictionary<ValidationIssue, string> _elementText = new(ReferenceEqualityComparer.Instance);
	private readonly ListView _list;
	private readonly CheckBox _showErrors;
	private readonly CheckBox _showWarnings;
	private readonly CheckBox _showInfos;
	private readonly CheckBox _groupByCheck;
	private readonly TextBox _search;
	private readonly CheckedListBox _checks;
	private readonly Label _summary;
	private readonly HashSet<string> _disabled;

	public ValidationResultsForm(MainForm mainForm, VirtualMachine vm, List<ValidationIssue> issues) {
		_mainForm = mainForm;
		_vm = vm;
		_issues = issues
			.OrderByDescending(i => i.Severity)
			.ThenBy(i => i.Check, StringComparer.Ordinal)
			.ToList();
		foreach (var issue in _issues) _elementText[issue] = DescribeElement(issue);
		_disabled = new HashSet<string>(
			SettingsManager.Settings.DisabledValidationChecks ?? new List<string>(), StringComparer.Ordinal);

		Text = "Validation Results";
		Width = 1200;
		Height = 650;
		StartPosition = FormStartPosition.CenterParent;

		var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
		_showErrors = MakeToggle(top);
		_showWarnings = MakeToggle(top);
		_showInfos = MakeToggle(top);
		top.Controls.Add(new Label { Text = "Search:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 6, 0, 0) });
		_search = new TextBox { Width = 200 };
		_search.TextChanged += (_, _) => Populate();
		top.Controls.Add(_search);
		_groupByCheck = new CheckBox { Text = "Group by check", AutoSize = true, Margin = new Padding(12, 3, 3, 3) };
		_groupByCheck.CheckedChanged += (_, _) => Populate();
		top.Controls.Add(_groupByCheck);
		var copyButton = new Button { Text = "Copy selected", AutoSize = true };
		copyButton.Click += (_, _) => CopySelected();
		top.Controls.Add(copyButton);
		var exportButton = new Button { Text = "Export...", AutoSize = true };
		exportButton.Click += (_, _) => Export();
		top.Controls.Add(exportButton);
		_summary = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 6, 0, 0) };
		top.Controls.Add(_summary);

		_list = new ListView {
			Dock = DockStyle.Fill,
			View = View.Details,
			FullRowSelect = true,
			GridLines = true,
			MultiSelect = true
		};
		_list.Columns.Add("Severity", 70);
		_list.Columns.Add("Check", 200);
		_list.Columns.Add("Element", 300);
		_list.Columns.Add("Message", 420);
		_list.DoubleClick += List_DoubleClick;
		_list.KeyDown += List_KeyDown;
		var applyFix = new ToolStripMenuItem("Apply fix");
		applyFix.Click += (_, _) => ApplyFix();
		_list.ContextMenuStrip = new ContextMenuStrip();
		_list.ContextMenuStrip.Items.Add(applyFix);
		_list.ContextMenuStrip.Opening += (_, args) => {
			var fixable = _list.SelectedItems.Count > 0
				&& _list.SelectedItems[0].Tag is ValidationIssue { Fix: not null };
			applyFix.Enabled = fixable;
			applyFix.Text = fixable && _list.SelectedItems[0].Tag is ValidationIssue { FixLabel: { } label }
				? $"Apply fix: {label}"
				: "Apply fix";
		};

		_checks = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
		var checkNames = VmValidator.AllChecks().Select(c => c.Name)
			.Concat(_issues.Select(i => i.Check))
			.Distinct(StringComparer.Ordinal)
			.OrderBy(n => n, StringComparer.Ordinal)
			.ToList();
		foreach (var name in checkNames) {
			int count = _issues.Count(i => i.Check == name);
			_checks.Items.Add(new CheckEntry(name, count), !_disabled.Contains(name));
		}
		_checks.ItemCheck += Checks_ItemCheck;

		var checksPanel = new Panel { Dock = DockStyle.Fill };
		var checksButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
		var allButton = new Button { Text = "Enable all", AutoSize = true };
		allButton.Click += (_, _) => SetAllChecks(true);
		var noneButton = new Button { Text = "Disable all", AutoSize = true };
		noneButton.Click += (_, _) => SetAllChecks(false);
		checksButtons.Controls.Add(allButton);
		checksButtons.Controls.Add(noneButton);
		checksPanel.Controls.Add(_checks);
		checksPanel.Controls.Add(checksButtons);
		checksPanel.Controls.Add(new Label { Text = "Checks (unchecked = hidden):", Dock = DockStyle.Top, AutoSize = true });

		var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
		split.Panel1.Controls.Add(checksPanel);
		split.Panel2.Controls.Add(_list);

		Controls.Add(split);
		Controls.Add(top);
		Load += (_, _) => split.SplitterDistance = 280;
		Populate();
	}

	private sealed record CheckEntry(string Name, int Count) {
		public override string ToString() => $"{Name} ({Count})";
	}

	private CheckBox MakeToggle(FlowLayoutPanel top) {
		var box = new CheckBox { Checked = true, AutoSize = true, Margin = new Padding(3, 3, 6, 3) };
		box.CheckedChanged += (_, _) => Populate();
		top.Controls.Add(box);
		return box;
	}

	private void Checks_ItemCheck(object? sender, ItemCheckEventArgs e) {
		if (_checks.Items[e.Index] is not CheckEntry entry) return;
		if (e.NewValue == CheckState.Checked) _disabled.Remove(entry.Name);
		else _disabled.Add(entry.Name);
		SaveDisabled();
		// ItemCheck fires before the check state changes; refresh after it settles.
		BeginInvoke(new Action(Populate));
	}

	private void SetAllChecks(bool enabled) {
		_checks.ItemCheck -= Checks_ItemCheck;
		for (int i = 0; i < _checks.Items.Count; i++) {
			_checks.SetItemChecked(i, enabled);
			if (_checks.Items[i] is not CheckEntry entry) continue;
			if (enabled) _disabled.Remove(entry.Name);
			else _disabled.Add(entry.Name);
		}
		_checks.ItemCheck += Checks_ItemCheck;
		SaveDisabled();
		Populate();
	}

	private void SaveDisabled() {
		SettingsManager.Settings.DisabledValidationChecks = _disabled.OrderBy(n => n, StringComparer.Ordinal).ToList();
		SettingsManager.Save();
	}

	private bool SeverityShown(IssueSeverity severity) => severity switch {
		IssueSeverity.Error => _showErrors.Checked,
		IssueSeverity.Warning => _showWarnings.Checked,
		_ => _showInfos.Checked
	};

	private List<ValidationIssue> Filtered() {
		var term = _search.Text.Trim();
		return _issues.Where(i =>
			!_disabled.Contains(i.Check) &&
			SeverityShown(i.Severity) &&
			(term.Length == 0 ||
			 i.Check.Contains(term, StringComparison.OrdinalIgnoreCase) ||
			 i.Message.Contains(term, StringComparison.OrdinalIgnoreCase) ||
			 _elementText[i].Contains(term, StringComparison.OrdinalIgnoreCase))
		).ToList();
	}

	private void Populate() {
		var enabled = _issues.Where(i => !_disabled.Contains(i.Check)).ToList();
		_showErrors.Text = $"Errors ({enabled.Count(i => i.Severity == IssueSeverity.Error)})";
		_showWarnings.Text = $"Warnings ({enabled.Count(i => i.Severity == IssueSeverity.Warning)})";
		_showInfos.Text = $"Info ({enabled.Count(i => i.Severity == IssueSeverity.Info)})";

		var shown = Filtered();
		bool grouped = _groupByCheck.Checked;

		_list.BeginUpdate();
		_list.Items.Clear();
		_list.Groups.Clear();
		_list.ShowGroups = grouped;
		var groups = new Dictionary<string, ListViewGroup>(StringComparer.Ordinal);
		if (grouped) {
			foreach (var g in shown.GroupBy(i => i.Check).OrderBy(g => g.Key, StringComparer.Ordinal)) {
				var group = new ListViewGroup(g.Key, $"{g.Key} ({g.Count()})");
				groups[g.Key] = group;
				_list.Groups.Add(group);
			}
		}
		foreach (var issue in shown) {
			var item = new ListViewItem(issue.Severity.ToString()) { Tag = issue };
			item.SubItems.Add(issue.Check);
			item.SubItems.Add(_elementText[issue]);
			item.SubItems.Add(issue.Message);
			if (issue.Severity == IssueSeverity.Error) item.ForeColor = Color.DarkRed;
			else if (issue.Severity == IssueSeverity.Warning) item.ForeColor = Color.DarkGoldenrod;
			if (grouped) item.Group = groups[issue.Check];
			_list.Items.Add(item);
		}
		_list.EndUpdate();

		_summary.Text = $"Showing {shown.Count} of {_issues.Count}";
	}

	private string DescribeElement(ValidationIssue issue) {
		if (issue.Element == null) return "(VM-wide)";
		var name = VmElementPicker.Describe(issue.Element, _vm);
		var head = $"{issue.Element.GetType().Name} {issue.Element.Id}";
		return string.IsNullOrEmpty(name) ? head : $"{head} {name}";
	}

	/// <summary>
	/// Runs the selected issue's quick-fix, refreshes the open tabs the way editors do after a
	/// structural change (there is no undo history to record into), then re-validates.
	/// </summary>
	private void ApplyFix() {
		if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not ValidationIssue { Fix: { } fix }) return;
		try {
			fix(_vm);
		} catch (Exception ex) {
			MessageBox.Show(this, $"Fix failed: {ex.Message}", "Apply fix", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
		_mainForm.RefreshLoadedTabs();
		var fresh = VmValidator.RunAll(_vm)
			.OrderByDescending(i => i.Severity)
			.ThenBy(i => i.Check, StringComparer.Ordinal)
			.ToList();
		_issues.Clear();
		_issues.AddRange(fresh);
		Populate();
	}

	private void List_DoubleClick(object? sender, EventArgs e) {
		if (_list.SelectedItems.Count == 0) return;
		if (_list.SelectedItems[0].Tag is ValidationIssue { Element: { } element })
			_mainForm.ShowElement(element);
	}

	private void List_KeyDown(object? sender, KeyEventArgs e) {
		if (e.Control && e.KeyCode == Keys.C) {
			CopySelected();
			e.Handled = true;
		} else if (e.Control && e.KeyCode == Keys.A) {
			_list.BeginUpdate();
			foreach (ListViewItem item in _list.Items) item.Selected = true;
			_list.EndUpdate();
			e.Handled = true;
		} else if (e.KeyCode == Keys.Enter) {
			List_DoubleClick(sender, e);
			e.Handled = true;
		}
	}

	private void CopySelected() {
		var rows = _list.SelectedItems.Cast<ListViewItem>()
			.Select(i => i.Tag).OfType<ValidationIssue>().ToList();
		if (rows.Count == 0) return;
		try {
			Clipboard.SetText(BuildTable(rows, '\t', header: false));
		} catch (Exception ex) {
			MessageBox.Show($"Could not copy to clipboard: {ex.Message}", "Copy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	private void Export() {
		using var dialog = new SaveFileDialog {
			Title = "Export validation results",
			Filter = "CSV (*.csv)|*.csv|Tab-separated (*.tsv)|*.tsv",
			FileName = "validation.csv"
		};
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		bool tsv = dialog.FilterIndex == 2 ||
		           Path.GetExtension(dialog.FileName).Equals(".tsv", StringComparison.OrdinalIgnoreCase);
		try {
			File.WriteAllText(dialog.FileName, BuildTable(Filtered(), tsv ? '\t' : ',', header: true), new UTF8Encoding(true));
		} catch (Exception ex) {
			MessageBox.Show($"Export failed: {ex.Message}", "Export", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}

	private string BuildTable(IEnumerable<ValidationIssue> rows, char sep, bool header) {
		var sb = new StringBuilder();
		if (header) AppendRow(sb, sep, "Severity", "Check", "ElementId", "Element", "Message");
		foreach (var i in rows)
			AppendRow(sb, sep, i.Severity.ToString(), i.Check, i.Element?.Id.ToString() ?? "", _elementText[i], i.Message);
		return sb.ToString();
	}

	private static void AppendRow(StringBuilder sb, char sep, params string[] fields) {
		for (int f = 0; f < fields.Length; f++) {
			if (f > 0) sb.Append(sep);
			sb.Append(Escape(fields[f], sep));
		}
		sb.Append("\r\n");
	}

	private static string Escape(string value, char sep) {
		if (sep == '\t')
			return value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
		if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0) return value;
		return "\"" + value.Replace("\"", "\"\"") + "\"";
	}
}
