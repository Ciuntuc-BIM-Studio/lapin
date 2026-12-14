"""A small road bridge with thousands of free rebars: Lapin's showcase of ``rebar.addBar`` at scale (decisions 2786, 3403-3405).

Run it against the open Lapin (the desktop app, or ``pnpm dev``) on an empty project::

    pip install lapinbim                  # or: pip install -e ./python from a checkout
    python python/examples/bridge_rebar.py                  # build the bridge, then its bars
    python python/examples/bridge_rebar.py --dry-run        # only count what it would send (no engine needed)
    python python/examples/bridge_rebar.py --port 47810     # the engine's port (else LAPIN_PORT, or the open Lapin's)
    python python/examples/bridge_rebar.py --no-bars        # the concrete alone

What it builds (metres; x along the bridge, y across it, z up, the ground at z = 0):

* two spans of 14 m, 28 m long, a solid RC deck 10 m wide and 0.9 m thick with an upstand edge beam (0.5 x 0.8 m) on each
  side, and a thin wearing surface on the carriageway, the deck at z = 5.0 to 5.9 m;
* abutments A1 (x = 0) and A2 (x = 28): a wall 1.2 m thick on a footing 4.4 x 11 x 1.2 m;
* pier P1 (x = 14): three columns 1.2 x 1.2 x 4 m on three pad footings 3 x 3 x 1.2 m, under a pier cap 2 x 10 x 1 m.

Lapin has no bridge element of its own, so each member is a body this script computes (``element.createBody``, a box or the
deck's extruded profile, a concrete material, its IFC class and its IFC 4.3 bridge part: ``DECK``, ``PIER``, ``ABUTMENT``,
``FOUNDATION``). Their bars are free bars hosted by them (``rebar.addBar {host}``, decision 3403), so they follow a member
that is moved or reshaped, and their cover is checked against its faces.

The reinforcement, every bar with the project's rules (steel and diameters from ``rebar.rules``, bend radius at the rules'
mandrel, 135-degree hooks on the stirrups, links and U bars with the rules' tails):

* deck: bottom and top transverse bars (the bottom ones U bars turning up into the edge beams), bottom and top longitudinal
  bars in three lapped lengths (the laps staggered; the bottom bars of the end lengths turn down into the abutment wall as L bars,
  ``ANCHOR`` = 40 diameters deep), closed shear links around each pair of longitudinal bars;
* edge beams: four longitudinal bars and closed stirrups; pier cap: top and bottom bars Ø32, side bars, double stirrups;
* pier columns: 16 bars Ø32 that stand on the footing's bottom mat with a 90-degree hook (an L bar) and go up into the pier cap,
  ending in a 135-degree hook turned inward, with hoops and inner ties; pad footings: U-bar mats below, straight bars above;
* abutments: vertical bars on both faces that stand on the footing's mat as L bars and are anchored at the top (a 90-degree hook
  turned into the wall), horizontal bars on both faces, ties through the wall, footings with U bars below and bars above.

A bar that continues into the neighbouring member (the column's bars into the footing and the cap, the wall's bars into its footing,
the deck's L bars into the wall) is hosted by the member it belongs to and anchored into the others (``anchorHosts``, decision 3485,
docs/plan-rebar-anchored.md): its points are checked against the member each one lies in, with that member's cover, and
``rebar.describeBar`` reports the length it has in each. Every bar follows its host when that is moved or reshaped (a column's
bars move with the column; moving only the footing leaves them where they are and flags them if they no longer lie in it).

Bars of a layer come as sets of three (``count`` 3 at the layer's spacing, the benchmark's), so the bridge is about 4,700
``rebar.addBar`` entities and about 14,000 bars once the sets' copies are counted. Bars of one shape share one body. They go in
``edit.batch`` calls with progress, one per stage (one undo step each; ``--max-batch`` splits a stage into batches of at most
that many bars). The engine sends a set's copies to the windows as one render and a placement each, in messages of at most 64 MB
(decisions 3472-3473), so the whole bridge (about 30 MB) opens in a window, and its plan draws in seconds (decision 3463). The
script prints the time of each stage and a summary from the bending schedule (one row a mark: bars, developed length, mass) and
checks one set of every family (cover, anchorage and bend issues: the check is real for the anchored bars too).

``--group 40`` makes a set of up to 40 copies (a whole layer of a footing's mat, a column's hoops) instead of sets of three: about 430 sets
for the same bars, and a plan or a section can show a set by a few of its bars (decision 3480, ``rebar.display``).

``--density`` thins the bars (1: all; 0.05: about 1,200 bars) for a lighter model.

MIT, Lapin's own example (Ciuntuc BIM Studio).
"""

from __future__ import annotations

import argparse
import sys
import time
from collections import Counter

import lapinbim as lapin

ANCHOR = 40                    # anchorage and lap length of the bars that continue into a neighbouring member, in diameters
GROUP = 3                      # copies in one set (one rebar.addBar entity): the benchmark's "sets of three"
CONCRETE = {"name": "Concrete C35/45", "color": "#b9b7b0", "category": "Structure", "drawsAs": "reinforcedConcrete"}
ASPHALT = {"name": "Asphalt wearing course", "color": "#3b3b3d", "category": "Finish", "drawsAs": "asphalt"}

# The bridge (m). x along the bridge, y across it, z up; the ground is z = 0.
LENGTH, WIDTH = 28.0, 10.0
DECK_BOTTOM, DECK_TOP = 5.0, 5.9            # a deck 0.9 m thick
UPSTAND_W, UPSTAND_TOP = 0.5, 6.7           # the edge beams: 0.5 m wide, up to z = 6.7
PIER_X = LENGTH / 2
CAP = (PIER_X - 1.0, PIER_X + 1.0, 0.0, WIDTH, 4.0, DECK_BOTTOM)             # the pier cap, x0, x1, y0, y1, z0, z1
COLUMN_Y = (1.5, 5.0, 8.5)                  # the three columns' axes; each is 1.2 x 1.2 m, 4 m high, on a 3 x 3 m pad
COLUMN = 1.2
PAD = 3.0
FOOT_T = 1.2                                # every footing is 1.2 m thick, its top at z = 0
ON_MAT = -FOOT_T + 0.075 + 0.025 + 0.0125 + 0.016          # a vertical bar of a footing stands on the top of its bottom mat (Ø25) here
COLUMN_TOP = 4.85                           # the column bars end in the pier cap (z = 4 to 5), under its top bars
WALL_TOP_BAR = 4.90                         # the abutment wall's vertical bars end under its top (z = 5)
LEG_X = 0.5                                 # the deck's L bars turn down into the abutment wall at this distance from the deck's end

# The reinforcement's pitches (m): what sets how many bars there are.
DECK_T_PITCH = 0.15                         # transverse bars of the deck
DECK_L_PITCH = 0.15                         # longitudinal bars of the deck (two interleaved sets of 0.30)
DECK_LINK_PITCH = 0.12                      # shear links along the deck, each around a pair of longitudinal bars (0.30 wide)
EDGE_STIRRUP_PITCH = 0.15
CAP_STIRRUP_PITCH = 0.10
COLUMN_HOOP_PITCH = 0.15
PAD_PITCH = 0.15
ABUT_PITCH = 0.125                          # abutment bars and footing mats
ABUT_TIE = 0.15                             # ties through an abutment wall, in both directions

BASE = {k: v for k, v in dict(globals()).items() if k.endswith("_PITCH") or k == "ABUT_TIE"}


def set_density(density: float) -> None:
    """Every pitch of the reinforcement divided by ``density`` (1: as listed above)."""
    for name in ("DECK_T_PITCH", "DECK_L_PITCH", "DECK_LINK_PITCH", "EDGE_STIRRUP_PITCH", "CAP_STIRRUP_PITCH", "COLUMN_HOOP_PITCH", "PAD_PITCH",
                 "ABUT_PITCH", "ABUT_TIE"):
        globals()[name] = BASE[name] / density


def anchorage_notes() -> dict[str, str]:
    """What each stage's bars are anchored by, in the script's own numbers (printed by the run)."""
    return {
        "deck": f"Deck bottom bars: L bars {ANCHOR}Ø deep, {ANCHOR * 25} mm down into each abutment wall (Ø25).",
        "pier": f"Pier column bars Ø32: {round((0 - ON_MAT) * 1000)} mm into the footing, ending in an L bar on its mat, "
                f"{round((COLUMN_TOP - CAP[4]) * 1000)} mm into the cap, ending in a 135-degree hook.",
        "abutments": f"Abutment wall bars Ø25: L bars standing on the footing's mat, {round((0 - ON_MAT) * 1000)} mm into it, "
                     f"and a 90-degree hook turned into the wall at the top.",
    }


# --------------------------------------------------------------------------------------------------------- geometry

def box(x0: float, x1: float, y0: float, y1: float, z0: float, z1: float) -> dict:
    """A closed box as a triangle mesh (8 points, 12 triangles wound outwards)."""
    p = [x0, y0, z0, x1, y0, z0, x1, y1, z0, x0, y1, z0, x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1]
    t = [0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7]
    return {"positions": p, "indices": t}


def extrusion(profile: list[tuple[float, float]], x0: float, x1: float) -> dict:
    """A profile in (y, z), counter-clockwise seen from +x, extruded from x0 to x1: planar polygon faces (the caps may be
    concave: the engine cuts them into triangles)."""
    faces = [{"outer": [[x1, y, z] for y, z in profile]}, {"outer": [[x0, y, z] for y, z in reversed(profile)]}]
    n = len(profile)
    for i in range(n):
        (ya, za), (yb, zb) = profile[i], profile[(i + 1) % n]
        faces.append({"outer": [[x0, ya, za], [x0, yb, zb], [x1, yb, zb], [x1, ya, za]]})
    return {"faces": faces}


# ---------------------------------------------------------------------------------------------------------- the bars

MARKS: dict[str, int] = {}      # one bar mark per family (a shape in one diameter), so the bending schedule lists a family once


class Bars:
    """The addBar steps of one batch, counted by family; ``send`` runs them as one ``edit.batch``."""

    def __init__(self, steel: str, diameters: set[int]):
        self.steel = steel
        self.diameters = diameters
        self.steps: list[dict] = []
        self.entities: Counter[str] = Counter()
        self.copies: Counter[str] = Counter()
        self.family_first: dict[str, int] = {}

    def add(self, family: str, host: str, cover: float, d: float, points: list, *, n: int = 1, pitch: float = 0.0,
            axis: tuple = (0.0, 0.0, 1.0), hooks: dict | None = None, anchors: list[str] | None = None) -> None:
        """A bar (``n`` = 1) or ``n`` copies of it ``pitch`` apart along ``axis``, made as sets of ``GROUP`` copies; ``anchors``: the
        members its ends continue into, beside its host."""
        assert round(d * 1000) in self.diameters, f"Ø{d * 1000:g} is not one of the rules' diameters"
        k0 = 0
        while k0 < n:
            k = min(GROUP, n - k0)
            shift = [axis[i] * pitch * k0 for i in range(3)]
            a: dict = {"name": family, "points": [[round(p[i] + shift[i], 6) for i in range(3)] for p in points], "diameter": d,
                       "steel": self.steel, "host": host, "cover": cover, "mark": MARKS.setdefault(family, len(MARKS) + 1)}
            if k > 1:
                a.update(count=k, spacing=pitch, direction=list(axis))
            if hooks:
                a["hooks"] = hooks
            if anchors:
                a["anchorHosts"] = list(anchors)
            self.family_first.setdefault(family, len(self.steps))
            self.steps.append({"command": "rebar.addBar", "args": a})
            self.entities[family] += 1
            self.copies[family] += k
            k0 += k

    def send(self, label: str, max_copies: int) -> tuple[float, list]:
        """The steps as ``edit.batch`` calls (one undo step each) of at most ``max_copies`` bars with progress: the seconds they
        took and each step's result. A batch is one undo step; the engine sends its bars to the windows in parts of at most 64 MB."""
        chunks: list[list[dict]] = [[]]
        size = 0
        for s in self.steps:
            k = s["args"].get("count", 1)
            if chunks[-1] and size + k > max_copies:
                chunks.append([])
                size = 0
            chunks[-1].append(s)
            size += k
        t0 = time.time()
        results: list = []
        for i, chunk in enumerate(chunks, 1):
            name = label if len(chunks) == 1 else f"{label} ({i}/{len(chunks)})"
            with lapin.batch(name, progress=True, idle=300) as batch:
                for s in chunk:
                    lapin.execute(s["command"], s["args"])
            results += batch.results or []
        return time.time() - t0, results


def hook(angle: int = 135, toward: tuple | None = None) -> dict:
    """135-degree hooks at both ends (the tails from the rules), bent toward a direction when the bar has only two points."""
    h: dict = {"angle": angle}
    if toward is not None:
        h["toward"] = list(toward)
    return {"start": dict(h), "end": dict(h)}


def count(length: float, margin: float, pitch: float) -> int:
    """How many bars ``pitch`` apart fit in ``length`` between two margins (the first and the last included)."""
    return int((length - 2 * margin) / pitch + 1e-9) + 1


def stirrup(o: tuple, u: tuple, v: tuple, u0: float, u1: float, v0: float, v1: float, gap: float = 0.04) -> tuple[list, dict]:
    """A closed stirrup in the plane through ``o`` spanned by the unit vectors ``u`` and ``v``, from (u0, v0) to (u1, v1):
    it starts and ends on the top side (v1) either side of its middle, both hooks bent 135 degrees toward the core (-v)."""
    def at(a: float, b: float) -> list:
        return [o[i] + a * u[i] + b * v[i] for i in range(3)]
    um = (u0 + u1) / 2
    pts = [at(um + gap, v1), at(u1, v1), at(u1, v0), at(u0, v0), at(u0, v1), at(um - gap, v1)]
    return pts, hook(135, tuple(-x for x in v))


def lapped(total0: float, total1: float, cuts: list[float], lap: float) -> list[tuple[float, float]]:
    """A line from total0 to total1 in lengths that end at the cuts and overlap by ``lap``."""
    ends = [total0, *cuts, total1]
    return [(ends[i] - (lap / 2 if i else 0), ends[i + 1] + (lap / 2 if i + 1 < len(ends) - 1 else 0)) for i in range(len(ends) - 1)]


# -------------------------------------------------------------------------------------------------- the reinforcement

X, Y, Z = (1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0)


def deck_bars(b: Bars, deck: str, walls: tuple[str, str]) -> None:
    c = 0.04
    # Transverse bottom bars Ø20: U bars across the width turning up into the edge beams (the hooks bent along the bridge).
    n_t = count(LENGTH, 0.12, DECK_T_PITCH)
    ut = UPSTAND_W / 2
    b.add("Deck bottom transverse Ø20 U", deck, c, 0.020,
          [[0.12, ut, 6.50], [0.12, ut, 5.05], [0.12, WIDTH - ut, 5.05], [0.12, WIDTH - ut, 6.50]], n=n_t, pitch=DECK_T_PITCH, axis=X,
          hooks={"start": {"angle": 135, "toward": list(X)}, "end": {"angle": 135, "toward": list(X)}})
    # Top transverse Ø16, halfway between.
    b.add("Deck top transverse Ø16", deck, c, 0.016, [[0.12 + DECK_T_PITCH / 2, 0.12, 5.852], [0.12 + DECK_T_PITCH / 2, WIDTH - 0.12, 5.852]],
          n=n_t - 1, pitch=DECK_T_PITCH, axis=X)
    # Longitudinal bars in three lapped lengths (40 Ø), two interleaved sets so that the laps are staggered.
    for layer, z, d, name in ((5.0725, 5.0725, 0.025, "bottom Ø25"), (5.836, 5.836, 0.016, "top Ø16")):
        for variant, (y0, cuts) in enumerate(((0.15, [9.4, 18.6]), (0.30, [10.7, 19.9]))):
            lines = count(WIDTH, y0, 0.30) if variant == 0 else count(WIDTH, y0 + 0.12, 0.30)
            segments = lapped(0.12, LENGTH - 0.12, cuts, 40 * d)
            for k, (xa, xb) in enumerate(segments):
                pts = [[xa, y0, z], [xb, y0, z]]
                into: list[str] = []
                leg = ANCHOR * d
                # The bottom bars of the end lengths turn down into the abutment wall: an L bar ANCHOR diameters deep.
                if name.startswith("bottom") and k == 0:
                    pts = [[LEG_X, y0, z - leg], [LEG_X, y0, z], [xb, y0, z]]
                    into = [walls[0]]
                elif name.startswith("bottom") and k == len(segments) - 1:
                    pts = [[xa, y0, z], [LENGTH - LEG_X, y0, z], [LENGTH - LEG_X, y0, z - leg]]
                    into = [walls[1]]
                b.add(f"Deck {name} longitudinal {'AB'[variant]}{k + 1}", deck, c, d, pts, n=lines, pitch=0.30, axis=Y,
                      anchors=into)
    # Shear links Ø12: closed rectangles in the y-z plane around a pair of longitudinal bars.
    w = 0.30
    n_y = count(WIDTH, 0.10, w) - 1
    n_x = count(LENGTH, 0.15, DECK_LINK_PITCH)
    pts, hk = stirrup((0.15, 0.10, 0.0), Y, Z, 0.0, w, DECK_BOTTOM + c + 0.006, DECK_TOP - c - 0.006)
    for j in range(n_y):
        shifted = [[p[0], p[1] + j * w, p[2]] for p in pts]
        b.add("Deck shear link Ø12", deck, c, 0.012, shifted, n=n_x, pitch=DECK_LINK_PITCH, axis=X, hooks=hk)
    # The edge beams (the upstands), each side: four bars Ø20 and closed stirrups Ø12.
    for side, (ya, yb) in (("south", (0.0, UPSTAND_W)), ("north", (WIDTH - UPSTAND_W, WIDTH))):
        ys = (ya + c + 0.006, yb - c - 0.006)
        zb, zt = 5.46, UPSTAND_TOP - c - 0.006
        for z in (zt - 0.016, zb + 0.016):
            for k, (xa, xb) in enumerate(lapped(0.12, LENGTH - 0.12, [9.4, 18.6], 0.8)):
                b.add(f"Edge beam {side} bar Ø20", deck, c, 0.020, [[xa, ys[0] + 0.016, z], [xb, ys[0] + 0.016, z]], n=2, pitch=ys[1] - ys[0] - 0.032, axis=Y)
        pts, hk = stirrup((0.15, 0.0, 0.0), Y, Z, ys[0], ys[1], zb, zt)
        b.add(f"Edge beam {side} stirrup Ø12", deck, c, 0.012, pts, n=count(LENGTH, 0.15, EDGE_STIRRUP_PITCH), pitch=EDGE_STIRRUP_PITCH, axis=X, hooks=hk)


def pier_bars(b: Bars, cap: str, columns: list[str], pads: list[str]) -> None:
    # The pier cap: Ø32 top and bottom (two rows of six), side bars Ø16, double stirrups Ø16 every 100 mm.
    c = 0.05
    x0, x1, _, _, z0, z1 = CAP
    xs = (x0 + c + 0.016 + 0.016, x1 - c - 0.016 - 0.016)
    for name, z in (("top", z1 - c - 0.016 - 0.016), ("bottom", z0 + c + 0.016 + 0.016)):
        for row, dz in enumerate((0.0, -0.036 if name == "top" else 0.036)):
            b.add(f"Pier cap {name} Ø32 row {row + 1}", cap, c, 0.032, [[xs[0], 0.12, z + dz], [xs[0], WIDTH - 0.12, z + dz]], n=6, pitch=(xs[1] - xs[0]) / 5, axis=X)
    for z in (z0 + 0.35, z0 + 0.65):
        b.add("Pier cap side Ø16", cap, c, 0.016, [[xs[0] - 0.01, 0.12, z], [xs[0] - 0.01, WIDTH - 0.12, z]], n=2, pitch=xs[1] - xs[0] + 0.02, axis=X)
    for name, ui0, ui1 in (("outer", x0 + c + 0.008, x1 - c - 0.008), ("inner", x0 + 0.5, x1 - 0.5)):
        pts, hk = stirrup((0.0, 0.1, 0.0), X, Z, ui0, ui1, z0 + c + 0.008, z1 - c - 0.008)
        b.add(f"Pier cap {name} stirrup Ø16", cap, c, 0.016, pts, n=count(WIDTH, 0.1, CAP_STIRRUP_PITCH), pitch=CAP_STIRRUP_PITCH, axis=Y, hooks=hk)
    # The columns: 16 bars Ø32, hoops Ø16 and inner ties Ø12.
    for col, pad, y in zip(columns, pads, COLUMN_Y):
        cx0, cy0 = PIER_X - COLUMN / 2, y - COLUMN / 2
        inset = c + 0.016 + 0.016
        step = (COLUMN - 2 * inset) / 4
        # They stand on the footing's mat (an L bar, the toe turned in) and end in the cap in a 135-degree hook turned in: hosted by the
        # column, anchored into its footing and the cap.
        def column_hooks(toward: tuple) -> dict:
            return {"start": {"angle": 90, "toward": list(toward)}, "end": {"angle": 135, "toward": list(toward)}}
        for v, name, toward in ((inset, "south", Y), (COLUMN - inset, "north", (0.0, -1.0, 0.0))):
            b.add(f"Pier column bars Ø32 {name} face", col, c, 0.032, [[cx0 + inset, cy0 + v, ON_MAT], [cx0 + inset, cy0 + v, COLUMN_TOP]], n=5, pitch=step, axis=X,
                  hooks=column_hooks(toward), anchors=[pad, cap])
        for u, name, toward in ((inset, "west", X), (COLUMN - inset, "east", (-1.0, 0.0, 0.0))):
            b.add(f"Pier column bars Ø32 {name} face", col, c, 0.032, [[cx0 + u, cy0 + inset + step, ON_MAT], [cx0 + u, cy0 + inset + step, COLUMN_TOP]], n=3, pitch=step, axis=Y,
                  hooks=column_hooks(toward), anchors=[pad, cap])
        for name, d, u0, u1 in (("hoop Ø16", 0.016, c + 0.008, COLUMN - c - 0.008), ("tie Ø12", 0.012, inset + step, COLUMN - inset - step)):
            pts, hk = stirrup((cx0, cy0, 0.1), X, Y, u0, u1, u0, u1)
            b.add(f"Pier column {name}", col, c, d, pts, n=count(4.0, 0.1, COLUMN_HOOP_PITCH), pitch=COLUMN_HOOP_PITCH, axis=Z, hooks=hk)
    for pad, y in zip(pads, COLUMN_Y):
        footing_mat(b, pad, PIER_X - PAD / 2, PIER_X + PAD / 2, y - PAD / 2, y + PAD / 2, PAD_PITCH, "Pier P1 pad")


def footing_mat(b: Bars, host: str, x0: float, x1: float, y0: float, y1: float, pitch: float, name: str) -> None:
    """A footing's bottom mat Ø25 (U bars turned up at their ends, the hooks bent 135 degrees along the other direction) and its top mat Ø16."""
    c = 0.075
    zb = -FOOT_T + c + 0.0125
    e = 0.05 + 0.0125
    rise = zb + 0.65
    nx, ny = count(x1 - x0, 0.125, pitch), count(y1 - y0, 0.125, pitch)
    b.add(f"{name} bottom Ø25 along x U", host, 0.05, 0.025, [[x0 + e, y0 + 0.125, rise], [x0 + e, y0 + 0.125, zb], [x1 - e, y0 + 0.125, zb], [x1 - e, y0 + 0.125, rise]],
          n=ny, pitch=pitch, axis=Y, hooks=hook(135, Y))
    b.add(f"{name} bottom Ø25 along y U", host, 0.05, 0.025, [[x0 + 0.125, y0 + e, rise - 0.05], [x0 + 0.125, y0 + e, zb + 0.025], [x0 + 0.125, y1 - e, zb + 0.025], [x0 + 0.125, y1 - e, rise - 0.05]],
          n=nx, pitch=pitch, axis=X, hooks=hook(135, X))
    zt = -0.05 - 0.008
    nxt, nyt = count(x1 - x0, 0.1, 0.2), count(y1 - y0, 0.1, 0.2)
    b.add(f"{name} top Ø16 along x", host, 0.05, 0.016, [[x0 + 0.1, y0 + 0.1, zt], [x1 - 0.1, y0 + 0.1, zt]], n=nyt, pitch=0.2, axis=Y)
    b.add(f"{name} top Ø16 along y", host, 0.05, 0.016, [[x0 + 0.1, y0 + 0.1, zt - 0.016], [x0 + 0.1, y1 - 0.1, zt - 0.016]], n=nxt, pitch=0.2, axis=X)


def abutment_bars(b: Bars, name: str, wall: str, footing: str, wx0: float, wx1: float, fx0: float, fx1: float) -> None:
    c = 0.05
    t = wx1 - wx0
    n_y = count(WIDTH, 0.10, ABUT_PITCH)
    n_z = count(5.0, 0.15, ABUT_PITCH)
    for face, x, out in (("outer", wx0 + c + 0.012 + 0.0125, -1.0), ("inner", wx1 - c - 0.012 - 0.0125, 1.0)):
        # L bars: they stand on the footing's mat, the toe turned outwards, and end under the wall's top in a 90-degree hook turned in.
        b.add(f"{name} wall vertical Ø25 {face}", wall, c, 0.025, [[x, 0.10, ON_MAT], [x, 0.10, WALL_TOP_BAR]], n=n_y, pitch=ABUT_PITCH, axis=Y,
              hooks={"start": {"angle": 90, "toward": [out, 0.0, 0.0]}, "end": {"angle": 90, "toward": [-out, 0.0, 0.0]}}, anchors=[footing])
    for face, x in (("outer", wx0 + c + 0.012 + 0.025 + 0.008), ("inner", wx1 - c - 0.012 - 0.025 - 0.008)):
        b.add(f"{name} wall horizontal Ø16 {face}", wall, c, 0.016, [[x, 0.10, 0.15], [x, WIDTH - 0.10, 0.15]], n=n_z, pitch=ABUT_PITCH, axis=Z)
    # Ties Ø12 through the wall, 135-degree hooks at both ends.
    for j in range(count(5.0, 0.2, ABUT_TIE)):
        b.add(f"{name} wall tie Ø12", wall, c, 0.012, [[wx0 + c + 0.006, 0.2, 0.2 + j * ABUT_TIE], [wx1 - c - 0.006, 0.2, 0.2 + j * ABUT_TIE]],
              n=count(WIDTH, 0.2, ABUT_TIE), pitch=ABUT_TIE, axis=Y, hooks=hook(135, Z))
    footing_mat(b, footing, fx0, fx1, -0.5, WIDTH + 0.5, ABUT_PITCH, f"{name} footing")


# ----------------------------------------------------------------------------------------------------------- the model

BRIDGE = "Road bridge"


def create_members() -> dict[str, str]:
    ids: dict[str, str] = {}
    owner = "script:bridge_rebar"

    def make(name: str, cls: str, body: dict, part: str, part_name: str, *, material: dict = CONCRETE, predefined: str | None = None) -> None:
        r = lapin.create_body(cls, body, name=name, material=material, owner=owner, ifc_bridge=BRIDGE, ifc_bridge_type="GIRDER",
                              ifc_bridge_part=part, ifc_bridge_part_name=part_name, predefined_type=predefined)
        ids[name] = r.id
        for note in getattr(r, "notes", None) or []:
            print(f"  {name}: {note}")

    with lapin.step("Bridge: concrete"):
        profile = [(0, DECK_BOTTOM), (WIDTH, DECK_BOTTOM), (WIDTH, UPSTAND_TOP), (WIDTH - UPSTAND_W, UPSTAND_TOP), (WIDTH - UPSTAND_W, DECK_TOP),
                   (UPSTAND_W, DECK_TOP), (UPSTAND_W, UPSTAND_TOP), (0, UPSTAND_TOP)]
        make("Deck", "IfcSlab", extrusion(profile, 0.0, LENGTH), "DECK", "Deck")
        make("Wearing surface", "IfcSlab", box(0.0, LENGTH, UPSTAND_W, WIDTH - UPSTAND_W, DECK_TOP, DECK_TOP + 0.08), "SURFACESTRUCTURE", "Wearing surface",
             material=ASPHALT)
        for name, wx0, wx1, fx0, fx1 in (("Abutment A1", -0.2, 1.0, -1.8, 2.6), ("Abutment A2", LENGTH - 1.0, LENGTH + 0.2, LENGTH - 2.6, LENGTH + 1.8)):
            make(f"{name} wall", "IfcWall", box(wx0, wx1, 0.0, WIDTH, 0.0, DECK_BOTTOM), "ABUTMENT", name)
            make(f"{name} footing", "IfcFooting", box(fx0, fx1, -0.5, WIDTH + 0.5, -FOOT_T, 0.0), "FOUNDATION", f"{name} foundation", predefined="PAD_FOOTING")
        x0, x1, y0, y1, z0, z1 = CAP
        make("Pier P1 cap", "IfcBeam", box(x0, x1, y0, y1, z0, z1), "PIER", "Pier P1", predefined="PIERCAP")
        for k, y in enumerate(COLUMN_Y, 1):
            make(f"Pier P1 column {k}", "IfcColumn", box(PIER_X - COLUMN / 2, PIER_X + COLUMN / 2, y - COLUMN / 2, y + COLUMN / 2, 0.0, z0), "PIER", "Pier P1")
            make(f"Pier P1 footing {k}", "IfcFooting", box(PIER_X - PAD / 2, PIER_X + PAD / 2, y - PAD / 2, y + PAD / 2, -FOOT_T, 0.0), "FOUNDATION",
                 f"Pier P1 foundation {k}", predefined="PAD_FOOTING")
    return ids


def main() -> None:
    p = argparse.ArgumentParser(description="A small road bridge with thousands of free rebars, built in the open Lapin.")
    p.add_argument("--port", type=int, help="the engine's port (else LAPIN_PORT, or the open Lapin's)")
    p.add_argument("--dry-run", action="store_true", help="count the bars it would send; nothing is sent (no engine needed)")
    p.add_argument("--density", type=float, default=1.0, help="the bars' pitches divided by this: 1 is about 4,800 sets, 0.5 about a third of them")
    p.add_argument("--max-batch", type=int, default=100000, help="most bars (with the sets' copies) in one batch; more go in several")
    p.add_argument("--no-bars", action="store_true", help="the concrete alone")
    p.add_argument("--group", type=int, default=GROUP, help="copies in one set: 3 (the benchmark's sets of three), or more for whole layers as one set (40: a footing's mat is one set)")
    a = p.parse_args()
    set_density(a.density)
    globals()["GROUP"] = max(1, a.group)

    if a.dry_run:
        steel, diameters = "B500C", {6, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32}
        ids = {k: k for k in ("Deck", "Pier P1 cap", "Pier P1 column 1", "Pier P1 column 2", "Pier P1 column 3", "Pier P1 footing 1", "Pier P1 footing 2",
                              "Pier P1 footing 3", "Abutment A1 wall", "Abutment A1 footing", "Abutment A2 wall", "Abutment A2 footing")}
    else:
        if a.port:
            lapin.connect(a.port)
        if any((e.attrs.get("owner") if hasattr(e, "attrs") else None) == "script:bridge_rebar" for e in lapin.model):
            sys.exit("This project holds a bridge of this script already: open an empty project (or undo it).")
        rules = lapin.query("rebar.rules")
        steel = rules["defaultSteel"]
        diameters = {int(round(d)) for d in rules["diameters"]}
        ids = create_members()
        print(f"Concrete: {len(ids)} members. Steel {steel}, rules' diameters {sorted(diameters)} mm.")
        if a.no_bars:
            return

    stages = [
        ("Bridge: deck and edge beams", lambda b: deck_bars(b, ids["Deck"], (ids["Abutment A1 wall"], ids["Abutment A2 wall"]))),
        ("Bridge: pier P1", lambda b: pier_bars(b, ids["Pier P1 cap"], [ids[f"Pier P1 column {k}"] for k in (1, 2, 3)], [ids[f"Pier P1 footing {k}"] for k in (1, 2, 3)])),
        ("Bridge: abutments", lambda b: (abutment_bars(b, "Abutment A1", ids["Abutment A1 wall"], ids["Abutment A1 footing"], -0.2, 1.0, -1.8, 2.6),
                                         abutment_bars(b, "Abutment A2", ids["Abutment A2 wall"], ids["Abutment A2 footing"], LENGTH - 1.0, LENGTH + 0.2, LENGTH - 2.6, LENGTH + 1.8))),
    ]
    total_entities = total_copies = 0
    total_time = 0.0
    all_bars: list[Bars] = []
    made: list[tuple[Bars, list]] = []
    for label, build in stages:
        b = Bars(steel, diameters)
        build(b)
        all_bars.append(b)
        entities, copies = len(b.steps), sum(b.copies.values())
        total_entities += entities
        total_copies += copies
        if a.dry_run:
            print(f"{label}: {entities} bars as sets, {copies} with the sets' copies")
            continue
        print(f"{label}: sending {entities} rebar.addBar ({copies} bars with the copies)…", file=sys.stderr)
        seconds, results = b.send(label, a.max_batch)
        total_time += seconds
        made.append((b, results))
        print(f"{label}: {entities} entities, {copies} bars in {seconds:.1f} s")
        print("  " + anchorage_notes()[("deck", "pier", "abutments")[len(made) - 1]])
    if a.dry_run:
        fam: Counter[str] = Counter()
        for b in all_bars:
            fam.update(b.entities)
        for name, n in sorted(fam.items(), key=lambda kv: -kv[1])[:60]:
            print(f"  {n:5d}  {name}")
        print(f"{total_entities} rebar.addBar entities, {total_copies} bars with the sets' copies (dry run).")
        return

    # A summary from the bending schedule: rows by mark (one per bar shape and diameter).
    schedule = lapin.query("rebar.bendingSchedule")
    cols = schedule["columns"]
    rows = schedule["rows"]
    n_idx, len_idx, mass_idx = cols.index("No."), cols.index("Total (m)"), cols.index("Mass (kg)")
    print(f"\n{total_entities} bar sets ({total_copies} bars with the copies) in {total_time:.1f} s of rebar batches "
          f"({total_copies / total_time:.0f} bars/s); {len(rows)} marks in the bending schedule.")
    print(f"Bars in the schedule: {sum(r[n_idx] for r in rows):.0f}; developed length {sum(r[len_idx] for r in rows) / 1000:.1f} km; "
          f"steel {sum(r[mass_idx] for r in rows) / 1000:.1f} t.")
    # The cover, anchorage and bend checks (the bar's own issues) on the first set of every family, each point against the member
    # it lies in (its host, or one it is anchored into); a failed step would have refused the batch.
    problems = []
    embedded: dict[str, list] = {}
    for b, results in made:
        for family, first in b.family_first.items():
            described = lapin.query("rebar.describeBar", {"id": results[first]["id"]})
            for issue in described.get("issues") or []:
                problems.append(f"{family}: {issue.get('message', issue)}")
            if described.get("anchored"):
                embedded[family] = described["anchored"]
    print(f"Checks on one set of each of {sum(len(b.family_first) for b in all_bars)} families: " + ("none flagged." if not problems else f"{len(problems)} flagged."))
    for line in problems[:20]:
        print("  " + line)
    if embedded:
        print("Anchored into the neighbouring members (the length each bar has in it, its bends and hooks included):")
        for family, into in embedded.items():
            print(f"  {family}: " + ", ".join(f"{x['name']} {x['length'] * 1000:.0f} mm" if x.get("length") is not None else x["name"] for x in into))
    print("Done: one undo step per batch (Edit > Undo takes a batch back).")


if __name__ == "__main__":
    main()
