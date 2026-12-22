# Examples

Scripts for [`lapinbim`](../README.md), the Python package that drives Lapin. Each file's header says how to run it.

- `house_p1e.py`: a ground floor, one floor and a hipped roof from a space layout (module `architecture`): axes and thicknesses in a calculation, the layout with its requirements, Adjust, then the build with rules for doors, windows, stair, terrace and roof. A notebook.
- `shell_house.py`: the same kind of house made with the Shell (module `architecture`), step by step: the grid, the body, a set-back upper storey with a terrace, the knives, the rooms, the roles, the checks, the Modern style, the build. Run all again with a changed value and the house is rebuilt with the same GlobalIds. A notebook.
- `sagrada_familia.py`: Gaudí's Sagrada Família in Barcelona as a geometry stress test of Lapin's own engine, made with Lapin's commands only (no imported meshes, no outside kernel): the Latin-cross plan in native walls and footings, the forest of double-twist columns in four orders (a star turned +θ and −θ, intersected, its points doubling at each knot), hyperbolic paraboloids, helicoid stairs, hyperboloid vaults and skylights over the whole basilica with every column's branches ending in them, the roofs over the vaults, the gables and windows, the 18 paraboloid towers with their mosaic finials (one part scaled by a formula), the four Evangelists with their symbols clustered round Jesus Christ's stepped base and cross at 172.5 m, the Nativity's portals as one parametric part with the cypress, the Passion's leaning columns, canopy and pediment of eighteen bones, the Glory's portico, the cloister round the apse, stained glass and the Schools' conoid roof. **A geometric study from public information, not an official or authoritative record of the basilica**: `sagrada_familia/DIMENSIONS.md` gives every value with its source and confidence, `sagrada_familia/FINDINGS.md` what the engine did with it (times, triangles, memory, the limits found and their repros). A notebook; Run all again keeps every GlobalId but the wall openings' (they can take each other's: FINDINGS.md, 13).
- `truss_over_room.py`: a Warren truss over the selected room, one `IfcMember` kept live while the room changes (external geometry).
- `bridge_rebar.py`: a small road bridge with about 14,000 free rebars (module `structure`, rebar).
- `topologic_bridge.py`: a storey's rooms and their neighbours as a topologicpy CellComplex, and a shape from topologicpy pushed into Lapin (optional, needs topologicpy).
- `litestep_bridge.py`: a Lite-STEP model pushed into Lapin and kept up to date (optional sketch, needs lite_step and ifcopenshell).

## Opening one in Lapin

The notebooks (`house_p1e.py`, `shell_house.py`, `sagrada_familia.py`) are meant for the Script panel. Start from a **new, empty project**, open **View → Script**, put the `.py` file in your scripts folder (or use Open in the panel's list), open it, press **Save in project**, then **Run all**. Python must be running when the parameters cell runs; **Restart and run all** is the safe way. See [the Script panel](../../docs/user/python.md#the-script-panel-a-notebook).

The other files are plain scripts: run them with `python python/examples/<file>.py` against the open Lapin (the desktop app, or `pnpm dev`).

The `plan-to-shell` Claude Code skill (`.claude/skills/plan-to-shell/`) has its own examples.
