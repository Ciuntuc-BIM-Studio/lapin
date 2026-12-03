# Multi-view symbols: one definition, every representation of an object

Decision 1022 (forum topic 350, 03.12.2026). Stage 1 is built; the later stages are proposed.

## 1. The request

Leo9idas asked for a **unified multi-view block**: one definition that holds every representation of an object.

- 2D plan symbols per LOD (100 / 200 / 300), picked by the view's level of development, the way native elements already follow it.
- 2D elevation and section symbols (front, side, back), so clean CAD linework replaces the projected mesh.
- The 3D body (a GLB or a Studio solid).
- Optionally a transparent PNG (trees, people in elevations), at a controllable print resolution.

He suggests it as an extension of Parts, and as a first step per-LOD plan symbols plus an elevation/section symbol on Furniture types, which already have a plan-symbol slot. His workflow today is: import a DXF, split it into a coarse plan, a fine plan and an elevation, save each with **Save as symbol…**, model or import the body, assign one plan symbol, then patch the rest by hand with Visibility/Graphics and symbols drafted in elevation views.

He also asks:

- 2a. Pictures drawn as their real image with alpha in elevations and sections.
- 2b. A picture as the elevation representation of a type.
- 3a. IFC representation subcontexts mapped to elevation and LOD slots.
- 3b. Whether the projection of repeated IfcMappedItems is cached.
- 4. How a container would be exported to IFC.

## 2. What exists, and where it falls short

| Tool | Representations it holds | Short of the request |
|---|---|---|
| **Symbols** (Save as symbol…, Manage → Symbols; `Symbols`, `SymbolRender`) | 2D linework, fills, hatches, live text, layers; model or paper scale | Placed free in one view; not tied to an object's views |
| **Furniture types** (`FurnitureModule`, `planSymbol`) | Coded body or a GLB model (`UserModels`); one plan symbol; plan mask and fill | One plan symbol for every level; elevations and sections always project the body |
| **Sanitary fixtures** | Furniture kinds (the same types and slot) | As furniture |
| **Entourage** (`Entourage`, `Entourage2d`) | Coded people and cars; picture kinds from PNG/JPEG (cards in 3D) | Silhouettes are coded; a picture is a flat rectangle in elevations |
| **Plants** (`Plantings`) | Coded species, symbols by scale, silhouettes, maquette bodies (decision 818) | Not user-defined |
| **Parts** (Studio, `Parts.cs`, docs/plan-studio-parametric.md) | Bodies, sketches, parameters, native elements; `def.planSymbol` | One plan symbol; no per-view slots |
| **Visibility/Graphics, view LOD** (`ViewDetail`, `PlanDetail`, docs/plan-visibility-graphics.md) | One resolver for what a view shows; a view's LOD 100–400 | Native elements draw themselves by LOD; a user's object has nothing to switch |
| **IFC 2D** (`IfcPlan2d.cs`, `Plan2d`, docs/spec-ifc.md) | A reference's FootPrint/Annotation plan 2D, drawn in place of its body | Plan only; reflected ceiling plans and elevation contexts are not read |

The engine already has the two hooks the request needs:

- **Plan items drawn only at some levels.** `PlanItem.MinDetail/MaxDetail` choose by the scale (a track's sleepers). Doors and windows choose by the view's LOD.
- **Silhouettes.** People, cars and plants draw flat strokes in elevations and sections in place of their body's edges (decision 341, `ElementGeometry.Silhouettes`, `Generator.DrawSilhouettes`). The body still sizes the view.

What is missing is a type-level place to put the user's symbols per view, and a rule for which one a view draws.

## 3. Options

**A. Extend furniture types only.** Add slots to the furniture spec.
- For: smallest; furniture already has the plan slot and the GLB body.
- Against: Parts, MEP devices and entourage stay apart. The confusion the user describes stays.

**B. A "representations" block any type can carry.** The same keys in any type's spec or definition: `planSymbol`, `planSymbols` {100, 200, 300}, `elevationSymbols` {front, side, back}, later `picture`. One platform helper (`TypeRepresentations`) resolves them, and one rule in `Views.Gather` draws them.
- For: one rule and one editor control for furniture, sanitary, Parts, MEP devices and picture entourage. The coded body stays the default.
- Against: each producer must hand its foot, axes and plan builder to the helper (a few lines each).

**C. Extend Parts into the container.** A Part holds bodies, sketches and elements already.
- For: what the user named; Parts export to IFC as types with representation maps.
- Against: furniture, sanitary and GLB models are not Parts. Folding them in means a migration of every furniture type. Parts are a heavier editor than a symbol slot.

## 4. Recommendation

**B, started on furniture (A as its first user), with Parts as its second user (C's benefit without the migration).**

- The slots live in the type: the spec for furniture, `def` for Parts.
- The rules live once in `Lapin.Platform/Symbols/TypeRepresentations.cs`, and the drawing once in `Views.Gather`. That keeps the standing rule of one resolver for what a view shows.
- A "multi-view object" is then any type with its slots filled. The type editor shows them as one labelled block, **Symbols by view**, so the user builds and saves one object in one place.
- The furniture library and the extension store carry the type with its symbols. The symbols travel by id today; stage 3 bundles them.

This follows the user-extensibility rule: drawn symbols configure the object, and the coded body and its coded plan stay the built-in default with the same output. A type with no slot set draws exactly as before; the stage 1 tests prove it.

## 5. How a view picks a representation

The rule is applied by the engine in `Views.Gather` for every drawing. Sheets, the PDF and DXF print what the view shows.

**Plan, by the view's level of development** (`ViewDetail.Of`; never its scale). For each LOD the type draws:
1. its symbol for that level: the highest of 100, 200, 300 not above the view's LOD (350 and 400 take 300's);
2. else the nearest coarser level that is set;
3. else the single **Plan symbol**;
4. else its body seen from above (the coded plan).

`TypeRepresentations.PlanBands` turns this into runs of levels. Each plan item carries its run (`PlanItem.Lods`), and `Gather` draws an item only when the view's LOD lies in it. The plan mask (forum topic 294) is made per run. The interface's picks and snaps follow the drawing's `lod`.

**Reflected ceiling plan** (`look: up`): no symbols, as today; a type's RCP symbol is a later slot (open question 4).

**Elevation and section, by the view's direction relative to the object.** The view's look `d` is taken in the object's frame: local x to its right, local y from its front to its back.
- `|d·y| ≥ |d·x|`: it sees the **front** (d·y > 0) or the **back**.
- Otherwise it sees a **side**: the side symbol is drawn as seen from the object's right, mirrored from its left. A mirrored piece turns its x over.
- The strokes are laid across the view scaled by `axis·right`, so an oblique view narrows them as a projection would.
- A side with no symbol draws the body.
- A section whose plane cuts the body draws the body (cut and seen). So does an elevation whose own plane (decision 460) cuts it.
- 3D views and element views (shop drawings) always draw the body.

**3D:** the body. A picture's card is a later slot.

**LOD in elevations:** stage 1 has one elevation symbol per side for every level. Per-LOD elevation symbols follow the plan's rule in stage 2 if asked.

## 6. IFC mapping (stage 4)

- **Export.** The type is written as an `IfcTypeProduct` (`IfcFurnitureType`…) whose `RepresentationMaps` are a multi-view block, as IFC4 describes the list (docs/spec-ifc.md already writes one map per type):
  - `Body` (Model/Body/MODEL_VIEW): the 3D body, as today.
  - `FootPrint` (Plan/FootPrint/PLAN_VIEW): the plan symbol. One per LOD through `IfcGeometricRepresentationSubContext.TargetScale` (100 → 1:200, 200 → 1:100, 300 → 1:50), with the LOD also named in `Lapin_Intent`.
  - `Annotation` (Elevation context, `ELEVATION_VIEW`, or `SECTION_VIEW`): the front, side and back symbols, each in the object's frame on its own plane (the front in local XZ, the side in YZ).
  - Occurrences map the type's maps through `IfcMappedItem`. An existing IFC file is never written to.
- **Import** (the answer to 3a). `IfcPlan2d` already reads FootPrint and plan-context 2D for references. Stage 4 adds:
  - plan subcontexts with a `TargetScale`, as LOD slots (≤ 1:50 → 300, ≤ 1:100 → 200, else 100);
  - `ELEVATION_VIEW` and `SECTION_VIEW` annotation maps, as side symbols, by their plane's normal;
  - `REFLECTED_PLAN_VIEW` kept for the RCP slot.
  - This applies only when the file carries them; most exporters write the body alone. A recognised element keeps the file's representations as they are, and nothing of Lapin's own is added (the faithful-import rule).

## 7. DXF import of each representation (stage 3)

**Import as a multi-view object** takes a DXF of a library object and maps its blocks or layers to slots by name: `*_PLAN_100`, `*_PLAN_300`, `*_FRONT`, `*_SIDE`, `*_BACK`, or a table the user sets once and keeps. Each slot is saved as a symbol through the existing `DXF → symbol` path, sharing its insertion point and scale. With a GLB beside it, a furniture type is made with every slot filled, in one undo step. Blocks it cannot place are listed, never dropped silently.

## 8. Pictures (2a, 2b; stage 5)

A type's `picture` slot (a project picture, as entourage picture kinds) with a height in metres or a DPI. Elevations and sections draw it as an image clipped by its alpha in the view's drawing, so transparent pixels hide nothing. This needs an image primitive in `ViewDrawing`, the pens, the PDF writer and the sheet renderer. DXF exports keep its outline. In 3D it is the card entourage already draws. It is the largest piece, because drawings have no raster element today.

## 9. Stages

| Stage | What | Tests |
|---|---|---|
| **1 (built)** | Furniture and sanitary types: `planSymbols` {100, 200, 300} with the fallback chain, `elevationSymbols` {front, side, back}. `PlanItem.Lods`, `ElementGeometry.Elevations`, drawn by `Views.Gather`. The drawing's `lod` for the interface's picks. Furniture types dialog: **Symbols by view** (six symbol pickers), its preview showing the front symbol. | `MultiviewSymbolTests` (engine); `furniture.test.ts`, `planDetail.test.ts` (UI) |
| 2 | The same slots on Parts (`def`), MEP device types and picture entourage kinds. Per-LOD elevation symbols if asked. The RCP slot. | A Part with slots in plan, elevation and section; the RCP |
| 3 | DXF import as a multi-view object; the furniture library and store packages bundle the symbols a type names; a symbol in use by a type is not deleted. | A DXF with five blocks → one type; library round trip |
| 4 | IFC export as representation maps (FootPrint per TargetScale, Elevation annotation) and import of them; a per-type projection cache (3b). | Round trip of a type with every slot; hello-wall-like fixture |
| 5 | Pictures as an elevation representation, with alpha and DPI, in drawings, sheets and the PDF. | A tree picture hiding nothing behind its clear pixels |

## 10. Answers to the user's questions

1. **Roadmap.** Yes: stage 1 is built on furniture and sanitary types, and the same slots move to Parts next (option B). Until then, his workflow is right, minus the manual LOD and elevation patching for furniture types.
2. **Pictures.** Today a picture is a card in 3D, an outline in plan and a flat rectangle in elevations. Real images with alpha, and a picture as a type's elevation, are stage 5.
3. **IFC.** 3a: stage 4 maps plan TargetScale subcontexts to LOD slots and Elevation/Section annotation maps to sides, when a file carries them. 3b: shared bodies are tessellated once (docs/plan-instancing.md), but the hidden-line projection of a view is computed per occurrence. A per-type projection cache keyed by view direction is part of stage 4.
4. **IFC export.** As an `IfcTypeProduct` with several `IfcRepresentationMap`s (Body, FootPrint per scale, Elevation annotation), occurrences as `IfcMappedItem`. It is not a body plus a custom property set; `Lapin_Intent` names only what IFC has no place for.

## 11. Open questions, with recommended answers

1. **Elevation symbols per LOD?** Recommended: not until asked. One per side for every level; the plan rule extends to them unchanged.
2. **Which side does "side" mean?** Recommended: drawn as seen from the object's right, mirrored from its left. An explicit left slot only if an asymmetric object needs it.
3. **Should a section that cuts the object use the symbol?** Recommended: no, the body is cut and seen (a cut is information). The symbol is for what the view sees beyond its plane.
4. **An RCP slot?** Recommended: yes in stage 2 (light fittings, ceiling fans). Today RCPs draw no furniture symbols.
5. **Symbols with live text in elevations** (a tag inside the symbol)? Recommended: drawn as linework only in stage 1, as the plan slot does. Texts follow when the silhouette path carries `DText`.
6. **Parts: slots on the Part's def or on each set of values?** Recommended: on the def. Values change the body, not the symbols, as with furniture.

## 12. The requester's answers (forum topic 350, 03.12.2026)

Leo9idas agreed with the six recommendations, with these additions, taken into the stages:

1. **Elevation symbols per LOD:** one per side for now, but the data keeps a level key so elevation LODs can come later without a redesign. Views at LOD 350 or 400 use the LOD 300 symbol (the nearest coarser one), as the plan rule already does.
2. **Left side:** mirroring stays the default, never a limit. The slot list leaves room for an explicit left (and any side) symbol when an asymmetric object needs one.
3. **Sections:** the body is cut and the symbol shows only what is seen beyond the plane, as recommended. A section symbol stays optional; with none, the body is drawn.
4. **RCP slot:** yes, in stage 2.
5. **Text in elevation symbols:** linework in stage 1; live text, formulas and tables, as plan symbols have them, wanted in a later stage.
6. **Parts:** symbols on the Part's definition, optional; the body stays the default. When instance values change the body much, how a symbol follows (scaled to the body's box, or one per value set) is to be decided in stage 2.

General principle, adopted: custom representations are available when needed, never mandatory for an object or a view. The end point is one container of representations (plan, elevation and section, 3D, pictures) on any type, not separate fields per family; it is the foundation for multi-view DXF blocks and IFC objects (stages 3 and 4).
