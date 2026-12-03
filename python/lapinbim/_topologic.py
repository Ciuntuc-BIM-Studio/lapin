"""topologicpy and Lapin (docs/python.md, *Using topologicpy*): ``from_topologic`` makes Lapin elements of topologies,
``to_topologic`` makes topologies of Lapin's elements.

topologicpy (LGPL-3.0) is the user's own: installed in their Python, never shipped with Lapin nor required by lapinbim.
It is imported here only when one of these is called; without it they raise ``ModuleNotFoundError`` saying which Python
runs and how to install it there. Everything that reads or makes a topology goes through ``_tp()``, so the tests give a
stand-in of their own.
"""

from __future__ import annotations

import contextlib
import inspect
import io
import math
import sys
from types import SimpleNamespace
from typing import TYPE_CHECKING, Any

if TYPE_CHECKING:  # pragma: no cover
    from ._client import Lapin

#: How to install a module a script imports, when its pip name or its channel differs (the Script panel's message too).
INSTALL_HINTS: dict[str, str] = {
    "topologicpy": "topologicpy runs on PythonOCC: in a conda environment, conda install -c conda-forge pythonocc-core, "
                   "then python -m pip install topologicpy (elsewhere, python -m pip install topologic_core topologicpy).",
    "OCC": "PythonOCC comes from conda-forge: conda install -c conda-forge pythonocc-core.",
    "ifcopenshell": "python -m pip install ifcopenshell (or conda install -c conda-forge ifcopenshell).",
    "cv2": "python -m pip install opencv-python.",
    "PIL": "python -m pip install pillow.",
    "yaml": "python -m pip install pyyaml.",
    "sklearn": "python -m pip install scikit-learn.",
}

#: What the dictionary of a topology made by ``to_topologic`` holds: topologicpy's own IFC keys, so its tools read them.
KEY_ID, KEY_NAME, KEY_CLASS, KEY_STOREY = "IFC_global_id", "IFC_name", "IFC_type", "lapin_storey"

#: How far a face's points may lie off its plane before it goes to Lapin as triangles (Lapin refuses more than 1 mm).
PLANARITY = 0.0005


def missing(module: str, python: str | None = None) -> str:
    """The words for a module this Python lacks: which Python runs, where to install it, and how."""
    python = python or sys.executable
    text = (f"{module} is not installed in the Python Lapin uses ({python}). Install it there, or choose another "
            f"Python in Preferences → Python.")
    hint = INSTALL_HINTS.get(module.split(".")[0])
    return f"{text} {hint}" if hint else f"{text} For example: \"{python}\" -m pip install {module.split('.')[0]}"


def _tp() -> SimpleNamespace:
    """topologicpy's classes, imported now (the first call of a helper), or a clear error."""
    try:
        from topologicpy.Cell import Cell
        from topologicpy.CellComplex import CellComplex
        from topologicpy.Cluster import Cluster
        from topologicpy.Dictionary import Dictionary
        from topologicpy.Face import Face
        from topologicpy.Shell import Shell
        from topologicpy.Topology import Topology
        from topologicpy.Vertex import Vertex
        from topologicpy.Wire import Wire
    except ImportError as e:
        err = ModuleNotFoundError(missing("topologicpy"), name="topologicpy")
        raise err from e
    return SimpleNamespace(Cell=Cell, CellComplex=CellComplex, Cluster=Cluster, Dictionary=Dictionary, Face=Face, Shell=Shell,
                           Topology=Topology, Vertex=Vertex, Wire=Wire)


def _quiet(fn, *args, **kwargs):
    """A topologicpy call with ``silent=True`` where it takes it, and what it prints anyway (its warnings, printed rather
    than raised, by the calls it makes inside) left out: what goes wrong here raises, saying what."""
    try:
        if "silent" in inspect.signature(fn).parameters:
            kwargs.setdefault("silent", True)
    except (TypeError, ValueError):
        pass
    with contextlib.redirect_stdout(io.StringIO()):
        return fn(*args, **kwargs)


# ---------------------------------------------------------------- reading a topology


def _type(tp, t) -> str:
    return str(_quiet(tp.Topology.TypeAsString, t) or "")


def dictionary_of(tp, t) -> dict:
    """A topology's dictionary as plain Python (JSON-safe values)."""
    d = _quiet(tp.Topology.Dictionary, t)
    if d is None:
        return {}
    if not isinstance(d, dict):
        d = _quiet(tp.Dictionary.PythonDictionary, d)
    return {str(k): _json(v) for k, v in (d or {}).items()}


def _json(v: Any) -> Any:
    if v is None or isinstance(v, (bool, int, str)):
        return v
    if isinstance(v, float):
        return v if math.isfinite(v) else None
    if isinstance(v, dict):
        return {str(k): _json(x) for k, x in v.items()}
    if isinstance(v, (list, tuple)):
        return [_json(x) for x in v]
    try:
        f = float(v)  # numpy's numbers
        if f.is_integer() and "int" in type(v).__name__:
            return int(f)
        return f if math.isfinite(f) else None
    except (TypeError, ValueError):
        return str(v)


def _points(tp, wire) -> list[list[float]]:
    pts = [[float(c) for c in tp.Vertex.Coordinates(v)][:3] for v in (tp.Wire.Vertices(wire) or [])]
    # A closed wire may give its first point again at its end.
    if len(pts) > 3 and _near(pts[0], pts[-1]):
        pts.pop()
    return pts


def _near(a, b, tol: float = 1e-9) -> bool:
    return all(abs(x - y) <= tol for x, y in zip(a, b))


def _newell(ring: list[list[float]]) -> list[float]:
    n = [0.0, 0.0, 0.0]
    for i, a in enumerate(ring):
        b = ring[(i + 1) % len(ring)]
        n[0] += (a[1] - b[1]) * (a[2] + b[2])
        n[1] += (a[2] - b[2]) * (a[0] + b[0])
        n[2] += (a[0] - b[0]) * (a[1] + b[1])
    return n


def _planar(outer: list[list[float]], holes: list[list[list[float]]], tol: float) -> bool:
    n = _newell(outer)
    length = math.sqrt(sum(c * c for c in n))
    if length < 1e-12:
        return False
    n = [c / length for c in n]
    o = outer[0]
    return all(abs(sum((p[k] - o[k]) * n[k] for k in range(3))) <= tol for ring in [outer, *holes] for p in ring)


def faces_of(tp, t, planarity: float = PLANARITY) -> list[dict]:
    """A topology's faces as Lapin's polygon faces ``{"outer": [[x, y, z], …], "holes": [...]}``: each as topologicpy has
    it, holes kept; a face not planar within ``planarity`` (a curved face of a sphere) as its triangles."""
    out: list[dict] = []
    kind = _type(tp, t)
    faces = [t] if kind == "Face" else (_quiet(tp.Topology.Faces, t) or [])
    for f in faces:
        outer = _points(tp, _quiet(tp.Face.ExternalBoundary, f))
        holes = [h for h in (_points(tp, w) for w in (tp.Face.InternalBoundaries(f) or [])) if len(h) >= 3]
        if len(outer) >= 3 and _planar(outer, holes, planarity):
            out.append({"outer": outer, "holes": holes} if holes else {"outer": outer})
            continue
        for tri in _quiet(tp.Face.Triangulate, f) or []:
            ring = _points(tp, _quiet(tp.Face.ExternalBoundary, tri))
            if len(ring) >= 3:
                out.append({"outer": ring})
    return orient(out)


def orient(faces: list[dict]) -> list[dict]:
    """A closed surface's faces turned so each edge is met once each way, all facing out (as Lapin measures a volume); a
    surface that is not closed (an edge not shared by two faces) is left as it is."""
    if not faces:
        return faces
    key = lambda p: (round(p[0], 6), round(p[1], 6), round(p[2], 6))  # noqa: E731
    loops = lambda f: [f["outer"], *f.get("holes", [])]  # noqa: E731
    edges: dict[tuple, list[int]] = {}
    for i, f in enumerate(faces):
        for ring in loops(f):
            for a, b in zip(ring, ring[1:] + ring[:1]):
                ka, kb = key(a), key(b)
                if ka != kb:
                    edges.setdefault((min(ka, kb), max(ka, kb)), []).append(i)
    if any(len(v) != 2 for v in edges.values()):
        return faces

    directed = []
    for f in faces:
        runs = set()
        for ring in loops(f):
            for a, b in zip(ring, ring[1:] + ring[:1]):
                if key(a) != key(b):
                    runs.add((key(a), key(b)))
        directed.append(runs)

    flip: list[bool | None] = [None] * len(faces)
    for start in range(len(faces)):
        if flip[start] is not None:
            continue
        flip[start] = False
        stack = [start]
        while stack:
            i = stack.pop()
            for a, b in directed[i]:
                if flip[i]:
                    a, b = b, a
                for j in edges[(min(a, b), max(a, b))]:
                    # Its neighbour must run the edge the other way (b → a): one running it a → b as it is is turned.
                    if j != i and flip[j] is None:
                        flip[j] = (a, b) in directed[j]
                        stack.append(j)
    turned = [_turn(f) if flip[i] else f for i, f in enumerate(faces)]
    # Facing out: the signed volume (the divergence theorem over each face's area vector) is positive.
    volume = sum(sum(c * n for c, n in zip(f["outer"][0], _area(f))) for f in turned) / 3
    return [_turn(f) for f in turned] if volume < 0 else turned


def _area(f: dict) -> list[float]:
    n = _newell(f["outer"])
    for h in f.get("holes", []):
        m = _newell(h)
        n = [a + b for a, b in zip(n, m)]  # a hole runs the other way: its vector already subtracts
    return [c / 2 for c in n]


def _turn(f: dict) -> dict:
    g = {"outer": list(reversed(f["outer"]))}
    if f.get("holes"):
        g["holes"] = [list(reversed(h)) for h in f["holes"]]
    return g


def _members(tp, t) -> list:
    """What a Cluster holds, each a topology of its own; a list's items."""
    if isinstance(t, (list, tuple)):
        return list(t)
    if _type(tp, t) == "Cluster":
        return list(_quiet(tp.Cluster.FreeTopologies, t) or [])
    return [t]


def _name_in(d: dict) -> str | None:
    for k in ("name", "Name", KEY_NAME, "label", "Label"):
        if isinstance(d.get(k), str) and d[k].strip():
            return d[k].strip()
    return None


def body_of(tp, t, *, planarity: float = PLANARITY) -> dict:
    """A topology as a Lapin body: a CellComplex a part per cell (named by each cell's dictionary), anything else one
    part of its faces."""
    if _type(tp, t) == "CellComplex":
        parts = []
        for i, c in enumerate(_quiet(tp.Topology.Cells, t) or []):
            faces = faces_of(tp, c, planarity)
            if faces:
                parts.append({"name": _name_in(dictionary_of(tp, c)) or f"Cell {i + 1}", "faces": faces})
        if parts:
            return {"parts": parts}
    faces = faces_of(tp, t, planarity)
    if not faces:
        raise ValueError(f"The {_type(tp, t) or 'topology'} has no face: Lapin takes Faces, Shells, Cells, CellComplexes and Clusters of them.")
    return {"faces": faces}


# ---------------------------------------------------------------- topologies to Lapin


def from_topologic(lapin: "Lapin", topology: Any, ifc_class: str = "IfcBuildingElementProxy", *, storey: Any = None,
                   name: str | list | None = None, global_id: str | list | None = None, attrs: dict | None = None,
                   material: Any = None, owner: str = "script:topologic", as_parts: bool = False,
                   planarity: float = PLANARITY, **options: Any) -> Any:
    """See ``lapinbim.from_topologic``."""
    tp = _tp()
    members = _members(tp, topology)
    single = not isinstance(topology, (list, tuple)) and len(members) == 1 and members[0] is topology
    if as_parts and not single:
        parts = []
        for i, m in enumerate(members):
            body = body_of(tp, m, planarity=planarity)
            label = _name_in(dictionary_of(tp, m)) or f"Part {i + 1}"
            parts.extend([{**p, "name": f"{label}: {p['name']}"} for p in body["parts"]] if "parts" in body else [{"name": label, **body}])
        return _push(lapin, {"parts": parts}, dictionary_of(tp, topology) if not isinstance(topology, (list, tuple)) else {},
                     ifc_class, storey, _one(name), _one(global_id), attrs, material, owner, options)
    if single:
        return _push(lapin, body_of(tp, topology, planarity=planarity), dictionary_of(tp, topology), ifc_class, storey,
                     _one(name), _one(global_id), attrs, material, owner, options)
    out = []
    for i, m in enumerate(members):
        d = dictionary_of(tp, m)
        nm = name[i] if isinstance(name, (list, tuple)) else (_name_in(d) or (f"{name} {i + 1}" if name else None))
        gid = global_id[i] if isinstance(global_id, (list, tuple)) else (_stable(str(i), global_id) if global_id else None)
        out.append(_push(lapin, body_of(tp, m, planarity=planarity), d, ifc_class, storey, nm, gid, attrs, material, owner, options))
    return out


def _one(v):
    if isinstance(v, (list, tuple)):
        raise ValueError("One topology takes one name and one global_id (lists are for a list or a Cluster of them).")
    return v


def _stable(key: str, namespace: str) -> str:
    from ._ids import global_id as make

    return make(key, namespace)


def _push(lapin, body, d, ifc_class, storey, name, gid, attrs, material, owner, options):
    values = {**d, **(attrs or {})}
    name = name or _name_in(d)
    if gid and gid in lapin.model:
        # Run again: the same element, its body and its values as the topology has them now (decision 1030).
        r = lapin.set_body(gid, body, attrs=values or None, **{k: v for k, v in options.items() if k in ("placement", "units")})
        el = lapin.model.get(gid)
        if name and el is not None and el.name != name:
            lapin.execute("element.rename", {"id": gid, "name": name})
        try:
            r["updated"] = True
        except TypeError:
            pass
        return r
    return lapin.create_body(ifc_class, body, storey=storey, name=name, global_id=gid, attrs=values or None,
                             material=material, owner=owner, **options)


# ---------------------------------------------------------------- Lapin to topologies


def _ids(ids: Any) -> list[str]:
    from ._model import Element

    if isinstance(ids, (str, Element)) or (isinstance(ids, dict) and "id" in ids):
        ids = [ids]
    out = []
    for i in ids or []:
        out.append(i.id if isinstance(i, Element) else str(i["id"]) if isinstance(i, dict) else str(i))
    return out


def bodies(lapin: "Lapin", ids: Any, layers: str | None = None) -> dict:
    """``element.bodies``: the elements' exact faces (docs/python.md)."""
    args: dict[str, Any] = {"ids": _ids(ids)}
    if layers:
        args["layers"] = layers
    return lapin.query("element.bodies", args)


def _face(tp, verts, f, tolerance):
    def wire(ring):
        return _quiet(tp.Wire.ByVertices, [tp.Vertex.ByCoordinates(*verts[i]) for i in ring], close=True, tolerance=tolerance)

    holes = [wire(h) for h in f.get("holes") or []]
    return _quiet(tp.Face.ByWires, wire(f["outer"]), holes, tolerance=tolerance)


def _solid(tp, faces, tolerance):
    """Faces as a Cell when they close, else a Shell, else a Cluster of them."""
    faces = [f for f in faces if f is not None]
    if not faces:
        return None
    for make in (lambda: _quiet(tp.Cell.ByFaces, faces, tolerance=tolerance), lambda: _quiet(tp.Shell.ByFaces, faces, tolerance=tolerance)):
        try:
            t = make()
        except Exception:  # noqa: BLE001 - topologicpy's own failure: the next way
            t = None
        if t is not None:
            return t
    return _quiet(tp.Cluster.ByTopologies, faces)


def _with(tp, t, d: dict):
    return _quiet(tp.Topology.SetDictionary, t, _quiet(tp.Dictionary.ByKeysValues, list(d.keys()), list(d.values())))


def topology_of(tp, element: dict, tolerance: float = 0.0001):
    """One element of ``element.bodies`` as one topology: its part's Cell; several parts (a wall's layers) one Cell of them
    (their CellComplex's outside); a Cluster when they do not make one. Its dictionary names it."""
    pieces = []
    for p in element.get("parts") or []:
        verts = p["vertices"]
        pieces.append(_solid(tp, [_face(tp, verts, f, tolerance) for f in p["faces"]], tolerance))
    pieces = [x for x in pieces if x is not None]
    if not pieces:
        return None
    t = pieces[0] if len(pieces) == 1 else _merged(tp, pieces, tolerance)
    d = {KEY_ID: element["id"], KEY_NAME: element.get("name") or "", KEY_CLASS: element.get("ifcClass") or "",
         KEY_STOREY: element.get("storey") or ""}
    return _with(tp, t, d)


def _merged(tp, pieces, tolerance):
    cells = [x for x in pieces if _type(tp, x) == "Cell"]
    if len(cells) == len(pieces):
        try:
            cc = _quiet(tp.CellComplex.ByCells, cells, tolerance=tolerance)
            shell = _quiet(tp.CellComplex.ExternalBoundary, cc) if cc is not None else None
            cell = _quiet(tp.Cell.ByShell, shell, tolerance=tolerance) if shell is not None else None
            if cell is not None:
                return cell
        except Exception:  # noqa: BLE001
            pass
    return _quiet(tp.Cluster.ByTopologies, pieces)


def to_topologic(lapin: "Lapin", ids: Any, kind: str = "cells", *, layers: str | None = None, tolerance: float = 0.0001) -> Any:
    """See ``lapinbim.to_topologic``."""
    if kind not in ("cells", "cell", "cellcomplex", "cluster"):
        raise ValueError(f"kind is cells, cellcomplex or cluster, not {kind!r}.")
    tp = _tp()
    r = bodies(lapin, ids, layers)
    tops = [t for t in (topology_of(tp, e, tolerance) for e in r.get("elements") or []) if t is not None]
    if kind in ("cells", "cell"):
        return tops
    if kind == "cluster":
        return _quiet(tp.Cluster.ByTopologies, tops)
    return complex_of(tp, tops, tolerance)


def complex_of(tp, tops: list, tolerance: float = 0.0001):
    """Cells as one CellComplex, the faces where they touch shared, each cell keeping its element's dictionary."""
    cells = [t for t in tops if _type(tp, t) == "Cell"]
    if not cells:
        raise ValueError("None of the elements has a closed body: a CellComplex is made of Cells.")
    cc = _quiet(tp.CellComplex.ByCells, cells, tolerance=tolerance)
    if cc is None:
        raise ValueError("topologicpy could not make a CellComplex of these cells.")
    selectors = [_quiet(tp.Topology.SetDictionary, _quiet(tp.Topology.InternalVertex, c, tolerance=tolerance), _quiet(tp.Topology.Dictionary, c)) for c in cells]
    out = _quiet(tp.Topology.TransferDictionariesBySelectors, cc, selectors, tranCells=True, tolerance=tolerance)
    return out if out is not None else cc


def adjacency(tp, cc) -> dict[str, list[str]]:
    """Each cell of a CellComplex (by its GlobalId) and the cells it shares a face with."""
    out: dict[str, list[str]] = {}
    for c in _quiet(tp.Topology.Cells, cc) or []:
        me = dictionary_of(tp, c).get(KEY_ID)
        if not me:
            continue
        near = _quiet(tp.Topology.AdjacentTopologies, c, cc, topologyType="cell") or []
        out[me] = sorted({dictionary_of(tp, n).get(KEY_ID) for n in near} - {None, me})
    return out

