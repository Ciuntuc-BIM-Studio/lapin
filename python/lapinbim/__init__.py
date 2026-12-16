"""lapinbim: drive Lapin, the open BIM modeller on IFC, from Python (docs/python.md).

::

    import lapinbim as lapin

    w = lapin.architecture.add_wall(x1=0, y1=0, x2=5, y2=0, height=2.8)   # one undo step
    with lapin.batch("Ring of walls"):                                    # one undo step for all, sent at the end
        for a, b in [((5, 0), (5, 4)), ((5, 4), (0, 4)), ((0, 4), (0, 0))]:
            lapin.architecture.add_wall(x1=a[0], y1=a[1], x2=b[0], y2=b[1])
    for wall in lapin.model.walls:
        print(wall.name, wall.quantities())

The module's functions use one connection, made at the first call to the open Lapin (``LAPIN_PORT``, else the engines'
host files, else the ports from 14912 probed; docs/python.md); ``lapin.connect(port)`` or ``lapin.connect(project=...)``
makes it explicitly, ``lapin.Lapin(port)`` makes another. Standard library only.
"""

from __future__ import annotations

from typing import Any, Callable

from ._version import __version__
from ._client import Batch, Deferred, Lapin, LapinError, LapinWarning, Step
from ._frame import Obj
from ._ids import global_id
from ._model import Element, Model
from ._out import Out
from ._ui import UI
from ._ref import Refs
from ._calc import Calc, CalcError
from ._layout import Layout, LayoutError, Layouts
from ._shell import Shell, Shells, layout_from_shell
from ._styles import Styles

__all__ = [
    "__version__", "Lapin", "LapinError", "LapinWarning", "Batch", "Deferred", "Step", "Element", "Model", "Obj",
    "connect", "engines", "client", "close", "call", "execute", "query", "preview", "undo", "redo", "save", "export_mesh", "info", "quantities",
    "snapshot", "state", "batch", "step", "selection", "on", "catalogue", "ns", "command", "ui", "UI",
    "create_body", "set_body", "global_id", "selected", "measure", "measure_value", "remove_measure", "watch", "unwatch",
    "bodies", "from_topologic", "to_topologic", "topologic_adjacency", "room_adjacency",
    "out", "Out",
    "ref", "Refs",
    "calc", "Calc", "CalcError",
    "layout", "Layout", "Layouts", "LayoutError",
    "shell", "Shell", "Shells", "layout_from_shell", "styles", "style", "Styles",
]

_default: Lapin | None = None

#: Questions and tools (docs/python.md, stage 4): ``lapin.ui.ask(...)``, ``@lapin.ui.tool(...)``; on the module's connection.
ui = UI(lambda: client())

#: A notebook cell's result (docs/plan-python-notebook-2.md §1.4): ``lapin.out.value(...)``, ``.table``, ``.md``, ``.chart``, ``.view``, ``.to``.
out = Out()

#: References picked in the model (decision 3504): ``lapin.ref.elements(...)``, ``edge``, ``face``, ``point``; see lapinbim._ref.
ref = Refs(lambda: client())

#: Calculation cells (decision 3506): ``lapin.calc.values`` (each name with its unit), ``lapin.calc.run(...)``; see lapinbim._calc.
calc = Calc(lambda: client())

#: Space layouts (docs/plan-space-layout.md): ``lapin.layout.from_text(...)``, ``.shell``, ``.build``, the notebook's layout cells.
layout = Layouts(lambda: client())

#: Shells (docs/plan-shell-volume.md): ``lapin.shell.get("Shell 1")`` and its footprints per storey, ``.push``, ``.build``.
shell = Shells(lambda: client())
#: Layout styles (docs/plan-shell-volume.md §2.5): ``lapin.styles.save(name, rules)``, ``style(name, **overrides)``.
styles = Styles(lambda: client())
style = styles


def connect(port: int | None = None, **options: Any) -> Lapin:
    """The module's connection, made anew: to ``port``, else the open engine (with several open, the one whose
    ``project=`` or ``product=`` matches)."""
    global _default
    if _default is not None:
        _default.close()
    _default = Lapin(port, **options)
    return _default


def engines() -> list[dict]:
    """The open Lapins on this computer, each as its engine says (``engine.hello``): port, product, version, pid, project."""
    from ._discovery import find_engines

    return find_engines()


def client() -> Lapin:
    """The module's connection, made at the first call."""
    if _default is None or _default.closed:
        return connect()
    return _default


def close() -> None:
    global _default
    if _default is not None:
        _default.close()
        _default = None


def call(method: str, params: dict | None = None, timeout: float | None = None) -> Any:
    return client().call(method, params, timeout)


def execute(command: str, args: dict | None = None) -> Any:
    return client().execute(command, args)


def query(name: str, args: dict | None = None) -> Any:
    return client().query(name, args)


def preview(command: str, args: dict | None = None) -> Any:
    return client().preview(command, args)


def undo() -> None:
    client().undo()


def redo() -> None:
    client().redo()


def save(path: str | None = None) -> Any:
    return client().save(path)


def export_mesh(path: str | None = None, *, ids: Any = None, format: str = "glb", **options: Any) -> Any:
    """The model, or only the elements ``ids``, as a 3D mesh (``project.exportMesh``): see ``Lapin.export_mesh``."""
    return client().export_mesh(path, ids=ids, format=format, **options)


def info() -> Obj:
    return client().info()


def quantities(id: str | Element) -> Any:
    return client().quantities(id)


def create_body(ifc_class: str, body: Any, **options: Any) -> Any:
    """An element whose body this program computes (``element.createBody``): see ``Lapin.create_body``."""
    return client().create_body(ifc_class, body, **options)


def room_adjacency(ids: Any = None, *, through: Any = None, max_gap: float = 1.0, min_area: float = 0.1,
                   tolerance: float = 0.002) -> dict[str, list[dict]]:
    """Each room's neighbours and the elements between them, worked out from the rooms' and the elements' exact faces
    (``element.bodies``), without topologicpy (docs/python.md, *Rooms and their neighbours*).

    ``{room GlobalId: [{"room": its neighbour's GlobalId, "through": [GlobalIds of the walls, slabs… between them],
    "area": m² of the faces across from each other, "direction": "horizontal" | "up" | "down"}, …]}``, every room asked
    for listed (an empty list: no neighbour). Two rooms are neighbours when a face of one looks at a face of the other,
    parallel, at most ``max_gap`` apart (the thickest wall or floor counted), across at least ``min_area``; what stands
    between them is what ``through`` names (default: walls, curtain walls, slabs, roofs and coverings) found there;
    ``through`` empty: whatever element is there. Rooms that touch (a room divider) have nothing between them.

    ``ids``: rooms, a storey (its rooms), or None (every room of the model).
    """
    return client().room_adjacency(ids, through=through, max_gap=max_gap, min_area=min_area, tolerance=tolerance)


def set_body(id: Any, body: Any, **options: Any) -> Any:
    """A new body for an element made by ``create_body`` (``element.setBody``), its GlobalId kept."""
    return client().set_body(id, body, **options)


def bodies(ids: Any, layers: str | None = None) -> Any:
    """The elements' bodies, exact: their parts' points and planar faces with holes (``element.bodies``)."""
    return client().bodies(ids, layers)


def from_topologic(topology: Any, ifc_class: str = "IfcBuildingElementProxy", *, storey: Any = None, name: Any = None,
                   global_id: Any = None, attrs: dict | None = None, material: Any = None, owner: str = "script:topologic",
                   as_parts: bool = False, **options: Any) -> Any:
    """A topologicpy topology as a Lapin element of ``ifc_class`` (docs/python.md, *Using topologicpy*).

    - A Face, Shell or Cell is one element: its faces as they are, holes kept; a face that is not planar (a sphere's) goes
      as its triangles. A CellComplex is one element with a part per cell, each named by its cell's dictionary.
    - A list or a Cluster is one element per member (a list of results); ``as_parts=True`` makes it one element with a part
      per member. ``name`` and ``global_id`` may then be lists; a single ``global_id`` is a namespace each member's
      stable id is made in (``lapinbim.global_id(str(i), global_id)``).
    - The topology's dictionary goes with the element as its ``attrs`` (``attrs`` given here win); its ``name`` key names
      the element when ``name`` is not given.
    - ``global_id`` naming an element the model has (made by an earlier run): its body is set again (``set_body``), its
      GlobalId kept, renamed if ``name`` differs, its ``attrs`` set again from the dictionary (and ``attrs``). So a script
      run again updates what it made instead of adding a copy.

    topologicpy is the user's own, imported only now; without it, ``ModuleNotFoundError`` says which Python runs and how
    to install it. Other options go to ``create_body`` (``placement``, ``units``, ``type``, ``predefined_type``…).
    """
    return client().from_topologic(topology, ifc_class, storey=storey, name=name, global_id=global_id, attrs=attrs,
                                   material=material, owner=owner, as_parts=as_parts, **options)


def to_topologic(ids: Any, kind: str = "cells", *, layers: str | None = None, tolerance: float = 0.0001) -> Any:
    """Lapin's elements as topologicpy topologies, from their exact faces (``element.bodies``; docs/python.md).

    ``ids``: GlobalIds, elements, or a storey's id (what it contains). Each element is a Cell when its body closes (a
    wall's layers one Cell of them), else a Shell or a Cluster of its faces, with the dictionary ``IFC_global_id``,
    ``IFC_name``, ``IFC_type`` (topologicpy's own IFC keys) and ``lapin_storey``. ``kind``: ``"cells"`` (a list, one per
    element), ``"cellcomplex"`` (one CellComplex of the Cells, the faces where they touch shared, each cell keeping its
    dictionary: rooms and the walls between them for adjacency) or ``"cluster"``. ``layers``: ``"core"`` or
    ``"noFinishes"`` takes layered elements without their finishes.
    """
    return client().to_topologic(ids, kind, layers=layers, tolerance=tolerance)


def topologic_adjacency(cellcomplex: Any) -> dict[str, list[str]]:
    """Each cell of a CellComplex made by ``to_topologic`` (by its GlobalId) and the GlobalIds of the cells it shares a face with."""
    from ._topologic import _tp, adjacency

    return adjacency(_tp(), cellcomplex)


def snapshot() -> Obj:
    return client().snapshot()


def state() -> Obj:
    return client().state()


def batch(label: str | None = None, *, progress: Any = None, idle: float | None = None, timeout: float | None = None) -> Batch:
    return client().batch(label, progress=progress, idle=idle, timeout=timeout)


def step(label: str | None = None) -> Step:
    """``with lapin.step("Facades"):`` one undo step, each command answered at once; rolled back if the block raises."""
    return client().step(label)


def selection() -> list[Element]:
    """What the window has selected now, as elements."""
    return client().selection()


def selected() -> list[Obj]:
    """What the window has selected now, each with its GlobalId, class, name, storey, assembly path and box."""
    return client().selected()


def measure(name: str, **definition: Any) -> Any:
    """A named measure kept by the engine (``measure.define``): see ``Lapin.measure``."""
    return client().measure(name, **definition)


def measure_value(name: str) -> Any:
    return client().measure_value(name)


def remove_measure(name: str) -> bool:
    return client().remove_measure(name)


def watch(ids: Any = None, measures: Any = None, *, script: str | None = None) -> Any:
    """Be told (the ``watch`` event) when elements or measures change; a project script's watch with ``script``."""
    return client().watch(ids, measures, script=script)


def unwatch(watch: str | None = None, *, script: str | None = None) -> Any:
    return client().unwatch(watch, script=script)


def on(event: str, handler: Callable[..., Any]) -> Callable[[], None]:
    return client().on(event, handler)


def catalogue(refresh: bool = False):
    return client().catalogue(refresh)


def ns(name: str):
    return client().ns(name)


def command(name: str):
    return client().command(name)


def __getattr__(name: str) -> Any:
    # lapin.model, lapin.architecture, lapin.element…: the module's connection's.
    if name.startswith("_"):
        raise AttributeError(name)
    if name == "easy":  # the short API (lapinbim.easy), a module and not a command namespace
        import importlib

        return importlib.import_module(".easy", __name__)
    return getattr(client(), name)
