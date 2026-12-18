# Roof drawings: the roof plan and the roof framing plan

Decision 1100 (forum topic 367, ravk, 0.1.2557 web; 04.12.2026). The wall plate's settings are decision 1099.

## The request

A user asked for two drawings every roof project delivers:

1. A **roof plan**: the roof seen from above with its slopes (pitch arrows), its dimensions, its parts (covering, roof windows, dormers), and the gutters with their sizes and falls.
2. A **roof framing plan**: the timber members drawn, dimensioned and labelled (marks, sections).

They tried what a user of other BIM programs would try: they added a level above the roof and enlarged its plan's view range down to the roof. Nothing showed.

## What there was (0.1.2557)

- `IfcRoof` is in `Generator.SymbolicInPlan` (`engine/src/Platform/Lapin.Drawing/Views/Generator.cs`): a plan never cut or projected a roof's body, only its own plan symbols (`Roof.cs`, `Whole`: the eave outline as "overhead", the ridge, hip, valley and break lines, the automatic downpipes' feet as small circles). `Views.cs` draws the first four as dashed overhead lines.
- Those symbols come only from the element's own storey (`Views.Gather`, `symbolsHere`). A plan of another storey skipped the roof entirely, even when View → Storeys shown listed the roof's storey. So the plan above the roof was empty, whatever its range.
- The slope markers (arrow and pitch on each eave) are grips of a selected roof (`ui/src/modules/architecture/roofEdges.ts`, decision 702). They are never printed.
- There is no roof tag type; only the build-up tag takes roofs (`Standards.cs`). Roof timber members are parts `timber:<role>:<n>` and `truss:<n>:<role>:<n>`, with a `roofTimber` part tag source (`RoofTimberSchedule.cs`), but no view draws them as members to click.
- `docs/plan-roof-framing.md` ("Mai târziu") lists the framing plan as a drawing of its own, for later.

## Stage 1: the roof seen from above in plans (built, decision 1100)

**Rule.** A plan seen from above (not a reflected ceiling plan, not a site plan) whose cut is above a roof's body (its framing aside), and whose range reaches down to the roof's top, draws the roof's body as seen from above. This applies to any storey the roof stands on. The plan draws the covering's outline and edges (eaves, verges, ridges, hips and valleys, because the planes meet there at an angle), the gutters, the roof windows, the dormers and the snow guards, all as seen lines (or beyond lines past the range's beyond depth). `PlanRoofs.SeenFromAbove` decides it, and `Views.Gather` gives the parts `CutInPlan` so the generator projects them through the same hidden-line path as every element under the cut. So the Chords rule, the material seams, Visibility / Graphics (the view's hidden parts and categories), the pens and the crop all apply as they do to other elements.

- **Hidden lines.** The roof's own hidden lines are left out (`DrawPart.NoHidden`). Without that, the covering's underside and the deck under it would be dashed under every slope.
- **The framing.** The `timber:` and `truss:` members are not projected. They lie under the covering, and a plan seeing the roof from above would hide them anyway. Leaving them out also keeps the drawing fast. They belong to the framing plan (stage 2).
- **Downpipes.** A downpipe whose top is under the cut draws its body as well, seen from above (a circle at the outlet).
- **Unchanged cases.** A roof over the cut, or crossing it, draws as before: its symbols, dashed overhead, in its own storey's plan. A roof under the range's bottom draws nothing in another storey's plan; in its own storey's plan it keeps its symbols, as before.
- **Storeys shown.** A plan that shows the roof's storey (View → Storeys shown, `view.setStoreys`) now also draws a roof over or across its cut by its symbols, as the roof's own storey's plan does. Before, roofs were the one class dropped there.
- **Snaps and picking.** The drawn lines are the drawing's own. The plan's canvas snaps to them (endpoints, midpoints, along lines) and the pick marks carry them, so the linear dimension tool measures eave to eave, eave to ridge or the overhang, and a click on the roof selects it. The roof's own plan items (its modelling lines) still belong to its storey only.

**Slope arrows** (`RoofPlanMarks`). In such a plan each roof plane gets an arrow pointing downhill at its middle, with its pitch in degrees (`28°`, `27.5°`). The arrow is drawn as the floors' fall arrows are (`FloorSlopes.SlopeArrow`). Each gutter that falls (the roof's **Gutter fall**, mm/m) gets an arrow beside it, on its outer side, from each high point towards the downpipe it drains to, with the fall as a grade (`0.50 %`). The arrows show at 1:200 and larger: a roof plan's usual scale is 1:100, where the floors' fall marks (1:50 and larger by default) would hide them. Planes too small on paper for an arrow get none. A barrel roof gets no pitch arrows; a flat roof gets none.

**Projects saved before** draw exactly as they did, except the plans that look down on a roof, where nothing was drawn before.

## Stage 1b: the range, slope tags, levels and Tag by Category (built, decisions 1186–1189)

ravk's follow-up (forum topic 367, post 3; topic 364, post 7, with his `szkieletowy.lapin` and `A-102 Sheet.pdf`) found four things. Reproduced with his file in the engine:

- **The rest of the range was missing (1186).** The roof plan of Level 3 (+6.00, range Bottom and Depth unlimited) drew the roofs, but not the ground floor's stair, sofa, box and walls beside them, while sections showed everything. Two causes: `Views.Gather` kept another storey's elements out of a plan unless **Storeys shown** named their storey (roofs alone were let in by stage 1); and a Bottom set to *unlimited* resolved to the plan's own level (`ViewRanges.Resolve`), so everything under it was drawn *beyond* (faint) however deep Depth reached. Now a plan whose range reaches under its own level (`PlanReach.Below`) draws every element of a storey under its cut whose body reaches into the range (`PlanReach.Holds`), seen from above (`CutInPlan`, `NoHidden`, as the roofs), through the same generator, Visibility / Graphics, pens and crop; and an unlimited Bottom resolves to no limit. A plan whose range ends on its own floor (every default plan) is unchanged.
- **The arrows were fixed graphics (1188).** They stay the default, but the view style has a new field `slopeArrows` (on unless false; **Roof slope arrows** in a plan's view settings): off, the planes' pitch arrows and a flat roof's falls arrows are not drawn; the gutters' fall arrows stay (they belong to the gutter, a later tag). The slope tags replace them.
- **Slope and level tags in plans read nothing (1187).** A slope dimension on a plan measured its own plan line's rise over run (∞ for one drawn up the sheet, 0.0 % across). Now it holds on the element under its first point (`host`, as spot levels since decision 1070) and reads the slope of that element's face the plan sees there (`DimensionKinds.SlopeAt`), its arrow drawn downhill; a slope tag drawn before reads the element under it now (no `host` at all), and `host: false` keeps the old measure. Spot levels: `SurfaceUnder` looked only at the plan's own storey and only at faces under the cut, so in the roof plan (roofs on the ground floor) every spot wrote +6.00, and on the ground floor the box (1.48 m, cut at 1.20) and the stair's landing (+1.50) wrote ±0.00. Now `DimensionKinds.Shown` lists what the plan shows (its storey, Storeys shown, the range under its level, the roofs it looks down on) and `SeenFace` reads, at the point, the highest face looking up under the cut, else the top of a body the cut passes through, or a stair's or ramp's tread or landing over the cut (a face covered by another part lying on it, a tread's structure under its finish, skipped). ravk's spots placed again read +1.48, +1.50, +5.19 and +3.14; those placed before keep the storey's level (decision 1070), so he places them again.
- **Tag by Category (1189, stage 1).** `view.tagByCategory {viewId, categories}` (one undo step) and `view.tagCategories {viewId}`, run through `ICategoryTags` services: the drafting module's `slopes` (one slope tag per sloping plane of a roof, floor or ramp the plan sees from above, at its middle, a plane already tagged left alone; the roofs' arrows then off in that view) and `levels` (a spot level on each roof's ridge middle and each floor's largest face), the architecture module's `doors` and `windows` (`OpeningMarkers.TagAll`, one class). Annotate → **Tag by category…** (TAGCAT) opens the dialog. On ravk's roof plan it places 11 slope tags (28.0°) and 4 spot levels (+5.04, +5.15, +5.48, +3.10).

Left for later: gutter fall tags (the arrows stay), tags on stairs' landings and ramps' levels by category, rooms (their stamps are drawn already), a category of the user's own tag types (a parameter tag on every element of a class), and Tag by Category in sections and elevations (level tags on each roof's ridge and eaves).

## Stage 2: the roof framing plan (proposed)

A plan of its own kind of drawing, with the members drawn and taggable.

- **The view.** A plan option "Roof framing" (`view.create {kind: "plan", framing: true}`, or a view style "Roof framing"). It draws the roofs under its cut without their covering, layers and deck, and draws every `timber:` and `truss:` member as seen from above. Each member is drawn by its outline at LOD 300 and higher, and by its axis line at LOD 200 (the steel sticks' mechanism, `IStickAxes`, decision 405). Hidden lines are off; members under other members show where they are not covered.
- **Visibility / Graphics subcategories for roofs.** Today the category `roofs` has only `LayerSubs`. It needs:
  - `covering` (covering, layers, deck, dormer roofs)
  - `framing` (timber and trusses, with a sub-subcategory per role if asked: plates, rafters, purlins, ridge, hips, collars, chords and webs)
  - `gutters` (gutters, downpipes)
  - `openings` (roof windows, dormer walls, glass)
  - `snowGuards`

  The framing plan is then a plan whose Visibility / Graphics hides `roofs/covering`. The same switches let a roof plan hide the gutters, or a section show the framing alone. `PartShown` already rules parts by key, so this is a mapping of part keys to subcategories (`VisibilityGraphics.SubcategoryOf`).
- **Tags.** The `roofTimber` part tag source already exists. A tag placed on a member in the framing plan writes its mark, section and length (the cutting list's row). Members of one role in a row (the rafters) take a single tag with "×n" and a dimension of their spacing. This needs the plan to pick a part (a member) rather than the whole roof: pick marks per part key (`DLine` carries only the element today; it would carry the part key too).
- **Dimensions.** The linear dimension tool snaps to the members' drawn lines (as in stage 1). An automatic option, "Dimension the rafters", lays a chain along an eave through every rafter's axis.
- **Schedule link.** The Roof timber schedule (cutting list) placed on the same sheet. Marks match because both read `RoofTimberSchedule`.

## Stage 3: wall plate settings (decision 1099)

Built: the wall plate's generation and its settings in the roof configurator's Framing tab (decision 1099). The framing plan of stage 2 draws the plates it makes.

## Later

- **A roof tag type (built, decision PLACEHOLDER-ROOFNOT).** The tag type `roof` (Roof (pitch, area, build-up), in a new project's tag types and among the built-in ones for projects that saved theirs) writes `{roofPitch}|A = {roofArea}|{roofBuildup}`; the architecture module's `RoofFields` give `{roofPitch}`, `{roofArea}`, `{roofAreaNet}`, `{roofAreaPlan}`, `{roofCovering}` and `{roofBuildup}`, worked out on every ask (the areas from the roof's `Qto_RoofBaseQuantities`, in the project's area unit). Placed with Annotate → Tag in any view, as other tags; tags placed before keep what they wrote. Left: a tag per roof plane with that plane's own pitch (slope tags serve it today); the build-up tag lists the layers apart.
- **Gutter annotations.** Each gutter's size (width, profile) written along it, and the spot levels of its high points and outlets. Downpipes' diameters at their circles.
- **A project slope notation (built for roofs' pitches, decision PLACEHOLDER-ROOFNOT).** `slopeNotation` in the drafting standards (Roof pitch notation: `deg` the default and stored as nothing, `percent`, `ratio` 1:n, `in12` n:12, `deg-percent`; `Lapin.Drawing.SlopeNotation`) writes the roof plan's pitch arrows and the roof tag's `{roofPitch}`; projects saved before draw as they did. A project setting only: the plan asks for no per-view or per-arrow notation, and an arrow that needs its own is a slope tag. Left: the floors' fall arrows, flat roofs' and gutters' falls stay grades (%), and a slope dimension keeps its own format (`DimensionKinds.SlopeFormats`, its `auto` unchanged); whether they should follow the project's notation is open.
- **A drafting standards option for the arrows' scale** (`roofSlopeMarks`, beside `floorSlopeMarks`), and one to show the arrows in the roof's own storey's plan too, where the roof is overhead.
- **An attic plan.** A roof crossing the cut of a storey above its own (an attic) could be cut and seen below the cut, the way a wall is. Today it is drawn by its symbols when the plan shows the roof's storey.

## Open questions, with recommended answers

1. **Should the roof seen from above be halftone, as other storeys' elements can be?** Recommended: no. A roof plan's roof is the subject. Halftone stays a choice through Storeys shown → halftone only for the elements of the storeys listed there.
2. **Degrees or percent on the arrows?** Recommended: degrees, the roof's own unit and Romanian practice for pitched roofs, until a project slope notation exists (Later). Gutters in % because their falls are small (0.5 %). Answered by the project's Roof pitch notation (decision PLACEHOLDER-ROOFNOT): degrees stay the default, the office chooses another.
3. **Should the arrows show at 1:100 while the floors' fall marks don't?** Recommended: yes (1:200 and larger, a constant now). A roof plan without pitches is incomplete at its usual scale. The floors' marks are denser (spot levels, drains) and stay at 1:50.
4. **The framing plan: a view kind or a view style?** Recommended: a view style "Roof framing" (covering hidden by Visibility / Graphics), plus a "Roof framing plan" item in the New view menu that makes a plan over the roof with that style and a range reaching down to the plates. That way it is not a new kind for sheets, exports and the browser to learn.
5. **Should a roof crossing a storey's cut (an attic plan) be cut by it?** Recommended: yes, in a later stage, by the same body path (cut where the plane crosses it, seen under it). It needs a check on the framing's clutter at 1:50, so not in stage 1.
6. **Should a plan's range bring in the other storeys' elements when Storeys shown does not name them? (decision 1186)** Recommended: yes, only when the range reaches under the plan's own level (Bottom or Depth below it, or unlimited), as Revit's view range and as sections do; a plan whose range ends on its own floor keeps showing its own storey, so no existing plan changes.
7. **Should Tag by Category's slopes turn the roof's arrows off in that view? (decision 1188)** Recommended: yes, so a tag and an arrow never stand twice on a plane; the view setting brings them back. The gutters' arrows stay until gutters have tags of their own.
