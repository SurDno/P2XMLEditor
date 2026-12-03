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

#pragma warning disable CS8618

namespace P2XMLEditor.GameData.VirtualMachineElements;

public class CustomType(ulong id) : VmElement(id), IFiller<RawCustomTypeData> {
	public string Name { get; set; }
	public GameRoot Parent { get; set; }

	// Demo/Alpha-only editor fields, preserved verbatim for roundtrip (null when absent).
	public string? ParentType { get; set; }
	public string? DefinitionType { get; set; }
	public string[]? DefinitionData { get; set; }
	public string? ParentFolder { get; set; }


	public void FillFromRawData(RawCustomTypeData data, VirtualMachine vm) {
		Name = data.Name;
		Parent = vm.GetElement<GameRoot>(data.ParentId);
		ParentType = data.ParentType;
		DefinitionType = data.DefinitionType;
		DefinitionData = data.DefinitionData;
		ParentFolder = data.ParentFolder;
	}
	
	public static VmElement New(VirtualMachine vm, ulong id, VmElement parent) => 
		throw new NotImplementedException();
}
