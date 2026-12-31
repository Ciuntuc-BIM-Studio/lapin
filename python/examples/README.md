# Examples

Scripts for [`lapinbim`](../README.md), the Python package that drives Lapin. Each file's header says how to run it.

- `house_p1e.py`: a ground floor, one floor and a hipped roof from a space layout (module `architecture`): axes and thicknesses in a calculation, the layout with its requirements, Adjust, then the build with rules for doors, windows, stair, terrace and roof. A notebook.
- `shell_house.py`: the same kind of house made with the Shell (module `architecture`), step by step: the grid, the body, a set-back upper storey with a terrace, the knives, the rooms, the roles, the checks, the Modern style, the build. Run all again with a changed value and the house is rebuilt with the same GlobalIds. A notebook.
- `trei_ierarhi.py`: the church of the Three Holy Hierarchs in Iași (1637–1639, as restored in 1882–1887), from the user's documentation's registers (`trei_ierarhi/DIMENSIONS.md` gives every value, its register id and whether it is measured, derived or an estimate): the triconch plan with polygonal apses, the Moldavian vaulting under two towers (pendentives, 4 + 8 oblique arches), star-plan drums, 32 registers swept round the building and a braided median belt, every element labelled with its system, zone, sources and confidence. Also a stress test of Lapin's geometry (`trei_ierarhi/FINDINGS.md`). A notebook; Run all again keeps every GlobalId.
- `truss_over_room.py`: a Warren truss over the selected room, one `IfcMember` kept live while the room changes (external geometry).
- `bridge_rebar.py`: a small road bridge with about 14,000 free rebars (module `structure`, rebar).
- `topologic_bridge.py`: a storey's rooms and their neighbours as a topologicpy CellComplex, and a shape from topologicpy pushed into Lapin (optional, needs topologicpy).
- `litestep_bridge.py`: a Lite-STEP model pushed into Lapin and kept up to date (optional sketch, needs lite_step and ifcopenshell).

## Opening one in Lapin

The notebooks (`house_p1e.py`, `shell_house.py`, `trei_ierarhi.py`) are meant for the Script panel. Start from a **new, empty project**, open **View → Script**, put the `.py` file in your scripts folder (or use Open in the panel's list), open it, press **Save in project**, then **Run all**. Python must be running when the parameters cell runs; **Restart and run all** is the safe way. See [the Script panel](../../docs/user/python.md#the-script-panel-a-notebook).

The other files are plain scripts: run them with `python python/examples/<file>.py` against the open Lapin (the desktop app, or `pnpm dev`).

The `plan-to-shell` Claude Code skill (`.claude/skills/plan-to-shell/`) has its own examples.
