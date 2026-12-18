# %% [markdown] id="start"
# # House A, from the drawing `house-a-plan.png`
#
# Made by the **plan-to-shell** skill from a dimensioned ground-floor plan (1:100) whose note says the first floor is
# identical. The interpretation below was shown to the user and confirmed before anything was built.
#
# | What | From the drawing |
# |---|---|
# | Body | 12.00 × 9.00 m (axes 1–3 × A–C), storey height 3.00 m, P + 1 identical |
# | Axes | x: 1 at 0, 2 at 6.00, 3 at 12.00; y: A at 0, B at 4.50, C at 9.00 |
# | Hall | east–west, 1.50 m north of axis B (y 4.50–6.00), the whole width; entrance on the east facade |
# | South | living 7.20 × 4.50 (32.40 m²), kitchen 4.80 × 4.50 (21.60 m²), **open** to each other (dashed line) |
# | North | bedroom 6.00 × 3.00 (18.00), bath 2.70 × 3.00 (8.10), stair 3.30 × 3.00 (9.90), open to the hall, going up north |
# | Glazing | the living room's south wall, floor to ceiling, 0.60–6.90 m from the west facade |
# | ? | the written areas are axis to axis (gross), not net; the roof is not drawn (flat roof of the Modern style assumed) |
#
# Each step shows the shell in the window (`casa.show(step)`); the house is built once, in the `build` cell.

# %% [calc] id="params"
# # Axes: bays west to east, depths south to north
# bay_1 = 6.00 m
# bay_2 = 6.00 m
# depth_A = 4.50 m
# depth_B = 4.50 m
# # Lines, from the drawing's dimension chains
# hall_w = 1.50 m
# kitchen_from_2 = 1.20 m
# bath_from_2 = 2.70 m
# glazed_from = 0.60 m
# glazed_to = 6.90 m
# # Walls and the slab
# t_shell = 0.38 m
# t_struct = 0.25 m
# t_part = 0.10 m
# t_slab = 0.20 m

# %% id="setup"
import time

UPPER_IDENTICAL = True          # the drawing's note: "FIRST FLOOR: identical to the ground floor"
PAUSE = globals().get("PAUSE", 1.5)   # seconds each step stays on screen

storeys = sorted((s for s in lapin.model.of("IfcBuildingStorey") if (s.attrs.get("elevation") or 0) >= 0),
                 key=lambda s: s.attrs.get("elevation") or 0)
P = storeys[0].name
print("Storeys:", ", ".join(f"{s.name} (+{s.attrs.get('elevation') or 0:.2f}, h {s.attrs.get('height') or 0:.2f})" for s in storeys))
if not list(lapin.model.of("IfcGrid")):
    print("Grid:", lapin.execute("drafting.makeGrid", {"x": [bay_1, bay_2], "y": [depth_A, depth_B]})["tags"])
else:
    print("The project's grid is kept.")


def show(step, storey=None):
    """The shell shown in the window on its step (to watch only), then a pause."""
    casa.show(step, storey)
    if PAUSE:
        time.sleep(PAUSE)


def cell_at(storey, x, y):
    """The cell of a storey holding the point (x, y): cells are named by the engine, so they are found by a point."""
    for c in casa.cells(storey):
        for x1, y1, x2, y2 in c["rects"] or []:
            if x1 - 1e-6 <= x <= x2 + 1e-6 and y1 - 1e-6 <= y <= y2 + 1e-6:
                return c["id"]
    raise KeyError(f"No cell of {storey} at ({x}, {y})")


# %% id="body"
try:
    casa = lapin.shell.get("House A")
    print("The shell House A exists: kept.")
except KeyError:
    casa = lapin.shell.create("House A")            # over the grid, from its first to its last axis
    if UPPER_IDENTICAL:
        casa.set(Top=storeys[0].attrs.get("height") or 3.0)   # the ground floor only: the first floor comes by Add storey above
for s in casa.storeys:
    print(f"{s['name']}: {s['area']:.2f} m²")
show("body")

# %% id="knives"
def knife(id, dir, follow=False, **ref):
    """A line added once (by its id): a re-run never doubles it. follow=True sets its reference again on each run, so a
    changed parameter moves it (a line at value="…" follows its value anyway)."""
    if not any(k["id"] == id for k in casa.knives(P)):
        casa.knife(dir, id=id, storey=P, **ref)
    elif follow:
        casa.set_knife(id, **{k: v for k, v in ref.items() if k not in ("to", "from_")})

casa.inputs(hall_w=hall_w, kitchen_from_2=kitchen_from_2, bath_from_2=bath_from_2)
knife("hall", "y", axis="B", value="hall_w")                      # B + hall_w: Run all moves it
knife("kitchen", "x", axis="2", value="kitchen_from_2", to="ax.B")  # 2 + 1.20, from the south facade to axis B
knife("bath", "x", axis="2", value="bath_from_2", from_="hall")     # 2 + 2.70, from the hall to the north facade
# Bound to values, not offsets: Add storey above copies a line with its reference, so the first floor's copy follows
# the value too (a copied offset would stay as it was).
for k in casa.knives(P):
    print(f"  {k['id']:<8} {k['dir']} = {k['at']:.2f}  ({k['label']})")
print(", ".join(f"{c['id']} {c['area']:.2f}" for c in casa.cells(P)))
show("knives", P)

# %% id="rooms"
X2, X3, YB, YC = bay_1, bay_1 + bay_2, depth_A, depth_A + depth_B
y_hall, y_north = YB + hall_w / 2, (YB + hall_w + YC) / 2
programme = [("living", "Living", "Living"), ("kitchen", "Kitchen", "Kitchen"), ("hall", "Circulation", "Hall"),
             ("bedroom", "Bedroom", "Bedroom"), ("bath", "Bath", "Bath")]
for id, function, name in programme:
    casa.room(id, function, name=name)                # no target: the drawing's areas are gross (see the table)
casa.room("stair", kind="stair", name="Stair")
casa.assign(P, cell_at(P, X2 / 2, YB / 2), "living")
casa.assign(P, cell_at(P, X2 + kitchen_from_2 / 2, YB / 2), "living")     # the living room's strip east of axis 2
casa.assign(P, cell_at(P, (X2 + kitchen_from_2 + X3) / 2, YB / 2), "kitchen")
casa.assign(P, [c["id"] for c in casa.cells(P) if any(r[1] >= YB - 1e-6 and r[3] <= YB + hall_w + 1e-6 for r in c["rects"])], "hall")
casa.assign(P, cell_at(P, X2 / 2, y_north), "bedroom")
casa.assign(P, cell_at(P, X2 + bath_from_2 / 2, y_north), "bath")
casa.assign(P, cell_at(P, (X2 + bath_from_2 + X3) / 2, y_north), "stair")
casa.needs("kitchen ~ living: open", "hall ~ stair: open", "bedroom door hall", "bath door hall",
           "living door hall", "kitchen door hall", "living facade S", "hall width 1.20")
for p in casa.programme:
    print(f"  {p.get('name') or p['id']:<10} {p['area']:6.2f} m² (cells, gross)")
show("rooms", P)

# %% id="roles"
casa.edge(P, "kitchen", "living", "open")
casa.edge(P, "hall", "stair", "open")                  # the stair arrives in the hall: no wall between them
casa.edge(P, role="glazed", dir="y", at=0.0, from_=glazed_from, to=glazed_to)   # the living room's glazed south wall
print("Roles: kitchen | living open, hall | stair open, living's south side glazed.")
show("roles", P)

# %% id="upper"
if UPPER_IDENTICAL and len(casa.storeys) == 1:
    made = casa.add_storey()
    print(f"Add storey above: {made['name']} ({'made' if made['made'] else 'the project storey taken'}), copied from {made['from']}.")
else:
    print("Upper storey already there:", ", ".join(s["name"] for s in casa.storeys[1:]) or "none")
E = casa.storeys[-1]["name"]
print(f"{E}: " + ", ".join(f"{c['space']}" for c in casa.cells(E) if c.get("space")))
show("rooms", E)

# %% id="style"
rules = lapin.styles("Modern", slab=t_slab, entrance="E", stair={"shape": "auto"},
                     types={"shell": t_shell, "structural": t_struct, "partition": t_part})
lapin.styles.save("House A style", rules)
casa.style("House A style")
show("style")

# %% id="build"
result = casa.build()
print("Built:", ", ".join(f"{n} {k}" for k, n in (result.get("counts") or {}).items() if n) or "nothing changed")
for w in result.get("warnings") or []:
    print("  !", w)

# %% id="compare"
# The built house against the drawing: each room's area per storey (the shell's cells, gross, and the built room, net),
# the checks, walls per storey, the stair's arrival. ±10 % is the tolerance; a difference is listed, never fixed here.
drawing = {"Living": 32.40, "Kitchen": 21.60, "Hall": 18.00, "Bedroom": 18.00, "Bath": 8.10, "Stair": 9.90}
DRAWING_AREAS = "gross"     # the drawing's areas are axis to axis; "net" when they are inside the walls
casa = lapin.shell.get("House A")
names = {p["id"]: p.get("name") or p["id"] for p in casa.programme} | {"stair": "Stair"}
storey_name = {s.id: s.name for s in lapin.model.of("IfcBuildingStorey")}
net = {}
for e in lapin.model.of("IfcSpace"):
    if isinstance(e.attrs.get("spaceLayout"), dict):
        q = {x["name"]: x["value"] for g in lapin.quantities(e.id) or [] for x in g.get("quantities") or []}
        net[(storey_name.get(e.storey), e.name)] = q.get("NetFloorArea")
differences = []
for s in casa.storeys:
    gross = {}
    for c in s["cells"]:
        if c.get("space"):
            n = names.get(c["space"], c["space"])
            gross[n] = gross.get(n, 0) + c["area"]
    print(f"\n{s['name']}: outline {s['area']:.2f} m², {len(s['cells'])} cells")
    print(f"  {'room':<10} {'gross':>7} {'net':>7} {'drawing':>8}")
    for n, a in sorted(gross.items()):
        want = drawing.get(n)
        got = a if DRAWING_AREAS == "gross" else (net.get((s["name"], n)) or 0)
        mark = "" if want is None else ("✓" if abs(got - want) <= 0.10 * want else "✗")
        if mark == "✗":
            differences.append(f"{s['name']} {n}: {got:.2f} m² against {want:.2f} on the drawing")
        nv = net.get((s["name"], n))
        print(f"  {n:<10} {a:7.2f} {nv if nv is None else round(nv, 2):>7} {want if want else '':>8} {mark}")
    for r in s.get("roles") or []:   # the stair arrives in the hall: an open boundary between them
        pair = {names.get(r["low"], r["low"]), names.get(r["high"], r["high"])}
        if pair == {"Stair", "Hall"}:
            print(f"  stair | hall: {r['role']}" + ("" if r["role"] == "open" else "  ✗ (a wall: the stair does not arrive in the hall)"))
bad = [c for c in casa.checks if not c.get("ok")]
print(f"\nChecks: {len(casa.checks) - len(bad)} ✓, {len(bad)} ✗")
for c in bad:
    print("  ✗", c.get("need"), "—", c.get("why"))
from collections import Counter
print("Walls per storey:", dict(Counter(storey_name.get(w.storey) for w in lapin.model.of("IfcWall"))))
for st in lapin.model.of("IfcStair"):
    print(f"Stair: {st.name} from {storey_name.get(st.storey)} to {storey_name.get(st.attrs.get('topStoreyId'))}, at {st.attrs.get('at')}")
print("Differences from the drawing:", "; ".join(differences) or "none beyond ±10 %")
print(f"Group: {casa.name} (double-click the house to edit it through the shell; Explode makes plain elements)")
