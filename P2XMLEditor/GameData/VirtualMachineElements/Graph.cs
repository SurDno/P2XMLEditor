using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.GameData.VirtualMachineElements.Placeholders;
using P2XMLEditor.Helper;
using P2XMLEditor.Parsing.RawData;
using static P2XMLEditor.Helper.XmlParsingHelper;

#pragma warning disable CS8618

namespace P2XMLEditor.GameData.VirtualMachineElements;

public class Graph(ulong id) : VmElement(id), IFiller<RawGraphData>, IGraphElement {
	public List<VmEither<State, Graph, Branch, Talking>> States { get; set; }
	public List<GraphLink> EventLinks { get; set; }
	public GraphType GraphType { get; set; }
	public List<InputParameter>? InputParams { get; set; }
	public VmEither<ParameterHolder, Graph> Parent { get; set; }
	public VmEither<Graph, Talking, GraphPlaceholder>? SubstituteGraph { get; set; }
	
	public List<EntryPoint> EntryPoints { get; set; }
	public List<GraphLink>? InputLinks { get; set; }
	public List<GraphLink>? OutputLinks { get; set; }
	public ParameterHolder Owner { get; set; }
	public (int X, int Y)? GraphPosition { get; set; }
	public string Name { get; set; }
	public bool IgnoreBlock { get; set; }
	public bool Initial { get; set; }
	// Demo/Alpha-only tags, carried verbatim for round-tripping; null when absent.
	public string? InputParamsInfoText { get; set; }
	public string[]? NotifyUsersInfo { get; set; }
	public string? ParentFolder { get; set; }
	
	// Demo/Alpha-only: Comments.List inner XML, preserved verbatim for roundtrip (null when absent).
	public string? CommentsList { get; set; }

	public void FillFromRawData(RawGraphData data, VirtualMachine vm) {
		CommentsList = data.CommentsList;
		States = data.StateIds?.Select(vm.GetElement<State, Graph, Branch, Talking>).ToList() ?? [];
		EventLinks = data.EventLinkIds?.Select(vm.GetElement<GraphLink>).ToList() ?? [];
		GraphType = data.GraphType.Deserialize<GraphType>();
		EntryPoints = data.EntryPointIds?.Select(vm.GetElement<EntryPoint>).ToList() ?? [];
		IgnoreBlock = data.IgnoreBlock;
		Owner = vm.GetElement<ParameterHolder>(data.OwnerId);
		InputParams = data.InputParamsInfo?.Select(t => new InputParameter(t.Item1, t.Item2, this)).ToList();
		InputLinks = data.InputLinkIds?.Select(vm.GetElement<GraphLink>).ToList() ?? [];
		OutputLinks = data.OutputLinkIds?.Select(vm.GetElement<GraphLink>).ToList() ?? [];
		Initial = data.Initial;
		GraphPosition = data.GraphPosition;
		Name = data.Name;
		Parent = vm.GetElement<ParameterHolder, Graph>(data.ParentId);
		InputParamsInfoText = data.InputParamsInfoText;
		NotifyUsersInfo = data.NotifyUsersInfo;
		ParentFolder = data.ParentFolder;
		if (data.SubstituteGraphId.HasValue)
			SubstituteGraph = vm.GetNullableElement<Graph, Talking, GraphPlaceholder>(data.SubstituteGraphId.Value) ?? 
				new(vm.Register(new GraphPlaceholder(data.SubstituteGraphId.Value)));
	}
	
	/// <summary>
	/// An empty graph, owned by the object or graph it is created under.
	///
	/// No entry point: a graph's own entry points are never read — a link into one goes through
	/// MoveIntoSubGraph, which applies the link's index to the subgraph's initial state — and all
	/// 7989 graph entry points across the two corpora are empty, so creating one here would only
	/// add data for <c>RemoveUnreadGraphEntryPoints</c> to take away again.
	/// </summary>
	public static Graph New(VirtualMachine vm, ulong id, VmElement parent) => new(id) {
		Name = "New graph",
		GraphType = GraphType.EventGraph,
		States = [],
		EventLinks = [],
		EntryPoints = [],
		InputParams = null,
		InputLinks = [],
		OutputLinks = [],
		IgnoreBlock = false,
		Initial = false,
		Parent = new(parent),
		Owner = parent switch {
			ParameterHolder holder => holder,
			Graph graph => graph.Owner,
			_ => null!
		}
	};

	public override void OnDestroy(VirtualMachine vm) {
		foreach (var state in States?.ToList() ?? [])
			vm.RemoveElement(state.Element);
		foreach (var link in InputLinks?.ToList() ?? []) 
			vm.RemoveElement(link);
		foreach (var link in OutputLinks?.ToList() ?? []) 
			vm.RemoveElement(link);
		foreach (var entryPoint in EntryPoints?.ToList() ?? []) 
			vm.RemoveElement(entryPoint);
		foreach (var ev in EventLinks?.ToList() ?? [])
			vm.RemoveElement(ev);
		switch (Parent.Element) {
			case ParameterHolder parameterHolder:
				parameterHolder.EventGraph = null;
				break;
			case Graph graph:
				if (graph.SubstituteGraph.HasValue && graph.SubstituteGraph.Value.Element == this)
					graph.SubstituteGraph = null;
				graph.States.RemoveAll(s => s.Element == this);
				break;
		}
	}
}
