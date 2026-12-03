using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using P2XMLEditor.Core;
using P2XMLEditor.Logging;
using P2XMLEditor.Validation;

namespace P2XMLEditor.Forms.MainForm.Validation;

/// <summary>
/// Modal dialog that runs <see cref="VmValidator"/> on a worker thread, showing the current check
/// and n/total, with a Cancel button. Being modal keeps the user from editing the VM mid-run.
/// After <see cref="Form.ShowDialog()"/> returns OK, <see cref="Issues"/> holds the results;
/// Cancel means the run was cancelled or failed.
/// </summary>
public sealed class ValidationProgressForm : Form {
	private readonly VirtualMachine _vm;
	private readonly Label _label;
	private readonly ProgressBar _bar;
	private readonly Button _cancel;
	private readonly CancellationTokenSource _cts = new();

	public List<ValidationIssue>? Issues { get; private set; }

	public ValidationProgressForm(VirtualMachine vm) {
		_vm = vm;
		Text = "Validating VM";
		StartPosition = FormStartPosition.CenterParent;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowInTaskbar = false;
		ClientSize = new Size(460, 110);

		_label = new Label { Location = new Point(12, 12), Size = new Size(436, 20), AutoEllipsis = true, Text = "Starting..." };
		_bar = new ProgressBar { Location = new Point(12, 38), Size = new Size(436, 22), Minimum = 0 };
		_cancel = new Button { Text = "Cancel", Location = new Point(373, 72), Size = new Size(75, 26) };
		_cancel.Click += (_, _) => RequestCancel();
		Controls.AddRange([_label, _bar, _cancel]);
		CancelButton = _cancel;

		Shown += async (_, _) => await RunAsync();
		FormClosing += (_, e) => {
			// Closing via the title bar while running just requests cancellation; the run closes the form.
			if (!_finished) {
				e.Cancel = true;
				RequestCancel();
			}
		};
	}

	private bool _finished;

	private void RequestCancel() {
		_cancel.Enabled = false;
		_label.Text = "Cancelling after the current check...";
		_cts.Cancel();
	}

	private async Task RunAsync() {
		// Progress<T> captures this (UI) thread's context, so Report callbacks run on the UI thread.
		var progress = new Progress<ValidationProgress>(p => {
			if (_cts.IsCancellationRequested) return;
			_bar.Maximum = Math.Max(1, p.Total);
			_bar.Value = Math.Min(p.Index, _bar.Maximum);
			_label.Text = $"[{p.Index}/{p.Total}] {p.CheckName}";
		});
		var token = _cts.Token;
		var result = DialogResult.Cancel;
		try {
			Issues = await Task.Run(() => VmValidator.RunAll(_vm, progress, token), token);
			result = DialogResult.OK;
		} catch (OperationCanceledException) {
			Logger.Log(LogLevel.Info, "Validation cancelled.");
		} catch (Exception ex) {
			Logger.Log(LogLevel.Error, $"Validation failed: {ex}");
			MessageBox.Show(this, $"Validation failed:\n{ex.Message}", "Validate VM", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
		// Mark finished before setting DialogResult: setting it on a modal form closes it, and
		// FormClosing must not treat that close as a user cancel.
		_finished = true;
		_cts.Dispose();
		DialogResult = result;
	}
}
