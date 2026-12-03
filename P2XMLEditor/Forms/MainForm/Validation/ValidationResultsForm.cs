using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using P2XMLEditor.Core;
using P2XMLEditor.Forms.Editors.Actions;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.Validation;

namespace P2XMLEditor.Forms.MainForm.Validation;

/// <summary>
/// Lists the issues <see cref="VmValidator.RunAll"/> found, filterable by severity. Double-clicking
/// an issue opens graph-placed elements in the graph editor and everything else in a raw tab.
/// </summary>
public sealed class ValidationResultsForm : Form {
	private const string AllSeverities = "All";

	private readonly MainForm _mainForm;
	private readonly VirtualMachine _vm;
	private readonly List<ValidationIssue> _issues;
	private readonly ListView _list;
	private readonly ComboBox _severityFilter;
	private readonly Label _summary;

	public ValidationResultsForm(MainForm mainForm, VirtualMachine vm, List<ValidationIssue> issues) {
		_mainForm = mainForm;
		_vm = vm;
		_issues = issues
			.OrderByDescending(i => i.Severity)
			.ThenBy(i => i.Check, StringComparer.Ordinal)
			.ToList();

		Text = "Validation Results";
		Width = 1000;
		Height = 600;
		StartPosition = FormStartPosition.CenterParent;

		var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false };
		top.Controls.Add(new Label { Text = "Severity:", AutoSize = true, Anchor = AnchorStyles.Left });
		_severityFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
		_severityFilter.Items.Add(AllSeverities);
		foreach (var s in Enum.GetValues<IssueSeverity>().Reverse()) _severityFilter.Items.Add(s.ToString());
		_severityFilter.SelectedIndex = 0;
		_severityFilter.SelectedIndexChanged += (_, _) => Populate();
		top.Controls.Add(_severityFilter);
		_summary = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
		top.Controls.Add(_summary);

		_list = new ListView {
			Dock = DockStyle.Fill,
			View = View.Details,
			FullRowSelect = true,
			GridLines = true,
			MultiSelect = false
		};
		_list.Columns.Add("Severity", 70);
		_list.Columns.Add("Check", 200);
		_list.Columns.Add("Element", 300);
		_list.Columns.Add("Message", 420);
		_list.DoubleClick += List_DoubleClick;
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

		Controls.Add(_list);
		Controls.Add(top);
		Populate();
	}

	private void Populate() {
		var selected = _severityFilter.SelectedItem as string ?? AllSeverities;
		var shown = selected == AllSeverities
			? _issues
			: _issues.Where(i => i.Severity.ToString() == selected).ToList();

		_list.BeginUpdate();
		_list.Items.Clear();
		foreach (var issue in shown) {
			var item = new ListViewItem(issue.Severity.ToString()) { Tag = issue };
			item.SubItems.Add(issue.Check);
			item.SubItems.Add(DescribeElement(issue));
			item.SubItems.Add(issue.Message);
			_list.Items.Add(item);
		}
		_list.EndUpdate();

		int errors = _issues.Count(i => i.Severity == IssueSeverity.Error);
		int warnings = _issues.Count(i => i.Severity == IssueSeverity.Warning);
		int infos = _issues.Count(i => i.Severity == IssueSeverity.Info);
		_summary.Text = $"Showing {shown.Count} of {_issues.Count} — {errors} error(s), {warnings} warning(s), {infos} info";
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
}
