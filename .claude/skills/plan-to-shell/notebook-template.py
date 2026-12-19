# %% [markdown] id="start"
# # <House name>, from the drawing `<file>`
#
# Made by the plan-to-shell skill. The interpretation below was shown to the user and confirmed before anything was built.
# (Write the notes in the user's language; keep the code's names in English or in the user's language, consistently.)
#
# | What | From the drawing |
# |---|---|
# | Body | <W> × <D> m, storeys, storey height |
# | Axes | x: …; y: … (or "none drawn: free lines with references") |
# | Hall | where, how wide; the entrance |
# | Rooms | each room: side, size, area as written (net or gross) |
# | Open / glazed | boundaries without a wall; glazed walls |
# | Stair | where, entered from where, going which way |
# | ? | every doubt the user answered, with the answer |

# %% [calc] id="params"
# # Every number read from the drawing, with its unit: the cells below use only these names
# bay_1 = 6.00 m
# bay_2 = 6.00 m
# depth_A = 4.50 m
# depth_B = 4.50 m
# hall_w = 1.50 m
# t_shell = 0.38 m
# t_struct = 0.25 m
# t_part = 0.10 m
# t_slab = 0.20 m

# %% id="setup"
import time

UPPER_IDENTICAL = False          # True when the drawing says the upper floor repeats the ground floor
PAUSE = globals().get("PAUSE", 1.5)   # seconds each step stays on screen (run_notebook.py --pause 0: none)
SHELL = "House"                   # the shell's name: the group of the built house takes it

storeys = sorted((s for s in lapin.model.of("IfcBuildingStorey") if (s.attrs.get("elevation") or 0) >= 0),
                 key=lambda s: s.attrs.get("elevation") or 0)
P = storeys[0].name
print("Storeys:", ", ".join(f"{s.name} (+{s.attrs.get('elevation') or 0:.2f}, h {s.attrs.get('height') or 0:.2f})" for s in storeys))
# A grid only when the drawing has axes (or a clear structural rhythm); else no grid, and the shell is a rectangle.
if not list(lapin.model.of("IfcGrid")):
    print("Grid:", lapin.execute("drafting.makeGrid", {"x": [bay_1, bay_2], "y": [depth_A, depth_B]})["tags"])


def show(step, storey=None):
    """The shell shown in the window on a step (body, knives, rooms, roles, style, roof), to watch; then a pause."""
    casa.show(step, storey)
    if PAUSE:
        time.sleep(PAUSE)


def cell_at(storey, x, y):
    """The cell of a storey holding (x, y). Cell ids are the engine's (they change when a line is added): find by a point."""
    for c in casa.cells(storey):
        for x1, y1, x2, y2 in c["rects"] or []:
            if x1 - 1e-6 <= x <= x2 + 1e-6 and y1 - 1e-6 <= y <= y2 + 1e-6:
                return c["id"]
    raise KeyError(f"No cell of {storey} at ({x}, {y})")


def cells_in(storey, x1, y1, x2, y2):
    """Every cell of a storey lying inside a box (a hall that several lines cross)."""
    return [c["id"] for c in casa.cells(storey)
            if all(x1 - 1e-6 <= r[0] and r[2] <= x2 + 1e-6 and y1 - 1e-6 <= r[1] and r[3] <= y2 + 1e-6 for r in c["rects"])]


def knife(id, dir, follow=False, **ref):
    """A line added once, by its id (a re-run never doubles it, and keeps it where the user moved it). follow=True sets its
    reference again on each run, so a changed parameter moves it; a line at value="name" follows its value anyway."""
    if not any(k["id"] == id for k in casa.knives(P)):
        casa.knife(dir, id=id, storey=P, **ref)
    elif follow:
        casa.set_knife(id, **{k: v for k, v in ref.items() if k not in ("to", "from_")})


# %% id="body"
try:
    casa = lapin.shell.get(SHELL)
    print(f"The shell {SHELL} exists: kept.")
except KeyError:
    casa = lapin.shell.create(SHELL)      # over the grid; without one: create(SHELL, rectangle=(0, 0, W, D))
    # The body reaches every storey of the project; a new project has two. One storey drawn, or an upper floor that comes
    # by Add storey above: the body to the ground floor's top first.
    casa.set(Top=storeys[0].attrs.get("height") or 3.0)
# Setbacks and cantilevers from the drawing: casa.reset(E).push(E, "S", -1.50)   (reset first: a re-run never adds up)
for s in casa.storeys:
    print(f"{s['name']}: {s['area']:.2f} m²")
show("body")

# %% id="knives"
# On an axis: axis="B"; at a distance from it bound to a notebook value: axis="B", value="hall_w" (with
# casa.inputs(hall_w=...): the way for every number of the drawing, since Add storey above copies the reference and Run
# all moves both storeys); at a fixed offset: axis="2", offset=1.20; from another line or a facade, padlocked: ref="hall", offset=1.40 / ref="face:N",
# offset=-0.90; free, on the 10 cm module: at=7.20. A T: to="ax.B" / from_="hall" (the lines it stops at).
casa.inputs(hall_w=hall_w)
knife("hall", "y", axis="B", value="hall_w")
for k in casa.knives(P):
    print(f"  {k['id']:<8} {k['dir']} = {k['at']:.2f}  ({k['label']})")
print(", ".join(f"{c['id']} {c['area']:.2f}" for c in casa.cells(P)))
show("knives", P)

# %% id="rooms"
# Functions: Living, Kitchen, Dining, Bedroom, Bath, WC, Circulation, Office, Storage, Technical, Laundry…;
# kind="stair" for the stair, kind="outdoor" (function Terrace, Loggia, Balcony, Porch) for outdoor spaces.
# target= only when the drawing writes net areas (the checks compare net areas within 10 %).
casa.room("living", "Living", name="Living")
casa.room("hall", "Circulation", name="Hall")
casa.room("stair", kind="stair", name="Stair")
# casa.assign(P, cell_at(P, x, y), "living")       one cell; a list of cells makes one room with no wall between them
casa.needs("hall ~ stair: open", "living facade S")
for p in casa.programme:
    print(f"  {p.get('name') or p['id']:<10} {p['area']:6.2f} m² (cells, gross)")
show("rooms", P)

# %% id="roles"
casa.edge(P, "hall", "stair", "open")          # the stair arrives in the hall only through an open boundary (or a door need)
# casa.edge(P, "kitchen", "living", "open")
# casa.edge(P, role="glazed", dir="y", at=0.0, from_=0.6, to=6.9)   a piece of the south facade glazed
show("roles", P)

# %% id="upper"
if UPPER_IDENTICAL and len(casa.storeys) == 1:
    made = casa.add_storey()       # copies the top storey: footprint, lines with references, rooms (ids _2), roles, stair
    print(f"Add storey above: {made['name']}, copied from the storey below.")
E = casa.storeys[-1]["name"]
# An upper floor that differs: edit it here (its own lines with storey=E, its rooms, casa.void(E, cells) for a double
# height). Needs are not copied: add them for the _2 rooms if the drawing asks.
show("rooms", E)

# %% id="style"
rules = lapin.styles("Modern", slab=t_slab, entrance="E", stair={"shape": "auto"},
                     types={"shell": t_shell, "structural": t_struct, "partition": t_part})
lapin.styles.save(f"{SHELL} style", rules)
casa.style(f"{SHELL} style")
show("style")

# %% id="build"
result = casa.build()
print("Built:", ", ".join(f"{n} {k}" for k, n in (result.get("counts") or {}).items() if n))
for w in result.get("warnings") or []:
    print("  !", w)

# %% id="compare"
# The built house against the drawing: each room's area per storey (the shell's cells, gross, and the built room, net),
# the checks, walls per storey, the stair's arrival. ±10 % is the tolerance; a difference is listed, never fixed here.
drawing = {"Living": 0.0, "Hall": 0.0}     # each room's area as the drawing gives it (by the room's name)
DRAWING_AREAS = "gross"     # the drawing's areas are axis to axis; "net" when they are inside the walls
casa = lapin.shell.get(SHELL)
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
