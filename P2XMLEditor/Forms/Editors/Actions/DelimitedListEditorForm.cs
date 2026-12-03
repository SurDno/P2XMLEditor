using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;

namespace P2XMLEditor.Forms.Editors.Actions;

/// <summary>
/// Edits a string argument the engine splits into a list — one grid row per element, one
/// column per field — and writes it back in exactly the format it came in.
///
/// Every loaded row remembers its original text, and <see cref="DelimitedListFormat.JoinRow"/>
/// writes a row whose cells were not changed as that text, so opening the dialog and pressing
/// OK changes nothing, and editing one row leaves the bytes of every other row alone. Problems
/// the engine would have with a row are shown beside it, not prevented: the corpus itself
/// carries a few, and the data outranks the editor.
/// </summary>
public sealed class DelimitedListEditorForm : Form {
	private const string ProblemColumnName = "__problem";

	private readonly DelimitedListFormat _format;
	private readonly string _original;
	private readonly string _head;
	private readonly string _emptyText;
	private readonly HashSet<string>? _knownNames;
	private readonly AutoCompleteStringCollection? _nameCompletion;
	private readonly int _fieldColumns;

	private readonly DataGridView _grid;
	private readonly TextBox _preview;
	private readonly Label _listProblems;
	private bool _loading;

	/// <param name="format">How the engine splits the string.</param>
	/// <param name="text">The literal as it stands.</param>
	/// <param name="storableNames">
	/// Names a <see cref="DelimitedFieldKind.StorableName"/> field may take, offered for
	/// completion and used to flag unknown names; null to do neither.
	/// </param>
	public DelimitedListEditorForm(DelimitedListFormat format, string text, IEnumerable<string>? storableNames) {
		_format = format;
		_original = text;

		Text = $"Edit {format.Name}";
		Size = new Size(820, 520);
		MinimumSize = new Size(520, 320);
		StartPosition = FormStartPosition.CenterParent;
		MinimizeBox = false;
		ShowInTaskbar = false;

		if (storableNames != null) {
			// The engine's price table always holds "Pathologic", whatever the templates are.
			_knownNames = new HashSet<string>(storableNames, StringComparer.Ordinal) { "Pathologic" };
			_nameCompletion = new AutoCompleteStringCollection();
			_nameCompletion.AddRange(_knownNames.OrderBy(n => n, StringComparer.Ordinal).ToArray());
		}

		var value = format.Split(text);
		_head = value.Head;
		_emptyText = value.EmptyText;
		// A row with more parts than the format names still has to round-trip, so it gets
		// extra columns rather than having its tail folded into the last one.
		_fieldColumns = Math.Max(format.Fields.Count, value.Rows.Select(r => r.Fields.Length).DefaultIfEmpty(0).Max());

		var description = new Label {
			Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 6, 8, 0),
			Text = format.Description + (_head.Length > 0 ? $"   Kept verbatim before the list: \"{_head}\"" : "")
		};

		_grid = new DataGridView {
			Dock = DockStyle.Fill, AllowUserToAddRows = true, AllowUserToDeleteRows = true,
			AllowUserToResizeRows = false, RowHeadersWidth = 28, SelectionMode = DataGridViewSelectionMode.CellSelect,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
		};
		for (var i = 0; i < _fieldColumns; i++) {
			var label = i < format.Fields.Count ? format.Fields[i].Label : $"Extra {i - format.Fields.Count + 1}";
			_grid.Columns.Add(new DataGridViewTextBoxColumn {
				Name = "f" + i, HeaderText = label, SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = 100
			});
		}
		_grid.Columns.Add(new DataGridViewTextBoxColumn {
			Name = ProblemColumnName, HeaderText = "Engine check", ReadOnly = true,
			SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = 120,
			DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Firebrick }
		});
		_grid.CellValueChanged += (_, _) => RefreshChecks(false);
		_grid.RowsRemoved += (_, _) => RefreshChecks(false);
		_grid.UserAddedRow += (_, _) => RefreshChecks(false);
		_grid.EditingControlShowing += OnEditingControlShowing;

		var side = new FlowLayoutPanel {
			Dock = DockStyle.Right, Width = 110, FlowDirection = FlowDirection.TopDown, Padding = new Padding(6)
		};
		side.Controls.Add(SideButton("Move up", () => MoveRow(-1)));
		side.Controls.Add(SideButton("Move down", () => MoveRow(1)));
		side.Controls.Add(SideButton("Remove", RemoveSelected));
		side.Controls.Add(SideButton("Revert", Revert));

		_listProblems = new Label { Dock = DockStyle.Bottom, Height = 22, ForeColor = Color.Firebrick, Padding = new Padding(8, 4, 8, 0) };
		_preview = new TextBox { Dock = DockStyle.Bottom, ReadOnly = true, Height = 24 };

		var buttons = new FlowLayoutPanel {
			Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, Padding = new Padding(10)
		};
		var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Margin = new Padding(0) };
		var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Margin = new Padding(8, 0, 0, 0) };
		ok.Click += (_, _) => _grid.EndEdit();
		buttons.Controls.AddRange([cancel, ok]);
		AcceptButton = ok;
		CancelButton = cancel;

		// Docking order: the last added claims its edge first.
		Controls.Add(_grid);
		Controls.Add(side);
		Controls.Add(description);
		Controls.Add(_listProblems);
		Controls.Add(_preview);
		Controls.Add(buttons);

		LoadRows(value.Rows);
	}

	/// <summary>The list as it is now written; the loaded text exactly when nothing changed.</summary>
	public string Value {
		get => _format.Join(_head, CurrentElements().Select(e => e.Text).ToList(), _emptyText);
	}

	private static Button SideButton(string text, System.Action onClick) {
		var button = new Button { Text = text, Width = 94, Margin = new Padding(0, 0, 0, 6) };
		button.Click += (_, _) => onClick();
		return button;
	}

	private void LoadRows(IEnumerable<DelimitedRow> rows) {
		_loading = true;
		try {
			_grid.Rows.Clear();
			foreach (var row in rows) {
				var index = _grid.Rows.Add();
				var gridRow = _grid.Rows[index];
				gridRow.Tag = row;
				for (var i = 0; i < _fieldColumns; i++)
					gridRow.Cells[i].Value = i < row.Fields.Length ? row.Fields[i] : "";
				if (row.IsMarker) {
					// A list-level flag is one token; the other cells mean nothing for it.
					for (var i = 1; i < _fieldColumns; i++) gridRow.Cells[i].ReadOnly = true;
					gridRow.DefaultCellStyle.ForeColor = Color.DarkSlateBlue;
				}
			}
		} finally {
			_loading = false;
		}
		RefreshChecks(true);
	}

	private void Revert() => LoadRows(_format.Split(_original).Rows);

	/// <summary>
	/// Every non-placeholder row as its element text, with the row it came from and the cells
	/// it was built from.
	/// </summary>
	private List<(DataGridViewRow GridRow, DelimitedRow Row, string[] Fields, string Text)> CurrentElements() {
		var result = new List<(DataGridViewRow, DelimitedRow, string[], string)>();
		foreach (DataGridViewRow gridRow in _grid.Rows) {
			if (gridRow.IsNewRow) continue;
			var cells = Enumerable.Range(0, _fieldColumns)
				.Select(i => gridRow.Cells[i].Value?.ToString() ?? "").ToArray();

			DelimitedRow row;
			string[] fields;
			if (gridRow.Tag is DelimitedRow loaded) {
				row = loaded;
				// Columns past the row's own part count were blank padding; they only become
				// parts once something is typed into them.
				var used = cells.Length;
				while (used > loaded.Fields.Length && cells[used - 1].Length == 0) used--;
				fields = row.IsMarker ? [cells[0]] : cells.Take(used).ToArray();
			} else {
				var isMarker = _format.IsMarkerText(cells[0]) && cells.Skip(1).All(c => c.Length == 0);
				fields = isMarker ? [cells[0]] : cells;
				row = new DelimitedRow(null, fields, isMarker);
			}
			result.Add((gridRow, row, fields, _format.JoinRow(row, fields)));
		}
		return result;
	}

	private void RefreshChecks(bool force) {
		if (_loading && !force) return;
		Func<string, bool>? known = null;
		if (_knownNames != null) known = _knownNames.Contains;
		var elements = CurrentElements();
		_loading = true;
		try {
			foreach (var (gridRow, row, fields, _) in elements)
				gridRow.Cells[ProblemColumnName].Value = _format.Validate(row, fields, known) ?? "";
		} finally {
			_loading = false;
		}

		var texts = elements.Select(e => e.Text).ToList();
		_listProblems.Text = string.Join("   ", _format.ValidateList(texts));
		_preview.Text = _format.Join(_head, texts, _emptyText);
	}

	private void MoveRow(int delta) {
		var cell = _grid.CurrentCell;
		if (cell == null) return;
		var from = cell.RowIndex;
		var to = from + delta;
		var last = _grid.Rows.Count - (_grid.AllowUserToAddRows ? 2 : 1);
		if (from > last || to < 0 || to > last) return;
		_grid.EndEdit();
		var row = _grid.Rows[from];
		_grid.Rows.RemoveAt(from);
		_grid.Rows.Insert(to, row);
		_grid.CurrentCell = _grid.Rows[to].Cells[cell.ColumnIndex];
		RefreshChecks(false);
	}

	private void RemoveSelected() {
		var cell = _grid.CurrentCell;
		if (cell == null || _grid.Rows[cell.RowIndex].IsNewRow) return;
		_grid.EndEdit();
		_grid.Rows.RemoveAt(cell.RowIndex);
	}

	/// <summary>Offers known storable names while a name cell is being typed into.</summary>
	private void OnEditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e) {
		if (e.Control is not TextBox box) return;
		var column = _grid.CurrentCell?.ColumnIndex ?? -1;
		var isName = _nameCompletion != null && column >= 0 && column < _format.Fields.Count
					 && _format.Fields[column].Kind == DelimitedFieldKind.StorableName;
		if (isName) {
			box.AutoCompleteCustomSource = _nameCompletion;
			box.AutoCompleteSource = AutoCompleteSource.CustomSource;
			box.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
		} else {
			// The editing TextBox is reused across columns, so it has to be switched back off.
			box.AutoCompleteMode = AutoCompleteMode.None;
		}
	}
}
