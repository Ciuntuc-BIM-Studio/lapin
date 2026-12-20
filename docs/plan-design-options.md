# Design options

Asked on the forum, topic 422 (thehiteshk, 08.12.2026): "multiple design options for floor plans, furniture layouts and even massing … avoids back and forth work or even saving multiple versions. How I do it today: save the same file in different names as option 1, option 2, etc." Decision 1800 in `docs/decisions-pending.md`. **O1–O6 built (19–20.12.2026, decisions 4020–4023, 4114–4117)**: the module `options`, views, IFC primary only or every option as groups, joins, rooms and clash kept apart, the interface, schedules per option and Compare options, accepting a set (deleting a set accepts its primary), tags of hidden options; O7 waits, and of O2 the per-view join of a main-model wall meeting two options and the filtering of Studio booleans and MEP openings.

## What Lapin has already, and why none of it is design options

| What | Where | What it does | Why it is not the answer |
|---|---|---|---|
| Versions | `docs/versions.md`, `Lapin.Package/PackageVersions.cs`, Manage → Versions | Whole-project snapshots kept inside the `.lapin`, compared element by element (`ModelCompare`), restored in one undo step, opened separately | One state at a time: two alternatives cannot be seen side by side, put on one sheet, or scheduled together. A version is history, an option is a choice still open. |
| Phases | `engine/src/Modules/Phases` (`PhasesModule`, an `IViewElementFilter`), `phaseCreated` / `phaseDemolished` on each element, a view's `phaseId` and `phaseFilterId` | Time states (existing, demolished, new) shown per view, written to IFC | The right pattern (an attribute on the element, a per-view filter, schedules filtered by `phase` in `ElementFilter`), but phases are ordered in time, and every phase's elements coexist and join. Options are mutually exclusive. |
| Groups and components | `docs/groups.md`, `docs/components.md`, `Lapin.Platform/Groups.cs`, `Components.cs` | Several elements as one, repeated instances kept equal | They bundle elements; they do not keep alternatives apart (two groups' walls still join, both bound rooms, both are counted). |
| Visibility / Graphics | `Lapin.Platform/VisibilityGraphics.cs`, `docs/plan-visibility-graphics.md` | One resolver for what a view shows (categories, filters, links, subjects, halftone) | Shows or hides; it does not stop an alternative from joining, bounding rooms or being counted in quantities and IFC. |
| View element filters | `IViewElementFilter` (`ViewAnnotations.cs`), used by `Views`, `MeshScene`, stairs; implemented by phases, links, the 4D state at a date | A module hides or colours an element in a view | The hook design options will use for views; the other places (joins, rooms, schedules, IFC) need hooks of their own (below). |

So design options are a new idea built on these patterns: an attribute on the element like phases, a per-view choice like phases, and the same hooks the phases module already plugs into.

## The model

- **An option set** (`LapinOptionSet`, an entity of the `options` module): a name ("Kitchen layout"), its options in order (each `{id, name}`), and its **primary** option. A project has any number of sets; they are independent of each other (no option inside an option).
- **An element's option**: `optionId` on the element (none: the **main model**, shared by every option). An element is in one option at most. Only what stands on a storey can be in an option (`Groups.Groupable`'s rule: walls, floors, doors, windows, rooms, furniture, Studio solids, MEP, site elements); storeys, grids, levels, types, materials, views and sheets are always the main model's.
- **What follows its host**: a door or window in a wall, a wall sweep, a finish painted on a face, a Studio void (`IAttachedElements`, decision 916) takes its host's option unless it is given one of its own (derived on every ask, not stored, as everything that can be worked out). A door of option A in a main-model wall is allowed (a new opening in an existing wall); a main-model door in an option-A wall is refused, since the wall is not there in option B.
- **Groups and components**: the option is the group's or the instance's, and its members take it. A component's other instances may be in other options.
- **Undo**: every command (creating a set, moving elements into an option, making one primary, accepting) is one undo step, and is listed in `EngineDispatcher.AllowedRemote` so a guest of a shared session can run it.
- **GlobalIds**: an element keeps its GlobalId when it moves into or out of an option, and when its option is accepted.

## Keeping options apart (the part that makes them options)

Two elements **coexist** when either is in the main model or both are in the same option, or when they are in options of different sets. Elements in two options of the same set never meet. A platform hook says so in one place:

```csharp
/// Whether two elements may affect each other (join, bound, cut, clash); true unless a module says no.
public interface IElementCoexistence { bool Coexist(IModelView m, Entity a, Entity b); }
```

Its users, each a small change at a place that already pairs elements:

- **Wall joins** (`Joins.Auto` and the explicit join commands): option A's wall never joins option B's; it joins the main model's as any wall does. A main-model wall's end that meets walls of two options is computed per option in views (the join seen in a view is the one with the option it shows), which is the one place that needs care: the join is derived on every ask, so it can take the view's options as an input.
- **Room bounds** (`IRoomBoundary`, `RoomBounds.cs`): a room in option A is bounded by the main model and option A only; a main-model room is bounded by the main model and the **primary** options (so its area is the primary design's).
- **Cuts and attachments**: the order of cuts (a column through a beam), walls attached to a roof, Studio cutters and booleans, MEP openings in walls.
- **Clash** (`Lapin.Clash`): pairs that do not coexist are not tested.
- **Snaps**: elements of options not shown are not snapped to (they are not drawn).

## Views

- A view has, per option set, what it shows: **Automatic** (the primary option; the default) or a named option (`options: {setId: optionId}` on the view, Revit's Visibility/Graphics "Design Options" tab). Plans, sections, elevations, 3D, sheets and the PDF show what the view shows, through one `IViewElementFilter` of the module, so **one resolver** still decides what a view shows, for drawings, sheets, 3D and the mesh exports.
- Two plans of the same storey side by side on one sheet, one per option, is the main use: duplicate the view, pick the other option.
- **Editing an option**: a chip in the status bar and Manage → Design options… set the **active option** (or the main model). New elements go into it; the elements of the set's other options are drawn halftone and are not picked (the platform's edit scope, `scope.ts`, as an open group fades the rest). The view switches to show the active option while editing it.
- View templates and view styles may carry the option choice (a "Scheme B" set of sheets).

## Schedules and quantities

- A schedule shows, per set, the primary option (the default) or a chosen one, as a view does; a field and facet `option` (and `optionSet`) in `ElementFilter` lists an element's option, so one schedule can list every option grouped by it.
- **Compare options** (`options.compare {setId}`, a query, derived on every ask): per option, the counts, lengths, areas and volumes by class, room areas, and, when the cost module is in the product, the estimate. Lapin derives what can be worked out, so nothing is stored.
- The cost estimate, the 4D plan and the analysis model take the primary options unless asked otherwise.

## IFC and other exports

- **Primary only** (the default): what the building is, as designed now. Non-primary elements are not written, and nothing else changes. The export needs one more member on `IIfcExportFilter`, `bool SkipsElement(IModelView, Entity) => false`, a default that leaves every other module as it is (extend, never break).
- **Every option** (a choice in the export dialog): every element is written; each option is an `IfcGroup` named "Set: Option" holding its elements (`IfcRelAssignsToGroup`), and each element's `Lapin_Intent` carries `designOptionSet`, `designOption` and `designOptionPrimary`. IFC4 has no design option entity; an `IfcGroup` is the plain IFC way of naming a set of elements, and other software shows it. Viewers will draw every option overlapping, which is why it is not the default. Lapin reading its own file back rebuilds the sets from the intent set.
- Lapin's own property sets never start with `Pset_`; nothing new is needed beyond the intent keys.
- DWG/DXF, PDF, the mesh exports (GLB, OBJ), Fragments and Speckle follow the view they are made from (so a chosen option), or the primary options when made from the whole model.
- A linked `.lapin` shows its primary options (a later stage may let the host view pick the link's option, like a link's own Visibility/Graphics).

## Making an option primary, accepting a set

- **Make primary** (`options.setPrimary {setId, optionId}`): views on Automatic, rooms, schedules and the IFC export follow at once, derived.
- **Accept** (`options.accept {setId, optionId?}`, one undo step): the chosen option (by default the primary) becomes the main model (its elements lose `optionId`, keeping their GlobalIds), the other options' elements are deleted, the set goes, and the views that named it go back to showing everything. Before accepting, Lapin saves a version ("Before accepting Kitchen layout") so the other options stay one Restore away (`project.saveVersion`, docs/versions.md).
- **Delete an option**: its elements are deleted with it (asked first); the set keeps the others.

## Making options quickly

- **Add to a set** (`options.add {ids, setId, copies?}`): the selected main-model elements move into the primary option; with `copies`, each other option gets a copy (new GlobalIds, joins and hosts as a copy makes them), Revit's "Add to set" then "Duplicate option".
- **Duplicate option** (`options.duplicate {setId, optionId, name}`): a new option holding a copy of every element of one, to change from there.
- **Move to option** and **Move to main model** on the right-click menu of a selection.

## What it covers from the request

- Floor plans: walls, doors, windows and rooms in options, joined to the main model's walls, rooms bounded per option, a plan per option on one sheet.
- Furniture layouts: furniture, casework and kitchens in options; the furniture schedules per option.
- Massing (LOD 200): Studio solids in options, the area and volume compared per option; with the urban module, the buildable volume checks per option (later).

## Stages

Each stage ends with its tests green, its user guide page (`docs/user/design-options.md` and `docs/user/ro/`), its scene in `scripts/user-docs/scenes.mjs`, the new strings in every language of `ui/src/i18n`, and the commands in the command catalogue (`node scripts/command-catalogue.mjs`).

- **O1. The model and the views.** The open module `options` (engine `Lapin.Options`, UI `ui/src/modules/options`): `LapinOptionSet`, `optionId`, `options.createSet`, `addOption`, `renameOption`, `deleteOption`, `setPrimary`, `assign {ids, optionId | null}`, `add`, `duplicate`; the view's choice and the `IViewElementFilter`; `IIfcExportFilter.SkipsElement`, so the IFC export writes the primary options only from the first day (otherwise it would write every option overlapping). Tests (`DesignOptionTests`): a set of two options; a plan shows the primary only; a view set to B shows B; moving into an option keeps the GlobalId; each command is one undo step; a door follows its wall's option; a main-model door in an option wall is refused.
- **O2. Keeping options apart.** `IElementCoexistence` and its users (joins, room bounds, cuts, attachments, clash). Tests: two walls of options A and B crossing do not join; each joins the main model's wall it meets; a room of option A is bounded by A's walls only; a main-model room takes the primary's walls; clash skips A × B.
- **O3. The interface.** Manage → Design options… (sets, options, primary, rename, delete, accept), the active-option chip, new elements into the active option, the edit scope fading the others, the view's Design options table in its properties, Move to option on the right-click menu. Tests: vitest for the dialog's model and the chip; a guide scene with two kitchen layouts.
- **O4. Schedules and comparison.** The schedule's option choice, the `option` and `optionSet` fields and facets, `options.compare` with the cost module's estimate when present. Tests: one schedule listing both options; the compare table's areas and volumes for a known model.
- **O5. IFC, every option.** The export dialog's choice, `IfcGroup` per option, the intent keys, read back by Lapin. Tests (`IfcCycleTests`): primary only writes no element of B; every option writes two groups; a cycle rebuilds the set with the same GlobalIds.
- **O6. Accepting.** `options.accept`, the version saved before it, delete option. Tests: accept keeps the primary's GlobalIds, deletes the others, removes the set, leaves a version whose Restore brings them back.
- **O7. Beyond.** Links (pick a linked file's option), components and apartment types in options, the Python package (`lapinbim`) and visual graph nodes from the catalogue, the urban module's checks per option.

## Open questions, with the recommended answers

1. **Open module or premium?** Recommended: open (`options`), in the `lapin` product, like `phases`. It is basic modelling, and Revit and Archicad have it in their base product.
2. **Can an element be in two options at once?** Recommended: no. One option at most, copies for the others (Revit's way). Shared parts belong to the main model.
3. **What does a main-model room see?** Recommended: the main model and the primary options, so its area is the current design's; a room in an option sees its own option.
4. **IFC by default?** Recommended: primary only; "every option as an IfcGroup" is a choice in the dialog.
5. **Save a version before accepting?** Recommended: yes, always, named after the set; it costs only the parts that change (versions share parts by hash).
6. **Options inside options?** Recommended: no. Sets are independent; two sets give the combinations (layout × massing) a view chooses from.
7. **Storeys per option (a taller ground floor in option B)?** Recommended: no, storeys stay the main model's. A different storey structure is a different project, or a version.
8. **The name?** Recommended: "Design options", the term Revit users and the forum already use.
9. **Which comes first after O1–O3: schedules (O4) or IFC with every option (O5)?** Recommended: schedules, since the request is about comparing layouts; the IFC export already writes the primary options from O1.
