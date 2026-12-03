"""Lapin and topologicpy: the rooms of a storey as a CellComplex and their adjacency, and a shape topologicpy makes pushed
into Lapin (docs/python.md, *Using topologicpy*).

topologicpy (https://github.com/wassimj/topologicpy, LGPL-3.0) is yours to install in the Python that runs this; Lapin
neither ships it nor needs it, and this script imports it only when it runs::

    conda create -n topology -c conda-forge python=3.11 pythonocc-core     # once: PythonOCC, which topologicpy runs on
    conda run -n topology python -m pip install topologicpy lapinbim

    python python/examples/topologic_bridge.py                     # against the open Lapin (the app, or pnpm dev)
    python python/examples/topologic_bridge.py --storey "Ground floor" --no-push

In Lapin's Script panel choose that environment's Python in Preferences → Python, open this file and Run it.

1. The rooms of the storey (the selected rooms, else every room of the ground floor): each room's neighbours, with the
   walls between them (``lapin.room_adjacency``, from the engine's exact faces, without topologicpy); then the rooms and
   the walls as topologicpy Cells joined in one CellComplex (``lapin.to_topologic``), where a room meets a wall the two
   share a face, for what topologicpy does beyond.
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


def complex_of(rooms, walls):
    """The rooms and walls as one topologicpy CellComplex: how many cells, and how many pairs share a face."""
    cc = lapin.to_topologic([*rooms, *walls], kind="cellcomplex")
    pairs = sum(len(v) for v in lapin.topologic_adjacency(cc).values()) // 2
    return cc, pairs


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
        # The neighbours, through what: lapinbim alone (lapin.room_adjacency reads the exact faces; no topologicpy).
        adjacency = lapin.room_adjacency(rooms)
        names = {e.id: e.name for e in lapin.model}
        for room, near in adjacency.items():
            said = ", ".join(names.get(n["room"], n["room"]) + (f" (through {', '.join(names.get(w, w) for w in n['through'])})" if n["through"] else " (touching)")
                             + ("" if n["direction"] == "horizontal" else f", {n['direction']}") for n in near)
            print(f"  {names[room]}: {said or 'no neighbour'}")
        # The same rooms and their walls in topologicpy, for what it does beyond (graphs, energy, its own analysis).
        _, pairs = complex_of(rooms, walls)
        print(f"  In topologicpy: a CellComplex of {len(rooms) + len(walls)} cells, {pairs} pairs sharing a face.")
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
