using System.Collections.Generic;
using P2XMLEditor.GameData.Enums;

namespace P2XMLEditor.GameData.VirtualMachineElements.InternalTypes.Abstract;

/// <summary>
/// A function name the editor does not recognise. Holds the raw name and parameter strings
/// verbatim so the VM still loads and writes back unchanged. It has no FunctionAttribute, so it
/// is never registered or offered as an available function.
/// </summary>
public sealed class UnknownFunction : VmFunction {
	private readonly string _rawName;
	private readonly List<string> _rawParams;

	public UnknownFunction(string rawName, IEnumerable<string>? rawParams) {
		_rawName = rawName;
		_rawParams = rawParams == null ? new List<string>() : new List<string>(rawParams);
	}

	public override string Name => _rawName;
	public override VmType ReturnType => VmType.Unknown;
	public override int ParamCount => _rawParams.Count;
	public override List<string>? GetParamStrings() => new List<string>(_rawParams);
}
