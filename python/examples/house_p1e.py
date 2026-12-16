# %% [markdown] id="intro"
# # A P+1E house from a space layout
#
# A ground floor (P), one floor (E) and a hipped roof, on two bays by two of the structure's axes
# (docs/plan-space-layout.md). The notebook goes the way a designer does:
#
# 1. **The structure**: the axes and the walls' thicknesses, in a calculation.
# 2. **The brief and the layout**: a prompt that asks a local AI model for a first layout, and the layout itself: the
#    programme, the requirements and each storey's rooms as cuts of the outline, drawn under the cell, edited with the
#    mouse, checked ✓/✗.
# 3. **The shell and Adjust**: each storey's outline, and the lines moved toward each room's target net area.
# 4. **The build**: walls, floors, rooms, the terrace, doors and windows by rules, the stair and the roof, one undo step.
# 5. **The result**: net areas against their targets, the glazing and the requirements, kept with the project.
#
# Change an axis or a thickness, **Run all**, and the house follows; its elements keep their GlobalIds.

# %% [markdown] id="step-1"
# ## 1. The structure
#
# The axes carry the structure: exterior and load-bearing walls stand on them; everything else lies on a 10 cm module.
# The thicknesses are the walls' total thicknesses by role, and the rooms' net areas follow from them.

# %% [calc] id="axes"
# # Axes, west to east and south to north
# bay_1 = 4.20 m
# bay_2 = 3.60 m
# depth_1 = 3.60 m
# depth_2 = 4.20 m
# A_gross = (bay_1 + bay_2) · (depth_1 + depth_2) | m²
# # Storey height, floor to floor
# h_storey = 2.90 m
# # Walls by role, and the floor slab
# t_shell = 0.38 m
# t_struct = 0.25 m
# t_part = 0.10 m
# t_slab = 0.20 m

# %% [markdown] id="step-2"
# ## 2. The brief and the layout
#
# The prompt cell below asks a local Ollama model (Preferences → Python; `gemma4:12b` wrote the best layouts in our
# trials, `qwen2.5-coder:7b-instruct` also works, slowly on a busy computer) for a layout. **Generate** rewrites the
# layout cell under it (the answer uses its id, `house`) and puts a cell that builds it after the layout; Lapin reads the
# layout before keeping it and asks once for a correction when a line does not read. A prompt's answer is not kept in this
# file: the layout cell below is the kind of answer to expect, finished by hand.
#
# - The **axes** come from the calculation (`+bay_1`: one bay after the axis before).
# - The **programme**: one line per space with its function and its target **net** area (inside the walls); `stair` for
#   the stair, `outdoor terrace` for the terrace; `locked` keeps a space where it is, whatever a gesture or Adjust does.
# - The **requirements** (`need …`) are checked every time the cell runs: ✓ met, ✗ not, with why. Hover one to light
#   its rooms.
# - Each **storey** is a cut tree: `x@B [a, b]` cuts at axis B into a west and an east part, `y@2.40,4.80 [a, b, c]`
#   cuts twice into three parts, south to north. `edge … : open` leaves no wall between two spaces.
#
# Run the layout cell to draw it: tabs P and E, the floor below as a ghost. Drag a line, cut a room, paint an L, give a
# line another role: each gesture rewrites the text, and Undo under the drawing steps back.

# %% [prompt] id="brief"
# A P+1E house for 3 on the axes above (bays bay_1 and bay_2 west to east, depths depth_1 and depth_2 south to north):
# on the ground floor a living room open to the kitchen, a shower room, and the hall with the stair beside it; upstairs
# two bedrooms that open on the hall, a bathroom over the shower room, and a terrace over the living room.

# %% [layout] id="house"
# x: A=0, B=+bay_1, C=+bay_2
# y: 1=0, 2=+depth_1, 3=+depth_2
#
# living  = room Living 16 "Living room"
# kitchen = room Kitchen 13
# hall    = room Circulation 7.5 "Hall"
# wc      = room Bath 7 "Shower room"
# stair   = stair locked
# bed1    = room Bedroom 13 "Bedroom 1"
# bed2    = room Bedroom 9.5 "Bedroom 2"
# bath    = room Bath 7
# terrace = outdoor terrace
#
# need kitchen ~ living: open
# need hall ~ stair: open
# need wc door hall
# need bedroom door hall
# need bath over wc
# need hall width 1.20
#
# P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
# P edge kitchen|living: open
# P edge hall|stair: open
#
# E: x@B [ y@2 [bed1, y@6.40 [bed2, terrace]], y@2.40,4.80 [bath, hall, stair] ]
# E edge hall|stair: open

# %% [markdown] id="step-3"
# ## 3. The shell and Adjust
#
# The shell is each storey's silhouette: the exterior walls go round it, and the floor above leaves the terrace
# uncovered. **Adjust** proposes the lines moved toward each room's target net area and the requirements lines can meet
# (a door's 0.90 m, a width, an area), walls on the axes kept on them and the others on the 10 cm module; it says which
# requirements it fixes, which need a different cut, and never breaks one that was met. It changes nothing. The layout cell's **Adjust** button shows the same proposal dashed
# over the drawing, and **Accept** writes it into the cell.

# %% id="shell"
# Each storey's silhouette, and what the floor above leaves uncovered (a terrace over the living room).
for s in shell(house):
    print(f"{s['storey']}: {s['area']:.2f} m² inside, {s['outdoorArea']:.2f} m² outdoor, {len(s['tees'])} T-junctions")
    for t in s["terraces"]:
        print(f"  uncovered below: {t['area']:.2f} m², outdoor spaces on it: {', '.join(t['outdoor']) or 'none'}")

# %% id="adjust"
# Adjust, not applied: to take it, Accept it in the layout cell, or build proposal["layout"] instead of house.
thicknesses = {"shell": t_shell, "structural": t_struct, "partition": t_part}
proposal = adjust(house, {"types": thicknesses})
print(f"Adjust would move {len(proposal['moved'])} line(s):")
for s in proposal["spaces"]:
    if s["target"]:
        print(f"  {s['storey']} {s['name']}: {s['before']:.2f} → {s['after']:.2f} m² net (target {s['target']} m²)")
checks = proposal["checks"]
print(f"Requirements: {checks['before']['failed']} failing as drawn, {checks['after']['failed']} with the proposal")
for c in checks["fixed"]:
    print("  ✓ fixed:", c["need"])
for c in checks["broken"]:
    print("  ! broken:", c["need"], "—", c["why"])
for u in proposal["unmet"]:
    print("  ✗", u["message"])

# %% [markdown] id="step-4"
# ## 4. The build
#
# One undo step: the walls by role (their axis on the layout's lines, the exterior walls facing out), a floor on each
# storey with the stair's opening, the rooms in their walls, the terrace as an outdoor space (an exterior space in IFC)
# with its own floor falling to a drain and a parapet, the stair in its block, and a hipped roof over the upper floor.
# Doors and windows come from each room's function unless the rules name the room: here the living room and bedroom 1
# have their own, and the entrance is on the hall's east side. They are each room's own doors and windows, shown in the
# room's properties. Run it again after a change: the house is rebuilt and keeps its GlobalIds.

# %% id="build"
rules = {
    "types": thicknesses,
    "slab": t_slab,
    "height": h_storey,
    "openings": {
        "living": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "N", "glazing": True}],
        "bed1": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "S", "glazing": True}],
    },
    "entrance": "E",
    "stair": {"shape": "auto"},
    "outdoor": {"terrace": {"edge": "parapet", "edgeHeight": 1.0, "fall": 1.5}},
    "roof": {"kind": "hipped", "pitch": 30, "overhang": 0.6},
}
built = build(house, rules)
print("Built:", ", ".join(f"{n} {k}" for k, n in built["counts"].items() if n))
for s in built["stairs"]:
    print(f"Stair on {s['storey']}: {s['type']}, {s['footprint'][0]} × {s['footprint'][1]} m in a block of {s['block'][0]} × {s['block'][1]} m")
for r in built["roofs"]:
    print(f"Roof over {r['storey']}: {r['shape']}, {r['pitch']}°, {r['corners']} corners")
for w in built["warnings"]:
    print("  !", w)

# %% [markdown] id="step-5"
# ## 5. The result
#
# The net areas as built against the programme's targets, the glazing of each room that needs daylight (an eighth of
# its floor, Lapin's indicative share: set yours with `"glazing"` in the rules) and the requirements. The result is
# kept with the project, marked stale when the model or the code changes; **Make a document** puts it in a note.

# %% id="report"
rows = []
for a in built["areas"]:
    off = f"{100 * (a['net'] - a['target']) / a['target']:+.0f} %" if a["target"] else ""
    rows.append([a["storey"], a["name"], a["target"] or "", round(a["net"], 2), off])
lapin.out.table(rows, columns=["Storey", "Room", "Target m²", "Net m²", "Off"])
lapin.out.value("A_rooms", round(built["roomArea"], 2), "m²", label="Rooms, net")
lapin.out.value("A_outdoor", round(built["outdoorArea"], 2), "m²", label="Outdoor spaces")
lapin.out.table(
    [[g["storey"], g["space"], round(g["needed"], 2), round(g["glazed"], 2), "ok" if g["ok"] else "short"] for g in built["glazing"]],
    columns=["Storey", "Room", "Glazing needed m²", "Glazed m²", "Daylight"],
)
checks = lapin.layout.checks(house, walls=thicknesses)
failing = [c for c in checks if not c["ok"] and c["level"] != "indicative"]
lapin.out.md(f"Requirements: {len(checks) - len(failing)} of {len(checks)} met."
             + "".join(f"\n- ✗ `{c['need']}`: {c['why']}" for c in failing))

# %% [result] id="report-out"
