# Assembly data on layered types, and the U-value from the layer stack

Forum topics 411 and 412 (Andras, 07.12.2026): wall types should carry their performance data (U-value, Rw, fire
classification, vapour control, rows of the user's own), overridable per wall, read by schedules and tags and written to
IFC; and the U-value should be worked out from the layer stack, with the typed value winning, plus a correction for layers
bridged by studs (EN ISO 6946). Decisions 1670 (stage 1, built) and 1671 (the rest, proposed).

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

## Stage 3: layers bridged by studs (EN ISO 6946 §6.7, proposed)

- A layer may say it is **bridged**: the bridging material (timber, steel profile) and its **fraction** of the area
  (e.g. 15 % for 45 mm studs at 300 mm), or the stud width and spacing from which Lapin works the fraction out.
- The calculation then follows EN ISO 6946's combined method: the upper limit R'T (parallel paths through the
  insulation and through the studs, each a full Rsi + Σ R + Rse, combined by area fraction) and the lower limit R''T
  (each bridged layer's equivalent λ = Σ fₘ λₘ, layers in series), RT = (R'T + R''T) / 2, U = 1 / RT; the relative
  error e = (R'T − R''T) / (2 RT) is shown, as the standard asks.
- Metal studs through the insulation (where 6946 does not apply) are flagged, not computed.
- Shown in the Thermal section per layer (fraction, both limits); the Type assemblies schedule marks a bridged layer.
- Linear thermal bridges at junctions (Ψ) stay out, as Andras proposed; a typed U-value remains the way to give a
  certified or measured value.

## Open questions for the user

1. Rw also as `Pset_WallCommon.AcousticRating` (done) — keep it, or only in `Lapin_Wall` as the poster asked?
   Recommended: keep it; IFC defines AcousticRating as a label, other tools read it, and `Lapin_Wall` keeps Rw as typed.
2. Stage 2 before stage 3? Recommended: stage 3 first (it changes numbers users see; floors can reuse the layer later).
3. Bridged layers as a fraction typed by the user, or stud width/spacing? Recommended: both, the fraction derived from
   width/spacing when given, typed otherwise.
