using System;
using System.Collections.Generic;
using System.Linq;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.Helper;

namespace P2XMLEditor.Validation.Checks;

/// <summary>
/// Game mode and custom type definitions, modelled on VMGameRoot / GameTimeManager / GameTimeContext
/// and VMCustomType:
/// - VMGameRoot.GameModes builds a Dictionary keyed by mode Name with Add, so two modes with the
///   same name (or a null name) throw while VirtualMachine.LoadData creates the time contexts.
/// - VMGameRoot.ComputeModes logs "Main game mode not defined!" when no mode has IsMain; with
///   several, the last one silently wins.
/// - GameTimeContext.Init treats only the context named "common" as the main time context (it is
///   the one that drives ITimeService), independently of IsMain; a missing "common" mode, or an
///   IsMain mode under another name, leaves game/solar time uninitialised from data.
/// - GameTimeManager.CreateGameTimeContext requires the IsMain mode's PlayerRef to bind to a static
///   VMCharacter ("Main game context play character must be static character object").
///   (Resolution of PlayerRef in general is StringIdReferenceCheck's job.)
/// - Time speeds are copied straight into the time service factors; negative or non-finite
///   factors run the clock backwards or break it. Zero (a frozen clock) is legitimate.
/// - GameRoot.GameModes is the list the engine loads modes from; a mode not in it is never used.
/// - Custom types: the engine's VMCustomType keeps only Name/Parent and VMType.Read never resolves
///   type names against custom types (Type.GetType, then engine object types), so no parameter
///   type can refer to one. Checked are only the definition itself: a name, unique names, and
///   (Alpha/Demo editor data) enum definitions with non-empty, distinct values.
/// </summary>
public class GameModeCustomTypeCheck : VmCheck {
	public override string Name => "Game modes and custom types";

	private const string CommonContext = "common";

	public override IEnumerable<ValidationIssue> Run(VirtualMachine vm) {
		var modes = vm.AllElements().OfType<GameMode>().ToList();
		var root = vm.AllElements().OfType<GameRoot>().FirstOrDefault();

		if (modes.Count > 0) {
			foreach (var issue in CheckModes(vm, modes, root)) yield return issue;
		}

		foreach (var issue in CheckCustomTypes(vm, root)) yield return issue;
	}

	private IEnumerable<ValidationIssue> CheckModes(VirtualMachine vm, List<GameMode> modes, GameRoot? root) {
		var listed = root?.GameModes?.Where(m => m != null).ToHashSet() ?? [];

		foreach (var mode in modes) {
			if (mode.Name == null)
				yield return Error(mode, $"Game mode {mode.Id} has no name; the engine keys game modes by name and fails to load.");
			else if (mode.Name.Trim().Length == 0)
				yield return Warning(mode, $"Game mode {mode.Id} has an empty name.");

			if (root?.GameModes != null && !listed.Contains(mode))
				yield return Warning(mode, $"Game mode '{mode.Name}' is not listed in GameRoot.GameModes; the engine never loads it.");

			foreach (var (label, speed) in new[] { ("GameTimeSpeed", mode.GameTimeSpeed), ("SolarTimeSpeed", mode.SolarTimeSpeed) }) {
				if (float.IsNaN(speed) || float.IsInfinity(speed))
					yield return Error(mode, $"Game mode '{mode.Name}': {label} is {speed}, not a finite number.");
				else if (speed < 0)
					yield return Warning(mode, $"Game mode '{mode.Name}': {label} is negative ({speed}); the clock would run backwards.");
			}
			if (mode.StartGameTime < TimeSpan.Zero)
				yield return Warning(mode, $"Game mode '{mode.Name}': StartGameTime {mode.StartGameTime} is negative.");
			if (mode.StartSolarTime < TimeSpan.Zero)
				yield return Warning(mode, $"Game mode '{mode.Name}': StartSolarTime {mode.StartSolarTime} is negative.");
		}

		foreach (var group in modes.Where(m => m.Name != null).GroupBy(m => m.Name).Where(g => g.Count() > 1))
			foreach (var mode in group.Skip(1))
				yield return Error(mode,
					$"Game mode name '{group.Key}' is used by {group.Count()} modes; the engine's name-keyed mode table throws on the duplicate.");

		var mains = modes.Where(m => m.IsMain).ToList();
		if (mains.Count == 0)
			yield return Error(modes[0], "No game mode has IsMain set; the engine logs \"Main game mode not defined!\".");
		else if (mains.Count > 1)
			foreach (var mode in mains.Take(mains.Count - 1))
				yield return Warning(mode,
					$"Game mode '{mode.Name}' is one of {mains.Count} IsMain modes; the engine keeps only the last one as main.");

		if (modes.All(m => m.Name != CommonContext))
			yield return Warning(mains.LastOrDefault() ?? modes[0],
				$"No game mode is named '{CommonContext}'; the engine only initialises game/solar time from the '{CommonContext}' context.");

		foreach (var main in mains) {
			if (main.Name != null && main.Name != CommonContext)
				yield return Warning(main,
					$"Main game mode is named '{main.Name}'; the engine's main time context is the one named '{CommonContext}'.");

			var raw = main.PlayerRef;
			if (string.IsNullOrWhiteSpace(raw)) {
				yield return Error(main, $"Main game mode '{main.Name}' has no PlayerRef; the engine logs \"Main game context play character not defined\".");
				continue;
			}
			var target = raw[(raw.LastIndexOf('%') + 1)..];
			if (!ulong.TryParse(target, out var id) || !vm.ElementsById.TryGetValue(id, out var el)) continue;
			if (el is not Character)
				yield return Error(main,
					$"Main game mode '{main.Name}' PlayerRef resolves to {el.GetType().Name} {el.Id}; the engine requires a static Character.");
		}
	}

	private IEnumerable<ValidationIssue> CheckCustomTypes(VirtualMachine vm, GameRoot? root) {
		var types = vm.AllElements().OfType<CustomType>().ToList();

		foreach (var type in types) {
			if (string.IsNullOrWhiteSpace(type.Name))
				yield return Warning(type, $"Custom type {type.Id} has no name.");

			if (type.DefinitionType == "CT_DEFINITION_TYPE_ENUM") {
				var values = type.DefinitionData ?? [];
				if (values.Length == 0)
					yield return Warning(type, $"Enum custom type '{type.Name}' defines no values.");
				if (values.Any(string.IsNullOrWhiteSpace))
					yield return Warning(type, $"Enum custom type '{type.Name}' has an empty value.");
				foreach (var dup in values.Where(v => !string.IsNullOrWhiteSpace(v)).GroupBy(v => v).Where(g => g.Count() > 1))
					yield return Warning(type, $"Enum custom type '{type.Name}' lists value '{dup.Key}' {dup.Count()} times.");
			}
		}

		foreach (var group in types.Where(t => !string.IsNullOrWhiteSpace(t.Name)).GroupBy(t => t.Name).Where(g => g.Count() > 1))
			foreach (var type in group.Skip(1))
				yield return Warning(type, $"Custom type name '{group.Key}' is defined {group.Count()} times.");

		if (root?.CustomTypeIds is { } ids) {
			foreach (var raw in ids) {
				if (string.IsNullOrWhiteSpace(raw)) continue;
				if (!ulong.TryParse(raw.Trim(), out var id) || !vm.ElementsById.TryGetValue(id, out var el) || el is not CustomType)
					yield return Warning(root, $"GameRoot custom type list entry '{raw}' does not resolve to a custom type.");
			}
		}
	}
}
