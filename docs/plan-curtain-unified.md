# Curtain walls extended: one grid vocabulary for cells, members, nested parts and faces: plan

Asked on the forum, topic 420 (Leo9idas, 08.12.2026): *"Curtain walls as the base for windows and doors"*, "one object to rule them all".

**Status: U0–U3 built 08.12.2026 (decisions 1810–1813, after decision 1690's plan); U4–U7 proposed.** The user's decision of 08.12.2026 (below) sets the direction: the curtain wall and the curtain system grow; the door and window engines stay as they are. The open questions of §9 take their recommended answers, the user's of 08.12.2026 (§9).

## 1. What was asked

Leo9idas, post 1: a window or a door is the same structure as a curtain wall at a smaller scale (a frame, divisions, a filling per cell), so almost every type could be a **preset of the curtain wall**: fixed, casement, awning and sliding windows, louvred windows, glazed doors, double doors, shopfront entrances. One parametric object, one editing workflow, custom types without waiting for a new object. Beyond his earlier curtain wall topics (380, 401) it would need:

- **panel types per cell**: glass, solid, louvre, operable sash, door leaf;
- **rotation and profile per member**: mullions, and also transoms and frames;
- **door and window behaviour**: hosted in a wall with an opening cut, sensible 2D symbols (swing arcs);
- **presets**: saved configurations, fitting the style manager for door and window styles (forum topic 313);
- **IFC by use**: the same object exported as IfcCurtainWall, IfcWindow or IfcDoor depending on its use.

He asks that it is not rushed, only that each curtain wall improvement goes this way, and offers test cases (the louvred window as the first preset).

Ionuț, post 2: complex façades too, Voronoi and lattice systems, green façades.

Leo9idas, post 3: mapping the grid onto the **faces and edges of a Studio solid**; **nested blocks or parts** placed relative to the curtain grid, as in forum topic 388 (sunshades and roller shutters).

## 2. What exists today (from the code, main at 4ed9ab15f)

### Curtain walls (`Lapin.Architecture/CurtainWalls.cs`, `CurtainCells.cs`, `CurtainGridEdits.cs`)

- **The type** (`CurtainSpec` on the `IfcCurtainWallType`): grids `U` and `V` (`CurtainGrid`, with named divisions since decisions 1320–1323), sections `Mullion` and `Transom`, an optional `Boundary` (decision 979, Archicad's boundary frames) and `EdgeRails` (decision 1094, Revit's storefront sill and head, with `Outside`), `Edge` on or off, panel thickness and kind, colours and materials.
- **A section** (`CurtainSection`): `Width`, `Depth`, an optional library or drawn `Profile` (decision 417), a `Place`, `Offset` across the plane, `Engage` (how far panels run in), `Outside`.
- **A member's place** (`MemberPlace`, report #128): `Rotate` (degrees), `Mirror`, `Across` (front, center, back), `Along` (start, center, end), `Dx`, `Dy`. It applies to plain members too (decision 1569, S5: a turned plain mullion is a fin).
- **Per member on the wall** (`memberStyles`, `architecture.setCurtainMembers`): a profile, `plain` or a place, by piece key (`mullion:3`, `transom:2:1`), by a further division (`division:b`) or by role (`mullion`, `transom`). The edge members are pieces of those two roles on the edge lines (`mullion:0`, the last line, the bottom and top levels), so they can be styled one by one, but:
  - the type dialog (`CurtainWallDialog.tsx`) shows **place fields for the mullion and the transom only**, not for `Boundary` or `EdgeRails`;
  - as read, `StyleOf` takes the type's section from `MemberOf(spec, role, line)`, that is the mullion's or the transom's, never `Boundary` or `EdgeRails`; the layout uses the boundary's width (`Up(i)`, `Across(j)`). So a boundary frame's own profile and place may not reach its body. Stage U0 pins this with a test, and fixes it if so.
  - There is **no role key for the boundary** (`edge` or `boundary`) to style all four sides at once.
- **Cells** (`CurtainCells`): a cell (`panel:i:j`) takes a **curtain panel type** (`IfcPlateType` holding a `CurtainPanelSpec`): kind `glass`, `solid`, `framed` (a frame round the cell and an infill) or `empty`; by key or for every cell (`setCurtainPanels`).
- **Doors and windows in cells** (report #133, forum topic 380, decision 1184): `addCurtainDoor` and `addCurtainWindow` put an **IfcDoor or IfcWindow of a joinery type** in a cell, aggregated under the wall and contained in its storey. It fills the cell (`fit`) or stands at its type's size (`align`, `offset`; a door `onSill`, a window `sill`), with a transom, mullions and the cell's panel round it where glass is left. `createCurtainDoorType` (one or two leaves, swing or sliding) and `createCurtainWindowType` (one or two lights, **any window operation**, louvres included since decision 1569) make types for it, marked `curtainWindow`. The body and the plan symbol (swing arcs) are the joinery's (`Openings.Placed`, `JoinerySymbols`), so the joinery engine already draws doors and windows inside curtain walls. `addCurtainWindow {typeId}` takes any window type with a spec, a louvre window type as well. No test covers a louvre window in a cell yet.
- **Hosted in a wall**: a curtain wall drawn in a wall cuts it (`r.Cutter(Class, 52, Envelope)`; a curved one between its ends too, decision 1165; under a drawn or roof boundary only up to it, decision 1495).
- **Generate, then unlock** (decisions 1174–1175, 1250–1253): stable labels for lines (`1…n`, `a1`, `b.1`), cells and members; edits that wait instead of disappearing; `GlobalId = Gid(wall, key)` for every part.
- **IFC**: the IfcCurtainWall has no body of its own; parts are IfcMember `MULLION` / `USERDEFINED TRANSOM`, IfcPlate `CURTAIN_PANEL`, the doors and windows as IfcDoor and IfcWindow.

### Curtain systems (`CurtainSystems.cs`, decisions 1460–1467, 1490–1493)

- `LapinCurtainSystem` and `LapinCurtainSystemType` (the same `CurtainSpec` plus `CurtainSystemSettings`: `Use` glazing, shading, pergola or screen; `Join` butt or stacked; `Grid` both, u or v; `Panel` glass, opaque or empty; `Louvre` angle; `Posts`, `PostEvery`). The same grid engine (`CurtainWalls.Axis`), keys `mullion:i.k`, `transom:j.k`, `panel:i:j`, `edge:e`, `hole:h:k`, `post:k`.
- **Cells** take only `glass`, `opaque` or `empty` (`setCurtainSystemPanels`): **not the curtain panel types** walls use.
- **Members**: `setCurtainSystemMembers` takes mullion and transom keys and roles; **not** `edge:e`, `hole:…` or `post:…`. The `Louvre` angle turns the transoms (`MemberPlace.Rotate`).
- **On a face** (S6, `addCurtainSystemOnFace`): an upward planar face of a roof, a slab or a Studio solid (at most 80°), its outline and holes copied once (`onFace` recorded, not followed).
- **IFC by use** (`IIfcExportKind`, decision 1461): IfcRoof, IfcShadingDevice LOUVER / AWNING / USERDEFINED PERGOLA, IfcCurtainWall USERDEFINED; parts IfcMember (LOUVRE, RAFTER), IfcBeam, IfcPlate, IfcColumn.

### Joinery (`Joinery.cs`, `LouvreBanks.cs`, `JoineryIfc.cs`)

- A window or door type is a `JoinerySpec`: `Columns`, `Rows`, `JoineryPanel`s each with an `Operation` (`WindowOperations`: fixed, side-hung, tilt-and-turn, hung, pivots, sliding, `louvre`, `louvre-fixed`; `DoorOperations`: swing, double-acting, sliding, folding, garage kinds, lift-slide, tilt-slide), per-mullion widths and meeting leaves (decision 466), a classification and plan symbols per LOD (decisions 943, 957). Component positions and per-position profiles are planned (`docs/plan-joinery-components.md`, decision 966).
- **Louvre banks** (decision 1569): `JoineryLouvre` (blade, width, thickness, overlap or count, angle, largest angle, operator, carriers) and `LouvreBanks`: `Layout(JoinerySpec, CellRect, angle?)` returns a `Bank` (count, pitch, tilt, each blade's pivot and true section); `Boxes(spec, panel, rect)` the carriers, blades and operator; `Cut(bank, pivot, z)` a blade's cut; `Plan` and `Elevation` the symbols; `Problem` and `Warning`. `Layout` reads only `spec.Louvre` and `spec.Frame.Offset` besides the rectangle, so another element can call it with a rectangle of its own.

### Around

- **Sunshades** (`Sunshades.cs`, decisions 348, 1199, 1624): IfcShadingDevice hosted on a door or window through its opening (`Openings.OpeningOf`), or along a wall; roller shutters (monobloc, on the façade, in the reveal). A curtain cell's window has no opening element, so as read a sunshade cannot be put on it (to be confirmed by a test in U5).
- **Studio parts** (`Lapin.Studio/Parts.cs`, the Parts editor, decision 1068): a part type with parameters and formulas, placed as `IfcBuildingElementProxy` instances (`studio.placePart`, inserted into a host by `into`). `studio` requires `core` and `drafting`; `architecture` requires only `core`.
- **Components** (`docs/components.md`): groups with `component` and `componentXf`, members kept equal by `Components.Settle`, GlobalIds kept.
- **Saved symbols** (`LapinSymbol`, `docs/plan-multiview-symbols.md`, decision 1022): 2D drawn once, placed in drafting views and on joinery types per LOD.
- **Studio domes and panelled shells** (`Lapin.Studio/Domes`, decision 1138, `docs/plan-studio-domes.md`): geodesic, Goldberg, ribbed, Schwedler, lamella, **Voronoi** and honeycomb nets on an ellipsoid cut by its base, made planar by construction or iteratively, with fill rules (glass, opaque, open, vent) and members, nodes and panels exported as IfcElementAssembly parts. S3 there proposes a shell from a SubD or Studio surface.
- **Hosting** (`docs/plan-hosting.md`, decision 1662, proposed): one platform service `IHosts` with modes Inside, At, Room and Free, followers once for every hosted element.

## 3. The user's decision (08.12.2026)

- **Extend the curtain wall's functions only.**
- **Do not change the door and window (joinery) engines**; at most improve them a little.
- **Windows and doors stay IfcWindow and IfcDoor** with their joinery configurator.

So the answer to "one object to rule them all" is **one grid vocabulary, not one object**: the curtain wall and the curtain system share cells, panel kinds, member roles and places, nested parts and presets; a cell may hold a joinery window or door, which stays the joinery's element. Leo's IFC-by-use point holds for the curtain elements themselves (§5); a window keeps being a window.

## 4. The design

### 4.1 A louvre bank as a cell panel kind

- `CurtainPanelSpec.Kind` gains **`louvre`** (fixed blades: a ventilation or screen panel), with an optional `Louvre` (a `JoineryLouvre`; null: its defaults). The curtain panel type (`IfcPlateType`) carries it, so a louvre panel is saved once and given to cells as any other.
- **The geometry is `LouvreBanks`'**, called, not changed: the cell's rectangle between its members' faces (`CellZ0`, `CellZ1` and the bay's chord, as a door's seat uses) becomes a `CellRect`; a small adapter builds the `JoinerySpec` `Layout` reads (`Louvre` = the panel's, `Frame.Offset` = the panel's offset across the wall) and calls `Layout`, `Boxes` (operation `louvre-fixed`, so no operator), `Cut` and `Bank.Section`. The boxes are mapped into the wall's frame as the joinery body of a curtain door is.
- **A trimmed cell** (under a gable, a clipped system cell): the bank is laid in the cell's bounding rectangle and each blade clipped to the outline; refused under 2 blades. `LouvreBanks.Problem`'s own rules (widths, counts, angles) apply; its "framed rectangular pane" rule does not, since the curtain members are the frame.
- **Curtain systems** take curtain panel types too (today glass, opaque or empty only): `setCurtainSystemPanels {keys, typeId}` beside `kind`, so the same louvre panel serves a sloped louvred roof.
- **Operable louvres stay windows**: a louvre window type in a cell (`addCurtainWindow` with a type whose panels are `louvre`), since a turning bank has an operator, a handle and a free area that schedules of windows read.
- **Rotation of all blades at once** on a turned grid: the system's `Louvre` angle (blades as members) stays for pergolas; the panel kind is for blades between carriers inside a cell. Both are said in the guide.

### 4.2 An operable sash in a cell

Two ways were compared:

| | A sash panel kind (`kind: sash`, an operation and a sash section on the panel type) | A curtain window in the cell (today's `addCurtainWindow`, forum 380) |
|---|---|---|
| Code | A second sash, glazing, hinge and symbol builder beside the joinery's, or a fake `JoinerySpec` per cell feeding `Joinery.Boxes` and `JoinerySymbols` | None new: the joinery builds it already |
| IFC | An IfcPlate that opens, which energy and FM tools do not count as a window | IfcWindow (OperationType, `Pset_WindowCommon`, U-value), aggregated under the IfcCurtainWall: what other programs expect for a vent |
| Schedules | A new kind of row | The window schedule as it is |
| Symbols | To be written | The joinery's, per LOD, with the user's symbols (decision 943) |

**Recommended: the curtain window.** What is missing is only the speed of a panel kind. So:

- The cells dialog gets **Sash** and **Louvre (operable)** beside Glass, Solid, Framed, Empty, Louvre, Door, Window: a click puts a curtain window that **fills the cell** (`fit: true`) of a one-light curtain window type of that operation, made once and reused (`createCurtainWindowType {lights: 1, operation}`, the type found again by its operation and frame section).
- A **light of any window type** can be the cell's window: `architecture.curtainWindowFromLight {typeId, col, row}` → a one-light curtain window type copied from that panel (its operation, sash, glazing build-up, louvre settings, profile system), a new `JoinerySpec` written as data, so no joinery code changes.
- Curtain systems keep holding no doors; a vent in sloped glazing is a later question (§9, question 7).

### 4.3 Rotation and profile on every member role

What `MemberPlace` and `memberStyles` already allow covers mullions and transoms, one by one or by role. What is added:

- **The boundary frames**: the type dialog's place fields for `Boundary` and `EdgeRails` (the record already parses `place` on them); `StyleOf` reads the boundary's or edge rails' section and place for an edge piece (U0's fix, if the test confirms the gap); role keys **`boundary`** (the end mullions and, without edge rails, the bottom and top members), **`sill`** and **`head`** (the bottom and top members) for `setCurtainMembers`, besides the piece keys that work today.
- **Curtain systems**: `setCurtainSystemMembers` takes `edge:e`, `hole:h:k`, `post:…` and the roles `edge` and `post` (their sections become `CurtainSection`s with a place), so a system's boundary frame can be a turned channel and its posts a profile.
- **An angle per element** (Leo's "rotation parameter" from topic 408, left in decision 1569): `louvre` on the curtain wall element turns every transom (or mullion: `louvreOn: transom | mullion`) by that angle over the type's place, as the system's `Louvre` does; drawn and counted the same (the open area ratio of systems, `Lapin_CurtainSystemParts`, for walls as `Lapin_CurtainWallParts.OpenAreaRatio`).
- **Profiles**: every role takes a library or drawn profile (decision 417), as mullions do now. A member type shared between walls (IfcMemberType, `docs/plan-curtain-unlock.md` stage 2) stays there.

### 4.4 Presets both ways

- **Curtain panel types and curtain types** exist and travel through the type library. Added:
  - **cell defaults on the type**: `CurtainSpec.cells`, a list of `{at, panel? (a panel type), fill? {door | window type, fit, align, sill}}`, where `at` names a cell by anchored labels (`{bay: {from: start | end | middle, index}, row: {from: base | top, index}}`), so "the middle bay of the bottom row is a double door" or "the top row is louvres" survives any length. A wall's own `panelTypes` and fills win over the type's; a cell the anchors no longer find is skipped and said, as waiting edits are. Doors and windows from type defaults are real IfcDoor and IfcWindow elements kept in step by the type (made, moved to their cell, removed when the default goes), with GlobalIds derived from the wall id and the default's index, so they stay stable.
  - **shipped presets** (indicative): Shopfront with a double door, Shopfront with a single door and sidelights, Ribbon window with vents, Louvred screen, Louvred window panel (Leo's first test case: a one-bay curtain wall with a louvre panel under a fixed light), Glazed entrance with a transom light.
- **A window type from a curtain layout** (`architecture.curtainToWindowType {id, keys?}`): the chosen cells (a rectangle of them, or the whole wall) written as a `JoinerySpec`: `Columns` and `Rows` from the bay widths and row heights, `mullions` and `transoms` widths per boundary (decision 466), the frame from the boundary section (its library profile as `FrameSection`), panels from the cells (glass → `fixed`, a curtain window → its light's operation, a door → its leaf, louvre → `louvre-fixed` with the panel's `JoineryLouvre`, solid → a fixed panel with an opaque infill). What a window type cannot hold (turned members, per-member profiles, offsets across, trimmed cells) is listed in the result and left out. A snapshot, not a link (§9, question 6).
- **A curtain type from a window type** (`architecture.windowToCurtainType {typeId}`): the reverse, columns and rows as a list division, frame and mullion sizes as sections, fixed panes as glass cells, sashes as curtain windows of one-light types (4.2) in the type's cell defaults.
- **The style manager** (decision 943) lists curtain types under the category *curtain-wall* it already has, so Leo's "presets in the Style Manager" are the same list.

### 4.5 Nested parts in cells and on grid nodes

Forum topic 388's shutters and sunshades, fins, planters, signs, brackets: an element placed relative to the grid, following it.

- **Two ways**:
  - **one element hosted on the grid** (a roller shutter over one cell, a sign): a fifth host mode **Grid** in `IHosts` (`docs/plan-hosting.md`): `host` (the curtain wall or system), `gridAt` (a cell key `panel:i:j`, a node key `node:<u label>:<v label>`, or a member key), `anchor` (a corner, an edge's middle, the centre of the cell or node), `du`, `dv` (in the grid's plane), `dn` (out of it), `turn`. Its module places it in the frame the architecture module answers for that key; it follows moves, divisions and merges by the key, waits (kept, said) when the key goes, and is let go where it is when the host is deleted, as the hosting plan says.
  - **a rule that repeats** (a fin on every node of row 2, a shutter over every cell of the top row): `nested` on the type or the wall, `{id, what: {part | symbol | sunshade type}, where: {cells | nodes | members, filter: rows, bays, every n-th, keys}, anchor, du, dv, dn, turn, fit: none | width | height | both}`. Each copy is a piece keyed `nest:<rule id>:<cell or node key>`, with `GlobalId = Gid(wall, key)` as panels have, so a copy keeps its id while its cell stays; `fit` binds the part's `W` and `H` parameters (when it has them) to the cell's clear width and height.
- **What can be nested**:
  - a **Studio part** (its parameters, formulas and IFC class);
  - a **component** (its members' bodies at the cell's frame; components keep `Components.Settle` for their own edits);
  - a **saved symbol** (2D only: drawn in elevations and sections of the wall, as an annotation of the cell);
  - a **sunshade type** (shutters, roller shutters, canopies, fins): sunshades learn the cell's rectangle as their opening (U5), so forum 388's roller shutter stands over a curtain cell or a curtain window.
- **No module dependency**: `architecture` does not require `studio`. A platform service `ITypeBodies` (new, in `Lapin.Platform`) answers "the body and plan items of type T with these values in this frame" for the classes a module registers: Studio for part types, architecture for its own (sunshade types), the platform for components. The curtain wall asks it for each nested piece; an edition without Studio lists a Studio part as unavailable instead of failing.
- **Stable**: nested pieces derive from the rule and the keys on every build (never stored), as panels do; a hosted element keeps its own GlobalId whatever the grid does.

### 4.6 A grid on Studio faces

- **Planar faces, up to 80°**: the curtain system's S6 (`addCurtainSystemOnFace`), built, copied once. Following the face live is its question 6, still open.
- **Planar vertical faces** (new): `architecture.addCurtainWallOnFace {hostId, x, y, z}`: a vertical planar face of a Studio solid (or a wall's face, a mass's side) becomes a curtain wall: the axis along the face's bottom edge, its height and its outline as the wall's drawn boundary (`Profiled`, as gables have), holes as cells left out. Copied once, as S6.
- **Edges**: a face's edges named as the boundary members' keys (`edge:e`), so Leo's "faces and edges" map to the boundary frame and its per-edge styles (4.3).
- **Curved faces**: not the curtain wall's or system's engine, whose cells are planar by construction. A curved Studio surface is panelled by **Studio's panelled shells** (decision 1138; `docs/plan-studio-domes.md` S3, "a shell from a SubD or Studio surface", with its planarity correction and report). They meet through the shared vocabulary, not shared code: the dome's fill kinds become `CurtainPanelSpec` kinds (glass, solid, empty, louvre, planted), its members take `CurtainSection` with a place, and its cells can hold nested parts by the same `nested` rule (keys `cell:<id>`, `node:<id>`). The dome stays in Studio, IfcElementAssembly on export.
- **Voronoi, diagrid, hexagonal and other lattices on planar façades**: a **net** choice on the curtain wall and system types, `net: grid (today) | diagrid | hex | voronoi`, with the 2D net generator in `Lapin.Geometry` (shared with Studio's domes, whose Voronoi seeding, relaxation and deterministic generator move there), clipped to the boundary. A non-grid net has members of role `member` along cell edges and cells keyed by seed (`cell:k`), nodes by their cell triple; `memberStyles`, panel types and nested rules work by those keys. Changing the seed count renames cells, which the dialog says before it does. Planar cells need no correction.
- **Green façades**: a panel kind **`planted`** (a modular living-wall panel: a tray of substrate and vegetation of a given depth, or a cable or mesh trellis across the cell, with a material "vegetation"), and **planters as nested parts** on nodes or rows. Plants from the garden extension (`docs/plan-garden.md`) only through a hook it fills; the open `architecture` module ships no plant library.

## 5. The IFC mapping

| What | Exported as |
|---|---|
| A curtain wall | IfcCurtainWall, as today; with a type `use: shading` (a vertical louvre or fin screen, new and optional) IfcShadingDevice LOUVER through `IIfcExportKind`, as systems do |
| A curtain system | by its `use`, as built (decision 1461) |
| A window in a cell (sash, operable louvre, a light of a window type) | IfcWindow of its IfcWindowType, aggregated under the curtain element and contained in its storey, as today |
| A door in a cell | IfcDoor, as today |
| A fixed louvre panel | its blades IfcMember `USERDEFINED` "LOUVRE", its carriers IfcMember `MEMBER`, parts of the curtain element, GlobalIds from the cell key (`panel:i:j:blade:n`); `Lapin_Louvre` on the cell's panel type (as the window's) |
| A planted panel | IfcPlate `USERDEFINED` "LIVINGWALL" with its material layers; a trellis IfcMember `USERDEFINED` "TRELLIS" |
| A nested piece of a rule | its own class (a Studio part's IFC class, IfcShadingDevice for a sunshade type), aggregated under the curtain element, GlobalId from the wall and the piece key |
| An element hosted on the grid | its own class and GlobalId, contained in the storey, related to the curtain element as the hosting plan says for At (`IfcRelConnectsElements` "Mounted on") |
| A non-grid net | members IfcMember `MEMBER`, cells IfcPlate `CURTAIN_PANEL`, as today's parts |
| A window type made from a curtain layout | an ordinary IfcWindowType: nothing says where it came from but `Lapin_Intent` (`FromCurtainType`) |

Design intent (`Lapin_Intent` on the type): cell defaults, nested rules, net and seed, so Lapin and BubbleBIM read a file back as it went. Import keeps the fidelity rule: a foreign curtain wall is recognised by its parts within 1 mm, nested pieces and louvre blades included, or stays a reference.

## 6. Drawings and quantities

- **Made by the engine from the parts** (the standing principle):
  - louvre panels in plan through `LouvreBanks.Cut` at LOD 300 (the cut blade's true section) and two lines at LOD 200, as louvred windows; in elevation the carriers and blade edges (`LouvreBanks.Elevation`'s strokes, mapped); in sections the blades' true sections, since sections cut the body;
  - windows and doors in cells keep the joinery's symbols;
  - nested pieces draw from their own plan items and bodies (a part's symbol per LOD when it has one); saved symbols only in elevations and sections;
  - non-grid nets as their members' footprints and cut outlines.
- **Visibility / Graphics** subcategories of curtain walls and systems gain **louvres**, **nested** and **planting**, beside members, panels, posts and boundary.
- **Quantities**:
  - `Lapin_CurtainWallParts` and `Lapin_CurtainSystemParts` gain louvre panels (count, blades, blade length, area, free area by `Bank.Gap`), planted area, nested pieces by kind (count), members per role and profile with the boundary's own;
  - a nested Studio part or sunshade keeps its own quantities, listed in its own schedules;
  - a window or door in a cell stays in the window and door schedules.

## 7. Stages

Each stage writes its tests first and leaves every existing curtain wall and system test unchanged (bodies, keys and GlobalIds byte for byte for projects without the new fields: extend, never break, no project upgrade).

| Stage | What | Tests |
|---|---|---|
| **U0** | What exists, pinned: a louvre window type in a cell (`addCurtainWindow`), a boundary frame with its own profile and place, a sunshade on a curtain window; fix `StyleOf` for boundary and edge rail pieces if the test shows the gap | a 1.2 × 2.4 m one-bay curtain wall with `louvre-window` filling its lower cell: IfcWindow with OTHEROPERATION and `Lapin_Joinery` PanelOperations LOUVRE, its blades in 3D; a type with a mullion profile and a different `Boundary` profile: the end members' bodies carry the boundary's outline; a sunshade put on a curtain window: refused today (the test is turned round in U5) |
| **U1** | Rotation and profile on every role: boundary and edge rails' place fields in **Curtain walls…**; role keys `boundary`, `sill`, `head`; systems' `edge`, `hole`, `post` keys and roles; the element's `louvre` angle on curtain walls; the open area ratio for walls | a boundary turned 90° makes the end members' width and depth swap; `setCurtainMembers {keys: [boundary], place: {rotate: 15}}` turns the four sides, a key on one side wins over the role; a system `edge:2` takes a channel profile; a wall with `louvre: 30` on its transoms: each transom body turned 30°, open area ratio as the system's formula; every `CurtainWall*` and `CurtainSystem*` test unchanged |
| **U2** | Louvre panel kind (`CurtainPanelSpec.Kind = louvre`, `JoineryLouvre`), the adapter over `LouvreBanks`, trimmed cells; curtain systems take panel types; drawings and quantities; the cells dialog's Louvre choice with the engine's read-out (blade count, free area) | a 1.0 × 1.2 m cell with 152 mm glass blades and 12 mm overlap: the blade count and pivots equal `LouvreBanks.Layout` for the same rectangle; plan at LOD 300 cuts one blade through its section; IFC blades `USERDEFINED LOUVRE` with GlobalIds stable after a mullion move elsewhere; a gable cell clips its top blades; a system cell takes the same panel type; `LouvreBanks` and every joinery test unchanged |
| **U3** | Sash and operable louvre in the cells dialog (curtain windows filling the cell, types made once and reused); `curtainWindowFromLight` | Sash in two cells makes one window type and two IfcWindows filling them; a light taken from a two-light tilt-and-turn type gives a one-light type with the same sash and glazing; a moved grid line resizes the windows (fit) |
| **U4** | Presets both ways: cell defaults on the type with anchored cell names; shipped presets (indicative); `curtainToWindowType` and `windowToCurtainType`; the style manager lists curtain types | a shopfront type with a double door in the middle bay: three walls of 6, 7.5 and 9 m each get the door in their middle bay, GlobalIds kept when the wall lengthens; a wall's own panel in a cell beats the type's default; a 3-bay, 2-row curtain layout with one sash becomes a window type with three columns, two rows and the sash's operation, its frame from the boundary, the dropped settings listed; the reverse of a W-10 type gives a curtain type whose wall rebuilds the same columns |
| **U5** | Nested parts: the Grid host mode in `IHosts` (with the hosting plan's H1), `nested` rules on types and walls, `ITypeBodies` answered by Studio, architecture and components; sunshades on a cell or a curtain window; the cells dialog's **Nested…** list; drawings and quantities | a fin part on every node of row 1 of a 5-bay wall: 6 pieces keyed `nest:f:node:…`, GlobalIds unchanged after the top row moves; a roller shutter over cell `panel:2:1` moves with a moved mullion and waits when its cell is merged away; a part with `W`, `H` and `fit: both` takes the cell's clear size; an edition without Studio lists the part as unavailable; IFC: nested pieces aggregated with their own classes |
| **U6** | Curtain walls on vertical Studio faces (`addCurtainWallOnFace`), edges as boundary keys; the dome's fill kinds and member sections on the shared vocabulary (Studio side, its own stage list) | a 6 × 3 m vertical face with a window hole gives a wall of that length and height and no cells in the hole; a face with a sloped top gives a gable boundary; the dome tests unchanged |
| **U7** | Nets: diagrid, hex, Voronoi on planar curtain walls and systems (the generator moved to `Lapin.Geometry`, shared with domes); the `planted` panel kind; guide pages and scenes | a 9 × 6 m diagrid at 1.5 m: member count and lengths by formula; Voronoi of 40 seeds with seed 7: the same cells on two runs, every cell planar and inside the boundary, areas summing to the boundary's less the members; a planted panel's layers in quantities; the dome's Voronoi gives the same cells as before the move |

U0 to U3 (about 4 days) answer the cells and members points of the topic; U4 (about 3 days) the presets; U5 (about 4 days, after the hosting plan's H1) the nested parts and topic 388; U6 and U7 (about 5 days) the faces, lattices and green façades. Each stage updates the user guide's curtain wall pages (`docs/user`, `docs/user/ro`) and their scenes in `scripts/user-docs/scenes.mjs`, and puts its new strings in every language of `ui/src/i18n`.

## 8. What stays as it is

- `Joinery.cs`, `JoinerySymbols.cs`, `LouvreBanks.cs` and the joinery configurator: called, never changed in behaviour. The only joinery-side additions are data written through existing paths (`Openings.CreateType` with a spec made from a curtain layout) and the style manager listing curtain types it already classifies.
- Windows and doors placed in walls stay the joinery's elements; a curtain wall never exports as IfcWindow or IfcDoor.

## 9. Open questions, with recommended answers

**The user's answers (08.12.2026): every question takes its recommended answer.** The operable sash is a curtain window filling its cell (1); fixed louvres are a panel kind, operable louvres a window (2); nested parts both ways (3), aggregated under the curtain element (4); `use: shading` optional (5); the window type made from a curtain layout a snapshot (6); vents in sloped glazing later (7); a grid on a face copied once (8); lattices in the curtain grid engine for planar façades (9); the `planted` panel kind and planters as nested parts (10); the open `architecture` module (11).

1. **An operable sash: a panel kind, or a curtain window in the cell?** Recommended: the **curtain window** (4.2): no second sash builder, IfcWindow in IFC and schedules, and the cells dialog makes it as fast as a panel kind.
2. **A louvre bank: a panel kind, or a window?** Recommended: **fixed louvres as a panel kind** (U2; a screen or a ventilation panel is part of the façade), **operable louvres as a window** (they open, have an operator and belong in the window schedule).
3. **Nested parts: hosted elements, rules, or both?** Recommended: **both**: rules for repetition (pieces derived, never stored), a Grid host mode for one-off elements; both keyed by the grid's labels.
4. **A nested piece in IFC: a part of the curtain element, or its own element beside it?** Recommended: a rule's pieces **aggregated under the curtain element** with their own class; a hosted element its own element related as the hosting plan's At mode.
5. **IFC by use for curtain walls: add `use: shading` for vertical louvre and fin screens?** Recommended: **yes, optional on the type**, default `facade` (IfcCurtainWall), as curtain systems do; never IfcWindow or IfcDoor (the user's decision).
6. **A window type made from a curtain layout: a snapshot or a live link?** Recommended: a **snapshot** (the window type is the joinery's from then on); `Lapin_Intent` names its origin, and the command can be run again to make a new one.
7. **Vents in sloped glazing (curtain systems)**: a roof window in a system cell? Recommended: **later**, with the dome's vents (IfcWindow SKYLIGHT, decision 1138 S2), sharing one path.
8. **A grid on a face, copied once or following it?** Recommended: **copied once** first (as S6), following later together with S6's question 6.
9. **Lattices: in the curtain grid engine, or only in Studio?** Recommended: **in the curtain grid engine for planar façades**, with the net generator in `Lapin.Geometry` shared with Studio's domes; curved surfaces stay Studio's panelled shells.
10. **Green façades: a panel kind, nested planters, or a module of their own?** Recommended: the **`planted` panel kind and planters as nested parts** in `architecture`; plants only through the garden extension's hook.
11. **Where it lives**: recommended the open **`architecture`** module (curtain walls, systems and sunshades are there), Studio parts through the platform's `ITypeBodies`, so no module requires another it does not today.

## 10. What was built (U0–U3, 08.12.2026)

Tests first, in `engine/tests/Lapin.Engine.Tests/CurtainUnifiedTests.cs` (14 cases); every existing `CurtainWall*`, `CurtainSystem*`, louvre, joinery, sunshade and IFC export test passes unchanged, keys and GlobalIds as they were. No project upgrade: a project without the new fields builds byte for byte as before.

- **U0.** A louvre window type fills a cell of a one-bay 1.2 × 2.4 m wall: an IfcWindow, OTHEROPERATION, `PanelOperations` LOUVRE, its blades in 3D (the joinery's, unchanged). **The gap was confirmed and fixed**: `CurtainWalls.StyleOf` took the mullion's or transom's section for the end, bottom and top members, so a boundary's own profile and place never reached their bodies (the layout already used its width). A piece now knows its `Side` (start, end, bottom, top) and takes `Boundary`'s or `EdgeRails`' section and place. A sunshade on a curtain window is refused ("The window is in no wall."), pinned until U5.
- **U1.** Boundary and edge rails' place and profile in **Curtain walls…**; role keys `boundary`, `sill`, `head` for `setCurtainMembers` (piece key > its line > division > sill/head > boundary > role); `curtainMembers` says each piece's `side`. Curtain systems: `setCurtainSystemMembers` takes `edge:e`, `hole:h:k`, `post:…` and the roles `edge`, `post`; a styled boundary member is swept along its band's middle line, a styled post is its profile up from the floor (only a member's own style does this: a system type's `Boundary` profile stays as drawn before). A curtain wall's own `louvre` angle (`updateCurtainWall {louvre, louvreOn: transom | mullion}`) turns its inner transoms or mullions over the type's place; `Lapin_CurtainWallParts.OpenAreaRatio` by the system's formula, given once the wall has an angle, open cells or louvre panels.
- **U2.** `CurtainPanelSpec.Kind = louvre` with a `JoineryLouvre` (`CurtainLouvres.cs`, the adapter: a `JoinerySpec` with one `louvre-fixed` pane, `LouvreBanks.Layout`, `Bank.Section`, `Cut`, called, not changed). A trimmed cell lays the bank in its bounding rectangle and cuts each blade to where its whole section is inside; fewer than two blades are refused. Parts `panel:i:j:blade:n` (IfcMember USERDEFINED LOUVRE) and `panel:i:j:carrier:0|1` (IfcMember MEMBER), GlobalIds from the key. Plan: the cut blade's true section at LOD 300, two lines below. Quantities: `LouvrePanels`, `LouvreBlades`, `LouvreBladeLength`, `LouvreBladeArea`, `LouvreFreeArea` (by `Bank.Gap`); louvre panels are not counted as glass. `curtainCells` gives each louvre cell its read-out. Curtain systems take curtain panel types (`setCurtainSystemPanels {typeId}`), the same louvre panel up a slope.
- **U3.** **Sash** and **Louvre (operable)** in the cells dialog: `addCurtainWindow {window: {lights: 1, operation, reuse: true}, fit: true}`, the type found again by its lights, operation and frame section (`curtainSash`). `architecture.curtainWindowFromLight {typeId, col, row, id?, keys?}`: a one-light curtain window type copied from that light (operation, sash, glazing, louvres, profile system, frame at offset 0), `fromLight` recorded; with a wall and cells, placed filling them in the same undo step.

**Not done in these stages:** louvre panels' own elevation strokes (elevations draw their bodies), Visibility / Graphics subcategories for louvres (curtain walls have no subcategories yet), `Lapin_Louvre` on the IfcPlateType, and the curtain systems' interface for panel types and boundary/post styles (the commands exist; the system dialog has no cell or member picker yet).
