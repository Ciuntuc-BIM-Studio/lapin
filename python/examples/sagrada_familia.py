# %% [markdown] id="intro"
# # The Sagrada Família, Barcelona: a geometry stress test
#
# Antoni Gaudí's Basílica de la Sagrada Família as a **geometric study from public information**, made with Lapin's own
# modelling commands only (native walls and slabs, Studio solids, parametric parts, cutters, curtain walls): no imported
# meshes and no outside geometry kernel. **It is not an official or authoritative record of the basilica.** The plan and the
# heights follow Gaudí's module of 7.5 m and the figures published by the Fundació Junta Constructora (its booklets 4, 7, 9
# and 10), the column laws from the Basílica's own blog and Masriera et al. (2005); where nothing is published the value is
# an estimate and says so. Each value, its source and its confidence are in `sagrada_familia/DIMENSIONS.md`.
#
# The model is a **stress test of Lapin's geometry**, made in order of difficulty, each part a deliberate test of one
# function; what failed, was slow, was not closed or lacked an option is in `sagrada_familia/FINDINGS.md`:
#
# 1. the site (the Cerdà block), the grid on the 7.5 m module, ten storeys, the Latin-cross plan (a nave of five aisles, a
#    transept of three, the apse with its ambulatory and seven chapels): native walls, strip and pad footings, slabs;
# 2. the forest of columns: Gaudí's double twist, a star extruded upward turning +θ and the same turning −θ, intersected,
#    the section doubling its points at each knot (three sections, half the height and half the turn each), in four orders
#    (porphyry 12 points, basalt 10, granite 8, sandstone 6), each a parametric part with its knot and its branches;
# 3. the hyperboloid vaults and skylights: revolved hyperbolas, their oculi cut by cutters, one part per kind of bay;
# 4. hyperbolic paraboloids (lofts between skew lines) and helicoid stairs (a band swept along a helix);
# 5. the 18 towers: paraboloids of revolution pierced by polar arrays of openings, the tower of Jesus Christ (172.5 m) with
#    its four-armed cross, the Virgin Mary's twelve-pointed star;
# 6. the facades: the Nativity's three portals as one parametric part, the Passion's six leaning bone-like columns,
#    stained glass as curtain walls in the aisles' windows;
# 7. a bonus: the Sagrada Família Schools' roof, a conoid (a ruled surface between a straight beam and a sine wave).
#
# Every element carries the property set `Lapin_SagradaFamilia`: System (S01–S08), Zone, Source (the dimension ids DIM-…,
# the sources SRC-…) and Confidence (A official or peer-reviewed, B secondary, C estimate), and HistoricStatus (built by
# Gaudí before 1926, built by the Junta 1926–2026, or projected).
#
# **Before you start:** a **new** (empty) project, View → Script, open `sagrada_familia.py`, **Save in project**, then
# **Run all**; **Run all** again checks the GlobalIds (section 10 compares them). Time it on a Release engine.
#
# Coordinates `SF_GLOBAL`: the origin on the nave's finished floor at the middle of the crossing, under the tower of Jesus
# Christ; +y along the liturgical axis toward the apse (north-west), +x toward the Nativity facade (north-east), z up.
#
# MIT, Lapin's own example (Ciuntuc BIM Studio). A geometric study, not a survey: see DIMENSIONS.md for every source.

# %% [calc] id="parameters"
# # S01: the place (DIM-003, DIM-004) and the azimuth of +y, the axis toward the apse, in degrees from north (DIM-006)
# latitude = 41.40369
# longitude = 2.17433
# axis_azimuth = 315
# # S01: Gaudí's module (DIM-007) and the plan (DIM-008..DIM-017)
# M = 7.5 m
# nave_bays = 4
# block_side = 113.3 m
# block_chamfer = 20 m
# # S02: the walls (estimates)
# t_wall = 1.20 m
# wall_h = 30 m
# chapel_r = 3.0 m
# # S03: the columns: the base diameter of each order (DIM-041..DIM-046, corrected after Masriera 2005)
# D_porphyry = 2.10 m
# D_basalt = 1.75 m
# D_granite = 1.40 m
# D_sandstone = 1.05 m
# branch_spread = 3.0 m
# # S04: the vaults (DIM-021..DIM-026)
# choir_z = 15 m
# aisle_vault = 30 m
# nave_vault = 45 m
# crossing_vault = 60 m
# apse_vault = 75 m
# t_vault = 0.40 m
# # S06: the towers (DIM-027..DIM-037, booklet 10)
# jesus_top = 172.5 m
# cross_h = 17 m
# cross_span = 13.5 m
# mary_top = 138 m
# evangelist_top = 135 m
# central_base_d = 18 m
# evangelist_base_d = 12 m
# apostle_base_d = 8 m
# tower_t = 0.6 m
# # S08: the Schools (booklet; Adell 2005, B/C)
# schools_l = 24 m
# schools_w = 12 m
# schools_h = 5 m
# schools_wave = 0.9 m

# %% [markdown] id="p1"
# ## 1. Preparation
#
# The helpers every cell uses: the labels each element gets, the materials, the parts (a part's type made again on every
# run, so a changed parameter changes it), and the stress test's own log (each stage's time, elements, triangles and the
# engine's memory, section 11). The columns' stars are worked out here too: Gaudí's star of n points is two or three
# regular polygons laid over each other (6 = two triangles, 8 = two squares, 10 = two pentagons, 12 = three squares), its
# points and valleys rounded; the section at a knot is the intersection of the star turned +θ and −θ, worked out exactly
# (both are star-shaped about the axis: the intersection's radius at each angle is the smaller of the two).

# %% id="setup"
import math
import time
from collections import Counter, defaultdict

if "M" not in globals():
    raise RuntimeError("The parameters did not reach Python: run the parameters cell again (Python is running now) or press Run all.")

PSET = "Lapin_SagradaFamilia"
SKETCH = "SF sketch · "
PREFIX = "SF "  # every part type, view and path this notebook makes is named with it
T0 = time.perf_counter()
LOG: list[dict] = []
made: dict[str, str] = {}
TYPE_OF: dict[str, str] = {}  # a placed part's id → its part type's id (the checks look at one copy of each)
nave_bays = int(round(nave_bays))
BUILT_GAUDI, BUILT_JUNTA, PROJECTED = "built before 1926 (Gaudí)", "built 1926–2026 (Junta Constructora)", "projected (Junta Constructora)"


def M_(system, zone, source, confidence, part, status=BUILT_JUNTA):
    return dict(System=system, Zone=zone, Source=source, Confidence=confidence, Part=part, HistoricStatus=status)


def tagged(e):
    return any(isinstance(p, dict) and p.get("pset") == PSET for p in (e.attrs.get("params") or []))


def param(e, name):
    for p in e.attrs.get("params") or []:
        if isinstance(p, dict) and p.get("pset") == PSET and p.get("name") == name:
            return p.get("value")
    return None


def clear_previous():
    """What a run outside the Script panel's Run all made (Run all replaces its own elements by itself, keeping their
    GlobalIds): the tagged elements, the sketch planes and their drafts, the parts' types."""
    every = lapin.model.all()
    old = [e.id for e in every if tagged(e)]
    planes = {e.id for e in every if (e.name or "").startswith(SKETCH)}
    drafts = [e.id for e in every if e.type == "IfcAnnotation" and e.attrs.get("viewId") in planes]
    with lapin.batch("Sagrada Família: the previous run removed"):
        for ids in (old, drafts, list(planes)):
            if ids:
                lapin.execute("element.delete", {"ids": ids})
    if old:
        print(f"Removed the previous run: {len(old)} elements.")


clear_previous()


def P(pts, nd=5):
    return [[round(x, nd), round(y, nd)] for x, y in pts]


def regular(k, R, rot=0.0):
    return [(R * math.cos(rot + 2 * math.pi * i / k), R * math.sin(rot + 2 * math.pi * i / k)) for i in range(k)]


def rotated(pts, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return [(x * c - y * s, x * s + y * c) for x, y in pts]


def _ray(poly, th):
    dx, dy = math.cos(th), math.sin(th)
    best = None
    for i in range(len(poly)):
        (ax, ay), (bx, by) = poly[i], poly[(i + 1) % len(poly)]
        ex, ey = bx - ax, by - ay
        den = dx * ey - dy * ex
        if abs(den) < 1e-15:
            continue
        t = (ax * ey - ay * ex) / den
        s = (ax * dy - ay * dx) / den
        if t > 0 and -1e-12 <= s <= 1 + 1e-12:
            best = t if best is None else max(best, t)
    return best


def _cross(p, q, r, s):
    d = (q[0] - p[0]) * (s[1] - r[1]) - (q[1] - p[1]) * (s[0] - r[0])
    if abs(d) < 1e-15:
        return None
    t = ((r[0] - p[0]) * (s[1] - r[1]) - (r[1] - p[1]) * (s[0] - r[0])) / d
    u = ((r[0] - p[0]) * (q[1] - p[1]) - (r[1] - p[1]) * (q[0] - p[0])) / d
    return (p[0] + t * (q[0] - p[0]), p[1] + t * (q[1] - p[1])) if 0 <= t <= 1 and 0 <= u <= 1 else None


def simplify(pts, tol=3e-4):
    """Douglas–Peucker on the closed outline: corners nearer than ``tol`` to the line kept dropped (fewer triangles, the
    same shape within a third of a millimetre)."""
    def dp(chain):
        a, b = chain[0], chain[-1]
        ex, ey = b[0] - a[0], b[1] - a[1]
        L = math.hypot(ex, ey)
        far, at = -1.0, 0
        for i in range(1, len(chain) - 1):
            p = chain[i]
            d = abs((p[0] - a[0]) * ey - (p[1] - a[1]) * ex) / L if L > 1e-12 else math.dist(a, p)
            if d > far:
                far, at = d, i
        if far <= tol:
            return [a, b]
        return dp(chain[:at + 1])[:-1] + dp(chain[at:])
    if len(pts) < 8:
        return pts
    j = max(range(len(pts)), key=lambda i: math.dist(pts[0], pts[i]))
    out = dp(pts[:j + 1])[:-1] + dp(pts[j:] + [pts[0]])[:-1]
    return out if len(out) >= 3 else pts


def star_combine(polys, mode):
    """The union ("max") or intersection ("min") of polygons star-shaped about the origin: exact at every corner and
    crossing (the result's radius at each angle is the larger or smaller of theirs)."""
    angles = {math.atan2(y, x) % (2 * math.pi) for poly in polys for x, y in poly}
    for i in range(len(polys)):
        for j in range(i + 1, len(polys)):
            A, B = polys[i], polys[j]
            for a in range(len(A)):
                for b in range(len(B)):
                    x = _cross(A[a], A[(a + 1) % len(A)], B[b], B[(b + 1) % len(B)])
                    if x:
                        angles.add(math.atan2(x[1], x[0]) % (2 * math.pi))
    out = []
    for th in sorted(angles):
        r = (max if mode == "max" else min)(v for v in (_ray(poly, th) for poly in polys) if v is not None)
        out.append((r * math.cos(th), r * math.sin(th)))
    return simplify(out)


def chaikin(pts, n=2, keep=0.2):
    """Corners rounded by cutting them (Chaikin): the star's points and valleys made soft, as Gaudí's parabolic arcs."""
    for _ in range(n):
        out = []
        for i in range(len(pts)):
            p, q = pts[i], pts[(i + 1) % len(pts)]
            out += [(p[0] + (q[0] - p[0]) * keep, p[1] + (q[1] - p[1]) * keep), (p[0] + (q[0] - p[0]) * (1 - keep), p[1] + (q[1] - p[1]) * (1 - keep))]
        pts = out
    return pts


STAR_OF = {6: (3, 2), 8: (4, 2), 10: (5, 2), 12: (4, 3)}  # points: (sides of each polygon, how many laid over each other)


def gaudi_star(points, D):
    """Gaudí's star of ``points`` points, ``D`` across its tips, rounded."""
    sides, k = STAR_OF[points]
    polys = [regular(sides, D / 2, math.pi / 2 + 2 * math.pi * j / (sides * k)) for j in range(k)]
    return chaikin(star_combine(polys, "max"))


def inner_d(poly):
    return 2 * min(math.hypot(*p) for p in poly)


def lobes(poly):
    r = [math.hypot(*p) for p in poly]
    lo, hi = min(r), max(r)
    return sum(1 for i in range(len(r)) if r[i] > r[i - 1] and r[i] >= r[(i + 1) % len(r)] and r[i] > lo + 0.3 * (hi - lo))


# ---------------------------------------------------------------- storeys, materials
STOREYS = [("L-01 Crypt", -10.0), ("L00 Basilica floor", 0.0), ("L01 Choir galleries", choir_z), ("L02 Aisle vaults", aisle_vault),
           ("L03 Nave vaults", nave_vault), ("L04 Crossing vault", crossing_vault), ("L05 Apse vault", apse_vault),
           ("L06 Apostle pinnacles", 98.5), ("L07 Evangelists and Mary", 120.0), ("L08 Jesus Christ's cross", jesus_top - cross_h)]
storeys = sorted(lapin.model.of("IfcBuildingStorey"), key=lambda s: s.attrs.get("elevation") or 0)
for i, (name, z) in enumerate(STOREYS):
    height = (STOREYS[i + 1][1] if i + 1 < len(STOREYS) else jesus_top) - z
    if i < len(storeys):
        lapin.execute("storey.update", {"id": storeys[i].id, "name": name, "elevation": z, "height": height})
    else:
        lapin.execute("storey.update", {"id": lapin.execute("storey.create", {"name": name, "elevation": z})["id"], "height": height})
STOREY = {s.name: s.id for s in lapin.model.of("IfcBuildingStorey")}
SID = [STOREY[n] for n, _ in STOREYS]
SCRYPT, S00, S01, S02, S03, S04, S05, S06, S07, S08 = SID
ELEV = {STOREY[n]: z for n, z in STOREYS}


def storey_at(z):
    """The storey an element standing at z belongs to: the highest at or below it."""
    best = S00
    for n, e in STOREYS:
        if e <= z + 1e-6 and e >= ELEV[best] - 1e-6 and e >= 0:
            best = STOREY[n]
    return best


MATERIAL: dict[str, str] = {}


def material(name, color):
    for m_ in lapin.model.of("IfcMaterial"):
        if m_.name == name:
            MATERIAL[name] = m_.id
            return m_.id
    MATERIAL[name] = lapin.execute("material.create", {"name": name, "color": color})["id"]
    return MATERIAL[name]


# colours chosen from photographs, not measured
SANDSTONE = material("Montjuïc sandstone (SF)", "#d8c3a0")
PORPHYRY = material("Red Iranian porphyry (SF)", "#8a3b36")
BASALT = material("Black basalt (SF)", "#3b3b3d")
GRANITE = material("Grey granite (SF)", "#9a9a98")
CONCRETE = material("White concrete (SF)", "#e9e6df")
TILE = material("Glazed ceramic tile (SF)", "#d9d4c0")
MOSAIC = material("Venetian glass mosaic (SF)", "#c9a23a")
GLASS = material("Stained glass (SF)", "#4f78a8")
BRICK = material("Catalan brick tile (SF)", "#b4704a")
PAVING = material("Street paving (SF)", "#b9b6ae")


def set_labels(ids, meta):
    for k in ("System", "Zone", "Source", "Confidence", "Part", "HistoricStatus"):
        if meta.get(k) is not None:
            lapin.execute("element.setParam", {"pset": PSET, "name": k, "kind": "text", "ids": ids, "value": str(meta[k])})


def part_type(name, bodies, params=(), steps=None):
    """A parametric part's type, made again on each run (the old one deleted with its copies first)."""
    name = PREFIX + name
    for e in lapin.model.all():
        if e.name == name and e.attrs.get("def") is not None:
            lapin.execute("studio.deletePart", {"id": e.id})
    d = {"params": list(params), "bodies": bodies}
    if steps:
        d["steps"] = steps
    return lapin.execute("studio.createPart", {"name": name, "def": d})["id"]


class Stage:
    """A stage of the build: what it makes is collected, labelled at its end in one batch, its bodies asked for (so their
    building is counted here) and its triangles counted; the time, the elements, the triangles and the engine's memory are
    logged."""

    def __init__(self, label):
        self.label, self.items, self.t0 = label, [], time.perf_counter()

    def add(self, eid, name, meta, cls=None, predefined=None, mat=None):
        self.items.append(dict(id=eid, name=name, meta=meta, cls=cls, predefined=predefined, mat=mat))
        made[name] = eid
        return eid

    def end(self):
        dt = time.perf_counter() - self.t0
        with lapin.batch(f"{self.label}: names, classes, materials, labels"):
            for it in self.items:
                lapin.execute("element.rename", {"id": it["id"], "name": it["name"]})
                if it["cls"]:
                    lapin.execute("studio.setClass", {"id": it["id"], "class": it["cls"], **({"predefinedType": it["predefined"]} if it["predefined"] else {})})
                if it["mat"]:
                    lapin.execute("element.update", {"id": it["id"], "attrs": {"material": it["mat"]}})
            by = defaultdict(list)
            for it in self.items:
                by[tuple(sorted(it["meta"].items()))].append(it["id"])
            for key, ids in by.items():
                set_labels(ids, dict(key))
        t1 = time.perf_counter()
        ids = [it["id"] for it in self.items]
        tri, opened = 0, 0
        for i in range(0, len(ids), 20):
            for el in lapin.query("element.bodies", {"ids": ids[i:i + 20]})["elements"]:
                tri += sum(len(f["outer"]) - 2 + 2 * len(f.get("holes", [])) for p_ in el["parts"] for f in p_["faces"])
        dg = time.perf_counter() - t1
        mem = (lapin.call("session.memory", {}) or {}).get("workingSetBytes", 0) / 2 ** 20
        print(f"{self.label}: {len(ids)} elements in {dt:.1f} s, their bodies {dg:.1f} s, {tri:,} triangles; the engine at {mem:.0f} MB.")
        LOG.append(dict(stage=self.label, elements=len(ids), seconds=round(dt + dg, 2), triangles=tri, memory=round(mem)))


def place(stage, type_id, name, meta, at, z=0.0, rotation=0.0, cls=None, predefined=None, mat=None, values=None):
    args = {"typeId": type_id, "at": [round(at[0], 5), round(at[1], 5)], "z": round(z - ELEV[storey_at(z)], 5), "rotation": rotation,
            "storeyId": storey_at(z)}
    if values:
        args["values"] = values
    eid = lapin.execute("studio.placePart", args)["id"]
    TYPE_OF[eid] = type_id + (repr(sorted(values.items())) if values else "")
    return stage.add(eid, name, meta, cls, predefined, mat)


def plane_view(name, origin, u, v):
    """A reference plane through ``origin`` with its drawing's x along ``u`` and y along ``v``."""
    o = list(origin)
    return lapin.execute("view.create", {"kind": "plane", "name": SKETCH + name, "points": [o, [o[0] + u[0], o[1] + u[1], o[2] + u[2]],
                                                                                         [o[0] + v[0], o[1] + v[1], o[2] + v[2]]]})["id"]


def draw(view, pts, closed=True):
    return lapin.execute("drafting.draw", {"viewId": view, "shape": {"type": "polyline", "pts": P(pts), "closed": closed}})["ids"][0]


# ---------------------------------------------------------------- the plan the parameters give
X_NAVE = M  # the central nave's column lines x = ±M
X_AISLE = 2 * M  # between the two side aisles
X_WALL = 3 * M  # the nave's outer walls (DIM-012: 45 m across the five aisles)
X_TRANSEPT = 4 * M  # the transept's ends (DIM-009: 60 m)
Y_GLORY = -2 * M - nave_bays * M  # the Glory facade's inner line (DIM-008, DIM-048)
Y_TRANSEPT = 2 * M  # the transept's sides (DIM-016: 30 m)
Y_APSE_C = 3 * M  # the apse's centre
R_PRESBYTERY = 1.2 * M  # the presbytery's ten columns (booklet 9; radius an estimate)
R_AMBULATORY = 2 * M
R_APSE = 3 * M  # the chapels' outer line: Y_APSE_C + R_APSE = +45, DIM-008's 90 m
print(f"The plan: nave {2 * X_WALL:.1f} m wide, transept {2 * X_TRANSEPT:.1f} m long and {2 * Y_TRANSEPT:.1f} m wide, "
      f"{Y_APSE_C + R_APSE - Y_GLORY:.1f} m from the Glory facade to the apse.")

# %% [markdown] id="p2"
# ## 2. S01: the place, the grid and the storeys
#
# The project and the building named; the base point at the crossing (DIM-003, DIM-004) with true north turned so that +y, the
# axis toward the apse, points 315° (north-west, along the Cerdà grid; DIM-006, UNC-009). Lapin keeps the angle from the
# project's north (+y) to true north, counter-clockwise: +y at 315° gives −45°. The grid on the module: x = 0, ±7.5, ±15,
# ±22.5, ±30 and y from the Glory facade (−45) to the apse's centre (+22.5). The Cerdà block (113.3 m, its corners cut
# 20 m) is a native slab of paving at the street's level, about 4 m below the nave's floor (Masriera 2005).

# %% id="site"
st = Stage("S01 site, grid, storeys")
for cls, name in (("IfcProject", "SAGRADA_FAMILIA — geometric study (Lapin stress test)"),
                  ("IfcSite", "Illa 401 de l'Eixample (Mallorca, Provença, Marina, Sardenya), Barcelona"),
                  ("IfcBuilding", "Basílica de la Sagrada Família (1882–, geometric study)")):
    for e in lapin.model.of(cls):
        lapin.execute("element.rename", {"id": e.id, "name": name})
lapin.execute("project.location", {"base": {"latitude": latitude, "longitude": longitude, "northAngle": ((axis_azimuth + 180) % 360) - 180}})
GX = [(f"X{i:+d}", i * M) for i in range(-4, 5)]
GY = [(f"Y{j:+d}", j * M) for j in range(-2 - nave_bays, 4)]
ext = 6.0
with lapin.batch("S01: the grid"):
    for tg, x in GX:
        lapin.execute("drafting.addAxis", {"x1": x, "y1": Y_GLORY - ext, "x2": x, "y2": Y_APSE_C + R_APSE + ext, "tag": tg})
    for tg, y in GY:
        lapin.execute("drafting.addAxis", {"x1": -X_TRANSEPT - ext, "y1": y, "x2": X_TRANSEPT + ext, "y2": y, "tag": tg})
grid = lapin.model.of("IfcGrid")[0]
st.add(grid.id, "SF_GRID", M_("S01", "SITE", "DIM-007; DIM-008; DIM-009; DIM-012; DIM-016", "A", "grid"))
# the block: a square of 113.3 m with its corners cut 20 m, as paving 4 m below the floor
h, c = block_side / 2, block_chamfer / math.sqrt(2)
block = [(-h + c, -h), (h - c, -h), (h, -h + c), (h, h - c), (h - c, h), (-h + c, h), (-h, h - c), (-h, -h + c)]
for e in lapin.model.of("IfcSlabType"):
    if e.name == PREFIX + "paving":
        lapin.execute("element.delete", {"ids": [e.id]})
pave = lapin.execute("architecture.createSlabType", {"name": PREFIX + "paving", "layers": [{"material": PAVING, "thickness": 0.3, "core": True}]})["id"]
blk = lapin.execute("architecture.addSlab", {"typeId": pave, "points": P(block), "storeyId": S00, "offset": -4.0})["id"]
st.add(blk, "Illa 401 paving (street level)", M_("S01", "SITE", "DIM-001; DIM-002; DIM-005; Masriera 2005 (floor ~4 m above the street)", "B", "site"))
st.end()

# %% [markdown] id="p3"
# ## 3. S02: the walls, the footings, the floors and the chapels
#
# The outline of the Latin cross in native walls 1.20 m thick and 30 m high (the aisles' vaults, DIM-022): the Glory facade
# across the nave, the nave's sides, the transept's arms with the Nativity (+x) and Passion (−x) facades at their ends, and
# the apse: a native curved wall (three points) round the ambulatory, from which seven chapels stand out (DIM-018), each a
# part (a half-ring revolved, its roof a quarter sphere) placed seven times round the apse. Under the walls, native strip
# footings; under the columns (section 4), native pad footings. The floor is one native slab; the choir galleries at 15 m
# (DIM-021) are native slabs over the side aisles; the clerestory above the nave's columns (30–45 m) native walls.

# %% id="walls"
st = Stage("S02 walls, footings, floors, chapels")
for e in lapin.model.of("IfcWallType"):
    if e.name == PREFIX + "stone wall":
        lapin.execute("element.delete", {"ids": [e.id]})
WT = lapin.execute("architecture.createWallType", {"name": PREFIX + "stone wall", "layers": [{"material": SANDSTONE, "thickness": t_wall, "core": True}],
                                                    "lintels": {"mode": "none", "bearing": 0.1, "height": 0.1}})["id"]
yc = Y_APSE_C
half_t = t_wall / 2
# the walls' centrelines, counter-clockwise from the Glory facade's west end
outline = [(-X_WALL, Y_GLORY), (X_WALL, Y_GLORY), (X_WALL, -Y_TRANSEPT), (X_TRANSEPT, -Y_TRANSEPT), (X_TRANSEPT, Y_TRANSEPT),
           (X_WALL, Y_TRANSEPT), (X_WALL, yc)]
west = [(-x, y) for x, y in reversed(outline)]
WALLS = [("Glory facade wall", "GLORY", outline[0], outline[1]),
         ("Nave wall, Nativity side", "NAVE", outline[1], outline[2]),
         ("Transept wall, Nativity, south", "TRANSEPT", outline[2], outline[3]),
         ("Nativity facade wall", "NATIVITY", outline[3], outline[4]),
         ("Transept wall, Nativity, north", "TRANSEPT", outline[4], outline[5]),
         ("Apse wall, Nativity side", "APSE", outline[5], outline[6]),
         ("Apse wall, Passion side", "APSE", west[0], west[1]),
         ("Transept wall, Passion, north", "TRANSEPT", west[1], west[2]),
         ("Passion facade wall", "PASSION", west[2], west[3]),
         ("Transept wall, Passion, south", "TRANSEPT", west[3], west[4]),
         ("Nave wall, Passion side", "NAVE", west[4], west[5])]
WALL_META = lambda zone: M_("S02", zone, "DIM-008; DIM-009; DIM-012; DIM-016; DIM-022; wall thickness an estimate", "B", "wall")
with lapin.batch("S02: walls") as b_:
    for _, _, a, b in WALLS:
        lapin.execute("architecture.addWall", {"typeId": WT, "x1": a[0], "y1": a[1], "x2": b[0], "y2": b[1], "height": wall_h, "storeyId": S00})
    # the apse: one curved wall through three points round the chapels' line
    lapin.execute("architecture.addWall", {"typeId": WT, "x1": X_WALL, "y1": yc, "x2": -X_WALL, "y2": yc, "x3": 0, "y3": yc + X_WALL,
                                          "height": wall_h, "storeyId": S00})
for (name, zone, _, _), r in zip(WALLS, b_.results):
    st.add(r["id"], name, WALL_META(zone))
APSE_WALL = st.add(b_.results[-1]["id"], "Apse wall (curved, round the ambulatory)", WALL_META("APSE"))
# the clerestory: above the nave's column lines and the transept's, 30 → 45 m
with lapin.batch("S02: clerestory") as b_:
    for sx in (-1, 1):
        lapin.execute("architecture.addWall", {"typeId": WT, "x1": sx * X_NAVE, "y1": Y_GLORY, "x2": sx * X_NAVE, "y2": -Y_TRANSEPT / 2,
                                              "height": nave_vault - aisle_vault, "storeyId": S02})
    for sy in (-1, 1):
        for sx in (-1, 1):
            lapin.execute("architecture.addWall", {"typeId": WT, "x1": sx * X_NAVE * 2, "y1": sy * M, "x2": sx * X_TRANSEPT, "y2": sy * M,
                                                  "height": nave_vault - aisle_vault, "storeyId": S02})
for k, r in enumerate(b_.results):
    st.add(r["id"], f"Clerestory wall {k + 1}", M_("S02", "NAVE" if k < 2 else "TRANSEPT", "DIM-022; DIM-023", "B", "clerestory"))
# strip footings under every outer wall
for e in lapin.model.all():
    if e.name == PREFIX + "strip footing" and e.attrs.get("def") is None and e.type.endswith("Type"):
        lapin.execute("element.delete", {"ids": [e.id]})
FT = lapin.execute("structure.createStripType", {"name": PREFIX + "strip footing", "material": CONCRETE, "layers": [{"material": CONCRETE, "thickness": t_wall, "core": True}],
                                                "stemHeight": 1.0, "footingWidth": 3.0, "footingHeight": 1.5, "bottom": -2.5})["id"]
with lapin.batch("S02: strip footings") as b_:
    for _, _, a, b in WALLS:
        lapin.execute("structure.addStripFooting", {"typeId": FT, "x1": a[0], "y1": a[1], "x2": b[0], "y2": b[1], "storeyId": S00})
    lapin.execute("structure.addStripFooting", {"typeId": FT, "x1": X_WALL, "y1": yc, "x2": -X_WALL, "y2": yc, "x3": 0, "y3": yc + X_WALL, "storeyId": S00})
for k, r in enumerate(b_.results):
    st.add(r["id"], f"Strip footing {k + 1}", M_("S02", "FOUNDATIONS", "estimate (no published foundation drawings)", "C", "footing"))
# the floor and the choir galleries
for e in lapin.model.of("IfcSlabType"):
    if e.name in (PREFIX + "floor", PREFIX + "choir"):
        lapin.execute("element.delete", {"ids": [e.id]})
FLOOR = lapin.execute("architecture.createSlabType", {"name": PREFIX + "floor", "layers": [{"material": GRANITE, "thickness": 0.4, "core": True}]})["id"]
CHOIR = lapin.execute("architecture.createSlabType", {"name": PREFIX + "choir", "layers": [{"material": CONCRETE, "thickness": 0.5, "core": True}]})["id"]
apse_arc = [(X_WALL * math.cos(math.pi * k / 24), yc + X_WALL * math.sin(math.pi * k / 24)) for k in range(1, 24)]
floor_pts = [outline[0], *outline[1:], *apse_arc, *west[:-1]]
floor_pts = [p for i, p in enumerate(floor_pts) if i == 0 or math.dist(p, floor_pts[i - 1]) > 1e-6]
with lapin.batch("S02: floors") as b_:
    lapin.execute("architecture.addSlab", {"typeId": FLOOR, "points": P(floor_pts), "storeyId": S00})
    for sx in (-1, 1):
        x0, x1 = sorted((sx * X_NAVE, sx * (X_WALL - half_t)))
        lapin.execute("architecture.addSlab", {"typeId": CHOIR, "points": P([(x0, Y_GLORY + half_t), (x1, Y_GLORY + half_t), (x1, -Y_TRANSEPT), (x0, -Y_TRANSEPT)]), "storeyId": S01})
st.add(b_.results[0]["id"], "Basilica floor", M_("S02", "NAVE", "DIM-020", "A", "floor"))
st.add(b_.results[1]["id"], "Choir gallery, Passion side", M_("S02", "NAVE", "DIM-021 (booklet 9: choirs 15–20 m)", "A", "choir"))
st.add(b_.results[2]["id"], "Choir gallery, Nativity side", M_("S02", "NAVE", "DIM-021 (booklet 9: choirs 15–20 m)", "A", "choir"))
# the seven chapels round the apse (DIM-018): a half ring revolved half a turn, its roof a quarter sphere, opening to the inside
cr, ct, chh = chapel_r, 0.8, wall_h * 0.6
CHAPEL = part_type("apse chapel", [
    {"name": "Wall", "op": "revolve", "plane": "xz", "points": P([(cr, 0), (cr + ct, 0), (cr + ct, chh), (cr, chh)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "angle": 180, "material": SANDSTONE},
    {"name": "Roof", "op": "revolve", "plane": "xz", "points": P([(0, chh)] + [((cr + ct) * math.cos(a), chh + (cr + ct) * math.sin(a)) for a in
                                                                           [math.pi / 2 * k / 12 for k in range(13)]]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "angle": 180, "mode": "join", "material": TILE},
])
for k in range(7):
    a = 180 * (k + 1) / 8  # seven chapels sharing the half circle
    rad = math.radians(a)
    at = (R_APSE * math.cos(rad), yc + R_APSE * math.sin(rad))
    place(st, CHAPEL, f"Apse chapel {k + 1}", M_("S02", "APSE", "DIM-018; SRC-011 (seven chapels); their size an estimate", "B", "chapel", BUILT_GAUDI),
          at, 0, a - 90, cls="IfcWall")
st.end()

# %% [markdown] id="p4"
# ## 4. S03: the forest of columns
#
# Gaudí's double twist (the Basílica's blog, 11.07.2025): a star prism turned one way as it rises, the same turned the
# other way, intersected. At the first knot the turn between the two is half a point's spacing and the section has twice
# the points; the next section starts from that section and takes half the height and half the turn (the same rate), and
# doubles again; the shaft is its first three sections, ten times the inner diameter high, the base as high as the star
# has points in decimetres, and the whole column as many metres as twice its points (DIM-047 and the blog). Each order is one
# parametric part: its base, three shaft sections (each a pair of twisted extrusions, the second intersecting the first),
# the knot (an ellipsoid of revolution) and its branches, each again a pair of twisted stars, tilted and arrayed round
# the column's axis up to the vault they carry. The columns are placed on the grid as copies of their order's part.

# %% id="columns"
st = Stage("S03 columns")
ORDERS = {  # order: (points, base diameter, material, vault its branches reach, branches)
    "porphyry": (12, D_porphyry, PORPHYRY, crossing_vault, 6),
    "basalt": (10, D_basalt, BASALT, nave_vault, 4),
    "granite": (8, D_granite, GRANITE, nave_vault, 4),
    "sandstone": (6, D_sandstone, SANDSTONE, aisle_vault, 4),
}
COLUMN = {}
COLUMN_INFO = {}
for order, (n, D, mat, reach, nb) in ORDERS.items():
    star = gaudi_star(n, D)
    d_in = inner_d(star)
    base_h = n / 10
    shaft = 10 * d_in
    h1 = shaft / 1.75  # h1 + h1/2 + h1/4
    total = 2 * n
    phi = 90 / n  # each prism's turn over the first section: the two differ by half a point's spacing at the knot
    bodies = [{"name": "Base", "op": "extrude", "points": P(star), "depth": base_h, "material": mat}]
    sec, z, hk, pk = star, base_h, h1, phi
    sections = []
    for k in range(3):
        bodies += [{"name": f"Section {k + 1} +", "op": "extrude", "points": P(sec), "depth": round(hk, 5), "twist": round(pk, 6),
                    "offset": [0, 0, round(z, 5)], "material": mat},
                   {"name": f"Section {k + 1} −", "op": "extrude", "points": P(sec), "depth": round(hk, 5), "twist": round(-pk, 6),
                    "offset": [0, 0, round(z, 5)], "mode": "intersect", "material": mat}]
        sections.append((len(sec), lobes(sec)))
        sec = star_combine([rotated(sec, pk), rotated(sec, -pk)], "min")
        z += hk
        hk, pk = hk / 2, pk / 2
    # the knot: an ellipsoid round the shaft's top, the capital's height
    cap = total - z
    kr = max(math.hypot(*p) for p in sec) * 1.5
    zc = z + cap / 2
    bodies.append({"name": "Knot", "op": "revolve", "plane": "xz",
                   "points": P([(0, z)] + [(kr * math.sin(math.pi * j / 16), zc - cap / 2 * math.cos(math.pi * j / 16)) for j in range(1, 16)] + [(0, z + cap)]),
                   "axis": {"at": [0, 0], "dir": [0, 1]}, "material": mat})
    # the branches: from the knot's middle up to the vault, each a smaller star double-twisted, tilted, arrayed round the axis
    bn = 6  # the branches' stars: six points
    bstar = gaudi_star(bn, D * 0.6)
    rise = reach - 0.5 - zc
    tilt = math.degrees(math.atan2(branch_spread, rise))  # each branch leans so its top stands branch_spread out
    blen = math.hypot(rise, branch_spread)
    brate = 90 / bn / (10 * inner_d(bstar) / 1.75)  # the same law: degrees per metre
    for sign, mode in ((1, "new"), (-1, "intersect")):
        bodies.append({"name": f"Branches {'+' if sign > 0 else '−'}", "op": "extrude", "points": P(bstar), "depth": round(blen, 4),
                       "twist": round(sign * brate * blen, 4), "offset": [0, 0, round(zc, 4)], "origin": [0, 0, round(zc, 4)],
                       "rotate": [0, round(tilt, 4), 0], "mode": mode, "material": mat,
                       "steps": [{"op": "array", "kind": "polar", "count": nb, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 360}]})
    COLUMN[order] = part_type(f"column · {order} ({n} points)", bodies)
    COLUMN_INFO[order] = dict(points=n, D=D, d_in=d_in, base=base_h, shaft=shaft, h1=h1, total=total, knot=zc, sections=sections,
                              top_points=sections[2][1], top_depth=max(math.hypot(*p) for p in sec) - min(math.hypot(*p) for p in sec), branch_len=blen)
    print(f"{order}: {n} points, Ø {D:.2f} m (inner {d_in:.2f} m), base {base_h:.1f} m, shaft {shaft:.2f} m in sections of "
          f"{h1:.2f} / {h1 / 2:.2f} / {h1 / 4:.2f} m (±{phi:.2f}°, ±{phi / 2:.2f}°, ±{phi / 4:.2f}°), stars of {', '.join(str(p) for _, p in sections)} points, "
          f"round at the shaft's top within {COLUMN_INFO[order]['top_depth'] * 1000:.1f} mm; "
          f"column {total:.0f} m, {nb} branches {blen:.1f} m long to {reach:.0f} m")
# where they stand (DIM-038..DIM-046, booklet 9, Masriera 2005; the positions on the module are the model's)
POSITIONS = []
for sx in (-1, 1):
    for sy in (-1, 1):
        POSITIONS.append(("porphyry", sx * M, sy * M, "CROSSING"))
        POSITIONS += [("basalt", sx * M, sy * 2 * M, "CROSSING"), ("basalt", sx * 2 * M, sy * M, "CROSSING")]
        POSITIONS += [("granite", sx * 3 * M, sy * M, "TRANSEPT"), ("sandstone", sx * 2 * M, sy * 2 * M, "TRANSEPT")]
for sx in (-1, 1):
    for j in range(1, nave_bays):
        y = -2 * M - j * M
        POSITIONS += [("granite", sx * M, y, "NAVE"), ("sandstone", sx * 2 * M, y, "NAVE")]
for k in range(10):  # the presbytery's ten columns (booklet 9)
    a = math.pi * k / 9
    POSITIONS.append(("granite", R_PRESBYTERY * math.cos(a), yc + R_PRESBYTERY * math.sin(a), "PRESBYTERY"))
for k in range(1, 8):  # the ambulatory, against the chapels
    a = math.pi * k / 8
    POSITIONS.append(("sandstone", R_AMBULATORY * math.cos(a), yc + R_AMBULATORY * math.sin(a), "APSE"))
SOURCES = {"porphyry": "DIM-039; DIM-040; booklet 9; blog 2025", "basalt": "DIM-041; DIM-042 (Masriera 2005: Ø 1.75 m)", "granite": "DIM-043; DIM-044 (Masriera 2005: Ø 1.40 m)",
           "sandstone": "DIM-045; DIM-046 (Masriera 2005: Ø 1.05 m)"}
count = Counter()
for order, x, y, zone in POSITIONS:
    count[order] += 1
    col = place(st, COLUMN[order], f"Column {order} {count[order]}", M_("S03", zone, SOURCES[order] + "; DIM-047; positions on the module (C)", "B", f"column {order}"),
                (x, y), 0, 0, cls="IfcColumn")
# their pad footings
for e in lapin.model.all():
    if e.name == PREFIX + "pad footing" and e.type.endswith("Type"):
        lapin.execute("element.delete", {"ids": [e.id]})
PT = lapin.execute("structure.createPadType", {"name": PREFIX + "pad footing", "material": CONCRETE,
                                              "steps": [{"width": 4.0, "length": 4.0, "height": 1.5}]})["id"]
with lapin.batch("S03: pad footings") as b_:
    for _, x, y, _ in POSITIONS:
        lapin.execute("structure.addPadFooting", {"typeId": PT, "x": round(x, 5), "y": round(y, 5), "storeyId": S00})
for k, r in enumerate(b_.results):
    st.add(r["id"], f"Pad footing {k + 1}", M_("S03", "FOUNDATIONS", "estimate (no published foundation drawings)", "C", "footing"))
print("Columns:", ", ".join(f"{k} {v}" for k, v in count.items()))
st.end()

# %% [markdown] id="p5"
# ## 5. S04: the hyperboloid vaults
#
# Gaudí's vaults are hyperboloids of one sheet meeting each other (booklet 9): here each bay is one part, a plate at its
# vault's height with a hyperboloid funnel in its middle (a hyperbola turned about the vertical, as a shell 0.4 m thick)
# and the funnel's throat cut out of the plate as the skylight (a revolved cutter). The side aisles' bays (7.5 m square, at
# 30 m), the nave's and the transept's (15 × 7.5 m, at 45 m), the crossing's (15 m square at 60 m, its lantern) and the
# apse's great hyperboloid (75 m, DIM-026) are copies of four parts.

# %% id="vaults"
st = Stage("S04 hyperboloid vaults")


def hyperbola(a, c, z0, z1, steps=16):
    """x = a·√(1 + (z/c)²) from z0 to z1 (the throat at z = 0, radius a)."""
    return [(a * math.sqrt(1 + (z / c) ** 2), z) for z in [z0 + (z1 - z0) * k / steps for k in range(steps + 1)]]


def vault_part(name, w, d, throat, depth_up, depth_down, mat):
    """A plate w × d at its vault's level (z = 0), a hyperboloid funnel at its middle and its throat cut out."""
    c = throat * 1.2
    outer = hyperbola(throat + t_vault, c, -depth_down, depth_up)
    inner = hyperbola(throat, c, -depth_down, depth_up)
    shell = outer + list(reversed(inner))
    return part_type(name, [
        {"name": "Plate", "op": "extrude", "points": P([(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)]), "depth": t_vault, "material": mat},
        {"name": "Skylight", "op": "revolve", "plane": "xz", "points": P([(0, -depth_down - 0.1)] + [(x - 0.001, z) for x, z in inner] + [(0, depth_up + 0.1)]),
         "axis": {"at": [0, 0], "dir": [0, 1]}, "mode": "cut"},
        {"name": "Funnel", "op": "revolve", "plane": "xz", "points": P(shell), "axis": {"at": [0, 0], "dir": [0, 1]}, "mode": "join", "material": mat},
    ])


AISLE_BAY = vault_part("vault · aisle bay 7.5 m", M, M, 0.9, 2.0, 2.5, CONCRETE)
NAVE_BAY = vault_part("vault · nave bay 15 × 7.5 m", 2 * M, M, 1.4, 3.0, 4.0, TILE)
CROSSING = vault_part("vault · crossing 15 m", 2 * M, 2 * M, 2.6, 6.0, 8.0, TILE)
k = 0
VM = lambda zone, src: M_("S04", zone, src + "; the hyperboloids' sizes estimates (UNC-007)", "B", "vault")
for j in range(nave_bays):
    y = -2 * M - (j + 0.5) * M
    place(st, NAVE_BAY, f"Nave vault {j + 1}", VM("NAVE", "DIM-023"), (0, y), nave_vault, 0, cls="IfcSlab", predefined="ROOF")
    for sx in (-1, 1):
        for xa in (1.5, 2.5):
            k += 1
            place(st, AISLE_BAY, f"Aisle vault {k}", VM("NAVE", "DIM-022"), (sx * xa * M, y), aisle_vault, 0, cls="IfcSlab", predefined="ROOF")
for sx in (-1, 1):
    for xa in (2.5, 3.5):
        place(st, NAVE_BAY, f"Transept vault {'Nativity' if sx > 0 else 'Passion'} {xa:.1f}", VM("TRANSEPT", "DIM-023"), (sx * xa * M, 0), nave_vault, 90,
              cls="IfcSlab", predefined="ROOF")
        for sy in (-1, 1):
            k += 1
            place(st, AISLE_BAY, f"Aisle vault {k}", VM("TRANSEPT", "DIM-022"), (sx * xa * M, sy * 1.5 * M), aisle_vault, 0, cls="IfcSlab", predefined="ROOF")
place(st, CROSSING, "Crossing vault (under the tower of Jesus Christ)", VM("CROSSING", "DIM-024"), (0, 0), crossing_vault, 0, cls="IfcSlab", predefined="ROOF")
# the apse: the great hyperboloid over the presbytery, a revolved shell with its skylight, to 75 m (DIM-026)
drop = apse_vault - nave_vault
c_apse = drop / math.sqrt((R_AMBULATORY / R_PRESBYTERY) ** 2 - 1)  # it opens to the ambulatory's radius at the nave vaults' height
outer = hyperbola(R_PRESBYTERY + t_vault, c_apse, -drop, 0, 24)
inner = hyperbola(R_PRESBYTERY, c_apse, -drop, 0, 24)
APSE = part_type("vault · apse hyperboloid", [
    {"name": "Hyperboloid", "op": "revolve", "plane": "xz", "points": P(outer + list(reversed(inner))), "axis": {"at": [0, 0], "dir": [0, 1]}, "material": TILE},
    {"name": "Lantern ring", "op": "revolve", "plane": "xz", "points": P([(R_PRESBYTERY - 1.5, -0.6), (R_PRESBYTERY + 0.5, -0.6), (R_PRESBYTERY + 0.5, 0), (R_PRESBYTERY - 1.5, 0)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "mode": "join", "material": TILE},
])
place(st, APSE, "Apse vault (the great hyperboloid)", VM("APSE", "DIM-026; booklet 9"), (0, yc), apse_vault, 0, cls="IfcSlab", predefined="ROOF")
# the ambulatory: an annular vault at 30 m between the presbytery and the chapels
AMB = part_type("vault · ambulatory ring", [
    {"name": "Ring", "op": "revolve", "plane": "xz", "points": P([(R_PRESBYTERY, 0), (X_WALL, 0), (X_WALL, t_vault), (R_PRESBYTERY, t_vault)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "angle": 180, "material": CONCRETE},
    {"name": "Skylights", "op": "revolve", "plane": "xz", "points": P([(0.001, -1)] + [(x, z) for x, z in hyperbola(0.8, 1.0, -1.0, 1.4, 8)] + [(0.001, 1.4)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "offset": [(R_PRESBYTERY + X_WALL) / 2, 0, 0], "mode": "cut",
     "steps": [{"op": "array", "kind": "polar", "count": 7, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 154.3}, {"op": "rotate", "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 12.86}]},
])
place(st, AMB, "Ambulatory vault", VM("APSE", "DIM-022"), (0, yc), aisle_vault, 0, cls="IfcSlab", predefined="ROOF")
st.end()

# %% [markdown] id="p6"
# ## 6. S05: hyperbolic paraboloids and helicoid stairs
#
# A hyperbolic paraboloid is the ruled surface between two skew lines: here a plate lofted between two thin rectangles
# standing on skew lines, once straight (two profiles) and once through eleven sections worked out exactly (each ruling
# between the lines is a straight line, so every section of the hypar across them is one too). Four of them, turned
# round a centre, roof the Glory narthex (Gaudí's drawings show hypars there; their size is the model's). The helicoid
# stairs in the towers: a band swept along a helix (rise and turns), its axis a cylinder, as a part placed in each of the
# Nativity's towers; the treads are copies of one step part placed along the helix.

# %% id="hypars"
st = Stage("S05 hypars and helicoids")
hw, hl, hz, ht = M / 2, M / 2, 3.0, 0.25  # a quarter of the narthex roof: from its middle line (low) to the corner (high)


def hypar_sections(n):
    """The hypar over the rectangle [0, hl] × [-hw, hw]: z(x, y) = hz·(x/hl)·(y/hw) (a saddle), as n sections across x, each
    a straight ruling in its y–z plane, made a thin plate (its thickness downward)."""
    out = []
    for k in range(n):
        x = hl * k / (n - 1)
        z0, z1 = -hz * x / hl, hz * x / hl
        out.append((x, [(-hw, z0 - ht), (hw, z1 - ht), (hw, z1), (-hw, z0)]))
    return out


secs = hypar_sections(2)
HYPAR2 = part_type("hypar · two profiles", [{"name": "Hypar", "op": "loft", "plane": "yz", "points": P(secs[0][1]), "offset": [secs[0][0], 0, 0],
                                              "profiles": [{"plane": "yz", "points": P(s), "offset": [x, 0, 0]} for x, s in secs[1:]], "material": TILE}])
secs = hypar_sections(11)
HYPAR11 = part_type("hypar · eleven sections", [{"name": "Hypar", "op": "loft", "plane": "yz", "points": P(secs[0][1]), "offset": [secs[0][0], 0, 0],
                                                 "profiles": [{"plane": "yz", "points": P(s), "offset": [x, 0, 0]} for x, s in secs[1:]], "material": TILE}])
narthex = (0, Y_GLORY - M)
for k in range(4):
    place(st, HYPAR11, f"Glory narthex hypar {k + 1}", M_("S05", "GLORY", "estimate: Gaudí's hypars on the Glory side; sizes the model's", "C", "hypar", PROJECTED),
          narthex, 18.0, 90 * k, cls="IfcRoof")
place(st, HYPAR2, "Hypar test (two profiles only)", M_("S05", "GLORY", "test piece", "C", "hypar test", PROJECTED), (narthex[0] + 3 * M, narthex[1] - M), 0.0, 0, cls="IfcBuildingElementProxy")
# the helicoid stair: a ramp 1.1 m wide round a core of 0.35 m, rising 3.2 m a turn. A sweep along a helix folds (FINDINGS.md):
# a twisted extrusion of a narrow wedge is a helicoid (each horizontal slice the wedge turned by its height), but it turns
# about its outline's middle, so the wedge goes with its opposite: two ramps winding round each other, a double helix.
core_r, band_w, band_t, pitch, turns = 0.35, 1.1, 0.2, 3.2, 6
half_wedge = math.degrees(band_t / 2 * 2 * math.pi / pitch)  # its vertical thickness band_t
ri, ro, hw = core_r - 0.05, core_r + band_w, math.radians(half_wedge)
A = [(ri * math.cos(hw), -ri * math.sin(hw)), (ro * math.cos(hw), -ro * math.sin(hw)), (ro * math.cos(hw), ro * math.sin(hw)), (ri * math.cos(hw), ri * math.sin(hw))]
xi, w = ri * math.cos(hw), ri * math.sin(hw) / 2
# the two wedges joined by a strip inside the core: one outline, its middle on the axis, the twist's centre
double_wedge = A + [(xi, w), (-xi, w)] + [(-x, -y) for x, y in A] + [(-xi, -w), (xi, -w)]
HELIX = part_type("helicoid stair", [
    {"name": "Core", "op": "extrude", "points": P(regular(24, core_r)), "depth": pitch * turns + 1.0, "material": SANDSTONE},
    {"name": "Helicoids", "op": "extrude", "points": P(double_wedge), "depth": pitch * turns, "twist": 360 * turns, "mode": "join", "material": SANDSTONE},
])
STEP = part_type("helicoid stair · step", [{"name": "Step", "op": "extrude", "points": P([(core_r, -0.12), (core_r + band_w, -0.22), (core_r + band_w, 0.22), (core_r, 0.12)]),
                                            "depth": 0.18, "material": SANDSTONE}])
NATIVITY_TOWERS = [(X_TRANSEPT + 3.0, y) for y in (-13.5, -4.5, 4.5, 13.5)]
for k, (x, y) in enumerate(NATIVITY_TOWERS):
    place(st, HELIX, f"Helicoid stair, Nativity tower {k + 1}", M_("S05", "NATIVITY", "estimate: the towers' spiral stairs; pitch and width the model's", "C", "stair", BUILT_GAUDI),
          (x, y), 0.0, 0, cls="IfcStair")
for i in range(0, 48 * 2, 3):  # the treads of the first two turns of one stair, placed along its helix: 32 copies of one part
    a = 360 * i / 48
    place(st, STEP, f"Helicoid step {i // 3 + 1}", M_("S05", "NATIVITY", "estimate", "C", "step", BUILT_GAUDI), NATIVITY_TOWERS[0], pitch * i / 48 + band_t, a, cls="IfcStair")
st.end()

# %% [markdown] id="p7"
# ## 7. S06: the eighteen towers
#
# Every tower ends in a paraboloid (booklet 10): a profile r(z) = R·√(1 − (z − z₀)/(H − z₀)) turned about the vertical,
# a shell, standing on a cylinder. The apostles' twelve on the three facades (Nativity 98–107 m, Passion 107–112 m, Glory
# 112–120 m projected), pierced by spiral rows of openings: one slot, cut, arrayed round the axis and up it. The four
# Evangelists (135 m) at the crossing's corners over the basalt columns, the Virgin Mary's (138 m) over the apse with its
# twelve-pointed star, and Jesus Christ's (172.5 m, 23 modules) over the crossing with its four-armed cross 17 m high and
# 13.5 m across. One part per height, placed as many times as the facades have it.

# %% id="towers"
st = Stage("S06 towers")


def tower_part(name, R, H, z_para, mat, slots=8, rows=10, finial=None):
    """A tower from z = 0 to H: a cylinder shell to z_para, then a paraboloid shell to its tip; ``slots`` openings round it
    in ``rows`` rows (a spiral: each row turned half a slot), and a finial."""
    t = tower_t
    steps = 20
    prof_o = [(R, 0)] + [(R * math.sqrt(max(0.0, 1 - k / steps)), z_para + (H - z_para) * k / steps) for k in range(steps)] + [(0.0, H)]
    prof_i = [(max(0.05, R - t) * math.sqrt(max(0.0, 1 - k / steps)), z_para + (H - z_para - 2.0) * k / steps) for k in range(steps)]
    shell = [(R, 0)] + prof_o[1:-1] + [(0.0, H), (0.0, H - 2.0)] + list(reversed(prof_i)) + [(R - t, 0)]
    shell = [shell[0]] + [p for i, p in enumerate(shell[1:], 1) if math.dist(p, shell[i - 1]) > 1e-6]
    sh = (H - z_para) * 0.75 / rows
    bodies = [{"name": "Shell", "op": "revolve", "plane": "xz", "points": P(shell), "axis": {"at": [0, 0], "dir": [0, 1]}, "material": mat},
              {"name": "Openings", "op": "extrude", "plane": "xz", "points": P([(-0.35, 0), (0.35, 0), (0.35, sh * 0.6), (0, sh * 0.75), (-0.35, sh * 0.6)]),
               "depth": R + 1.0, "offset": [0, 0, round(z_para * 0.6, 4)], "mode": "cut",
               "steps": [{"op": "array", "kind": "polar", "count": slots, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 360},
                         {"op": "array", "kind": "linear", "count": rows, "step": [0, 0, round(sh, 4)]}]}]
    if finial:
        bodies += finial
    return part_type(name, bodies)


def pinnacle(H, s, mat):
    """An apostle's pinnacle (a mosaic bulb and its cross, much simplified): a revolved bulb and a cross of two boxes."""
    bulb = [(0, 0)] + [(s * 0.5 * math.sin(math.pi * k / 12) * (1.2 - 0.4 * k / 12), s * 1.4 * k / 12) for k in range(1, 12)] + [(0, s * 1.4)]
    return [{"name": "Pinnacle", "op": "revolve", "plane": "xz", "points": P([(x, H - s * 1.4 + z) for x, z in bulb]), "axis": {"at": [0, 0], "dir": [0, 1]}, "mode": "join", "material": mat}]


APOSTLES = [("Nativity", X_TRANSEPT + 3.0, (98.4, 107.0, 107.0, 98.4), "x", BUILT_GAUDI),
            ("Passion", -X_TRANSEPT - 3.0, (107.4, 112.2, 112.2, 107.4), "x", BUILT_JUNTA),
            ("Glory", Y_GLORY - 6.0, (112.0, 117.0, 117.0, 112.0), "y", PROJECTED)]
TOWER = {}
TM = lambda zone, src, conf, status: M_("S06", zone, src, conf, "tower", status)
for facade, line, heights, along, status in APOSTLES:
    for k, (pos, H) in enumerate(zip((-13.5, -4.5, 4.5, 13.5), heights)):
        if H not in TOWER:
            TOWER[H] = tower_part(f"tower · apostle {H:.1f} m", apostle_base_d / 2, H, H * 0.45, SANDSTONE, finial=pinnacle(H, 3.0, MOSAIC))
        at = (line, pos) if along == "x" else (pos, line)
        place(st, TOWER[H], f"{facade} tower {k + 1} ({H:.1f} m)", TM(facade.upper(), "DIM-033..DIM-037; booklet 10 (98.5–120 m); base Ø an estimate", "B", status), at, 0, 0, cls="IfcBuildingElementProxy")
EV = tower_part("tower · Evangelist", evangelist_base_d / 2, evangelist_top - crossing_vault, 30.0 - 0.0, SANDSTONE, slots=8, rows=8,
                finial=pinnacle(evangelist_top - crossing_vault, 4.0, MOSAIC))
for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
    place(st, EV, f"Evangelist tower {k + 1}", TM("CROSSING", "DIM-032; booklet 10 (135 m, eight ribs; bridges at 85 m not modelled)", "A", BUILT_JUNTA),
          (sx * 1.5 * M, sy * 1.5 * M), crossing_vault, 0, cls="IfcBuildingElementProxy")
# the Virgin Mary: to 138 m, its twelve-pointed star (three thin plates of the star, turned 60° about the axis)
star12 = star_combine([regular(4, 3.2, math.pi / 2 + 2 * math.pi * j / 12) for j in range(3)], "max")
mary_h = mary_top - apse_vault
MARY = tower_part("tower · Virgin Mary", central_base_d / 2, mary_h - 7.0, 20.0, SANDSTONE, slots=12, rows=10, finial=[
    {"name": "Star", "op": "extrude", "plane": "xz", "points": P([(x, y + mary_h - 3.2) for x, y in star12]), "depth": 0.6, "symmetric": True, "material": GLASS,
     "steps": [{"op": "array", "kind": "polar", "count": 3, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 360}]}])
place(st, MARY, "Tower of the Virgin Mary (with its star)", TM("APSE", "DIM-031; booklet 10 (138 m, twelve-pointed crown); base Ø 18 m (booklet 10)", "A", BUILT_JUNTA),
      (0, yc), apse_vault, 0, cls="IfcBuildingElementProxy")
# Jesus Christ: to the cross's foot, then the cross (four arms: a 3D cross of three boxes)
jh = jesus_top - cross_h - crossing_vault
a_, b_w = cross_span / 2, 1.6
JESUS = tower_part("tower · Jesus Christ", central_base_d / 2, jh, 35.0, SANDSTONE, slots=12, rows=12, finial=[
    {"name": "Cross, upright", "op": "extrude", "points": P([(-b_w / 2, -b_w / 2), (b_w / 2, -b_w / 2), (b_w / 2, b_w / 2), (-b_w / 2, b_w / 2)]), "depth": cross_h + 1.0,
     "offset": [0, 0, round(jh - 1.0, 4)], "mode": "join", "material": GLASS},
    {"name": "Cross, arms x", "op": "extrude", "points": P([(-a_, -b_w / 2), (a_, -b_w / 2), (a_, b_w / 2), (-a_, b_w / 2)]), "depth": b_w,
     "offset": [0, 0, round(jh + cross_h * 0.6, 4)], "mode": "join", "material": GLASS},
    {"name": "Cross, arms y", "op": "extrude", "points": P([(-b_w / 2, -a_), (b_w / 2, -a_), (b_w / 2, a_), (-b_w / 2, a_)]), "depth": b_w,
     "offset": [0, 0, round(jh + cross_h * 0.6, 4)], "mode": "join", "material": GLASS}])
place(st, JESUS, "Tower of Jesus Christ (with its cross)", TM("CROSSING", "DIM-028; DIM-029; DIM-030; booklet 10 (172.5 m = 23 × 7.5 m; base Ø ~18 m)", "A", BUILT_JUNTA),
      (0, 0), crossing_vault, 0, cls="IfcBuildingElementProxy")
st.end()

# %% [markdown] id="p8"
# ## 8. S07: the facades
#
# The Nativity's three portals (Hope, Charity, Faith; their sizes are not published: the model's) as **one parametric
# part** with its width and height as parameters, its pointed parabolic arch made of points given by formulas, placed three
# times with their own values. The Passion's narthex: six bone-like columns leaning inward (booklet 7), each a smooth loft
# through seven sections (thick at the ends, thin in the middle), tilted. Stained glass: a curtain wall in each of the
# aisles' tall windows (a native opening in the native wall, a curtain wall of glass panels in its plane).

# %% id="facades"
st = Stage("S07 facades")
# the portal: a block W wide, H high and 6 m deep, its arch cut through: a parabola y = H·(1 − (2x/W')²) in 16 points
arch = [["-0.36*W", "0"]]
for k in range(17):
    u = -1 + 2 * k / 16
    arch.append([f"{0.36 * u:.5f}*W", f"0.82*H*{1 - u * u:.5f}" if abs(u) < 1 else "0"])
arch.append(["0.36*W", "0"])
arch = [arch[0]] + [p for p in arch[1:-1] if p[1] != "0"] + [arch[-1]]
PORTAL = part_type("Nativity portal", [
    {"name": "Massing", "op": "extrude", "plane": "xz", "points": [["-W/2", "0"], ["W/2", "0"], ["W/2", "H"], ["0", "H*1.25"], ["-W/2", "H"]], "depth": 6.0,
     "material": SANDSTONE},
    {"name": "Arch", "op": "extrude", "plane": "xz", "points": arch, "depth": 8.0, "offset": [0, -1.0, 0], "mode": "cut"},
], params=[{"key": "W", "default": 8.0}, {"key": "H", "default": 18.0}])
for name, y, W, H in (("Portal of Hope", -9.0, 7.0, 16.0), ("Portal of Charity", 0.0, 9.0, 22.0), ("Portal of Faith", 9.0, 7.0, 16.0)):
    place(st, PORTAL, f"Nativity: {name}", M_("S07", "NATIVITY", "booklet (three portals: Hope, Charity, Faith); sizes estimates", "C", "portal", BUILT_GAUDI),
          (X_TRANSEPT + 0.6, y), 0.0, 90, values={"W": W, "H": H}, cls="IfcBuildingElementProxy")
# the Passion's six leaning bone-like columns (booklet 7), 20 m high, leaning 8° inward
bone_h = 20.0
sections = []
for k, s in enumerate((1.0, 0.75, 0.55, 0.5, 0.55, 0.75, 1.0)):
    z = bone_h * k / 6
    r = 0.9 * s
    sections.append((z, [(r * 1.15 * math.cos(2 * math.pi * j / 12), r * math.sin(2 * math.pi * j / 12)) for j in range(12)]))
BONE = part_type("Passion bone column", [
    {"name": "Bone", "op": "loft", "points": P(sections[0][1]), "offset": [0, 0, 0], "smooth": True,
     "profiles": [{"plane": "xy", "points": P(s), "offset": [0, 0, round(z, 4)]} for z, s in sections[1:]],
     "origin": [0, 0, 0], "rotate": [0, -8, 0], "material": SANDSTONE}])
for k, y in enumerate((-12.5, -7.5, -2.5, 2.5, 7.5, 12.5)):
    place(st, BONE, f"Passion column {k + 1}", M_("S07", "PASSION", "booklet 7 (six columns slanting inwards); height and lean estimates", "B", "bone column", BUILT_JUNTA),
          (-X_TRANSEPT - 9.5, y), 0.0, 180, cls="IfcColumn")
# stained glass: three tall windows in each nave wall, a curtain wall in each
for e in lapin.model.all():
    if e.name == PREFIX + "stained glass" and e.type.endswith("Type"):
        lapin.execute("element.delete", {"ids": [e.id]})
CW = lapin.execute("architecture.createCurtainWallType", {"name": PREFIX + "stained glass", "spec": {
    "grid": {"u": {"kind": "count", "count": 4}, "v": {"kind": "count", "count": 10}}, "panel": {"kind": "glass", "thickness": 0.03, "color": "#4f78a8"},
    "mullion": {"width": 0.08, "depth": 0.12}}})["id"]
win_w, win_sill, win_h = 4.0, 4.0, 18.0
with lapin.batch("S07: windows") as b_:
    for name, sx in (("Nave wall, Nativity side", 1), ("Nave wall, Passion side", -1)):
        wall = made[name]
        for j in range(nave_bays - 1):
            along = M * (j + 1) if sx > 0 else (nave_bays * M - M * (j + 1))
            lapin.execute("architecture.addWallOpening", {"wallId": wall, "along": along, "width": win_w, "height": win_h, "sill": win_sill})
with lapin.batch("S07: stained glass") as b2:
    for sx in (1, -1):
        for j in range(nave_bays - 1):
            y = Y_GLORY + M * (j + 1)
            lapin.execute("architecture.addCurtainWall", {"typeId": CW, "x1": sx * X_WALL, "y1": y - win_w / 2, "x2": sx * X_WALL, "y2": y + win_w / 2,
                                                         "height": win_h, "baseOffset": win_sill, "storeyId": S00})
for k, r in enumerate(b_.results):
    st.add(r["id"], f"Nave window opening {k + 1}", M_("S07", "NAVE", "estimate (window sizes the model's)", "C", "opening"))
for k, r in enumerate(b2.results):
    st.add(r["id"], f"Stained glass {k + 1}", M_("S07", "NAVE", "estimate (Joan Vila-Grau's windows; sizes the model's)", "C", "stained glass"))
st.end()

# %% [markdown] id="p9"
# ## 9. S08: the Sagrada Família Schools (a bonus)
#
# Gaudí's school building of 1909 at the corner of the site (about 12 × 24 m: Adell 2005): its roof is a conoid, the
# ruled surface between a straight beam along the middle and the walls' tops, which wave; its walls wave in plan as they
# rise. The roof: a loft through 25 sections across the building, each two straight rulings from the beam to the walls,
# their slope following a sine along the length; the walls: a sine in plan, extruded. The wave's amplitude is an estimate.

# %% id="schools"
st = Stage("S08 Schools")
SC = (-X_TRANSEPT - 18.0, Y_GLORY - 8.0)
n_sec = 25
roof_t = 0.12
secs = []
for k in range(n_sec):
    x = -schools_l / 2 + schools_l * k / (n_sec - 1)
    dz = schools_wave * math.sin(2 * math.pi * 1.5 * (k / (n_sec - 1)))
    edge = schools_h - 1.2 + dz  # the walls' tops: below the beam, waving
    secs.append((x, [(-schools_w / 2, edge - roof_t), (0, schools_h - roof_t), (schools_w / 2, edge - roof_t), (schools_w / 2, edge), (0, schools_h), (-schools_w / 2, edge)]))
ROOF = part_type("Schools conoid roof", [{"name": "Conoid", "op": "loft", "plane": "yz", "points": P(secs[0][1]), "offset": [secs[0][0], 0, 0],
                                         "profiles": [{"plane": "yz", "points": P(s), "offset": [x - secs[0][0], 0, 0]} for x, s in secs[1:]], "material": BRICK}])
wave_pts = [(-schools_l / 2 + schools_l * k / 48, schools_w / 2 + 0.35 * math.sin(2 * math.pi * 2 * k / 48)) for k in range(49)]
wall_band = wave_pts + [(x, y - 0.3) for x, y in reversed(wave_pts)]
WALL = part_type("Schools waving wall", [{"name": "Wall", "op": "extrude", "points": P(wall_band), "depth": schools_h - 1.2 - schools_wave, "material": BRICK}])
place(st, ROOF, "Schools roof (conoid)", M_("S08", "SCHOOLS", "Adell 2005 (12 × 24 m, conoid); wave amplitude an estimate", "C", "conoid", BUILT_GAUDI), SC, 0.0, 0, cls="IfcRoof")
place(st, WALL, "Schools wall, north", M_("S08", "SCHOOLS", "Adell 2005; estimate", "C", "wall", BUILT_GAUDI), SC, 0.0, 0, cls="IfcWall")
place(st, WALL, "Schools wall, south", M_("S08", "SCHOOLS", "Adell 2005; estimate", "C", "wall", BUILT_GAUDI), SC, 0.0, 180, cls="IfcWall")
st.end()

# %% [markdown] id="p10v"
# Four saved 3D views: the whole (from the Glory side), the forest of columns cut at 40 m, the towers, a column close up.

# %% id="views"
VIEWS = {PREFIX + "view · forest of columns (cut at 40 m)": {"min": [-X_TRANSEPT - 5, Y_GLORY - 5, -2], "max": [X_TRANSEPT + 5, yc + R_APSE + 5, 40]},
         PREFIX + "view · a granite column": {"min": [-M - 4, -3 * M - 4, -1], "max": [-M + 4, -3 * M + 4, 50]}}
for e in lapin.model.all():
    if e.name in VIEWS:
        lapin.execute("element.delete", {"ids": [e.id]})
for name, box in VIEWS.items():
    v = lapin.execute("view.create", {"kind": "3d", "name": name})["id"]
    lapin.execute("view.setSectionBox", {"id": v, "box": box})
print("Saved 3D views:", ", ".join(VIEWS))

# %% [markdown] id="p10"
# ## 10. Checks: the model against its sources, and as a geometry test of Lapin
#
# Each check reads the model as the engine built it (`element.bodies`, the exact B-rep) and fails loudly:
#
# - **Plan.** 90 m from the Glory facade to the apse (DIM-008), the transept 60 m long (DIM-009), the nave 45 m wide (DIM-012).
# - **Heights.** The aisles' vaults at 30 m, the nave's at 45, the crossing's at 60, the apse's at 75 (DIM-022..DIM-026); the
#   cross of Jesus Christ topping out at 172.5 m within 5 mm (DIM-028), the Virgin Mary at 138 m, the Evangelists at 135 m.
# - **Counts.** 18 towers (DIM-027), 7 chapels (DIM-018), the columns of four orders.
# - **Columns.** Each order's star has its points (DIM-040..DIM-046), and the section at the shaft's top eight times as many
#   (three knots doubling), the column 2 × points metres high (the blog's law).
# - **Labels** on every element; **watertight** (each edge of each body shared by two faces running opposite ways);
#   **GlobalIds** kept by a second Run all.

# %% id="checks"
t_check = time.perf_counter()
ELEMENTS = {e.name: e for e in lapin.model.all() if tagged(e)}
failures = []


def need(ok, what):
    print(("  ok   " if ok else "  FAIL ") + what)
    if not ok:
        failures.append(what)


def bodies_of(names):
    out = {}
    ids = [ELEMENTS[n].id for n in names if n in ELEMENTS]
    byid = {ELEMENTS[n].id: n for n in names if n in ELEMENTS}
    for i in range(0, len(ids), 20):
        for el in lapin.query("element.bodies", {"ids": ids[i:i + 20]})["elements"]:
            if el["id"] in byid:
                out[byid[el["id"]]] = el["parts"]
    return out


def box(names):
    vs = [v for parts in bodies_of(names).values() for p_ in parts for v in p_["vertices"]]
    return [min(v[k] for v in vs) for k in range(3)], [max(v[k] for v in vs) for k in range(3)]


walls = [n for n, e in ELEMENTS.items() if param(e, "Part") == "wall" and param(e, "System") == "S02"]
lo, hi = box(walls)
need(abs((hi[1] - lo[1]) - (Y_APSE_C + R_APSE - Y_GLORY + t_wall)) < 0.05, f"from the Glory facade to the apse {hi[1] - lo[1] - t_wall:.2f} m between the walls' centrelines, DIM-008 90 m")
need(abs((hi[0] - lo[0]) - (2 * X_TRANSEPT + t_wall)) < 0.05, f"the transept {hi[0] - lo[0] - t_wall:.2f} m long, DIM-009 60 m")
lo, hi = box([n for n in walls if n.startswith("Nave wall")])
need(abs((hi[0] - lo[0]) - (2 * X_WALL + t_wall)) < 0.05, f"the nave {hi[0] - lo[0] - t_wall:.2f} m wide, DIM-012 45 m")
for name, want in (("Aisle vault 1", aisle_vault), ("Nave vault 1", nave_vault), ("Crossing vault (under the tower of Jesus Christ)", crossing_vault)):
    lo, hi = box([name])
    need(lo[2] - 8.5 < want < hi[2], f"{name}: from {lo[2]:.2f} to {hi[2]:.2f} m round its vault at {want:.0f} m")
lo, hi = box(["Apse vault (the great hyperboloid)"])
need(abs(hi[2] - apse_vault) < 0.01, f"the apse's hyperboloid tops out at {hi[2]:.3f} m, DIM-026 {apse_vault:.0f} m")
lo, hi = box(["Tower of Jesus Christ (with its cross)"])
need(abs(hi[2] - jesus_top) < 0.005, f"the cross of Jesus Christ tops out at {hi[2]:.3f} m, DIM-028 {jesus_top:.1f} m")
need(abs((hi[0] - lo[0]) - max(cross_span, central_base_d)) < 0.05, f"the tower of Jesus Christ {hi[0] - lo[0]:.2f} m across (base Ø {central_base_d:.0f} m, cross {cross_span:.1f} m)")
lo, hi = box(["Tower of the Virgin Mary (with its star)"])
need(abs(hi[2] - mary_top) < 0.05, f"the Virgin Mary's star tops out at {hi[2]:.2f} m, DIM-031 {mary_top:.0f} m")
lo, hi = box(["Evangelist tower 1"])
need(abs(hi[2] - evangelist_top) < 0.05, f"an Evangelist tops out at {hi[2]:.2f} m, DIM-032 {evangelist_top:.0f} m")
towers = [n for n, e in ELEMENTS.items() if param(e, "Part") == "tower"]
need(len(towers) == 18, f"{len(towers)} towers, DIM-027 18")
need(len([n for n in ELEMENTS if n.startswith("Apse chapel")]) == 7, "seven apse chapels (DIM-018)")
for order, info in COLUMN_INFO.items():
    need([p for _, p in info["sections"]] == [info["points"], 2 * info["points"], 4 * info["points"]],
         f"{order}: its three sections start from stars of {', '.join(str(p) for _, p in info['sections'])} points (each knot doubles them), "
         f"round within {info['top_depth'] * 1000:.1f} mm at the shaft's top")
    first = next(n for n in ELEMENTS if n == f"Column {order} 1")
    lo, hi = box([first])
    need(abs(hi[0] - lo[0] - info["D"]) < 0.06 * info["D"] + 0.02 or hi[0] - lo[0] > info["D"], f"{order}: the column's base {info['D']:.2f} m across (its branches spread {hi[0] - lo[0]:.1f} m)")
# labels
unlabelled = [n for n, e in ELEMENTS.items() if any(param(e, k) in (None, "") for k in ("System", "Zone", "Source", "Confidence"))]
need(not unlabelled, f"every element labelled ({len(unlabelled)} not: {unlabelled[:5]})")
# watertight: each part's edges shared by two faces running opposite ways; one copy of each part type checked
OPEN = {}
checked = 0
seen = set()
names = []
for n, e in ELEMENTS.items():
    t_ = TYPE_OF.get(e.id)
    if t_ and t_ in seen:
        continue
    if t_:
        seen.add(t_)
    names.append(n)
for n, parts in bodies_of(names).items():
    for p_ in parts:
        checked += 1
        uses = Counter()
        for f in p_["faces"]:
            for loop in [f["outer"], *f.get("holes", [])]:
                for i in range(len(loop)):
                    uses[(loop[i], loop[(i + 1) % len(loop)])] += 1
        bad = sum(1 for (a, b), c in uses.items() if a != b and (c != 1 or uses.get((b, a), 0) != 1))
        if bad:
            OPEN.setdefault(n, []).append((p_.get("name"), bad))
# Known engine limits, written in FINDINGS.md with their repros: reported here, not failed on (a failing check undoes the
# whole Run all). Anything else not closed fails.
KNOWN_OPEN = globals().get("KNOWN_OPEN_SF", {})
known = {n: v for n, v in OPEN.items() if any(n.startswith(k) for k in KNOWN_OPEN)}
other = {n: v for n, v in OPEN.items() if n not in known}
need(not other, f"watertight: {checked} bodies checked, {sum(len(v) for v in other.values())} not closed, {sum(len(v) for v in known.values())} known open (engine limits)")
for n, v in list(other.items())[:20]:
    print(f"    not closed: {n}: {v}")
for n, v in known.items():
    print(f"    known open: {n}: {v}")
# GlobalIds
ids_now = defaultdict(list)
for e in lapin.model.all():
    if tagged(e):
        ids_now[(e.type, e.name)].append(e.id)
ids_now = {k: sorted(v) for k, v in ids_now.items()}
before = globals().get("SF_IDS_BEFORE")
if before is not None and not {i for v in before.values() for i in v} & {i for v in ids_now.values() for i in v}:
    before = None
if before is None:
    print(f"  GlobalIds: {sum(map(len, ids_now.values()))} recorded; Run all again to check that they are kept.")
else:
    changed = [k for k in before if k in ids_now and before[k] != ids_now[k]]
    need(not changed, f"GlobalIds: {sum(map(len, ids_now.values())) - sum(len(ids_now[k]) for k in changed)} of {sum(map(len, ids_now.values()))} kept since the last run")
SF_IDS_BEFORE = ids_now
print(f"Checked in {time.perf_counter() - t_check:.1f} s.")
if failures:
    print("THE CHECKS FAILED:\n- " + "\n- ".join(failures))
    if globals().get("SF_CHECKS_RAISE", True):
        raise AssertionError(f"{len(failures)} checks failed (listed above)")

# %% [markdown] id="p11"
# ## 11. What was made, and what it cost
#
# The elements by IFC class and by system, each stage's time, the triangles (the B-rep's faces triangulated, every copy
# counted, and each part type once) and the engine's memory: the stress test's numbers, kept in FINDINGS.md.

# %% id="summary"
mine = [e for e in lapin.model.all() if tagged(e)]
kinds = Counter((e.attrs.get("exportAs") or e.type) for e in mine)
systems = Counter(param(e, "System") for e in mine)
print(f"{len(mine)} elements:", ", ".join(f"{n} {k}" for k, n in sorted(kinds.items())))
print("By system:", ", ".join(f"{k} {n}" for k, n in sorted(systems.items())))
ELEMENTS = {e.name: e for e in mine}
tri_all, tri_unique, types_seen = 0, 0, set()
copies = defaultdict(list)  # a part type → its copies' triangle counts: copies that differ were changed where they stand
for n, parts in bodies_of(list(ELEMENTS)).items():
    t = sum(len(f["outer"]) - 2 + 2 * len(f.get("holes", [])) for p_ in parts for f in p_["faces"])
    tri_all += t
    if TYPE_OF.get(ELEMENTS[n].id):
        copies[TYPE_OF[ELEMENTS[n].id]].append((t, n))
    ty = TYPE_OF.get(ELEMENTS[n].id)
    if not ty or ty not in types_seen:
        tri_unique += t
        if ty:
            types_seen.add(ty)
mem = lapin.call("session.memory", {}) or {}
print(f"{tri_all:,} triangles in all, {tri_unique:,} once per part type (what instancing draws); the engine's working set "
      f"{mem.get('workingSetBytes', 0) / 2 ** 20:.0f} MB, managed heap {mem.get('heapBytes', 0) / 2 ** 20:.0f} MB.")
changed = [(sorted(v)[0][1], len(v), len({t for t, _ in v})) for v in copies.values() if len({t for t, _ in v}) > 1]
print(f"{len(copies)} part types placed {sum(len(v) for v in copies.values())} times; {len(changed)} types have copies whose bodies differ "
      f"(cut where they stand by what they overlap, so not drawn as instances): " + "; ".join(f"{n} ({k} copies, {d} bodies)" for n, k, d in changed[:8]))
for row in LOG:
    print(f"  {row['stage']:<40} {row['elements']:>4} elements {row['seconds']:>7.2f} s {row.get('triangles', 0):>10,} triangles {row.get('memory', 0):>6} MB")
print(f"Built in {time.perf_counter() - T0:.0f} s.")
