using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.Helper;
using P2XMLEditor.Parsing.RawData;
using static P2XMLEditor.Helper.XmlParsingHelper;

#pragma warning disable CS8618

namespace P2XMLEditor.GameData.VirtualMachineElements;

public class EntryPoint(ulong id) : VmElement(id), IFiller<RawEntryPointData> {
	public string Name { get; set; }
	public bool Default { get; set; } = true;
	public ActionLine? ActionLine { get; set; }
	// Any assignment clears ParentWasInferred: a parent set by hand is real data and must be
	// written. FillFromRawData assigns Parent first and re-sets the flag afterwards.
	public VmEither<State, Graph, Branch, Speech, Talking>? Parent {
		get => _parent;
		set {
			_parent = value;
			ParentWasInferred = false;
		}
	}
	private VmEither<State, Graph, Branch, Speech, Talking>? _parent;
	// Demo/alpha only. Resolved when the raw value names an entry point; the raw text is kept
	// either way so an unresolvable value still round-trips.
	public EntryPoint? AssociatedEntryPoint { get; set; }
	public string? AssociatedEntryPointRaw { get; set; }
	// True when the Parent was reconstructed after an alpha load rather than present in the data;
	// the Alpha/Demo writers then omit <Parent> so the output matches the source.
	public bool ParentWasInferred { get; set; }


	public void FillFromRawData(RawEntryPointData data, VirtualMachine vm) {
		Name = data.Name;
		Default = data.Default;
		ActionLine = data.ActionLineId.HasValue ? vm.GetElement<ActionLine>(data.ActionLineId.Value) : null;
		Parent = data.ParentId.HasValue ? (VmEither<State, Graph, Branch, Speech, Talking>?)vm.GetElement<State, Graph, Branch, Speech, Talking>(data.ParentId.Value) : null;
		ParentWasInferred = data.ParentWasInferred && Parent != null;
		AssociatedEntryPointRaw = data.AssociatedEntryPoint;
		AssociatedEntryPoint = ulong.TryParse(data.AssociatedEntryPoint, out var assocId)
			? vm.GetNullableElement(assocId) as EntryPoint
			: null;
	}
	
	/// <summary>
	/// A fresh entry point, with the action line it exists to run. Every one of the 42 000-odd
	/// entry points in the corpus has a line; one without has nothing to do on arrival, so the
	/// line is made here rather than left for the caller to remember.
	/// </summary>
	public static EntryPoint New(VirtualMachine vm, ulong id, VmElement parent) {
		var point = new EntryPoint(id) {
			Name = "Entry",
			Parent = new(parent)
		};
		point.ActionLine = CreateDefault<ActionLine>(vm, parent);
		return point;
	}
	
	public override void OnDestroy(VirtualMachine vm) {
		if (ActionLine != null)
			vm.RemoveElement(ActionLine);

		foreach (var other in vm.GetElementsByType<EntryPoint>().ToList()) {
			if (other == this) continue;
			if (other.AssociatedEntryPoint == this || other.AssociatedEntryPointRaw == Id.ToString()) {
				other.AssociatedEntryPoint = null;
				other.AssociatedEntryPointRaw = null;
			}
		}
			
		if (Parent?.Element is IGraphElement graphElement) {
			graphElement.EntryPoints?.Remove(this);
		} else if (Parent?.Element is Speech speech) {
			speech.EntryPoints?.Remove(this);
		} else if (Parent?.Element is Graph graph) {
			graph.EntryPoints?.Remove(this);
		} else if (Parent?.Element is Talking talking) {
			talking.EntryPoints?.Remove(this);
		} else if (Parent?.Element is ActionLine actionLine) {
			// ActionLine does not have EntryPoints collection in its class definition
		}
	}
}
