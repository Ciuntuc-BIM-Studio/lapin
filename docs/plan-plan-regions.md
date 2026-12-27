# Plan regions: a part of a plan with its own view range: plan

Asked on the forum, topic 414 (Rychlas, 07.12.2026, a repost of an earlier request that had not been answered; Andras seconded it). Revit's Plan Region, made better: convert a drafted shape, draw it from a room, draw the annotations inside properly, and edit the elements through it. For buildings whose parts sit at different floor heights, split levels and sloped sites. Decision 1661. **Status (20.12.2026): R1 and R2 built (decision 4000), R3 and R4 built (decisions 4123–4127)** (`PlanRegions.cs`, `PlanRegionRooms.cs`, `PlanRegionShapes.cs`, `ui/src/modules/core/planRegions.tsx`; R3–R4: the merged drawing tested for dimensions, tags, picking and snaps, spot levels and stairs read the region's cut, floor hatches, shadows and furniture masks per side, the outline's print tick in view styles, duplicate with detailing, From room with several rooms by Shift-click); R5 proposed. File references in §1 are to `main` at e86c0f5af.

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

## 5. Another floor inside a region (forum topic 635; proposed, decision 4663)

What works today: a region's range reaches **down**. Its bottom and view depth go below its own level, `PlanReach.Below` draws the lower storeys seen from above, and `PlanRegionReachTests` checks it. What is asked for: a floor **above**, or another floor drawn at its own cut, inside the outline (split levels, mezzanines, an upper storey's overhang).

Proposal: the region gets an optional *Shows level* (a storey id). If it is set, the region's outline is drawn as that storey's plan, cut at the region's own cut height measured from that storey, with the same `VisibilityGraphics` and the host view's overrides. A *Halftone* toggle greys it, the way an underlay does. A region showing a level above has no view depth below that level, so the host floor does not show through. Built in the engine's plan pass, the way the region's range is today, so sheets, the PDF and the DXF print it as well.

Questions for the user: (1) the other floor cut at its own height, or seen from below (reflected)? (2) its own plan graphics, or the host's with halftone? (3) mostly split levels, or upper-floor outlines on a plan?
