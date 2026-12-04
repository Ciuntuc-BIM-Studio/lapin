# Special shapes in the Parts editor (decision 1104)

Asked for on 04.12.2026, after the Parts editor (decision 1068, `plan-parts-editor.md`): free curves, ellipses, twists, tapers, paths in
space and free-form (SubD) bodies, all driven by the part's parameters.

## 1. Sketches

| Shape | JSON | What takes constraints |
| --- | --- | --- |
| Spline | `{type: "spline", pts: [[x, y]…], closed?}` | its points, `vertex:i` (open: `start`, `end` too); `whole` for `fix`. The curve between them takes none |
| Ellipse (whole) | `{type: "ellipse", c, m, ratio}` | points `center`, `major`, `minor`; lines `axis:0` (centre → `major`), `axis:1` (centre → `minor`): a `distance` of one is the half axis; `whole` for `fix` |

A spline is a drafted shape like any other: every view takes it (`drafting.*`), it is offset, trimmed, moved, mirrored, closed into
outlines, hatched, written to DXF as a polyline of its chords. The curve is the natural cubic spline through its points,
parametrised by its chords' lengths, periodic when closed (`Lapin.Geometry/SmoothCurve`). The ratio of an ellipse may be more than 1
(a dimension made the other half axis longer).

## 2. Bodies

New fields of `studio.addPartBody` / `updatePartBody`, each a number or a formula unless said; null clears.

| Body | Field | |
| --- | --- | --- |
| extrude | `taper` | degrees its sides lean in (out when negative) |
| extrude, sweep | `twist` | degrees its section turns by the end (about its middle; a sweep's about the path) |
| sweep | `scaleEnd` | how many times bigger its section is at the end |
| sweep | `rise`, `turns` | metres the path rises, square to its sketch; a closed path goes round `turns` times: a circle is a helix |
| sweep | `path` | `{sketch, shape?, more?: [sketch ids]}`: carried on through other sketches' lines where they meet; or `{points: [[x, y, z]…], radius? or smooth?: true}`, points in the part's space |
| loft | `smooth` | true: a smooth surface through three profiles or more |
| any | `offset` | `[x, y, z]` |

## 3. Free-form bodies

`{name, op: "subd", cage, stretch?, thickness?, side?, levels?, symmetry?, offset?, mode?, of?, material?}`: a SubD solid's cage in the
part's frame. In `studio.partTree` it is a step of kind `subd` without a sketch.

| Command | Arguments |
| --- | --- |
| `studio.addPartSubD` | `{partId, shape: box, cylinder or plane; or sourceId: a solid of the model, name?, width?, depth?, height?, segments?, sides?, thickness?, side?, mode?, of?, offset?, material?}` → `{name}` |
| `studio.partSubDSize` | `{id, body, width?, depth?, height?}`: a number is its size now, a formula its size for good, null lets go of it |
| `studio.partSubDPoints` | `{id, body, vertices: [i…], x?, y?, z?}`: a number, a formula, or null to let go of it; in the body's frame |
| `studio.partFromSubD` | `{id: a SubD solid, name?}` → `{id}`: a part of its shape with W, D and H |
| `studio.subdEdit`, `subdOp`, `subdSet` | as on a SubD solid, with `{id: a placed part, body}`; `subdSet`'s thickness may be a formula, its symmetry is x, y, z or null |
| `studio.subdCage` (query) | `{id, body}`: as a SubD solid's, and `body`, `cells` (each point's coordinates as stored, formulas as text), `local` (each point in the body's frame), `size` `[w, d, h]` of the smooth shape, `stretch` `[{by, from} or null ×3]`, `thicknessFormula?` |

- **The size** stretches the whole cage with its formula. **A point's formula** holds that coordinate whatever else is done.
- A coordinate held by a formula is not moved by dragging; an edit that numbers the points anew keeps it.
- An open cage needs a thickness.

## 4. Left out

- Tangency between a spline's end and a line; elliptical arcs in a part's sketch.
- Exact (NURBS) export of these bodies: they are written as their facets.
