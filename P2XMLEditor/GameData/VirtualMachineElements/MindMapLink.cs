using System;
using System.Collections.Generic;
using System.Xml.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.Helper;
using P2XMLEditor.Parsing.RawData;
using static P2XMLEditor.Helper.XmlParsingHelper;

namespace P2XMLEditor.GameData.VirtualMachineElements;

public class MindMapLink(ulong id) : VmElement(id), IFiller<RawMindMapLinkData>, IVmCreator<MindMapLink> {
	public MindMap Parent { get; set; }
	public MindMapNode Source { get; set; }
	public MindMapNode Destination { get; set; }
	public string? Name { get; set; } // Alpha-only, verbatim (null when absent)


	
	public void FillFromRawData(RawMindMapLinkData data, VirtualMachine vm) {
		Parent = vm.GetElement<MindMap>(data.ParentId);
		Source = vm.GetElement<MindMapNode>(data.SourceId);
		Destination = vm.GetElement<MindMapNode>(data.DestinationId);
		Name = data.Name;
	}

	public static MindMapLink New(VirtualMachine vm, ulong id, VmElement parent) {
		var node = new MindMapLink(id) {
			Parent = parent as MindMap ?? throw new ArgumentException("MindMapLink parent must be MindMap")
		};
		node.Parent.Links.Add(node);
		return node;
	}

	public override void OnDestroy(VirtualMachine vm) {
		Parent.Links.Remove(this);
		Source.OutputLinks.Remove(this);
		Destination.InputLinks.Remove(this);
	}
}
