"""Lapin and topologicpy: the rooms of a storey as a CellComplex and their adjacency, and a shape topologicpy makes pushed
into Lapin (docs/python.md, *Using topologicpy*).

topologicpy (https://github.com/wassimj/topologicpy, LGPL-3.0) is yours to install in the Python that runs this; Lapin
neither ships it nor needs it, and this script imports it only when it runs::

    conda create -n topology -c conda-forge python=3.11 pythonocc-core     # once: PythonOCC, which topologicpy runs on
    conda run -n topology python -m pip install topologicpy lapinbim

    python python/examples/topologic_bridge.py                     # against the open Lapin (the app, or pnpm dev)
    python python/examples/topologic_bridge.py --storey "Ground floor" --no-push

In Lapin's Script panel choose that environment's Python in Preferences → Python, open this file and Run it.

1. The rooms of the storey (the selected rooms, else every room of the ground floor) and its walls become topologicpy
   Cells (``lapin.to_topologic``, from the engine's exact faces), joined in one CellComplex: where a room meets a wall the
   two share a face. Two rooms are neighbours when they share a face, or a wall between them does. Each room's
   neighbours are printed, with the walls between them.
2. A prism made by topologicpy (an L-shaped CellComplex of two cells, its dictionary naming it) goes into Lapin beside
   the rooms as one element with a part per cell (``lapin.from_topologic``). Its GlobalId is made from a name, so running
   the script again updates the same element rather than adding another.

MIT, Lapin's own example (Ciuntuc BIM Studio).
"""

from __future__ import annotations

import argparse
import os

import lapinbim as lapin


def rooms_and_walls(storey_name: str | None):
    """The rooms (the selected ones, else the storey's) and the walls of their storey."""
    rooms = [e for e in lapin.selection() if e.type == "IfcSpace"]
    if rooms:
        storey = lapin.model[rooms[0].storey]
    else:
        storey = lapin.model.storey(storey_name) if storey_name else lapin.model.storey()
        rooms = [r for r in lapin.model.of("IfcSpace") if r.storey == storey.id]
    walls = [w for w in lapin.model.of("IfcWall", "IfcWallStandardCase", "IfcCurtainWall") if w.storey == storey.id]
    return storey, rooms, walls


def neighbours(rooms, walls) -> dict[str, list[tuple[str, list[str]]]]:
    """Each room's neighbouring rooms, and the walls between each two (none: they touch). A room and a wall are adjacent
    in the CellComplex when they share a face; two rooms are neighbours through a wall when their faces on it lie on its
    two sides, one across from the other (two rooms along the same side of a long wall are not)."""
    from topologicpy.Dictionary import Dictionary
    from topologicpy.Face import Face
    from topologicpy.Topology import Topology
    from topologicpy.Vertex import Vertex

    cc = lapin.to_topologic([*rooms, *walls], kind="cellcomplex")
    adjacency = lapin.topologic_adjacency(cc)
    cells = {}
    for c in Topology.Cells(cc):
        d = Topology.Dictionary(c)
        gid = (d if isinstance(d, dict) else Dictionary.PythonDictionary(d)).get("IFC_global_id")
        if gid:
            cells[gid] = c

    def faces_on(room, wall):
        out = []
        for f in Topology.SharedFaces(cells[room], cells[wall], silent=True) or []:
            n = Face.Normal(f)
            out.append((n, [Vertex.Coordinates(v) for v in Topology.Vertices(f)]))
        return out

    def across(a, b) -> bool:
        """Two faces parallel, on planes apart, overlapping when one is seen through the other."""
        (n, pa), (m, pb) = a, b
        if abs(sum(x * y for x, y in zip(n, m))) < 0.99:
            return False
        if abs(sum((q - p) * x for p, q, x in zip(pa[0], pb[0], n))) < 0.001:
            return False  # the same plane: the same side of the wall
        ref = (0.0, 0.0, 1.0) if abs(n[2]) < 0.9 else (1.0, 0.0, 0.0)
        u = [n[1] * ref[2] - n[2] * ref[1], n[2] * ref[0] - n[0] * ref[2], n[0] * ref[1] - n[1] * ref[0]]
        v = [n[1] * u[2] - n[2] * u[1], n[2] * u[0] - n[0] * u[2], n[0] * u[1] - n[1] * u[0]]
        span = lambda pts, axis: (min(sum(p[i] * axis[i] for i in range(3)) for p in pts), max(sum(p[i] * axis[i] for i in range(3)) for p in pts))  # noqa: E731
        overlap = 1.0
        for axis in (u, v):
            (a0, a1), (b0, b1) = span(pa, axis), span(pb, axis)
            overlap *= max(0.0, min(a1, b1) - max(a0, b0))
        return overlap > 0.01  # m²

    room_ids = {r.id for r in rooms}
    out: dict[str, list[tuple[str, list[str]]]] = {}
    for r in rooms:
        near: dict[str, list[str]] = {}
        for other in adjacency.get(r.id, []):
            if other in room_ids:
                near.setdefault(other, [])
                continue
            mine = faces_on(r.id, other)
            for beyond in adjacency.get(other, []):
                if beyond in room_ids and beyond != r.id and any(across(a, b) for a in mine for b in faces_on(beyond, other)):
                    near.setdefault(beyond, []).append(other)
        out[r.id] = sorted(near.items())
    return out


def prism(at: tuple[float, float, float]):
    """An L of two cells made by topologicpy, its cells and itself named in their dictionaries."""
    from topologicpy.Cell import Cell
    from topologicpy.CellComplex import CellComplex
    from topologicpy.Dictionary import Dictionary
    from topologicpy.Topology import Topology
    from topologicpy.Vertex import Vertex

    x, y, z = at
    # Cell.Prism is centred on its origin: each cell's origin is its middle.
    a = Cell.Prism(origin=Vertex.ByCoordinates(x + 1.5, y + 0.5, z + 1.0), width=3, length=1, height=2)
    b = Cell.Prism(origin=Vertex.ByCoordinates(x + 0.5, y + 2.0, z + 1.0), width=1, length=2, height=2)
    a = Topology.SetDictionary(a, Dictionary.ByKeysValues(["name"], ["Long arm"]))
    b = Topology.SetDictionary(b, Dictionary.ByKeysValues(["name"], ["Short arm"]))
    cc = CellComplex.ByCells([a, b], silent=True)
    # Each cell of the complex named as the cell it came from: a vertex inside each carries its dictionary over.
    selectors = [Topology.SetDictionary(Topology.InternalVertex(c), Topology.Dictionary(c)) for c in (a, b)]
    cc = Topology.TransferDictionariesBySelectors(cc, selectors, tranCells=True)
    return Topology.SetDictionary(cc, Dictionary.ByKeysValues(["name", "made_by"], ["Topologic L", "topologicpy"]))


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    p.add_argument("--storey", help="the storey's name (else the selected rooms', else the ground floor)")
    p.add_argument("--no-push", action="store_true", help="only print the rooms' neighbours")
    p.add_argument("--port", type=int, help="the engine's port (else LAPIN_PORT, or the open Lapin's)")
    # In the Script panel the kernel's own arguments are not this script's.
    args = p.parse_args([] if os.environ.get("LAPIN_SCRIPT_KERNEL") else None)
    if args.port:
        lapin.connect(args.port)

    storey, rooms, walls = rooms_and_walls(args.storey)
    print(f"{storey.name}: {len(rooms)} rooms, {len(walls)} walls")
    if len(rooms) >= 2:
        names = {e.id: e.name for e in [*rooms, *walls]}
        for room, near in neighbours(rooms, walls).items():
            said = ", ".join(f"{names[o]}" + (f" (through {', '.join(names[w] for w in ws)})" if ws else " (touching)") for o, ws in near)
            print(f"  {names[room]}: {said or 'no neighbour'}")
    else:
        print("  Fewer than two rooms: nothing to compare (Architecture → Room places one with a click).")

    if args.no_push:
        return
    # Beside the rooms, to the east of everything on the storey.
    at = (max([0.0, *[float(w.attrs.get("x1") or 0) for w in walls], *[float(w.attrs.get("x2") or 0) for w in walls]]) + 2.0, 0.0, float(storey.attrs.get("elevation") or 0))
    r = lapin.from_topologic(prism(at), "IfcBuildingElementProxy", storey=storey.id,
                             global_id=lapin.global_id("topologic-l", "examples/topologic_bridge"))
    print(("Updated" if r.get("updated") else "Made") + f" the topologicpy L in Lapin: {r.id}")


if __name__ == "__main__":
    main()
