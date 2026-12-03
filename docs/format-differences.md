# VM format differences: Release, Demo, Alpha

The editor reads and writes three on-disk VM formats (`Data/WriterFormat`: Release, Demo, Alpha).
Each has its own parsing executor (`Parsing/Executors`) and writer
(`Core/*VirtualMachineWriter.cs`, `Writing/Element/*XElementWriters`). This page summarises the
differences those loaders and writers handle. It is drawn from the code and the commit history.

## Detection

`VirtualMachineReader.DetectVmType` checks, in this order (the same order as `VmPathValidator`):

1. **Alpha**: an `ACTION/` directory and a root `GameRoot.xml`.
2. **Demo**: any `*.xml.gz` file in the folder.
3. **Release**: everything else.

Alpha and Demo are checked first so that a stray `Version.xml` does not turn them into Release.

## Layout and metadata

| | Release | Demo | Alpha |
|---|---|---|---|
| Files | flat, `<Type>.xml` | flat, `<Type>.xml.gz` | one upper-cased directory per type, `<TYPE>/<Type>.xml`; `GameRoot.xml` at the root |
| Version file | `Version.xml` (read for DataCapacity; written only on Release saves) | `Version.txt`, `Key: Value` lines, kept raw and in order (`DemoVersionInfo`) | none |
| Localised text | `Localizations/` folder (required) | inline in GameString; a `Localizations/` folder may also exist | inline in GameString |
| Mind map link file | `MindMapLink` | `MindMaLink` (sic) | as Demo |

Demo `Localizations/`: when present on load, `VirtualMachine.HasLocalizationsFolder` is set and the
Demo writer writes the folder back. Per file, the original line layout is recorded, including lines
for ids that are not GameStrings (Sandbox `france`/`japan`), and replayed with current texts, so
untouched files round-trip byte for byte. Files not named after an inline language are not added
to `Vm.Languages` when inline languages exist.

## Element shape: Demo vs Release

Demo element shapes differ from Release in field names and in packing several values into one
text value. Differences handled:

- **Event**: manual flag is `<Procedural>` (Release: `<Manual>`). `MessagesInfo` is one string,
  entries split on `MESS&PARAM` and name/type on `M&P&PM` (Release: `<Item>` children with
  `<Name>`/`<Type>`). EventTime is written as `d:h:m:s`. Editor-only fields (DisplayName,
  TimeLinePosition, EventType, Enabled, ParentFolder) are preserved.
- **Parameter**: custom-ness comes from `<ParamType>` (Release: `<Custom>`); the writer emits
  ParamType and ComponentName. Constant, MinValue, MaxValue, DisplayName, ParentFolder are preserved.
- **InheritanceInfo** (game objects, Blueprint, Quest): one `%`-joined scalar, not a `.List`.
- **ActionLoopInfo**: one text value on every action line; on loop lines name/start/end joined by
  `NEXT&LOOP&PARAM`, whitespace elsewhere. `ActionLineInfo.List` is carried through.
- **MindMapNode** content list is `<NodeContent.List>`.
- **EntryPoint**: `<Default>` on every entry point (absent in Release, where it defaults to true);
  child order `[AssociatedEntryPoint], Default, Name, ActionLine, Parent, Guid`.
- Demo-only data preserved through load/save:
  - graph layout: `GraphPosition` on State/Branch/Graph/Talking/Speech, `FreePoint` on GraphLink,
    `GraphPlacement` on Speech;
  - `Comments.List` on graph, dialogue and mind map elements;
  - game object BlueprintCategory, GameTextObjects, ParentFolder, EngineBaseTemplatePath,
    EngineChildsData;
  - FunctionalComponent Required, Enabled, ObjectType, EngineData, UsingConditions, and its
    `Events.List`;
  - Expression Parent/OrderIndex, Condition ConditionType, PartCondition LocalContext;
  - Branch DefaultName and `BranchVariantInfo.List`, Speech SpeechIndex;
  - Talking and Graph tags, GameRoot and CustomType miscellaneous tags;
  - Sample Name and DataFilePath;
  - GraphLink `SourceParams.List`;
  - MindMap `TextObjects` (Demo only).

## Alpha vs Demo

Alpha loaders are the Demo loaders with these systematic differences:

- **Object id** is in a `<Guid>` child, not an `id` attribute.
- **Older tag names** on Action, Expression and GraphLink: `TargetObjUniName`, `TargetParamName`,
  `SourceParamNames`, `EventObjectID`.
- **GameRoot** has its own loader and writer. The scene hierarchy is packed into one
  `<scene>:<child>,<child>&SCENE&INFO&...` string: a bare child is a direct child (`Childs`), a
  `Mounting_` child a mounted sub-scene (`Scenes`). `BaseToEngineGuidsTable` is a list of
  `<base>_<engine>` pairs.
- **Missing Parent**: a few constant parameters and one entry point have no Parent. The loader
  leaves it 0, and the executor restores the owner from the single reverse reference (an
  expression's Const, or a node's entry-point list) after all files are read. The writer omits a
  Parent that was inferred this way.
- **Type names** (`Parsing/Helpers/AlphaFormat`):
  - the engine namespace is spelled with a Cyrillic `с` (U+0441), `PLVirtualMaсhine`; it is
    normalised to Latin on read and restored on write, as a whole-substring swap so Russian text
    in GameStrings is untouched;
  - types are fully qualified (`PLVirtualMachine.Common.ITextRef`, ...). They are mapped to the
    model's short names on read; 22 distinct names, seven of them renamed outright
    (`VMCommonList`→`CommonList`, `AreaEnum`→`Area`, `LockState`→`GateLockState`,
    `ContainerOpenStateEnum`→`ContainerOpenState`, `OutdoorCrowdLayoutEnum`→`OutdoorCrowdLayout`,
    `CombatActionEnum`→`CombatAction`, `EVMGameLocalizationName`→`GameLocalizationName`).
    On write a short name is re-qualified only in a type position: after `<Type>`, after
    `_type_`, after `%`, or inside packed value strings (DoFunction arguments, graph input
    parameters, message casts, readable predicates), and only when directly followed by `%` or
    `&`. Per the commit history, normalise then denormalise reproduces all 32 alpha files byte
    for byte.

Because Alpha files are Demo-shaped, the Demo element differences above apply to Alpha too,
except where marked Demo only. Alpha MindMap also has its own miscellaneous tags, which are preserved.
