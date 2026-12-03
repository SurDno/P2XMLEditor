using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Helper;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.Helper;
using P2XMLEditor.WindowsFormsExtensions;

namespace P2XMLEditor.Forms.MainForm.Graphs;

/// <summary>
/// Draws one graph and lets it be rearranged and rewired.
///
/// The old viewer drew every node as a circle of one size and every link as a straight line
/// between two centres, which loses the two things a link actually says: which way out of the
/// source it is taken, and which way into the destination it arrives. Both are positions in a
/// list — see <see cref="GraphTopology"/> — so here every node draws one row per exit and one
/// per entry, and a link is a curve between the two rows it names. A branch with four
/// conditions is then five distinct places a link can start from, and which one it starts from
/// is visible without opening anything.
///
/// Dragging from an exit row to a node draws a new link, and dragging into empty space draws one
/// that leaves the graph instead — a fifth of all links return rather than going somewhere. The
/// third kind has no source to drag from, since it starts at an event and not at a port, so a
/// node's menu offers it.
/// </summary>
public sealed class GraphCanvas : UserControl {
	private const float MinZoom = 0.2f;
	private const float MaxZoom = 3f;
	private const int NodeWidth = 210;
	private const int HeaderHeight = 26;
	private const int PortHeight = 18;
	private const int PortPadding = 4;

	private readonly VirtualMachine _vm;
	private readonly DoubleBufferedPanel _surface;

	private readonly Dictionary<ulong, PointF> _positions = [];
	private readonly Dictionary<ulong, RectangleF> _bounds = [];
	// node id -> number of editor comments on it, recomputed per displayed graph so DrawNode never
	// touches the live reference index (which a graph edit would force to rebuild mid-repaint).
	private Dictionary<ulong, int> _commentCounts = [];

	private VmElement _container = null!;
	private float _zoom = 1f;
	private PointF _origin = new(60, 60);

	private VmElement? _selectedNode;
	private GraphLink? _selectedLink;

	private bool _panning;
	private Point _lastMouse;

	private VmElement? _dragNode;
	private PointF _dragOffset;
	private PointF _dragStart;

	// Stored layout: the designers' own positions (GraphPosition), shifted by _storedOffset so
	// their bounding box starts at the origin. _storedActive says the displayed container is
	// currently laid out that way, which is when a drag is written back.
	private bool _useStoredLayout = true;
	private bool _storedActive;
	private PointF _storedOffset;

	// A link being drawn: the node it leaves and the exit it leaves by.
	private VmElement? _linkFrom;
	private int _linkFromExit;
	private Point _linkFromAt;
	private Point _linkTo;

	public event EventHandler? SelectionChanged;
	public event EventHandler<VmElement>? NodeActivated;
	public event EventHandler<GraphLink>? LinkActivated;
	public event EventHandler? GraphChanged;

	public GraphCanvas(VirtualMachine vm) {
		_vm = vm;

		_surface = new DoubleBufferedPanel { Dock = DockStyle.Fill, BackColor = Color.White };
		_surface.Paint += (_, e) => Draw(e.Graphics);
		_surface.MouseDown += OnMouseDown;
		_surface.MouseMove += OnMouseMove;
		_surface.MouseUp += OnMouseUp;
		_surface.MouseWheel += OnMouseWheel;
		_surface.MouseDoubleClick += OnDoubleClick;
		_surface.MouseEnter += (_, _) => _surface.Focus();

		Controls.Add(_surface);
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
		if (keyData == Keys.Delete) {
			if (_selectedNode != null) {
				DeleteNode(_selectedNode);
				return true;
			} else if (_selectedLink != null) {
				DeleteLink(_selectedLink);
				return true;
			}
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}

	public VmElement? SelectedNode => _selectedNode;
	public GraphLink? SelectedLink => _selectedLink;
	public VmElement Container => _container;

	/// <summary>Selects a node or a link on the displayed container, as a click would.</summary>
	public void SelectElement(VmElement? node, GraphLink? link) => Select(node, link);

	/// <summary>Shows a graph or a talking, replacing whatever was on screen.</summary>
	public void Display(VmElement container) {
		_container = container;
		_selectedNode = null;
		_selectedLink = null;
		_commentCounts = _vm.GetElementsByType<UserComment>()
			.Where(c => c.Parent != null)
			.GroupBy(c => c.Parent!.Id)
			.ToDictionary(g => g.Key, g => g.Count());
		Relayout();
		SelectionChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>Whether to place nodes at their stored GraphPosition when the container has any.</summary>
	public bool UseStoredLayout {
		get => _useStoredLayout;
		set {
			if (_useStoredLayout == value) return;
			_useStoredLayout = value;
			if (_container is not null) Relayout();
		}
	}

	/// <summary>Whether any node of the displayed container has a stored position.</summary>
	public bool HasStoredLayout =>
		_container is not null && GraphTopology.NodesOf(_container).Any(n => StoredPosition(n) != null);

	/// <summary>The node's stored position, or null when it has none or was never placed ({0,0}).</summary>
	private static (int X, int Y)? StoredPosition(VmElement node) {
		var position = node switch {
			State state => state.GraphPosition,
			Branch branch => branch.GraphPosition,
			Graph graph => graph.GraphPosition,
			Speech speech => speech.GraphPosition,
			Talking talking => talking.GraphPosition,
			_ => null
		};
		return position is { X: 0, Y: 0 } ? null : position;
	}

	private static void SetStoredPosition(VmElement node, (int X, int Y) position) {
		switch (node) {
			case State state: state.GraphPosition = position; break;
			case Branch branch: branch.GraphPosition = position; break;
			case Graph graph: graph.GraphPosition = position; break;
			case Speech speech: speech.GraphPosition = position; break;
			case Talking talking: talking.GraphPosition = position; break;
		}
	}

	/// <summary>
	/// Places nodes where the designers put them, shifted so the bounding box starts at the
	/// origin. Nodes never placed go in a column to the right of the placed ones. False when no
	/// node has a stored position, and the caller lays everything out itself.
	/// </summary>
	private bool LayoutFromStored(IReadOnlyList<VmElement> nodes) {
		var stored = nodes.Select(n => (Node: n, Position: StoredPosition(n)))
			.Where(p => p.Position != null)
			.Select(p => (p.Node, Position: p.Position!.Value))
			.ToList();
		if (stored.Count == 0) return false;

		var minX = stored.Min(p => p.Position.X);
		var minY = stored.Min(p => p.Position.Y);
		_storedOffset = new PointF(-minX, -minY);

		var right = float.MinValue;
		foreach (var (node, position) in stored) {
			var at = new PointF(position.X + _storedOffset.X, position.Y + _storedOffset.Y);
			_positions[node.Id] = at;
			right = Math.Max(right, at.X + NodeWidth);
		}

		var y = 0f;
		foreach (var node in nodes) {
			if (StoredPosition(node) != null) continue;
			_positions[node.Id] = new PointF(right + ColumnGap, y);
			y += NodeHeight(node) + RowGap;
		}
		return true;
	}

	public void Redraw(bool relayout = false) {
		if (relayout) Relayout();
		else _surface.Invalidate();
	}

	// ---------------------------------------------------------------- layout

	private const float ColumnGap = 130f;

	/// <summary>
	/// A column with a branch in it is followed by a wider gap. Every arrow leaving a branch now
	/// carries the condition it is taken on, and several of those written across the same short
	/// run of page is the one thing that makes a graph unreadable.
	/// </summary>
	private const float BranchColumnGap = 320f;

	private const float RowGap = 34f;

	/// <summary>
	/// Lays the graph out left to right: one column per step of the flow, and everything that
	/// can happen at the same step stacked down that column. Consequence reads along the page
	/// and a branch's outcomes fan out beside each other, which is the shape a branch has —
	/// three conditions are three things that might happen next, not three steps.
	///
	/// SugiyamaLayout gives layer and order as coordinates (Order on X, -Layer on Y); asking it
	/// for unit spacing and reading them back is how those become a column and a row. The rows
	/// are then packed with each node's real height, because a branch with six conditions is
	/// several times the height of a state and a fixed row pitch either overlaps them or leaves
	/// a field of whitespace between the small ones.
	///
	/// Positions already chosen by hand are kept — the layout is a starting point, not a rule.
	/// </summary>
	private void Relayout() {
		var nodes = GraphTopology.NodesOf(_container);
		_storedActive = _useStoredLayout && LayoutFromStored(nodes);
		if (_storedActive) {
			_surface.Invalidate();
			return;
		}
		var here = nodes.Select(n => n.Id).ToHashSet();

		var layout = new SugiyamaLayout<ulong>();
		foreach (var node in nodes) layout.AddNode(node.Id);

		// Only links between two nodes of this graph shape it. A link can name something else
		// entirely — a placeholder for an id the data never defines, or a node in another graph
		// — and such an end has no position here to lay out against.
		foreach (var link in GraphTopology.LinksOf(_container)) {
			var from = link.Source?.Element;
			var to = link.Destination?.Element;
			if (from != null && to != null && here.Contains(from.Id) && here.Contains(to.Id))
				layout.AddEdge(from.Id, to.Id);
		}

		var placed = layout.Layout(1f, 1f);
		var byId = nodes.ToDictionary(n => n.Id);

		// layer -> the nodes in it, in the order the crossing pass settled on
		var columns = new SortedDictionary<int, List<(int Order, VmElement Node)>>();
		foreach (var (id, position) in placed) {
			if (!byId.TryGetValue(id, out var node)) continue;
			var column = (int)Math.Round(-position.y);
			if (!columns.TryGetValue(column, out var list)) columns[column] = list = [];
			list.Add(((int)Math.Round(position.x), node));
		}

		// Columns are filled left to right so each one can be ordered by where its predecessors
		// ended up: a node reached from the first exit of a node sits above one reached from the
		// second. Barycentres alone do not give that — they minimise crossings and are free to
		// put the second connection's node above the first's, which reads as the branch running
		// backwards.
		var rowOf = new Dictionary<ulong, int>();
		var columnOf = new Dictionary<ulong, int>();
		foreach (var (column, members) in columns) {
			members.Sort((a, b) => Compare(SortKey(a.Node, rowOf), SortKey(b.Node, rowOf)));
			for (var row = 0; row < members.Count; row++) {
				rowOf[members[row].Node.Id] = row;
				columnOf[members[row].Node.Id] = column;
			}
		}

		var x = 0f;
		var xOf = new Dictionary<int, float>();
		foreach (var (column, members) in columns) {
			xOf[column] = x;
			x += NodeWidth + (members.Any(m => m.Node is Branch) ? BranchColumnGap : ColumnGap);
		}

		// Rows are assigned right to left so a node can sit level with the middle of what it
		// leads to. Packing every column downwards from the top instead puts a branch beside its
		// first outcome with the other nineteen trailing off the bottom of the screen, which
		// reads as a list that happens to start next to the branch rather than as a fan.
		var tops = new Dictionary<ulong, float>();
		foreach (var (_, members) in columns.Reverse())
			PlaceColumn(members.Select(m => m.Node).ToList(), columnOf, tops);

		foreach (var (column, members) in columns)
			foreach (var (_, node) in members)
				_positions[node.Id] = new PointF(xOf[column], tops[node.Id]);

		// A node the layout could not place — one with no links at all — still needs somewhere.
		var free = 0;
		foreach (var node in nodes)
			if (!_positions.ContainsKey(node.Id))
				_positions[node.Id] = new PointF(-(NodeWidth + ColumnGap), free++ * 140f);

		_surface.Invalidate();
	}

	/// <summary>
	/// Chooses the y of every node in one column, given where the columns to its right ended up.
	///
	/// Each node would like to sit level with the middle of what it leads to. They cannot all
	/// have that: the column has to keep its settled order and no two nodes may touch. Granting
	/// the wish where it fits and pushing everything else down — the obvious way — pins a branch
	/// under whatever happens to be above it, which is exactly the case that reads badly: the
	/// branch level with its first outcome and the other nineteen trailing off the bottom.
	///
	/// So it is stated properly instead. Subtracting each node's packed offset turns "in this
	/// order, none touching" into "non-decreasing", and the closest non-decreasing fit to a set
	/// of wishes is isotonic regression — pool adjacent violators solves it exactly in one pass,
	/// merging any two that come out in the wrong order and giving both their weighted mean.
	/// Nodes that lead nowhere ask only weakly for the packed position, so they drift along with
	/// the ones that have somewhere to be rather than holding them in place.
	///
	/// Over the two corpora this puts 85% of branches dead level with the middle of their
	/// outcomes, against 72% for pushing down alone, and no graph ends up more than 1.7x the
	/// height of the packed layout.
	/// </summary>
	private void PlaceColumn(IReadOnlyList<VmElement> members, Dictionary<ulong, int> columnOf,
		Dictionary<ulong, float> tops) {
		var offset = new float[members.Count];
		var wanted = new float[members.Count];
		var weight = new float[members.Count];

		var packed = 0f;
		for (var i = 0; i < members.Count; i++) {
			var height = NodeHeight(members[i]);
			offset[i] = packed;
			packed += height + RowGap;

			if (SuccessorCentre(members[i], columnOf, tops) is { } centre) {
				wanted[i] = centre - height / 2f;
				weight[i] = 1f;
			} else {
				wanted[i] = offset[i];
				weight[i] = 0.02f;
			}
		}

		// One block per node to begin with, merged with its neighbour whenever the two would
		// have to swap to be granted; a merged block is one position several nodes share.
		var blockWeight = new float[members.Count];
		var blockValue = new float[members.Count];
		var blockSize = new int[members.Count];
		var blocks = 0;

		for (var i = 0; i < members.Count; i++) {
			blockWeight[blocks] = weight[i];
			blockValue[blocks] = weight[i] * (wanted[i] - offset[i]);
			blockSize[blocks] = 1;
			blocks++;

			while (blocks > 1 && blockValue[blocks - 2] / blockWeight[blocks - 2]
					> blockValue[blocks - 1] / blockWeight[blocks - 1]) {
				blockWeight[blocks - 2] += blockWeight[blocks - 1];
				blockValue[blocks - 2] += blockValue[blocks - 1];
				blockSize[blocks - 2] += blockSize[blocks - 1];
				blocks--;
			}
		}

		var row = 0;
		for (var block = 0; block < blocks; block++) {
			var value = blockValue[block] / blockWeight[block];
			for (var k = 0; k < blockSize[block]; k++, row++)
				tops[members[row].Id] = value + offset[row];
		}
	}

	/// <summary>
	/// The middle of everything <paramref name="node"/> leads to in a later column, or null when
	/// it leads nowhere onward. Only later columns count: a link back to something on the same
	/// step or behind it would drag the node towards where it came from.
	/// </summary>
	private float? SuccessorCentre(VmElement node, Dictionary<ulong, int> columnOf, Dictionary<ulong, float> tops) {
		if (!columnOf.TryGetValue(node.Id, out var column)) return null;

		var sum = 0f;
		var count = 0;
		foreach (var link in GraphTopology.LinksOf(_container)) {
			if (link.Source?.Element != node) continue;
			if (link.Destination?.Element is not { } to) continue;
			if (!columnOf.TryGetValue(to.Id, out var theirs) || theirs <= column) continue;
			if (!tops.TryGetValue(to.Id, out var top)) continue;
			sum += top + NodeHeight(to) / 2f;
			count++;
		}

		return count == 0 ? null : sum / count;
	}

	/// <summary>
	/// Where a node belongs in its column: under the highest-placed node that reaches it, and
	/// within that, in the order of the exits it is reached by. The initial node leads the first
	/// column because that is where the graph starts.
	/// </summary>
	private (int Row, int Exit, ulong Id) SortKey(VmElement node, Dictionary<ulong, int> rowOf) {
		var best = (Row: int.MaxValue, Exit: int.MaxValue);

		foreach (var link in GraphTopology.LinksOf(_container)) {
			if (link.Destination?.Element != node) continue;
			if (link.Source?.Element is not { } source || !rowOf.TryGetValue(source.Id, out var row)) continue;

			var exits = GraphTopology.ExitsOf(source);
			var exit = 0;
			for (var i = 0; i < exits.Count; i++)
				if (exits[i].Index == link.SourceExitPointIndex) { exit = i; break; }

			if (row < best.Row || (row == best.Row && exit < best.Exit)) best = (row, exit);
		}

		if (best.Row == int.MaxValue && GraphTopology.IsInitial(node)) return (-1, 0, node.Id);
		return (best.Row, best.Exit, node.Id);
	}

	private static int Compare((int Row, int Exit, ulong Id) a, (int Row, int Exit, ulong Id) b) {
		if (a.Row != b.Row) return a.Row.CompareTo(b.Row);
		if (a.Exit != b.Exit) return a.Exit.CompareTo(b.Exit);
		return a.Id.CompareTo(b.Id);
	}

	public void FitView() {
		var nodes = GraphTopology.NodesOf(_container);
		if (nodes.Count == 0) return;

		var minX = nodes.Min(n => Position(n).X);
		var maxX = nodes.Max(n => Position(n).X + NodeWidth);
		var minY = nodes.Min(n => Position(n).Y);
		var maxY = nodes.Max(n => Position(n).Y + NodeHeight(n));

		var scaleX = (_surface.Width - 80f) / Math.Max(1f, maxX - minX);
		var scaleY = (_surface.Height - 80f) / Math.Max(1f, maxY - minY);
		_zoom = Math.Clamp(Math.Min(scaleX, scaleY), MinZoom, MaxZoom);
		_origin = new PointF(40 - minX * _zoom, 40 - minY * _zoom);
		_surface.Invalidate();
	}

	private PointF Position(VmElement node) =>
		_positions.TryGetValue(node.Id, out var position) ? position : PointF.Empty;

	private static int NodeHeight(VmElement node) =>
		HeaderHeight + PortPadding * 2 +
		PortHeight * Math.Max(1, GraphTopology.EntriesOf(node).Count + PortsOf(node).Count);

	/// <summary>The exit index of the port that has no exit behind it yet.</summary>
	private const int DraftExit = int.MinValue;

	/// <summary>
	/// The rows down the right of a node: its exits, and on a branch one more — an empty port
	/// sitting just above "otherwise" that no condition exists for.
	///
	/// A branch's exits are its conditions, so a graph could only ever be wired to conditions
	/// somebody had already written somewhere else; there was no gesture for "and here is
	/// another thing that might happen". Dragging from this port writes the condition and the
	/// link together, in that order, which is the order they are thought of in.
	/// </summary>
	private static IReadOnlyList<GraphTopology.Exit> PortsOf(VmElement? node) {
		var exits = GraphTopology.ExitsOf(node);
		if (node is not Branch) return exits;

		var ports = exits.ToList();
		// Before the otherwise exit, because that is where its condition would be appended.
		ports.Insert(Math.Max(0, ports.Count - 1), new GraphTopology.Exit(DraftExit, "new condition…"));
		return ports;
	}

	private PointF ToScreen(PointF world) =>
		new(world.X * _zoom + _origin.X, world.Y * _zoom + _origin.Y);

	private PointF ToWorld(Point screen) =>
		new((screen.X - _origin.X) / _zoom, (screen.Y - _origin.Y) / _zoom);

	// ---------------------------------------------------------------- drawing

	private void Draw(Graphics g) {
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.Clear(Color.White);

		_bounds.Clear();
		foreach (var node in GraphTopology.NodesOf(_container)) {
			var position = ToScreen(Position(node));
			_bounds[node.Id] = new RectangleF(position.X, position.Y, NodeWidth * _zoom, NodeHeight(node) * _zoom);
		}

		foreach (var link in GraphTopology.LinksOf(_container)) DrawLink(g, link);
		foreach (var node in GraphTopology.NodesOf(_container)) DrawNode(g, node);

		if (_linkFrom != null) {
			using var pen = new Pen(Color.SteelBlue, 2f) { DashStyle = DashStyle.Dash };
			var from = ExitPoint(_linkFrom, _linkFromExit);
			g.DrawLine(pen, from, _linkTo);
		}
	}

	private void DrawNode(Graphics g, VmElement node) {
		if (!_bounds.TryGetValue(node.Id, out var bounds)) return;

		using var header = new Font(FontFamily.GenericSansSerif, Math.Max(5f, 9f * _zoom), FontStyle.Bold);
		using var body = new Font(FontFamily.GenericSansSerif, Math.Max(4f, 7.5f * _zoom));

		var selected = ReferenceEquals(node, _selectedNode);
		using var fill = new SolidBrush(selected ? Color.FromArgb(225, 240, 255) : Color.FromArgb(250, 250, 250));
		using var border = new Pen(selected ? Color.SteelBlue : Color.FromArgb(120, 120, 120),
			Math.Max(1f, (selected ? 2f : 1f) * _zoom));

		g.FillRectangle(fill, bounds);
		g.DrawRectangle(border, bounds.X, bounds.Y, bounds.Width, bounds.Height);

		var headerRect = new RectangleF(bounds.X, bounds.Y, bounds.Width, HeaderHeight * _zoom);
		using var headerFill = new SolidBrush(HeaderColour(node));
		g.FillRectangle(headerFill, headerRect);
		g.DrawString(Truncate(GraphTopology.NameOf(node), 26), header, Brushes.Black,
			headerRect.X + 4 * _zoom, headerRect.Y + 4 * _zoom);

		var comments = _commentCounts.GetValueOrDefault(node.Id);
		if (comments > 0) {
			var d = 15 * _zoom;
			var bx = headerRect.Right - d - 3 * _zoom;
			var by = headerRect.Y + (HeaderHeight * _zoom - d) / 2;
			using var bubble = new SolidBrush(Color.FromArgb(255, 193, 59));
			g.FillEllipse(bubble, bx, by, d, d);
			g.DrawEllipse(Pens.DarkGoldenrod, bx, by, d, d);
			var label = comments > 9 ? "9+" : comments.ToString();
			var lsz = g.MeasureString(label, body);
			g.DrawString(label, body, Brushes.Black, bx + (d - lsz.Width) / 2, by + (d - lsz.Height) / 2);
		}

		if (GraphTopology.IsInitial(node)) {
			using var initial = new Pen(Color.SeaGreen, Math.Max(1f, 3f * _zoom));
			g.DrawLine(initial, bounds.X, bounds.Y, bounds.X, bounds.Bottom);
		}

		var y = bounds.Y + (HeaderHeight + PortPadding) * _zoom;
		foreach (var entry in GraphTopology.EntriesOf(node)) {
			g.FillEllipse(Brushes.SeaGreen, bounds.X - 4 * _zoom, y + 5 * _zoom, 8 * _zoom, 8 * _zoom);
			g.DrawString(Truncate(entry.Label, 30), body, Brushes.DimGray, bounds.X + 8 * _zoom, y);
			y += PortHeight * _zoom;
		}

		foreach (var exit in PortsOf(node)) {
			var draft = exit.Index == DraftExit;
			var text = Truncate(exit.PortLabel, 30);
			var size = g.MeasureString(text, body);
			g.DrawString(text, body, draft ? Brushes.DarkGray : Brushes.SaddleBrown,
				bounds.Right - 10 * _zoom - size.Width, y);

			// Hollow, because there is nothing behind it until something is dragged out of it.
			var dot = new RectangleF(bounds.Right - 4 * _zoom, y + 5 * _zoom, 8 * _zoom, 8 * _zoom);
			if (draft) {
				using var outline = new Pen(Color.DarkGray, Math.Max(1f, 1.2f * _zoom));
				g.FillEllipse(Brushes.White, dot);
				g.DrawEllipse(outline, dot);
			} else {
				g.FillEllipse(Brushes.SaddleBrown, dot);
			}
			y += PortHeight * _zoom;
		}
	}

	private static Color HeaderColour(VmElement node) => node switch {
		Branch => Color.FromArgb(255, 233, 200),
		Graph => Color.FromArgb(214, 232, 255),
		Talking => Color.FromArgb(226, 214, 255),
		Speech => Color.FromArgb(226, 245, 226),
		_ => Color.FromArgb(235, 235, 235)
	};

	private void DrawLink(Graphics g, GraphLink link) {
		var to = link.Destination?.Element;
		if (to != null && !_bounds.ContainsKey(to.Id)) return;

		var selected = ReferenceEquals(link, _selectedLink);
		var colour = !link.Enabled ? Color.LightGray : selected ? Color.SteelBlue : Color.FromArgb(120, 120, 130);
		using var pen = new Pen(colour, Math.Max(1f, (selected ? 2.4f : 1.4f) * _zoom)) {
			CustomEndCap = new AdjustableArrowCap(4f, 4f)
		};
		if (!link.Enabled) pen.DashStyle = DashStyle.Dash;

		if (Geometry(link) is not { } geometry) return;
		var (start, end, isStub) = geometry;

		// A link with no destination returns rather than moving on — a fifth of them do — and
		// how it returns is DestEntryPointIndex read as a LinkExit. Drawn as a stub carrying that
		// word, because an exit that returns to the previous state and one that leaves the
		// subgraph go to entirely different places.
		if (isStub) {
			g.DrawLine(pen, start, end);
			g.DrawEllipse(pen, end.X, end.Y - 5 * _zoom, 10 * _zoom, 10 * _zoom);

			if (_zoom >= 0.45f) {
				using var font = new Font(FontFamily.GenericSansSerif, Math.Max(4f, 7.5f * _zoom));
				using var brush = new SolidBrush(colour);
				g.DrawString(ReturnLabel(link), font, brush, end.X + 14 * _zoom, end.Y - 4 * _zoom);
			}
			return;
		}

		var bend = Math.Max(30f, Math.Abs(end.X - start.X) * 0.4f) * _zoom;
		g.DrawBezier(pen, start, new PointF(start.X + bend, start.Y), new PointF(end.X - bend, end.Y), end);

		var label = LabelOf(link);
		if (label.Length == 0 || _zoom < 0.45f) return;

		using var font1 = new Font(FontFamily.GenericSansSerif, Math.Max(4f, 7.5f * _zoom));
		// Under the line rather than across it: the label sat on top of the curve it belongs to
		// and had to paint over it to stay readable, which broke the arrow it was labelling.
		var middle = new PointF((start.X + end.X) / 2, (start.Y + end.Y) / 2 + 3 * _zoom);
		var size = g.MeasureString(label, font1);
		g.FillRectangle(Brushes.White, middle.X - size.Width / 2, middle.Y, size.Width, size.Height);
		g.DrawString(label, font1, new SolidBrush(colour), middle.X - size.Width / 2, middle.Y);
	}

	private static string ReturnLabel(GraphLink link) => GraphTopology.ExitTypeOf(link) switch {
		GraphTopology.LinkExit.OuterGraph => "↰ out of subgraph",
		GraphTopology.LinkExit.OuterEventExecution => "↰ out of event",
		GraphTopology.LinkExit.PreviousState => "↩ previous state",
		_ => $"↩ ?{link.DestEntryPointIndex}"
	};

	/// <summary>
	/// What to write beside a link. A link leaving a branch is taken on a condition, so that is
	/// what it says — "AfterEntry", which is what the editor of the day named nearly all of
	/// them, tells the reader nothing at all. Everything else is named by its event, or by its
	/// own name when it has no event.
	/// </summary>
	private static string LabelOf(GraphLink link) {
		if (GraphTopology.ConditionLabelFor(link) is { } condition) return Truncate(condition, 34);
		if (link.Event != null) return Truncate(link.Event.Name, 28);
		return string.IsNullOrWhiteSpace(link.Name) ? "" : Truncate(link.Name, 28);
	}

	private static string Truncate(string text, int limit) =>
		text.Length <= limit ? text : text[..(limit - 1)] + "…";

	// ---------------------------------------------------------------- ports

	private PointF EntryPoint(VmElement node, int index) {
		var bounds = _bounds[node.Id];
		var entries = GraphTopology.EntriesOf(node);
		var row = entries.ToList().FindIndex(e => e.Index == index);
		if (row < 0) row = 0;
		return new PointF(bounds.X, bounds.Y + (HeaderHeight + PortPadding + PortHeight * row + PortHeight / 2f) * _zoom);
	}

	private PointF ExitPoint(VmElement node, int index) {
		var bounds = _bounds[node.Id];
		var entries = GraphTopology.EntriesOf(node).Count;
		var exits = PortsOf(node);
		var row = exits.ToList().FindIndex(e => e.Index == index);
		if (row < 0) row = 0;
		return new PointF(bounds.Right,
			bounds.Y + (HeaderHeight + PortPadding + PortHeight * (entries + row) + PortHeight / 2f) * _zoom);
	}

	/// <summary>The exit whose row is under the point, when the point is on a node's right edge.</summary>
	private int? ExitAt(VmElement node, Point screen) {
		var bounds = _bounds[node.Id];
		if (screen.X < bounds.Right - 14 * _zoom) return null;

		var entries = GraphTopology.EntriesOf(node).Count;
		var offset = (screen.Y - bounds.Y) / _zoom - HeaderHeight - PortPadding;
		var row = (int)(offset / PortHeight) - entries;
		var exits = PortsOf(node);
		return row >= 0 && row < exits.Count ? exits[row].Index : null;
	}

	private VmElement? NodeAt(Point screen) =>
		GraphTopology.NodesOf(_container)
			.LastOrDefault(n => _bounds.TryGetValue(n.Id, out var b) && b.Contains(screen));

	/// <summary>
	/// Where a link is drawn, or null when neither end is on screen. One method so hit-testing
	/// and drawing cannot drift apart — they did, and the links that return instead of going
	/// somewhere were drawn but could not be clicked, which left 8436 of them uneditable.
	/// </summary>
	private (PointF Start, PointF End, bool IsStub)? Geometry(GraphLink link) {
		var to = link.Destination?.Element;
		if (to != null && !_bounds.ContainsKey(to.Id)) return null;

		var hasSource = link.Source?.Element is { } source && _bounds.ContainsKey(source.Id);
		if (!hasSource && to == null) return null;

		var start = hasSource
			? ExitPoint(link.Source!.Value.Element, link.SourceExitPointIndex)
			// A link with no source is subscribed to an event and enters from outside the graph.
			: new PointF(_bounds[to!.Id].X - 70 * _zoom, EntryPoint(to, link.DestEntryPointIndex).Y);

		return to == null
			? (start, new PointF(start.X + 46 * _zoom, start.Y), true)
			: (start, EntryPoint(to, link.DestEntryPointIndex), false);
	}

	/// <summary>The link whose line passes near the point. Sampled, because a bezier has no cheap hit test.</summary>
	private GraphLink? LinkAt(Point screen) {
		foreach (var link in GraphTopology.LinksOf(_container)) {
			if (Geometry(link) is not { } geometry) continue;
			var (start, end, isStub) = geometry;

			if (isStub) {
				// The stub is a short horizontal run plus its stop marker; the marker is the part
				// most likely to be aimed at, so the reach extends past the line's end.
				if (screen.Y > start.Y - 8 && screen.Y < start.Y + 8 &&
					screen.X > start.X - 4 && screen.X < end.X + 14 * _zoom)
					return link;
				continue;
			}

			var bend = Math.Max(30f, Math.Abs(end.X - start.X) * 0.4f) * _zoom;
			for (var t = 0f; t <= 1f; t += 0.02f) {
				var point = Bezier(start, new PointF(start.X + bend, start.Y), new PointF(end.X - bend, end.Y), end, t);
				if (Math.Abs(point.X - screen.X) < 6 && Math.Abs(point.Y - screen.Y) < 6) return link;
			}
		}
		return null;
	}

	private static PointF Bezier(PointF a, PointF b, PointF c, PointF d, float t) {
		var u = 1 - t;
		return new PointF(
			u * u * u * a.X + 3 * u * u * t * b.X + 3 * u * t * t * c.X + t * t * t * d.X,
			u * u * u * a.Y + 3 * u * u * t * b.Y + 3 * u * t * t * c.Y + t * t * t * d.Y);
	}

	// ---------------------------------------------------------------- input

	private void OnMouseDown(object? sender, MouseEventArgs e) {
		_lastMouse = e.Location;
		_surface.Focus();

		if (e.Button == MouseButtons.Middle) {
			_panning = true;
			_surface.Cursor = Cursors.SizeAll;
			return;
		}

		var node = NodeAt(e.Location);

		if (e.Button == MouseButtons.Left && node != null) {
			// The right edge of a node is where links come from, so a press there starts one
			// instead of moving the node.
			if (ExitAt(node, e.Location) is { } exit) {
				_linkFrom = node;
				_linkFromExit = exit;
				_linkTo = e.Location;
				return;
			}

			Select(node, null);
			_dragNode = node;
			var world = ToWorld(e.Location);
			var position = Position(node);
			_dragOffset = new PointF(world.X - position.X, world.Y - position.Y);
			_dragStart = position;
			return;
		}

		if (e.Button == MouseButtons.Left) {
			Select(null, LinkAt(e.Location));
			return;
		}

		if (e.Button == MouseButtons.Right) {
			if (node != null) Select(node, null);
			else Select(null, LinkAt(e.Location));
			ShowMenu(e.Location);
		}
	}

	private void OnMouseMove(object? sender, MouseEventArgs e) {
		if (_panning) {
			_origin = new PointF(_origin.X + (e.X - _lastMouse.X), _origin.Y + (e.Y - _lastMouse.Y));
			_lastMouse = e.Location;
			_surface.Invalidate();
			return;
		}

		if (_linkFrom != null) {
			_linkTo = e.Location;
			_surface.Invalidate();
			return;
		}

		if (_dragNode != null) {
			var world = ToWorld(e.Location);
			_positions[_dragNode.Id] = new PointF(world.X - _dragOffset.X, world.Y - _dragOffset.Y);
			_surface.Invalidate();
			return;
		}

		var node = NodeAt(e.Location);
		_surface.Cursor = node != null && ExitAt(node, e.Location) != null ? Cursors.Cross : Cursors.Default;
	}

	private void OnMouseUp(object? sender, MouseEventArgs e) {
		if (_panning) {
			_panning = false;
			_surface.Cursor = Cursors.Default;
		}

		if (_linkFrom != null) {
			var target = NodeAt(e.Location);
			if (target != null && !ReferenceEquals(target, _linkFrom))
				Connect(_linkFrom, _linkFromExit, target);
			// Released over nothing, and far enough from the port to be a drag rather than a
			// mis-aimed click: the link leaves the graph instead of going somewhere.
			else if (target == null && Dragged(e.Location))
				ConnectToNothing(_linkFrom, _linkFromExit);

			_linkFrom = null;
			_surface.Invalidate();
		}

		// In stored layout a move is a change to the data: the node's GraphPosition follows it.
		if (_dragNode != null && _storedActive) {
			var position = Position(_dragNode);
			if (position != _dragStart) {
				SetStoredPosition(_dragNode, ((int)Math.Round(position.X - _storedOffset.X),
					(int)Math.Round(position.Y - _storedOffset.Y)));
				GraphChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		_dragNode = null;
	}

	/// <summary>
	/// Whether the pointer travelled far enough for this to be a drag. Releasing on empty space
	/// creates a link out of the graph, and a click that misses the port by two pixels should not.
	/// </summary>
	private bool Dragged(Point at) =>
		Math.Abs(at.X - _linkFromAt.X) + Math.Abs(at.Y - _linkFromAt.Y) >= 12;

	private void OnMouseWheel(object? sender, MouseEventArgs e) {
		var before = ToWorld(e.Location);
		_zoom = Math.Clamp(_zoom * (e.Delta > 0 ? 1.1f : 1 / 1.1f), MinZoom, MaxZoom);
		var after = ToWorld(e.Location);
		_origin = new PointF(_origin.X + (after.X - before.X) * _zoom, _origin.Y + (after.Y - before.Y) * _zoom);
		_surface.Invalidate();
	}

	private void OnDoubleClick(object? sender, MouseEventArgs e) {
		if (NodeAt(e.Location) is { } node) {
			NodeActivated?.Invoke(this, node);
			return;
		}
		if (LinkAt(e.Location) is { } link) LinkActivated?.Invoke(this, link);
	}

	private void Select(VmElement? node, GraphLink? link) {
		_selectedNode = node;
		_selectedLink = link;
		SelectionChanged?.Invoke(this, EventArgs.Empty);
		_surface.Invalidate();
	}

	// ---------------------------------------------------------------- commands

	/// <summary>
	/// Draws a link from one node's exit to another. The endpoints are set here because the
	/// gesture said them, and the new link is selected so the inspector picks it up — there is
	/// no dialog in the way, which is the point: a link is a thing on the canvas, and editing it
	/// belongs beside the canvas rather than on top of it.
	/// </summary>
	private void Connect(VmElement from, int exit, VmElement to) {
		if (Resolve(from, ref exit)) return;

		// A link needs somewhere to arrive: its DestEntryPointIndex is checked against the
		// destination's entry points every time that node's local context resolves, and a graph
		// is allowed to have none until something links into it.
		GraphTopology.EnsureEntryPoint(to, _vm);

		var link = VmElement.CreateDefault<GraphLink>(_vm, _container);
		link.Source = new(from);
		link.Destination = new(to);
		link.SourceExitPointIndex = exit;
		link.DestEntryPointIndex = GraphTopology.EntriesOf(to).FirstOrDefault().Index;

		Attach(link, from, to);
		Select(null, link);
		GraphChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// A link out of the graph rather than to another node — dragged from an exit into empty
	/// space, which is what "and then it returns" looks like as a gesture.
	///
	/// A fifth of all links are these. How one returns is DestEntryPointIndex read as a LinkExit,
	/// and the right default depends on where the link is: inside a subgraph it leaves the
	/// subgraph (2546 of the Sandbox's 3635 do, against 1086 returning to the previous state),
	/// while at the top level there is no subgraph to leave and 3872 of 3875 return to the
	/// previous state. The inspector can say otherwise afterwards.
	/// </summary>
	private void ConnectToNothing(VmElement from, int exit) {
		if (Resolve(from, ref exit)) return;

		var link = VmElement.CreateDefault<GraphLink>(_vm, _container);
		link.Source = new(from);
		link.Destination = null;
		link.SourceExitPointIndex = exit;
		link.DestEntryPointIndex = (int)(IsSubGraph()
			? GraphTopology.LinkExit.OuterGraph
			: GraphTopology.LinkExit.PreviousState);

		LinksOfContainer()?.Add(link);
		OutputLinksOf(from)?.Add(link);
		Select(null, link);
		GraphChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// A link into a node from an event rather than from another node. It has no source: the FSM
	/// subscribes it while resting anywhere in the graph, and it arrives when the event is raised.
	/// All 6681 of them in the two corpora write -1 as the exit index, and all but two name an
	/// event — which is the one thing this cannot choose, so the inspector asks for it next.
	/// </summary>
	private void ConnectFromEvent(VmElement to) {
		GraphTopology.EnsureEntryPoint(to, _vm);

		var link = VmElement.CreateDefault<GraphLink>(_vm, _container);
		link.Source = null;
		link.Destination = new(to);
		link.SourceExitPointIndex = -1;
		link.DestEntryPointIndex = GraphTopology.EntriesOf(to).FirstOrDefault().Index;

		LinksOfContainer()?.Add(link);
		InputLinksOf(to)?.Add(link);
		Select(null, link);
		GraphChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Turns the empty port into a real exit, writing the condition it will be taken on. True when
	/// the gesture cannot be honoured — the port only exists on a branch.
	/// </summary>
	private bool Resolve(VmElement from, ref int exit) {
		if (exit != DraftExit) return false;
		if (from is not Branch branch) return true;

		exit = branch.BranchConditions?.Count ?? 0;
		GraphTopology.AddCondition(branch, _vm);
		return false;
	}

	/// <summary>Whether this graph sits inside another, which is what makes "out of the subgraph" mean anything.</summary>
	private bool IsSubGraph() => _container is Graph graph && graph.Parent.Element is Graph;

	private void Attach(GraphLink link, VmElement from, VmElement to) {
		LinksOfContainer()?.Add(link);
		OutputLinksOf(from)?.Add(link);
		InputLinksOf(to)?.Add(link);
	}

	private void Detach(GraphLink link, VmElement? from, VmElement? to) {
		LinksOfContainer()?.Remove(link);
		if (from != null) OutputLinksOf(from)?.Remove(link);
		if (to != null) InputLinksOf(to)?.Remove(link);
	}

	private List<GraphLink>? LinksOfContainer() => _container switch {
		Graph graph => graph.EventLinks,
		Talking talking => talking.EventLinks,
		_ => null
	};

	private static List<GraphLink>? InputLinksOf(VmElement node) => node switch {
		IGraphElement element => element.InputLinks,
		Talking talking => talking.InputLinks,
		Speech speech => speech.InputLinks,
		_ => null
	};

	private static List<GraphLink>? OutputLinksOf(VmElement node) => node switch {
		IGraphElement element => element.OutputLinks,
		Speech speech => speech.OutputLinks,
		_ => null
	};

	private void ShowMenu(Point location) {
		var menu = new ContextMenuStrip();

		if (_selectedNode is { } node) {
			if (GraphTopology.IsContainer(node))
				menu.Items.Add("Open", null, (_, _) => NodeActivated?.Invoke(this, node));
			// The one link that cannot be dragged: it starts at an event rather than at a port.
			menu.Items.Add("Add event link into this", null, (_, _) => ConnectFromEvent(node));
			menu.Items.Add("Delete node", null, (_, _) => DeleteNode(node));
			menu.Items.Add(new ToolStripSeparator());
		} else if (_selectedLink is { } link) {
			menu.Items.Add(link.Enabled ? "Disable link" : "Enable link", null, (_, _) => {
				link.Enabled = !link.Enabled;
				GraphChanged?.Invoke(this, EventArgs.Empty);
				_surface.Invalidate();
			});
			menu.Items.Add("Delete link", null, (_, _) => DeleteLink(link));
			menu.Items.Add(new ToolStripSeparator());
		}

		if (_container is Graph container) {
			menu.Items.Add("Add state", null, (_, _) => AddNode(VmElement.CreateDefault<State>(_vm, container), location));
			menu.Items.Add("Add branch", null, (_, _) => AddNode(VmElement.CreateDefault<Branch>(_vm, container), location));
		}
		menu.Items.Add("Fit view", null, (_, _) => FitView());
		menu.Items.Add("Re-layout", null, (_, _) => {
			_positions.Clear();
			Relayout();
		});

		menu.Show(_surface, location);
	}

	private void AddNode(VmElement node, Point location) {
		var world = ToWorld(location);
		_positions[node.Id] = world;
		// In stored layout the node keeps the spot it was dropped at: without a GraphPosition it
		// would move to the column of unplaced nodes on the next relayout.
		if (_storedActive) {
			var stored = ((int)Math.Round(world.X - _storedOffset.X), (int)Math.Round(world.Y - _storedOffset.Y));
			// {0,0} reads as "never placed", so nudge off it.
			if (stored is (0, 0)) stored = (1, 0);
			SetStoredPosition(node, stored);
		}
		switch (_container) {
			case Graph graph: graph.States.Add(new(node)); break;
			case Talking talking: talking.States.Add(new(node)); break;
		}
		Select(node, null);
		GraphChanged?.Invoke(this, EventArgs.Empty);
		_surface.Invalidate();
	}

	private void DeleteNode(VmElement node) {
		var attached = GraphTopology.LinksOf(_container)
			.Where(l => l.Source?.Element == node || l.Destination?.Element == node)
			.ToList();

		var message = $"Delete '{GraphTopology.NameOf(node)}'?";
		if (attached.Count > 0) message += $"\n\n{attached.Count} link(s) touch it and will go too.";

		// Links arriving from a branch take their condition with them, which is a change to a
		// node that is not the one being deleted — so it is said here rather than found later.
		var conditions = attached.Count(l => GraphTopology.ConditionFor(l) != null);
		if (conditions > 0) message += $"\n\n{conditions} branch condition(s) gate those links and go with them.";

		if (MessageBox.Show(this, message, "Delete node", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
			!= DialogResult.Yes)
			return;

		foreach (var link in attached) DeleteLink(link, confirm: false);
		
		var wasInitial = GraphTopology.IsInitial(node);

		switch (_container) {
			case Graph graph: graph.States.RemoveAll(s => s.Element == node); break;
			case Talking talking: talking.States.RemoveAll(s => s.Element == node); break;
		}
		_positions.Remove(node.Id);
		_vm.RemoveElement(node);

		if (wasInitial) {
			var first = GraphTopology.NodesOf(_container).FirstOrDefault();
			if (first != null) GraphTopology.SetInitial(first, true);
		}

		Select(null, null);
		GraphChanged?.Invoke(this, EventArgs.Empty);
		_surface.Invalidate();
	}

	/// <summary>
	/// Deletes a link, and with it the branch condition it was the only link on.
	///
	/// A condition exists to gate an exit; an exit nothing leaves by is evaluated and then
	/// returned from, which is almost never meant and is invisible once the arrow is gone. The
	/// shipped data never has one: all 4713 branch conditions in the two corpora have a link on
	/// them. So the two go together — unless another link still leaves by that same exit, which
	/// no shipped link does either but which the editor can produce, and then the condition is
	/// still gating something and stays.
	/// </summary>
	private void DeleteLink(GraphLink link, bool confirm = true) {
		var branch = link.Source?.Element as Branch;
		var index = link.SourceExitPointIndex;
		var condition = GraphTopology.ConditionFor(link);

		if (confirm) {
			var message = $"Delete link '{link.Name}'?";
			if (condition != null)
				message += "\n\nThe condition it is taken on goes with it, and any link leaving by a later "
						   + "exit moves down a number.";
			if (MessageBox.Show(this, message, "Delete link", MessageBoxButtons.YesNo,
					MessageBoxIcon.Question) != DialogResult.Yes)
				return;
		}

		var destination = link.Destination?.Element;
		Detach(link, link.Source?.Element, destination);
		_vm.RemoveElement(link);

		// The entry point existed because something arrived there; if nothing does any more, and
		// the node is a graph that can do without one, it goes the same way it came.
		GraphTopology.PruneEntryPointIfUnneeded(destination, _vm);

		// After detaching, so this link is not counted as one of the exit's remaining users.
		if (branch != null && condition != null &&
			GraphTopology.LinksFrom(branch).All(l => l.SourceExitPointIndex != index))
			GraphTopology.RemoveConditionAt(branch, index, _vm);

		if (ReferenceEquals(link, _selectedLink)) Select(null, null);
		GraphChanged?.Invoke(this, EventArgs.Empty);
		_surface.Invalidate();
	}
}
