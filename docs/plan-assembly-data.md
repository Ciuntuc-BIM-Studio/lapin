# Assembly data on layered types, and the U-value from the layer stack

Forum topics 411 and 412 (Andras, 07.12.2026): wall types should carry their performance data (U-value, Rw, fire
classification, vapour control, rows of the user's own), overridable per wall, read by schedules and tags and written to
IFC; and the U-value should be worked out from the layer stack, with the typed value winning, plus a correction for layers
bridged by studs (EN ISO 6946). Decisions 1670 (stage 1, built), 1671 (the rest, proposed) and 1880–1882 (stage 3, built).

## What already existed

- **The U-value from the layers** (issue #67, decision 717; `Lapin.Platform/Thermal.cs`): R = Rsi + Σ d/λ + Rse,
  U = 1/R, worked out on every ask from the element's own layer set or its type's, never stored. λ is the material's own
  (`Pset_MaterialThermal.ThermalConductivity`, or a parameter λ / Thermal conductivity, set in Manage → Materials and
  importable from a table), else Lapin's indicative λ by the material's name (EN ISO 10456 / C107/3 typical values, marked
  indicative, can be switched off per project); an unventilated air layer takes its R from EN ISO 6946 Table 8; a layer
  without λ is named and U is not given. Surface resistances by case (EN ISO 6946 Table 7: external wall 0.13 / 0.04,
  to an unheated space, against the ground, roof, floors), the project's own over Lapin's. Shown in the properties'
  **Thermal** section and the **Surface resistances…** dialog; fields `UValue`, `RValue`, `UValueMissing`,
  `ThermalTransmittance` (typed, else worked out) for tags, schedules and formulas; the **Type assemblies** schedule has
  λ, R and U per layer and type; IFC's `Pset_WallCommon/SlabCommon/RoofCommon.ThermalTransmittance`.
- **The energy export** (gbXML, EnergyPlus IDF; `docs/energy-export.md`) uses the same λ and layers.
- **The door and window data layer** (report #76; `JoineryData`): free-text fields on the type, an element's own over it,
  extras in `Lapin_Joinery`, the fire rating in the common set.
- **Parameters of the user's own** on any type or element (the properties' Parameters section), any set name except
  `Pset_…` for the user's own sets; tags read `{Name}` and `{Set.Name}`.

So topic 412 was mostly there already; topic 411 needed the data layer for walls.

## Stage 1: wall data (built, decision 1670)

- `TypeDataLayer` (`Lapin.Architecture/TypeDataLayer.cs`): the door and window data layer made general; `JoineryData`
  and `WallData` are two instances of it.
- **Wall data**: U-value, Rw, FireRating, Vapour control and rows of the user's own, free text, on the wall type (Wall
  types dialog → **Assembly data → Data…**) or on selected walls (the wall's properties → **Data…**), a wall's own value over
  its type's, an emptied field back to the type's. Command `architecture.setWallData {typeId | ids, data, extras}`, one undo step.
- **The U-value**: left empty, it is the one worked out from the layers, shown greyed in the field; typed as a number
  ("0,24 W/m²K" reads as 0.24), it wins in `{U-value}`, `{ThermalTransmittance}` and IFC; the worked-out `{UValue}` stays
  the layers' value. A text that is not a number ("see the test report") is kept as text and IFC takes the worked-out one.
- **Tags and schedules**: `{U-value}`, `{Rw}`, `{Fire rating}`, `{Vapour control}` and the extras by name; a field
  schedule of walls takes them as columns; the built-in Acoustic rating tag (`{AcousticRating}`) reads Rw.
- **IFC**: FireRating in `Pset_WallCommon` (on the type, or the wall's own); ThermalTransmittance in `Pset_WallCommon`
  (typed, else worked out, for walls, slabs and roofs); Rw also as `Pset_WallCommon.AcousticRating` (an IfcLabel, as IFC
  defines it); U-value text, Rw, vapour control and the extras in `Lapin_Wall` (never a `Pset_` prefix).

## Stage 2: floors, roofs and the type schedule (proposed)

- The same layer for slab types and roof build-ups: U-value, impact sound Ln,w, airborne Rw, fire resistance (REI),
  vapour control; `Pset_SlabCommon` / `Pset_RoofCommon` FireRating and AcousticRating, the rest in `Lapin_Slab` / `Lapin_Roof`.
- The **Type assemblies** schedule gains the data as columns after U (Rw, Fire rating, Vapour control, the extras that
  any type has), so the wall type schedule shows them without building a field schedule.
- IFC import: `Pset_WallCommon.FireRating` / `AcousticRating` / `ThermalTransmittance` of a recognised wall type become
  its data, so the round trip is lossless (today they are kept as the imported sets and tags read them).

## Stage 3: layers bridged by studs (EN ISO 6946 § 6.7, built, decisions 1880–1882)

Andras answered the question of the input (topic 412, post 3, 08.12.2026): *"I would give the input as stud width and
centre-to-centre spacing, derived fraction displayed, direct-fraction entry as a labelled fallback. Where the wall is a configured
timber-frame type, derive both from the framing so the correction follows the module."* Built that way:

- **The data**: a layer's `bridge` (`MaterialLayer.Bridge`, `LayerBridge`): the studs' material (an IfcMaterial), their **width**
  and **centre-to-centre spacing**, or the **fraction** typed as the fallback. Width and spacing win: given with them, a fraction is
  dropped, since it is worked out from them on every ask (`Share = width / spacing`), never stored. Commands take it in a layer as
  `bridge: {material, width, spacing}` or `{material, fraction}` (`LayerSets.ParseBridge`: material required; width and spacing
  together, spacing over width; a fraction between 0 and 1), so `architecture.createWallType` / `updateWallType` set it, one undo
  step; the type files (JSON) carry it.
- **The calculation** (`Thermal.Of`, `Thermal.Limits`): the stud's λ as a layer's (its material's own, else Lapin's indicative one
  by name, marked). The upper limit R'T: one section through the whole depth for each way of meeting the bridged layers (insulation
  or stud), each Rsi + Σ R + Rse, combined in parallel by area (1/R'T = Σ fq / RTq; with several bridged layers the fractions
  multiply). The lower limit R''T: each bridged layer's resistance in parallel (1/R''j = (1 − f)/Rins + f/Rstud), the layers in
  series. RT = (R'T + R''T) / 2, U = 1/RT, e = (R'T − R''T) / (2 RT); all derived on every ask. A worked example computed by hand
  is the test (`UValueStudBridgeTests`: 12.5 gypsum / 150 wool λ 0.04 with studs 50 at 625, λ 0.12 / 60 fibreboard λ 0.05:
  R'T 4.8097, R''T 4.6528, U 0.2114, e 1.66 %).
- **Metal studs** (λ ≥ 10 W/mK: steel, aluminium, stainless): flagged, not computed (§ 6.7.1 excludes them); U incomplete with a
  note, the layer listed as missing "(metal studs)"; the typed U-value of the wall data remains the way to give one.
- **Timber-frame types** (the `wood` module, `FrameSpec`): `Thermal.AddFraming` lets a module give the studs; `WoodModule.StudBridge`
  bridges the core of a wall (or wall type) whose type has a timber frame with the frame's stud width (the section's first size,
  along the wall) and spacing, live: changing the frame changes U at once. The studs' material is the one the core's own bridge
  names, else the project's timber material, else "Timber" (Lapin's indicative softwood). Without the frame, the layer's own
  bridge (if any) applies again.
- **Shown**: Wall types → the layer's **Studs through the layer** button opens a row under it (material, stud width, spacing,
  *Or the fraction* as the fallback, "Studs take 7.5 %"); on a timber-frame core the width and spacing are the frame's, shown,
  not typed. The properties' **Thermal** section names the studs under the layer and shows R'T, R''T and e. The **Type assemblies**
  schedule marks a bridged layer in its λ cell ("0.04 + studs 0.13 (7.5 %)"). IFC's ThermalTransmittance and the fields
  `{UValue}`, `{RValue}`, `{ThermalTransmittance}` take the bridged value.
- **Left out**: linear thermal bridges at junctions (Ψ), as Andras proposed; the energy export (gbXML, IDF) still writes the layers
  as homogeneous (a bridged layer's equivalent λ there is a later step); floors and roofs (joists) can take the same `bridge` once
  their dialogs offer it.

## Open questions for the user

1. Rw also as `Pset_WallCommon.AcousticRating` (done) — keep it, or only in `Lapin_Wall` as the poster asked?
   Recommended: keep it; IFC defines AcousticRating as a label, other tools read it, and `Lapin_Wall` keeps Rw as typed.
2. Stage 2 before stage 3? Recommended: stage 3 first (it changes numbers users see; floors can reuse the layer later).
3. Bridged layers as a fraction typed by the user, or stud width/spacing? **Answered by Andras (topic 412, post 3):** width and
   spacing, the fraction derived and shown, the fraction typed as a labelled fallback; a timber-frame type's from its framing. Built
   (decisions 1880–1882).
