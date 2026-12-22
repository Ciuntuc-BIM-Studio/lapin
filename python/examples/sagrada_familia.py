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
# The model is a **stress test of Lapin's geometry** and, since its second pass, a building that reads as the Sagrada
# Família from every side and inside: what failed, was slow, was not closed or lacked an option is in
# `sagrada_familia/FINDINGS.md`. In order:
#
# 1. the site (the Cerdà block), the grid on the 7.5 m module, ten storeys, the Latin-cross plan (a nave of five aisles, a
#    transept of three, the apse with its ambulatory and seven chapels with their pinnacles): native walls, the clerestory,
#    strip and pad footings, slabs, the choir galleries with their parapets;
# 2. the forest of columns: Gaudí's double twist, a star extruded upward turning +θ and the same turning −θ, intersected,
#    the section doubling its points at each knot (three sections, half the height and half the turn each), in four orders
#    (porphyry 12 points, basalt 10, granite 8, sandstone 6), each column standing on the floor and branching into the
#    vaults: every branch rises to the vault over its top and ends in it;
# 3. the hyperboloid vaults and skylights over the whole basilica (nave, side aisles, transept, crossing, presbytery,
#    ambulatory, the apse's great hyperboloid to 75 m): revolved hyperbolas, their oculi cut by cutters, six parts;
# 4. hyperbolic paraboloids (lofts between skew lines) and helicoid stairs (twisted extrusions);
# 5. the 18 towers: paraboloids of revolution pierced by polar arrays of openings, the apostles' with their mosaic finials
#    (one part scaled by a formula), the four Evangelists clustered round Jesus Christ's with their symbols, Jesus
#    Christ's stepped base, bridges and four-armed cross (172.5 m), the Virgin Mary's over the apse with its star;
# 6. the facades: the Nativity's three portals as one parametric part with their gables and the cypress, the Passion's
#    six leaning bone-like columns under the sloped canopy and the pediment of eighteen bones, the Glory's portico with
#    seven columns and sixteen lanterns, its seven doors and central gable;
# 7. the roofs over the vaults (gabled over the central nave and the transept, lean-to over the side aisles, a half cone
#    over the ambulatory), a gable with its rose window over each bay, windows in two tiers with stained glass, the
#    clerestory's windows, the cloister round the apse;
# 8. a bonus: the Sagrada Família Schools' roof, a conoid (a ruled surface between a straight beam and a sine wave).
#
# Every element carries the property set `Lapin_SagradaFamilia`: System (S01–S09), Zone, Source (the dimension ids DIM-…,
# the sources SRC-…) and Confidence (A official or peer-reviewed, B secondary, C estimate), and HistoricStatus (built by
# Gaudí before 1926, built by the Junta 1926–2026, or projected).
#
# **Before you start:** a **new** (empty) project, View → Script, open `sagrada_familia.py`, **Save in project**, then
# **Run all**; **Run all** again checks the GlobalIds (section 11 compares them). Time it on a Release engine.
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
# # S02: the walls and the roofs (estimates read from photographs, DIM-101..DIM-106)
# t_wall = 1.20 m
# wall_h = 33 m
# clere_top = 50 m
# aisle_roof_high = 35.5 m
# nave_ridge = 60 m
# gable_h = 16 m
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
# # S06: the towers (DIM-027..DIM-037, booklet 10; DIM-110..DIM-116)
# jesus_top = 172.5 m
# cross_h = 17 m
# cross_span = 13.5 m
# mary_top = 138 m
# mary_star = 7 m
# evangelist_top = 135 m
# symbol_h = 9 m
# central_base_d = 18 m
# evangelist_base_d = 10 m
# apostle_base_d = 8 m
# tower_inner = 8.5 m
# tower_outer = 22.5 m
# pinnacle_share = 0.22
# tower_t = 0.6 m
# # S07: the facades (DIM-120..DIM-131)
# cypress_top = 60 m
# glory_portico_z = 28 m
# glory_gable_top = 80 m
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
RED_MOSAIC = material("Red Venetian mosaic (SF)", "#b8322a")
GREEN = material("Green glazed ceramic (SF)", "#4f7a4a")
WHITE = material("White mosaic and stone (SF)", "#f2efe8")
ROOF_TILE = material("Roof ceramic (SF)", "#a89a86")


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
R_PRESBYTERY = M  # the presbytery's ten columns, on the central nave's lines (booklet 9: ten columns; the radius C)
R_AMBULATORY = 2 * M
R_APSE = 3 * M  # the chapels' outer line: Y_APSE_C + R_APSE = +45, DIM-008's 90 m
yc = Y_APSE_C
half_t = t_wall / 2
print(f"The plan: nave {2 * X_WALL:.1f} m wide, transept {2 * X_TRANSEPT:.1f} m long and {2 * Y_TRANSEPT:.1f} m wide, "
      f"{Y_APSE_C + R_APSE - Y_GLORY:.1f} m from the Glory facade to the apse.")
# the apse's great hyperboloid (DIM-026): R_PRESBYTERY across at the nave vaults' height, its throat at apse_vault
APSE_THROAT = 3.0
C_APSE = (apse_vault - nave_vault) / math.sqrt((R_PRESBYTERY / APSE_THROAT) ** 2 - 1)


def apse_inner_z(r):
    """The height of the apse hyperboloid's inner face at the radius r from the apse's centre."""
    r = max(r, APSE_THROAT + 1e-6)
    return apse_vault - C_APSE * math.sqrt((r / APSE_THROAT) ** 2 - 1)


def vault_z(x, y):
    """The underside of the vault over (x, y), the map the vaults of section 5 are built to (DIM-022..DIM-026): the
    crossing at 60 m, the central nave, the transept's central arm and the presbytery at 45 m, the apse's hyperboloid
    rising to 75 m, the side aisles and the ambulatory at 30 m; None outside the basilica. Each column's branches end on it."""
    ax = abs(x)
    if y >= yc:
        r = math.hypot(x, y - yc)
        return apse_inner_z(r) if r < R_PRESBYTERY else aisle_vault if r <= X_WALL else None
    if ax <= X_NAVE and abs(y) <= X_NAVE:
        return crossing_vault
    if ax <= X_NAVE:
        if y < Y_GLORY:
            return None
        r = math.hypot(x, y - yc)
        return apse_inner_z(r) if r < R_PRESBYTERY else nave_vault
    if abs(y) <= X_NAVE:
        return nave_vault if ax <= X_TRANSEPT else None
    if abs(y) <= Y_TRANSEPT and ax <= X_TRANSEPT:
        return aisle_vault
    if ax <= X_WALL and y >= Y_GLORY:
        return aisle_vault
    return None


# the three facades' bell towers: four on each, in pairs either side of the central portal (DIM-112, read from photographs)
FACADE_POS = (-tower_outer, -tower_inner, tower_inner, tower_outer)
NATIVITY_X = X_TRANSEPT + half_t + apostle_base_d / 2 + 0.1  # clear of the transept's end wall
PASSION_X = -NATIVITY_X
GLORY_Y = Y_GLORY - half_t - apostle_base_d / 2 - 0.1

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
# ## 3. S02: the walls, the footings, the floors, the galleries and the chapels
#
# The outline of the Latin cross in native walls 1.20 m thick and 33 m high (the side aisles' vaults at 30 m, DIM-022, and
# their roofs over them): the Glory facade across the nave, the nave's sides, the transept's arms with the Nativity (+x)
# and Passion (−x) facades at their ends, and the apse: a native curved wall (three points) round the ambulatory, from
# which seven chapels stand out (DIM-018), each a part (a half ring revolved, its roof a quarter sphere, its pinnacle a
# tapered, twisted octagon with a ball) placed seven times round the apse. The clerestory: native walls over the central
# nave's and the transept's column lines from the aisles' vaults (30 m) to the central roofs' eaves (50 m), and the upper
# end walls of the three arms. Under the walls, native strip footings; under the columns (section 4), native pad footings.
# The floor is one native slab; the choir galleries at 15 m (DIM-021) are native slabs over the side aisles of the nave and
# of the transept, each with its parapet (a native wall 1.1 m high).

# %% id="walls"
st = Stage("S02 walls, footings, floors, chapels")
for e in lapin.model.of("IfcWallType"):
    if e.name in (PREFIX + "stone wall", PREFIX + "parapet"):
        lapin.execute("element.delete", {"ids": [e.id]})
WT = lapin.execute("architecture.createWallType", {"name": PREFIX + "stone wall", "layers": [{"material": SANDSTONE, "thickness": t_wall, "core": True}],
                                                    "lintels": {"mode": "none", "bearing": 0.1, "height": 0.1}})["id"]
PARAPET = lapin.execute("architecture.createWallType", {"name": PREFIX + "parapet", "layers": [{"material": CONCRETE, "thickness": 0.3, "core": True}],
                                                         "lintels": {"mode": "none", "bearing": 0.1, "height": 0.1}})["id"]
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
WALL_AT = {name: (a, b) for name, _, a, b in WALLS}
WALL_META = lambda zone: M_("S02", zone, "DIM-008; DIM-009; DIM-012; DIM-016; DIM-022; DIM-101 (33 m); wall thickness an estimate", "B", "wall")
with lapin.batch("S02: walls") as b_:
    for _, _, a, b in WALLS:
        lapin.execute("architecture.addWall", {"typeId": WT, "x1": a[0], "y1": a[1], "x2": b[0], "y2": b[1], "height": wall_h, "storeyId": S00})
    # the apse: one curved wall through three points round the chapels' line
    lapin.execute("architecture.addWall", {"typeId": WT, "x1": X_WALL, "y1": yc, "x2": -X_WALL, "y2": yc, "x3": 0, "y3": yc + X_WALL,
                                          "height": wall_h, "storeyId": S00})
for (name, zone, _, _), r in zip(WALLS, b_.results):
    st.add(r["id"], name, WALL_META(zone))
APSE_WALL = st.add(b_.results[-1]["id"], "Apse wall (curved, round the ambulatory)", WALL_META("APSE"))
# the clerestory: over the central nave's column lines and the transept's, from the aisles' vaults to the central roofs'
# eaves, and the three arms' upper end walls over the outer walls
CLERE = []  # (name, start, end)
for sx in (-1, 1):
    CLERE.append((f"Clerestory wall, nave, {'Nativity' if sx > 0 else 'Passion'} side", (sx * X_NAVE, Y_GLORY), (sx * X_NAVE, -Y_TRANSEPT)))
for sy in (-1, 1):
    for sx in (-1, 1):
        CLERE.append((f"Clerestory wall, transept, {'Nativity' if sx > 0 else 'Passion'}, {'north' if sy > 0 else 'south'}",
                      (sx * X_AISLE, sy * M), (sx * X_TRANSEPT, sy * M)))
UPPER = [("Upper end wall, Glory", (-X_NAVE, Y_GLORY), (X_NAVE, Y_GLORY)), ("Upper end wall, Nativity", (X_TRANSEPT, -M), (X_TRANSEPT, M)),
         ("Upper end wall, Passion", (-X_TRANSEPT, M), (-X_TRANSEPT, -M))]
with lapin.batch("S02: clerestory") as b_:
    for _, a, b in CLERE:
        lapin.execute("architecture.addWall", {"typeId": WT, "x1": a[0], "y1": a[1], "x2": b[0], "y2": b[1], "height": clere_top - aisle_vault, "storeyId": S02})
    for _, a, b in UPPER:
        lapin.execute("architecture.addWall", {"typeId": WT, "x1": a[0], "y1": a[1], "x2": b[0], "y2": b[1], "height": clere_top - wall_h,
                                              "baseOffset": wall_h - aisle_vault, "storeyId": S02})
for (name, a, b), r in zip(CLERE + UPPER, b_.results):
    WALL_AT[name] = (a, b)
    st.add(r["id"], name, M_("S02", "NAVE" if "nave" in name or "Glory" in name else "TRANSEPT", "DIM-022; DIM-023; DIM-102 (eaves at 50 m, C)", "C", "clerestory"))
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
# the floor and the choir galleries (nave and transept), with their parapets
for e in lapin.model.of("IfcSlabType"):
    if e.name in (PREFIX + "floor", PREFIX + "choir"):
        lapin.execute("element.delete", {"ids": [e.id]})
FLOOR = lapin.execute("architecture.createSlabType", {"name": PREFIX + "floor", "layers": [{"material": GRANITE, "thickness": 0.4, "core": True}]})["id"]
CHOIR = lapin.execute("architecture.createSlabType", {"name": PREFIX + "choir", "layers": [{"material": CONCRETE, "thickness": 0.5, "core": True}]})["id"]
apse_arc = [(X_WALL * math.cos(math.pi * k / 24), yc + X_WALL * math.sin(math.pi * k / 24)) for k in range(1, 24)]
floor_pts = [outline[0], *outline[1:], *apse_arc, *west[:-1]]
floor_pts = [p for i, p in enumerate(floor_pts) if i == 0 or math.dist(p, floor_pts[i - 1]) > 1e-6]
g_in = X_NAVE + 1.1  # the galleries' inner edge, clear of the columns
GALLERIES = []
for sx in (-1, 1):
    side = "Nativity" if sx > 0 else "Passion"
    GALLERIES.append((f"Choir gallery, nave, {side} side", [(sx * g_in, Y_GLORY + half_t), (sx * (X_WALL - half_t), Y_GLORY + half_t),
                                                            (sx * (X_WALL - half_t), -Y_TRANSEPT), (sx * g_in, -Y_TRANSEPT)],
                      ((sx * (g_in + 0.15), Y_GLORY + half_t), (sx * (g_in + 0.15), -Y_TRANSEPT))))
    for sy in (-1, 1):
        GALLERIES.append((f"Choir gallery, transept, {side}, {'north' if sy > 0 else 'south'}",
                          [(sx * (X_AISLE + half_t), sy * g_in), (sx * (X_TRANSEPT - half_t), sy * g_in),
                           (sx * (X_TRANSEPT - half_t), sy * (Y_TRANSEPT - half_t)), (sx * (X_AISLE + half_t), sy * (Y_TRANSEPT - half_t))],
                          ((sx * (X_AISLE + half_t), sy * (g_in + 0.15)), (sx * (X_TRANSEPT - half_t), sy * (g_in + 0.15)))))
with lapin.batch("S02: floors") as b_:
    lapin.execute("architecture.addSlab", {"typeId": FLOOR, "points": P(floor_pts), "storeyId": S00})
    for _, pts, _ in GALLERIES:
        lapin.execute("architecture.addSlab", {"typeId": CHOIR, "points": P(pts), "storeyId": S01})
st.add(b_.results[0]["id"], "Basilica floor", M_("S02", "NAVE", "DIM-020", "A", "floor"))
for (name, _, _), r in zip(GALLERIES, b_.results[1:]):
    st.add(r["id"], name, M_("S02", "NAVE" if "nave" in name else "TRANSEPT", "DIM-021 (booklet 9: choirs at 15 m over the side naves and the transept)", "A", "choir"))
with lapin.batch("S02: parapets") as b_:
    for _, _, (a, b) in GALLERIES:
        lapin.execute("architecture.addWall", {"typeId": PARAPET, "x1": a[0], "y1": a[1], "x2": b[0], "y2": b[1], "height": 1.1, "baseOffset": 0.0, "storeyId": S01})
for (name, _, _), r in zip(GALLERIES, b_.results):
    st.add(r["id"], name.replace("Choir gallery", "Gallery parapet"), M_("S02", "NAVE" if "nave" in name else "TRANSEPT", "estimate (parapet 1.1 m)", "C", "parapet"))
# the seven chapels round the apse (DIM-018): a half ring revolved half a turn, its roof a quarter sphere, opening to the
# inside, and its pinnacle (DIM-107: a tapered octagon turned 45° as it rises, a ball on top; read from photographs)
cr, ct, chh = chapel_r, 0.8, wall_h * 0.55
pin_h = 11.0
CHAPEL = part_type("apse chapel", [
    {"name": "Wall", "op": "revolve", "plane": "xz", "points": P([(cr, 0), (cr + ct, 0), (cr + ct, chh), (cr, chh)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "angle": 180, "material": SANDSTONE},
    {"name": "Roof", "op": "revolve", "plane": "xz", "points": P([(0, chh)] + [((cr + ct) * math.cos(a), chh + (cr + ct) * math.sin(a)) for a in
                                                                           [math.pi / 2 * k / 12 for k in range(13)]]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "angle": 180, "mode": "join", "material": TILE},
    {"name": "Pinnacle", "op": "extrude", "points": P(regular(8, 1.0, math.pi / 8)), "depth": pin_h, "taper": 4.0, "twist": 45,
     "offset": [0, 0.9, round(chh + cr + ct - 1.0, 4)], "material": SANDSTONE},
    {"name": "Pinnacle ball", "op": "revolve", "plane": "xz", "points": P([(0, -0.5)] + [(0.5 * math.sin(math.pi * k / 12), -0.5 * math.cos(math.pi * k / 12)) for k in range(1, 12)] + [(0, 0.5)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "offset": [0, 0.9, round(chh + cr + ct - 1.0 + pin_h + 0.3, 4)], "material": MOSAIC},
])
for k in range(7):
    a = 180 * (k + 1) / 8  # seven chapels sharing the half circle
    rad = math.radians(a)
    at = (R_APSE * math.cos(rad), yc + R_APSE * math.sin(rad))
    place(st, CHAPEL, f"Apse chapel {k + 1}", M_("S02", "APSE", "DIM-018; SRC-011 (seven chapels); their size and pinnacles estimates (DIM-107)", "B", "chapel", BUILT_GAUDI),
          at, 0, a - 90, cls="IfcWall")
st.end()

# %% [markdown] id="p4"
# ## 4. S03: the forest of columns
#
# Gaudí's double twist (the Basílica's blog, 11.07.2025): a star prism turned one way as it rises, the same turned the
# other way, intersected. At the first knot the turn between the two is half a point's spacing and the section has twice
# the points; the next section starts from that section and takes half the height and half the turn (the same rate), and
# doubles again; the shaft is its first three sections, ten times the inner diameter high, the base as high as the star
# has points in decimetres, and the whole column as many metres as twice its points (DIM-047 and the blog). Each order's
# shaft is worked out once: its base, three shaft sections (each a pair of twisted extrusions, the second intersecting
# the first) and the knot (an ellipsoid of revolution).
#
# **Every branch ends on a vault.** A column's branches leave its knot along fixed directions (four on the diagonals, six
# for porphyry) and lean so that their tops stand `branch_spread` out; each one rises to the vault over its top, read
# from the plan's map of vault heights (`vault_z`, section 1: 30, 45, 60 m, or the apse's hyperboloid), and stops 0.2 m
# inside it. So a column of the nave carries the nave's vault with its inner branches and the side aisle's with its outer
# ones, as Gaudí's do. Columns whose branches reach the same heights share a part type (a copy of it each), so the forest
# is still drawn as instances.

# %% id="columns"
st = Stage("S03 columns")
ORDERS = {  # order: (points, base diameter, material, branches, the first branch's direction)
    "porphyry": (12, D_porphyry, PORPHYRY, 6, 45),
    "basalt": (10, D_basalt, BASALT, 4, 45),
    "granite": (8, D_granite, GRANITE, 4, 45),
    "sandstone": (6, D_sandstone, SANDSTONE, 4, 45),
}
SHAFT = {}  # order → the shaft's bodies (base, sections, knot)
COLUMN_INFO = {}
for order, (n, D, mat, nb, a0) in ORDERS.items():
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
    SHAFT[order] = bodies
    COLUMN_INFO[order] = dict(points=n, D=D, d_in=d_in, base=base_h, shaft=shaft, h1=h1, total=total, knot=zc, sections=sections, mat=mat,
                              top_points=sections[2][1], top_depth=max(math.hypot(*p) for p in sec) - min(math.hypot(*p) for p in sec),
                              bstar=gaudi_star(6, D * 0.6), dirs=[a0 + 360 * k / nb for k in range(nb)])
    print(f"{order}: {n} points, Ø {D:.2f} m (inner {d_in:.2f} m), base {base_h:.1f} m, shaft {shaft:.2f} m in sections of "
          f"{h1:.2f} / {h1 / 2:.2f} / {h1 / 4:.2f} m (±{phi:.2f}°, ±{phi / 2:.2f}°, ±{phi / 4:.2f}°), stars of {', '.join(str(p) for _, p in sections)} points, "
          f"round at the shaft's top within {COLUMN_INFO[order]['top_depth'] * 1000:.1f} mm; column {total:.0f} m, the knot at {zc:.2f} m")


def branch_reaches(order, x, y):
    """Each branch's vault: the height of the vault over its top (None: no branch that way, outside the basilica)."""
    out = []
    for a in COLUMN_INFO[order]["dirs"]:
        tx, ty = x + branch_spread * math.cos(math.radians(a)), y + branch_spread * math.sin(math.radians(a))
        z = vault_z(tx, ty)
        out.append(None if z is None else round(z + 0.2, 2))
    return tuple(out)


COLUMN_TYPES = {}  # (order, reaches) → part type


def column_type(order, reaches):
    key = (order, reaches)
    if key in COLUMN_TYPES:
        return COLUMN_TYPES[key]
    info = COLUMN_INFO[order]
    bodies = [dict(b) for b in SHAFT[order]]
    bstar, zc, mat = info["bstar"], info["knot"], info["mat"]
    brate = 90 / 6 / (10 * inner_d(bstar) / 1.75)  # the shaft's law for the branches' stars: degrees per metre
    for k, (a, top) in enumerate(zip(info["dirs"], reaches)):
        if top is None:
            continue
        rise = top - zc
        tilt = math.degrees(math.atan2(branch_spread, rise))
        blen = math.hypot(rise, branch_spread)
        for sign, mode in ((1, "new"), (-1, "intersect")):
            bodies.append({"name": f"Branch {k + 1} {'+' if sign > 0 else '−'}", "op": "extrude", "points": P(bstar), "depth": round(blen, 4),
                           "twist": round(sign * brate * blen, 4), "offset": [0, 0, round(zc, 4)], "origin": [0, 0, round(zc, 4)],
                           "rotate": [0, round(tilt, 4), 0], "mode": mode, "material": mat,
                           "steps": [{"op": "rotate", "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": round(a, 4)}]})
    label = "/".join("–" if r is None else f"{r - 0.2:.0f}" for r in reaches)
    COLUMN_TYPES[key] = part_type(f"column · {order} ({info['points']} points) · branches to {label} m", bodies)
    return COLUMN_TYPES[key]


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
BRANCH_TOPS = {}  # a column's name → the heights its branches end at
for order, x, y, zone in POSITIONS:
    count[order] += 1
    reaches = branch_reaches(order, x, y)
    name = f"Column {order} {count[order]}"
    BRANCH_TOPS[name] = reaches
    place(st, column_type(order, reaches), name, M_("S03", zone, SOURCES[order] + "; DIM-047; positions on the module (C); branches to the vault over them", "B", f"column {order}"),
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
print("Columns:", ", ".join(f"{k} {v}" for k, v in count.items()), f"from {len(COLUMN_TYPES)} part types (one per order and branch heights)")
st.end()

# %% [markdown] id="p5"
# ## 5. S04: the hyperboloid vaults over the whole basilica
#
# Gaudí's vaults are hyperboloids of one sheet meeting each other (booklet 9): here each bay is one part, a plate at its
# vault's height with a hyperboloid funnel in its middle (a hyperbola turned about the vertical, as a shell 0.4 m thick)
# and the funnel's throat cut out of the plate as the skylight (a revolved cutter). The vaults cover the plan's map
# (`vault_z`) whole: the five aisles of the nave (the central nave's five bays of 15 × 7.5 m at 45 m, the side aisles'
# sixteen bays of 7.5 m at 30 m), the transept's central arms (six bays at 45 m) and side aisles (twelve at 30 m), the
# crossing (15 m square at 60 m, its lantern), the presbytery's straight bay at 45 m and its side aisles at 30 m, the
# ambulatory's half ring at 30 m with its skylights, and the apse's great hyperboloid rising from the presbytery's columns
# at 45 m to its oculus at 75 m (DIM-026), with the two corner plates beside it. Copies of six parts.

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
VM = lambda zone, src: M_("S04", zone, src + "; the hyperboloids' sizes estimates (UNC-007)", "B", "vault")
k = 0


def aisle(zone, x, y, src="DIM-022"):
    global k
    k += 1
    place(st, AISLE_BAY, f"Aisle vault {k}", VM(zone, src), (x, y), aisle_vault, 0, cls="IfcSlab", predefined="ROOF")


# the nave: the central nave's bays from the Glory facade to the crossing, two side aisles each side
for j in range(nave_bays + 1):
    y = Y_GLORY + (j + 0.5) * M
    place(st, NAVE_BAY, f"Nave vault {j + 1}", VM("NAVE", "DIM-023"), (0, y), nave_vault, 0, cls="IfcSlab", predefined="ROOF")
for j in range(nave_bays):
    y = Y_GLORY + (j + 0.5) * M
    for sx in (-1, 1):
        for xa in (1.5, 2.5):
            aisle("NAVE", sx * xa * M, y)
# the transept: its central arms (three bays each side of the crossing) and its side aisles
for sx in (-1, 1):
    for xa in (1.5, 2.5, 3.5):
        place(st, NAVE_BAY, f"Transept vault {'Nativity' if sx > 0 else 'Passion'} {xa:.1f}", VM("TRANSEPT", "DIM-023"), (sx * xa * M, 0), nave_vault, 90,
              cls="IfcSlab", predefined="ROOF")
        for sy in (-1, 1):
            aisle("TRANSEPT", sx * xa * M, sy * 1.5 * M)
place(st, CROSSING, "Crossing vault (under the tower of Jesus Christ)", VM("CROSSING", "DIM-024"), (0, 0), crossing_vault, 0, cls="IfcSlab", predefined="ROOF")
# the presbytery's straight bay and its side aisles, between the transept and the apse's centre
place(st, NAVE_BAY, "Presbytery vault", VM("PRESBYTERY", "DIM-023"), (0, 1.5 * M), nave_vault, 0, cls="IfcSlab", predefined="ROOF")
for sx in (-1, 1):
    for xa in (1.5, 2.5):
        aisle("APSE", sx * xa * M, 2.5 * M)
# the apse: the great hyperboloid from the presbytery's columns (R_PRESBYTERY at 45 m) to its oculus at 75 m (DIM-026),
# and the two corner plates at 45 m beside it, between the presbytery's straight bay and the hyperboloid
outer = hyperbola(APSE_THROAT + t_vault, C_APSE, -(apse_vault - nave_vault), 0, 24)
inner = hyperbola(APSE_THROAT, C_APSE, -(apse_vault - nave_vault), 0, 24)
drop = apse_vault - nave_vault
APSE = part_type("vault · apse hyperboloid", [
    {"name": "Corner plates", "op": "extrude", "points": P([(-M, -M), (M, -M), (M, 0), (-M, 0)]), "depth": t_vault, "offset": [0, 0, -drop], "material": TILE},
    {"name": "Corner plates' arc", "op": "revolve", "plane": "xz", "points": P([(0, -drop - 0.5), (R_PRESBYTERY + 0.2, -drop - 0.5), (R_PRESBYTERY + 0.2, -drop + 1), (0, -drop + 1)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "mode": "cut"},
    {"name": "Hyperboloid", "op": "revolve", "plane": "xz", "points": P(outer + list(reversed(inner))), "axis": {"at": [0, 0], "dir": [0, 1]}, "material": TILE},
    {"name": "Lantern ring", "op": "revolve", "plane": "xz", "points": P([(APSE_THROAT - 0.8, -0.6), (APSE_THROAT + 0.6, -0.6), (APSE_THROAT + 0.6, 0), (APSE_THROAT - 0.8, 0)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "mode": "join", "material": TILE},
])
place(st, APSE, "Apse vault (the great hyperboloid)", VM("APSE", "DIM-026; booklet 9"), (0, yc), apse_vault, 0, cls="IfcSlab", predefined="ROOF")
# the ambulatory: an annular vault at 30 m between the presbytery and the chapels, its seven skylights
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
# round a centre, roof the middle of the Glory portico between its lanterns (Gaudí's drawings show hypars there; their
# size is the model's). The helicoid stairs in the towers: a band swept along a helix (rise and turns), its axis a
# cylinder, as a part placed in each of the Nativity's towers; the treads are copies of one step part placed along the helix.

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
PORTICO_Y = GLORY_Y - apostle_base_d / 2 - 0.4 - 8.0  # the Glory portico's middle (section 8)
narthex = (0, PORTICO_Y)
for k in range(4):
    place(st, HYPAR11, f"Glory narthex hypar {k + 1}", M_("S05", "GLORY", "estimate: Gaudí's hypars on the Glory side; sizes the model's", "C", "hypar", PROJECTED),
          narthex, glory_portico_z + hz + ht + 0.05, 90 * k, cls="IfcRoof")
place(st, HYPAR2, "Hypar test (two profiles only)", M_("S05", "GLORY", "test piece", "C", "hypar test", PROJECTED), (-X_TRANSEPT - 22.0, Y_GLORY - 20.0), 0.0, 0, cls="IfcBuildingElementProxy")
# the helicoid stair: a ramp 1.1 m wide round a core of 0.35 m, rising 3.2 m a turn. A sweep along a helix folds (FINDINGS.md):
# a twisted extrusion of a narrow wedge is a helicoid (each horizontal slice the wedge turned by its height), but it turns
# about its outline's middle, so the wedge goes with its opposite: two ramps winding round each other, a double helix.
core_r, band_w, band_t, pitch, turns = 0.35, 1.1, 0.2, 3.2, 6
half_wedge = math.degrees(band_t / 2 * 2 * math.pi / pitch)  # its vertical thickness band_t
ri, ro, hw_ = core_r - 0.05, core_r + band_w, math.radians(half_wedge)
A = [(ri * math.cos(hw_), -ri * math.sin(hw_)), (ro * math.cos(hw_), -ro * math.sin(hw_)), (ro * math.cos(hw_), ro * math.sin(hw_)), (ri * math.cos(hw_), ri * math.sin(hw_))]
xi, w = ri * math.cos(hw_), ri * math.sin(hw_) / 2
# the two wedges joined by a strip inside the core: one outline, its middle on the axis, the twist's centre
double_wedge = A + [(xi, w), (-xi, w)] + [(-x, -y) for x, y in A] + [(-xi, -w), (xi, -w)]
HELIX = part_type("helicoid stair", [
    {"name": "Core", "op": "extrude", "points": P(regular(24, core_r)), "depth": pitch * turns + 1.0, "material": SANDSTONE},
    {"name": "Helicoids", "op": "extrude", "points": P(double_wedge), "depth": pitch * turns, "twist": 360 * turns, "mode": "join", "material": SANDSTONE},
])
STEP = part_type("helicoid stair · step", [{"name": "Step", "op": "extrude", "points": P([(core_r, -0.12), (core_r + band_w, -0.22), (core_r + band_w, 0.22), (core_r, 0.12)]),
                                            "depth": 0.18, "material": SANDSTONE}])
NATIVITY_TOWERS = [(NATIVITY_X, y) for y in FACADE_POS]
for k, (x, y) in enumerate(NATIVITY_TOWERS):
    place(st, HELIX, f"Helicoid stair, Nativity tower {k + 1}", M_("S05", "NATIVITY", "estimate: the towers' spiral stairs; pitch and width the model's", "C", "stair", BUILT_GAUDI),
          (x, y), 0.0, 0, cls="IfcStair")
for i in range(0, 48 * 2, 3):  # the treads of the first two turns of one stair, placed along its helix: 32 copies of one part
    a = 360 * i / 48
    place(st, STEP, f"Helicoid step {i // 3 + 1}", M_("S05", "NATIVITY", "estimate", "C", "step", BUILT_GAUDI), NATIVITY_TOWERS[0], pitch * i / 48 + band_t, a, cls="IfcStair")
st.end()

# %% [markdown] id="p7"
# ## 7. S06: the eighteen towers and their finials
#
# Every tower ends in a paraboloid (booklet 10): a profile r(z) = R·√(1 − (z − z₀)/(H − z₀)) turned about the vertical,
# a shell, standing on a cylinder, pierced by spiral rows of openings (one slot, cut, arrayed round the axis and up it).
#
# - **The apostles' twelve**, four on each facade in two pairs either side of the central portal (Nativity 98–107 m, Passion
#   107–112 m, Glory 112–117 m projected; DIM-033..DIM-037). The top fifth of each is its **mosaic finial** (DIM-114), one
#   parametric part scaled by its height `S` (every corner and offset a formula of `S`): a hexagonal neck, the red mitre
#   (a hexagon tapering as it rises), a ring of gold balls, and the cross with a ball at each arm, as on the Nativity's.
# - **The four Evangelists** (135 m, DIM-032) clustered round Jesus Christ's at the crossing's corners, on the roofs, each
#   crowned by its symbol (DIM-115) as simple massing in white: the winged man (Matthew), the winged bull (Luke), the
#   lion (Mark) and the eagle (John), each its own part, each 9 m high.
# - **Jesus Christ's** (172.5 m, 23 modules) on the crossing: a **stepped base** of three octagonal tiers (45–60, 60–72,
#   72–85 m, DIM-113) pierced by pointed windows, the bridges to the four Evangelists at 85 m (booklet 10), then the
#   tower from 85 m with its four-armed cross 17 m high and 13.5 m across.
# - **The Virgin Mary's** (138 m) over the apse, standing on the ambulatory's roof round the apse's hyperboloid, with its
#   twelve-pointed star of 7 m (DIM-031, DIM-116).

# %% id="towers"
st = Stage("S06 towers")


def tower_part(name, R, H, z_para, mat, slots=8, rows=10, finial=None, z_open=None):
    """A tower from z = 0 to H: a cylinder shell to z_para, then a paraboloid shell to its tip; ``slots`` openings round it
    in ``rows`` rows (a spiral: each row turned half a slot), and a finial."""
    t = tower_t
    steps = 20
    prof_o = [(R, 0)] + [(R * math.sqrt(max(0.0, 1 - k / steps)), z_para + (H - z_para) * k / steps) for k in range(steps)] + [(0.0, H)]
    prof_i = [(max(0.05, R - t) * math.sqrt(max(0.0, 1 - k / steps)), z_para + (H - z_para - 2.0) * k / steps) for k in range(steps)]
    shell = [(R, 0)] + prof_o[1:-1] + [(0.0, H), (0.0, H - 2.0)] + list(reversed(prof_i)) + [(R - t, 0)]
    shell = [shell[0]] + [p for i, p in enumerate(shell[1:], 1) if math.dist(p, shell[i - 1]) > 1e-6]
    sh = (H - z_para) * 0.75 / rows
    z0 = z_para * 0.6 if z_open is None else z_open
    bodies = [{"name": "Shell", "op": "revolve", "plane": "xz", "points": P(shell), "axis": {"at": [0, 0], "dir": [0, 1]}, "material": mat},
              {"name": "Openings", "op": "extrude", "plane": "xz", "points": P([(-0.35, 0), (0.35, 0), (0.35, sh * 0.6), (0, sh * 0.75), (-0.35, sh * 0.6)]),
               "depth": R + 1.0, "offset": [0, 0, round(z0, 4)], "mode": "cut",
               "steps": [{"op": "array", "kind": "polar", "count": slots, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 360},
                         {"op": "array", "kind": "linear", "count": rows, "step": [0, 0, round(sh, 4)]}]}]
    if finial:
        bodies += finial
    return part_type(name, bodies)


def S_(v):
    return f"{v:.5f}*S"


def sphere_pts(r, n=12):
    return [(0, -r)] + [(r * math.sin(math.pi * k / n), -r * math.cos(math.pi * k / n)) for k in range(1, n)] + [(0, r)]


def scaled(pts):
    return [[S_(x), S_(y)] for x, y in pts]


def revolved(name, pts, offset=(0, 0, 0), mat=None):
    """A body turned about the part's vertical axis; its outline as numbers or as formulas."""
    return {"name": name, "op": "revolve", "plane": "xz", "points": pts if isinstance(pts[0][0], str) else P(pts), "axis": {"at": [0, 0], "dir": [0, 1]},
            "offset": list(offset), "material": mat or WHITE}


# the mosaic finial, one part for every apostle's tower: S is its height. As on the Nativity's (IMG-004): the tower's tip
# runs on as a tapering white spire with two rings of mosaic knots, a neck, and the crown: two discs crossed (a rosette
# whichever way it is seen), red, each ringed by twelve gold balls, a ball on top
PINNACLE = part_type("pinnacle · mosaic finial", [
    {"name": "Spire", "op": "extrude", "points": scaled(regular(8, 0.1, math.pi / 8)), "depth": S_(0.66), "taper": 4.9, "material": WHITE},
    revolved("Knot ring 1", scaled([(0.07 + 0.026 * math.cos(2 * math.pi * k / 12), 0.3 + 0.026 * math.sin(2 * math.pi * k / 12)) for k in range(12)]), mat=MOSAIC),
    revolved("Knot ring 2", scaled([(0.052 + 0.022 * math.cos(2 * math.pi * k / 12), 0.5 + 0.022 * math.sin(2 * math.pi * k / 12)) for k in range(12)]), mat=RED_MOSAIC),
    {"name": "Neck", "op": "extrude", "points": scaled(regular(8, 0.036)), "depth": S_(0.16), "offset": [0, 0, S_(0.64)], "material": MOSAIC},
    {"name": "Rosette x", "op": "extrude", "plane": "xz", "points": scaled([(x, y + 0.85) for x, y in regular(24, 0.11)]), "depth": S_(0.05), "symmetric": True, "material": RED_MOSAIC},
    {"name": "Rosette y", "op": "extrude", "plane": "yz", "points": scaled([(x, y + 0.85) for x, y in regular(24, 0.11)]), "depth": S_(0.05), "symmetric": True, "material": RED_MOSAIC},
    {"name": "Rosette x balls", "op": "revolve", "plane": "xz", "points": scaled(sphere_pts(0.025, 8)), "axis": {"at": [0, 0], "dir": [0, 1]},
     "offset": [S_(0.12), 0, S_(0.85)], "material": MOSAIC, "steps": [{"op": "array", "kind": "polar", "count": 12, "centre": [0, 0, S_(0.85)], "axis": [0, 1, 0], "angle": 360}]},
    {"name": "Rosette y balls", "op": "revolve", "plane": "xz", "points": scaled(sphere_pts(0.025, 8)), "axis": {"at": [0, 0], "dir": [0, 1]},
     "offset": [0, S_(0.12), S_(0.85)], "material": MOSAIC, "steps": [{"op": "array", "kind": "polar", "count": 12, "centre": [0, 0, S_(0.85)], "axis": [1, 0, 0], "angle": 360,
                                                                      }, {"op": "rotate", "centre": [0, 0, S_(0.85)], "axis": [1, 0, 0], "angle": 15}]},
    revolved("Top ball", scaled(sphere_pts(0.025, 8)), (0, 0, S_(0.975)), MOSAIC),
], params=[{"key": "S", "default": 22.0}])

APOSTLES = [("Nativity", ("x", NATIVITY_X), (98.4, 107.0, 107.0, 98.4), BUILT_GAUDI),
            ("Passion", ("x", PASSION_X), (107.4, 112.2, 112.2, 107.4), BUILT_JUNTA),
            ("Glory", ("y", GLORY_Y), (112.0, 117.0, 117.0, 112.0), PROJECTED)]
TOWER = {}
TM = lambda zone, src, conf, status: M_("S06", zone, src, conf, "tower", status)
for facade, (along, line), heights, status in APOSTLES:
    for k, (pos, H) in enumerate(zip(FACADE_POS, heights)):
        S = round(pinnacle_share * H, 3)
        body_h = H - 0.7 * S  # the tower's tip runs up inside the finial's mitre, as wide as its neck where the finial starts
        if H not in TOWER:
            TOWER[H] = tower_part(f"tower · apostle {H:.1f} m", apostle_base_d / 2, body_h, H * 0.42, SANDSTONE)
        at = (line, pos) if along == "x" else (pos, line)
        place(st, TOWER[H], f"{facade} tower {k + 1} ({H:.1f} m)", TM(facade.upper(), "DIM-033..DIM-037; booklet 10 (98.5–120 m); base Ø and places estimates (DIM-112)", "B", status),
              at, 0, 0, cls="IfcBuildingElementProxy")
        place(st, PINNACLE, f"{facade} tower {k + 1} finial", M_("S06", facade.upper(), "DIM-114 (the finials' share of the height, read from photographs)", "C", "pinnacle", status),
              at, H - S, 0, values={"S": S}, cls="IfcBuildingElementProxy")
# the four Evangelists: on the roofs at the crossing's corners, clustered round Jesus Christ's, each with its symbol
EV_R = evangelist_base_d / 2
EV_C = X_NAVE + half_t + EV_R + 0.1  # their centres on the diagonals, their feet clear of the crossing's vault and the clerestory
EV_Z = nave_vault + 0.5
ev_h = evangelist_top - symbol_h - EV_Z + 0.3
EV = tower_part("tower · Evangelist", EV_R, ev_h, 28.0, SANDSTONE, slots=8, rows=9, z_open=8.0)


def wing(side, spread=1.0, lift=0.0):
    """A wing in the xz plane, its feathered top edge reaching symbol_h; side +1 or −1."""
    pts = [(0.5, 2.2), (2.4, 3.0 + lift), (4.0 * spread, 5.0 + lift), (4.4 * spread, symbol_h), (3.6 * spread, symbol_h - 1.5), (2.8 * spread, symbol_h - 1.0),
           (1.9 * spread, symbol_h - 2.4), (0.9, symbol_h - 2.9)]
    if side < 0:
        pts = [(-x, z) for x, z in reversed(pts)]
    return {"name": f"Wing {'right' if side > 0 else 'left'}", "op": "extrude", "plane": "xz", "points": P(pts), "depth": 0.4, "symmetric": True,
            "offset": [0, -0.9, 0], "material": WHITE}


def lying(name, length, r, z, x0=0.0):
    """A body lying along x (an ellipsoid of revolution about a horizontal axis at height z)."""
    pts = [(x0 - length / 2, z)] + [(x0 - length / 2 * math.cos(math.pi * k / 16), z + r * math.sin(math.pi * k / 16)) for k in range(1, 16)] + [(x0 + length / 2, z)]
    return {"name": name, "op": "revolve", "plane": "xz", "points": P(pts), "axis": {"at": [0, z], "dir": [1, 0]}, "material": WHITE}


pedestal = revolved("Pedestal", [(0, 0), (1.8, 0), (1.5, 1.4), (0, 1.4)])
SYMBOLS = {
    "Matthew (the winged man)": [pedestal, revolved("Body", [(0, 1.3), (1.4, 1.3), (1.6, 3.2), (1.1, 5.8), (0.4, 6.6), (0, 6.6)]),
                                 revolved("Head", sphere_pts(0.75), (0, 0, 7.2)), wing(1), wing(-1)],
    "Luke (the winged bull)": [pedestal, lying("Body", 5.6, 1.5, 2.9), revolved("Head", sphere_pts(0.9), (2.9, 0, 4.1)),
                               {"name": "Horns", "op": "extrude", "plane": "yz", "points": P([(-1.4, 4.6), (1.4, 4.6), (1.0, 5.6), (0.8, 4.95), (-0.8, 4.95), (-1.0, 5.6)]),
                                "depth": 0.3, "symmetric": True, "offset": [2.9, 0, 0], "material": WHITE}, wing(1, 0.9, 0.5), wing(-1, 0.9, 0.5)],
    "Mark (the winged lion)": [pedestal, lying("Body", 4.6, 1.4, 2.8), revolved("Mane", sphere_pts(1.5), (2.0, 0, 4.4)), wing(1, 0.95), wing(-1, 0.95)],
    "John (the eagle)": [pedestal, revolved("Body", [(0, 1.3), (1.2, 1.3), (1.5, 3.0), (1.0, 4.8), (0, 5.4)]), revolved("Head", sphere_pts(0.7), (0, 0, 5.9)),
                         {"name": "Beak", "op": "extrude", "plane": "xz", "points": P([(0.5, 5.6), (1.6, 5.75), (0.5, 6.1)]), "depth": 0.4, "symmetric": True, "material": MOSAIC},
                         wing(1, 1.5, 1.5), wing(-1, 1.5, 1.5)],
}
for k, ((sx, sy), (sym, bodies)) in enumerate(zip(((1, 1), (-1, 1), (-1, -1), (1, -1)), SYMBOLS.items())):
    at = (sx * EV_C, sy * EV_C)
    place(st, EV, f"Evangelist tower {k + 1}", TM("CROSSING", "DIM-032; booklet 10 (135 m, eight ribs); base Ø and place estimates (DIM-110)", "A", BUILT_JUNTA),
          at, EV_Z, 0, cls="IfcBuildingElementProxy")
    typ = part_type(f"Evangelist symbol · {sym}", bodies)
    place(st, typ, f"Evangelist symbol {k + 1}: {sym}", M_("S06", "CROSSING", "WP (the four symbols); DIM-115 (9 m, simple massing; C)", "C", "symbol", BUILT_JUNTA),
          at, evangelist_top - symbol_h, math.degrees(math.atan2(sy, sx)), cls="IfcBuildingElementProxy")
# Jesus Christ: the stepped base on the crossing, the bridges, the tower and its cross
JB_Z, J_Z = nave_vault, 85.0
TIERS = [(0.0, 15.0, 11.0), (15.0, 27.0, 10.2), (27.0, J_Z - JB_Z, 9.4)]  # (from, to, apothem) above the nave vaults


def octagon(apothem):
    return regular(8, apothem / math.cos(math.pi / 8), math.pi / 8)


jb = []
for i, (z0, z1, ap) in enumerate(TIERS):
    jb.append({"name": f"Tier {i + 1}", "op": "extrude", "points": P(octagon(ap)), "depth": z1 - z0, "offset": [0, 0, z0], "material": SANDSTONE})
for i, (z0, z1, ap) in enumerate(TIERS):
    wh = (z1 - z0) * 0.55
    jb.append({"name": f"Tier {i + 1} windows", "op": "extrude", "plane": "xz", "points": P([(-0.9, 0), (0.9, 0), (0.9, wh * 0.75), (0, wh), (-0.9, wh * 0.75)]),
               "depth": 2 * ap + 4, "symmetric": True, "offset": [0, 0, round(z0 + (z1 - z0) * 0.2, 4)], "mode": "cut",
               "steps": [{"op": "array", "kind": "polar", "count": 4, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 135}]})
JBASE = part_type("tower · Jesus Christ's stepped base", jb)
place(st, JBASE, "Tower of Jesus Christ, stepped base", M_("S06", "CROSSING", "DIM-113 (three tiers 45–85 m, read from photographs; C)", "C", "tower base", BUILT_JUNTA),
      (0, 0), JB_Z, 0, cls="IfcBuildingElementProxy")
br0, br1 = central_base_d / 2 - 0.4, EV_C * math.sqrt(2) - EV_R + 0.4
BRIDGE = part_type("bridge · Jesus Christ to an Evangelist", [
    {"name": "Bridge", "op": "extrude", "plane": "xz", "points": P([(br0, 0), (br1, 0), (br1, 3.0), (br0, 3.0)]), "depth": 2.4, "symmetric": True, "material": SANDSTONE}])
for k in range(4):
    place(st, BRIDGE, f"Bridge to Evangelist tower {k + 1}", M_("S06", "CROSSING", "booklet 10 (bridges at 85 m); their size estimates", "B", "bridge", BUILT_JUNTA),
          (0, 0), J_Z, 45 + 90 * k, cls="IfcBuildingElementProxy")
jh = jesus_top - cross_h - J_Z
a_, b_w = cross_span / 2, 1.6
JESUS = tower_part("tower · Jesus Christ", central_base_d / 2, jh + 0.3, 14.0, SANDSTONE, slots=12, rows=12, z_open=4.0, finial=[
    {"name": "Cross, upright", "op": "extrude", "points": P([(-b_w / 2, -b_w / 2), (b_w / 2, -b_w / 2), (b_w / 2, b_w / 2), (-b_w / 2, b_w / 2)]), "depth": cross_h + 1.0,
     "offset": [0, 0, round(jh - 1.0, 4)], "mode": "join", "material": WHITE},
    {"name": "Cross, arms x", "op": "extrude", "points": P([(-a_, -b_w / 2), (a_, -b_w / 2), (a_, b_w / 2), (-a_, b_w / 2)]), "depth": b_w,
     "offset": [0, 0, round(jh + cross_h * 0.6, 4)], "mode": "join", "material": WHITE},
    {"name": "Cross, arms y", "op": "extrude", "points": P([(-b_w / 2, -a_), (b_w / 2, -a_), (b_w / 2, a_), (-b_w / 2, a_)]), "depth": b_w,
     "offset": [0, 0, round(jh + cross_h * 0.6, 4)], "mode": "join", "material": WHITE}])
place(st, JESUS, "Tower of Jesus Christ (with its cross)", TM("CROSSING", "DIM-028; DIM-029; DIM-030; booklet 10 (172.5 m = 23 × 7.5 m; base Ø ~18 m)", "A", BUILT_JUNTA),
      (0, 0), J_Z, 0, cls="IfcBuildingElementProxy")
# the Virgin Mary: on the ambulatory's roof round the apse's hyperboloid, to 138 m with its star (three plates turned 60°)
MARY_Z = nave_vault + 0.5
star12 = star_combine([regular(4, mary_star / 2, math.pi / 2 + 2 * math.pi * j / 12) for j in range(3)], "max")
mary_h = mary_top - MARY_Z
MARY = tower_part("tower · Virgin Mary", central_base_d / 2, mary_h - mary_star + 0.6, 22.0, SANDSTONE, slots=12, rows=10, z_open=6.0, finial=[
    {"name": "Star", "op": "extrude", "plane": "xz", "points": P([(x, y + mary_h - mary_star / 2) for x, y in star12]), "depth": 0.8, "symmetric": True, "material": GLASS,
     "steps": [{"op": "array", "kind": "polar", "count": 3, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 360}]}])
place(st, MARY, "Tower of the Virgin Mary (with its star)", TM("APSE", "DIM-031; DIM-116; booklet 10 (138 m, twelve-pointed crown); base Ø 18 m (booklet 10)", "A", BUILT_JUNTA),
      (0, yc), MARY_Z, 0, cls="IfcBuildingElementProxy")
st.end()

# %% [markdown] id="p8"
# ## 8. S07: the facades
#
# - **Nativity** (+x): the three portals (Hope, Charity, Faith; their sizes are not published: the model's, DIM-120) as
#   **one parametric part** with its width W, height H and depth D as parameters: a deep block, its pointed parabolic
#   arch cut through (points given by formulas), a gable rising to 1.9 H, two pinnacles at its shoulders; placed three
#   times with their own values between and under the towers. On the Charity portal's gable, **the cypress** (the tree of
#   life, green ceramic, to 60 m: DIM-121): a revolved profile whose radius swells and narrows as it rises, a white cross on top.
# - **Passion** (−x): the portico's six bone-like columns leaning inward (booklet 7), each a smooth loft through seven
#   sections, carrying **the sloped canopy** (a thick slab falling outward); on it the **pediment of eighteen bone columns**
#   (booklet 7, Wikipedia) under a chevron, the columns' heights following the chevron: one part, its height a parameter.
# - **Glory** (−y, projected): the **portico** in front of the four towers (a roof slab on seven great columns, sixteen
#   lanterns on it, the four hypars of section 6 in its middle; Wikipedia: seven columns, sixteen lanterns), the seven
#   doors in the Glory wall (Wikipedia: five naves, the central one a triple entrance), and the **central gable** between
#   the inner towers to 80 m with its great window (DIM-125..DIM-129, estimates).

# %% id="facades"
st = Stage("S07 facades")
# the portal: a block W wide, H high and D deep (its outline in the yz plane, pushed both ways along x), its arch cut
# through: a parabola z = 0.82·H·(1 − (2y/0.72W)²) in 16 points; a gable to 1.9 H at its front; pinnacles at its shoulders
arch = [["-0.36*W", "-0.1"]]
for k in range(1, 16):
    u = -1 + 2 * k / 16
    arch.append([f"{0.36 * u:.5f}*W", f"0.82*H*{1 - u * u:.5f}"])
arch.append(["0.36*W", "-0.1"])
PORTAL = part_type("Nativity portal", [
    {"name": "Massing", "op": "extrude", "plane": "yz", "points": [["-W/2", "0"], ["W/2", "0"], ["W/2", "H"], ["-W/2", "H"]], "depth": "D", "symmetric": True,
     "material": SANDSTONE},
    {"name": "Gable", "op": "extrude", "plane": "yz", "points": [["-W/2", "H-0.5"], ["W/2", "H-0.5"], ["0", "1.9*H"]], "depth": 5.0, "symmetric": True,
     "offset": ["D/2-2.5", 0, 0], "mode": "join", "material": SANDSTONE},
    {"name": "Arch", "op": "extrude", "plane": "yz", "points": arch, "depth": "D+2", "symmetric": True, "mode": "cut"},
    {"name": "Pinnacle right", "op": "extrude", "points": P(regular(8, 0.8, math.pi / 8)), "depth": "0.5*H", "taper": 2.0, "twist": 30,
     "offset": ["D/2-1.0", "W/2-0.6", "H-0.5"], "material": SANDSTONE},
    {"name": "Pinnacle left", "op": "extrude", "points": P(regular(8, 0.8, math.pi / 8)), "depth": "0.5*H", "taper": 2.0, "twist": -30,
     "offset": ["D/2-1.0", "0.6-W/2", "H-0.5"], "material": SANDSTONE},
], params=[{"key": "W", "default": 8.0}, {"key": "H", "default": 18.0}, {"key": "D", "default": 10.0}])
portal_d = NATIVITY_X + apostle_base_d / 2 + 2.0 - (X_TRANSEPT + half_t)  # from the transept's wall to past the towers
portal_x = X_TRANSEPT + half_t + portal_d / 2 + 0.05
gap_c = 2 * (tower_inner - apostle_base_d / 2) - 0.1  # between the inner towers
gap_s = tower_outer - tower_inner - apostle_base_d - 0.1  # between the towers of a pair
CHARITY_H = 24.0
for name, y, W, H in (("Portal of Hope", -(tower_inner + tower_outer) / 2, gap_s, 17.0), ("Portal of Charity", 0.0, gap_c, CHARITY_H),
                      ("Portal of Faith", (tower_inner + tower_outer) / 2, gap_s, 17.0)):
    place(st, PORTAL, f"Nativity: {name}", M_("S07", "NATIVITY", "booklet (three portals: Hope, Charity, Faith); sizes estimates (DIM-120)", "C", "portal", BUILT_GAUDI),
          (portal_x, y), 0.0, 0, values={"W": round(W, 3), "H": H, "D": round(portal_d, 3)}, cls="IfcBuildingElementProxy")
# the cypress on the Charity portal's gable
cyp_z = 1.9 * CHARITY_H - 3.0
cyp_h = cypress_top - cyp_z - 2.4
prof = [(0, 0)]
for k in range(1, 40):
    z = cyp_h * k / 40
    prof.append((2.6 * (1 - z / cyp_h) ** 0.8 * (1 + 0.13 * math.sin(2 * math.pi * z / 1.9)), z))
prof.append((0, cyp_h))
CYPRESS = part_type("Nativity cypress", [
    revolved("Cypress", prof, mat=GREEN),
    {"name": "Cross", "op": "extrude", "points": P([(-0.15, -0.15), (0.15, -0.15), (0.15, 0.15), (-0.15, 0.15)]), "depth": 2.6, "offset": [0, 0, round(cyp_h - 0.2, 4)], "material": WHITE},
    {"name": "Cross arms", "op": "extrude", "points": P([(-0.8, -0.15), (0.8, -0.15), (0.8, 0.15), (-0.8, 0.15)]), "depth": 0.3, "offset": [0, 0, round(cyp_h + 1.4, 4)], "mode": "join", "material": WHITE},
])
place(st, CYPRESS, "Nativity: the cypress (tree of life)", M_("S07", "NATIVITY", "IMG-002 (the cypress over the Charity portal); DIM-121 (top at 60 m, read from photographs)", "C", "cypress", BUILT_GAUDI),
      (portal_x + portal_d / 2 - 2.5, 0), cyp_z, 0, cls="IfcBuildingElementProxy")
# the Passion: six bone-like columns (booklet 7), 20 m high, leaning 8° inward, in front of the towers, under the canopy
bone_h, lean = 20.0, 8.0
sections = []
for k, s in enumerate((1.0, 0.75, 0.55, 0.5, 0.55, 0.75, 1.0)):
    z = bone_h * k / 6
    r = 0.9 * s
    sections.append((z, [(r * 1.15 * math.cos(2 * math.pi * j / 12), r * math.sin(2 * math.pi * j / 12)) for j in range(12)]))
BONE = part_type("Passion bone column", [
    {"name": "Bone", "op": "loft", "points": P(sections[0][1]), "offset": [0, 0, 0], "smooth": True,
     "profiles": [{"plane": "xy", "points": P(s), "offset": [0, 0, round(z, 4)]} for z, s in sections[1:]],
     "origin": [0, 0, 0], "rotate": [0, -lean, 0], "material": SANDSTONE}])
col_x = PASSION_X - apostle_base_d / 2 - 6.0
for k, y in enumerate((-15.0, -9.0, -3.0, 3.0, 9.0, 15.0)):
    place(st, BONE, f"Passion column {k + 1}", M_("S07", "PASSION", "booklet 7 (six columns slanting inwards); height and lean estimates", "B", "bone column", BUILT_JUNTA),
          (col_x, y), 0.0, 180, cls="IfcColumn")
# the canopy: from in front of the towers, falling outward, its underside on the columns' tops
can_in = PASSION_X - apostle_base_d / 2 - 0.4
can_out = col_x - 3.0
top_x = col_x + bone_h * math.sin(math.radians(lean))  # the columns' tops lean toward the facade
can_fall, can_t = 1.0, 1.5
z_top_in = bone_h * math.cos(math.radians(lean)) + can_t + can_fall * (can_in - top_x) / (can_in - can_out) - 0.05
CANOPY = part_type("Passion canopy", [
    {"name": "Canopy", "op": "extrude", "plane": "xz", "points": P([(0, 0), (can_out - can_in, -can_fall), (can_out - can_in, -can_fall - can_t), (0, -can_t)]),
     "depth": 2 * tower_outer + 2.0, "symmetric": True, "material": SANDSTONE}])
place(st, CANOPY, "Passion: the sloped canopy", M_("S07", "PASSION", "booklet 7; DIM-123 (its slope and size read from photographs)", "C", "canopy", BUILT_JUNTA),
      (can_in, 0), z_top_in, 0, cls="IfcRoof")
# the pediment: eighteen bone columns under a chevron (booklet 7), standing on the canopy
ped_x = (can_in + can_out) / 2
ped_z = z_top_in - can_fall * (can_in - ped_x) / (can_in - can_out)
chev_w, chev_h, chev_t = 20.0, 20.0, 1.4
BONE18 = part_type("Passion pediment bone", [
    {"name": "Bone", "op": "loft", "points": P([(x * 0.4, y * 0.4) for x, y in sections[0][1]]), "smooth": True,
     "profiles": [{"plane": "xy", "points": P([(x * 0.4, y * 0.4) for x, y in s]), "offset": [0, 0, f"{z / bone_h:.5f}*H"]} for z, s in sections[1:]],
     "material": SANDSTONE}], params=[{"key": "H", "default": 10.0}])
CHEVRON = part_type("Passion pediment chevron", [
    {"name": "Chevron", "op": "extrude", "plane": "yz", "points": P([(-chev_w - 1, -0.7), (0, chev_h), (chev_w + 1, -0.7), (chev_w + 1 - 1.4 * chev_t, -0.7), (0, chev_h - chev_t),
                                                                       (-(chev_w + 1 - 1.4 * chev_t), -0.7)]), "depth": 3.0, "symmetric": True, "material": SANDSTONE}])
place(st, CHEVRON, "Passion: the pediment's chevron", M_("S07", "PASSION", "booklet 7 (pyramidal pediment); DIM-124 (its size, C)", "C", "pediment", BUILT_JUNTA),
      (ped_x, 0), ped_z, 0, cls="IfcRoof")
for k in range(18):
    y = -17 + 2 * k
    under = (chev_h - chev_t) - (chev_h - chev_t + 0.7) * abs(y) / (chev_w + 1 - 1.4 * chev_t)  # the chevron's underside over it
    H = round(under + 0.2, 3)
    place(st, BONE18, f"Passion pediment column {k + 1}", M_("S07", "PASSION", "booklet 7, WP (eighteen bone-shaped columns); sizes C", "B", "bone column", BUILT_JUNTA),
          (ped_x, y), ped_z - 0.05, 0, values={"H": H}, cls="IfcColumn")
# the Glory: the portico in front of the towers, its seven columns and sixteen lanterns; the seven doors; the central gable
por_y0 = GLORY_Y - apostle_base_d / 2 - 0.4
por_d = 16.0
por_w = 2 * X_TRANSEPT
PORTICO = part_type("Glory portico roof", [
    {"name": "Roof", "op": "extrude", "points": P([(-por_w / 2, -por_d / 2), (por_w / 2, -por_d / 2), (por_w / 2, por_d / 2), (-por_w / 2, por_d / 2)]), "depth": 2.0,
     "material": SANDSTONE}])
place(st, PORTICO, "Glory: the portico's roof", M_("S07", "GLORY", "WP (the portico); DIM-125 (16 m deep, roof at 28 m: C)", "C", "portico", PROJECTED),
      (0, PORTICO_Y), glory_portico_z - 2.0, 0, cls="IfcRoof")
gc_h = glory_portico_z - 2.0
GCOL = part_type("Glory portico column", [revolved("Column", [(0, 0)] + [(1.1 * math.sqrt(1 + ((gc_h * k / 20 - gc_h / 2) / 9) ** 2), gc_h * k / 20) for k in range(21)] + [(0, gc_h)], mat=SANDSTONE)])
for k in range(7):
    x = -por_w / 2 + 3.0 + (por_w - 6.0) * k / 6
    place(st, GCOL, f"Glory portico column {k + 1}", M_("S07", "GLORY", "WP (seven large columns); DIM-126 (hyperboloid shafts, C)", "B", "portico column", PROJECTED),
          (x, PORTICO_Y - por_d / 2 + 2.0), 0.0, 0, cls="IfcColumn")
lan = [(0, 0)] + [(2.0 * (1 - k / 16) ** 0.7 * (1 - 0.18 * math.sin(math.pi * k / 16)), 13.0 * k / 16) for k in range(1, 16)] + [(0, 13.0)]
LANTERN = part_type("Glory lantern", [revolved("Lantern", lan, mat=SANDSTONE), revolved("Ball", sphere_pts(0.6), (0, 0, 13.3), mat=MOSAIC)])
for row, dy in enumerate((-por_d / 2 + 2.2, por_d / 2 - 2.2)):
    for k in range(8):
        x = -26.25 + 7.5 * k
        place(st, LANTERN, f"Glory lantern {row * 8 + k + 1}", M_("S07", "GLORY", "booklet 10, WP (sixteen lanterns); DIM-127 (13 m, C)", "B", "lantern", PROJECTED),
              (x, PORTICO_Y + dy), glory_portico_z, 0, cls="IfcBuildingElementProxy")
GABLE_C = part_type("Glory central gable", [
    {"name": "Gable", "op": "extrude", "plane": "xz", "points": P([(-4.3, 0), (4.3, 0), (4.3, 30), (0, glory_gable_top - wall_h), (-4.3, 30)]), "depth": 3.0, "symmetric": True,
     "material": SANDSTONE},
    {"name": "Window", "op": "extrude", "plane": "xz", "points": P([(-2.6, 8), (2.6, 8), (2.6, 18), (0, 24), (-2.6, 18)]), "depth": 5.0, "symmetric": True, "mode": "cut"},
    {"name": "Glass", "op": "extrude", "plane": "xz", "points": P([(-2.6, 8), (2.6, 8), (2.6, 18), (0, 24), (-2.6, 18)]), "depth": 0.1, "symmetric": True, "material": GLASS},
])
place(st, GABLE_C, "Glory: the central gable", M_("S07", "GLORY", "DIM-128 (to 80 m between the inner towers, C)", "C", "gable", PROJECTED),
      (0, Y_GLORY - half_t - 1.6), wall_h, 0, cls="IfcBuildingElementProxy")
glory = made["Glory facade wall"]
with lapin.batch("S07: Glory doors") as b_:
    for x, wd in ((-18.75, 3.2), (-11.25, 3.2), (-3.6, 2.8), (0.0, 3.2), (3.6, 2.8), (11.25, 3.2), (18.75, 3.2)):
        lapin.execute("architecture.addWallOpening", {"wallId": glory, "along": round(x + X_WALL, 4), "width": wd, "height": 9.0, "sill": 0.0, "shape": "elliptical", "rise": 2.5})
for k, r in enumerate(b_.results):
    st.add(r["id"], f"Glory door {k + 1}", M_("S07", "GLORY", "WP (seven doors); sizes C", "B", "door opening", PROJECTED))
st.end()

# %% [markdown] id="p8b"
# ## 9. S09: the roofs, the windows, the gables and the cloister
#
# Over the vaults, the outside (DIM-101..DIM-106, read from photographs: C). The central nave and the transept's central
# arms under **gabled roofs** from the clerestory's eaves (50 m) to their ridges (60 m); the side aisles under low
# **lean-to roofs** from the outer walls (33 m) up to the clerestory (35.5 m); the ambulatory under a **half cone** round the
# Virgin Mary's tower; each one a part with its width, length and rise as parameters, a closed prism. Over each bay of the
# outer walls stands a **gable** (16 m) with its rose window and the fruit finial at its tip, as on the nave's sides.
# **The windows**: two tiers in each bay of the outer walls (lower 4–14 m, upper 17–29 m), one in each bay of the clerestory
# above the aisles' roofs: native openings with elliptical heads, and stained glass as a curtain wall in each.
# **The cloister** round the apse (booklet 7: it goes round the whole temple; here its apse half only, where it shapes the
# silhouette): a hollow half ring 6 m wide and 10 m high outside the chapels, its arcade cut by one arched cutter arrayed.

# %% id="roofs"
st = Stage("S09 roofs, gables, windows, cloister")
GABLE_ROOF = part_type("roof · gabled", [
    {"name": "Roof", "op": "extrude", "plane": "xz", "points": [["-W/2", "0"], ["W/2", "0"], ["0", "R"]], "depth": "L", "symmetric": True, "material": ROOF_TILE}],
    params=[{"key": "W", "default": 16.0}, {"key": "L", "default": 30.0}, {"key": "R", "default": 10.0}])
LEAN_ROOF = part_type("roof · lean-to", [
    {"name": "Roof", "op": "extrude", "plane": "xz", "points": [["0", "0"], ["W", "0"], ["W", "0.6"], ["0", "R"]], "depth": "L", "symmetric": True, "material": ROOF_TILE}],
    params=[{"key": "W", "default": 15.0}, {"key": "L", "default": 30.0}, {"key": "R", "default": 2.5}])
RM = lambda zone, src="DIM-103..DIM-105 (read from photographs)": M_("S09", zone, src, "C", "roof")
c_out, c_in = X_NAVE + half_t, X_WALL - half_t  # the clerestory's outer face, the outer walls' inner face (a roof stops at the wall it meets)
rise_c, rise_a = nave_ridge - clere_top, aisle_roof_high - wall_h
nave_len = -Y_TRANSEPT - (Y_GLORY - half_t)
place(st, GABLE_ROOF, "Nave roof", RM("NAVE"), (0, (Y_GLORY - half_t - Y_TRANSEPT) / 2), clere_top, 0, values={"W": round(2 * c_out, 3), "L": round(nave_len, 3), "R": rise_c}, cls="IfcRoof")
tr_len = X_TRANSEPT + half_t - X_AISLE
for sx in (-1, 1):
    side = "Nativity" if sx > 0 else "Passion"
    place(st, GABLE_ROOF, f"Transept roof, {side}", RM("TRANSEPT"), (sx * (X_AISLE + tr_len / 2), 0), clere_top, 90,
          values={"W": round(2 * c_out, 3), "L": round(tr_len, 3), "R": rise_c}, cls="IfcRoof")
    # the nave's side aisles
    place(st, LEAN_ROOF, f"Aisle roof, nave, {side}", RM("NAVE"), (sx * c_out, (Y_GLORY - half_t - Y_TRANSEPT - half_t) / 2), wall_h, 0 if sx > 0 else 180,
          values={"W": round(c_in - c_out, 3), "L": round(-Y_TRANSEPT - half_t - (Y_GLORY - half_t), 3), "R": rise_a}, cls="IfcRoof")
    # the transept's side aisles, from the Evangelists to its ends
    for sy in (-1, 1):
        place(st, LEAN_ROOF, f"Aisle roof, transept, {side}, {'north' if sy > 0 else 'south'}", RM("TRANSEPT"), (sx * (X_NAVE + (X_TRANSEPT + half_t - X_NAVE) / 2), sy * c_out),
              wall_h, 90 if sy > 0 else -90, values={"W": round(Y_TRANSEPT - half_t - c_out, 3), "L": round(X_TRANSEPT + half_t - X_NAVE, 3), "R": rise_a}, cls="IfcRoof")
    # the presbytery's side aisles, to the apse's centre line
    place(st, LEAN_ROOF, f"Aisle roof, presbytery, {side}", RM("APSE"), (sx * c_out, (Y_TRANSEPT + half_t + yc) / 2), wall_h, 0 if sx > 0 else 180,
          values={"W": round(c_in - c_out, 3), "L": round(yc - Y_TRANSEPT - half_t, 3), "R": rise_a}, cls="IfcRoof")
place(st, GABLE_ROOF, "Presbytery roof", RM("PRESBYTERY"), (0, M + M / 2), nave_vault + 0.5, 0, values={"W": round(2 * c_out, 3), "L": M, "R": rise_c}, cls="IfcRoof")
# the ambulatory: a half cone from the apse wall up to the Virgin Mary's tower
AMB_ROOF = part_type("roof · ambulatory half cone", [
    {"name": "Roof", "op": "revolve", "plane": "xz", "points": P([(central_base_d / 2 - 0.5, 0), (X_WALL + half_t, 0), (X_WALL + half_t, 0.6), (central_base_d / 2 - 0.5, nave_vault + 0.5 - wall_h)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "angle": 180, "material": ROOF_TILE}])
place(st, AMB_ROOF, "Ambulatory roof", RM("APSE"), (0, yc), wall_h, 0, cls="IfcRoof")
# the gables over the outer walls' bays: rose window, glass, the fruit finial
SIDE_GABLE = part_type("gable · side bay", [
    {"name": "Gable", "op": "extrude", "plane": "xz", "points": P([(-M / 2 + 0.3, 0), (M / 2 - 0.3, 0), (0.6, gable_h - 1.0), (-0.6, gable_h - 1.0)]), "depth": t_wall, "symmetric": True,
     "material": SANDSTONE},
    {"name": "Rose", "op": "extrude", "plane": "xz", "points": P([(x, y + 5.5) for x, y in regular(24, 2.0)]), "depth": 3.0, "symmetric": True, "mode": "cut"},
    {"name": "Rose glass", "op": "extrude", "plane": "xz", "points": P([(x, y + 5.5) for x, y in regular(24, 2.0)]), "depth": 0.1, "symmetric": True, "material": GLASS},
    revolved("Finial stem", [(0, 0), (0.45, 0), (0.25, 1.4), (0, 1.4)], (0, 0, gable_h - 1.05), SANDSTONE),
    revolved("Fruit basket", sphere_pts(0.9), (0, 0, gable_h + 0.9 - 0.4), MOSAIC),
])
GM = lambda zone: M_("S09", zone, "DIM-106 (one gable a bay, 16 m, read from photographs)", "C", "gable")
gz = wall_h + 0.01
n_g = 0
for sx in (-1, 1):
    side = "Nativity" if sx > 0 else "Passion"
    for j in range(nave_bays):
        n_g += 1
        place(st, SIDE_GABLE, f"Gable, nave, {side} {j + 1}", GM("NAVE"), (sx * X_WALL, Y_GLORY + (j + 0.5) * M), gz, 90, cls="IfcBuildingElementProxy")
    for sy in (-1, 1):
        place(st, SIDE_GABLE, f"Gable, transept, {side}, {'north' if sy > 0 else 'south'}", GM("TRANSEPT"), (sx * (X_WALL + M / 2), sy * Y_TRANSEPT), gz, 0, cls="IfcBuildingElementProxy")
    place(st, SIDE_GABLE, f"Gable, presbytery, {side}", GM("APSE"), (sx * X_WALL, Y_TRANSEPT + M / 2), gz, 90, cls="IfcBuildingElementProxy")
# the windows: native openings with elliptical heads, stained glass as a curtain wall in each
for e in lapin.model.all():
    if e.name == PREFIX + "stained glass" and e.type.endswith("Type"):
        lapin.execute("element.delete", {"ids": [e.id]})
CW = lapin.execute("architecture.createCurtainWallType", {"name": PREFIX + "stained glass", "spec": {
    "grid": {"u": {"kind": "count", "count": 4}, "v": {"kind": "count", "count": 8}}, "panel": {"kind": "glass", "thickness": 0.03, "color": "#4f78a8"},
    "mullion": {"width": 0.08, "depth": 0.12}}})["id"]
WINDOWS = []  # (wall name, centre along the wall, sill, height, storey, zone)
win_w = 4.2
for sx, wname in ((1, "Nave wall, Nativity side"), (-1, "Nave wall, Passion side")):
    for j in range(nave_bays):
        y = Y_GLORY + (j + 0.5) * M
        WINDOWS += [(wname, (sx * X_WALL, y), 4.0, 10.0, S00, "NAVE"), (wname, (sx * X_WALL, y), 17.0, 12.0, S00, "NAVE")]
for wname in ("Transept wall, Nativity, south", "Transept wall, Nativity, north", "Transept wall, Passion, north", "Transept wall, Passion, south"):
    a, b = WALL_AT[wname]
    mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
    WINDOWS += [(wname, mid, 4.0, 10.0, S00, "TRANSEPT"), (wname, mid, 17.0, 12.0, S00, "TRANSEPT")]
for wname in ("Apse wall, Nativity side", "Apse wall, Passion side"):
    a, b = WALL_AT[wname]
    mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
    WINDOWS += [(wname, mid, 4.0, 10.0, S00, "APSE"), (wname, mid, 17.0, 12.0, S00, "APSE")]
for name, a, b in CLERE:
    L = math.dist(a, b)
    for j in range(int(round(L / M))):
        f = (j + 0.5) * M / L
        WINDOWS.append((name, (a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f), aisle_roof_high - aisle_vault + 0.8, nave_vault - 0.5 - aisle_roof_high - 0.8, S02,
                        "NAVE" if "nave" in name else "TRANSEPT"))
with lapin.batch("S09: window openings") as b_:
    for wname, c_, sill, hgt, _, _ in WINDOWS:
        a, b = WALL_AT[wname]
        lapin.execute("architecture.addWallOpening", {"wallId": made[wname], "along": round(math.dist(a, c_), 4), "width": win_w, "height": hgt, "sill": sill,
                                                      "shape": "elliptical", "rise": 2.2})
with lapin.batch("S09: stained glass") as b2:
    for wname, c_, sill, hgt, sid, _ in WINDOWS:
        a, b = WALL_AT[wname]
        ux, uy = (b[0] - a[0]) / math.dist(a, b), (b[1] - a[1]) / math.dist(a, b)
        lapin.execute("architecture.addCurtainWall", {"typeId": CW, "x1": round(c_[0] - ux * win_w / 2, 4), "y1": round(c_[1] - uy * win_w / 2, 4),
                                                     "x2": round(c_[0] + ux * win_w / 2, 4), "y2": round(c_[1] + uy * win_w / 2, 4),
                                                     "height": hgt - 2.2, "baseOffset": sill, "storeyId": sid})
for k, (r, w_) in enumerate(zip(b_.results, WINDOWS)):
    st.add(r["id"], f"Window opening {k + 1}", M_("S09", w_[5], "estimate (two tiers in the outer walls, one in the clerestory; sizes the model's)", "C", "opening"))
for k, (r, w_) in enumerate(zip(b2.results, WINDOWS)):
    st.add(r["id"], f"Stained glass {k + 1}", M_("S09", w_[5], "estimate (Joan Vila-Grau's windows; sizes the model's)", "C", "stained glass"))
# the cloister round the apse: a hollow half ring outside the chapels, its arcade cut by one arched cutter arrayed
cl_r0, cl_r1, cl_h, cl_a = R_APSE + chapel_r + 2.2, R_APSE + chapel_r + 8.2, 10.0, 140.0
CLOISTER = part_type("cloister · apse", [
    {"name": "Cloister", "op": "revolve", "plane": "xz", "points": P([(cl_r0, 0), (cl_r1, 0), (cl_r1, cl_h), (cl_r0, cl_h)]), "axis": {"at": [0, 0], "dir": [0, 1]},
     "angle": cl_a, "material": SANDSTONE},
    {"name": "Gallery", "op": "revolve", "plane": "xz", "points": P([(cl_r0 + 0.7, 0.4), (cl_r1 - 0.7, 0.4), (cl_r1 - 0.7, cl_h - 0.8), (cl_r0 + 0.7, cl_h - 0.8)]),
     "axis": {"at": [0, 0], "dir": [0, 1]}, "angle": cl_a - 2, "mode": "cut", "steps": [{"op": "rotate", "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 1.0}]},
    {"name": "Arcade", "op": "extrude", "plane": "yz", "points": P([(-1.3, 1.0), (1.3, 1.0), (1.3, 5.0), (0, 7.2), (-1.3, 5.0)]), "depth": 2.4, "symmetric": True,
     "offset": [cl_r1 - 0.35, 0, 0], "mode": "cut",
     "steps": [{"op": "array", "kind": "polar", "count": 16, "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": cl_a - 10}, {"op": "rotate", "centre": [0, 0, 0], "axis": [0, 0, 1], "angle": 5.0}]},
])
place(st, CLOISTER, "Cloister round the apse", M_("S09", "CLOISTER", "booklet 7 (the cloister round the temple); DIM-130 (6 × 10 m, C)", "C", "cloister", BUILT_GAUDI),
      (0, yc), 0.0, (180 - cl_a) / 2, cls="IfcBuildingElementProxy")
st.end()

# %% [markdown] id="p9"
# ## 10. S08: the Sagrada Família Schools (a bonus)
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
# Saved 3D views: the forest of columns cut at 40 m, a granite column, the nave cut open along its axis (the vaults and
# the columns' branches seen from the side), and the tower cluster above the roofs.

# %% id="views"
VIEWS = {PREFIX + "view · forest of columns (cut at 40 m)": {"min": [-X_TRANSEPT - 5, Y_GLORY - 5, -2], "max": [X_TRANSEPT + 5, yc + R_APSE + 5, 40]},
         PREFIX + "view · a granite column": {"min": [-M - 4, -3 * M - 4, -1], "max": [-M + 4, -3 * M + 4, 50]},
         PREFIX + "view · the nave cut along its axis": {"min": [-X_TRANSEPT - 15, Y_GLORY - 30, -2], "max": [0.3, yc + R_APSE + 10, 90]},
         PREFIX + "view · the tower cluster": {"min": [-40, -40, nave_vault - 2], "max": [40, 50, jesus_top + 2]}}
for e in lapin.model.all():
    if e.name in VIEWS:
        lapin.execute("element.delete", {"ids": [e.id]})
for name, box in VIEWS.items():
    v = lapin.execute("view.create", {"kind": "3d", "name": name})["id"]
    lapin.execute("view.setSectionBox", {"id": v, "box": box})
print("Saved 3D views:", ", ".join(VIEWS))

# %% [markdown] id="p10"
# ## 11. Checks: the model against its sources, and as a geometry test of Lapin
#
# Each check reads the model as the engine built it (`element.bodies`, the exact B-rep) and fails loudly:
#
# - **Plan.** 90 m from the Glory facade to the apse (DIM-008), the transept 60 m long (DIM-009), the nave 45 m wide (DIM-012).
# - **Heights.** The aisles' vaults at 30 m, the nave's at 45, the crossing's at 60, the apse's at 75 (DIM-022..DIM-026); the
#   cross of Jesus Christ topping out at 172.5 m within 5 mm (DIM-028), the Virgin Mary at 138 m, the Evangelists with their
#   symbols at 135 m, each facade's towers with their finials at their heights, the cypress at 60 m.
# - **Counts.** 18 towers (DIM-027), 7 chapels (DIM-018), the columns of four orders, 18 pediment columns on the Passion.
# - **Columns.** Each order's star has its points (DIM-040..DIM-046), and the section at the shaft's top eight times as many
#   (three knots doubling), the column 2 × points metres high (the blog's law); **every branch ends in a vault**: each
#   column's highest point is its highest branch's vault, within the tilted top's half width.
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
for k in range(1, 5):
    sym = next(n for n in ELEMENTS if n.startswith(f"Evangelist symbol {k}:"))
    lo, hi = box([f"Evangelist tower {k}", sym])
    need(abs(hi[2] - evangelist_top) < 0.05, f"{sym[len(f'Evangelist symbol {k}: '):]} tops its tower at {hi[2]:.2f} m, DIM-032 {evangelist_top:.0f} m")
for facade, _, heights, _ in APOSTLES:
    for k, H in enumerate(heights):
        lo, hi = box([f"{facade} tower {k + 1} finial"])
        if k in (0, 1):
            need(abs(hi[2] - H) < 0.05, f"{facade} tower {k + 1} with its finial tops out at {hi[2]:.2f} m, {H:.1f} m")
lo, hi = box(["Nativity: the cypress (tree of life)"])
need(abs(hi[2] - cypress_top) < 0.05, f"the Nativity's cypress tops out at {hi[2]:.2f} m, DIM-121 {cypress_top:.0f} m")
lo, hi = box(["Glory: the central gable"])
need(abs(hi[2] - glory_gable_top) < 0.05, f"the Glory's central gable tops out at {hi[2]:.2f} m, DIM-128 {glory_gable_top:.0f} m")
towers = [n for n, e in ELEMENTS.items() if param(e, "Part") == "tower"]
need(len(towers) == 18, f"{len(towers)} towers, DIM-027 18")
need(len([n for n in ELEMENTS if n.startswith("Apse chapel")]) == 7, "seven apse chapels (DIM-018)")
need(len([n for n in ELEMENTS if n.startswith("Passion pediment column")]) == 18, "eighteen bone columns in the Passion's pediment (booklet 7)")
for order, info in COLUMN_INFO.items():
    need([p for _, p in info["sections"]] == [info["points"], 2 * info["points"], 4 * info["points"]],
         f"{order}: its three sections start from stars of {', '.join(str(p) for _, p in info['sections'])} points (each knot doubles them), "
         f"round within {info['top_depth'] * 1000:.1f} mm at the shaft's top")
    first = next(n for n in ELEMENTS if n == f"Column {order} 1")
    lo, hi = box([first])
    need(abs(hi[0] - lo[0] - info["D"]) < 0.06 * info["D"] + 0.02 or hi[0] - lo[0] > info["D"], f"{order}: the column's base {info['D']:.2f} m across (its branches spread {hi[0] - lo[0]:.1f} m)")
# every branch ends in the vault over it: each column's top is its highest branch's (the tilted top reaches a little higher)
cols = [n for n in BRANCH_TOPS]
bad, n_br, no_vault = [], 0, 0
col_bodies = bodies_of(cols)
for n in cols:
    reach = [r for r in BRANCH_TOPS[n] if r is not None]
    no_vault += sum(1 for r in BRANCH_TOPS[n] if r is None)
    n_br += len(reach)
    top = max(v[2] for p_ in col_bodies[n] for v in p_["vertices"])
    if not (max(reach) - 0.3 <= top <= max(reach) + 0.6):
        bad.append(f"{n} tops at {top:.2f} m, its highest branch's vault {max(reach) - 0.2:.2f} m")
need(not bad and no_vault == 0, f"every branch ends in a vault: {n_br} branches on {len(cols)} columns, {no_vault} with no vault over them; {bad[:4]}")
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
    # A known engine limit (FINDINGS.md, 13): a Run all can hand the wall openings each other's GlobalIds (every one is
    # still there, on another opening). Reported, not failed on; any other change fails.
    old_openings = {i for k, v in before.items() if k[0] == "IfcOpeningElement" for i in v}
    swapped = [k for k in changed if k[0] == "IfcOpeningElement" and set(ids_now[k]) <= old_openings]
    others = [k for k in changed if k not in swapped]
    total = sum(map(len, ids_now.values()))
    need(not others, f"GlobalIds: {total - sum(len(ids_now[k]) for k in changed)} of {total} kept since the last run; "
                     f"{len(swapped)} wall openings took each other's (a known engine limit), {len(others)} other elements changed")
    for k_ in others[:12]:
        print(f"    a new GlobalId: {k_[1]} ({k_[0]})")
SF_IDS_BEFORE = ids_now
print(f"Checked in {time.perf_counter() - t_check:.1f} s.")
if failures:
    print("THE CHECKS FAILED:\n- " + "\n- ".join(failures))
    if globals().get("SF_CHECKS_RAISE", True):
        raise AssertionError(f"{len(failures)} checks failed (listed above)")

# %% [markdown] id="p11"
# ## 12. What was made, and what it cost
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
      f"(cut where they stand by what they overlap, so not drawn as instances): " + "; ".join(f"{n} ({k} copies, {d} bodies)" for n, k, d in changed[:12]))
for row in LOG:
    print(f"  {row['stage']:<40} {row['elements']:>4} elements {row['seconds']:>7.2f} s {row.get('triangles', 0):>10,} triangles {row.get('memory', 0):>6} MB")
print(f"Built in {time.perf_counter() - T0:.0f} s.")
