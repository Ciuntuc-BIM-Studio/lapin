# The profile manager

Asked on the forum, topic 423 (thehiteshk, 08.12.2026): "custom profiles for mild steel, wood and aluminium … channels for handrails, glass railing bottom channels, doors, windows, curtain walls, skirting, beadings, channels for drawers". Leo9idas answered with an interface mock-up (a railing style dialog in Archicad's manner: a tree of the railing's parts on the left, the part's settings in the middle, and a library panel on the right with **Profiles**, **Parts** and **Favorites** tabs), and Alex agreed that this layout suits a designer's way of working. Proposed; decision 1801 in `docs/decisions-pending.md`. Forum topic 529 (Leo9idas, 15.12.2026) asks for the same from the columns' side (parametric sections, named anchors cycled while placing a column, IFC profile defs). Built: P1 (decision 3721) and P4 (decision 3722), 16.12.2026.

## What Lapin has already

Lapin has two profile stores and two dialogs today, built at different times for different users:

| Store | Where | What it holds | Dialog |
|---|---|---|---|
| **Project profiles** (decision 297) | `LapinProfile`, `Lapin.Platform/Profiles.cs` (`ProfileShape`: corners with DXF-like bulges, an insertion point) | 2D closed outlines for one **use** each (`Profiles.Uses`: `sweep`, `reveal`, `footing`, `kerb`, `channel`, `wallEnd`); a coded parametric catalogue (cornice, half-round, sill nose, V and round channels, stepped and eccentric footings…) whose entries take dimensions; drawn from a closed drafting outline (`profile.create {annotationId}`) | Manage → Profiles… (`ui/src/modules/core/ProfilesDialog.tsx`) |
| **Profile libraries** (`docs/plan-profile-libraries.md`, decisions 415–419, 457) | `SectionProfile`, `Lapin.Platform/ProfileLibraries` | Cross-sections by **kind** (I, U, T, L, RHS, CHS, C, Z, Σ, rectangle, circle, ellipse, `outline` with holes), dimensions, **material** (`steel`, `aluminium`, `timber`, `concrete`, `pvc`, `other`) with its density, category, standard, properties computed and checked; libraries built in, on this computer, in firm folders, and copied into the project when used (`profiles.use`, Update from library); import from CSV/XLSX, IFC, DXF and a drawn outline (`profiles.fromOutline`, `fromDxf`, `fromRings`); export IFC and CSV | Manage → Profile libraries… (`ui/src/modules/core/profileLibraries/ProfileLibrariesDialog.tsx`), the picker `ProfilePickerField.tsx` |

And the tools around them:

- **The profile board** (decision 646): `studio.editProfile` / `finishProfile` open a sheet of its own where a profile is drawn with every drafting command and the **sketch constraints** (`Lapin.Geometry/Constraints/SketchSolver.cs`, `SketchConstraints*.cs`), then checked and centred as `profiles.fromRings` does.
- **The real outline in members** (decision 417): `MemberOutline.Of` builds a bar's body from any section with holes; used by curtain wall mullions and transoms (`CurtainSection.Profile`) and by joinery frames and sashes (`JoinerySpec.FrameSection`, `SashSection`).
- **Parameters with formulas** (`Lapin.Platform/ParamFormulas.cs`, `docs/plan-user-extensibility.md` §5.3): `{= …}` expressions over an element's parameters, its type's and the project's, worked out on every ask.

## Where a custom profile can be used today, and where not

| Element | Takes a custom profile? | How |
|---|---|---|
| Beams, columns, piles (structure) | Yes | A type's `section` from any library profile, an outline included (`Frames.cs`, `Section.Profiles` has `outline`) |
| Steel members, halls, members from a sketch | Yes | `Section.FromArgs` in `SteelModule`, `SketchMembers` (decision 268), `HallSpec` |
| Curtain wall mullions and transoms | Yes | `CurtainSection.Profile` (decision 417) |
| Window and door frames, sashes | Yes | `JoinerySpec.FrameSection`, `SashSection` (decision 417), beside the profile systems of decision 370 |
| Wall sweeps and reveals (cornices, string courses, plinths, sills, grooves) | Yes, project profiles | `LapinWallSweep`, `WallSweepTypes.cs` (decision 297) |
| Wall end shapes | Yes, project profiles (`wallEnd`) | `WallEndShapes.cs` |
| Strip footings | Yes | `Foundations.cs`, project profiles (`footing`) |
| Kerbs, channels, retaining walls, tunnel linings, portals | Yes, project profiles | `Kerbs.cs`, `KerbLines.cs`, `Channels.cs`, `RetainingWalls.cs`, `Tunnels.cs`, `Portals.cs` |
| Studio sweeps (follow me), extrusions | Yes | `studio.followMe {catalog, params} | {profileId} | {section}`; "Draw its outline" puts a library profile on a sketch |
| **Skirtings** | **No**: six coded shapes | `SkirtingSpec.Profiles` = flush, bevelled, moulded, cove, pencil, bullnose (`Skirtings.cs`, decision 254) |
| **Railings: handrail, rails, posts, balusters** | **No**: handrail `round` or `square`, bars as boxes or round bars | `Stairs/Railings.cs`, `StairSpec.RailingStyles`, `Balconies/BalconySpec.RailStyles` |
| **Glass railing base channel (shoe) and top cap** | **No**: the `glass` style has posts and panes only | `Railings.cs` |
| **Glazing beads** | **No**: a width from the profile system (`JoineryProfile.Bead`), drawn as a band | `Joinery.cs` |
| **Door leaf stiles and rails, joinery grid mullions** | **No**: boxes (decision 417's limits) | `Joinery.cs`, `JoineryBox` |
| **Thresholds, sills, window boards** | **No**: the configurator's own shapes | joinery, `WindowDressings.cs` |
| **Casework: drawer runners and channels, handle rails (J-profile, gola)** | **No**: boards and boxes | `Lapin.Furniture/Casework.cs`, `KitchenUnits.cs` |
| **Curtain wall caps and pressure plates** | **No**: not modelled | `CurtainWalls.cs` |
| **Roof gutters, fascias, barge boards** | **No**: half-round or box gutters, boards | `Roofs/Drainage.cs`, decision 944 |
| **Stair nosings** | **No**: a projection length | `StairSpec.StairFinish` |
| **Timber frame studs, joists** | **No**: rectangles from the type's sizes | `Lapin.Wood` (`FrameSpec`, `Joists`) |
| Sunshade blades | Coded only (flat, aerofoil, box) | `Sunshades.cs` |

## One profile manager

**Manage → Profile manager…** replaces the two entries (both menu items open it, on their tab), in the layout Leo9idas drew:

- **Left: the tree.** Sources (Built-in, This computer, Firm folders, Project, Installed extensions), then **material families** (Steel, Aluminium, Wood, PVC, Concrete, Other: the `material` the libraries already store), then categories (hot rolled, cold formed, glulam, joinery, facade, mouldings, site, …). A search box over names, families and uses. Favorites, per user.
- **Middle: the profile.** Drawn with its dimensions, its parameters table (name, value or formula, unit), its insertion point and **anchors** (below), its usage flags, its material family and density, and the properties table (A, I, W, mass per metre, paint area per metre, computed and from the file, differences marked, as today). **Edit** opens the profile board (decision 646) with the constraints and named dimensions. A 3D preview extrudes the profile.
- **Right: the library panel** (Leo's): Profiles, Parts (the Parts editor's library, `docs/plan-parts-editor.md`) and Favorites as thumbnails, so the same panel serves the railing dialog and the profile manager.
- The two existing dialogs' functions stay as they are, moved into tabs: import (CSV/XLSX, IFC, DXF, drawn outline), export (IFC, CSV), firm folders, standards shown, Update from library.

### The profile, extended

One record for both stores, written as a `SectionProfile` extended with what `LapinProfile` has (extend, never break: existing JSON reads unchanged):

- **Uses** (`uses`: usage flags, any number): `beam`, `column`, `member`, `mullion`, `transom`, `frame`, `sash`, `leaf`, `bead`, `threshold`, `sill`, `handrail`, `rail`, `post`, `baluster`, `baseShoe`, `cap`, `skirting`, `cornice`, `sweep`, `reveal`, `channel`, `kerb`, `footing`, `wallEnd`, `drawerRunner`, `handleRail`, `gutter`, `fascia`, `nosing`, `stud`. A picker lists the profiles flagged for it first, and "Show all" lists the rest; a profile with no flags is offered where its kind fits (a closed outline anywhere, an I where members go). The built-in libraries ship their flags.
- **Insertion point** (from `ProfileShape`) and **anchors**: named points and lines in the profile that elements fit to: a base shoe's **glass slot** (its centre line and width: the glass pane stands in it), a handrail's **top** (the railing's height is measured to it), a frame's **glazing line** (where the glass sits), a bead's **glass face**, a skirting's **wall face** and **floor line**. A profile without anchors fits by its box, as today.
- **Parameters**: `params: [{key, label, value | formula, unit}]`, driving named dimensions of the profile's sketch (the constraint solver solves the sketch with them) or the coded catalogue's dimensions. Formulas use `ParamFormulas`: `{= h - 2 * t}`, `{= glass + 2 * gasket}`, and the user element's or type's values where the profile is used (a base shoe's slot `{= glass.thickness + 0.004}` from the railing's glass). The outline is **derived on every ask** from the sketch and the values, never stored as the answer (cached by a hash of the inputs).
- **Values per use**: a type that uses a parametric profile may override its parameters (the skirting type's height, the railing's glass thickness), so one "U channel" profile serves many sizes. An element overrides only where its kind already has instance sizes.
- The coded catalogue profiles of decision 297 and the six skirting shapes stay as the built-in defaults, with the same output (the user-extensibility rule): they appear in the manager as built-in parametric profiles.

## Filling the gaps

Each gap takes a profile through the same picker, `ProfilePickerField` filtered by its use, and builds its body with `MemberOutline` (straight bars) or `ProfileSweeps` / the skirting's mitred `Sweep` (along a path), so the curve rule (`Chords`) and the real outline hold everywhere:

- **Railings** (stairs, balconies, free railings): the handrail, top rail, intermediate rails, posts and balusters each take a profile (round and square stay as built-in profiles). **Glass railings** get a **base shoe** (an aluminium U channel along the line, the glass in its slot, on the floor or fixed to the slab's edge) and a **top cap**, each a profile; the glass height follows the shoe's slot. A railing style dialog in Leo's layout (the tree: segment, top rail, handrails, rails, inner posts, balusters, panels; node: post, connections, ends; the library panel), whose balusters and posts may later be Parts (`.lapinpart`).
- **Skirtings**: a custom profile beside the six shapes; the same mitred sweep. A **ceiling cornice** as a skirting at the ceiling (the same element, laid on the wall's top edge under the ceiling) rather than a new element.
- **Joinery**: glazing beads, door leaf stiles and rails, the joinery grid's mullions and transoms, thresholds and sills take profiles, through the same `MemberOutline` as the frame (decision 417's limits lifted one by one).
- **Curtain walls**: caps and pressure plates on mullions and transoms, each a profile on the outer face.
- **Casework**: drawer runners and channels and handle rails (J-profile, gola) along the unit's width or depth.
- **Roofs and stairs**: gutters (any profile, not only half-round or box), fascias and barge boards, stair nosings.
- **Timber**: studs, plates and joists from a timber library profile rather than only the type's rectangle (rounded or chamfered edges, I-joists).
- **Anything else: a profile run.** A plain element that sweeps a library profile along a drawn line or path in 2D or 3D, classed by the user (`IfcMember`, `IfcCovering` MOLDING, `IfcRailing`, `IfcBuildingElementPart`, or a plain group's class, decision 1203), measured (length, mass from the material family, paint area). It already exists for straight lines as a steel member with an `outline` section and as Studio's follow me; the profile run gives it one tool with the profile's material and uses, for the cases no configurator covers yet.

## IFC

- Bars with a straight axis and a profile write `IfcExtrudedAreaSolid` from the profile: parametric when its kind has an IFC subtype (decision 416), else `IfcArbitraryClosedProfileDef` / `IfcArbitraryProfileDefWithVoids`, named; `IfcMaterialProfileSetUsage` for members where IFC expects it.
- Swept profiles (railings, skirtings, sweeps) stay B-rep with the real shape, as joinery and facades do now, with the profile's name in `Lapin_Intent`.
- The profile library export (an IFC4 `IfcProjectLibrary`) carries the new `uses` and parameters in the `Lapin_Profile` set.

## Stages

Each with its tests, its guide page and scene, and its strings in every language.

- **P1. The manager.** *Built (decision 3721): the two dialogs as the manager's two tabs, `uses` on both stores (`profiles.setUses`), pickers by use with Show all, favourites, material family and category filters; the tree is the list of libraries with these filters rather than three nested levels.* One dialog over both stores (tabs, tree by source, material family and category, search, favorites), `uses` stored and shown, pickers filtered by use with "Show all". Tests: a profile flagged `handrail` comes first in the handrail picker; old projects' profiles read unchanged (`ProfileLibraryTests`, `ProfileEditorTests`, `FootingProfileTests` as they are).
- **P2. Parametric profiles.** Named dimensions of the profile board as parameters with formulas, values per type, the outline derived; anchors on the board. Tests: a U channel with `h`, `b`, `t`; a type overriding `h`; changing the profile rebuilds its users in one undo step with stable GlobalIds; a formula naming the railing's glass thickness.
- **P3. Railings.** Every bar of a railing from a profile; the glass base shoe and top cap; the railing style dialog in Leo's layout (the parts library panel follows the Parts editor's). Tests: `RailingTests` with a custom handrail profile and a glass railing on a shoe; the built-in round and square give the same bodies as before.
- **P4. Skirtings and cornices.** *Skirtings built (decision 3722): a type's custom profile, a project 2D profile of the new use `skirting`, swept and mitred as the six shapes, its height and thickness the profile's; the ceiling cornice is left.* Tests: a custom skirting profile mitred at a room's corners; the six built-ins unchanged.
- **P5. Joinery and curtain walls.** Beads, leaf stiles and rails, grid mullions, thresholds and sills; curtain wall caps. Tests: the joinery's existing body tests unchanged without profiles; a bead profile's area in the body.
- **P6. Casework, roofs, stairs, timber.** Drawer runners, handle rails, gutters, fascias, nosings, timber sections.
- **P7. The profile run.** The general element, classed and measured; IFC as above.

## Open questions, with the recommended answers

1. **One store or two?** Recommended: one manager over both stores now (P1), and the `LapinProfile` records read as extended `SectionProfile`s afterwards, with an `IProjectUpgrade` when an old project opens; no command or file breaks.
2. **Are usage flags a filter or a rule?** Recommended: a filter. Flagged profiles come first; "Show all" offers any profile whose kind fits, since users often reuse a section for something its author did not foresee.
3. **Do elements override a profile's parameters, or only types?** Recommended: types, plus instances where the element already has instance sizes (a free railing's height, a skirting's run). Fewer places to look when something changes.
4. **Ship manufacturer profiles (Schüco, Reynaers, Alumil…)?** Recommended: no. Their drawings are theirs. Lapin ships a small generic aluminium, timber and moulding set it draws itself, marked indicative, and users import the manufacturer's DXF (already supported) into a firm folder.
5. **Adopt Leo's railing dialog layout?** Recommended: yes, for the railing style dialog in P3, and the same library panel in the profile manager. The parts side waits for the Parts editor's library.
6. **Material family or material?** Recommended: the profile keeps its material family (density, the picker's tree); the element's material still comes from its type, as now, so a "timber" profile may be painted any colour.
7. **Which gap first?** Recommended: railings (P3), the forum's first example and Leo's mock-up, then skirtings (P4, small), then joinery beads and leaf frames (P5).
