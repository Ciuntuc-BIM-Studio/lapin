"""Rooms and their neighbours (docs/python.md, *Rooms and their neighbours*; decision 1030): which rooms are next to
which, and the walls, slabs or roofs between them, worked out from the exact faces the engine builds
(``element.bodies``), with the standard library alone: topologicpy is not needed.

How: two rooms are neighbours where a face of one looks at a face of the other: parallel, facing each other, at most
``max_gap`` apart along their normal (a wall's or a floor's thickness), and overlapping, seen through one another, by at
least ``min_area``. Lapin's rooms stop at the walls' faces, so across a wall the gap is its thickness; a room's top
reaches its storey's height, into the floor above, so the room over it meets it with no gap at all. What stands between
them is found by asking which of the ``through`` elements hold points of that gap (inside a closed body: a ray crossing
its faces an odd number of times, an opening's hole let through): a few points in each piece of the overlap, in the
middle of the gap, or just either side of the faces where there is none.

Approximations, said: the overlap is measured between the faces' outlines (their holes, a room's islands, are not taken
out); a separator thicker than ``max_gap``, or two rooms farther apart, are not neighbours.
"""

from __future__ import annotations

import math
from typing import TYPE_CHECKING, Any, Iterable

if TYPE_CHECKING:  # pragma: no cover
    from ._client import Lapin

#: What stands between two rooms by default: the elements that bound them.
THROUGH = ("IfcWall", "IfcWallStandardCase", "IfcCurtainWall", "IfcSlab", "IfcRoof", "IfcCovering")
#: The ray a point-in-solid test casts: not along an axis, so it seldom meets an edge or a vertex.
_RAY = (0.4817, 0.6143, 0.6249)
#: Elements' bodies asked for at once.
_CHUNK = 200


# ---------------------------------------------------------------- vectors


def _sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def _cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def _unit(a):
    n = math.sqrt(_dot(a, a))
    return (a[0] / n, a[1] / n, a[2] / n) if n > 1e-15 else (0.0, 0.0, 0.0)


def _newell(ring):
    n = [0.0, 0.0, 0.0]
    for i, a in enumerate(ring):
        b = ring[(i + 1) % len(ring)]
        n[0] += (a[1] - b[1]) * (a[2] + b[2])
        n[1] += (a[2] - b[2]) * (a[0] + b[0])
        n[2] += (a[0] - b[0]) * (a[1] + b[1])
    return tuple(n)


def _basis(n):
    """Two axes across a normal, the same for a normal and its opposite (so facing faces share them)."""
    c = n if max(n, key=abs) > 0 else (-n[0], -n[1], -n[2])
    ref = (0.0, 0.0, 1.0) if abs(c[2]) < 0.9 else (1.0, 0.0, 0.0)
    u = _unit(_cross(ref, c))
    return u, _cross(c, u), c


# ---------------------------------------------------------------- planar polygons in 2D


def _area2(poly) -> float:
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly))) / 2


def _triangles(poly) -> list:
    """A simple polygon cut into triangles (ear clipping), each counter-clockwise."""
    pts = list(poly) if _area2(poly) > 0 else list(reversed(poly))
    idx = list(range(len(pts)))
    out = []

    def inside(p, a, b, c):
        def side(p, q, r):
            return (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
        return side(a, b, p) >= -1e-12 and side(b, c, p) >= -1e-12 and side(c, a, p) >= -1e-12

    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b, c = pts[i0], pts[i1], pts[i2]
            if (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]) <= 1e-14:
                continue  # reflex or flat
            if any(inside(pts[j], a, b, c) for j in idx if j not in (i0, i1, i2)):
                continue
            out.append((a, b, c))
            idx.pop(k)
            break
        else:  # no ear (a degenerate outline): the rest as a fan
            out.extend((pts[idx[0]], pts[idx[i]], pts[idx[i + 1]]) for i in range(1, len(idx) - 1))
            return [t for t in out if _area2(t) > 1e-12]
    if len(idx) == 3:
        out.append(tuple(pts[i] for i in idx))
    return [t for t in out if _area2(t) > 1e-12]


def _clip(subject, clipper):
    """A convex polygon clipped by a convex counter-clockwise one (Sutherland–Hodgman)."""
    out = list(subject)
    for i in range(len(clipper)):
        if not out:
            return []
        a, b = clipper[i], clipper[(i + 1) % len(clipper)]
        inp, out = out, []

        def keep(p):
            return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) >= -1e-12

        def cut(p, q):
            d1 = (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])
            d2 = (b[0] - a[0]) * (q[1] - a[1]) - (b[1] - a[1]) * (q[0] - a[0])
            t = d1 / (d1 - d2)
            return (p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t)

        for k in range(len(inp)):
            p, q = inp[k - 1], inp[k]
            if keep(q):
                if not keep(p):
                    out.append(cut(p, q))
                out.append(q)
            elif keep(p):
                out.append(cut(p, q))
    return out


def _in_polygon(p, poly) -> bool:
    inside = False
    for i in range(len(poly)):
        a, b = poly[i - 1], poly[i]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < a[0] + (p[1] - a[1]) * (b[0] - a[0]) / (b[1] - a[1]):
            inside = not inside
    return inside


# ---------------------------------------------------------------- faces and bodies


class _Face:
    __slots__ = ("outer", "holes", "n", "d", "lo", "hi", "_tris")

    def __init__(self, outer, holes):
        self.outer, self.holes = outer, holes
        self.n = _unit(_newell(outer))
        self.d = _dot(self.n, outer[0])
        self.lo = tuple(min(p[k] for p in outer) for k in range(3))
        self.hi = tuple(max(p[k] for p in outer) for k in range(3))
        self._tris = None

    def flat(self, ring, basis):
        u, v, _ = basis
        return [(_dot(p, u), _dot(p, v)) for p in ring]

    def triangles(self, basis):
        if self._tris is None:
            self._tris = _triangles(self.flat(self.outer, basis))
        return self._tris


def _faces(element: dict) -> list[list[_Face]]:
    """An element's parts, each its faces."""
    parts = []
    for p in element.get("parts") or []:
        v = [tuple(map(float, x)) for x in p["vertices"]]
        faces = []
        for f in p["faces"]:
            outer = [v[i] for i in f["outer"]]
            if len(outer) < 3:
                continue
            face = _Face(outer, [[v[i] for i in h] for h in f.get("holes") or [] if len(h) >= 3])
            if face.n != (0.0, 0.0, 0.0):
                faces.append(face)
        if faces:
            parts.append(faces)
    return parts


def _box(parts):
    pts = [f for faces in parts for f in faces]
    return (tuple(min(f.lo[k] for f in pts) for k in range(3)), tuple(max(f.hi[k] for f in pts) for k in range(3)))


def _near(a, b, gap) -> bool:
    return all(a[0][k] - gap <= b[1][k] and b[0][k] - gap <= a[1][k] for k in range(3))


def _inside(point, faces) -> bool:
    """Whether a point is inside a closed part: its ray crosses its faces (holes let through) an odd number of times."""
    crossings = 0
    for f in faces:
        den = _dot(f.n, _RAY)
        if abs(den) < 1e-12:
            continue
        t = (f.d - _dot(f.n, point)) / den
        if t <= 1e-9:
            continue
        q = (point[0] + _RAY[0] * t, point[1] + _RAY[1] * t, point[2] + _RAY[2] * t)
        if not all(f.lo[k] - 1e-9 <= q[k] <= f.hi[k] + 1e-9 for k in range(3)):
            continue
        basis = _basis(f.n)
        flat = (_dot(q, basis[0]), _dot(q, basis[1]))
        if _in_polygon(flat, f.flat(f.outer, basis)) and not any(_in_polygon(flat, f.flat(h, basis)) for h in f.holes):
            crossings += 1
    return crossings % 2 == 1


# ---------------------------------------------------------------- what faces each other


def _facing(a: list[list[_Face]], b: list[list[_Face]], max_gap: float, min_area: float, tol: float):
    """The faces of room a looking at faces of room b: for each pair, a's outward normal, the gap, the overlap's area and
    a few points of the overlap on a's face."""
    out = []
    for fa in (f for faces in a for f in faces):
        for fb in (f for faces in b for f in faces):
            if _dot(fa.n, fb.n) > -0.995:
                continue
            gap = _dot(fa.n, fb.outer[0]) - fa.d
            if gap < -tol or gap > max_gap + tol:
                continue
            # Seen along the normal, their outlines must overlap.
            if any(fa.hi[k] + max_gap < fb.lo[k] or fb.hi[k] + max_gap < fa.lo[k] for k in range(3)):
                continue
            basis = _basis(fa.n)
            pieces = []
            for ta in fa.triangles(basis):
                for tb in fb.triangles(basis):
                    piece = _clip(ta, tb)
                    if len(piece) >= 3 and _area2(piece) > 1e-6:
                        pieces.append(piece)
            area = sum(_area2(p) for p in pieces)
            if area < min_area:
                continue
            u, v, c = basis
            k = _dot(c, fa.n)  # the basis's normal is a's, or its opposite
            samples = []
            for piece in sorted(pieces, key=_area2, reverse=True)[:6]:
                cx = sum(p[0] for p in piece) / len(piece)
                cy = sum(p[1] for p in piece) / len(piece)
                for (x, y) in [(cx, cy), *[((cx + p[0]) / 2, (cy + p[1]) / 2) for p in piece[:4]]]:
                    # Back on a's plane: x u + y v + (its distance along the basis's normal) c.
                    w = fa.d * k
                    samples.append((u[0] * x + v[0] * y + c[0] * w, u[1] * x + v[1] * y + c[1] * w, u[2] * x + v[2] * y + c[2] * w))
            out.append((fa.n, max(gap, 0.0), area, samples))
    return out


def _probes(n, gap, samples, tol):
    """Points of the gap between two faces: across it, or (no gap: one room reaches into what is between) either side."""
    if gap > tol:
        steps = (0.25, 0.5, 0.75)
        return [(p[0] + n[0] * gap * s, p[1] + n[1] * gap * s, p[2] + n[2] * gap * s) for p in samples for s in steps]
    e = 0.05
    return [(p[0] + n[0] * s, p[1] + n[1] * s, p[2] + n[2] * s) for p in samples for s in (-e, e)]


def _ids(ids: Any) -> list[str]:
    from ._topologic import _ids as ids_of

    return ids_of(ids)


def _bodies(lapin: "Lapin", ids: Iterable[str]) -> list[dict]:
    ids = list(dict.fromkeys(ids))
    out = []
    for i in range(0, len(ids), _CHUNK):
        out.extend(lapin.query("element.bodies", {"ids": ids[i:i + _CHUNK]}).get("elements") or [])
    return out


def room_adjacency(lapin: "Lapin", ids: Any = None, *, through: Any = None, max_gap: float = 1.0, min_area: float = 0.1,
                   tolerance: float = 0.002) -> dict[str, list[dict]]:
    """See ``lapinbim.room_adjacency``."""
    model = lapin.model
    asked = [e.id for e in model.of("IfcSpace")] if ids is None else _ids(ids)
    rooms = [e for e in _bodies(lapin, asked) if e.get("ifcClass") == "IfcSpace"]
    shapes = {e["id"]: _faces(e) for e in rooms}
    shapes = {k: v for k, v in shapes.items() if v}
    boxes = {k: _box(v) for k, v in shapes.items()}
    result: dict[str, list[dict]] = {k: [] for k in shapes}

    # The rooms facing each other, and where to look between them.
    pairs = []
    keys = list(shapes)
    for i, a in enumerate(keys):
        for b in keys[i + 1:]:
            if not _near(boxes[a], boxes[b], max_gap + tolerance):
                continue
            seen = _facing(shapes[a], shapes[b], max_gap, min_area, tolerance)
            if seen:
                pairs.append((a, b, seen))
    if not pairs:
        return result

    # What could stand between them: the elements of those classes (else every element but rooms), near a pair.
    classes = tuple(THROUGH if through is None else ([through] if isinstance(through, str) else through))
    if classes:
        candidates = [e.id for e in model.of(*classes)]
    else:
        candidates = [e.id for e in model if e.type not in ("IfcSpace", "IfcOpeningElement")]
    walls = {e["id"]: _faces(e) for e in _bodies(lapin, candidates) if e.get("ifcClass") != "IfcSpace"}
    walls = {k: v for k, v in walls.items() if v}
    wall_boxes = {k: _box(v) for k, v in walls.items()}

    for a, b, seen in pairs:
        area = sum(s[2] for s in seen)
        between: set[str] = set()
        for n, gap, _, samples in seen:
            probes = _probes(n, gap, samples, tolerance)
            for w, parts in walls.items():
                lo, hi = wall_boxes[w]
                for p in probes:
                    if all(lo[k] - 1e-6 <= p[k] <= hi[k] + 1e-6 for k in range(3)) and any(_inside(p, faces) for faces in parts):
                        between.add(w)
                        break
        # Up or down: by the normal of the face of a that looks at b, the most of the overlap.
        n = max(seen, key=lambda s: s[2])[0]
        direction = "up" if n[2] > 0.7 else "down" if n[2] < -0.7 else "horizontal"
        back = {"up": "down", "down": "up"}.get(direction, direction)
        result[a].append({"room": b, "through": sorted(between), "area": round(area, 4), "direction": direction})
        result[b].append({"room": a, "through": sorted(between), "area": round(area, 4), "direction": back})
    for k in result:
        result[k].sort(key=lambda x: x["room"])
    return result
