# Louvred (jalousie) windows: plan

Asked on the forum, topic 408 (Edem, 07.12.2026): *"To be able to create louvered windows / jalousie styled windows. In the
tropics, louvered windows are preferred over sliding windows. In Revit, there are families you select that have louvers, so we
use that a lot."* Leo9idas answered in the topic: no such window today; the sunshade style *Louvres (brise-soleil)* is the
nearest thing, or a curtain wall whose mullions could take an angle.

**Status: proposed 07.12.2026 (decision 1566); S1 built with the elevation, plan, section and quantities of S2–S3, and S5,
07.12.2026 (decision 1569, §8).** Values a type ships with (blade widths, overlaps, the largest
opening angle) are indicative, as makers' catalogues give them; the user's own product sets them.

## 1. What exists today

- **The joinery configurator** (`Joinery.cs`, `JoineryDialog.tsx`, docs/plan-views-and-joinery.md): a window type is a grid
  (`Columns`, `Rows`) of `JoineryPanel`s, each with an `Operation` (fixed, side-hung, tilt-and-turn, top/bottom-hung, pivots,
  sliding, vertical sliding), framed by `JoineryFrame` and filled by `JoinerySash` (leaf, glass, `GlazingBuildUp`), with
  details (reveal, sills, surround, lining), materials per part, profiles from the library (`FrameSection`, `SashSection`,
  decision 417). The configurator's preview is the engine's (`JoineryPreview3D`, `JoinerySymbols`).
- **A precedent for a whole operating kind on one panel**: garage doors (`GarageDoors.cs`, decision 530): a door type whose
  panel operation is one of `GarageDoors.Operations`, its own settings record `JoineryGarage` on the spec, its own geometry,
  symbols, IFC terms and guide section (*Garage doors* in docs/user/doors-windows.md, scene `garage-door`).
- **The classification already names it**: `JoineryTaxonomy.WindowFamilies`, family *Specialty*, subtype **W-73 Louvre**, but
  no geometry: `Told` leaves W-73 out ("the panels cannot tell"), so a type classified W-73 is an ordinary window drawn as such.
- **Louvres elsewhere, none in a window:**
  - *Sunshades* (`Sunshades.cs`, decision 348): the kind **Louvres (brise-soleil)**, horizontal blades (flat, aerofoil, box),
    depth, spacing, `bladeAngle` (−80…80°), off the wall between end plates, and the *Louvred canopy*; `IfcShadingDevice`
    LOUVER (IFC 4.3; user-defined in IFC4). Outside the window, fixed, no frame in the opening: what Leo9idas pointed Edem to.
  - *Shutters* (`WindowDressings.cs`): louvred shutter leaves on the facade, slats every `pitch`, open or closed.
  - *Curtain systems* (docs/plan-curtain-systems.md, decisions 1000, 1460–1465): a **louvre angle** on the type
    (`CurtainSystemSettings.Louvre`, *Louvre angle* in `CurtainSystems.tsx`) turning the members across the slope about
    their axis through `MemberPlace.Rotate`; the *louvred pergola* and *brise-soleil canopy* presets; use `shading` exported
    as IfcShadingDevice LOUVER.
  - *Curtain walls*: their member styles already carry `MemberPlace.Rotate` (`CurtainWalls.cs`): **Members…** turns chosen
    mullions or transoms (*Rotation*, report #128), and *Curtain walls…* has the same place fields for a type's members, shown
    only for a member with a library profile until decision 1569 (§8).

## 2. The request mapped

| Edem / Leo9idas | Where it goes |
|---|---|
| A louvred window, chosen like a Revit family | A new **operation** of a window panel, `louvre`, and a **New louvred window** start in the configurator, beside New garage door (§3) |
| Preferred over sliding windows in the tropics: they ventilate while closed to rain | The opening angle shown, the **free ventilation area** as a quantity (§6) |
| Sunshade *Louvres* as a stop-gap | Stays: a fixed brise-soleil outside the window. Said in the reply |
| A curtain wall with rotatable mullions | A small separate stage (S5): the *Louvre angle* field of curtain systems offered on curtain walls too, the rotation being there already |

## 3. Design: a louvre bank as a panel's operation

A **louvre bank** fills one cell of the window's grid, so a type can be a bank alone (W-73) or a bank under a fixed light,
two banks side by side, a bank beside a casement: the grid and its mullions and transoms are the joinery's own.

- **Panel operation** `louvre` (operable: the blades turn together on a handle) and `louvre-fixed` (fixed blades, a
  ventilation panel). Every cell whose operation is one of these is filled by the type's louvre settings.
- **Settings** `JoineryLouvre` on the spec (`louvre`, null for a type without banks), as `JoineryGarage` is:
  - `blade`: `glass` | `aluminium` | `timber` | `acrylic` (each with its material slot, `Materials.Blade`);
  - `width` (across the blade, 0.152 by default; 0.102 and 0.127 offered), `thickness` (glass 0.006, aluminium 0.012
    hollow, timber 0.018), `section`: flat, or a library profile / one drawn on the sketch canvas (an aerofoil, a Z-blade),
    as curtain system blades take theirs (decision 417);
  - `overlap` when closed (0.012) — the **pitch** follows: `pitch = width − overlap` (or given, then the overlap follows),
    and the **count** per bank: as many blades as fit the cell's clear height at that pitch, the rest taken by the head
    and sill clips (said in the configurator: *11 blades, 3 mm left*);
  - `angle`: the angle the type is shown at, 0 closed … `maxAngle` (85° by default; makers give 80–90°);
  - `operator`: `left` | `right` (the handle's side seen from inside) or `chain` / `motor` (shown as a note, a part only in
    the fine 3D), `screen`: an insect screen inside on/off, `bars`: security bars inside on/off;
  - `carriers`: the side clips' width and depth (0.025 × 0.040), which turn the blades and stand in the cell's jambs.
- **Instances**: an element may show itself at its own `louvreAngle` (closed in the night elevation, open in the
  ventilation study); null, its type's. The type's shown angle stays the default.
- **Width limits**: a blade over 1.0 m (glass) or 1.5 m (aluminium) gets a warning in the configurator (*add a mullion*),
  never a refusal: the user's product decides.
- **User-configurable by drawing and formulas** (docs/plan-user-extensibility.md): the blade's section is drawn or picked;
  `width`, `overlap`, `angle` accept formulas (`{= …}`) where the joinery fields do; the coded flat blade stays the default.
- **Geometry** (`LouvreBanks.cs`, beside `GarageDoors.cs`): each blade a part (role `blade`), the carriers `carrier`, the
  handle `hardware`, the screen `screen`; curved heads (a shaped window) clip the top blades to the outline. One rule for
  every curve (`Chords`). The configurator's preview is the engine's (the same producer).
- **Configurator**: a **New louvred window** start (one bank, 600 × 1200, glass blades, a fixed light above offered by a
  tick), the operation `Louvre` / `Fixed louvre` in each panel's select, a *Louvres* group (blade, width, overlap ↔ pitch,
  count shown, angle slider, operator, screen, bars), and W-73 linked to the geometry: `JoineryTaxonomy.Derive` gives W-73
  for a type whose panels are all `louvre` / `louvre-fixed`, so the classification and the panels agree (decision 957's
  check), and *Apply the classification's geometry* builds a one-bank window.

## 4. Drawings (made by the engine from the parts)

- **Plan** (`JoinerySymbols`, by LOD as `PlanDetail.SymbolsOf` gives it): coarse (LOD 100) the opening and one line, as a
  fixed window; medium (LOD 200) the frame and **two thin lines** for the bank (front and back of the blades' sweep) with no
  swing; fine (LOD 300+) the frame and carriers cut, the blade at the cut height cut with its true section at its angle, the
  others below seen (the plan's projection), the screen dashed. A type may replace any of these by a drawn symbol
  (decision 1022, docs/plan-multiview-symbols.md).
- **Elevation**: each blade's outline (horizontal lines at the pitch, closer when open as the blades turn), the carriers,
  the handle; no swing triangle (a louvre has none); an optional `L` mark in the operation symbol slot, a setting of the
  view style's joinery symbols.
- **Section**: the blades' true sections at their angle with the material's hatch, the carriers and clips; the opening
  angle can be dimensioned (an angular dimension snaps to a blade).
- **Opening state**: plan and section show the element's angle; a view style switch *Show joinery open / closed* (the
  same one shutters follow, if it exists by then; else new) draws every bank closed for a set of construction drawings.

## 5. IFC mapping

- `IfcWindow` + `IfcWindowType`, PredefinedType `WINDOW`; **PartitioningType** from the grid as today
  (`Joinery.WindowPartitioning`: SINGLE_PANEL for one bank, DOUBLE_PANEL_HORIZONTAL for a light over a bank…).
- **Panels**: `IfcWindowPanelProperties` per bank, **OperationType `OTHEROPERATION`** (IFC4 and IFC 4.3 have no louvre
  term; `Joinery.WindowPanelOperation` already falls back to it), PanelPosition as today; the louvre itself in Lapin's own set
  **`Lapin_JoineryLouvre`** on the type (Operation `louvre` / `louvre-fixed`, Blade, BladeWidth, BladeThickness, Overlap,
  Pitch, BladeCount per bank, MaxAngle, Operator) and the element's shown angle in `Lapin_Intent`. Never a `Pset_` name.
- **Body**: one body as every window has, its items per part styled by material; the blades in the window's
  **IfcMaterialConstituentSet** as the constituent `Blade` (glass or aluminium or timber), beside Frame, Glass, Hardware
  (`IfcExport` `PartConstituentsOf`, as today).
- **Classification**: the type's code W-73 written as its classification reference, as other codes are.
- **Import back**: OTHEROPERATION with `Lapin_JoineryLouvre` → the louvre settings, exactly. A foreign louvred window (a Revit
  family exported as IfcWindow) is recognised only when its parts measure as one (frame, blades each within 1 mm, the
  standing principle): its blades are found as equal thin boxes at a constant pitch and angle; otherwise it stays a reference
  (`RecognitionFidelity`), unchanged.

## 6. Quantities

`Qto_WindowBaseQuantities` as every window (Width, Height, Area). In `Lapin_Joinery` (and the joinery schedule's fields):
blade count, blade length, **blade area** and total blade length (glass to order, cut to length), **free ventilation
area** = the bank's clear width × the open gaps' height at `maxAngle` (Σ over blades of `pitch · sin(angle)` less the blade's
thickness, capped at the clear area), also at the shown angle, and its share of the opening's area. The free area can feed a
room's ventilation check (a later rules stage: openable area ≥ x % of the floor area, a formula of the user's, indicative).

## 7. Stages

| Stage | What | Test |
|---|---|---|
| **S1** | `louvre` / `louvre-fixed` operations, `JoineryLouvre`, the blades and carriers in 3D and in the configurator's preview, flat blades only; New louvred window; W-73 derived; IFC OTHEROPERATION + `Lapin_JoineryLouvre` and back | 600 × 1200 cell, width 152, overlap 12: pitch 140, blade count and the rest; at 0° the blades overlap 12 mm; at 60° each turns about its carrier pivot; a window classified W-73 matches its panels; export → import gives the same spec |
| **S2** | Drawings: plan symbols per LOD, elevation lines, sections with true blades, the element's own angle, the view style's open / closed switch | plan at LOD 100/200/300; a section through a bank at 45° shows each blade's outline with its hatch |
| **S3** | Quantities (blade count, length, area, free area) in schedules and IFC; drawn / library blade sections; formulas on the fields; screen and bars | free area of a 600 × 1200 bank at 85° against the hand-worked figure |
| **S4** | Guide: a *Louvred (jalousie) windows* section in docs/user/doors-windows.md and ro, scene `louvre-window` (New louvred window in the configurator, a bank under a fixed light, placed, plan and 3D shots); recognition of foreign louvred windows through the fidelity gate | the scene runs; a sample IFC louvre window recognised or left a reference |
| **S5** | Curtain walls: the *Louvre angle* field of curtain systems on a curtain wall type's members (mullions or transoms), turning them about their axis (`MemberPlace.Rotate`, already there), for Leo9idas's façade of turned fins | a curtain wall with vertical fins at 30°: each fin's outline in plan turned 30° |

S1 alone gives Edem a louvred window that schedules and exports; S2 makes it draw as one.

## 8. Built (decision 1569, 07.12.2026)

- **S1** as §3 has it, with these choices: the operations `louvre` and `louvre-fixed` are window operations (a type with a bank
  is a window); `JoineryLouvre` (`LouvreBanks.cs`): blade `glass` | `aluminium` | `timber` (acrylic left out), width, thickness
  (null: the blade's), overlap or a count of its own, the angle shown, the largest angle, the operator (`left`, `right`: a lever
  on that carrier seen from inside; `crank`; `none`), the carriers' width and depth. The count: as many blades as fit,
  `floor((h − w) / pitch) + 1`, centred in the bank. The tilt: the angle, never under `asin(t / pitch)`, the least at which
  closed blades lap without meeting; the upper edge turns in, so closed they lap as shingles shedding rain outside. Each blade
  is a `JoineryBox` carrying its true section (`JoineryMember` lying along X), so 3D, the preview, the IFC body and sections take
  it from one place. Roles `blade` (its material: `JoineryMaterials.Blade`, else the glass for glass blades, the frame's for the
  others; aluminium and timber blades get a material of their own on a new type) and `carrier` (the frame's).
- **Drawings** (from S2): plan at LOD 300 the blade the cut crosses through its true section, at LOD 200 the sweep's front and
  back lines; elevation the carriers and a line at each blade's lower edge and over the top blade, the operator with the
  hardware; section each blade's true section. Left for S2: the element's own angle, the view style's open/closed switch,
  the drawn symbol (decision 1022).
- **Quantities** (from S3): `Lapin_Louvre` (BladeCount, BladeLength, BladeLengthTotal, BladeArea, FreeArea at the largest
  angle, FreeAreaShown); free area = blade length × (n − 1) gaps of `pitch · sin(tilt) − t`, capped by the bank. Schedules:
  Opening *louvre* / *fixed louvre*, Hanging *7 blades, glass, 152 mm, up to 85°*, in the drawing language.
- **IFC**: panels OTHEROPERATION; the type's `Lapin_Joinery` (not a set of its own: one set already carries what IFC's terms
  lose) holds `PanelOperations` (LOUVRE, LOUVREFIXED) and `LouvreBlade`, `LouvreBladeWidth`, `LouvreBladeThickness`,
  `LouvreOverlap`, `LouvreBladeCount`, `LouvrePitch`, `LouvreAngle`, `LouvreMaxAngle`, `LouvreOperator`; the blades are the
  constituent `Blade`. Read back: Lapin's own file through its intent; a file's PanelOperations and the Louvre properties
  through `JoineryIfc.FromIfc` and recognition (still through the fidelity gate).
- **Classification**: W-73 derived for a window of banks and fixed lights, and checked (W-73 is now one the panels tell).
- **Configurator**: **New louvred window** (preset `louvre-window`; `louvre-window-aluminium` in the catalogue), the group
  *Louvres* in Opens, the *Louvres* fields with the engine's read-out (blade count, spacing, free area) and the long-blade note.
- **S5**: the type's *Mullion profile: place* and *Transom profile: place* fields show for plain members too, so a type's
  mullions turn into fins (the engine already placed plain members); tested at 30°.
- Not built: drawn or library blade sections, formulas on the fields, screen and bars, the element's own angle, recognition
  of foreign louvred windows by their parts (S4).

## 9. Open questions, with recommended answers

1. *An operation of a panel, or a new kind of window?* Recommended: **a panel operation** with type-level settings, as garage
   doors are: a bank under a fixed light or beside a casement is common, and the grid, frame, sills and reveals stay the
   joinery's.
2. *Which IFC OperationType?* Recommended: **OTHEROPERATION** with `Lapin_JoineryLouvre`; not PIVOTHORIZONTAL (it would
   say one sash turns, and importers would draw one). If a later IFC adds a louvre term, it is written beside.
3. *The angle: per type or per element?* Recommended: the type's shown angle, an element's own `louvreAngle` overriding it
   (S2), and a view style switch for all closed.
4. *One settings record for all the banks of a type, or per panel?* Recommended: **one per type** (makers sell one system);
   per-panel settings only if a user asks for mixed banks.
5. *Glass blade length limit?* Recommended: a warning, not a refusal, at 1.0 m glass / 1.5 m aluminium, indicative.
6. *Should the free ventilation area feed room checks now?* Recommended: as a quantity now (S3); a room ventilation rule
   later, written by the user as a formula.
7. *Curtain wall louvres (S5) here or in the curtain wall plan?* Recommended: here as S5 (a small change), cross-linked from
   docs/plan-curtain-systems.md.
