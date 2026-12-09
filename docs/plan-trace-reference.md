# Trace & Reference (forum topic 436, Trauma)

Proposed. Trauma asks for Archicad's Trace & Reference (one storey over another, colour and opacity adjustable, to see whether walls and openings line up), a broader library of architectural objects that read in plan, elevation and 3D, and contextual tool suggestions beside the cursor.

## What exists

- **Plan underlay**: the **Underlay** list in the plan's bar shows another storey's plan beneath this one, faded and grey, snapped to and never picked (`ui/src/viewport/underlay.ts`, `PlanView.tsx`; the choice is the view's `underlay` property through `view.setUnderlay`, or remembered per level without an own plan). Not printed. 3D underlays of imported drawings are `underlays3d.ts`.
- **Storeys shown** in a plan view's properties prints other levels' elements (halftone optional), and the view range reaches below the level: the printed counterpart of a trace.
- **Decision 2300 (this change)**: the underlay's tint colour and opacity (5-100 %), per plan, remembered in the browser. Grey at 32 % stays the default.
- Furniture: `docs/plan-furniture.md` (module `furniture`, parametric low-poly types with plan symbols, elevations and 3D from the same type; sanitary group, multi-view symbols in `docs/plan-multiview-symbols.md`). A broader and finer-looking catalogue is content work, not a missing mechanism; the user's own symbols and parts editor (decision 1068) already let offices add theirs.
- Contextual editing: grips on selected elements with a cursor-side dynamic input and a right-click menu for a running tool (`docs/plan-direct-editing.md`), and the properties panel. There is no small action bar that opens beside a selected edge or element.

## Gaps

1. Overlay of any view (a section, an elevation, another plan view, a sheet region), not only a storey: Archicad's Reference accepts any view.
2. Trace as a mode: Archicad's Trace toggles with a key and can show a moving reference (Trace Reference shows one storey above or below by one click). Here the list needs three clicks.
3. Colour per overlay and two overlays at once (below in one colour, above in another).
4. A look kept in the project (today per browser), so a colleague sees the same.
5. Contextual mini toolbar near the cursor for the selection (edge of a slab: Offset, Add vertex, Split, Fillet, Delete).

## Design

- **Stage 1 (done)**: tint and opacity of the storey underlay, per browser.
- **Stage 2**: **Trace** toggle (a key and a button in the plan bar) that flips the underlay on and off and cycles Below / Above / None; a second underlay (colour pair defaults: below blue, above red as in Archicad's Trace).
- **Stage 3**: the look stored on the plan view (`underlayColor`, `underlayOpacity`; `IProjectUpgrade` not needed, absent means grey 32 %), with a view property row.
- **Stage 4**: any plan view as the reference (`underlay` gets a view id beside a storey id); sections and elevations take another section or elevation of the same cut.
  Asked again by bakingsheep (forum topic 434: "the underlay function in sections, views, details"). A detail (a callout's view) takes its parent view or another detail at the same scale as its reference. Since decision 2291 the storey underlay is the level's plan view as shown (its drafting and an imported DXF with it), not the bare default plan.
- **Stage 5**: a contextual bar (`ui/src/shell`) driven by a per-selection list of actions declared by the modules (a module contract entry `contextActions(selection)`), shown near the cursor after the selection settles, hidden while a tool runs; configurable like the quick tools (the user's own list per element kind).

## Open questions for the user

- Is one underlay with colour enough, or are two (below and above) wanted at once?
- Should the look live in the project (shared) or stay per person?
- Contextual bar: always on, or on a key (as Archicad's Pet Palette)?
- Library: which object kinds first (doors and windows are done; furniture, sanitary, kitchens, stairs, planting)?
