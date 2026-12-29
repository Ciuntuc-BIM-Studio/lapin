# %% [markdown] id="intro"
# # Sfinții Trei Ierarhi, Iași, modelled by code
#
# The church of the Three Holy Hierarchs in Iași (Vasile Lupu, 1637–1639), as it stands today: after André Lecomte du
# Noüy's restoration of 1882–1887 (the towers rebuilt taller and sharper, the wall between pronaos and naos replaced by
# three arches on two pillars). Every element is a native Lapin element with its IFC class, material, storey and a
# property set `Lapin_TreiIerarhi` saying which system it belongs to (S01–S10), its zone, the register ids behind it
# (DIM-, UNC-, SRC-) and how sure they are (`A`, `B`, `C` from the dimension register, or `estimate` for the
# recommendations of the uncertainty register). Nothing is invented without a label.
#
# The values, their register ids and which ones are estimates are in `trei_ierarhi/DIMENSIONS.md`; what the engine did
# with them (times, triangles, memory, what failed and how it was worked round) in `trei_ierarhi/FINDINGS.md`. The model
# is also a **stress test of Lapin's geometry**, so the hard parts are made with the advanced functions on purpose:
#
# - the triconch plan: apses polygonal outside and semicircular inside, each one Studio solid from a sketch with an arc,
#   classed `IfcWall`; the funerary niches cut into the pronaos walls by cutters;
# - the Moldavian vaulting under both towers: the great arches, spherical pendentives (a revolved profile sliced by two
#   planes), 4 oblique arches and 8 more above them (one arch arrayed round the tower's axis), the stepped void through
#   the tower's base and the cylindrical drum closed by its dome (one revolved cutter);
# - the towers: a square base, a stepped 16-corner star plinth, the drum's 16-corner star profile with 8 windows (one
#   pointed-arch cutter arrayed 8 times), a spire lofted through three octagons, a cross on a ball;
# - the facades: more than 30 horizontal registers, each a profile swept round the whole building (Follow Me along a
#   closed 3D path), the twisted median belt a three-strand braid round the whole building, a blind arcade of arched
#   niches arrayed along each face, stepped Gothic buttresses, pointed windows in stone frames;
# - the main roof is one native hip roof over the whole outline, apses included.
#
# **Parametric.** The dimensions are in the parameters cell, named after the registers. Change one and **Run all**: the
# model is made again, and a Run all from the Script panel gives every element back its GlobalId (decision 3502).
#
# **Before you start:** a **new** (empty) project, View → Script, open `trei_ierarhi.py`, **Save in project**, then
# **Run all**, and **Run all** again to check the GlobalIds (the checks in section 12 compare them).
#
# Coordinates `TI_GLOBAL`: the origin on the finished floor in the middle of the naos (under the main tower), +x toward the
# altar (liturgical east, azimuth 68°), +y to the north apse, z up. The project's true north is set from that.
#
# MIT, Lapin's own example (Ciuntuc BIM Studio). The sources are listed in DIMENSIONS.md.

# %% [calc] id="parameters"
# # S01: the place (DIM-001, DIM-002) and the liturgical axis's azimuth from north, degrees (DIM-003)
# latitude = 47.15970
# longitude = 27.58443
# axis_azimuth = 68
# # S01: the levels (coordinate_system_proposal §4, UNC-002)
# L01 = 5.50 m
# L02 = 11.20 m
# L03 = 14.50 m
# L04 = 16.50 m
# L05 = 23.50 m
# # S01: the transverse axes (coordinate_system_proposal §3.1; UNC-003)
# X01 = -18.50 m
# X02 = -14.00 m
# X03 = -10.25 m
# X04 = -6.50 m
# X06 = 5.00 m
# X07 = 12.00 m
# # S02: the body (DIM-005, DIM-006), the walls (DIM-009, UNC-001), the apses (DIM-011, DIM-022 and photo 04)
# body_width = 10.00 m
# triconch_width = 13.00 m
# t_wall = 1.20 m
# t_apse = 1.05 m
# t_porch_wall = 1.00 m
# apse_sides = 5
# # S02: the funerary niches in the pronaos's side walls (SRC-003, SRC-004; sizes UNC-005-like estimates)
# niche_w = 2.20 m
# niche_h = 2.60 m
# niche_d = 0.55 m
# # S04: the two pillars and three arches between pronaos and naos (DIM-012, DIM-013; y of the pillars: grid Y04, Y06)
# pillar_y = 1.30 m
# pillar_size = 0.95 m
# pillar_h = 3.60 m
# capital_h = 0.45 m
# capital_w = 1.25 m
# # S05: the Moldavian vaulting (DIM-016, DIM-017, UNC-006): the arches' thickness, the drum inside
# t_great_arch = 0.45 m
# t_oblique = 0.40 m
# t_oblique2 = 0.35 m
# t_pendentive = 0.60 m
# drum_r_in = 1.95 m
# conch_spring_lateral = 6.00 m
# # S06: the roof (DIM-008), the towers (DIM-007, DIM-014, DIM-015, UNC-002, UNC-006)
# ridge = 15.00 m
# roof_overhang = 0.60 m
# tower_base = 8.00 m
# base_top = 15.60 m
# drum_R = 2.60 m
# drum_recess = 0.15 m
# spire_overhang = 0.40 m
# spire_flare = 0.45 m
# cross_top = 30.00 m
# cross_h = 1.60 m
# tower2_drop = 0.60 m
# # S03: the stepped Gothic buttresses (UNC-004)
# buttress_w = 0.90 m
# buttress_proj = 1.20 m
# # S07: the openings (DIM-018, DIM-019, UNC-005)
# apse_win_w = 0.70 m
# apse_win_h = 2.60 m
# apse_win_sill = 1.90 m
# tower_win_w = 0.50 m
# tower_win_h = 2.20 m
# tower_win_sill = 1.90 m
# upper_win_w = 0.80 m
# upper_win_h = 2.80 m
# upper_win_sill = 6.85 m
# door_w = 1.40 m
# door_h = 2.50 m
# # S08: the plinth, the median belt, the registers (DIM-020, DIM-021, UNC-007)
# plinth_top = 0.80 m
# belt_low = 5.20 m
# belt_high = 5.80 m
# arcature_low = 10.00 m
# cornice_low = 10.80 m
# registers_lower = 12
# registers_upper = 14
# relief_min = 0.03 m
# relief_max = 0.08 m
# belt_pitch = 0.30 m
# belt_cord = 0.11 m
# arcature_pitch = 0.90 m
# # S09: the iconostasis (SRC-004, photo 21)
# iconostasis_h = 7.00 m
# iconostasis_t = 0.40 m

# %% [markdown] id="p1"
# ## 1. Preparation
#
# The helpers every cell uses: the property set every element gets, the materials, the queue a cell builds at its end
# (as in the Hagia Sophia example: sketches one by one, then the solids and the native elements in one batch, then their
# classes, materials, steps, cutters, windows and doors in another), and the plan's geometry worked out from the
# parameters: the three apses' outlines, the building's perimeter the registers run round.

# %% id="setup"
import math
import time

if "body_width" not in globals():
    raise RuntimeError("The parameters did not reach Python: run the parameters cell again (Python is running now) or press Run all.")

PSET = "Lapin_TreiIerarhi"
SKETCH = "TI sketch · "  # the reference planes the profiles are drawn on
made: dict[str, str] = {}  # name → element id, for this run
META: dict[str, dict] = {}  # name → its property set's values
T0 = time.perf_counter()
LOG: list[dict] = []  # the stress test's log: each stage's time, elements, triangles, memory (section 13)
apse_sides = int(round(apse_sides))
registers_lower, registers_upper = int(round(registers_lower)), int(round(registers_upper))


def M(system, zone, source, confidence, part=None):
    """An element's labels: its system (S01..S10), its zone (ZONE-*), the register ids behind it, their confidence
    (A, B, C from the registers, or estimate), and the part it is (for the checks)."""
    return dict(System=system, Zone=zone, Source=source, Confidence=confidence, Part=part)


def tagged(e):
    return any(isinstance(p, dict) and p.get("pset") == PSET for p in (e.attrs.get("params") or []))


def param(e, name):
    for p in e.attrs.get("params") or []:
        if isinstance(p, dict) and p.get("pset") == PSET and p.get("name") == name:
            return p.get("value")
    return None


def clear_previous():
    """What an earlier run made outside the Script panel's Run all (which replaces it by itself, keeping the GlobalIds):
    the elements tagged Lapin_TreiIerarhi, the sketch planes with their drafts, the parts' types and the 3D paths."""
    every = lapin.model.all()
    old = [e.id for e in every if tagged(e)]
    planes = {e.id for e in every if (e.name or "").startswith(SKETCH)}
    drafts = [e.id for e in every if e.type == "IfcAnnotation" and e.attrs.get("viewId") in planes]
    paths = [e.id for e in every if (e.name or "").startswith("TI path · ")]
    with lapin.batch("Trei Ierarhi: the previous run removed"):
        for ids in (old, drafts, list(planes), paths):
            if ids:
                lapin.execute("element.delete", {"ids": ids})
    if old or planes:
        print(f"Removed the previous run: {len(old)} elements, {len(planes)} sketch planes.")


clear_previous()


def bulge(turn_deg, ccw=True):
    """A polyline side's bulge for an arc turning ``turn_deg``: tan of a quarter of the turn, + counter-clockwise."""
    return (1 if ccw else -1) * math.tan(math.radians(turn_deg) / 4)


def rotate(v, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return (v[0] * c - v[1] * s, v[0] * s + v[1] * c)


def at(c, u, r):
    return (c[0] + u[0] * r, c[1] + u[1] * r)


def polar(count, angle, centre=(0, 0)):
    return {"op": "array", "kind": "polar", "count": count, "centre": [centre[0], centre[1], 0], "axis": [0, 0, 1], "angle": angle}


def linear(count, step):
    return {"op": "array", "kind": "linear", "count": count, "step": [step[0], step[1], 0]}


def pointed(w, h, z0=0.0, u0=0.0):
    """A pointed (equilateral Gothic) arch's outline w wide and h high, its foot at (u0, z0): points and bulges."""
    spring = z0 + h - w * math.sin(math.radians(60))
    pts = [(u0 - w / 2, z0), (u0 + w / 2, z0), (u0 + w / 2, spring), (u0, z0 + h), (u0 - w / 2, spring)]
    return pts, [0, 0, bulge(60), bulge(60), 0]


def pointed_points(w, h, z0=0.0, n=8):
    """The same outline as plain points (a part's body takes no arcs): each arc as n straight pieces."""
    spring = z0 + h - w * math.sin(math.radians(60))
    pts = [(-w / 2, z0), (w / 2, z0), (w / 2, spring)]
    for i in range(1, n + 1):  # the right arc, centred on the left springing
        a = math.radians(60 * i / n)
        pts.append((-w / 2 + w * math.cos(a), spring + w * math.sin(a)))
    for i in range(1, n):  # the left arc, centred on the right springing
        a = math.radians(120 + 60 * i / n)
        pts.append((w / 2 + w * math.cos(a), spring + w * math.sin(a)))
    pts.append((-w / 2, spring))
    return [[round(x, 6), round(y, 6)] for x, y in pts]


# ---------------------------------------------------------------- the plan the parameters give
y_out = body_width / 2  # the body's outer faces (grid Y02, Y08)
y_in = y_out - t_wall  # their inner faces (Y03, Y07)
bay = 2 * y_in  # the square bays under the towers: the inside width
b = bay / 2
z_spring = L02 - b  # the great arches spring so that their crowns reach the cornice level L02
half = 90 / apse_sides  # half a facet's turn
# the altar apse: polygonal outside with its two end corners flush with the body's faces, semicircular inside
R_alt = y_out
a_alt = R_alt * math.cos(math.radians(half))  # its outside's apothem
cx_alt = X07 - a_alt  # its centre: the apothem reaches the east end X07
r_alt = a_alt - t_apse  # its inside radius
# the lateral apses: centred on the naos's inner faces, their outside's apothem reaching half the triconch width
a_lat = triconch_width / 2 - y_in
R_lat = a_lat / math.cos(math.radians(half))
r_lat = a_lat - t_apse
if r_lat <= 0.5 or r_alt <= 1.0:
    raise ValueError("The apses come out too small: make triconch_width larger or t_apse smaller.")


def half_polygon(c, R, start):
    """The corners of half a polygon of apse_sides facets, centred on c, from the angle ``start`` counter-clockwise."""
    return [(c[0] + R * math.cos(math.radians(start + 180 * k / apse_sides)), c[1] + R * math.sin(math.radians(start + 180 * k / apse_sides)))
            for k in range(apse_sides + 1)]


def lateral_outline(sy):
    """A lateral apse in plan (sy +1 north, -1 south): outside, the half polygon joined to the body's face; inside, the
    semicircle; one closed polyline with one arc. Counter-clockwise."""
    corners = half_polygon((0, y_in), R_lat, 0)
    # where the polygon's first and last facets leave the body's face
    (x0, y0), (x1, y1) = corners[0], corners[1]
    xc = x0 + (x1 - x0) * (y_out - y0) / (y1 - y0)
    inner = [c for c in corners[1:-1] if c[1] > y_out]
    pts = [(R_lat, y_in), (R_lat, y_out), (xc, y_out), *inner, (-xc, y_out), (-R_lat, y_out), (-R_lat, y_in), (-r_lat, y_in), (r_lat, y_in)]
    arcs = [0] * len(pts)
    arcs[-2] = bulge(180, ccw=False)  # from (-r, y_in) over the top to (r, y_in)
    if sy < 0:  # mirrored and walked the other way: still counter-clockwise, each arc turning as before
        pts = [(x, -y) for x, y in reversed(pts)]
        arcs = list(reversed(arcs[:-1])) + [arcs[-1]]
    return pts, arcs


def altar_outline():
    """The altar apse in plan: the half polygon outside (its first and last corners on the body's faces), the semicircle
    inside; counter-clockwise."""
    corners = half_polygon((cx_alt, 0), R_alt, -90)
    pts = [*corners, (cx_alt, r_alt), (cx_alt, -r_alt)]
    arcs = [0] * len(pts)
    arcs[-2] = bulge(180, ccw=False)  # from (cx, r) round the east to (cx, -r)
    return pts, arcs


def perimeter():
    """The building's outside in plan, counter-clockwise from the middle of the south face (going east): the faces the
    registers run round."""
    south = [(x, -y) for x, y in reversed(lateral_outline(1)[0][:-3])]
    north = lateral_outline(1)[0][:-3]
    altar = half_polygon((cx_alt, 0), R_alt, -90)
    pts = [(X01 / 2 + X04 / 2, -y_out), *[p for p in south if abs(p[1]) > y_in + 1e-6], *altar,
           *[p for p in north if abs(p[1]) > y_in + 1e-6], (X01, y_out), (X01, -y_out)]
    out = []
    for p in pts:
        if not out or math.dist(out[-1], p) > 1e-6:
            out.append((round(p[0], 6), round(p[1], 6)))
    # no corner in the middle of a straight face: the sweeps' paths turn only where the building does
    straight = lambda a, p, c: abs((p[0] - a[0]) * (c[1] - p[1]) - (p[1] - a[1]) * (c[0] - p[0])) < 1e-9
    return [p for i, p in enumerate(out) if i == 0 or not straight(out[i - 1], p, out[(i + 1) % len(out)])]


PERIMETER = perimeter()
PERIMETER_LENGTH = sum(math.dist(PERIMETER[i], PERIMETER[(i + 1) % len(PERIMETER)]) for i in range(len(PERIMETER)))


def offset_polygon(pts, d):
    """A counter-clockwise polygon moved out by d (each side parallel, corners mitred)."""
    n = len(pts)
    out = []
    for i in range(n):
        a, p, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        e1 = (p[0] - a[0], p[1] - a[1])
        e2 = (c[0] - p[0], c[1] - p[1])
        l1, l2 = math.hypot(*e1), math.hypot(*e2)
        n1 = (e1[1] / l1, -e1[0] / l1)
        n2 = (e2[1] / l2, -e2[0] / l2)
        m = (n1[0] + n2[0], n1[1] + n2[1])
        k = n1[0] * m[0] + n1[1] * m[1]
        out.append((p[0] + m[0] * d / k, p[1] + m[1] * d / k))
    return out


def rounded_loop(pts, radius, z, step=0.25):
    """A closed polygon with its corners rounded (radius, or less where a side is short) and its sides cut in pieces about
    ``step`` long: the path a braid follows smoothly, as 3D points at z."""
    n = len(pts)
    out = []
    for i in range(n):
        a, p, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        d1 = (p[0] - a[0], p[1] - a[1])
        d2 = (c[0] - p[0], c[1] - p[1])
        l1, l2 = math.hypot(*d1), math.hypot(*d2)
        u1, u2 = (d1[0] / l1, d1[1] / l1), (d2[0] / l2, d2[1] / l2)
        turn = math.atan2(u1[0] * u2[1] - u1[1] * u2[0], u1[0] * u2[0] + u1[1] * u2[1])
        t = min(radius * math.tan(abs(turn) / 2), l1 * 0.45, l2 * 0.45)
        r_ = t / math.tan(abs(turn) / 2) if abs(turn) > 1e-6 else 0
        s = (p[0] - u1[0] * t, p[1] - u1[1] * t)
        if out:  # the straight from the last corner's end to this corner's start
            q = out[-1]
            k = max(1, int(math.dist(q, s) / step))
            out += [(q[0] + (s[0] - q[0]) * j / k, q[1] + (s[1] - q[1]) * j / k) for j in range(1, k)]
        out.append(s)
        if r_ > 0:  # the arc round the corner, in pieces
            left = (-u1[1], u1[0]) if turn > 0 else (u1[1], -u1[0])
            cc = (s[0] + left[0] * r_, s[1] + left[1] * r_)
            a0 = math.atan2(s[1] - cc[1], s[0] - cc[0])
            k = max(2, int(abs(turn) * r_ / step) + 1)
            out += [(cc[0] + r_ * math.cos(a0 + turn * j / k), cc[1] + r_ * math.sin(a0 + turn * j / k)) for j in range(1, k + 1)]
    q, s = out[-1], out[0]
    k = max(1, int(math.dist(q, s) / step))
    out += [(q[0] + (s[0] - q[0]) * j / k, q[1] + (s[1] - q[1]) * j / k) for j in range(1, k)]
    return [[round(x, 5), round(y, 5), z] for x, y in out]


# ---------------------------------------------------------------- storeys, materials
STOREY_NAMES = [("L00 Floor and plinth", 0.0), ("L01 Median belt", L01), ("L02 Cornice and vault springing", L02),
                ("L03 Tower bases", L03), ("L04 Tower drums", L04), ("L05 Spires and crosses", L05)]
storeys = sorted(lapin.model.of("IfcBuildingStorey"), key=lambda s: s.attrs.get("elevation") or 0)
for i, (name, z) in enumerate(STOREY_NAMES):
    # each storey as high as the gap to the next (a native roof stands on its storey's top)
    height = (STOREY_NAMES[i + 1][1] if i + 1 < len(STOREY_NAMES) else cross_top) - z
    if i < len(storeys):
        lapin.execute("storey.update", {"id": storeys[i].id, "name": name, "elevation": z, "height": height})
    else:
        lapin.execute("storey.update", {"id": lapin.execute("storey.create", {"name": name, "elevation": z})["id"], "height": height})
STOREY = {s.name: s.id for s in lapin.model.of("IfcBuildingStorey")}
S00, S01, S02, S03, S04, S05 = (STOREY[n] for n, _ in STOREY_NAMES)
ELEV = {STOREY[n]: z for n, z in STOREY_NAMES}

MATERIAL_NAME: dict[str, str] = {}


def material(name, color):
    for m_ in lapin.model.of("IfcMaterial"):
        if m_.name == name:
            MATERIAL_NAME[m_.id] = name
            return m_.id
    made_id = lapin.execute("material.create", {"name": name, "color": color})["id"]
    MATERIAL_NAME[made_id] = name
    return made_id


# S10: the materials (SRC-003, SRC-004; colours chosen from the photos, not measured)
STONE = material("Dressed limestone, cream-ochre (TI)", "#d9c7a0")
CARVED = material("Carved limestone relief (TI)", "#cdb88d")
DARK = material("Dark stone band (TI)", "#5d5f60")
ROOFING = material("Metal roof sheeting, copper (TI)", "#9a5b3c")
MARBLE = material("Carrara marble (TI)", "#ece9e2")
GLASS = material("Window glass (TI)", "#9fb9c2")
GILT = material("Gilded metal (TI)", "#c8a447")
OAK = material("Oak joinery (TI)", "#5a3d24")
NO_LINTEL = {"mode": "none", "bearing": 0.1, "height": 0.1}  # stone walls arch over their openings: no lintels added


def remove_named(cls, name):
    for e in lapin.model.of(cls):
        if e.name == name:
            lapin.execute("element.delete", {"ids": [e.id]})


def wall_type(name, t):
    remove_named("IfcWallType", name)
    return lapin.execute("architecture.createWallType", {"name": name, "layers": [{"material": STONE, "thickness": t, "core": True}],
                                                          "lintels": NO_LINTEL})["id"]


def part_type(name, bodies, params=()):
    for e in lapin.model.all():
        if e.name == name and e.attrs.get("def") is not None:
            lapin.execute("studio.deletePart", {"id": e.id})
    return lapin.execute("studio.createPart", {"name": name, "constrain": True, "def": {"params": list(params), "bodies": bodies}})["id"]


# ---------------------------------------------------------------- the queue a cell builds at its end
QUEUE: list[dict] = []  # Studio solids from sketches, primitives and outlines
NATIVE: list[dict] = []  # native elements and placed parts
HOSTED: list[dict] = []  # windows and doors in native walls made in the same cell or before
GROUPS: dict[str, str] = {}  # a group's name → its id
STAGE_T = [time.perf_counter()]


def solid(op, name, meta, origin, xdir, pts=None, arcs=None, *, angle=360.0, depth=1.0, storey=None, cls=None, predefined=None,
          mat=STONE, steps=(), cuts=None, group=None, z=0.0, outline=None, normal=None, follow=None, constraints=None):
    """A Studio solid. ``op``: "revolve" (a profile on the vertical plane through ``origin``, its u along ``xdir``, v up,
    turned ``angle``° about the plane's upright), "extrude" (that profile pushed ``depth`` along xdir × up), "plan" (a
    profile in plan on a level plane at ``z``, u along x and v along y from ``origin``, pushed ``depth`` up), "outline"
    (studio.extrudeNew: a 3D outline pushed ``depth`` along ``normal``) or "follow" (Follow Me: the profile on the vertical
    plane through ``origin``, swept along the closed 3D path ``follow``). ``steps``: Studio steps after it (arrays, slices).
    ``cuts``: the names of the solids it is a cutter of (an opening in them, an IfcOpeningElement in IFC). ``group``: the
    group it goes in (a cutter cuts only in its group)."""
    cuts = [cuts] if isinstance(cuts, str) else list(cuts) if cuts else None
    QUEUE.append(dict(op=op, name=name, meta=meta, origin=origin, xdir=xdir, pts=pts, arcs=arcs, angle=angle, depth=depth,
                      storey=storey or S00, cls=cls, predefined=predefined, mat=None if cuts else mat, steps=list(steps), cuts=cuts,
                      group=group, z=z, outline=outline, normal=normal, follow=follow, constraints=constraints or []))
    if cuts is None:
        META[name] = meta


def native(command, name, meta, args, *, cls=None, predefined=None, group=None, mat=None):
    NATIVE.append(dict(command=command, name=name, meta=meta, args=args, cls=cls, predefined=predefined, group=group, mat=mat))
    META[name] = meta


def hosted(command, name, meta, wall, args):
    """A window or a door (``command``) in the native wall named ``wall``."""
    HOSTED.append(dict(command=command, name=name, meta=meta, wall=wall, args=args))
    META[name] = meta


def tag(ids, meta):
    for k in ("System", "Zone", "Source", "Confidence", "Part"):
        if meta.get(k) is not None:
            lapin.execute("element.setParam", {"pset": PSET, "name": k, "kind": "text", "ids": ids, "value": str(meta[k])})
    lapin.execute("element.setParam", {"pset": PSET, "name": "HistoricLayer", "kind": "text", "ids": ids,
                                       "value": meta.get("layer", "present state, after the 1882–1887 restoration (UNC-008)")})


def sketch(s):
    """The reference plane of a queued solid and its profile drawn on it (and a revolve's axis)."""
    if s["op"] == "plan":
        o = [s["origin"][0], s["origin"][1], s["z"]]
        pts3 = [o, [o[0] + 1, o[1], o[2]], [o[0], o[1] + 1, o[2]]]
    else:
        o = [s["origin"][0], s["origin"][1], 0.0]
        x = s["xdir"]
        pts3 = [o, [o[0] + x[0], o[1] + x[1], 0.0], [o[0], o[1], 1.0]]
    s["view"] = lapin.execute("view.create", {"kind": "plane", "name": SKETCH + s["name"], "points": pts3})["id"]
    shape = {"type": "polyline", "pts": [list(p) for p in s["pts"]], "closed": True}
    if s["arcs"]:
        shape["bulges"] = list(s["arcs"])
    s["profile"] = lapin.execute("drafting.draw", {"viewId": s["view"], "shape": shape})["ids"][0]
    if s["constraints"]:  # sketch constraints on the profile's corners (refs vertex:i), as studio.addConstraint takes them
        lapin.execute("studio.addConstraint", {"viewId": s["view"], "constraints": [
            {**{k: v for k, v in c.items() if k != "at"}, "refs": [{"shape": s["profile"], "part": f"vertex:{i}"} for i in c["at"]]}
            for c in s["constraints"]]})
    if s["op"] == "revolve":
        vs = [p[1] for p in s["pts"]]
        s["axis"] = lapin.execute("drafting.draw", {"viewId": s["view"], "shape": {"type": "line", "a": [0, min(vs)], "b": [0, max(vs)]}})["ids"][0]


def build(label):
    """What the cell queued, made: sketches, then the solids and the native elements in one batch, then their classes,
    materials, steps, cutters, labels, windows and doors in another; the groups last."""
    t0 = time.perf_counter()
    for s in QUEUE:
        if s["op"] in ("revolve", "extrude", "plan", "follow"):
            sketch(s)
        if s["op"] == "follow":
            s["path"] = lapin.execute("studio.path3d", {"points": s["follow"], "closed": True, "name": f"TI path · {s['name']}"})["id"]
    with lapin.batch(f"{label}: solids") as b_:
        for s in QUEUE:
            if s["op"] == "revolve":
                lapin.execute("studio.revolve", {"profileId": s["profile"], "axisId": s["axis"], "angle": s["angle"], "name": s["name"], "storeyId": s["storey"]})
            elif s["op"] in ("extrude", "plan"):
                lapin.execute("studio.extrude", {"profileId": s["profile"], "depth": s["depth"], "name": s["name"], "storeyId": s["storey"]})
            elif s["op"] == "outline":
                lapin.execute("studio.extrudeNew", {"outline": s["outline"], "normal": list(s["normal"]), "distance": s["depth"], "name": s["name"], "storeyId": s["storey"]})
            elif s["op"] == "follow":
                lapin.execute("studio.followMe", {"profile": {"sketchId": s["profile"]}, "path": {"id": s["path"]}, "upright": True,
                                                  "name": s["name"], "storeyId": s["storey"]})
        for n in NATIVE:
            lapin.execute(n["command"], n["args"])
    results = iter(b_.results)
    for s in QUEUE:
        s["id"] = next(results)["id"]
        made[s["name"]] = s["id"]
    for n in NATIVE:
        n["id"] = next(results)["id"]
        made[n["name"]] = n["id"]
    with lapin.batch(f"{label}: classes, materials, steps, labels") as b2:
        for s in QUEUE:
            if s["cls"]:
                lapin.execute("studio.setClass", {"id": s["id"], "class": s["cls"], **({"predefinedType": s["predefined"]} if s["predefined"] else {})})
            if s["mat"]:
                lapin.execute("element.update", {"id": s["id"], "attrs": {"material": s["mat"]}})
            for f in s["steps"]:
                lapin.execute("studio.addFeature", {"id": s["id"], "feature": f})
            if s["cuts"]:
                lapin.execute("studio.setCutter", {"ids": [s["id"]], "cutter": True, "cutOnly": [made[c] for c in s["cuts"]]})
                tag([s["id"]], {**s["meta"], "Part": "opening"})
            else:
                tag([s["id"]], s["meta"])
        for n in NATIVE:
            lapin.execute("element.rename", {"id": n["id"], "name": n["name"]})
            if n["cls"]:
                lapin.execute("studio.setClass", {"id": n["id"], "class": n["cls"], **({"predefinedType": n["predefined"]} if n["predefined"] else {})})
            if n["mat"]:
                lapin.execute("element.update", {"id": n["id"], "attrs": {"material": n["mat"]}})
            tag([n["id"]], n["meta"])
        for w in HOSTED:
            lapin.execute(w["command"], {"wallId": made[w["wall"]], **w["args"]})
    if HOSTED:
        results = iter(b2.results[len(b2.results) - len(HOSTED):])
        with lapin.batch(f"{label}: windows and doors named"):
            for w in HOSTED:
                w["id"] = next(results)["id"]
                made[w["name"]] = w["id"]
                lapin.execute("element.rename", {"id": w["id"], "name": w["name"]})
                tag([w["id"]], w["meta"])
    # the groups: a cutter cuts only in its group, so each group holds its hosts and their cutters
    members: dict[str, list[str]] = {}
    for s in QUEUE:
        if s["group"]:
            members.setdefault(s["group"], []).append(s["id"])
    for n in NATIVE:
        if n["group"]:
            members.setdefault(n["group"], []).append(n["id"])
    for g, ids in members.items():
        if g in GROUPS:
            lapin.execute("group.add", {"id": GROUPS[g], "ids": ids})
        else:
            GROUPS[g] = lapin.execute("group.create", {"name": g, "ids": ids})["id"]
    count = len(QUEUE) + len(NATIVE) + len(HOSTED)
    dt = time.perf_counter() - t0
    # the stage's bodies asked for (so their building is counted here, not in a later stage), their triangles counted
    ids = [x["id"] for x in (*QUEUE, *NATIVE, *HOSTED) if x.get("id")]
    tri = 0
    for i in range(0, len(ids), 20):
        for el in lapin.query("element.bodies", {"ids": ids[i:i + 20]})["elements"]:
            tri += sum(len(f["outer"]) - 2 + 2 * len(f.get("holes", [])) for p_ in el["parts"] for f in p_["faces"])
    dg = time.perf_counter() - t0 - dt
    mem = (lapin.call("session.memory", {}) or {}).get("workingSetBytes", 0) / 2 ** 20
    print(f"{label}: {count} elements in {dt:.1f} s, their bodies {dg:.1f} s, {tri:,} triangles; the engine at {mem:.0f} MB.")
    LOG.append(dict(stage=label, elements=count, seconds=round(dt + dg, 2), triangles=tri, memory=round(mem)))
    QUEUE.clear()
    NATIVE.clear()
    HOSTED.clear()


def vplane_xdir(normal):
    """The plane's u direction for which xdir × up is ``normal`` (the extrusion's direction)."""
    return (-normal[1], normal[0])


print(f"Bays {bay:.2f} m square, great arches springing at {z_spring:.2f} m; the altar apse centred at x = {cx_alt:.3f} m "
      f"(inside radius {r_alt:.3f} m, facets {2 * R_alt * math.sin(math.radians(half)):.2f} m); the lateral apses' inside radius "
      f"{r_lat:.3f} m (facets {2 * R_lat * math.sin(math.radians(half)):.2f} m); the perimeter {PERIMETER_LENGTH:.1f} m round "
      f"{len(PERIMETER)} corners.")

# %% [markdown] id="p2"
# ## 2. S01: the place, the grid and the levels
#
# The project, the site and the building named as `building_hierarchy.md` gives them; the project's base point at the
# church's place (DIM-001, DIM-002) with true north turned so that +x, the liturgical axis, points 68° east of north
# (DIM-003). Lapin keeps the angle from the project's north (+y) to true north, counter-clockwise: 68° − 90° = −22°.
# The grid `TI_GRID`: the transverse axes X01–X07 and the longitudinal ones Y01–Y09 (`coordinate_system_proposal.md`
# §3); the six storeys L00–L05 were set in the preparation.

# %% id="site"
t_stage = time.perf_counter()
for cls, name in (("IfcProject", "TREI_IERARHI_IASI — Biserica Sfinții Trei Ierarhi"),
                  ("IfcSite", "Mănăstirea Sfinții Trei Ierarhi (Bd. Ștefan cel Mare nr. 28, Iași)"),
                  ("IfcBuilding", "Biserica Sfinții Trei Ierarhi (1637–1639 / 1882–1904)")):
    for e in lapin.model.of(cls):
        lapin.execute("element.rename", {"id": e.id, "name": name})
north_angle = axis_azimuth - 90
lapin.execute("project.location", {"base": {"latitude": latitude, "longitude": longitude, "northAngle": north_angle}})
GRID_X = [("X01", X01), ("X02", X02), ("X03", X03), ("X04", X04), ("X05", 0.0), ("X06", X06), ("X07", X07)]
GRID_Y = [("Y01", -triconch_width / 2), ("Y02", -y_out), ("Y03", -y_in), ("Y04", -pillar_y), ("Y05", 0.0),
          ("Y06", pillar_y), ("Y07", y_in), ("Y08", y_out), ("Y09", triconch_width / 2)]
ext = 2.5
with lapin.batch("S01: the grid"):
    for t_, x in GRID_X:
        lapin.execute("drafting.addAxis", {"x1": x, "y1": -triconch_width / 2 - ext, "x2": x, "y2": triconch_width / 2 + ext, "tag": t_})
    for t_, y in GRID_Y:
        lapin.execute("drafting.addAxis", {"x1": X01 - ext, "y1": y, "x2": X07 + ext, "y2": y, "tag": t_})
grid = lapin.model.of("IfcGrid")[0]
lapin.execute("element.rename", {"id": grid.id, "name": "TI_GRID"})
tag([grid.id], M("S01", "ZONE-SITE", "coordinate_system_proposal §3; DIM-003..DIM-006; UNC-001; UNC-003", "B", "grid"))
META["TI_GRID"] = M("S01", "ZONE-SITE", "", "B", "grid")
made["TI_GRID"] = grid.id
loc = lapin.query("project.location", {})
print(f"Location: {loc.get('base')}; {len(GRID_X)} + {len(GRID_Y)} axes; storeys {', '.join(n for n, _ in STOREY_NAMES)}.")
LOG.append(dict(stage="S01 site, grid, levels", elements=1, seconds=round(time.perf_counter() - t_stage, 2)))

# %% [markdown] id="p3"
# ## 3. S02: the walls, the apses, the niches and the floor
#
# The rectangular body, 10 m wide (DIM-005) with walls 1.20 m thick (UNC-001), in four compartments along x
# (`coordinate_system_proposal.md` §2): the narrowed porch (pridvor, X01–X02), the pronaos (X02–X04) under the second
# tower, the naos (X04–X06) under the main tower with its two lateral apses, and the altar (X06–X07). The straight walls
# are native walls; the wall between porch and pronaos has its door (estimate).
#
# The three apses are semicircular inside and polygonal outside (DIM-011; five facets seen on the altar apse, photo 04),
# 1.05 m thick in the middle of a facet (UNC-001). Each is one Studio solid: its outline a closed polyline with one arc
# (the half circle inside), extruded to the cornice and classed `IfcWall`. The altar apse's two end corners are flush
# with the body's faces; its outside apothem reaches the east end X07 (30.50 m in all, DIM-004). The lateral apses are
# centred on the naos's inner faces, their outside reaching half the triconch width, 13.00 m (DIM-006): with 1.20 m walls
# that leaves them 1.65 m inside, a shallow apse (see DIMENSIONS.md).
#
# The pronaos's side walls are Studio solids too, so that the funerary niches (SRC-003, SRC-004) can be cut into them:
# a cutter cuts Studio solids, not native walls (FINDINGS.md). The floor is one native slab under the whole outline.

# %% id="walls"
STAGE_T.append(time.perf_counter())
wt = wall_type("TI masonry wall 1.20", t_wall)
wt_porch = wall_type("TI porch wall 1.00", t_porch_wall)
yc = y_out - t_wall / 2  # the side walls' centrelines
xw = X01 + t_wall / 2
xp = X02 - t_porch_wall / 2
S2 = lambda zone, part, src="DIM-004; DIM-005; DIM-009; UNC-001; UNC-003", conf="estimate": M("S02", zone, src, conf, part)
for name, zone, a, b_ in [
    ("West wall", "ZONE-PRIDVOR", (xw, -yc), (xw, yc)),
    ("Porch wall north", "ZONE-PRIDVOR", (xw, yc), (X02, yc)),
    ("Porch wall south", "ZONE-PRIDVOR", (X02, -yc), (xw, -yc)),
    ("Naos wall north, west", "ZONE-NAOS", (X04, yc), (-R_lat, yc)),
    ("Naos wall south, west", "ZONE-NAOS", (-R_lat, -yc), (X04, -yc)),
    ("Altar wall north", "ZONE-ALTAR", (R_lat, yc), (cx_alt, yc)),
    ("Altar wall south", "ZONE-ALTAR", (cx_alt, -yc), (R_lat, -yc)),
]:
    native("architecture.addWall", name, S2(zone, "wall"), {"typeId": wt, "x1": a[0], "y1": a[1], "x2": b_[0], "y2": b_[1], "height": L02, "storeyId": S00})
native("architecture.addWall", "Wall between porch and pronaos", S2("ZONE-PRIDVOR", "wall", "SRC-003; UNC-003"),
       {"typeId": wt_porch, "x1": xp, "y1": -yc, "x2": xp, "y2": yc, "height": L02, "storeyId": S00})
inner_door = lapin.execute("architecture.createJoineryType", {"spec": {
    "kind": "door", "name": "TI pronaos door", "mark": "D2", "width": 1.6, "height": 3.0, "sillHeight": 0,
    "frame": {"depth": 0.16, "width": 0.12, "mullion": 0.08, "transom": 0.08, "offset": 0},
    "sash": {"width": 0.12, "depth": 0.08, "leafThickness": 0.08, "glassThickness": 0.02},
    "columns": [1, 1], "rows": [1], "panels": [{"col": i, "row": 0, "operation": "swing-left" if i == 0 else "swing-right", "colSpan": 1, "rowSpan": 1, "glazed": False} for i in range(2)],
    "board": {"interior": 0, "exterior": 0}, "threshold": 0.04, "colors": {"frame": "#4a3420", "glass": "#9fb9c2", "leaf": "#5a3d24"},
    "isExternal": False, "isDoor": True, "lintel": NO_LINTEL, "shape": {"kind": "round"}}})["id"]
hosted("architecture.addDoor", "Door between porch and pronaos", S2("ZONE-PRIDVOR", "door", "UNC-005"), "Wall between porch and pronaos",
       {"typeId": inner_door, "along": yc})
# the pronaos's side walls: Studio solids, so the niches can be cut into them
for sy, side in ((1, "north"), (-1, "south")):
    pts = [(X02, sy * y_in), (X04, sy * y_in), (X04, sy * y_out), (X02, sy * y_out)]
    solid("plan", f"Pronaos wall {side}", S2("ZONE-PRONAOS", "wall"), (0, 0), (1, 0), pts, depth=L02, cls="IfcWall",
          predefined="SOLIDWALL", group="Facade")
    # two funerary niches each side (SRC-003, SRC-004: the tombs of Vasile Lupu's family, Dimitrie Cantemir, Alexandru Ioan Cuza)
    for k, x in enumerate((X03 - (X04 - X02) / 4, X03 + (X04 - X02) / 4)):
        n = (0, sy)
        w2, ht = niche_w / 2, niche_h
        prof = [(-w2, 0.30), (w2, 0.30), (w2, 0.30 + ht - w2), (-w2, 0.30 + ht - w2)]
        solid("extrude", f"Pronaos wall {side}, niche {k + 1}", M("S02", "ZONE-PRONAOS", "SRC-003; SRC-004; UNC-005", "estimate", "niche"),
              (x, sy * (y_in - 0.05)), vplane_xdir(n), prof, [0, 0, bulge(180), 0], depth=niche_d + 0.05, cuts=f"Pronaos wall {side}", group="Facade")
# the apses
for sy, side in ((1, "North"), (-1, "South")):
    pts, arcs = lateral_outline(sy)
    solid("plan", f"{side} apse wall", S2("ZONE-NAOS", "apse wall", "DIM-006; DIM-011; UNC-001"), (0, 0), (1, 0), pts, arcs, depth=L02,
          cls="IfcWall", predefined="SOLIDWALL", group="Facade")
pts, arcs = altar_outline()
solid("plan", "Altar apse wall", S2("ZONE-ALTAR", "apse wall", "DIM-004; DIM-011; DIM-022; UNC-001; photo 04"), (0, 0), (1, 0), pts, arcs,
      depth=L02, cls="IfcWall", predefined="SOLIDWALL", group="Facade")
# the floor: one marble slab under the whole outline
remove_named("IfcSlabType", "TI marble floor")
floor = lapin.execute("architecture.createSlabType", {"name": "TI marble floor", "layers": [{"material": MARBLE, "thickness": 0.30, "core": True}]})["id"]
native("architecture.addSlab", "Church floor", M("S02", "ZONE-NAOS", "SRC-004", "estimate", "floor"),
       {"typeId": floor, "points": [list(p) for p in PERIMETER], "storeyId": S00})
build("S02 walls, apses, niches, floor")

# %% [markdown] id="p4"
# ## 4. S03: the stepped Gothic buttresses
#
# Slender buttresses in steps, of Transylvanian Gothic descent (SRC-001, photo 10), at the west corners, at the porch's
# and the pronaos's ends, flanking the lateral apses and where the altar apse meets the body (UNC-004). Each is a side
# profile (three set-backs with sloped weatherings: under the median belt, at two thirds of the height, under the
# cornice) extruded by its width, `IfcWall` (a buttress: IFC has no class of its own for it), 0.90 m wide and standing
# 1.20 m out at its foot (UNC-004: 0.85–1.00 m by 1.10–1.40 m, in 2–3 set-backs).

# %% id="buttresses"
STAGE_T.append(time.perf_counter())
P1, P2, P3 = buttress_proj, buttress_proj * 0.70, buttress_proj * 0.42
z1, z2, z3 = belt_low - 0.35, (belt_high + cornice_low) / 2, cornice_low - 0.45
slope = 0.35  # each weathering's rise
BUTTRESS_PROFILE = [(-0.10, 0.0), (P1, 0.0), (P1, z1), (P2, z1 + slope), (P2, z2), (P3, z2 + slope), (P3, z3),
                    (-0.10, z3 + (P3 + 0.10) * 1.2)]
BUTTRESSES = []  # (name, foot on the wall's face, outward normal)
for sy, side in ((1, "north"), (-1, "south")):
    BUTTRESSES += [(f"Buttress, west corner {side}, west face", (X01, sy * (y_out - buttress_w / 2 - 0.05)), (-1, 0)),
                   (f"Buttress, west corner {side}, {side} face", (X01 + buttress_w / 2 + 0.05, sy * y_out), (0, sy)),
                   (f"Buttress, porch and pronaos, {side}", (X02, sy * y_out), (0, sy)),
                   (f"Buttress, pronaos and naos, {side}", (X04, sy * y_out), (0, sy)),
                   (f"Buttress, {side} apse, west", (-R_lat - buttress_w / 2 - 0.10, sy * y_out), (0, sy)),
                   (f"Buttress, {side} apse, east", (R_lat + buttress_w / 2 + 0.10, sy * y_out), (0, sy)),
                   (f"Buttress, altar apse, {side}", (cx_alt + buttress_w / 2 + 0.05, sy * y_out), (0, sy))]
for name, foot, n in BUTTRESSES:
    t_cw = (n[1], -n[0])  # the extrusion's direction: xdir × up
    origin = at(foot, t_cw, -buttress_w / 2)
    zone = "ZONE-PRIDVOR" if foot[0] < X02 + 0.5 else "ZONE-PRONAOS" if foot[0] <= X04 else "ZONE-ALTAR" if foot[0] > R_lat + 1 else "ZONE-NAOS"
    solid("extrude", name, M("S03", "ZONE-FACADE-LACE", f"UNC-004; SRC-001; photo 10 ({zone})", "estimate", "buttress"), origin, n,
          BUTTRESS_PROFILE, depth=buttress_w, cls="IfcWall", predefined="USERDEFINED")
build("S03 buttresses")

# %% [markdown] id="p5"
# ## 5. S04: the two pillars and the three arches between pronaos and naos
#
# Lecomte du Noüy replaced the solid wall between pronaos and naos by three arches on two pillars with square capitals
# (DIM-012, DIM-013, SRC-003). The pillars stand on the axis X04 at y = ±1.30 m (grid Y04, Y06): native `IfcColumn`s,
# each with its capital, a part lofted from the shaft's square to the abacus's. The arcade is one profile on the plane
# of X04 (its three semicircular arches cut out of it) extruded by the pillars' depth; its springing line is held by
# sketch constraints (the first corner fixed, every springing corner level with it, each span a horizontal distance),
# as the Hagia Sophia example does. Above it the naos's west vault opens to the pronaos (UNC-008: the wall is gone).

# %% id="pillars"
STAGE_T.append(time.perf_counter())
remove_named("IfcColumnType", "TI pillar")
pillar = lapin.execute("structure.createColumnType", {"name": "TI pillar", "height": pillar_h, "material": MATERIAL_NAME[STONE],
                                                     "section": {"kind": "rectangle", "width": pillar_size, "depth": pillar_size}})["id"]
a0, a1 = pillar_size / 2, capital_w / 2
capital = part_type("TI pillar capital", [
    {"name": "Bell", "op": "loft", "plane": "xy", "points": [[-a0, -a0], [a0, -a0], [a0, a0], [-a0, a0]], "smooth": False,
     "profiles": [{"points": [[-a1, -a1], [a1, -a1], [a1, a1], [-a1, a1]], "plane": "xy", "offset": [0, 0, capital_h - 0.12]}]},
    {"name": "Abacus", "plane": "xy", "points": [[-a1, -a1], [a1, -a1], [a1, a1], [-a1, a1]], "depth": 0.12, "offset": [0, 0, capital_h - 0.12], "mode": "join"}])
S4 = lambda part, src: M("S04", "ZONE-PRONAOS", src, "A" if part in ("pillar",) else "estimate", part)
for sy, side in ((1, "north"), (-1, "south")):
    native("structure.addColumn", f"Pillar {side}", S4("pillar", "DIM-013; SRC-003; grid Y04/Y06 (position A, section estimate)"),
           {"typeId": pillar, "x": X04, "y": sy * pillar_y, "storeyId": S00})
    native("studio.placePart", f"Pillar {side}, capital", S4("capital", "DIM-012; DIM-013; photo 19"),
           {"typeId": capital, "at": [X04, sy * pillar_y], "z": pillar_h, "storeyId": S00}, cls="IfcColumn", predefined="USERDEFINED", mat=STONE)
z_as = pillar_h + capital_h  # where the three arches spring: the abaci's top
ends = [(-y_in, -pillar_y - a1), (-pillar_y + a1, pillar_y - a1), (pillar_y + a1, y_in)]
pts, arcs = [(ends[0][0], z_as)], []
for u0, u1 in ends:
    if abs(pts[-1][0] - u0) > 1e-9:
        arcs.append(0)
        pts.append((u0, z_as))
    arcs.append(bulge(180, ccw=False))
    pts.append((u1, z_as))
nb = len(pts)
pts += [(pts[-1][0], z_spring), (pts[0][0], z_spring)]
arcs += [0, 0, 0]
cons = [{"kind": "fix", "at": [0]}] + [{"kind": "horizontal", "at": [0, i]} for i in range(1, nb)] + \
       [{"kind": "distanceX", "at": [i, i + 1], "value": pts[i + 1][0] - pts[i][0]} for i in range(nb - 1)]
solid("extrude", "Arcade between pronaos and naos", S4("arcade", "DIM-012; SRC-003; UNC-008"), (X04 - pillar_size / 2, 0), (0, 1), pts, arcs,
      depth=pillar_size, cls="IfcWall", predefined="USERDEFINED", constraints=cons)
ARCADE = dict(host="Arcade between pronaos and naos", arches=3, z=z_as, origin=(X04 - pillar_size / 2, 0), xdir=(0, 1),
              supports=["Naos wall south, west", "Pillar south, capital", "Pillar north, capital", "Naos wall north, west"])
build("S04 pillars and arcade")
print(f"The arches spring at {z_as:.2f} m; spans {', '.join(f'{u1 - u0:.2f}' for u0, u1 in ends)} m.")

# %% [markdown] id="p6"
# ## 6. S05: the Moldavian vaulting
#
# Under each tower (the naos's at X05, the pronaos's at X03) the square bay, 7.60 m inside, is brought to the drum's
# circle in steps (Gheorghe Balș, SRC-006; photo 20):
#
# 1. four great arches on the bay's sides, springing so that their crowns reach the cornice level L02; in the naos the
#    west and east ones are barrel vaults (toward the pillars and toward the altar), north and south they stand proud of
#    the walls over the lateral apses;
# 2. four spherical pendentives between them, up to the circle through the great arches' crowns (one sphere through the
#    bay's corners: a revolved profile sliced by the two arches' planes);
# 3. four oblique arches (DIM-016) on a square turned 45° whose corners are those crowns: one arch arrayed round the axis;
# 4. eight oblique arches (DIM-017) above them, on an octagon round the drum: one arch arrayed eight times;
# 5. the cylindrical drum inside, closed by its dome.
#
# The masonry of the tower's base is one solid over the bay; the steps of the void inside it (the turned square, the
# octagon, the drum and its dome) are cutters in the tower's group, so the arches stand in the void against its faces
# and the masonry's underside shows between them. The lateral apses and the altar apse are closed by conches (quarter
# spheres, revolved), the porch by a barrel vault.

# %% id="vaults"
STAGE_T.append(time.perf_counter())
d1 = b / math.sqrt(2)  # the oblique arches' square: its inradius (its corners on the great arches' crowns)
z1c = L02 + d1  # their crowns
z1t = z1c + 0.30  # their top: the void's step
d2 = drum_r_in + t_oblique2  # the upper arches' octagon: its inradius (their inner faces on the drum's)
L2 = d2 * math.tan(math.radians(22.5))  # half an octagon's side: the upper arches' radius
z2c = z1t + L2
z2t = z2c + 0.25
TOWERS = [("Main tower", 0.0, 0.0, "ZONE-NAOS"), ("Pronaos tower", X03, tower2_drop, "ZONE-PRONAOS")]
Rp = b * math.sqrt(2)  # the pendentives' sphere: through the bay's corners at the springing
Ro = Rp + t_pendentive
u2 = math.sqrt(Ro * Ro - b * b)
S5 = lambda zone, part, src="DIM-016; DIM-017; SRC-006; photo 20", conf="A": M("S05", zone, src, conf, part)
VAULT_PROXY = dict(cls="IfcBuildingElementProxy", predefined="USERDEFINED", mat=STONE)
for tower, cx, drop, zone in TOWERS:
    # the great arches north and south, proud of the walls
    for sy, side in ((1, "north"), (-1, "south")):
        solid("extrude", f"{tower} bay, great arch {side}", S5(zone, "great arch", "SRC-006; UNC-002", "estimate"), (cx, sy * y_in), (sy, 0),
              [(-b, z_spring), (-b, L02), (b, L02), (b, z_spring)], [0, 0, 0, bulge(180)], depth=t_great_arch, cls="IfcMember", predefined="USERDEFINED")
    # the pendentives: one sphere through the bay's corners, sliced by the great arches' planes
    pts = [(Rp, z_spring), (b, L02), (u2, L02), (Ro, z_spring)]
    arcs = [bulge(45), 0, bulge(math.degrees(math.asin(b / Ro)), ccw=False), 0]
    for k, corner in enumerate(("NE", "NW", "SW", "SE")):
        sx, sy = (1 if corner[1] == "E" else -1), (1 if corner[0] == "N" else -1)
        trim = [{"op": "slice", "point": [cx + n_[0] * b, n_[1] * b, 0], "normal": list(n_), "keep": "back"} for n_ in ((sx, 0, 0), (0, sy, 0))]
        solid("revolve", f"{tower} bay, pendentive {corner}", S5(zone, "pendentive", "SRC-006; photo 20", "A"), (cx, 0), rotate((1, 0), 90 * k),
              pts, arcs, angle=90, steps=trim, **VAULT_PROXY)
    # the four oblique arches on the turned square, one arched profile arrayed round the axis; each runs a little past the
    # square's corner into the next one (copies that only touch along an edge would join into a body that is not closed)
    ov, ov2 = 0.02, 0.02
    sp = 0.05  # and springs 5 cm in from it: two arches' intrados meeting in one point would leave the body open there
    nrm = (-math.sqrt(0.5), -math.sqrt(0.5))  # the first one's plane faces the axis from the north-east
    mid = (cx + b / 2, b / 2)
    solid("extrude", f"{tower} bay, oblique arches (4)", S5(zone, "oblique arch, lower", "DIM-016; SRC-006; photo 20"), mid, vplane_xdir(nrm),
          [(-d1 - ov, z1t), (-d1 - ov, L02), (-d1 + sp, L02), (d1 - sp, L02), (d1 + ov, L02), (d1 + ov, z1t)], [0, 0, bulge(180, ccw=False), 0, 0, 0],
          depth=t_oblique, steps=[polar(4, 360, (cx, 0))],
          cls="IfcMember", predefined="USERDEFINED", group=f"{tower} masonry")
    # the eight upper oblique arches on the octagon
    solid("extrude", f"{tower} bay, oblique arches (8)", S5(zone, "oblique arch, upper", "DIM-017; SRC-006; photo 20"), (cx + d2, 0), vplane_xdir((-1, 0)),
          [(-L2 - ov2, z2t), (-L2 - ov2, z1t), (-L2 + sp, z1t), (L2 - sp, z1t), (L2 + ov2, z1t), (L2 + ov2, z2t)], [0, 0, bulge(180, ccw=False), 0, 0, 0],
          depth=t_oblique2, steps=[polar(8, 360, (cx, 0))],
          cls="IfcMember", predefined="USERDEFINED", group=f"{tower} masonry")
    # the tower's base over the bay (its masonry), and the void's steps cut out of it
    tb = tower_base / 2
    solid("plan", f"{tower}, square base", M("S06", "ZONE-TOWERS", "DIM-014; UNC-002", "estimate", "tower base"), (0, 0), (1, 0),
          [(cx - tb, -tb), (cx + tb, -tb), (cx + tb, tb), (cx - tb, tb)], z=L02, depth=base_top - drop - L02, storey=S02,
          cls="IfcWall", predefined="USERDEFINED", group=f"{tower} masonry")
    sq = [[cx + d1 * math.sqrt(2) * math.cos(math.radians(a)), d1 * math.sqrt(2) * math.sin(math.radians(a)), L02 - 0.01] for a in (0, 90, 180, 270)]
    solid("outline", f"{tower}, void of the oblique arches", S5(zone, "void"), None, None, outline=sq, normal=(0, 0, 1), depth=z1t - L02 + 0.01,
          storey=S02, cuts=f"{tower}, square base", group=f"{tower} masonry")
    ro = d2 / math.cos(math.radians(22.5))
    octo = [[cx + ro * math.cos(math.radians(22.5 + 45 * k)), ro * math.sin(math.radians(22.5 + 45 * k)), z1t - 0.01] for k in range(8)]
    solid("outline", f"{tower}, void of the upper arches", S5(zone, "void"), None, None, outline=octo, normal=(0, 0, 1), depth=z2t - z1t + 0.01,
          storey=S02, cuts=f"{tower}, square base", group=f"{tower} masonry")
build("S05 vaults: great arches, pendentives, oblique arches, tower bases")

# the barrel vaults and conches
STAGE_T.append(time.perf_counter())
barrel = lambda x0: dict(pts=[(-y_in, z_spring), (-y_in, L02), (y_in, L02), (y_in, z_spring)], arcs=[0, 0, 0, bulge(180)])
x_arcade_e = X04 + pillar_size / 2
solid("extrude", "Naos, west vault", S5("ZONE-NAOS", "barrel vault", "SRC-006; UNC-003; UNC-008", "estimate"), (x_arcade_e, 0), (0, 1),
      **barrel(0), depth=-b - x_arcade_e, cls="IfcBuildingElementProxy", predefined="USERDEFINED")
solid("extrude", "Naos, east vault toward the altar", S5("ZONE-ALTAR", "barrel vault", "SRC-006; UNC-003", "estimate"), (b, 0), (0, 1),
      **barrel(0), depth=cx_alt - b, cls="IfcBuildingElementProxy", predefined="USERDEFINED")
solid("extrude", "Pronaos bay, great arch west", S5("ZONE-PRONAOS", "great arch", "SRC-006; UNC-002", "estimate"), (X02, 0), (0, 1),
      **barrel(0), depth=t_great_arch, cls="IfcMember", predefined="USERDEFINED")
# the conches: each fills its apse's half circle from its springing to the cornice, a quarter sphere hollowed under it
for name, centre, r_, xdir, zs, zone, src in (
        ("Altar apse, conch", (cx_alt, 0), r_alt, (0, -1), z_spring, "ZONE-ALTAR", "DIM-011; SRC-003"),
        ("North apse, conch", (0, y_in), r_lat, (1, 0), conch_spring_lateral, "ZONE-NAOS", "DIM-011; SRC-003"),
        ("South apse, conch", (0, -y_in), r_lat, (-1, 0), conch_spring_lateral, "ZONE-NAOS", "DIM-011; SRC-003")):
    solid("revolve", name, S5(zone, "conch", src + "; springing UNC-002", "estimate"), centre, xdir,
          [(r_, zs), (r_, L02), (0, L02), (0, zs + r_)], [0, 0, 0, bulge(90, ccw=False)], angle=180, **VAULT_PROXY)
# the porch: a barrel vault across it, between the west wall and the wall to the pronaos (estimate)
xp0, xp1 = X01 + t_wall, X02 - t_porch_wall
rp = (xp1 - xp0) / 2
zp = z_spring - 0.40
solid("extrude", "Porch, barrel vault", S5("ZONE-PRIDVOR", "barrel vault", "UNC-002; UNC-003", "estimate"), ((xp0 + xp1) / 2, y_in), (1, 0),
      [(-rp, zp), (-rp, zp + rp + 0.45), (rp, zp + rp + 0.45), (rp, zp)], [0, 0, 0, bulge(180)], depth=bay,
      cls="IfcBuildingElementProxy", predefined="USERDEFINED")
build("S05 vaults: barrels and conches")
print(f"The oblique arches spring at {L02:.2f} m, crown at {z1c:.2f} m; the upper ones at {z1t:.2f} → {z2c:.2f} m; the drum inside "
      f"{2 * drum_r_in:.2f} m across from {z2t:.2f} m.")

# %% [markdown] id="p7"
# ## 7. S06: the main roof and the two towers
#
# **The roof** is one native hip roof over the whole outline of the walls, the three apses included, so the apses' roofs
# are its own hips round their polygons (photo 01: the altar apse's low polygonal roof). Its eaves are at the cornice
# level L02 (+11.20 m, UNC-002) and its pitch is worked out so that the ridge reaches DIM-008 (+15.00 m), in the
# restored roof's metal sheeting (photo 09). It is not cut round the towers' bases, which stand across its ridge
# (FINDINGS.md): inside them its deck crosses the vaults' void.
#
# **The towers** (DIM-014): the main one over the naos (X05), the second over the pronaos (X03). Each rises from its square
# base (made with the vaults, it carries them) through a stepped plinth whose plan is a 16-corner star (two squares, one
# turned 45°), to the drum: its plan a 16-corner star (DIM-015; eight points with the faces between them set back), the
# eight narrow windows in the faces (one pointed-arch cutter arrayed 8 times), a cornice; then the spire, lofted through
# octagons (a bell-cast foot, photo 08), and the cross on a gilded ball, its top at +30.00 m on the main tower (DIM-007).
# The second tower is 0.60 m lower (UNC-002: "the naos's tower slightly dominant or equal"; an estimate).

# %% id="towers"
STAGE_T.append(time.perf_counter())
# the roof: its pitch from the ridge asked
pitch = math.degrees(math.atan2(ridge - L02, y_out))
native("architecture.addRoof", "Main roof", M("S06", "ZONE-NAOS", "DIM-008; UNC-002; SRC-001; photo 09", "B", "main roof"),
       {"points": [list(p) for p in PERIMETER], "style": "traditional_basarabia", "storeyId": S01})
build("S06 main roof")
# a native roof stands on its storey's top (its elevation and height): on L01, its eaves are at L02. No rafters inside (the vaults
# and the towers' voids are under it), no gutters or snow guards. The towers' bases stand across the ridge: a roof's own
# cut-out must lie on one slope, and the roof made a Studio solid is not closed, so a cutter leaves it whole (FINDINGS.md).
# The roof stays native and whole: inside the towers' bases its deck crosses the vaults' void (a known gap).
lapin.execute("element.update", {"id": made["Main roof"], "attrs": {"pitch": round(pitch, 3), "overhang": roof_overhang, "structure": "none",
                                                                        "gutterProfile": "none", "snowGuards": "False"}})


def roof_top():
    return max(v[2] for el in lapin.query("element.bodies", {"ids": [made["Main roof"]]})["elements"] for p_ in el["parts"] for v in p_["vertices"])


# the ridge measured on the built roof (its deck and covering stand over the pitch line): the pitch set again once so that
# the ridge's top is DIM-008's
extra = roof_top() - L02 - y_out * math.tan(math.radians(pitch))
pitch = math.degrees(math.atan2(ridge - L02 - extra, y_out))
lapin.execute("element.update", {"id": made["Main roof"], "attrs": {"pitch": round(pitch, 4)}})


def octagram(a):
    """Two squares of half side a, one turned 45°, as one outline: 16 corners."""
    pts = []
    for k in range(8):
        pts.append((a * math.sqrt(2) * math.cos(math.radians(45 * k)), a * math.sqrt(2) * math.sin(math.radians(45 * k))))
        r_ = a / math.cos(math.radians(22.5))
        pts.append((r_ * math.cos(math.radians(45 * k + 22.5)), r_ * math.sin(math.radians(45 * k + 22.5))))
    return pts


def drum_star(R, recess):
    """The drum's plan: eight points on the circle R, the faces between them set back by ``recess`` at their middle."""
    pts = []
    for k in range(8):
        pts.append((R * math.cos(math.radians(45 * k)), R * math.sin(math.radians(45 * k))))
        r_ = R * math.cos(math.radians(22.5)) - recess
        pts.append((r_ * math.cos(math.radians(45 * k + 22.5)), r_ * math.sin(math.radians(45 * k + 22.5))))
    return pts


def octagon(R, z=None):
    return [[round(R * math.cos(math.radians(45 * k)), 6), round(R * math.sin(math.radians(45 * k)), 6)] for k in range(8)]


H_spire = cross_top - cross_h - L05
R0 = drum_R + spire_overhang
spire = part_type("TI spire", [{"name": "Spire", "op": "loft", "plane": "xy", "points": octagon(R0), "smooth": False, "material": ROOFING,
                                "profiles": [{"points": octagon(R0 - 0.04), "plane": "xy", "offset": [0, 0, 0.14]},
                                             {"points": octagon(R0 - 0.70), "plane": "xy", "offset": [0, 0, spire_flare + 0.14]},
                                             {"points": octagon(0.07), "plane": "xy", "offset": [0, 0, H_spire]}]}])
circle = lambda c, r_, n=12: [[round(c[0] + r_ * math.cos(2 * math.pi * i / n), 6), round(c[1] + r_ * math.sin(2 * math.pi * i / n), 6)] for i in range(n)]
ch = cross_h
cross = part_type("TI cross on its ball", [
    {"name": "Ball", "op": "revolve", "axis": "v", "plane": "xz", "material": GILT,
     "points": [[0, 0], [0.09, 0], [0.15, 0.08], [0.21, 0.22], [0.16, 0.37], [0.05, 0.45], [0, 0.45]]},
    {"name": "Neck", "op": "revolve", "axis": "v", "plane": "xz", "mode": "join", "points": [[0, 0.44], [0.04, 0.44], [0.04, 0.62], [0, 0.62]]},
    {"name": "Upright", "plane": "xz", "mode": "join", "points": [[-0.04, 0.60], [0.04, 0.60], [0.04, ch], [-0.04, ch]], "depth": 0.08, "offset": [0, -0.04, 0]},
    {"name": "Arms", "plane": "xz", "mode": "join", "points": [[-0.30, ch - 0.44], [0.30, ch - 0.44], [0.30, ch - 0.36], [-0.30, ch - 0.36]], "depth": 0.08, "offset": [0, -0.04, 0]},
    {"name": "Ring", "op": "revolve", "axis": "v", "plane": "xy", "mode": "join", "points": circle((0.17, 0), 0.018), "offset": [0, 0, ch - 0.40],
     "rotate": [90, 0, 0], "origin": [0, 0, ch - 0.40]}])


def window_part(name, w, h_, frame=0.07, depth=0.10):
    """A pointed window (IfcWindow): its frame round the glass, both following the pointed arch; x across, y through the wall."""
    outer, inner = pointed_points(w, h_), pointed_points(w - 2 * frame, h_ - 2 * frame, frame)
    return part_type(name, [{"name": "Frame", "plane": "xz", "points": outer, "holes": [inner], "depth": depth, "offset": [0, -depth / 2, 0], "material": OAK},
                            {"name": "Glass", "plane": "xz", "points": inner, "depth": 0.02, "offset": [0, -0.01, 0], "material": GLASS}])


def stone_frame_part(name, w, h_):
    """The Gothic stone frame round a window on the facade (photo 11): a rectangular frame standing out of the wall round the
    pointed opening, a sill, and a small cornice over it; y out of the wall."""
    W2, top = w / 2 + 0.30, h_ + 0.30
    return part_type(name, [
        {"name": "Frame", "plane": "xz", "points": [[-W2, -0.12], [W2, -0.12], [W2, top], [-W2, top]], "holes": [pointed_points(w + 0.04, h_ + 0.02, -0.01)],
         "depth": 0.16, "offset": [0, -0.04, 0], "material": STONE},
        {"name": "Inner moulding", "plane": "xz", "points": pointed_points(w + 0.20, h_ + 0.12, -0.06), "holes": [pointed_points(w + 0.04, h_ + 0.02, -0.01)],
         "depth": 0.06, "offset": [0, 0.12, 0], "mode": "join"},
        {"name": "Cornice", "plane": "xz", "points": [[-W2 - 0.10, top], [W2 + 0.10, top], [W2 + 0.04, top + 0.18], [-W2 - 0.04, top + 0.18]],
         "depth": 0.28, "offset": [0, -0.04, 0], "mode": "join"},
        {"name": "Sill", "plane": "xz", "points": [[-W2 - 0.06, -0.22], [W2 + 0.06, -0.22], [W2 + 0.06, -0.12], [-W2 - 0.06, -0.12]],
         "depth": 0.24, "offset": [0, -0.04, 0], "mode": "join"}])


TOWER_WIN = window_part("TI tower window", tower_win_w, tower_win_h)
S6 = lambda part, src, conf="estimate", zone="ZONE-TOWERS": M("S06", zone, src, conf, part)
S7 = lambda part, zone, src, conf="estimate": M("S07", zone, src, conf, part)
for tower, cx, drop, zone in TOWERS:
    g = f"{tower} masonry"
    zb = base_top - drop  # the base's top
    zd0, zd1 = L04 - drop, L05 - drop  # the drum
    for k, (a_, z0, z1_) in enumerate(((2.75, zb, zb + 0.45), (2.45, zb + 0.45, zd0))):
        solid("plan", f"{tower}, star plinth {k + 1}", S6("star plinth", "DIM-015; UNC-002; photo 07, 08"), (cx, 0), (1, 0), octagram(a_), z=z0,
              depth=z1_ - z0, storey=S03, cls="IfcWall", predefined="USERDEFINED", group=g)
    solid("plan", f"{tower}, drum", S6("drum", "DIM-015; UNC-006; photo 08", "A"), (cx, 0), (1, 0), drum_star(drum_R, drum_recess), z=zd0,
          depth=zd1 - 0.30 - zd0, storey=S04, cls="IfcWall", predefined="USERDEFINED", group=g)
    solid("plan", f"{tower}, drum cornice", S6("drum cornice", "UNC-002; photo 08"), (cx, 0), (1, 0), [tuple(p) for p in octagon(drum_R + 0.30)],
          z=zd1 - 0.30, depth=0.30, storey=S04, cls="IfcCovering", predefined="MOLDING", group=g)
    # the drum and its dome inside: one revolved cutter through the base, the plinths and the drum
    zds = zd1 - 0.65 - drum_r_in
    solid("revolve", f"{tower}, drum and dome inside", S5(zone, "void", "UNC-006; photo 20"), (cx, 0), (1, 0),
          [(0, z2t - 0.01), (drum_r_in, z2t - 0.01), (drum_r_in, zds), (0, zds + drum_r_in)], [0, 0, bulge(90), 0],
          storey=S02, cuts=[f"{tower}, square base", f"{tower}, star plinth 1", f"{tower}, star plinth 2", f"{tower}, drum"], group=g)
    # the eight windows: one pointed-arch cutter in the middle of a face, arrayed round the axis
    a_ = 22.5
    n_ = (math.cos(math.radians(a_)), math.sin(math.radians(a_)))
    wp, wa = pointed(tower_win_w, tower_win_h, zd0 + tower_win_sill)
    solid("extrude", f"{tower}, window openings (8)", S7("opening", "ZONE-TOWERS", "DIM-014; UNC-005"), at((cx, 0), n_, drum_r_in - 0.2), vplane_xdir(n_),
          wp, wa, depth=drum_R - drum_r_in + 0.6, steps=[polar(8, 360, (cx, 0))], storey=S04, cuts=f"{tower}, drum", group=g)
    r_face = (drum_r_in + drum_R * math.cos(math.radians(22.5)) - drum_recess) / 2
    for k in range(8):
        ang = a_ + 45 * k
        nk = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
        p_ = at((cx, 0), nk, r_face)
        native("studio.placePart", f"{tower}, window {k + 1}", S7("tower window", "ZONE-TOWERS", "UNC-005; photo 08"),
               {"typeId": TOWER_WIN, "at": list(p_), "z": zd0 + tower_win_sill - ELEV[S04], "rotation": ang + 90, "storeyId": S04}, cls="IfcWindow")
    native("studio.placePart", f"{tower}, spire", S6("spire", "DIM-007; UNC-002; SRC-001; photo 08"),
           {"typeId": spire, "at": [cx, 0], "z": zd1 - ELEV[S05], "storeyId": S05}, cls="IfcRoof", predefined="PAVILION_ROOF", mat=ROOFING)
    native("studio.placePart", f"{tower}, cross", S6("cross", "DIM-007" if drop == 0 else "DIM-007; UNC-002", "B" if drop == 0 else "estimate"),
           {"typeId": cross, "at": [cx, 0], "z": cross_top - drop - cross_h - ELEV[S05], "storeyId": S05}, cls="IfcBuildingElementProxy",
           predefined="USERDEFINED", mat=GILT)
build("S06 towers")
print(f"Roof pitch {pitch:.1f}° for a ridge at {ridge:.2f} m; spires {H_spire:.2f} m high; the main cross's top at {cross_top:.2f} m, "
      f"the pronaos tower's at {cross_top - tower2_drop:.2f} m.")

# %% [markdown] id="p8"
# ## 8. S07: the windows and the doors
#
# Three narrow windows in each apse (DIM-018), 0.70 × 2.60 m with a pointed head (UNC-005), in the three middle facets,
# below the median belt (photo 01, 12): in the apses' Studio walls they are one cutter arrayed round the apse (an
# `IfcOpeningElement`), a window part (`IfcWindow`) in each and a Gothic stone frame (`IfcCovering`, photo 11) on the
# facade. The pronaos's tall windows north and south are made the same way in its Studio walls. In the native walls, the
# porch's two side doors (DIM-019, 1.40 × 2.50 m, rectangular in stone frames, photo 13–14), the windows over them, the
# west window and one each side of the naos are native windows and doors of pointed (or rectangular) types with their
# surrounds. All sizes are UNC-005's recommendations; where the windows of the porch, pronaos and naos are is an estimate
# from the photos.

# %% id="openings"
STAGE_T.append(time.perf_counter())
APSE_WIN = window_part("TI apse window", apse_win_w, apse_win_h)
APSE_FRAME = stone_frame_part("TI Gothic window frame, apse", apse_win_w, apse_win_h)
UPPER_WIN = window_part("TI pronaos window", upper_win_w, upper_win_h)
UPPER_FRAME = stone_frame_part("TI Gothic window frame, pronaos", upper_win_w, upper_win_h)
FACADE_CUTTERS: list[str] = []  # every opening's cutter in the facade's group: they cut the registers too (section 9)


def facing(n):
    """A placed part's turn so that its y points along n (out of the wall)."""
    return math.degrees(math.atan2(-n[0], n[1]))


APSES = [("Altar apse", "Altar apse wall", (cx_alt, 0), a_alt, r_alt, -90, "ZONE-ALTAR"),
         ("North apse", "North apse wall", (0, y_in), a_lat, r_lat, 0, "ZONE-NAOS"),
         ("South apse", "South apse wall", (0, -y_in), a_lat, r_lat, -180, "ZONE-NAOS")]
for apse, host, c, a_, r_, start, zone in APSES:
    facets = [start + half + 2 * half * k for k in (1, 2, 3)]  # the three middle facets' normals
    n0 = (math.cos(math.radians(facets[0])), math.sin(math.radians(facets[0])))
    wp, wa = pointed(apse_win_w, apse_win_h, apse_win_sill)
    name = f"{apse}, window openings (3)"
    solid("extrude", name, S7("opening", zone, "DIM-018; UNC-005"), at(c, n0, r_ - 0.3), vplane_xdir(n0), wp, wa, depth=a_ - r_ + 0.8,
          steps=[polar(3, 4 * half, c)], cuts=host, group="Facade")
    FACADE_CUTTERS.append(name)
    for k, ang in enumerate(facets):
        nk = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
        native("studio.placePart", f"{apse}, window {k + 1}", S7("apse window", zone, "DIM-018; UNC-005; photo 11, 12", "A"),
               {"typeId": APSE_WIN, "at": list(at(c, nk, (a_ + r_) / 2)), "z": apse_win_sill, "rotation": facing(nk), "storeyId": S00}, cls="IfcWindow")
        native("studio.placePart", f"{apse}, window frame {k + 1}", S7("window frame", zone, "UNC-005; photo 11"),
               {"typeId": APSE_FRAME, "at": list(at(c, nk, a_)), "z": apse_win_sill, "rotation": facing(nk), "storeyId": S00},
               cls="IfcCovering", predefined="MOLDING", mat=STONE)
# the pronaos's windows, high in its Studio walls
for sy, side in ((1, "north"), (-1, "south")):
    for k, x in enumerate((X03 - 2.0, X03 + 2.0)):
        n_ = (0, sy)
        wp, wa = pointed(upper_win_w, upper_win_h, upper_win_sill)
        name = f"Pronaos wall {side}, window opening {k + 1}"
        solid("extrude", name, S7("opening", "ZONE-PRONAOS", "UNC-005"), (x, sy * (y_in - 0.3)), vplane_xdir(n_), wp, wa, depth=t_wall + 0.8,
              cuts=f"Pronaos wall {side}", group="Facade")
        FACADE_CUTTERS.append(name)
        native("studio.placePart", f"Pronaos window {side} {k + 1}", S7("window", "ZONE-PRONAOS", "UNC-005; photo 05"),
               {"typeId": UPPER_WIN, "at": [x, sy * (y_out - t_wall / 2)], "z": upper_win_sill, "rotation": facing(n_), "storeyId": S00}, cls="IfcWindow")
        native("studio.placePart", f"Pronaos window frame {side} {k + 1}", S7("window frame", "ZONE-PRONAOS", "UNC-005; photo 05, 11"),
               {"typeId": UPPER_FRAME, "at": [x, sy * y_out], "z": upper_win_sill, "rotation": facing(n_), "storeyId": S00},
               cls="IfcCovering", predefined="MOLDING", mat=STONE)


def joinery(name, kind, w, h_, mark, shape="pointed", leaves=1):
    remove_named("IfcDoorType" if kind == "door" else "IfcWindowType", name)
    door = kind == "door"
    spec = {"kind": kind, "name": name, "mark": mark, "width": w, "height": h_, "sillHeight": 0 if door else upper_win_sill,
            "frame": {"depth": 0.14, "width": 0.10 if door else 0.07, "mullion": 0.06, "transom": 0.06, "offset": -(t_wall / 2 - 0.20) if door else 0},
            "sash": {"width": 0.10 if door else 0.05, "depth": 0.07, "leafThickness": 0.08 if door else 0.04, "glassThickness": 0.02},
            "columns": [1] * leaves, "rows": [1],
            "panels": [{"col": i, "row": 0, "operation": ("swing-left" if i == 0 else "swing-right") if door else "fixed", "colSpan": 1, "rowSpan": 1,
                        "glazed": not door} for i in range(leaves)],
            "board": {"interior": 0, "exterior": 0}, "threshold": 0.05 if door else 0,
            "colors": {"frame": "#4a3420", "glass": "#9fb9c2", "leaf": "#5a3d24"}, "isExternal": True, "isDoor": door, "lintel": NO_LINTEL,
            "shape": {"kind": shape},
            "details": {"surround": {"on": not door, "width": 0.24, "projection": 0.12, "sill": not door},
                        "head": {"on": not door, "style": "hood", "overhang": 0.12, "height": 0.16, "projection": 0.16}}}
    return lapin.execute("architecture.createJoineryType", {"spec": spec})["id"]


NATIVE_WIN = joinery("TI window, pointed", "window", upper_win_w, upper_win_h, "W3")
# the porch doors: a native door cannot stand in a native wall opening (the two would overlap: FINDINGS.md), so each door
# is a part, `IfcDoor`, in its portal: a frame and two panelled oak leaves
fw, lw = 0.10, (door_w - 0.20) / 2
DOOR_PART = part_type("TI porch door", [
    {"name": "Frame", "plane": "xz", "points": [[-door_w / 2, 0], [door_w / 2, 0], [door_w / 2, door_h], [-door_w / 2, door_h]],
     "holes": [[[-door_w / 2 + fw, 0.02], [door_w / 2 - fw, 0.02], [door_w / 2 - fw, door_h - fw], [-door_w / 2 + fw, door_h - fw]]],
     "depth": 0.14, "offset": [0, -0.07, 0], "material": OAK},
    {"name": "Leaves", "plane": "xz", "points": [[-door_w / 2 + fw, 0.02], [-door_w / 2 + fw + lw - 0.005, 0.02], [-door_w / 2 + fw + lw - 0.005, door_h - fw],
                                                [-door_w / 2 + fw, door_h - fw]], "depth": 0.07, "offset": [0, -0.035, 0], "material": OAK,
     "steps": [{"op": "array", "kind": "linear", "count": 2, "step": [lw + 0.005, 0, 0]}]},
    {"name": "Panels", "plane": "xz", "points": [[-door_w / 2 + fw + 0.10, 0.25], [-door_w / 2 + fw + lw - 0.10, 0.25], [-door_w / 2 + fw + lw - 0.10, 1.05],
                                                [-door_w / 2 + fw + 0.10, 1.05]], "depth": 0.02, "offset": [0, 0.035, 0], "mode": "join", "of": "Leaves",
     "steps": [{"op": "array", "kind": "linear", "count": 2, "step": [lw + 0.005, 0, 0], "rowStep": [0, 0, 1.15], "rows": 2}]}])
# the porch's doors stand in Gothic portals (photo 13): a pointed opening through the wall, splayed by four orders of
# archivolts stepping in from the facade to the door, and a tympanum over the door's lintel (a part, IfcCovering)
orders, step = 3, 0.10
w_in, h_in = door_w + 0.10, door_h + 0.25 + (door_w + 0.10) * math.sin(math.radians(60))
W_p, H_p = w_in + 2 * orders * step, h_in + orders * step * 1.3
portal_bodies = []
for k in range(orders):
    wo, ho = W_p - 2 * k * step, H_p - k * step * 1.3
    wi, hi = wo - 2 * step, ho - step * 1.3
    outer, hole = pointed_points(wo, ho), pointed_points(wi, hi)
    # an arch standing on the ground is one U-shaped outline: a hole may not touch its outline (FINDINGS.md)
    arch = outer[1:] + [outer[0], hole[0]] + list(reversed(hole[2:])) + [hole[1]]
    portal_bodies.append({"name": f"Order {k + 1}", "plane": "xz", "points": arch,
                          "depth": t_wall / orders + 0.004, "offset": [0, t_wall / 2 - (k + 1) * t_wall / orders - 0.002, 0], "mode": "new" if k == 0 else "join",
                          "material": STONE})
inner = pointed_points(w_in, h_in)
spring_in = h_in - w_in * math.sin(math.radians(60))
tymp = [[-w_in / 2, door_h], [w_in / 2, door_h], [w_in / 2, spring_in]] + [p for p in inner if p[1] > spring_in + 1e-9] + [[-w_in / 2, spring_in]]
portal_bodies.append({"name": "Tympanum", "plane": "xz", "points": tymp, "depth": 0.12, "offset": [0, -t_wall / 2 + 0.05, 0], "mode": "join"})
PORTAL = part_type("TI Gothic portal", portal_bodies)
xpc = (xp0 + xp1) / 2  # the porch's middle
# `along` runs from the wall's start: the north porch wall's at the west wall (xw), the south one's at the wall between porch
# and pronaos, whose centreline (xp, half the porch wall west of X02) the joined wall starts from; measured from X02 the south
# window and portal opening stood 0.5 m west of their door (28.12.2026).
NATIVE_OPENINGS = []  # (name, wall, along, sill, w, h, x, y, outward normal, shape) for the registers' cutters
for name, wall, along, x, y, n_, kind in [
    ("Porch door north", "Porch wall north", xpc - xw, xpc, yc, (0, 1), "door"),
    ("Porch door south", "Porch wall south", xp - xpc, xpc, -yc, (0, -1), "door"),
    ("Porch window north", "Porch wall north", xpc - xw, xpc, yc, (0, 1), "window"),
    ("Porch window south", "Porch wall south", xp - xpc, xpc, -yc, (0, -1), "window"),
    ("West window", "West wall", yc, xw, 0.0, (-1, 0), "window"),
    ("Naos window north", "Naos wall north, west", (-R_lat - X04) / 2, (X04 - R_lat) / 2, yc, (0, 1), "window"),
    ("Naos window south", "Naos wall south, west", (-R_lat - X04) / 2, (X04 - R_lat) / 2, -yc, (0, -1), "window"),
]:
    zone = "ZONE-PRIDVOR" if "Porch" in name or "West" in name else "ZONE-NAOS"
    if kind == "door":
        native("studio.placePart", name, S7("door", zone, "DIM-019; UNC-005; photo 13, 14", "A"),
               {"typeId": DOOR_PART, "at": list(at((x, y), n_, -t_wall / 2 + 0.35)), "z": 0, "rotation": facing(n_), "storeyId": S00}, cls="IfcDoor")
        hosted("architecture.addWallOpening", f"{name}, portal opening", S7("opening", zone, "DIM-019; photo 13", "estimate"), wall,
               {"along": along, "sill": 0.0, "width": W_p, "height": H_p, "shape": "outline",
                "profile": [[along + u, v] for u, v in pointed_points(W_p, H_p)]})  # the wall's own coordinates (FINDINGS.md)
        native("studio.placePart", f"{name}, Gothic portal", S7("portal", zone, "DIM-019; SRC-003; photo 13, 14", "estimate"),
               {"typeId": PORTAL, "at": [x, y], "z": 0, "rotation": facing(n_), "storeyId": S00}, cls="IfcCovering", predefined="MOLDING", mat=STONE)
        NATIVE_OPENINGS.append((name, x, y, n_, W_p, H_p, 0.0, "pointed"))
    else:
        hosted("architecture.addWindow", name, S7("window", zone, "UNC-005; photo 05"), wall, {"typeId": NATIVE_WIN, "along": along, "sill": upper_win_sill})
        NATIVE_OPENINGS.append((name, x, y, n_, upper_win_w, upper_win_h, upper_win_sill, "pointed"))
build("S07 windows and doors")

# %% [markdown] id="p9"
# ## 9. S08: the plinth, the median belt and the registers
#
# The facades are covered from the plinth to the cornice by horizontal registers of carved limestone, more than thirty,
# no two neighbours alike (DIM-020, SRC-005), split by the median belt, a twisted rope (DIM-021, SRC-001, photo 12) framed
# by two moulded bands. At LOD 250 (UNC-007) each register is a band of relief 3–8 cm deep, its edges stepped, swept
# round the whole building along its faces (Follow Me along one closed 3D path: the body, the three apses' polygons),
# each with a profile of its own: layered panels, half-rounds, sawtooth, cavettos, beads, chamfers, fillets, in turn, their
# depths varying. Under the belt a band of dark stone (photo 01, 07). The belt is a three-strand rope braided round the
# whole building (a braid body along a closed path, its corners rounded). Under the cornice, the blind arcade: a band
# with round-headed niches, each face's niches one cutter arrayed along the face. Every window's and door's cutter cuts
# the registers too (they are in the facade's group). The carving itself (the khachkar rosettes, the Persian vases) is
# not modelled: UNC-007 asks for the register count and the layering, not the motifs.

# %% id="registers"
STAGE_T.append(time.perf_counter())
FAMILIES = ["panel", "torus", "sawtooth", "cavetto", "beads", "chamfer", "fillets"]


def register_profile(kind, z0, z1, d):
    """A register's section (u out of the wall, z): its back 2 mm off the face (a section crossing the path folds at the
    re-entrant corners: FINDINGS.md), its relief ``d`` deep; points and bulges."""
    hgt = z1 - z0
    e = min(0.03, hgt / 8)
    back = 0.002
    if kind == "panel":
        pts = [(back, z0), (0.4 * d, z0), (0.4 * d, z0 + e), (d, z0 + 2 * e), (d, z1 - 2 * e), (0.4 * d, z1 - e), (0.4 * d, z1), (back, z1)]
        return pts, [0] * len(pts)
    if kind == "torus":
        chord = hgt - 2 * e
        b_ = min(1.0, 2 * 0.7 * d / chord)
        pts = [(back, z0), (0.3 * d, z0), (0.3 * d, z0 + e), (0.3 * d, z1 - e), (0.3 * d, z1), (back, z1)]
        return pts, [0, 0, b_, 0, 0, 0]
    if kind == "sawtooth":
        n = max(2, int(hgt / 0.09))
        pts = [(back, z0), (0.3 * d, z0)]
        for i in range(n):
            pts += [(d, z0 + hgt * (i + 0.5) / n), (0.3 * d, z0 + hgt * (i + 1) / n)]
        pts.append((back, z1))
        return pts, [0] * len(pts)
    if kind == "cavetto":
        chord = math.hypot(0.7 * d, hgt - e)
        pts = [(back, z0), (d, z0), (d, z0 + e), (0.3 * d, z1), (back, z1)]
        return pts, [0, 0, -min(0.6, 2 * 0.25 * d / chord), 0, 0]
    if kind == "beads":
        n = 3
        pts, arcs = [(back, z0), (0.3 * d, z0)], [0, 0]
        for i in range(n):
            pts.append((0.3 * d, z0 + hgt * (i + 1) / n))
            arcs.append(min(1.0, 2 * 0.7 * d / (hgt / n)))
        arcs[-1] = 0
        pts.append((back, z1))
        arcs = [0, *[min(1.0, 2 * 0.7 * d / (hgt / n))] * n, 0]
        return pts, arcs
    if kind == "chamfer":
        pts = [(back, z0), (0.5 * d, z0), (d, z0 + 0.3 * hgt), (d, z1 - 0.3 * hgt), (0.5 * d, z1), (back, z1)]
        return pts, [0] * len(pts)
    # fillets: three thin fillets on a flat ground
    pts = [(back, z0), (0.35 * d, z0)]
    for i in range(3):
        zc = z0 + hgt * (i + 0.5) / 3
        pts += [(0.35 * d, zc - e / 2), (d, zc - e / 2), (d, zc + e / 2), (0.35 * d, zc + e / 2)]
    pts += [(0.35 * d, z1), (back, z1)]
    return pts, [0] * len(pts)


def depth_of(i):
    """The relief's depth for the i-th register: from relief_min to relief_max, never the same as its neighbour."""
    return relief_min + (relief_max - relief_min) * ((i * 5) % 7) / 6


def to_plane(prof):
    """A section (u out, z) on the sketch plane, whose u points into the wall: mirrored, so each arc turns the other way."""
    pts, arcs = prof
    return [(-u, z_) for u, z_ in pts], [-a_ for a_ in arcs]


REGISTERS = []  # (name, z0, z1, kind, depth, material, note)
REGISTERS.append(("Plinth", 0.0, plinth_top, "plinth", 0.14, STONE, "plinth, 0–0.80 m (UNC-002)"))
lower = [plinth_top + (belt_low - plinth_top) * i / registers_lower for i in range(registers_lower + 1)]
for i in range(registers_lower):
    dark = i == registers_lower - 1
    REGISTERS.append((f"Register {i + 1} (lower)", lower[i], lower[i + 1], FAMILIES[i % len(FAMILIES)], depth_of(i), DARK if dark else CARVED,
                      "the dark band under the belt (photo 01, 07)" if dark else "lower register"))
REGISTERS.append(("Median belt, lower band", belt_low, belt_low + 0.12, "torus", 0.08, STONE, "the belt's frame (DIM-021)"))
REGISTERS.append(("Median belt, ground", belt_low + 0.12, belt_high - 0.12, "panel", 0.02, DARK, "the belt's ground, behind the rope (photo 07)"))
REGISTERS.append(("Median belt, upper band", belt_high - 0.12, belt_high, "torus", 0.08, STONE, "the belt's frame (DIM-021)"))
upper = [belt_high + (arcature_low - belt_high) * i / registers_upper for i in range(registers_upper + 1)]
for i in range(registers_upper):
    k = i + registers_lower
    REGISTERS.append((f"Register {registers_lower + i + 1} (upper)", upper[i], upper[i + 1], FAMILIES[(k + 3) % len(FAMILIES)], depth_of(k), CARVED,
                      "upper register"))
REGISTERS.append(("Blind arcade", arcature_low, cornice_low, "panel", 0.10, CARVED, "the blind arcade under the cornice (photo 01, 07)"))
REGISTERS.append(("Cornice", cornice_low, L02, "cornice", 0.30, STONE, "the cornice under the eaves (UNC-002)"))
start = PERIMETER[0]
t0_ = (PERIMETER[1][0] - start[0], PERIMETER[1][1] - start[1])
t0_ = (t0_[0] / math.hypot(*t0_), t0_[1] / math.hypot(*t0_))  # the path's direction at its start (east, on the south face)
path = [[x, y, 0.0] for x, y in PERIMETER]
BANDS = []
for name, z0, z1, kind, d, mat, note in REGISTERS:
    if kind == "plinth":
        prof = ([(0.002, z0), (d, z0), (d, z1 - 0.12), (0.06, z1), (0.002, z1)], [0] * 5)
    elif kind == "cornice":
        prof = ([(0.002, z0), (0.06, z0), (0.06, z0 + 0.08), (d, z1 - 0.06), (d, z1), (0.002, z1)], [0, 0, -0.25, 0, 0, 0])
    else:
        prof = register_profile(kind, z0, z1, d)
    pts, arcs = to_plane(prof)
    src = "DIM-020; DIM-021; UNC-007; SRC-005" + ("; UNC-002" if kind in ("plinth", "cornice") else "")
    solid("follow", name, M("S08", "ZONE-FACADE-LACE", src, "estimate", f"register: {kind}"), start, vplane_xdir(t0_), pts, arcs,
          follow=path, cls="IfcCovering", predefined="CLADDING" if kind == "plinth" else "MOLDING", mat=mat, group="Facade")
    BANDS.append(name)
build("S08 registers")

# the blind arcade's niches: on each face of the building, one round-headed cutter arrayed along it
STAGE_T.append(time.perf_counter())
w_n, h_n, z_n = 0.46, (cornice_low - arcature_low) - 0.18, arcature_low + 0.08
niche_count = 0
for i in range(len(PERIMETER)):
    p0, p1 = PERIMETER[i], PERIMETER[(i + 1) % len(PERIMETER)]
    L = math.dist(p0, p1)
    count = int((L - 0.30) / arcature_pitch)
    if count < 1:
        continue
    t_ = ((p1[0] - p0[0]) / L, (p1[1] - p0[1]) / L)
    n_ = (t_[1], -t_[0])  # out of the building (the perimeter runs counter-clockwise)
    first = (L - (count - 1) * arcature_pitch) / 2
    o = at(at(p0, t_, first), n_, 0.15)
    inward = (-n_[0], -n_[1])
    solid("extrude", f"Blind arcade niches, face {i + 1}", M("S08", "ZONE-FACADE-LACE", "UNC-007; photo 01, 07", "estimate"), o, vplane_xdir(inward),
          [(-w_n / 2, z_n), (w_n / 2, z_n), (w_n / 2, z_n + h_n - w_n / 2), (-w_n / 2, z_n + h_n - w_n / 2)], [0, 0, bulge(180), 0],
          depth=0.15 + 0.07, steps=[linear(count, (t_[0] * arcature_pitch, t_[1] * arcature_pitch))] if count > 1 else [], cuts="Blind arcade", group="Facade")
    niche_count += count
build("S08 blind arcade")

# the openings' cutters cut the registers too: those of the Studio walls are given the bands, and the native windows and
# doors get cutters of their own outline for the registers (a native opening cuts only its wall)
STAGE_T.append(time.perf_counter())
for name, x, y, n_, w, h_, sill, shape in NATIVE_OPENINGS:
    if shape == "pointed":
        pts, arcs = pointed(w + 0.02, h_ + 0.02, sill - 0.01)
    else:
        pts, arcs = [(-w / 2 - 0.01, sill), (w / 2 + 0.01, sill), (w / 2 + 0.01, sill + h_ + 0.01), (-w / 2 - 0.01, sill + h_ + 0.01)], [0] * 4
    inward = (-n_[0], -n_[1])
    solid("extrude", f"{name}, opening in the registers", M("S07", "ZONE-FACADE-LACE", "UNC-005", "estimate"), at((x, y), n_, t_wall / 2 + 0.4),
          vplane_xdir(inward), pts, arcs, depth=0.6, cuts=BANDS, group="Facade")
build("S08 the native openings' cutters in the registers")
with lapin.batch("S08: the openings cut the registers"):
    for name in FACADE_CUTTERS:
        host = next(e for e in lapin.model.all() if e.id == made[name]).attrs.get("cutOnly") or []
        lapin.execute("studio.setCutter", {"ids": [made[name]], "cutter": True, "cutOnly": [*host, *(made[b_] for b_ in BANDS)]})

# the median belt: a three-strand rope round the whole building, its path the faces moved out by the rope's half, corners rounded
STAGE_T.append(time.perf_counter())
belt_path = rounded_loop(offset_polygon(PERIMETER, belt_cord * 0.55), 0.35, round((belt_low + belt_high) / 2, 4), step=0.20)
BELT = part_type("TI median belt (rope)", [{"name": "Rope", "op": "braid", "mode": "new", "plane": "xy", "points": [[0, 0], [0.01, 0], [0, 0.01]],
                                            "points3d": belt_path, "closedPath": True, "pattern": "rope", "strands": 3, "pitch": belt_pitch,
                                            "amplitude": belt_cord * 0.30, "profile": "circle", "profileWidth": belt_cord * 0.50,
                                            "profileHeight": belt_cord * 0.50, "material": STONE}])
native("studio.placePart", "Median belt (twisted rope)", M("S08", "ZONE-FACADE-LACE", "DIM-021; SRC-001; SRC-004; photo 12", "A", "median belt"),
       {"typeId": BELT, "at": [0, 0], "z": 0, "storeyId": S00}, cls="IfcCovering", predefined="MOLDING", mat=STONE)
build("S08 median belt")

# the towers' registers: bands round each drum (Follow Me along the 16-corner star) and a cornice round each square base
STAGE_T.append(time.perf_counter())
for tower, cx, drop, zone in TOWERS:
    star = [(cx + x, y) for x, y in drum_star(drum_R, drum_recess)]
    # the star runs counter-clockwise from its point at 0°; the band's profile stands on the first side's plane
    s0, s1 = star[0], star[1]
    tt = ((s1[0] - s0[0]) / math.dist(s0, s1), (s1[1] - s0[1]) / math.dist(s0, s1))
    for k, (z0, z1, kind, d) in enumerate([(L04 - drop + 0.10, L04 - drop + 0.40, "torus", 0.06),
                                           (L04 - drop + tower_win_sill - 0.35, L04 - drop + tower_win_sill - 0.05, "sawtooth", 0.05),
                                           (L04 - drop + tower_win_sill + tower_win_h + 0.25, L04 - drop + tower_win_sill + tower_win_h + 0.65, "panel", 0.06),
                                           (L05 - drop - 1.10, L05 - drop - 0.40, "beads", 0.07)]):
        pts, arcs = to_plane(register_profile(kind, z0, z1, d))
        solid("follow", f"{tower}, drum register {k + 1}", M("S08", "ZONE-TOWERS", "DIM-015; DIM-020; UNC-007; photo 08", "estimate", f"register: {kind}"),
              s0, vplane_xdir(tt), pts, arcs, follow=[[x, y, 0.0] for x, y in star], storey=S04, cls="IfcCovering", predefined="MOLDING", mat=CARVED)
    tb = tower_base / 2
    sqr = [(cx - tb, -tb), (cx + tb, -tb), (cx + tb, tb), (cx - tb, tb)]
    zb = base_top - drop
    pts, arcs = to_plane(([(0.002, zb - 0.45), (0.06, zb - 0.45), (0.06, zb - 0.37), (0.22, zb - 0.06), (0.22, zb), (0.002, zb)], [0, 0, -0.25, 0, 0, 0]))
    solid("follow", f"{tower}, base cornice", M("S08", "ZONE-TOWERS", "UNC-002; UNC-007; photo 01, 07", "estimate", "register: cornice"),
          ((sqr[0][0] + sqr[1][0]) / 2, -tb), (0, 1), pts, arcs, follow=[[(sqr[0][0] + sqr[1][0]) / 2, -tb, 0.0], *[[x, y, 0.0] for x, y in sqr[1:]], [sqr[0][0], -tb, 0.0]],
          storey=S03, cls="IfcCovering", predefined="MOLDING", mat=STONE)
    pts, arcs = to_plane(register_profile("panel", zb - 1.55, zb - 0.55, 0.06))
    solid("follow", f"{tower}, base register", M("S08", "ZONE-TOWERS", "UNC-007; photo 01, 07", "estimate", "register: panel"),
          ((sqr[0][0] + sqr[1][0]) / 2, -tb), (0, 1), pts, arcs, follow=[[(sqr[0][0] + sqr[1][0]) / 2, -tb, 0.0], *[[x, y, 0.0] for x, y in sqr[1:]], [sqr[0][0], -tb, 0.0]],
          storey=S03, cls="IfcCovering", predefined="MOLDING", mat=CARVED)
build("S08 tower registers")
print(f"{len(BANDS)} registers round the building ({PERIMETER_LENGTH:.1f} m each) and the rope; {niche_count} niches in the blind arcade.")

# %% [markdown] id="p10"
# ## 10. S09: the iconostasis
#
# The marble iconostasis of 1898–1904 between naos and altar (SRC-004, photo 21), on the axis X06, at LOD 200: one part, a
# screen 7.00 m high across the church's inside width, its three doors (the royal doors in the middle, round-headed, the
# deacons' doors each side) cut out of it, two cornices, two tiers of arched icon panels sunk 4 cm into its face (each
# tier one panel arrayed along it), and a cross on top. `IfcFurniture`, in Carrara marble. Its sizes are estimates.

# %% id="iconostasis"
STAGE_T.append(time.perf_counter())


def round_points(w, h_, z0=0.0, n=10):
    """A round-headed outline w wide and h_ high from z0 (its arc as n pieces)."""
    r_ = w / 2
    pts = [(-r_, z0), (r_, z0)]
    for i in range(n + 1):
        a = math.pi * i / n
        pts.append((r_ * math.cos(a), z0 + h_ - r_ + r_ * math.sin(a)))
    return [[round(x, 6), round(y, 6)] for x, y in pts]


ti, ih = iconostasis_t, iconostasis_h
rect = lambda x0, z0, x1, z1: [[x0, z0], [x1, z0], [x1, z1], [x0, z1]]
ICON = part_type("TI iconostasis", [
    {"name": "Screen", "plane": "xz", "points": rect(-y_in, 0, y_in, ih), "depth": ti, "offset": [0, -ti / 2, 0], "material": MARBLE},
    {"name": "Royal doors", "plane": "xz", "points": round_points(1.40, 3.20), "depth": ti + 0.2, "offset": [0, -ti / 2 - 0.1, 0], "mode": "cut", "of": "Screen"},
    {"name": "Deacons' doors", "plane": "xz", "points": round_points(0.80, 2.50), "depth": ti + 0.2, "offset": [-2.40, -ti / 2 - 0.1, 0], "mode": "cut",
     "of": "Screen", "steps": [{"op": "array", "kind": "linear", "count": 2, "step": [4.80, 0, 0]}]},
    {"name": "Lower cornice", "plane": "xz", "points": rect(-y_in, 3.55, y_in, 3.75), "depth": ti + 0.24, "offset": [0, -ti / 2 - 0.12, 0], "mode": "join"},
    {"name": "Upper cornice", "plane": "xz", "points": rect(-y_in, 5.75, y_in, 5.95), "depth": ti + 0.24, "offset": [0, -ti / 2 - 0.12, 0], "mode": "join"},
    {"name": "Icons, feast tier", "plane": "xz", "points": round_points(0.62, 1.50, 3.95), "depth": 0.05, "offset": [-3.20, ti / 2 - 0.04, 0], "mode": "cut",
     "steps": [{"op": "array", "kind": "linear", "count": 9, "step": [0.80, 0, 0]}]},
    {"name": "Icons, upper tier", "plane": "xz", "points": round_points(0.46, 0.95, 6.15), "depth": 0.05, "offset": [-3.30, ti / 2 - 0.04, 0], "mode": "cut",
     "steps": [{"op": "array", "kind": "linear", "count": 11, "step": [0.66, 0, 0]}]},
    {"name": "Cross", "plane": "xz", "points": [[-0.06, ih], [0.06, ih], [0.06, ih + 0.62], [0.24, ih + 0.62], [0.24, ih + 0.74], [0.06, ih + 0.74],
                                                [0.06, ih + 0.92], [-0.06, ih + 0.92], [-0.06, ih + 0.74], [-0.24, ih + 0.74], [-0.24, ih + 0.62], [-0.06, ih + 0.62]],
     "depth": 0.12, "offset": [0, -0.06, 0], "mode": "join", "material": GILT}])
native("studio.placePart", "Iconostasis", M("S09", "ZONE-ALTAR", "SRC-004; photo 21; X06 (position A, sizes estimate)", "estimate", "iconostasis"),
       {"typeId": ICON, "at": [X06, 0], "z": 0, "rotation": 90, "storeyId": S00}, cls="IfcFurniture", mat=MARBLE)
build("S09 iconostasis")

# %% [markdown] id="p10b"
# Three saved 3D views with a section box, to look inside: a longitudinal section looking north (the arcade, both bays'
# vaults, the drums and their domes), a cross section through the naos looking east (the lateral apses' conches, the
# great arches and the iconostasis), and the plan cut at 1.50 m (the triconch, the niches, the pillars, the buttresses).

# %% id="views"
VIEWS_3D = {"TI view · longitudinal section, looking north": {"min": [X01 - 3, 0.0, -1], "max": [X07 + 3, triconch_width, cross_top + 2]},
            "TI view · cross section through the naos, looking east": {"min": [0.0, -triconch_width, -1], "max": [X07 + 3, triconch_width, cross_top + 2]},
            "TI view · plan cut at 1.50 m": {"min": [X01 - 3, -triconch_width, -1], "max": [X07 + 3, triconch_width, 1.50]}}
for e in lapin.model.all():
    if e.name in VIEWS_3D:
        lapin.execute("element.delete", {"ids": [e.id]})
for name, box in VIEWS_3D.items():
    v = lapin.execute("view.create", {"kind": "3d", "name": name})["id"]
    lapin.execute("view.setSectionBox", {"id": v, "box": box})
    made[name] = v
print("Saved 3D views:", ", ".join(VIEWS_3D))

# %% [markdown] id="p11"
# ## 11. S10: the materials
#
# Every element has its material (set as it was made): the cream-ochre dressed limestone of the walls, towers, buttresses
# and vaults, the carved limestone of the registers, the dark stone of the bands round the belt, the roof's and spires'
# copper sheeting, Carrara marble for the floor and the iconostasis, glass and oak in the windows, gilded metal for the
# crosses. The colours are taken from the photos, not measured (SRC-003, SRC-004). This cell checks that none is missing.

# %% id="materials"
mine = [e for e in lapin.model.all() if tagged(e)]
bare = [e.name for e in mine if param(e, "Part") not in ("opening", "void", "grid") and not e.attrs.get("material")
        and (e.attrs.get("exportAs") or e.type) not in ("IfcWall", "IfcSlab", "IfcWindow", "IfcDoor", "IfcColumn", "IfcGrid", "IfcRoof")]
# (native walls, slabs and columns take theirs from their types, windows and doors from their parts' bodies, the roof from its covering)
print(f"Materials: {len(MATERIAL_NAME)} in use; {len(bare)} elements without one{': ' + ', '.join(bare[:8]) if bare else ''}.")

# %% [markdown] id="p12"
# ## 12. Checks: the model against the registers, and as a geometry test of Lapin
#
# Each check reads the model as the engine built it (`element.bodies`: every element's exact B-rep) and fails loudly:
#
# - **Size.** The walls' length (DIM-004, 30–32 m), the width across the lateral apses (DIM-006, 13.0 m), the main cross's
#   top (DIM-007, +30.00 m within 5 mm), the ridge (DIM-008, +15.00 m within 5 cm).
# - **Plan.** Three apses (DIM-011), two pillars and three arches springing from the pillars' capitals and the walls within
#   1 mm (DIM-012, DIM-013), two towers (DIM-014) with 16-corner drums (DIM-015) pierced 8 times (their genus), nine apse
#   windows (DIM-018) and each apse wall pierced 3 times, two porch doors (DIM-019).
# - **Registers.** At least 30 round the building (DIM-020), the belt's rope continuous: each strand a closed loop round
#   the whole building (DIM-021).
# - **Labels.** Every element carries System, Zone, Source and Confidence.
# - **Watertight.** Every solid closed: each edge of its faces shared by exactly two faces running opposite ways.
# - **GlobalIds.** Run all again: every element keeps its GlobalId (the second run compares with the first).

# %% id="checks"
from collections import Counter, defaultdict

t_check = time.perf_counter()
ELEMENTS = {}
for e in lapin.model.all():
    if tagged(e):
        ELEMENTS.setdefault(e.name, e)
failures = []


def bodies_of(names):
    """element.bodies for some elements by name, asked in chunks: {name: [part, ...]}, each part {vertices, faces}."""
    out = {}
    ids = [ELEMENTS[n].id for n in names if n in ELEMENTS]
    byid = {ELEMENTS[n].id: n for n in names if n in ELEMENTS}
    for i in range(0, len(ids), 30):
        for el in lapin.query("element.bodies", {"ids": ids[i:i + 30]})["elements"]:
            if el["id"] in byid:
                out[byid[el["id"]]] = el["parts"]
    return out


def verts(parts):
    return [v for p_ in parts for v in p_["vertices"]]


def newell(vs, loop):
    nx = ny = nz = 0.0
    for i in range(len(loop)):
        a, b_ = vs[loop[i]], vs[loop[(i + 1) % len(loop)]]
        nx += (a[1] - b_[1]) * (a[2] + b_[2])
        ny += (a[2] - b_[2]) * (a[0] + b_[0])
        nz += (a[0] - b_[0]) * (a[1] + b_[1])
    k = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
    return nx / k, ny / k, nz / k


def genus(p_):
    """A closed shell's genus from Euler's formula with the faces' holes: V − E + F − H = 2 (1 − g)."""
    loops = [lp for f in p_["faces"] for lp in [f["outer"], *f.get("holes", [])]]
    edges = {frozenset((lp[i], lp[(i + 1) % len(lp)])) for lp in loops for i in range(len(lp))}
    holes = sum(len(f.get("holes", [])) for f in p_["faces"])
    chi = len({i for lp in loops for i in lp}) - len(edges) + len(p_["faces"]) - holes
    return 1 - chi // 2


def need(ok, what):
    print(("  ok   " if ok else "  FAIL ") + what)
    if not ok:
        failures.append(what)


# size
walls = [n for n, e in ELEMENTS.items() if param(e, "Part") in ("wall", "apse wall")]
wv = verts([p_ for parts in bodies_of(walls).values() for p_ in parts])
length = max(v[0] for v in wv) - min(v[0] for v in wv)
width = max(v[1] for v in wv) - min(v[1] for v in wv)
need(30.0 - 0.01 <= length <= 32.0, f"the walls' length {length:.3f} m within DIM-004's 30–32 m")
need(abs(width - triconch_width) < 0.01, f"the width across the lateral apses {width:.3f} m, DIM-006 {triconch_width:.2f} m")
crosses = bodies_of([f"{t[0]}, cross" for t in TOWERS])
top_main = max(v[2] for v in verts(crosses.get("Main tower, cross", [])) or [0])
need(abs(top_main - cross_top) < 0.005, f"the main tower's cross tops out at {top_main:.3f} m, DIM-007 {cross_top:.2f} m")
top_roof = max(v[2] for v in verts(bodies_of(["Main roof"]).get("Main roof", [])) or [0])
need(abs(top_roof - ridge) < 0.05, f"the main roof's ridge at {top_roof:.3f} m, DIM-008 {ridge:.2f} m")
# plan
need(len([n for n, e in ELEMENTS.items() if param(e, "Part") == "apse wall"]) == 3, "three apses (DIM-011)")
need(len([e for e in ELEMENTS.values() if e.type == "IfcColumn" and param(e, "Part") == "pillar"]) == 2, "two pillars (DIM-013)")
need(len([t for t in TOWERS if f"{t[0]}, drum" in ELEMENTS]) == 2, "two towers (DIM-014)")
for tower, cx, drop, zone in TOWERS:
    parts = bodies_of([f"{tower}, drum"]).get(f"{tower}, drum", [])
    vs = verts(parts)
    ztop = max(v[2] for v in vs)
    corners = {round(math.degrees(math.atan2(v[1], v[0] - cx)) % 360, 1) for v in vs if abs(v[2] - ztop) < 1e-6 and math.hypot(v[0] - cx, v[1]) > drum_r_in + 0.1}
    need(len(corners) == 16, f"{tower}: the drum's top has {len(corners)} corners, a 16-corner star (DIM-015)")
    g = genus(parts[0]) if parts else -1
    need(g == 8, f"{tower}: the drum pierced {g} times, 8 windows")
    wins = [e for n, e in ELEMENTS.items() if n.startswith(f"{tower}, window ") and (e.attrs.get("exportAs") or e.type) == "IfcWindow"]
    need(len(wins) == 8, f"{tower}: {len(wins)} windows in the drum (IfcWindow)")
apse_windows = [e for e in ELEMENTS.values() if param(e, "Part") == "apse window" and (e.attrs.get("exportAs") or e.type) == "IfcWindow"]
need(len(apse_windows) == 9, f"{len(apse_windows)} apse windows, 3 per apse (DIM-018)")
for apse, host, *_ in APSES:
    parts = bodies_of([host]).get(host, [])
    g = genus(parts[0]) if parts else -1
    need(g == 3, f"{host} pierced {g} times (3 windows)")
doors = [e for n, e in ELEMENTS.items() if (e.attrs.get("exportAs") or e.type) == "IfcDoor" and n.startswith("Porch door") and "portal" not in n]
need(len(doors) == 2, f"{len(doors)} doors in the porch's sides (DIM-019)")


# the arcade: where each of its arches leaves the springing level, on its body, and what it springs from
def springing_points(parts, z_s):
    """The points at the springing level on the faces looking down and slanting (an intrados's facets), grouped by the
    arch they belong to (along the arcade)."""
    pts = []
    for p_ in parts:
        vs = p_["vertices"]
        for f in p_["faces"]:
            nz = newell(vs, f["outer"])[2]
            if -0.999 < nz < -1e-3:
                pts += [vs[i] for i in f["outer"] if abs(vs[i][2] - z_s) < 1e-4]
    return pts


arc_parts = bodies_of([ARCADE["host"]]).get(ARCADE["host"], [])
sp = sorted({round(v[1], 6) for v in springing_points(arc_parts, ARCADE["z"])})
want = sorted({round(u, 6) for e_ in ends for u in e_})
err = max((min(abs(s_ - w_) for s_ in sp) for w_ in want), default=1.0) if sp else 1.0
need(len(sp) == 6 and err < 0.001, f"the arcade's three arches spring at {len(sp)} edges, each on a capital's side or a wall's face "
                                   f"within {err * 1000:.2f} mm (DIM-012)")
# registers and the belt
facade_registers = [n for n, e in ELEMENTS.items() if param(e, "System") == "S08" and param(e, "Zone") == "ZONE-FACADE-LACE"
                    and str(param(e, "Part") or "").startswith("register")]
need(len(facade_registers) + 1 >= 30, f"{len(facade_registers)} registers round the building and the rope: at least 30 (DIM-020)")
belt = bodies_of(["Median belt (twisted rope)"]).get("Median belt (twisted rope)", [])
strands = []
for p_ in belt:
    vs = p_["vertices"]
    strands.append((genus(p_), max(v[0] for v in vs) - min(v[0] for v in vs), max(v[1] for v in vs) - min(v[1] for v in vs)))
need(len(belt) == 1 and all(g >= 1 and lx > length - 0.5 and ly > width - 1.0 for g, lx, ly in strands),
     f"the belt's rope: one body round the whole building, its strands closed loops (genus, extent: {strands[:3]}) (DIM-021)")
# labels
unlabelled = [n for n, e in ELEMENTS.items() if any(param(e, k) in (None, "") for k in ("System", "Zone", "Source", "Confidence"))]
need(not unlabelled, f"every element labelled with System, Zone, Source and Confidence ({len(unlabelled)} not: {unlabelled[:5]})")
# watertight: each part's edges shared by two faces running opposite ways
opens, checked, seen_types = [], 0, set()
names = []
for n, e in ELEMENTS.items():
    t_ = e.attrs.get("typeId")
    if t_ and t_ in seen_types:
        continue  # a placed part's copies share its type's body: one is checked
    if t_:
        seen_types.add(t_)
    names.append(n)
for n, parts in bodies_of(names).items():
    for p_ in parts:
        checked += 1
        uses = Counter()
        for f in p_["faces"]:
            for loop in [f["outer"], *f.get("holes", [])]:
                for i in range(len(loop)):
                    uses[(loop[i], loop[(i + 1) % len(loop)])] += 1
        bad = sum(1 for (a, b_), c in uses.items() if a != b_ and (c != 1 or uses.get((b_, a), 0) != 1))
        if bad:
            opens.append((n, p_.get("name"), bad))
# Known engine limits, written in FINDINGS.md with their repros: reported here, not failed on (a failing check cell would undo
# the whole Run all). Anything else not closed fails.
KNOWN_OPEN = {"Median belt (twisted rope)": "a braid's strand tubes come out with a few open edges along a long path (FINDINGS.md)"}
known = [o for o in opens if o[0] in KNOWN_OPEN]
opens = [o for o in opens if o[0] not in KNOWN_OPEN]
need(not opens, f"watertight: {checked - len(opens) - len(known)} of {checked} solids closed, {len(known)} known open (engine limits)")
for n, part, bad in known:
    print(f"    known open: {n} ({part}): {bad} edges: {KNOWN_OPEN[n]}")
for n, part, bad in opens[:15]:
    print(f"    not closed: {n} ({part}): {bad} edges")
# GlobalIds: the Script panel's Run all gives the new elements the ids of the last run's (decision 3502)
ids_now = defaultdict(list)
for e in lapin.model.all():
    if tagged(e):
        ids_now[(e.type, e.name)].append(e.id)
ids_now = {k: sorted(v) for k, v in ids_now.items()}
before = globals().get("TI_IDS_BEFORE")
if before is not None and not {i for v in before.values() for i in v} & {i for v in ids_now.values() for i in v}:
    before = None  # the last run was in another project (Python keeps its names across projects)
if before is None:
    print(f"  GlobalIds: {sum(map(len, ids_now.values()))} recorded; Run all again to check that they are kept.")
else:
    changed = [k for k in before if k in ids_now and before[k] != ids_now[k]]
    need(not changed, f"GlobalIds: {sum(map(len, ids_now.values())) - sum(len(ids_now[k]) for k in changed)} of "
                      f"{sum(map(len, ids_now.values()))} kept since the last run")
TI_IDS_BEFORE = ids_now
print(f"Checked in {time.perf_counter() - t_check:.1f} s.")
if failures:
    print("THE CHECKS FAILED:\n- " + "\n- ".join(failures))
    if globals().get("TI_CHECKS_RAISE", True):
        raise AssertionError(f"{len(failures)} checks failed (listed above)")

# %% [markdown] id="p13"
# ## 13. What was made, and what it cost
#
# The elements by IFC class and by system, each stage's time, the model's triangles (its faces triangulated) and the
# engine's memory: the stress test's numbers, kept in FINDINGS.md.

# %% id="summary"
mine = [e for e in lapin.model.all() if tagged(e)]
kinds = Counter((e.attrs.get("exportAs") or e.type) for e in mine)
systems = Counter(param(e, "System") for e in mine)
print(f"{len(mine)} elements:", ", ".join(f"{n} {k}" for k, n in sorted(kinds.items())))
print("By system:", ", ".join(f"{k} {n}" for k, n in sorted(systems.items())))
tri = 0
every = [e.name for e in mine]
ELEMENTS = {e.name: e for e in mine}
for parts in bodies_of(every).values():
    for p_ in parts:
        tri += sum(len(f["outer"]) - 2 + 2 * len(f.get("holes", [])) for f in p_["faces"])
mem = lapin.call("session.memory", {}) or {}
print(f"About {tri:,} triangles (the B-rep faces triangulated); the engine's working set {mem.get('workingSetBytes', 0) / 2 ** 20:.0f} MB, "
      f"managed heap {mem.get('heapBytes', 0) / 2 ** 20:.0f} MB.")
for row in LOG:
    print(f"  {row['stage']:<58} {row['elements']:>4} elements {row['seconds']:>7.2f} s {row.get('triangles', 0):>9,} triangles "
          f"{row.get('memory', 0):>6} MB")
print(f"Built in {time.perf_counter() - T0:.0f} s.")
