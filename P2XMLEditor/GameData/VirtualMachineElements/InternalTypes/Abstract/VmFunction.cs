using P2XMLEditor.GameData.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using P2XMLEditor.Core;
using P2XMLEditor.Logging;

namespace P2XMLEditor.GameData.VirtualMachineElements.InternalTypes.Abstract;

public abstract class VmFunction {


	public virtual string Name =>_functionNames[GetType()];
	public abstract VmType ReturnType { get; }
	public abstract int ParamCount { get; }
	public abstract List<string>? GetParamStrings();
	
	[AttributeUsage(AttributeTargets.Class)]
	protected class FunctionAttribute(string name) : Attribute {
		public string Name { get; } = name;
	}
	
	private static readonly Dictionary<string, Type> _functionTypes = new();
	private static readonly Dictionary<Type, string> _functionNames = new();

	static VmFunction() {
		foreach (var type in Assembly.GetExecutingAssembly().GetTypes()
					 .Where(t => t.GetCustomAttribute<FunctionAttribute>() != null)) {
			var name = type.GetCustomAttribute<FunctionAttribute>()!.Name;
			_functionTypes[name] = type;
			_functionNames[type] = name;
		}
	}

	public static IEnumerable<string> GetAvailableFunctions() => _functionTypes.Keys;

	/// <summary>
	/// The implementing type behind a function name, so callers can inspect a signature
	/// without first having to construct an instance from parameter strings they do not
	/// yet know the shape of.
	/// </summary>
	public static Type? GetFunctionType(string name) => _functionTypes.GetValueOrDefault(name);

	public static VmFunction GetFunction(string name, VirtualMachine vm, string[] parameters) {
		if (!_functionTypes.TryGetValue(name, out var type)) {
			// Keep the call verbatim rather than failing the whole VM load; UnknownFunctionCheck reports it.
			Logger.Log(LogLevel.Warning, $"Unknown function name '{name}'; kept verbatim as an unknown function.");
			return new UnknownFunction(name, parameters);
		}
			
		return (VmFunction)Activator.CreateInstance(type, vm, parameters)! ?? throw new InvalidOperationException();
	}
}