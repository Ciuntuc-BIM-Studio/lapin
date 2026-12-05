# Roller shutters: plan

Source: forum topic 388 and GitHub issue #38 (enstusiasta-llm / entusiasta-llm, Spain, 05.12.2026), decision 1199. Asked: a
**Roller shutter** kind in Sunshades, fitted to a window like the external venetian blind, with two box positions: the
top-mounted **monoblock** (Spain's "persiana monoblock": an insulated box on top of the window frame inside the wall's thickness,
hidden behind the lintel and the facade's finish, an inspection cover on the room side; the wall opening is the window plus
the box) and the **front-mounted** box (on the facade or in the reveal, visible, for existing windows). Parts: box, a curtain of
PVC or aluminium slats, guide rails, bottom slat. State: up, down or partly lowered, per window. It shows in elevations,
sections, joinery schedules and quantities; the box matters for thermal and acoustic performance. His remark on the venetian
blind: it stays outside the wall's face (a negative distance was reset to 0) and its slats stop at 80°, so it never closes.

## What is built (stage 1, 06.12.2026)

- **A sunshade kind**, `shutter` (Sunshades.cs), IfcShadingDevice **SHUTTER** (IFC4's IfcShadingDeviceTypeEnum has it), of an
  IfcShadingDeviceType whose spec holds: `position` (monoblock, front, reveal), box height and depth, the front box's shape
  (square or rounded), how far it is set into the reveal, the guide rails' width and depth, the slats' height and thickness,
  the bottom slat's height, `lowered` (0 up … 1 down), overhangs (front only), the box's U-value and sound reduction Rw
  (indicative defaults 0.85 W/m²K and 40 dB: the manufacturer's values are the user's to set), the materials of the curtain,
  the box and the rails. Three styles: monoblock box, box on the facade (aluminium, rounded), box in the reveal.
- **The body is the engine's**, built by the same code for the element and the types dialog's preview (front, section with the
  wall's thickness round the opening, plan): the box, the rails (in the reveal between the jambs, or on the facade beside them),
  the bottom slat as far down as it is lowered, the curtain's slats above it (each a flat section rounded to its edges, so the
  joints read in elevations and sections). Parts keyed `shutter:box`, `shutter:curtain`, `shutter:rails`, `shutter:bottom`.
- **The monoblock opening.** `Openings.Place` adds the box height of a monoblock shutter on a rectangular door or window to its
  hole (an imported file's own hole wins; an arched one is not stretched). Worked out on every ask, never stored: the window
  stays at its sill, the lintel (which sits on the hole) goes over the box, the wall's cut grows, and moving the window, changing
  the type to front or reveal, or deleting the shutter give the window's own opening back. The read lists the shading devices,
  so a sunshade's edit rebuilds the walls with doors or windows (a class read; the price is small: projects have few).
  A box that would not fit (past the wall's top, into another opening) is refused when the shutter is added or its type
  changed.
- **Its state**: the type's `lowered`, and each shutter's own (`lowered` on the element: **Lowered**, **Up**, **Down**,
  **Type's state** in its Properties). The venetian blind takes the same own state.
- **Quantities** (`Lapin_SunshadeQuantities`): Length, Width (the box's depth), Height, Area, NetVolume, and `BoxLength`,
  `CurtainArea` (between the rails, its top down to the sill), `GuideRailLength` (both rails).
- **Schedules**: the shipped field template **Roller shutter schedule** (`rollerShutters`; Architecture → Roller shutter
  schedule): type, box, the windows, width, height, count, box length, curtain area, rails, the box's U; fields `shutterBox`,
  `shutterLowered`, `shutterWidth`, `shutterHeight`, `shutterBoxLength`, `shutterCurtainArea`, `shutterRails`, `shutterBoxU`
  for any field schedule; a window's or door's `rollerShutter` field names its shutter in the joinery schedules.
- **IFC**: written over its parts (with the export's grouped detail, the default), each an IfcBuildingElementPart
  USERDEFINED (Shutter box, Shutter curtain, Guide rail, Bottom slat) whose GlobalId comes from the shutter's and the part's key,
  so it stays when the shutter is lowered or its type changes; the box carries `Lapin_RollerShutterBox` (Position,
  InspectionCover, ThermalTransmittance, SoundReductionRw, Length, Height, Depth). Read back as the native shutter on its window.
- **The venetian blind**: slats to ±90° (closed); a negative distance off the wall sets it into the reveal, between the jambs,
  its box at the opening's top.

## Stages left

1. A **window's own shutter in the window dialog**: pick a shutter type in the joinery configurator, so a window type carries
   its shutter (a Spanish window is ordered with it). Today the shutter is its own element on the window, which keeps one type
   for many windows and its own state per window.
2. **Thermal**: the box's U and its area in the envelope's heat loss when Lapin has one (the energy plan); for now the value is
   carried to IFC and the schedule.
3. **Detail drawings**: the inspection cover and the box's insulation drawn at a fine scale (1:5 to 1:20) in sections.
4. **Motor or strap**: a property (manual strap, crank, motor) and the strap's box on the inside face.

## Open questions, with recommended answers

1. *Should the shutter be part of the window type instead of a sunshade?* Recommended: keep it a sunshade (asked for there;
   one shutter type for many windows; per-window state), and add stage 1 above as a link from the window type later.
2. *Curtain area for pricing: to the sill, or with the part rolled in the box?* Recommended: to the sill (what the schedule
   gives); a manufacturer's surcharge for the rolled part stays the cost article's own.
3. *Monoblock on an arched window?* Today the box is drawn but an arched opening does not grow (its arch would stretch).
   Recommended: refuse a monoblock box on an arched window with a message, unless a user needs it.
4. *Default state 0.3 (partly lowered)?* Recommended: keep it, so a new shutter reads as one in elevations; Up in Properties
   opens it.
