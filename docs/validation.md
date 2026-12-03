# Validation checks

The validator (`P2XMLEditor/Validation`) runs a set of static checks over a loaded VM. Each check
is modelled on something the game's VM rejects, logs, or silently ignores at runtime.

- Every non-abstract `VmCheck` subclass with a public parameterless constructor under
  `Validation/Checks` is discovered automatically (`VmValidator.AllChecks`) and run in ordinal
  order of `Name`.
- Each finding is a `ValidationIssue(Severity, Check, Element, Message)`. Severities:
  - **Error**: the engine logs an error, throws, or the data cannot work.
  - **Warning**: suspicious, or the engine silently skips or ignores the data.
  - **Info**: a hint (dead data, ignored fields).
- A check that throws is reported as one Error, `Check crashed: <message>`, and the run goes on.

Engine names (classes and methods such as `FSMGraphManager.MoveIntoState`) are the ones cited in
each check's source comments. "Vanilla" figures are the ones recorded in those comments for the
shipped Release corpora (PathologicSandbox, MarbleNest, and the HaruspexIntro and PlagueIntro
VMs where stated). When a check's comments give no figure, this document says so.

Checks are listed alphabetically by class name.

---

## BranchRulesCheck: "FSM: branch type rules"

Grounded in `VMBranch` / `FSMGraphManager`.

| Finding | Severity | Engine behaviour |
|---|---|---|
| Output link `SourceExitPointIndex` is outside `0..BranchConditions.Count` | Error | `VMBranch.GetExitPointsCount` is conditions + 1 (default exit); the link is never taken. |
| MinValue/MaxValue branch has a compound `Condition` | Error | `ProcessMinMaxBranch` casts each condition to `VMPartCondition` (invalid cast). |
| MinValue/MaxValue branch condition has no `FirstExpression` | Error | Logs "MinMax branch ... expression not defined". |
| MessageCast branch has a `BranchVariantInfo` entry that does not resolve to a message or input parameter | Warning | `LoadMessageCastInfo` logs "Branch variant info ... not loaded". |
| Non-MessageCast branch carries `BranchVariantInfo` entries | Info | Only message-cast branches use them. |

Limitations: exit-index validity overlaps with `GraphLinkPointIndexCheck`, so an out-of-range
branch exit can be reported by both. Vanilla noise: not recorded in the source.

## ChildOrderIndexCheck: "Ordering: child OrderIndex strictly increasing"

Grounded in `VMBaseObjectUtility.CheckOrders`, which fails when any adjacent pair has
`list[i].Order >= list[i+1].Order` (gaps and a non-zero start are accepted). The engine applies it
to exactly three lists, in XML list order:

| List | Severity | Engine message |
|---|---|---|
| Branch `BranchConditions` (`VMBranch.OnAfterLoad`) | Error | "Branch line id={0} has invalid conditions ordering" |
| ActionLine `Actions` (`VMActionLine.Update`) | Error | "Action line id={0} has invalid actions ordering" |
| Speech `Replies` (`VMSpeech`) | Error | "Speech line id={0} has invalid replyes ordering" |

One issue per list at most. Limitations: lists with fewer than two entries, or containing an
unresolved (placeholder) or null entry, are skipped. Condition predicates are not checked because
the engine does not check them. The speech-reply part overlaps with `SpeechReplyOrderCheck`.
Vanilla: zero hits on PathologicSandbox and MarbleNest.

## CombinationDataCheck: "Combination: data valid"

Grounded in `GlobalStorageManager.AddCombinationToStorage` and
`Storage.DoPickUpCombinationByTemplate`. Applies to every holder with a `CombinationData`
standard parameter.

| Finding | Severity | Engine behaviour |
|---|---|---|
| CombinationData param has no value | Error | "combination param value not defined". |
| CombinationData param is not `ObjectCombinationDataStruct` | Warning | Ignored by the engine's type check. |
| Variant could not be parsed | Warning | |
| Variant min count > max count | Error | Logs "Invalid adding combination" and aborts the rest of the combination. |
| Variant weight <= 0 in a group of more than one | Info | (Almost) never chosen. |
| Variant references a missing object | Warning | Skipped silently. |
| Variant references something that is not a world object (`GameObject`) | Warning | Skipped silently. |
| Referenced object has a `Combination` component but no CombinationData param, or no value | Error | "Invalid inner combination ...". |
| Inner combinations form a cycle | Error | Engine recurses past depth 10 and logs "Items inner combination cycling". |

Limitations: the cycle is reported once per closing node; an inner chain deeper than 10 without
a cycle is not reported. Vanilla noise: not recorded in the source.

## ConditionOperandTypesCheck: "Condition: operand types compatible"

Grounded in `ExpressionUtility.CalculateConditionResult` for a `VMPartCondition`: before comparing
two operands it calls `VMTypeUtility.IsTypesCompatible`; on failure it logs "Condition expressions
types are not compatible" and evaluates the condition as false. The pair rules live in
`ExpressionComparability`.

| Finding | Severity |
|---|---|
| Part condition compares operands `ExpressionComparability` rejects | Error |

Deliberately not reported (from the source):
- operands whose type cannot be determined (literal objects, unreadable signatures, the
  `System.Object` wildcard, Unknown);
- GameTime vs GameTime (passes `IsTypesCompatible`; the engine rewrites `GetGameTime ==` to `>=`);
- caveats such as uint64 precision or list identity;
- `VALUE_EXPRESSION` with a non-boolean first operand (over a thousand vanilla ones hold numbers
  read as values);
- `CONST_TRUE`/`CONST_FALSE` carrying operands (vanilla has 25 such leftovers).

Vanilla noise: the exclusions above exist to keep vanilla clean; no figure is recorded for the
remaining rule.

## EventRaisingConfigCheck: "Events: raising configuration"

Grounded in `DynamicEvent.InitCustomEvent` / `DynamicEventBody.Init` and `VMEvent`. Only manual
events get a custom event body; non-manual ones are engine API events and ignore these fields.

| Finding | Severity | Engine behaviour |
|---|---|---|
| `GameTimeContext` set but not the id of a GameMode (any event) | Error | `VMEvent` reads it as a reference to `IGameMode`. |
| Manual Condition-raised event with no Condition | Error | "Invalid dynamic event body"; never fires. |
| Manual ParamChange event with no EventParameter | Error | Dereferenced; "Cannot create event body". |
| Manual Time-raised event with `EventTime <= 0` | Warning | An absolute game timer starts at that time. |

Limitations: fields unused by the raising type (e.g. a Condition on a Time event) are ignored by
the engine and not reported; vanilla has hundreds. The GameTimeContext rule overlaps with
`StringIdReferenceCheck`, which also checks events. Vanilla noise: not recorded in the source.

## ExpressionStructureCheck: "Expression: formula structure"

Grounded in `VMExpression.cs` and `ExpressionUtility.cs`.

| Finding | Severity | Engine behaviour |
|---|---|---|
| COMPLEX with no children | Error | "Invalid complex expression: no child expressions found". |
| COMPLEX with fewer operations than children | Error | Index bounded by `FormulaOperations.Count`: "Invalid formula child index", then a null child is dereferenced. |
| COMPLEX with more operations than children | Info | Extras ignored. |
| COMPLEX child is null | Error | |
| Child index > 0 with operation NONE, or a unary op (LOG, LOG10, EXP, SIN, COS) | Error | `CalculateExpressionValue` only accepts these on child 0; logs "Operation/Base operation on child expression index = N not defined" and skips it. |
| CONST without a constant | Warning | `TargetConstant.Value` throws. |
| FUNCTION without a function | Error | |
| PARAM without a target param | Error | "target param is null". |

Vanilla noise: PathologicSandbox has a handful of CONST expressions without a constant (apparently
never evaluated), which is why that finding is a Warning. Other figures not recorded.

## FsmMoveTargetCheck: "FSM: move target defined"

Grounded in `FSMGraphManager` (`ProcessMoveToState`, `MoveIntoState`, `PushState`,
`MoveIntoSubGraph`, `TryMoveByLink`). Runs over the event links of every Graph and Talking.

| Finding | Severity | Engine behaviour |
|---|---|---|
| Link destination does not resolve (placeholder) | Error | "State for moving to not defined". |
| Destination is not a node of the link's own graph/talking | Warning | Routed through cross-graph branches of `TryMoveByLink`, which the editor never authors deliberately. |
| Destination is a graph/talking (after following `SubstituteGraph`) with no initial node | Error | `MoveIntoState(subGraph.InitState, ...)` with null: "Init state not found", "New state not defined in object". |
| `DestEntryPointIndex` outside the target's entry points (for a graph, the initial node's) | Error | "Invalid entry point index". |

Limitations: links with no destination are legal returns and skipped; a substitute that is a
placeholder is treated as unknown; an initial node that is itself a graph/talking (nested entry)
is not modelled. Entry-index findings overlap with `GraphLinkPointIndexCheck`.
Vanilla: zero hits on PathologicSandbox and MarbleNest.

## FsmReachabilityCheck: "FSM: reachability"

Grounded in how `FSMGraphManager` enters nodes: `FiniteStateMachine.InitState` is the first node
marked Initial; enter links (no Source, subscribed by `SubscribeToNullSourceGraphEvents`) fire from
any state; `ProcessLink` skips disabled links.

| Finding | Severity | Engine behaviour |
|---|---|---|
| Graph with nodes but none marked initial | Warning | "Init state not found" on entering. |
| Node (State, Branch, Subgraph) not reachable from the initial node or any enabled enter link, nor linked to from another container | Info | Never runs. |
| State in a `GRAPH_TYPE_PROCEDURE` graph with no outgoing link | Warning | "FSM must return from procedure". |

Limitations: graphs with a `SubstituteGraph` (their own nodes never run) and empty graphs are
skipped; Talking nodes and graphs used as someone's SubstituteGraph are never reported as
unreachable.
Vanilla noise: PathologicSandbox has about 300 unreachable-node Infos (about 235 states, 34
branches, 28 graphs), mostly abandoned or debug states. No graph without an initial node and no
procedure dead end.

## FunctionTargetComponentCheck: "Function: target has component"

Grounded in `FSMFunctionManager` / `VMEngineAPIManager`: a call `<Component>.<Function>` runs on
the target object's instance of that component.

| Finding | Severity |
|---|---|
| DoFunction action names no function | Warning |
| Action or expression calls a function on an object that lacks that component | Error |

Limitations: only reported when the target is one concrete, defined object id (not a hierarchy,
loop variable, message, input param or parameter reference) and that object declares at least one
component on its inheritance chain. Placeholders and component-less objects are skipped. Unknown
function names are left to `UnknownFunctionCheck`.
Vanilla: 0 hits over 12827 checked calls across the Release corpora (Sandbox 11296); 0
DoFunction actions without a function.

## GameStringReferenceCheck: "Text: references point at existing GameStrings"

Grounded in `LocalizationService.GetVmTextImpl` (prints the raw id on screen for a missing string)
and the typed reference read Speech/Reply/MindMapNodeContent text use.

| Finding | Severity |
|---|---|
| ITextRef parameter points at a missing GameString, holds a hierarchy path, or holds a non-GameString value | Error |
| Text slot of an action source, event argument or function argument resolves to nothing, to a non-GameString element, or a literal resolves to no GameString | Error |
| Speech.Text, Reply.Text or MindMapNodeContent.ContentDescriptionText is null | Error |
| MindMap.Title is null | Warning |
| Demo-only MindMap.TextObjects entry is null | Error |
| GameString blank in every inline language (only when the VM has inline languages) | Info |
| A literal whose typed parse failed and was kept as a raw string (`BasicValue<string>` under a non-System.String type), including inside lists | Warning |

Limitations: an ITextRef parameter whose id is missing loads as a null ref, indistinguishable from
an empty value, so it is not reported. A real Parameter in a text argument is the legal
`holder%param` indirection and is accepted. Release keeps texts in `Localizations/`, so the blank
text Info is skipped there.
Vanilla: 0 expected on PathologicSandbox and MarbleNest.

## GraphLinkPointIndexCheck: "FSM: link entry/exit point index in range"

Grounded in `FSMGraphManager.MoveIntoState` (and the same code in `FSMTalkingManager`),
`VMState.GetLocalContextVariables`, `MoveIntoSubGraph`, and
`VMState.GetOutputLinkBySourceExitPointIndex`.

| Finding | Severity | Engine behaviour |
|---|---|---|
| `DestEntryPointIndex` outside the destination's entry points | Error | "Invalid entry point index at move to {state} state"; state not entered. Also "Wrong entry point index". |
| Enabled link into a graph/talking (no SubstituteGraph) whose index exceeds the initial node's entry points | Error | Same, via `MoveIntoState(subGraph.InitState, destEntryPoint)`. |
| `SourceExitPointIndex` matches no exit of the source (per `GraphTopology.ExitsOf`) | Warning | Lookup by equality; the link is never taken. |

Limitations: links with no destination are exit links (the index is an `ELinkExitType`) and are
skipped on the entry side; placeholder ends are skipped. Overlaps with `BranchRulesCheck` and
`FsmMoveTargetCheck`.
Vanilla: zero hits on PathologicSandbox and MarbleNest.

## LoopActionLineCheck: "Actions: loop line rules"

Grounded in `VMActionLine.Update`, `LoopInfo` and `FSMGraphManager`.

| Finding | Severity | Engine behaviour |
|---|---|---|
| Loop line without ActionLoopInfo | Error | "Invalid action line info for action loop"; never iterates. |
| List source set (not empty/"none") but does not resolve to a variable | Warning | Read as a CommonVariable; nothing to iterate. |
| No list, and a Start/End bound is neither `const_N` nor a variable | Warning | Bare literals resolve to nothing. |
| Loop info uses a loop variable of a line that is not an enclosing loop (including its own) | Error | Variable does not exist there. |
| Action source, event param or target object uses a loop variable of a line that is not its line or an enclosing loop | Error | Loop variables (`local_<lineId>_Loop_Index`, `..._Element`) only exist while that line runs. |
| Expression in an action's SourceExpression tree uses an out-of-scope loop variable | Error | Same. |
| Any other expression (event, branch, reply, mind map conditions) uses a loop variable | Error | Runs outside every loop line. |

Limitations: "resolves to a variable" means any parsed reference kind is present; the referenced
variable's type is not checked to be a list. Unresolved (placeholder) loop lines are left to
`UnresolvedReferenceCheck`. Vanilla noise: not recorded in the source.

## MindMapCheck: "Mind map: links and node content"

Grounded in `DynamicMindMap.LoadLinks`, `DynamicMindMapNodeContent`, and
`TemplateService.GetTemplate<IMMPlaceholder>`.

| Finding | Severity | Engine behaviour |
|---|---|---|
| Link with no source / no destination | Error | "Mind map link {0} source/destination not defined at mind map {1}"; dropped. |
| Link end is a node of another mind map | Warning | Nodes are registered per loaded map; dropped unless that map is loaded. |
| Node content with no ContentCondition | Error | Cast to `VMPartCondition` to build the activation event; never activates. |
| Node content with no description text | Warning | Empty entry. |
| Content picture is a sample not of type MindMapPicture | Error | "Mindmap placeholder with guid={0} not found". |

Limitations: node types are not constrained (the engine maps Initial and Mission alike). A missing
picture is allowed. The picture finding duplicates `SampleKindCheck`, and the missing-text finding
overlaps with `GameStringReferenceCheck` (which reports it as Error).
Vanilla: zero hits on PathologicSandbox and MarbleNest.

## OwnershipConsistencyCheck: "Structure: ownership back-pointers agree"

Grounded in the structure `VMLogicObject`, `VMBlueprint` and `FSM/*` assume when building objects.
All findings are Warnings, each reported once:

- a node listed in a graph's States whose Parent is a different element;
- a link listed in a graph's EventLinks whose Parent differs;
- a holder's ChildObjects, FunctionalComponents or Events entry whose Parent differs;
- a functional component's Events entry whose Parent differs;
- a State/Branch/Graph reachable from a holder's EventGraph whose Owner is not that holder;
- an EntryPoint listed by no node, or by more than one.

Limitations: placeholders are skipped; reachability from the event graph follows graph States only.
Vanilla: zero hits on PathologicSandbox (an estimate made on the XML, per the source).

## ProcedureCallReturnCheck: "FSM: procedure call has a return link"

Grounded in `FSMGraphManager.ProcessLink` / `IsProcedureLink`, which reads
`DestState.OutputLinks[0]` without a count check.

| Finding | Severity |
|---|---|
| Enabled, source-less event link with an event into a `Procedure` graph that has no output links | Error (the indexer throws; the event is never handled) |

Limitations: only that throw is modelled; the "After procedural event ... must be procedure" errors
are unreachable from data. Vanilla noise: not recorded in the source.

## RaiseEventMessagesCheck: "Events: raised messages match event"

Grounded in `ExpressionUtility` (RaiseEvent action), `DynamicEvent.Raise` with
`VMTypeUtility.IsTypesCompatible`, and `VMEvent.LoadEventMessages`.

| Finding | Severity | Engine behaviour |
|---|---|---|
| Non-manual event not owned by a functional component | Error | API messages cannot be loaded. |
| Non-manual event with no entry in the component's API table (`ApiEventTable`) | Error | |
| Non-manual event whose MessagesInfo names differ from the API table | Info | Engine ignores MessagesInfo and uses the API messages. |
| RaiseEvent with no or unresolved event | Error | "Action raising event not found". |
| RaiseEvent param count differs from the event's message count | Error | "source params count not equal to event messages count". |
| RaiseEvent param's own declared type (message, input param, parameter) incompatible with the message type | Warning | Converted at runtime. |

Limitations: MessagesInfo is compared by name only, because vanilla often narrows the API type
(e.g. `IObjRef%cf_Storable` for `IObjRef%cf_Detectable`, about 400 events in Sandbox). Params
whose declared type cannot be determined (literals, dynamic object parameters) are not type-checked.
Vanilla noise: not recorded in the source.

## SampleKindCheck: "Sample: kind matches slot"

A sample slot names its kind (`ISampleRef%IModel`, `ISampleRef%ILipSyncObject`, ...) and the
engine resolves the sample through that kind's loader, so a sample of another kind does not load.
All findings are Errors:

- parameter value holds a sample of the wrong kind;
- action source (falling back to the target parameter's type), event argument, or function
  argument (actions and expressions) references a sample of the wrong kind;
- typed list (`CommonList%...`) element whose declared type is not of the list's type family,
  whose referenced element is not the class the list holds, or whose sample is the wrong kind;
- mind map content picture that is not a MindMapPicture sample.

Limitations: a plain `ISampleRef` slot (no kind), slots of undeterminable type, empty references,
and untyped `CommonList` are not checked; object-reference element types are compared as plain
IObjRef. Vanilla noise: not recorded in the source.

## SpeechReplyOrderCheck: "Dialogue: speech replies ordered"

Grounded in `VMSpeech.OnAfterLoad` calling `VMBaseObjectUtility.CheckOrders(exitPoints)`.

| Finding | Severity | Engine message |
|---|---|---|
| Replies not in strictly increasing OrderIndex | Error | "Speech line id={0} has invalid replyes ordering" |

Limitations: duplicates `ChildOrderIndexCheck`'s speech part (a bad speech is reported by both).
Vanilla: zero on PathologicSandbox, MarbleNest and both intros.

## StandardParamComponentCheck: "Parameter: standard param matches component"

Grounded in `VMParameter` / `DynamicParameter`: a standard parameter `<Component>.<Property>` is
bound to that property of the holder's component instance.

| Finding | Severity |
|---|---|
| Key not of the form `Component.Property` | Warning |
| Component not on the holder (own or inherited) | Error |
| Property not declared by the component (per the generated `ComponentPropertyRegistry`) | Warning |

Limitations: component membership is only checked on concrete holders that declare at least one
component on their inheritance chain. The registry covers every engine `[Property]` and every
standard-param key in the Release, Demo and Alpha corpora.
Vanilla: 0 hits over 67392 standard params in the Release corpora (Sandbox 47760).

## StringIdReferenceCheck: "References: string-stored ids resolve to the right type"

Grounded in fields the engine resolves by type: GameTimeContext (`ReadReference<IGameMode>` in
`VMLogicObject`/`VMQuest`, and on events), InheritanceInfo (`List<IBlueprint> baseBlueprints` in
`VMBlueprint`), GameMode.PlayerRef, GameObject.WorldPositionGuid. Placeholders count as unresolved.

| Finding | Severity |
|---|---|
| GameTimeContext (holder or event) not numeric, unresolved, or not a GameMode | Error |
| InheritanceInfo entry not numeric, unresolved, or not a Blueprint/GameObject | Error |
| InheritanceInfo entry names a GameObject | Warning (vanilla only inherits from Blueprints) |
| PlayerRef id not numeric, unresolved, or not a Character/Blueprint | Error |
| WorldPositionGuid has a non-numeric segment | Error |
| WorldPositionGuid segment resolves to a non-GameObject | Error |

Limitations: WorldPositionGuid segments absent from the VM are not reported, because they are
often engine-side scene ids (vanilla has many); the engine root marker `18446744073709551615` is
skipped. Event GameTimeContext overlaps with `EventRaisingConfigCheck`. Vanilla noise: not recorded
in the source.

## TemplateReferenceCheck: "Templates: engine template GUID resolves"

Grounded in engine template lookups ("Template with guid ... not found", "Object template for
...", "Weather snapshot with guid=... not found!").

| Finding | Severity |
|---|---|
| No engine templates loaded | Info (one issue; nothing else checked) |
| GameObject EngineTemplateID or EngineBaseTemplateID matches no loaded template | Warning |
| Sample EngineID matches no loaded template | Warning |

Limitations: the editor only loads Entity, MMPlaceholder, SceneObject and WeatherSnapshot
templates, so a miss is a Warning, not an Error. Empty and all-zero GUIDs are skipped. Vanilla
noise: not recorded in the source; depends on the templates loaded.

## UnknownFunctionCheck: "Function: known function name"

A function name the editor does not recognise is kept verbatim as an `UnknownFunction` so the VM
still loads; the game cannot dispatch an unknown name either.

| Finding | Severity |
|---|---|
| Action or expression calls an `UnknownFunction` | Error |

Limitations: only as accurate as the editor's function table. Vanilla noise: not recorded in the
source.

## UnresolvedReferenceCheck: "References: unresolved id (placeholder)"

Ids that could not be resolved on load become placeholder elements; every element referencing a
placeholder is reported once per (referrer, placeholder) pair.

| Placeholder kind | Severity |
|---|---|
| ParameterPlaceholder, GraphPlaceholder, StatePlaceholder, ActionLinePlaceholder | Error |
| ScenePlaceholder | Warning (message notes hierarchy refs to cut scenes are common) |
| Any other placeholder | Warning |

Limitations: depends on the reverse reference index (`VirtualMachine.GetReferrers`). Vanilla
noise: scene placeholder Warnings are expected (per the message); no figure is recorded.

## UnusedElementCheck: "Unused: probably dead content"

Uses the reverse reference index. A referrer only counts as a use if it is not the element's own
parent/owner, not nested inside the element, and not a user comment. All findings are **Info**,
because the engine can reach some things by name or from outside the VM.

| Category | Excluded as engine-reachable |
|---|---|
| Custom parameters never read or written | Implicit parameters, dotted names, keys that are also standard params; a name is reported only when no parameter of that name is used anywhere (inherited copies). |
| Manual events never raised or linked | Engine (non-manual) events; same per-name rule. |
| GameStrings nothing names | Demo mind map TextObjects count as a use. |
| Samples nothing names | GameRoot.Samples (the catalogue) is not a use. |
| Blueprints never inherited, instantiated or named | GameRoot's engine GUID tables count as a use. |
| Quests with no StartEvent that nothing names | |
| Mind maps not in GameRoot.LogicMaps and named by nothing | |

Expected vanilla noise (unused/total, estimated over the XML with the same rules):

| Corpus | Params | Manual events | GameStrings | Samples | Blueprints | Quests | Mind maps |
|---|---|---|---|---|---|---|---|
| PathologicSandbox | 408/3461 | 203/2033 | 1841/21017 | 778/1643 | 0/36 | 0/473 | 0/8 |
| MarbleNest | 157/496 | 19/239 | 1545/4217 | 1354/1642 | 0/14 | 0/63 | 0/1 |
| HaruspexIntro | 12/75 | 21/49 | 251/535 | 1576/1642 | 0 | 0 | 0 |
| PlagueIntro | 2/41 | 0/8 | 284/541 | 1585/1642 | 0 | 0 | 0 |

This is by far the noisiest check on vanilla data.

## WorldHierarchyCheck: "Hierarchy: scene structure and hierarchy guids resolve"

Grounded in world-hierarchy loading (`VMGameRoot`, `VMWorldGroup`, `VMWorldHierarchyObject`): the
builder walks GameRoot.HierarchyScenesStructure from the engine root, and a hierarchy guid is
looked up in the dictionary that walk fills (`GetWorldHierarhyObjectByGuid`).

| Finding | Severity |
|---|---|
| Cycle in HierarchyScenesStructure | Error (builder would never terminate) |
| Hierarchy-guid path the walk never produces | Warning (resolves to nothing) |

Slots checked: action source, event params, target object and target-param context, function
arguments, action-line loop info, expression targets and arguments, parameter values, graph-link
event owners and source params.

Limitations: skipped when GameRoot has no structure, or when the hierarchy model is unavailable or
truncated. Deliberately not reported because the Release corpora do them legitimately: structure
ids naming no loaded object, Scenes edges to non-Scene objects, Childs edges to scenes, and a child
listed under several parents. Vanilla noise: not recorded in the source.
