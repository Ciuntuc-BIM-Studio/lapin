# Views, sets and the joinery's details: plan

Asked on 25.10.2026 (pending decisions 125–127). Three pieces, in the order they are built:

1. **Duplicating** levels, floor plans, sections, elevations, 3D views and sheets, and a new level of the project browser: **sets** that group the drawings by their parameters.
2. The **joinery configurator** shows and configures the plan, the section and the opening symbols (the makers' convention, DIN 1356), and the model's plans and elevations draw them.
3. **Reveals, sills and surrounds**: the openings finish the wall around them; windows and doors get their interior sill, exterior sill, surround and threshold.

Corner windows (one window round an L corner, a leg in each wall; forum topic 677) have their own plan: `docs/plan-corner-windows.md`.

The user's answers (25.10.2026): a level duplicates with everything on it (an empty variant too); the browser groups by sets with a filter on parameters; 3D views are saved with their camera; a 2D view duplicates with or without its detailing.

## 1. Duplicating and the browser's sets

### Engine

- `view.duplicate {id, withDetailing}`: a new `LapinView` with the source's attributes (kind, storey, cut height, range, scale, direction, line, depth, hidden lines, graphics or graphics set, hidden elements, linework edits, discipline), named "<name> copy" ("copy 2"…). The implicit plan of a storey (`plan:<storeyId>`) duplicates as a real plan view. With detailing, every `IfcAnnotation` of the source view (dimensions, texts, tags, drafted shapes) is copied with `viewId` set to the new view.
- `sheet.duplicate {id}`: paper, orientation and title block copied, the next free number, no viewports (a view sits on one sheet).
- `storey.duplicate {id, withContents = true}`: a new storey **inserted right above the source**, with its height; the storeys above move up by that height (their elements follow, their heights being relative). With contents, every element contained in the source is copied (`Placement.Copy`, the identity transform), with what it hosts and aggregates, and contained in the new storey; the joins between copied walls are made again from the originals' joins. GlobalIds are new.
- **3D views** become views of kind `3d`: `camera` (azimuth, pitch, distance, target, ortho), hidden elements, graphics or graphics set. `{3D}` stays as it is (its settings on the project, addressed as "3d"); `view.create {kind: "3d"}` and `view.duplicate` of "3d" make saved ones; `view.setCamera {id, camera}` stores the camera.
- **Discipline**: an attribute of views and sheets (`discipline`: Architecture, Structure, MEP, or any text), editable in the properties panel; new views and sheets take the discipline of the set they are made in, else Architecture.
- **Sets**: on the project, `browserSets`: `[{id, name, filter}]`, where the filter is `{disciplines?, kinds?, storeys?, scales?, phases?, nameContains?, params?: {name: value}}` (every given field must match; a set without a filter takes everything). Commands `browser.setSet` (add or change), `browser.removeSet`, `browser.moveSet`. A project without sets reads as the three defaults (Architecture, Structure, MEP by discipline). Views and sheets no set takes go under "Other". Saved in `.lapin` with the project entity.

### Interface

- The project browser: Levels first, as now; then one group per set, each with Floor plans, Sections, Elevations, 3D views, Sheets and Schedules inside, counted; "Other" last when needed. A set's "+" buttons make views in its discipline. Collapsed groups are remembered per project in the browser's storage (a per-viewer convenience).
- Duplicate buttons beside the delete one: a view (two: settings, with detailing), a sheet, a level (with contents; alt: empty), a 3D view ("save the current view as").
- "Organize…" at the top of the browser: the sets dialog (name, filter fields, order, remove).
- A saved 3D view opens with its camera; "Update camera" writes the current one.

### Tests

Engine: duplicates carry their attributes and (with detailing) their annotations; the implicit plan duplicates as a real plan; a sheet's copy has the next number and no viewports; a storey duplicated with contents has the same elements, joined alike, on the new level, the storeys above moved up; undo takes it all back; a 3D view keeps its camera; sets and disciplines round-trip through the package. Interface: the set filter (vitest).

## 2. The joinery's drawings

The engine already has the old Lapin's symbol engine (`JoinerySymbols`: plan, elevation from inside or outside with the makers' or DIN 1356 convention, section; `docs/simboluri-tamplarie.md`), used by the schedule's cards only.

- The configurator shows the engine's drawings: elevation (inside, with the convention), plan and section, as the type is edited (the preview query returns their strokes).
- The convention (handle / hinge) and the hardware (hinges and handles drawn) are project settings (`joinerySymbols` on the project), set in the configurator, applied in the configurator, the plans, the elevations and the schedule.
- The model's plans draw the window and door symbols from `JoinerySymbols.Plan` (today a simpler symbol: leaves and arcs, frame and the double glass line); the elevations draw the opening marks over the joinery (seen from outside, mirrored, dashed where the sash opens away), as an annotation layer the view can switch off.
- Per panel, the operation list stays the configurator's (fixed, side-hung left/right, tilt-and-turn, bottom-hung, top-hung, sliding, folding; doors: single, double, sliding, folding, double-acting), as the makers name them.

## 3. Reveals, sills, surrounds, thresholds

New fields of the joinery type (the configurator, a "Details" group), each a part of the door's or window's geometry with its material, so it shows in 3D, is cut in plan and section, and is measured:

- **Reveal finish** (`reveal`): a skin on the opening's jambs and head (and the sill side of a door), thickness (15 mm) and material; **default: the wall's exterior finish**, the last layer of its type (the layer on the exterior face), or none when the wall has one layer. On the interior side the same, or its own material.
- **Interior sill** (`sillInside`, "glaf"): a board on the inside, projecting past the wall face (30 mm), thickness (20 mm), material.
- **Exterior sill** (`sillOutside`, "solbanc"): a board on the outside, projecting (40 mm), thickness, slope (5°), material; with a drip.
- **Surround** (`surround`, "ancadrament"): a band on the facade around the opening, width (80 mm), projection (20 mm), material; optionally only the jambs and the head.
- **Threshold** (`threshold`, doors): a strip in the opening at floor level, height, material.

Defaults are per type; each field can be off. The schedule's section symbol draws the sills. Plans draw them seen under the cut (GitHub issue #153, `JoinerySymbols.SillsPlan`, in `Openings.Symbol`): at LOD 300 and up each detailed sill from the frame's face to its front edge, the opening's width within the wall and its overhang past the face (the plain boards it replaces left out), at the symbol pen; a type's `sillsInPlan` (configurator: **Sills drawn in plan at LOD 200**) draws them, or the plain boards, at LOD 200 too; curved walls keep the plain boards as before. The parts carry their material and area in the quantities. IFC: parts of the door or window (`IfcBuildingElementPart` under the fill), with their materials.

## 4. Per-mullion widths and meeting leaves (decision 466): the API

Engine done; the configurator's interface still to do. All fields optional; a type without them builds and exports as before.

Spec (`JoinerySpec`, JSON names):

- `mullions: (number | null)[]`: one entry per column boundary, left to right (length `columns.length − 1`; missing entries count as null). `null`: `frame.mullion`; `0`: no mullion, the panels meet; else metres (0–1). The UI keeps the list in step when it adds, removes or reorders columns (a mirror reverses it in the engine).
- `transoms: (number | null)[]`: the same for row boundaries, bottom up.
- `meeting: { kind, active, width?, thickness?, bolts }` or absent:
  - `kind`: `"butt" | "rebated" | "astragal"` (default `"rebated"`).
  - `active`: `"left" | "right"` (default `"right"`): the leaf that opens first and has the handle; left/right as the operations name hands ("left" is the leaf hinged on the left, `swing-left`).
  - `width`: a rebate's overlap (default 0.014) or an astragal's face (default 0.045), metres, over 0 and up to 0.12.
  - `thickness`: an astragal's thickness (default 0.012), over 0 and up to 0.04.
  - `bolts`: flush bolts on the passive leaf (default `true`).
  - One setting for every pair of the type. Absent: a pair meets butt and both leaves keep their handles (old behaviour), so when the UI sets a mullion between two leaves to 0 it should also set `meeting` from `defaultMeeting`.
- A pair is two leaves side by side over a boundary whose mullion is 0, the left one `swing-left`/`double-acting-left`, the right one `swing-right`/`double-acting-right`. Double-acting pairs always meet butt; frameless glass has no pairs.

Catalog (`catalogs['architecture.joinery']`):

- `doorPresets.double`: a double door spec (1500 × 2100, two 700 leaves, `mullions: [0]`, rebated, right active).
- `meetingKinds`: `["butt", "rebated", "astragal"]`.
- `defaultMeeting`: `{ kind: "rebated", active: "right", width: 0.014, thickness: 0.012, bolts: true, astragalWidth: 0.045 }` (`astragalWidth`: the width to offer when the user picks "astragal" and has not typed one; or leave `width` out and the engine uses it).

Preview (`architecture.joineryPreview`), in `grid` besides `inner`, `cols`, `rows`:

- `mullions: number[]`: each column boundary's effective mullion width (0 where none), so the elevation overlay can pick a mullion at `cols[i].B .. cols[i + 1].A`.
- `transoms: number[]`: each row boundary's.
- `meetings: boolean[]`: per column boundary, whether two leaves meet there.
- `pairs: [{ boundary, active, passive, kind }]`: `active`/`passive` are column indices, `kind` the effective one ("butt" for double-acting or without a setting).
- `boxes` carry the rebate lips and the astragal (role `leaf`) and the bolts (role `hardware`); `drawings` the bolts in the elevation with hardware and the astragal seen from inside.

## 5. Door and window styles: classification and representations (forum topic 313, decision 943)

The poster (Leo9idas) asked for a style manager: a classification kept apart from the geometry, fields hidden where they do not apply, several 2D symbols and 3D models per type switched by view or LOD, pocket doors, hardware placed on the panels. His door and window taxonomies (types, codes D-01…D-70 and W-01…W-90, operation properties, an applicability matrix) are the specification of stage 1.

**Stage 1, done.** `JoinerySpec.Classification` (`JoineryClass`: category door, window, assembly or curtain-wall; family; subtype code; operation mode manual or automatic), set by `architecture.setJoineryStyle` {id, classification} (null: worked out again) and kept by the configurator's saves. A type without one is classified from its panels on every ask (`JoineryTaxonomy.Derive`), so projects saved before need no upgrade and save byte for byte as before (no `IProjectUpgrade`: nothing stored changes meaning). `JoineryTaxonomy` holds the families and codes, the applicability matrix (applicable, conditional, na) and the panel operations each family offers; `architecture.joineryTaxonomy` gives them to the interface, `architecture.joineryStyleList` lists the types with their classification. Fields hidden: the operation mode where it is na (a door opening, a fixed window), and in the configurator the operations outside the type's family (those its panels have stay). Handing is not hidden on the elements: Lapin's Hand flip also mirrors which way a sliding or folding door runs. IFC: `Category`, `Family`, `ClassificationCode`, `OperationMode` in `Lapin_Joinery` on a classified type, `HasDrive` in `Pset_DoorCommon`/`Pset_WindowCommon` from the operation mode, OperationType `REVOLVING` for D-50 and `ROLLINGUP` for D-51 not drawn as a garage door; PredefinedType stays DOOR/WINDOW (the taxonomy has no gate, trapdoor, skylight). An unclassified type exports as before.

**Stage 2, plan symbols done; 3D data model only.** `JoinerySpec.Representations` (`JoineryRepresentations`): `Plan`, each `JoineryPlanSymbol` {name, symbol (a saved `LapinSymbol`; null Lapin's), lods (100, 200, 300; 300 stands for 350 and 400), fit}; `Models`, each `JoineryModel` {name, source builtin or box, lods}. The plan switch works by the view's level of development: `Openings.Symbol` already emits the symbol engine's plan once per detail level (decision 405), and a level a user's symbol names emits that symbol instead (`JoineryTaxonomy.PlanAt`), in the wall's frame, mirrored with the element, its +Y towards the side the leaves open to, stretched to the opening with `fit`; the jambs, the hit area, thresholds, sills and dressings stay. So the canvas, drawings, sheets and PDF switch alike, and no element changes. A deleted symbol falls back to Lapin's. `architecture.joineryStyle` {id} previews the plan at the three levels as chosen. The type manager (`JoineryStylesDialog`, Architecture → Types → Door & window styles, or Styles… in the configurator) lists types by category and family, edits the classification and the plan symbols, and shows the engine's preview.

**What stage 2 leaves.** (a) The 3D switch: `Models` is stored and checked (`JoineryTaxonomy.ModelFor`), but the body does not follow it yet; a box at LOD 100 needs the drawings' part filter (`PlanDetail.Shows`) to know the type's choice, and the 3D view a LOD of its own or a per-view choice; a Studio family or GLB as the body needs `UserModels` as furniture has them. (b) A choice by view rather than by LOD (a view naming a representation): the canvas draws the geometry's plan items by level, so a per-view name needs the view's choice passed to the canvas as well as to `IPlanInView`, or the canvas and the print would differ. (c) Elevation and section symbols of the user's. (d) Bay windows and curtain wall doors keep Lapin's symbol (their plans are drawn elsewhere). (e) A saved symbol edited later redraws its doors only when they are next rebuilt (furniture's `planSymbol` has the same limit).

**The order agreed with the user (30.11.2026, decision 945).** (1) Stage 3, pocket doors; (2) the 3D switch by LOD, (a) above, with `UserModels` as furniture has them; (3) the choice by view, (b) above; (4) stage 4, hardware as placed parts. Each tests first, each its own branch. Dedicated acoustic, security and cost fields are **not** added (see "Not asked yet" below).

**Stage 3, pocket doors (not started; first in the order).** A door operation `pocket-left/right`: the leaf sliding into the wall beside the opening; a cavity cut in the wall's core (an `IfcOpeningElement` of its own, not filled, so IFC keeps the wall honest), a cassette frame (two studs and a head track) in 3D at LOD 300+, the plan symbol cutting the wall with the leaf drawn dashed in the pocket, the frame following the pocket; checks that the wall beside the opening is long and thick enough (the leaf's width plus the cassette, a core at least the cassette's depth); IFC as a sliding door (`SLIDING_TO_LEFT/RIGHT`, `DOUBLE_DOOR_SLIDING` for D-31) with `Lapin_Joinery.Opening = pocket`. Joins with the wall's layers and the room boundaries need tests of their own. Effort M.

Stage 3 in detail (agreed 30.11.2026):

- **The cavity.** An `IfcOpeningElement` of its own beside the door's opening, cut in the wall's **core only** (the skins stay, so the wall's faces are whole and the plaster runs over the pocket), as long as the leaf plus the cassette's end, as high as the head track, and **not filled** (no `IfcRelFillsElement`): IFC keeps the wall's true volume and a reader sees the void. The cavity belongs to the door: moved, flipped (Hand: the pocket changes side) or deleted with it, its GlobalId stable when the door is rebuilt.
- **The cassette frame** at LOD 300 and above: two split studs at the pocket's end and the jamb, the head track, in 3D and in sections; below LOD 300 only the cavity. Part of the door's body (the frame's parts with role `frame`), not a separate element.
- **Plan symbol.** The wall cut over the pocket's length with the core's hatch left out, the leaf drawn dashed inside the pocket (open position) and the closed leaf as today's sliding door; follows the user's plan symbols per LOD (stage 2) when a type names one.
- **Checks** (health list and the configurator, listed, never refused): the wall beside the opening at least the leaf's width plus the cassette (the stop and the end stud), measured to the next opening, a wall end or a join; the core at least the cassette's depth (typically 100 mm for a 40 mm leaf); a second opening or a column in the pocket's run flagged.
- **IFC.** `OperationType` `SLIDING_TO_LEFT` / `SLIDING_TO_RIGHT` (IFC 4.3's `IfcDoorTypeOperationEnum` has no pocket value; checked), `DOUBLE_DOOR_SLIDING` for a pair (D-31), `Lapin_Joinery.Opening = pocket`; the cavity exported as said above.
- **Tests first** (`PocketDoorTests`): a 900 mm leaf in a 12.5 cm partition (core 10 cm): the cavity's box, the skins untouched, the wall's net volume less exactly the cavity; Hand flip moves the cavity; a wall too short beside the opening and a core too thin both listed; plan at LOD 200 and 300 (golden); IFC: the unfilled opening and the operation type; save/reopen and rebuild keep the GlobalIds; a room's boundary unchanged by the pocket.

**Stage 4, hardware as placed parts (not started; fourth in the order).** A small catalogue (lever handle, pull, knob, hinge, pivot, closer, flush bolt, lock; sizes indicative) placed on panels by side, height and distance from the edge (`JoineryHardware` grows a list of placed items; today's `Handle` stays the default with its output), drawn at LOD 350+ in 3D and elevation, counted in schedules. **Decided by the user (30.11.2026): each placed item is exported as an `IfcDiscreteAccessory` nested in the door, so it shows in schedules and in other programs' trees.** Checked in IFC 4.3 (`IfcDiscreteAccessoryTypeEnum`): `LOCK` exists; handles, pulls, knobs, hinges, pivots, closers and bolts are `USERDEFINED` with `ObjectType` (`LEVER_HANDLE`, `PULL_HANDLE`, `KNOB`, `HINGE`, `PIVOT`, `DOOR_CLOSER`, `FLUSH_BOLT`), one `IfcDiscreteAccessoryType` per catalogue item; IFC4 ADD2 TC1 (ANCHORPLATE, BRACKET, SHOE only, `IfcPredefinedTypes.cs:44`) writes the lock as USERDEFINED too; IFC2x3 by `ObjectType`. The relation is `IfcRelNests` (door → its accessories, ordered by panel): nesting applies to physical objects and, unlike an `IfcRelAggregates` assembly, does not make the door's own body the sum of its parts, so the door keeps its body as today. To confirm by reading the file back in two viewers before the stage closes. Effort M.

**Not added (decided 30.11.2026).** Acoustic and security ratings and a cost item on the style (the poster's performance and 4D/5D data) get **no dedicated fields now**: they stay the type's user properties and parameters (Data…, Parameters, which already export and schedule) until a user asks for them as fields.

**The link between the classification and the geometry (forum topic 325, decision 957, done).** Explicit actions both ways, never a silent change. (A) `JoineryTaxonomy.Mismatch(spec)`: the class the panels make when the type's own says otherwise (null when it has none of its own, is an assembly, or matches); a code `Derive` can give (D-01…D-05 without the pivots and D-04, D-20/21/24, D-40…42, D-51, D-60, W-01/02, W-10…W-72 without W-03, W-42, W-52, W-62, W-73) is compared with the panels' code, glazing aside (`Unglazed`: glazed leaves are still D-01/D-02/D-03/D-20); any other code, or a family alone, only by the family's operations (`OperationsOf`). Returned as `mismatch` {derived, chosen} by `joineryStyle` and `joineryStyleList`, and for a choice not saved yet by `architecture.joineryMismatch` {id, classification}; the dialog shows it as a note, the list as a warning sign. (B) `architecture.applyJoineryGeometry` {id, classification?} → `JoineryTaxonomy.WithGeometry(spec, code)` through `Openings.UpdateType`, one undo step: the grid and panels of `GeometryCodes` (D-01, D-02, D-20, D-40, D-41; W-01, W-10, W-11, W-12, W-20, W-30, W-40, W-50, W-51, W-60, W-61), the rest of the spec kept; a door keeps the first leaf's hand, acting and infill and its fanlight rows (one light across), loses sidelights; refused for other codes, another kind's code, bay and shaped windows, and when the panels would still make another class (frameless glass on pivots). The catalogue marks each subtype's `geometry`. (C) Measured for a live preview: `architecture.joineryStyle` takes 0.27 ms on average for a double door (0.13 ms for a window with a user's symbol; 2 ms on the first call), the list 0.07 ms (Release, M-series Mac, xUnit). The dialog has a fixed size (`.dialog.fixed`, this dialog only): the list, the form and the preview scroll in their own panes.

## Order and effort

1 (duplicating, 3D views, sets): the engine first, with its tests, then the browser and the dialog. 2 (the joinery's drawings): the preview and the project settings, then the plans and elevations. 3 (the details): the spec and geometry, then the drawings and quantities.

## Progress (25.10.2026)

**1, done** (engine 463 tests, interface 94): `view.duplicate` (with detailing: the annotations of the view copied), `sheet.duplicate`, `storey.duplicate` (inserted above, the storeys above moved up; the contents copied with what they host, the joins made again), 3D views of kind `3d` with `view.setCamera` ({3D} duplicates into one), `discipline` on views and sheets, `browserSets` on the project with `browser.setSet/removeSet/moveSet` and the query `browser.sets` (the defaults when the project has none). The browser shows the sets with their kinds inside, "Other" for what none takes, duplicate buttons on views, sheets, levels and 3D views, "Organize…" for the sets. A saved 3D view opens with its camera; its hidden elements and graphics are its own (`view.hidden3d {id}`). An item sits in every set whose filter it matches.

**2, done:** the preview query returns the symbol engine's drawings (elevation from inside and outside, plan, section) and the configurator shows them, with the project's convention and hardware (`architecture.joinerySymbols`, kept on the project as `joinerySymbols`); the model's plans draw the engine's plan (the door leaf as a cut stroke, as before); the elevations mark the openings whose exterior faces the eye, dashed, through `IViewAnnotations` (layer `JOINERY`), skipping those something stands in front of (`ViewContext.Occluded`, over the elements' geometry) and those the view hides; the view's `openingSymbols` turns them off; the schedule's cards use the same engine and convention (the older `JoineryElevation` is no longer used). Not done: hardware on the elevations (configurator and schedule only); the phases' filter is not consulted for the marks.

**3, done:** `JoineryDetails` on the type (`reveal`, `sillInside`, `sillOutside`, `surround`, `threshold`; a null field keeps the default). The reveal's finish defaults to the wall's face layers, each side its own material, as thick as its layer up to 25 mm (none on a wall of one layer); "material" names one for both sides; "none" turns it off. The parts are built in the wall's frame by `Openings.Dressing`, with their materials (named materials resolved in the project), so they show in 3D, are cut in plans and sections, go to IFC as parts and are measured (`Lapin_Details`: the reveal's areas, the sills' lengths, the surround's area, the threshold's length). The wall gives up the room the details take (`Openings.Cutters`: the opening's box, plus the skin regions between the frame and each face, the sills let in), so the core is cut back only where a skin lines it. The configurator has a Details group. Limits: no details on curved walls (their cutter is the plain arc); the head skin overlaps a lintel's underside by its thickness; the ported opening tests measure plain openings (types with the reveal off).


## 6. A 3D view on a sheet in colour, and material tags (in-app question #236, decision 1197, 06.12.2026)

Darlie (Windows, 0.1.2618) asked for a 3D view on a sheet in colour, tagged by material "just like Revit" (his picture: a coloured axonometric with boxed leader tags "Black Paint", "White Paint", "Primer" pointing at faces).

**What existed.** A saved 3D view went on a sheet drawn by the engine (decision 574, `View3dDrawings`), in lines only, with no annotations (`Views.Render`: "A 3D view's drawing has no annotations"). The material key tag (forum topic 255) read the material seen where its leader points (`SeenSurfaces`, the render, not the core) and could already show `{materialName}` or `{materialDescription}`, in a circle by default, in elevations, sections and plans only; Tag by category (decision 1189) had slopes, levels, doors and windows, on plans.

**Done.**
- A saved 3D view's `surfaces`: `lines` (the default, stored as nothing, so every existing sheet prints as before), `colours` (each visible face filled with its material's colour, `Materials.ColorOf`; a part with no material its body's colour; an element's override colour over both) or `shaded` (the same, Lambert-darkened from a light at the viewer's upper left, never under 55 %). The fills are the visible cells of the faces (`ViewFaces.VisibleAll`, the hidden-line removal's own faces), on the `SURFACE-COLOUR` layer under the lines, so the sheet, PDF and DXF print them; a perspective's mapped faces too. `view.setSurfaces3d {id, surfaces}` (one undo step), `view.create` and `view.setCamera` take `surfaces`; the interface's **Save the camera as a 3D view** saves `shaded` while the 3D is shaded (with or without edges), `lines` in X-ray or wireframe. View settings of a 3D view: **On sheets**. A click inside a coloured face picks its element (the visible cells as pick loops).
- A 3D view's drawing draws what is placed on it: `IView3dAnnotations` (the drafting module's tags), never the views' own marks (grids, levels, markers). Its `SeenSurfaces` sees its faces, so a material tag reads them. A tag on a 3D view follows its element as the camera sees the move (`TagHold.Axes` for `3d`: the camera's right and up; exact in an axonometric, at the target's distance in a perspective).
- The Tag tool's **Material tag** source: `materialName` (or `materialDescription`, `materialKey`) in a box (`frame: box`), a straight leader to the face clicked, named "Material tag"; a name or description numbers no material (only a key is frozen). Free text with `{materialName}`, `{materialDescription}`, `{materialKey}` is the user's own wording (the user-extensibility rule). The project browser's right-click on a 3D view: **Open as drawing (tag, sheets)**.
- Tag by category's **Materials** (`MaterialTags`, plans, sections, elevations and saved 3D views, also from the 3D pane on a saved 3D view): one material tag per material the view shows (its cuts', then its visible faces'), at the point inside its largest area (`SeenSurfaces.Largest`), materials tagged already left alone; one undo step.

Tests: `Material3dTagTests` (7), `view3dSurfaces.test.ts`, `materialKeyTag.test.ts`; guide: sheets and drafting (EN, RO), scene `material-tag-3d`.

### Open questions, with recommended answers

1. **Should a new 3D view (not saved from the 3D) default to colours?** Recommended: no for views made before (sheets already issued keep printing lines); yes for views saved from a shaded 3D, as done. A project-wide default could come with the view styles later.
2. **Surface hatches (brick, tiles) on a 3D view's faces, as Revit's "Realistic" or the screenshot's brick?** Recommended: later, as a stage of its own: the patterns would have to be laid in each face's plane and projected (affine in an axonometric, projective in a perspective), not in the view's plane as elevations do.
3. **Tags placed in the 3D pane itself (three.js), not on the drawing?** Recommended: not now; the drawing is what sheets print, and the drawing pane already snaps and picks faces. A camera changed after tagging leaves the tags where they were on the drawing: re-place them, or (later) keep their leader's end as a 3D point on the face so they follow the camera.
4. **Shadows on a coloured 3D view?** Recommended: later, with the sun of the project (`ViewShadows` works on elevations' faces; a 3D view's mapped faces would need the sun mapped too).
