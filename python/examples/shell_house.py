# %% [markdown] id="start"
# # A P+1E house step by step, with the Shell
#
# The notebook does, from code, exactly the steps you take by hand in the **Shell** (Architecture → Room → Building shell):
#
# 1. **Parameters**: the axes, the setback of the upper storey, the width of the hall, the thicknesses.
# 2. **Preparation**: the axis grid and the project's storeys.
# 3. **The body**: the shell over the grid, one outline per storey.
# 4. **The set-back storey**: the south side of the upper storey pushed back, a terrace left on the slab below.
# 5. **The knives**: the axes cut by themselves; you add the hall (at a value from the notebook) and a free wall.
# 6. **The rooms**: the programme, the cells given to each room, the void of the double height, the requirements.
# 7. **The roles**: where you want no wall (kitchen–living, hall–stair).
# 8. **Checks and Adjust**: what is ✓ / ✗, what Adjust would propose (not applied).
# 9. **The style**: the Modern style: flat roof with a parapet, a glazed living room, tall windows, glass balustrades.
# 10. **The build**: walls, slabs, rooms, doors and windows, stair, roof, in a single undo step.
# 11. **A change**: a wall of the house moves only through the shell (double-click the house), not by hand.
# 12. **Change a parameter**: Run all, and the house is rebuilt with the same GlobalIds.
#
# **Before you start:** a **new** (empty) project, View → Script, choose `shell_house.py`, **Save in project**.
# The first time, press **Run all** (or start Python first, then run the cells from the top with Shift+Enter): the
# parameters cell reaches Python only if Python is running when you run it.
#
# **What you see:** each step opens the Shell in the window on its own step (`house.show("body")`, `"knives"`,
# `"rooms"`…), only to follow along: the body and its slices by storey in 3D, the knives and the cells in plan, the rooms
# coloured. It is redrawn at every change of the script. Esc leaves it without applying anything. The walls, slabs and
# rooms appear at step 10, when the house is built. With `BUILD_AS_YOU_GO = True` (the preparation cell) the house is
# built after every step too, so you also see the walls grow; `PAUSE` keeps each step on screen during a Run all.

# %% [calc] id="parameters"
# # The axes: bays from west to east, depths from south to north
# ax_1 = 4.20 m
# ax_2 = 3.60 m
# ax_3 = 4.20 m
# depth_A = 4.50 m
# depth_B = 4.50 m
# # The upper storey set back toward the north (the terrace above the living room)
# setback = 1.50 m
# # The width of the hall, from axis B toward the north
# hall_width = 1.50 m
# # The free wall between the shower and the technical room (from the west)
# x_shower = 9.90 m
# # Thicknesses by role, and the slab
# t_shell = 0.38 m
# t_struct = 0.25 m
# t_part = 0.10 m
# t_slab = 0.20 m

# %% [markdown] id="p2"
# ## 2. Preparation: the grid and the storeys
#
# The axes are the structure: exterior and load-bearing walls stand on them, and they **cut every storey** of the shell
# by themselves. A new project already has a *Ground floor* and a *First floor*; the grid is made by the cell below,
# only if there is none.

# %% id="prepare"
if "ax_1" not in globals():
    raise RuntimeError("The parameters did not reach Python: the parameters cell ran before Python started, so only the "
                       "engine calculated it. Run the parameters cell again (Python is running now) or press Run all.")
storeys = sorted(lapin.model.of("IfcBuildingStorey"), key=lambda s: s.attrs.get("elevation") or 0)
storeys = [s for s in storeys if (s.attrs.get("elevation") or 0) >= 0]
print("Storeys:", ", ".join(f"{s.name} (+{s.attrs.get('elevation') or 0:.2f})" for s in storeys))
P, E = storeys[0].name, storeys[1].name

if not list(lapin.model.of("IfcGrid")):
    g = lapin.execute("drafting.makeGrid", {"x": [ax_1, ax_2, ax_3], "y": [depth_A, depth_B]})
    print("New grid, axes:", ", ".join(g["tags"]))
else:
    print("The grid already exists: keeping it.")

# True: the house is built after every step too (the walls grow with the script); False: only at step 10.
BUILD_AS_YOU_GO = False
# How many seconds each step stays on screen during a Run all (0: no pause).
PAUSE = 2.0

# %% [markdown] id="p3"
# ## 3. The body
#
# The shell is a **parametric body** (a Studio part with *Width* and *Depth*), from the ground floor to the top of the
# last storey. Lapin cuts it at the section height of each storey: one outline per storey. Run again, the cell reuses
# the existing shell.

# %% id="body"
try:
    house = lapin.shell.get("House")
    print("The shell House exists: reusing it.")
except KeyError:
    house = lapin.shell.create("House")  # over the grid, from the first to the last axis
for s in house.storeys:
    print(f"{s['name']}: {s['area']:.2f} m², {'own outline' if s['own'] else 'as below'}")
print("Body parameters:", house.params)


def build():
    """The shell built. For a project saved before the walls were locked (decision 3841): walls moved by hand then are
    taken over first (a free knife stays exactly where the wall was, an axis moves with its wall). Today
    `house.moved()` finds nothing moved: the house changes only through the shell."""
    moved = house.moved()
    if moved["follows"]:
        print("Walls moved by hand, taken over by the shell:", len(moved["follows"]))
    answer = {m["axis"]: "move" for m in moved["axes"]}
    if answer:
        print("Walls on axes moved: moving the axes", ", ".join(answer))
    return house.build(axes=answer or None, exact=True if moved["offModule"] else None)


def show(step_name, step, storey=None):
    """The shell shown in the window on its own step (plan and 3D, only to follow along), then a pause so that it can be
    seen during a Run all; with BUILD_AS_YOU_GO, the built house too (same elements, same GlobalIds)."""
    import time
    house.show(step, storey)
    if BUILD_AS_YOU_GO:
        counts = build().get("counts") or {}
        print(f"→ built after “{step_name}”:", ", ".join(f"{n} {k}" for k, n in counts.items() if n) or "nothing new")
    if PAUSE:
        time.sleep(PAUSE)


show("body", "body")  # the body in 3D and its slice at the section height of each storey

# %% [markdown] id="p4"
# ## 4. The set-back storey
#
# The south side of the upper storey is pushed inward by `setback`. On the ground floor's slab a long strip along the
# façade stays uncovered: Lapin recognises it as a **terrace**. `reset` first, so that on a new run the setback does
# not add up.

# %% id="setback"
house.reset(E).push(E, "S", -setback)
print(f"{E}: {house.area(E):.2f} m² (the ground floor has {house.area(P):.2f} m²)")
for t in house.storey(E)["terraces"]:
    print(f"  terrace on the slab below: {t['area']:.2f} m²")
show("setback", "body", E)  # the set-back storey: its smaller slice, the terrace on the slab below

# %% [markdown] id="p5"
# ## 5. The knives
#
# Axes 2, 3 and B already cut every storey (6 cells). We add two more knives, on all storeys:
#
# - **the hall**: a line at `hall_width` from axis B, from axis 2 to the east façade. It is tied to the value in the
#   notebook, so if you change `hall_width` and press Run all, the hall moves;
# - **the shower**: a free line at `x_shower`, from the hall to the north façade (a **T**: it stops at the hall's knife).
#
# Each knife has an `id` of its own and is added only once: on a Run all it is not doubled and stays where you moved
# it (by hand or with Adjust). The hall moves by itself, through the `hall_width` value.

# %% id="knives"
def knife(id, dir, **ref):
    """A knife added only if it does not exist yet."""
    if not any(k["id"] == id for k in house.knives(P)):
        house.knife(dir, id=id, **ref)

house.inputs(hall_width=hall_width)
knife("hall_wall", "y", axis="B", value="hall_width", from_="ax.2")
knife("shower_wall", "x", at=x_shower, from_="hall_wall")
x_shower = next(k["at"] for k in house.knives(P) if k["id"] == "shower_wall")  # where it is now
print(f"The hall: {hall_width:.2f} m from axis B; the shower's wall at x = {x_shower:.3f} m")
for n in (P, E):
    cells = house.cells(n)
    print(f"{n}: {len(cells)} cells —", ", ".join(f"{c['id']} {c['area']:.1f} m²" for c in cells))
show("knives", "knives", P)  # the knives and the cells, in plan and on each storey in 3D

# %% [markdown] id="p6"
# ## 6. The rooms
#
# The programme has one entry per room, with its function and its **net** target area. The cells are given to the
# rooms by a point inside them (`cell(storey, x, y)`), so it does not matter how they are named. Several cells of the
# same room make one room, with no wall between them. On the upper storey, the cell above the living room stays a
# **void** (double height): the slab gets an opening, with a balustrade toward the bedrooms.

# %% id="rooms"
def cell(storey, x, y):
    """The cell of a storey that contains the point (x, y)."""
    for c in house.cells(storey):
        for x1, y1, x2, y2 in c["rects"] or []:
            if x1 - 1e-6 <= x <= x2 + 1e-6 and y1 - 1e-6 <= y <= y2 + 1e-6:
                return c["id"]
    raise KeyError(f"No cell on {storey} at ({x}, {y})")

X2, X3, X4 = ax_1, ax_1 + ax_2, ax_1 + ax_2 + ax_3   # axes 2, 3 and the east façade
YB, YC = depth_A, depth_A + depth_B                  # axis B and the north façade
y_hall = YB + hall_width / 2                         # a point in the hall
y_north = (YB + hall_width + YC) / 2                 # a point in the north strip

programme = [
    ("living", "Living", 34, "Living"),
    ("kitchen", "Kitchen", 18, "Kitchen"),
    ("office", "Office", 17, "Office"),
    ("hall", "Circulation", 10, "Hall"),
    ("shower", "Bath", 5.5, "Shower"),
    ("tech", "Storage", 5.5, "Technical"),
    ("bed1", "Bedroom", 16, "Bedroom 1"),
    ("bed2", "Bedroom", 9.5, "Bedroom 2"),
    ("bed3", "Bedroom", 11, "Bedroom 3"),
    ("bath", "Bath", 5.5, "Bathroom"),
    ("dressing", "Storage", 5.5, "Dressing room"),
]
for id, function, target, name in programme:
    house.room(id, function, target, name=name)
house.room("stair", kind="stair")

# The ground floor
house.assign(P, [cell(P, X2 / 2, YB / 2), cell(P, (X2 + X3) / 2, YB / 2)], "living")
house.assign(P, cell(P, (X3 + X4) / 2, YB / 2), "kitchen")
house.assign(P, cell(P, X2 / 2, (YB + YC) / 2), "office")
house.assign(P, [cell(P, (X2 + X3) / 2, y_hall), cell(P, (X3 + X4) / 2, y_hall)], "hall")
house.assign(P, cell(P, (X2 + X3) / 2, y_north), "stair")
house.assign(P, cell(P, (X3 + x_shower) / 2, y_north), "shower")
house.assign(P, cell(P, (x_shower + X4) / 2, y_north), "tech")

# The upper storey (above the living room, the west cell stays a void)
y_south_E = (setback + YB) / 2
house.void(E, cell(E, X2 / 2, y_south_E))
house.assign(E, cell(E, (X2 + X3) / 2, y_south_E), "bed2")
house.assign(E, cell(E, (X3 + X4) / 2, y_south_E), "bed3")
house.assign(E, cell(E, X2 / 2, (YB + YC) / 2), "bed1")
house.assign(E, [cell(E, (X2 + X3) / 2, y_hall), cell(E, (X3 + X4) / 2, y_hall)], "hall")
house.assign(E, cell(E, (X2 + X3) / 2, y_north), "stair")
house.assign(E, cell(E, (X3 + x_shower) / 2, y_north), "bath")
house.assign(E, cell(E, (x_shower + X4) / 2, y_north), "dressing")

house.needs(
    "kitchen ~ living: open",
    "hall ~ stair: open",
    "office door hall",
    "shower door hall",
    "bed1 door hall",
    "bed2 door hall",
    "bed3 door hall",
    "bath over shower",
    "hall width 1.20",
)
for p in house.programme:
    print(f"{p.get('name') or p['id']:<14} {p['area']:6.2f} m² gross" + (f"  (target {p['target']} m² net)" if p.get("target") else ""))
show("rooms", "rooms", P)  # the cells coloured by room
show("rooms, upper storey", "rooms", E)  # the bedrooms, the bathroom and the void above the living room

# %% [markdown] id="p7"
# ## 7. The roles
#
# By default: the outline is an exterior wall, a line on an axis is a load-bearing wall, the rest are partitions. Here
# the kitchen is open to the living room and the hall to the stair, on both storeys: no wall, only a dividing line.

# %% id="roles"
house.edge(P, "kitchen", "living", "open")
for n in (P, E):
    house.edge(n, "hall", "stair", "open")
print("Roles given: kitchen | living open, hall | stair open.")
show("roles", "roles", P)  # the lines in the style of the roles: exterior, load-bearing, partition, open

# %% [markdown] id="p8"
# ## 8. Checks and Adjust
#
# The checks are redone after every change: unassigned cells, each requirement, the targets, the stair, the indicative
# minimums. **Adjust** proposes the knives moved toward the target areas (only the free ones or those at an offset; the
# axes, the notebook's values and the outline stay). Here we only print the proposal, we do not apply it.

# %% id="checks"
problems = [c for c in house.checks if not c.get("ok")]
print(f"Checks: {len(house.checks) - len(problems)} ✓, {len(problems)} ✗")
for c in problems:
    print("  ✗", c.get("message") or c.get("need") or c)
proposal = house.adjust()
if proposal.get("ok") and proposal.get("knives"):
    for k in proposal["knives"]:
        print(f"Adjust would move the knife {k['id']}: {k['from']:.2f} → {k['to']:.2f}")
else:
    print("Adjust proposes nothing to move.")

# %% [markdown] id="p9"
# ## 9. The style
#
# A **style** is a set of build rules, saved in the project: the walls' types by role, the slab, the doors and windows,
# the stair, the terrace and the roof. You also find it in the Shell → Style → *Edit styles…*.

# %% id="style"
# Lapin's Modern style (flat roof with a parapet, a glazed living room, tall windows, glass balustrades, anthracite
# joinery), with the notebook's slab, entrance, stair and interior thicknesses. Saved in the project as "Modern house".
rules = lapin.styles("Modern", slab=t_slab, entrance="E", stair={"shape": "auto"},
                     types={"structural": t_struct, "partition": t_part})
lapin.styles.save("Modern house", rules)
house.style("Modern house")
print("The style “Modern house” (Modern, with the notebook's slab, entrance and stair) is set on the shell.")
show("style", "roof")

# %% [markdown] id="p10"
# ## 10. The build
#
# The final build (with `BUILD_AS_YOU_GO = True` the house is already built: nothing changes here, the result is only
# shown). A single undo step: the walls on the outline and on the knives, the slabs (with the openings of the stair and
# of the double height), one room per programme entry, the doors and windows by function, the entrance on the east, the
# stair and the roof. Run again, it reuses the same elements, with the same GlobalIds.

# %% id="build"
result = build()
counts = result.get("counts") or {}
print("Built:", ", ".join(f"{n} {k}" for k, n in counts.items() if n) if counts else "the house was already built, nothing to change")
for w in result.get("warnings") or []:
    print("  !", w)

# %% [markdown] id="p11"
# ## 11. A change, through the shell
#
# What the shell built is **its group** and changes only through it. A click on the house selects the group; if you try
# to move by hand the wall between the shower and the technical room, Lapin refuses and tells you where to go:
#
# - **double-click the house** opens the Shell; you drag the shower's line in the plan (or select it and type the
#   position), and the house behind is rebuilt by itself after every gesture. **Done** keeps everything as a single undo
#   step, **Cancel** puts the house back as it was, with the same GlobalIds;
# - **Explode** breaks the group into plain Lapin elements, if you want to work on them by hand (without the shell).
#
# From code, the same thing: `house.move_knife("shower_wall", to=10.30)` and then `house.build()`. The cell below only
# checks: in an old project, walls moved by hand back then would be taken over by the shell.

# %% id="hand"
moved = house.moved()  # projects saved before decision 3841: walls moved by hand then
if moved["follows"] or moved["axes"]:
    for m in moved["follows"] + moved["axes"]:
        print(f"  {m['kind']}: moved by {m['by']:+.3f} m", f"(knife {m.get('knife')})" if m.get("knife") else f"(axis {m.get('axis')})" if m.get("axis") else "")
    before = {k["id"]: k["at"] for k in house.knives(P)}
    result = build()
    after = {k["id"]: k["at"] for k in house.knives(P)}
    for id in after:
        if abs(after[id] - before.get(id, after[id])) > 1e-6:
            print(f"The knife {id}: {before[id]:.3f} → {after[id]:.3f}")
else:
    print("The house's walls change only through the shell: double-click the house and drag the shower's line in the plan,")
    print('or from code: house.move_knife("shower_wall", to=10.30), then house.build().')

# %% [markdown] id="p12"
# ## 12. Change a parameter
#
# In the parameters cell change `hall_width` (for example to 1.80 m) or `setback`, then **Run all**. The hall's knife
# follows the value, the house is rebuilt and the elements keep their GlobalIds (checked below).
#
# At the end, the summary: the areas by storey and the rooms built.

# %% id="summary"
made = {e.id for e in lapin.model.all() if isinstance(e.attrs.get("spaceLayout"), dict)}
print(f"Elements made by the shell: {len(made)}")
previous = globals().get("previous_made")
if previous:
    print(f"Against the last run: {len(made & previous)} with the same GlobalId, {len(made - previous)} new, {len(previous - made)} deleted")
previous_made = made
for s in house.storeys:
    print(f"{s['name']}: {s['area']:.2f} m² outline, {len(s['cells'])} cells")
group = house.group
if group:
    print(f"Everything is in the group “{house.name}” ({len([e for e in lapin.model.all() if e.attrs.get('spaceLayout')])} elements): "
          "a click selects it, a double-click opens the shell, Explode breaks it into plain Lapin elements.")
rooms = [e for e in lapin.model.of("IfcSpace") if isinstance(e.attrs.get("spaceLayout"), dict)]
print("Rooms:", ", ".join(sorted(e.name for e in rooms)))
