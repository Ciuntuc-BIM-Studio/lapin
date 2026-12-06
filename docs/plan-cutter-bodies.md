# Cutter bodies

Decision 1233 (06.12.2026). Asked on the forum by a furniture designer: *"create an adj shelf group and when you insert it in assembly then it would cut shelf peg holes, similar to how doors and windows are inserted in wall"*. The user approved building it with the recommended answers below. It builds on the Parts editor (`docs/plan-parts-editor.md`, decision 1068), groups and components (`docs/groups.md`, `docs/components.md`) and Studio's live booleans (`docs/spec-studio.md`).

## 1. What it is

A **cutter** is a negative volume. A part's body can be one (`mode: "cutter"`), or a whole Studio solid or placed part can be marked one (`cutter: true`). A cutter takes its volume away from the other Studio solids and placed parts of **its assembly** that it reaches, as a door cuts its opening in its wall. The assembly is the group the cutter stands in; a component's instance is a group, so a component works the same way. Nothing outside the assembly is ever cut.

- **Derived, never stored.** The cut is a geometry filter (`Cutters.Apply`, called from `StudioModule.Apply`). It reads the group and its cutters through the tracking view, so the cut part is built again when the assembly moves, when a parameter changes, or when a cutter is added, changed or removed. Nothing is written on the part that is cut: it keeps its GlobalId, and a removed cutter gives the panel back.
- **Which parts.** By default a cutter cuts every body it reaches. `cutOnly` (ids) limits it to the parts chosen. `cutFilter` (a word) limits it to the bodies whose name, part name, material name or class contains that word. A part definition may carry its own `cutFilter`. Lapin's pin holes say `side`, so they never drill the bottom, the top or the back.
- **A ghost.** A cutter has no body of its own. The 3D view draws its edges as linework in orange (`Cutters.Color`, `#e8590c`), which can be picked and selected like any linework. Quantities, clashes, the model's mass, cut priorities and the IFC export leave it out. A placed part with both kinds of body (the adjustable shelf: a board and its pin holes) keeps its board as its body and draws its holes as the ghost. It loses its shared mesh, because the render item of an instance carries no linework.
- **IFC.** The IFC export asks the geometry with `CutOpenings: false`, so the cut part is written whole. Each (cutter body, cut body) pair becomes an `IfcOpeningElement` voiding it through `IfcRelVoidsElement`, with GlobalIds derived from the cutter's and the part's ids, the same at every export. A whole cutter is not written: it has no body. The hook is `IIfcElementVoids` (`Lapin.Platform/IfcSolids.cs`), which the export calls for every element (`IfcExport.ModuleVoids`).
- **Each command is one undo step**: `studio.setCutter`, `studio.insertInto`, `studio.placePart` with `into` or `with`, and `studio.addBuiltinPart`.
- **No upgrade.** Every new field is optional (`mode: "cutter"`, `follows`, `cutter`, `cutOnly`, `cutFilter`, `builtin`), so projects saved before open as they were, without an `IProjectUpgrade`.

## 2. Inserting into an assembly

A part parameter may be marked **`follows`**. When the placed part stands in a group, it takes the value of the parameter of the same key from the assembly's **host**: the first placed part of that group, by its order in the model, that follows nothing itself and has that parameter (`Parts.Followed`). The value is worked out on every ask and never stored. A value the placed part has of its own still wins. The source shows as `assembly` in `studio.partTree`.

A part with a cutter body or with a followed parameter is an **insert**:

- `studio.placePart {…, into: "auto"}` puts it into the placed part its point falls in, the smallest by its plan footprint among the parts there that are not inserts (`Cutters.HostAt`). This is how the Part tool places an insert, so a click inside a carcass inserts the shelf, as a click on a wall places a door. A click outside every carcass places it alone and says so.
- `studio.placePart {…, into: id}` inserts it into that part.
- `studio.insertInto {id, hostId}` inserts a part already placed: it takes the host's point, height, rotation, mirror and storey, and joins the host's group. When the host has no group, one is made round it, named "<host> assembly".
- `studio.placePart {…, with: [{typeId, values?}]}` places parts with the host and inserts them in the same step. The Library's kit uses it.

## 3. Commands and queries

| Command or query | Arguments |
|---|---|
| `studio.setCutter` | `{ids, cutter?: bool, cutOnly?: ids or null, cutFilter?: text or null}` for Studio solids and placed parts |
| `studio.insertInto` | `{id, hostId}` → `{id, hostId, groupId}` |
| `studio.placePart` | as before, and `into?: id or "auto"`, `with?: [{typeId, values?}]` → also `hostId`, `groupId`, `with` |
| `studio.addBuiltinPart` | `{key}` or `{keys}` → `{ids}`: Lapin's parts in the project, the ones added before (by their `builtin` key) or new ones |
| `studio.cutters` (query) | `{id}` → `{cutter, whole, bodies, assembly, cutOnly, cutFilter, partFilter, cuts, cutBy, candidates, follows}` |
| `studio.builtinParts` (query) | → `[{key, name, description, text}]`, the `.lapinpart` text of each |
| `studio.addPartBody`, `updatePartBody` | `mode` may be `cutter` |
| `studio.updatePartParam` | `changes.follows` |
| `studio.partPreview` | a cutter body carries `cutter: true` |

## 4. Lapin's parts (the Library)

`BuiltinParts` (Studio). Their numbers are indicative, after the 32 mm system: holes 5 mm across and 12 mm deep, 37 mm from the front and the back edges, 32 mm apart. The parts are kept in the engine and offered under **Library → From the libraries → Lapin** (`registerBuiltinEntries`, `ui/src/modules/studio/parts/builtinParts.ts`).

- **Cabinet carcass**: two sides, a bottom and a top between the sides, and a back set between the sides. `W`, `D`, `H`, `T` (panel thickness), `B` (back thickness).
- **Shelf pin holes**: a cutter. Two rows of holes up each side, from `First` above the bottom to `Last` under the top, every `Pitch`. Their count is the derived `Count = max(1; floor((H − First − Last) / Pitch) + 1)`. They are drilled from the sides' inner faces (`x = T` and `x = W − T`), `HoleDepth` deep, `SetF` and `SetB` from the edges; `BackRow` turns the back row off. `W`, `D`, `H`, `T`, `B` follow the carcass. It is one cutter body (a circle of diameter `Dia` on the side's plane) arrayed by a part step (`count`, `rows`, `levels`).
- **Adjustable shelf**: a board between the sides (`Gap` of clearance each side, stopping 2 mm short of the back) on four pins, with its pin holes. With **Full rows (32 mm system)** on, it drills the whole rows and sits on the hole nearest `ShelfZ`. The derived `PinZ` snaps to the pitch. With it off, it drills only its four holes, `Dia / 2` under the board.
- **Cabinet with adjustable shelf** (a kit in the Library): the carcass, placed with the adjustable shelf inserted, in one step.

## 5. The interface

- Parts editor: a body's **Operation** has **Cutter (cuts the assembly)**. The browser marks such a body *Cutter*.
- The Part tool inserts an insert into the carcass the click falls in and says so. **Library → From the libraries** has Lapin's three parts and the kit.
- Properties of a Studio solid or a placed part, **Cutter** section: a check box (*Make it a cutter* / *Cuts its assembly*; a part with cutter bodies says so instead), the assembly, **Cuts** (what it cuts now), **Only** (the parts of its assembly it may cut, each ticked), **Bodies named** (the filter word), **Cut by**, **Follows** (the values taken from the carcass) and **Insert into** (the carcasses an insert can go into).

## 6. Tests

`CutterBodyTests` (engine): pin holes drilled into both sides and nothing else; a carcass outside the assembly is not cut; the cutter has no body and no quantities; the holes follow the carcass's height and thickness; the cut moves and turns with the assembly; a cutter moved away or deleted gives the panels back; one undo step each, placing with its insert included; the adjustable shelf clicked into a carcass sits on the nearest hole and drills only its four pins when asked; any solid made a cutter, narrowed by its filter and by the parts chosen; IFC voids each cut side with an opening under the same GlobalIds at every export, and leaves the cutter out; a project saved and opened again is cut the same. UI: `cutterModel.test.ts` (the section's rules, `isInsert`, a cutter naming no body) and `builtinParts.test.ts`. The guide's scene `cutter-bodies` places the kit from the Library, shows the holes in both sides, makes the carcass taller with thicker panels, and photographs the shelf's Cutter section.

## 7. Left open

- **Native elements.** Only Studio solids and placed parts are cut, not walls, slabs or the furniture module's casework. Casework already drills nothing; a cutter in a group with a wall leaves the wall whole.
- **Nested assemblies.** Groups do not nest (`docs/groups.md`), so a shelf group cannot be put inside a cabinet group. The insert joins the carcass's group instead. Parts in parts (P4 of `docs/plan-studio-parametric.md`) would give a true nested assembly.
- **Moving the carcass alone** inside its group leaves the inserts where they were. They follow its sizes, not its place. Moving the group moves everything.
- **Hiding only the ghosts.** A whole cutter hides like any element (View → Hide). The cutter bodies of a part with a body of its own (the shelf's holes) have no switch of their own yet. A view setting, *Show cutters*, would be the next step.
- **Plans and sections** show the cut panels and draw nothing of the cutter. A dashed outline of the cutter in plan is not drawn.
- **Reading Lapin's IFC back** gives the panel as a reference voided by its openings; the cutter part is not rebuilt.
- The host is found by order in the group. Two carcasses in one group give an insert the first one's sizes.
