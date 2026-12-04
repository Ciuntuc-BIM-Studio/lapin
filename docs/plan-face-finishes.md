# Face finishes: what is left after the floor's edge (forum topic 370, decision 1122)

A user asked how to give the vertical edge face of a floor its own material. The finish painter (decision 573,
docs/plan-finish-painter.md) already did it: every edge of a floor's outline is a named face (`Edge[i]`, `Faces.Slab`), painted
like a wall's side. Decision 1122 made those finishes stay on their edge when the outline is edited (`HostedParts.SlabEdges`).
This note keeps what was considered and left.

## Left

1. **Curved edges as one face.** A floor's arc edge is built as chords (`Lapin.Geometry/Chords`), and `Faces.Slab` names each
   chord as its own `Edge[i]`; the painter paints one facet per click (Whole face takes the facet, not the arc). The curved wall's
   developed frame (`FinishZones.ArcSide`) is the model: name an arc edge once, as a curve face, and develop it in the painter.
   `Faces.Slab` is also read by formwork (`Lapin.SiteWorks/Formwork.cs`), so a curve face there must keep formwork's areas.
2. **A key that survives any edit.** The edge face is still keyed by index; `SlabEdges` follows the edits that go through
   `updateSlab`, `ReplaceOutline` and the split. An outline written by another path (a future command, an import) does not
   re-key. A follow-up over `edit.EntityChanges` (as `FinishZones.HostGone` does) could catch every change, but it cannot tell a
   split's parts apart from new floors, so the split keeps its own hook.
3. **Holes' edges.** A floor's own holes and its openings have no named edge faces; a stairwell's lining is not paintable.
4. **A generic "Paint face" for any element.** Modules name the faces they want painted (`IElementFaces`); today walls, floors,
   columns and beams. Roofs' fascias, stairs' strings, Studio solids' faces (by their sketch edges) would follow the same way.
5. **A paint with no thickness.** A finish layer is a body; a 0 mm paint builds nothing. In IFC it could be an
   `IfcSurfaceStyle` on the covering or a styled item; in drawings, a line.

## Open questions, with recommended answers

1. *Should a curved edge be one face?* Yes, developed like a curved wall's side; one stage, with formwork's areas checked
   unchanged.
2. *Should the edge key become geometric (the edge's line stored with the zone)?* No for now: the index plus the re-keying on
   edits covers the commands users have; revisit if a new outline path appears.
3. *Holes' and openings' edges paintable?* Yes, named `Hole[k].Edge[i]` and `Opening[id].Edge[i]`, when a user asks.
4. *A zero-thickness paint?* Keep the 1 mm `Paint` surface finish; an IFC surface style only if an exchange needs it.
