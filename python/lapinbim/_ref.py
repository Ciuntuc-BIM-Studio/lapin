"""``lapin.ref``: references to what was picked in the model (docs/python.md, *References*; decision 3504).

A notebook's reference cell (``# %% [refs]``) is Python the interface writes when elements, a point or a named part of an
element are picked in a plan or the 3D view, so it runs from a terminal as well::

    # %% [refs]
    north_walls = lapin.ref.elements("2O2Fr$t4X7Zf8NOew3FLOH", "1hOSvn6df7F8_7GcBWlRGQ")
    ridge       = lapin.ref.edge("3Bx…", "ridge")          # a named part of an element
    roof_face   = lapin.ref.face("0Kq…", "top")
    p_entry     = lapin.ref.point(12.40, 3.05, 0.00, storey="Ground floor")

- ``elements(*ids)``: a list of the elements, as ``lapin.selection()`` gives them (``.ids`` their GlobalIds).
- ``edge(id, part)``: the part's line, ``points`` (``start``, ``end``) and ``length``; ``face(id, part)``: its ``outline``,
  ``holes``, ``normal``, ``plane`` and ``area``. Metres, model coordinates. The parts are named by what they mean (a wall's
  ``axis``, ``exterior``, ``interior``, ``top``, ``bottom``, ``start``, ``end``; a floor's ``top``, ``bottom``, ``outline``;
  a beam's or a column's ``axis``; a roof's ``ridge``, ``eave``, ``top``), so they survive the element being rebuilt; a
  raw ``face:3`` or ``edge:12`` of the body works too, marked ``fragile``. ``lapin.ref.parts(id)`` lists an element's.
- ``point(x, y, z, storey=None)``: a point; with a storey (its name or id), z is over the storey's elevation and
  ``world`` is the point in the model.

A reference is read when it is made: one whose element is gone fails there, saying which name and how many are gone
(``north_walls: 1 of 2 walls no longer exists: 1hOS…``); Re-pick in the notebook makes it again.
"""

from __future__ import annotations

import math
import re
import sys
from typing import TYPE_CHECKING, Any, Callable, Iterable

from ._client import LapinError
from ._model import Element

if TYPE_CHECKING:
    from ._client import Lapin

Point = tuple[float, float, float]

_ASSIGNED = re.compile(r"^\s*([A-Za-z_][A-Za-z0-9_]*)\s*(?::[^=]*)?=(?!=)")


def _assigned_name(depth: int = 2) -> str | None:
    """The name the reference is assigned to on its line (``north_walls = lapin.ref.elements(…)``), for its errors."""
    try:
        frame = sys._getframe(depth)
    except ValueError:
        return None
    import linecache

    line = linecache.getline(frame.f_code.co_filename, frame.f_lineno, frame.f_globals)
    m = _ASSIGNED.match(line or "")
    return m.group(1) if m else None


def _ids(values: Iterable[Any]) -> list[str]:
    out: list[str] = []
    for v in values:
        if isinstance(v, (list, tuple, set)):
            out.extend(_ids(v))
        elif v is not None:
            i = getattr(v, "id", v)
            if not isinstance(i, str) or not i:
                raise TypeError(f"a reference names elements by their GlobalIds, not {v!r}")
            out.append(i)
    return out


def _pt(p: Any) -> Point:
    return (float(p[0]), float(p[1]), float(p[2]) if len(p) > 2 else 0.0)


class ElementsRef(list):
    """The elements a reference names, in its order: a list of ``Element`` (``.ids`` their GlobalIds, ``.name`` the
    reference's name when it was assigned to one)."""

    def __init__(self, elements: Iterable[Element], ids: list[str], name: str | None = None):
        super().__init__(elements)
        self.ids = list(ids)
        self.name = name

    def __repr__(self) -> str:
        return f"<lapin.ref.elements {self.name or ''} {len(self)}: {list.__repr__(self)}>".replace("  ", " ")


class _PartRef:
    """A named part of one element, as the engine gives it (``elements.part``)."""

    kind = ""

    def __init__(self, element: Element, data: dict, name: str | None = None):
        self.element = element
        self.id: str = element.id
        self.part: str = data.get("name") or ""
        self.label: str = data.get("label") or self.part
        self.fragile: bool = bool(data.get("fragile"))
        self.name = name
        self.data = data
        n = data.get("normal")
        self.normal: Point | None = _pt(n) if n else None

    @property
    def ifc_class(self) -> str:
        return self.element.type

    def __repr__(self) -> str:
        return f"<lapin.ref.{self.kind} {self.part!r} of {self.element.type} {self.id}{' (fragile)' if self.fragile else ''}>"


class EdgeRef(_PartRef):
    """An edge: ``points`` (a line of points; ``closed`` when it goes round), ``start``, ``end``, ``length`` (m)."""

    kind = "edge"

    def __init__(self, element: Element, data: dict, name: str | None = None):
        super().__init__(element, data, name)
        self.points: list[Point] = [_pt(p) for p in data.get("points") or []]
        self.closed: bool = bool(data.get("closed"))
        self.length: float = float(data.get("length") or 0.0)

    @property
    def start(self) -> Point:
        return self.points[0]

    @property
    def end(self) -> Point:
        return self.points[0] if self.closed else self.points[-1]

    def __iter__(self):
        return iter(self.points)

    def __len__(self) -> int:
        return len(self.points)


class FaceRef(_PartRef):
    """A face: ``outline`` (counter-clockwise seen from outside), ``holes``, ``normal`` (outward, unit), ``plane``
    (``(origin, normal)``), ``area`` (m², holes taken out), ``centre``."""

    kind = "face"

    def __init__(self, element: Element, data: dict, name: str | None = None):
        super().__init__(element, data, name)
        self.outline: list[Point] = [_pt(p) for p in data.get("points") or []]
        self.holes: list[list[Point]] = [[_pt(p) for p in h] for h in data.get("holes") or []]
        self.area: float = float(data.get("area") or 0.0)
        plane = data.get("plane") or {}
        origin = plane.get("origin") or (self.outline[0] if self.outline else (0.0, 0.0, 0.0))
        self.plane: tuple[Point, Point] = (_pt(origin), _pt(plane.get("normal") or self.normal or (0.0, 0.0, 1.0)))

    @property
    def centre(self) -> Point:
        n = len(self.outline) or 1
        return tuple(sum(p[i] for p in self.outline) / n for i in range(3))  # type: ignore[return-value]


class PointRef(tuple):
    """A point picked: ``(x, y, z)`` as written, ``storey`` (the Element, or None) and ``world`` (z over the storey's
    elevation added; the point itself without a storey)."""

    def __new__(cls, x: float, y: float, z: float, storey: Element | None = None, name: str | None = None):
        p = super().__new__(cls, (float(x), float(y), float(z)))
        p.storey = storey
        p.name = name
        return p

    x = property(lambda self: self[0])
    y = property(lambda self: self[1])
    z = property(lambda self: self[2])

    @property
    def world(self) -> Point:
        if self.storey is None:
            return (self[0], self[1], self[2])
        return (self[0], self[1], self[2] + float(self.storey.attrs.get("elevation") or 0.0))

    def __repr__(self) -> str:
        on = f", storey={self.storey.name!r}" if self.storey is not None else ""
        return f"lapin.ref.point({self[0]:.3f}, {self[1]:.3f}, {self[2]:.3f}{on})"


class Refs:
    """``lapin.ref``: references to elements, their named parts and points (see the module's description)."""

    def __init__(self, client: Callable[[], "Lapin"]):
        self._client = client

    # -------------------------------------------------------------- helpers

    def _plural(self, elements: dict[str, Element], ids: list[str]) -> tuple[str, str]:
        """How the elements are called, one and many (``wall``/``walls``), from the catalogue's plurals; else elements."""
        classes = {elements[i].type for i in ids if i in elements}
        if len(classes) == 1:
            cls = classes.pop()
            try:
                plurals = self._client().catalogue().plurals
            except Exception:  # noqa: BLE001: the words only
                plurals = {}
            for plural, c in plurals.items():
                if c == cls:
                    return (plural[:-1] if plural.endswith("s") else plural), plural
        return "element", "elements"

    @staticmethod
    def _gone(name: str | None, missing: list[str], total: int, words: tuple[str, str]) -> LapinError:
        one, many = words
        noun = one if total == 1 else many
        verb = "exists" if len(missing) == 1 else "exist"
        head = f"{name}: " if name else ""
        return LapinError(f"{head}{len(missing)} of {total} {noun} no longer {verb}: {', '.join(missing)}. Pick it again (Re-pick).")

    def _element(self, id: str, name: str | None) -> Element:
        elements = self._client()._elements()
        if id not in elements:
            raise self._gone(name, [id], 1, ("element", "elements"))
        return elements[id]

    # -------------------------------------------------------------- the references

    def elements(self, *ids: Any) -> ElementsRef:
        """The elements of these GlobalIds (or Elements, or lists of them), in order; a LapinError when any is gone."""
        name = _assigned_name()
        want = _ids(ids)
        if not want:
            raise LapinError(f"{name + ': ' if name else ''}a reference to elements names at least one.")
        elements = self._client()._elements()
        missing = [i for i in want if i not in elements]
        if missing:
            raise self._gone(name, missing, len(want), self._plural(elements, [i for i in want if i in elements]))
        return ElementsRef([elements[i] for i in want], want, name)

    def _part(self, id: Any, part: str, want: str, name: str | None) -> dict:
        gid = _ids([id])[0]
        element = self._element(gid, name)
        data = self._client().query("elements.part", {"id": gid, "part": part})
        if not data:
            raise self._gone(name, [gid], 1, ("element", "elements"))
        if data.get("kind") != want:
            other = "face" if want == "edge" else "edge"
            raise LapinError(f"{name + ': ' if name else ''}the part {part!r} of {element.type} {gid} is a {data.get('kind')}: "
                             f"read it with lapin.ref.{other}(…).")
        data["_element"] = element
        return data

    def edge(self, id: Any, part: str) -> EdgeRef:
        """A named edge of an element (``axis``, ``ridge``, ``eave``, ``outline``…; a raw ``edge:n`` is fragile)."""
        name = _assigned_name()
        data = self._part(id, part, "edge", name)
        return EdgeRef(data.pop("_element"), data, name)

    def face(self, id: Any, part: str) -> FaceRef:
        """A named face of an element (``exterior``, ``top``, ``bottom``…; a raw ``face:n`` is fragile)."""
        name = _assigned_name()
        data = self._part(id, part, "face", name)
        return FaceRef(data.pop("_element"), data, name)

    def point(self, x: float, y: float, z: float = 0.0, storey: Any = None) -> PointRef:
        """A point (m); with a storey (its name, id or Element), z is over its elevation."""
        name = _assigned_name()
        for label, v in (("x", x), ("y", y), ("z", z)):
            if isinstance(v, bool) or not isinstance(v, (int, float)) or not math.isfinite(v):
                raise LapinError(f"{name + ': ' if name else ''}a point's {label} is a finite number, not {v!r}.")
        on: Element | None = None
        if storey is not None:
            if isinstance(storey, Element):
                on = storey
            else:
                c = self._client()
                on = c._elements().get(storey) if isinstance(storey, str) else None
                if on is None or on.type != "IfcBuildingStorey":
                    try:
                        on = c.model.storey(str(storey))
                    except KeyError:
                        raise LapinError(f"{name + ': ' if name else ''}the model has no storey {storey!r}.") from None
        return PointRef(x, y, z, on, name)

    def parts(self, id: Any) -> list[dict]:
        """An element's named parts as the engine gives them (``elements.parts``): each one's name, label, kind and
        geometry; ``faces`` and ``edges`` count its raw ones."""
        gid = _ids([id])[0]
        data = self._client().query("elements.parts", {"id": gid})
        if not data:
            raise self._gone(_assigned_name(), [gid], 1, ("element", "elements"))
        return list(data.get("parts") or [])

    def __repr__(self) -> str:
        return "<lapin.ref: elements, edge, face, point, parts>"
