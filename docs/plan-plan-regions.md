# Plan regions: a part of a plan with its own view range: plan

Asked on the forum, topic 414 (Rychlas, 07.12.2026, a repost of an earlier request that had not been answered; Andras seconded it). Revit's Plan Region, made better: convert a drafted shape, draw it from a room, draw the annotations inside properly, and edit the elements through it. For buildings whose parts sit at different floor heights, split levels and sloped sites. Decision 1661. **Status (20.12.2026): R1 and R2 built (decision 4000), R3 and R4 built (decisions 4123–4127)** (`PlanRegions.cs`, `PlanRegionRooms.cs`, `PlanRegionShapes.cs`, `ui/src/modules/core/planRegions.tsx`; R3–R4: the merged drawing tested for dimensions, tags, picking and snaps, spot levels and stairs read the region's cut, floor hatches, shadows and furniture masks per side, the outline's print tick in view styles, duplicate with detailing, From room with several rooms by Shift-click); R5 proposed; another storey inside a region (§5) built 27.12.2026 (decisions 4731–4732); §6 E2, the tools kept to a region, built 27.12.2026 (decisions 4780–4784). File references in §1 are to `main` at e86c0f5af.

## 1. What exists (verified)

- **A plan's view range** (`Lapin.Drawing/Views/ViewRange.cs`): Top, Bottom and Depth, each on a level (`self`, `above`, `below`, `unlimited`) plus an offset, and the cut height (`cutHeight`) on the `LapinView`; checked in Revit's order (`ViewRanges.Problems`), resolved to elevations (`ViewRanges.Resolve`) and turned into the plan's bands (`ViewRanges.Bands`). The view settings edit it (`view.range`, `view.setRange` in `Views.cs`).
- **Plans honour the range below their level** (decision 1186, `PlanReach`): a plan whose range reaches down draws other storeys' elements under its cut, seen from above.
- **One resolver** (`VisibilityGraphics`) decides what a view shows; **view crop and annotation crop** (decision 499, `ViewCrops`, `Active.Clip`) cut the model's pens and the annotation marks to a region, which is the clipping a plan region needs; **detail callouts** (decision 594) draw a region of a view at another scale.
- **Snaps take only what the view shows** (decision 491), and dimensions, tags and picking work on the view's drawing (`ViewDrawing`: cuts, pens, marks with their owners).
- **Rooms** give their outline in plan (`Plan` item of kind `room`), and drafted closed shapes (polylines, rectangles, circles) exist.

Nothing lets one part of a plan use a range of its own: that is the request.

## 2. The design

- A **plan region** is a view-owned annotation (`IfcAnnotation`, predefined `PLANREGION`, `viewId`), like a crop: a closed outline (lines and arcs, by the one rule for curves), its own `cutHeight` and `viewRange` (the same records as the view's), a name. It is view data: not written to IFC as a building element.
- **Drawing it** (`Views.Render`): the view is generated as today with the regions' outlines cut out, then each region is generated with its own range and clipped to its outline (the crop's routines, inside instead of outside), and the pieces are merged into one `ViewDrawing`. An element crossing the boundary is drawn per side by the range of that side (Revit's way); the boundary itself draws no line on the model. Regions may not overlap (refused when drawn or edited).
- **The outline** is a mark of a new annotation category **Plan regions** (Visibility / Graphics), shown while editing and not printed by default; a tick in the view settings prints it.
- **Annotations (C).** Annotations are never clipped by a region: dimensions, tags, room stamps, texts are drawn over the merged drawing. Because they read the merged drawing, a dimension or tag placed inside a region holds on what the region shows (the cut of a wall at the region's height, a window seen there), and a room stamp inside it reads the room as the region cuts it.
- **Editing through it (D).** Picking, grips, snaps and temporary dimensions read the merged drawing, so an element shown in a region is selected and edited as anywhere else in the plan; placing a door in a wall shown in a region uses that wall. A tool that asks "what is at the cut" (walls by face, Trace building, Exterior dimensions) asks the merged drawing.
- **Plans only:** floor plans and reflected ceiling plans (`look: up`, where the range is read upward), as in Revit. Sections and elevations already have their own depth and the section box.

## 3. Stages

- **R1. The engine.** The `PLANREGION` annotation, `view.addPlanRegion {viewId, outline, cutHeight?, viewRange?}`, `view.updatePlanRegion`, delete through the usual delete; the merged render; `ViewRanges.Problems` per region. Tests: a split-level model (a mezzanine 1.5 m up, a sloped-site storey): the walls in the region cut at its height, the rest at the plan's; a wall across the boundary drawn per side; overlap refused; a plan with no region draws byte for byte as before.
- **R2. The tools.** View → **Plan region** (PR): draw a rectangle, polygon or circle (the bar as the crop and callout tools); **From shape** (A): pick a closed drafted shape, the region takes its outline (the shape stays or is removed, a tick); **From room** (B): click rooms, the region takes their outline, pushed out to the walls' outer faces by default (so the walls bounding the room are in it), or to their centres, a choice in the bar. Grips on the outline; Properties: the region's cut height and range, with the same range editor as the view's.
- **R3. Annotations and editing.** Dimensions' association, tags, room stamps, snaps, picking and temporary dimensions on the merged drawing; tested by placing a dimension on a wall cut only in the region and tagging a window seen only there.
- **R4. Output.** Sheets, PDF, DXF and the drawing exports print what the view shows (they already go through the view's drawing); the Plan regions category in Visibility / Graphics and view templates; duplicate view with detailing copies the regions.
- **R5. Later.** A region that follows its room (the outline derived from the room on every ask, by the principle that what can be worked out is not stored); a region's range relative to another storey (a split level's own level).

## 4. Open questions (with recommendations)

1. **Region from a room: the room's inner outline or the walls around it?** Recommended: to the walls' outer faces, so the room's walls are drawn at the region's height; the bar offers inner outline and wall centres too.
2. **Should a region from a room follow the room afterwards?** Recommended: yes, as an option in R5, off by default (a region drawn by hand never moves by itself).
3. **Print the outline?** Recommended: no by default, a view setting to print it.
4. **Overlapping regions?** Recommended: refused, as in Revit; two levels of detail in one spot are a callout's job.

## 5. Another floor inside a region (forum topic 635; built 27.12.2026, decisions 4663, 4731–4732)

Before: a region's range could reach **down** (its bottom and view depth below its own level, `PlanReach.Below` drawing the lower storeys seen from above, `PlanRegionReachTests`). Asked: a floor **above**, or another floor drawn at its own cut, inside the outline (split levels, mezzanines, an upper storey's overhang).

The user's answers (27.12.2026): the other floor cut at its own height; halftone by default, or configurable.

Built (`PlanRegions.AsView`, `Views.WithRegions`, `PlanRegionStoreyTests`, the region's Properties in `ui/src/modules/core/planRegions.tsx`):

- A region keeps an optional **Shows level** (`showsStorey`, a storey id; `view.addPlanRegion` / `view.updatePlanRegion`). Set, the region's outline is that storey's plan: its elements drawn in place of the host plan's own storey there, cut at that storey's own plan cut and range (its floor plan view's, else the default 1.20 m), worked out on every ask, so changing that plan's cut changes the region. The region's own cut height and range rows give way to the resolved cut while it shows another storey; set back to the plan's level, they apply again.
- **Graphics** (`showsGraphics`): `halftone` (the default) keeps the host plan's settings and greys what the region draws of the other storey when the plan is rendered (per element, so an element the plan also draws outside the region, a wall cut by both, keeps its pens); `own` takes the other storey's floor plan's settings (its style, Visibility / Graphics, hidden elements, storeys shown), not greyed.
- **View style** (`showsStyle`): a view style (Lapin's view templates) the region is drawn in, whichever storey it shows; none, the plan's (or with `own`, the other plan's).
- A region showing a level above has its own plan's depth (to its level), so the host floor does not show through. The plan's look (a reflected ceiling plan) is kept.
- Built in the engine's plan pass, as the region's range is, so sheets, the PDF and the DXF print it; picking, snaps, dimensions, tags and spot levels read it through `PlanRegions.At`.

Left: a region's other storey as a *reference* only (unpickable) if users ask for it.

## 6. Entering a region as a plan of its own (forum topic 635, Rychlas's post 3; proposed, decision 4735; E2 built 27.12.2026 without E1, decisions 4780–4784)

What is asked: double-click a region to "enter" it, as a virtual plan view. Outside the outline the plan is drawn semi-transparent and locked; inside it every tool works as on a plan: Room, Room dimensions and the automatic dimensions keep to the boundary, and annotations made there belong to the region. The region has its own range and level of development, specific or inherited from the plan. Back on the plan, what was annotated inside shows in the region, with an option to let annotations reach past the outline.

What exists: annotations are already never clipped by a region and read the merged drawing (§2 C, R3), so a dimension or tag placed inside a region holds on what the region draws. A region already has its own range, and since decision 4731 its own storey and graphics (§5). What is missing: an editing mode scoped to the outline, the region's own LOD, and tools (rooms, automatic dimensions) bounded by the outline.

Proposal, in stages:
- **E1. Edit region.** Double-click a region's outline, or **Edit region** in its contextual bar. The plan dims outside the outline (the halftone pass, decision 4732) and picking takes only what the region draws; Esc or **Finish** leaves. One undo step per edit, as now.
- **E2. Bounded tools.** While editing, Room by click, automatic dimensions (docs/plan-dimension-chains.md) and Tag by category take only elements inside the outline. Annotations made there get `regionId`, so they move and delete with the region and can be hidden with it.
  **Built (27.12.2026, decisions 4780–4784), before E1 by the user's choice:** the bounded tools work without the edit mode. Room (by a click, and **Fill the region**: `architecture.addRooms`), Room dimensions, Exterior dimensions and Tag by category take `region` (a region's id; scripts and MCP the same), and the engine keeps them to its outline, reading what the region draws (`PlanRegions.ScopeOf`, `AsView`): the storey it shows, at its cut. Annotations made so stay the plan's (no `regionId`, the user's choice). How the region is chosen: a **Within region** list in the Room tool's bar and in Tag by category, shown only when the plan has regions, the selected region first; Room dimensions and Exterior dimensions keep to a selected region, as they keep to selected rooms or walls; and an **Inside the region** row in the region's Properties runs the four. Choices made: a room reaching past the outline is refused, not clipped (a clipped room would stop following its walls); a room in a region cut at its own height is found at that plane (`boundsAt` on the room); exterior strings carry `inRegion`, so they are replaced and updated within their region only. Tests: `PlanRegionScopeTests`; scene `views-plan-region-tools`.
- **E3. Its own LOD and view style.** The view style is built (`showsStyle`); add `detail` (LOD) per region, inherited by default.
- **E4. Clipped annotations, optional.** A region tick keeps its annotations inside the outline (the annotation crop's routine); off by default, since annotations reach past it today.

Questions for the user: (1) is the "enter" mode worth it now that annotations already work across regions, or only E2's bounded tools? (2) should annotations made in a region belong to it (`regionId`), or stay the plan's as now? (3) should a region's own LOD come before E1?
