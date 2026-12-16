# Trace & Reference (forum topic 436, Trauma)

Partly built (16.12.2026): stage 2 (Trace, one reference), stage 4 for plans, B1 and B2 (References); see **Built** at the end. Trauma asks for Archicad's Trace & Reference (one storey over another, colour and opacity adjustable, to see whether walls and openings line up), a broader library of architectural objects that read in plan, elevation and 3D, and contextual tool suggestions beside the cursor.

## What exists

- **Plan underlay**: the **Underlay** list in the plan's bar shows another storey's plan beneath this one, faded and grey, snapped to and never picked (`ui/src/viewport/underlay.ts`, `PlanView.tsx`; the choice is the view's `underlay` property through `view.setUnderlay`, or remembered per level without an own plan). Not printed. 3D underlays of imported drawings are `underlays3d.ts`.
- **Storeys shown** in a plan view's properties prints other levels' elements (halftone optional), and the view range reaches below the level: the printed counterpart of a trace.
- **Decision 2300**: the underlay's tint colour and opacity (5-100 %), per plan. Grey at 32 % stays the default. Remembered in the browser until decision 2591, kept with the plan view since (stage 3 below).
- Furniture: `docs/plan-furniture.md` (module `furniture`, parametric low-poly types with plan symbols, elevations and 3D from the same type; sanitary group, multi-view symbols in `docs/plan-multiview-symbols.md`). A broader and finer-looking catalogue is content work, not a missing mechanism; the user's own symbols and parts editor (decision 1068) already let offices add theirs.
- Contextual editing: grips on selected elements with a cursor-side dynamic input and a right-click menu for a running tool (`docs/plan-direct-editing.md`), and the properties panel. There is no small action bar that opens beside a selected edge or element.

## Gaps

1. Overlay of any view (a section, an elevation, another plan view, a sheet region), not only a storey: Archicad's Reference accepts any view.
2. Trace as a mode: Archicad's Trace toggles with a key and can show a moving reference (Trace Reference shows one storey above or below by one click). Here the list needs three clicks.
3. Colour per overlay and two overlays at once (below in one colour, above in another).
4. ~~A look kept in the project, so a colleague sees the same~~ (done, decision 2591).
5. Contextual mini toolbar near the cursor for the selection (edge of a slab: Offset, Add vertex, Split, Fillet, Delete).

## Design

- **Stage 1 (done)**: tint and opacity of the storey underlay, per browser (decision 2300).
- **Stage 2**: **Trace** toggle (a key and a button in the plan bar) that flips the underlay on and off and cycles Below / Above / None; a second underlay (colour pair defaults: below blue, above red as in Archicad's Trace).
- **Stage 3 (done, decision 2591; T3 step 4a of docs/plan-ui-settings-inventory.md)**: the look stored on the plan view as `underlayStyle` {color?, opacity} through `view.setUnderlayStyle` (one undo step; a level's default plan becomes its plan view with it, its browser's `underlay` level going along), true north up beside it as `trueNorth` through `view.setTrueNorth`. No `IProjectUpgrade`: absent means grey 32 % and project north up. The browser's old values (`lapin.underlay.style`, `lapin.trueNorth`) are read as a plan's fallback while its view keeps none, and adopted at the first change; never written again. The plan bar is the only control; a row in the view's properties is not added.
- **Stage 4**: any plan view as the reference (`underlay` gets a view id beside a storey id); sections and elevations take another section or elevation of the same cut.
  Asked again by bakingsheep (forum topic 434: "the underlay function in sections, views, details"). A detail (a callout's view) takes its parent view or another detail at the same scale as its reference. Since decision 2291 the storey underlay is the level's plan view as shown (its drafting and an imported DXF with it), not the bare default plan.
- **Stage 5**: a contextual bar (`ui/src/shell`) driven by a per-selection list of actions declared by the modules (a module contract entry `contextActions(selection)`), shown near the cursor after the selection settles, hidden while a tool runs; configurable like the quick tools (the user's own list per element kind).

## References: a project-level list of underlays and overlays (forum topic 270, Rychlas; decision 2310)

Asked 25.11.2026 and again 09.12 ("Underlays & Overlays" as a category in the project browser). He dislikes Revit's way: imported drawings become data on the views and clutter them.

**The ask.** A project-browser category *Underlays & Overlays* (or *References*), collapsible; each row has an eye, an opacity (typed or a slider) and a **U/O** button (under or over the view). A reference is a top view or a section/side view, chosen in its properties; one click shows its properties, a double click or right-click ▸ Edit reference opens a view of its own where PDF/DXF is imported and moved, with another floor view or section shown greyed behind it to place it in space. Back in a view the eye, opacity and U/O are set per reference, and each view remembers which references are on and how. Snapping to a reference, picking its lines as drafts for Line to Wall, Wall between two lines and an offset wall (also for map data, elevation points).

**What exists.** (a) The plan's **Underlay** list: another storey's plan, faded, tint and opacity since decision 2300, snapped to, never picked, not printed. (b) PDFs, images and DXFs are imported *into a view* (File ▸ Import ▸ PDF or image…, Import DXF…; `docs/user/drafting.md`): their lines are drafting you can snap to and trace, listed under the view's imported categories and hidden there; Between two lines already takes two drafted lines of an underlay. (c) 3D underlays of imported drawings (`underlays3d.ts`). (d) Groups can be hidden per view. **Missing:** a reference that is its own object, independent of any view; one reference shown in many views; per-reference eye/opacity/U-O; Overlay (above the view); a browser category; the Edit-reference view; each view remembering its set.

**Design A: per-view underlay (what the stages above build).** The view holds one or two underlay settings (a storey or a view id, colour, opacity). Cheap, no new entity, fits the plan bar. Weak against the ask: a PDF still has to live in some view, and the same PDF in three views is imported three times or copied.

**Design B: project-level references (his idea).** A new entity `Reference` in the project, outside views:

- `Reference { id (GlobalId-like, stable), name, kind: plan | section, source: DrawingSet (drafting shapes and images of its own, as a view's drafting is, so DXF/PDF/image imports land there), placement: level + elevation + origin + rotation + scale (plan) or a section plane (side view), backdropView: the view shown greyed while editing }`.
- `ViewReferenceUse { view, reference, visible, opacity, mode: under | over, tint? }` stored on the view (absent means off), so each view remembers its set. A reference is not part of any view's own content, is not printed unless the view's use says so, and is never listed in a view's drafting.
- Edit reference opens a drafting-only editing view (the existing drafting tools and importers, a greyed backdrop view); the references are snapped to and their shapes can be picked by Line to Wall, Between two lines and Offset wall, as underlay lines are now.
- The storey underlay of this document becomes a built-in kind of reference (source = a view, not own drawing), so both designs share the row, the eye, opacity and U/O; stage 4 (any view as reference) is then the same mechanism.
- Overlay: drawn above the view's elements, still not picked and not printed by default; the view's `print` flag per use decides.

**Trade-offs.** B is cleaner for the user and removes the duplicate imports; costs a new project entity, a project-browser category, an editing view kind, a save format change (new table or JSON part; older projects have none, so no `IProjectUpgrade` is needed, only a forward-compatible reader), multiplayer commands in `EngineDispatcher.AllowedRemote`, and a decision on how the drafting renderer draws a foreign DrawingSet under or over a view (the drawing engine must draw it too if it prints, so sheets and the PDF match, as the standing principle says). A needs little but does not answer him.

**Suggested order.** Stage 3 (look on the view) and stage 4 (any view) first, as they are needed by B in any case; then B1: `Reference` entity + category + eye/opacity/U-O for plan references made from a view (no import); B2: own drawing set and Edit reference (move the PDF/DXF import there); B3: side views; B4: picking and snapping of reference lines by the wall tools.

**IFC and export.** References are working aids, not building elements: not written to IFC (no IfcAnnotation), not in quantities or schedules. When a view's use is printed, DXF/PDF/sheets draw it like the view's own drafting, with its opacity; IFC carries nothing. Saved in the `.lapin` package as a Lapin part of the core/drafting module; the DXF exported from a view includes an overlay only when asked.

**Open questions for the user** (to Rychlas too): Should a reference be allowed to print on sheets (a site map under every plan) or stay on screen only? Should the existing Underlay list (a storey) move into the new category, or stay in the plan bar with the new category only for imported drawings? Is a plan reference placed at one level (elevation) or free in height? Should two views share one reference's opacity, or does each keep its own (his text says each view remembers)?

## Open questions for the user

- Is one underlay with colour enough, or are two (below and above) wanted at once?
- Should the look live in the project (shared) or stay per person?
- Contextual bar: always on, or on a key (as Archicad's Pet Palette)?
- Library: which object kinds first (doors and windows are done; furniture, sanitary, kitchens, stairs, planting)?

## Built (16.12.2026, heavy order item 4)

The forum's answers decided two points: one reference at a time (Trauma, Luivince: two at once would confuse), and references printed only when the user asks, per plan (Rychlas). They also said the look (colour, opacity) should be personal; decision 2591 keeps it with the plan view, so that stays until Ionuț decides.

- **Stage 2, Trace** (`ui/src/viewport/traceReference.ts`, `PlanView.tsx`): **Trace** in the plan bar and Alt+T (`app.trace`) hide and show the plan's reference for the session, nothing kept, no undo step (`useTraceRef`, per plan key); the arrows button and Alt+Shift+T (`app.traceCycle`) step it to the level below, above, none (`nextTraceReference`), kept like the Underlay list. No second underlay.
- **Stage 4, plans**: `view.setUnderlay {id, storeyId | viewId}` takes another plan view or a reference (never itself, never a section or a site plan); a level's default plan becomes its plan view to keep it (`OwnView`); a drafting view takes one too (a reference's backdrop). The Underlay list's **Views and references**. Sections, elevations and details against another view of the same cut are not done.
- **B1–B2, References** (`ViewReferences.cs`, `ui/src/viewport/references.ts`, `shell/ReferencesGroup.tsx`): a reference is a drafting view marked `reference: true` (its own drawing set, as Design B asks, with no new entity class: the importers, the drafting tools and the drawing engine work on it unchanged; a drafting view's coordinates are the plan's). `reference.create {name?, viewId?}` (its backdrop the plan it was made from; a row on that plan), `view.setReference {id, ref, visible?, opacity?, over?, print? | clear}` (one undo step; the plan's `references` row). The browser's **References** (Views segment): eye, opacity, U/O and print per plan in front, Edit reference (opens it, its **Backdrop** select in the drawing view's bar, faded, snapped to), Not in this plan, Delete. A plan draws its references from their own drawings under or over its drawing and snaps to them (`useDrawings`); sheets print a reference's drafting, images and texts only where the row says `print` (`DxfXrefs.ReferencePrints`). A linked DXF is listed too: a plan's row hides it there, gives its opacity and U/O; its print stays the link's own, and a row's `visible: false` keeps it off that plan's sheets.
- **Left**: B3 (side-view references, placed on a section plane), B4 (the wall tools picking a reference's lines as drafts: Line to Wall, Between two lines, Offset wall; they snap to them now), stage 4 for sections, elevations and details, stage 5 (the contextual bar), opacity on print, a reference's own placement (move, turn, scale as a whole: today its content is moved inside it), and the look personal or shared (the forum's wish against decision 2591).
- Tests: `ViewReferenceTests` (2), `ViewUnderlayStyleTests` (one more), `traceReference.test.ts`, `browserSegments.test.ts`.
