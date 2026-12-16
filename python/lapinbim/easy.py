"""lapinbim.easy: a shorter way to write the usual calls (docs/python.md, *The short API*; docs/plan-python-notebook-2.md §5.2).

A thin layer over the unchanged ``lapinbim``: every call here is one ``lapin.<module>.<command>`` call or a read of
``lapin.model``, and what you write with them stays valid next to the full calls. The notebook has these names ready
(``from lapinbim.easy import *`` is done for it); anywhere else::

    from lapinbim.easy import *

    wall((0, 0), (5, 0), h=3)                      # architecture.addWall on the current storey
    slab([(0, 0), (5, 0), (5, 4), (0, 4)], t=20*cm)
    w = walls()[0]
    door(w, at=1.2)
    window(w, at=3.5, sill=0.9, width=1.2, height=1.2)
    for c in columns(storey="Ground floor"):
        print(c.name)
    q = 12*kN/m                                    # units are plain numbers in SI: 12000.0

Creators (``wall slab column beam door window room``) take the usual arguments by position and every other argument
the command reads by keyword (the same names as the full call, in snake_case); the storey is the current one (the one
the window draws on, else the ground floor) unless ``storey=`` names another (its name, an elevation, or the storey);
``type=`` takes a type's name or the type, else the class's default type. They return the new element (an ``Element``),
or, inside ``with lapin.batch():``, what a batch gives (a ``Deferred``). Queries (``walls slabs columns beams doors
windows rooms elements selected storey storeys``) return elements, read from the model as it is now.

The creators' table is written from the command catalogue by scripts/python-easy.mjs (``_easy_gen.py``); this file holds
what is not a command: the queries, the storey and type lookups and the units.
"""

from __future__ import annotations

import difflib
import inspect
import math
from typing import Any, Callable

from ._client import Deferred, LapinError
from ._easy_gen import SPECS
from ._frame import Obj
from ._model import Element

# ------------------------------------------------------------------------------------------------------ units
# Plain numbers in SI (metres, newtons, kilograms, pascals, radians): 30*cm == 0.3, 12*kN/m == 12000.0. A value is
# written in a unit by multiplying (5*m) and read in one by dividing (length/cm). The names are the ones the notebook's
# calculation cells use.
m = 1.0
cm = 0.01
mm = 0.001
km = 1000.0
inch = 0.0254
ft = 0.3048
m2 = 1.0
cm2 = 1e-4
mm2 = 1e-6
ha = 1e4
m3 = 1.0
cm3 = 1e-6
mm3 = 1e-9
litre = 1e-3
deg = math.pi / 180.0
rad = 1.0
N = 1.0
kN = 1e3
MN = 1e6
kg = 1.0
t = 1e3
Pa = 1.0
kPa = 1e3
MPa = 1e6
GPa = 1e9
Nm = 1.0
kNm = 1e3
s = 1.0

UNITS = ("m", "cm", "mm", "km", "inch", "ft", "m2", "cm2", "mm2", "ha", "m3", "cm3", "mm3", "litre", "deg", "rad",
         "N", "kN", "MN", "kg", "t", "Pa", "kPa", "MPa", "GPa", "Nm", "kNm", "s")

# ------------------------------------------------------------------------------------------------------ the connection


def _client():
    import lapinbim

    return lapinbim.client()


def _model():
    return _client().model


_default_storey: Any = None


def use_storey(storey: Any = None) -> None:
    """Build on this storey from now on (its name, an elevation or the storey); ``use_storey()`` goes back to the current one."""
    global _default_storey
    _default_storey = storey


def _elevation(s: Element) -> float:
    return float(s.attrs.get("elevation") or 0)


def storeys() -> list[Element]:
    """The project's storeys, lowest first."""
    return sorted(_model().of("IfcBuildingStorey"), key=_elevation)


def current_storey() -> Element:
    """The storey new elements go on: the one named by ``use_storey``, else the one the window draws on, else the ground
    floor (the lowest at or above ±0.00, not the foundations below it)."""
    if _default_storey is not None:
        return _storey(_default_storey)
    try:
        sid = (_client().call("script.selection") or {}).get("storey")
    except LapinError:
        sid = None
    model = _model()
    if sid and sid in model:
        return model[sid]
    return model.storey()


def _storey(spec: Any = None) -> Element:
    if spec is None:
        return current_storey()
    if isinstance(spec, Element):
        return spec
    model = _model()
    if isinstance(spec, (Obj, dict)) or hasattr(spec, "id"):
        sid = spec["id"] if isinstance(spec, dict) else spec.id
        return model[sid]
    if isinstance(spec, bool):
        raise TypeError("A storey is its name, its elevation (a number) or the storey itself.")
    if isinstance(spec, (int, float)):
        return model.storey(elevation=float(spec))
    if isinstance(spec, str):
        if spec in model and model[spec].type == "IfcBuildingStorey":
            return model[spec]
        every = storeys()
        for s in every:
            if s.name == spec:
                return s
        for s in every:
            if s.name.strip().lower() == spec.strip().lower():
                return s
        names = [s.name for s in every]
        near = difflib.get_close_matches(spec, names, n=3)
        raise KeyError(f"The model has no storey {spec!r}." + (f" Did you mean {', '.join(map(repr, near))}?" if near else f" Its storeys: {', '.join(map(repr, names))}."))
    raise TypeError(f"A storey is its name, its elevation or the storey itself, not {type(spec).__name__}.")


def storey(name: Any = None) -> Element:
    """A storey by its name, its elevation or itself; without an argument, the current one (see ``current_storey``)."""
    return _storey(name)


def _id_of(x: Any, what: str) -> str:
    if isinstance(x, Element):
        return x.id
    if isinstance(x, str):
        return x
    if isinstance(x, dict):
        if "id" in x:
            return str(x["id"])
    elif hasattr(x, "id"):
        return str(x.id)  # an Obj; a Deferred says when its batch has not ended
    raise TypeError(f"{what} is an element or its GlobalId, not {type(x).__name__}.")


def _type_id(cls: str, spec: Any) -> str:
    if isinstance(spec, Element):
        return spec.id
    if isinstance(spec, str):
        model = _model()
        if spec in model:
            return spec
        for e in model.of(cls):
            if e.name == spec:
                return e.id
        for e in model.of(cls):
            if e.name.strip().lower() == spec.strip().lower():
                return e.id
        names = [e.name for e in model.of(cls)]
        near = difflib.get_close_matches(spec, names, n=3)
        raise KeyError(f"The model has no {cls} named {spec!r}." + (f" Did you mean {', '.join(map(repr, near))}?" if near else ""))
    return _id_of(spec, "A type")


# ------------------------------------------------------------------------------------------------------ what is not a command


def _slab_type_for(thickness: float) -> str:
    """The slab type of this thickness: the one named ``Floor <mm>`` (as the importer of old projects names them), made once."""
    name = f"Floor {thickness * 1000:g}"
    for e in _model().of("IfcSlabType"):
        if e.name == name:
            return e.id
    r = _client().execute("architecture.createSlabType", {"name": name, "layers": [{"material": "Reinforced concrete", "thickness": thickness, "core": True}]})
    return _id_of(r, "The slab type made")


def _make(spec: dict) -> Callable[..., Any]:
    name = spec["name"]
    positional: list[dict] = spec["positional"]
    names = [p["py"] for p in positional]
    keywords: dict[str, dict] = spec["keywords"]
    synonyms: dict[str, str] = spec["synonyms"]
    geometry = spec["geometry"]
    required = {"segment": 2, "polygon": 1, "point": 1, "host": 1}[geometry]

    def fn(*args: Any, **kwargs: Any) -> Any:
        if len(args) > len(positional):
            raise TypeError(f"{name}() takes at most {len(positional)} positional arguments ({', '.join(names)}), {len(args)} given.")
        for long, short in synonyms.items():
            if long in kwargs:
                if short in kwargs:
                    raise TypeError(f"{name}() got {short!r} and {long!r}: they are the same.")
                kwargs[short] = kwargs.pop(long)
        given: dict[str, Any] = dict(zip(names, args))
        for k in [k for k in kwargs if k in names]:
            if k in given:
                raise TypeError(f"{name}() got {k!r} twice.")
            given[k] = kwargs.pop(k)
        missing = [n for n in names[:required] if n not in given]
        if missing:
            raise TypeError(f"{name}() needs {', '.join(missing)}: {name}({', '.join(names)}, …).")
        on = kwargs.pop("storey", None) if spec["storey"] else None
        if not spec["storey"] and "storey" in kwargs:
            raise TypeError(f"{name}() has no storey: it goes where its wall is.")
        kind = kwargs.pop("type", None) if spec["typeClass"] else None
        if not spec["typeClass"] and "type" in kwargs:
            raise TypeError(f"{name}() has no type.")
        for k in kwargs:
            if k not in keywords:
                near = difflib.get_close_matches(k, [*names, *keywords, *synonyms], n=3)
                raise TypeError(f"{name}() has no argument {k!r}." + (f" Did you mean {', '.join(near)}?" if near else f" It takes {', '.join([*names, *keywords])}."))

        out: dict[str, Any] = {}
        if geometry == "segment":
            (out["x1"], out["y1"]), (out["x2"], out["y2"]) = _xy(given["start"], "start"), _xy(given["end"], "end")
        elif geometry == "polygon":
            pts = [list(_xy(p, "a point of points")) for p in given["points"]]
            if len(pts) < 3:
                raise ValueError(f"{name}() needs at least 3 points, got {len(pts)}.")
            out["points"] = pts
        elif geometry == "point":
            out["x"], out["y"] = _xy(given["at"], "at")
        else:
            out["wallId"] = _id_of(given["wall"], "wall")
            if given.get("at") is not None:
                out["along"] = float(given["at"])
        virtual: dict[str, Any] = {}
        for p in positional:
            if p["py"] in given and p["kind"] == "float" and (p.get("engine") or p.get("virtual")) and given[p["py"]] is not None:
                if p.get("engine"):
                    out[p["engine"]] = float(given[p["py"]])
                else:
                    virtual[p["virtual"]] = float(given[p["py"]])
        for k, v in kwargs.items():
            if v is not None:
                out[keywords[k]["engine"]] = v
        if spec["storey"]:
            out["storeyId"] = _storey(on).id
        if kind is not None:
            out["typeId"] = _type_id(spec["typeClass"], kind)
        if "slabThickness" in virtual:
            if kind is not None:
                raise ValueError("slab(): give t (a thickness) or type, not both.")
            out["typeId"] = _slab_type_for(virtual["slabThickness"])
        client = _client()
        result = client.execute(spec["command"], out)
        if "columnHeight" in virtual:
            # The column's own height: its type holds a default, an element carries its own (as the importer sets it).
            client.execute("element.update", {"id": _id_of(result, "The column made"), "attrs": {"height": virtual["columnHeight"]}})
        if isinstance(result, Deferred):
            return result
        eid = result.get("id") if isinstance(result, dict) else getattr(result, "id", None)
        if eid:
            made = client.model.get(eid)
            if made is not None:
                return made
        return result

    fn.__name__ = fn.__qualname__ = name
    fn.__doc__ = f"{spec['doc']}\n\nRuns {spec['command']}. Other keywords: {', '.join(keywords) or 'none'}."
    params = [inspect.Parameter(p["py"], inspect.Parameter.POSITIONAL_OR_KEYWORD, default=inspect.Parameter.empty if i < required else None)
              for i, p in enumerate(positional)]
    extra = [*(["storey"] if spec["storey"] else []), *(["type"] if spec["typeClass"] else []), *keywords, *synonyms]
    params += [inspect.Parameter(k, inspect.Parameter.KEYWORD_ONLY, default=None) for k in extra]
    fn.__signature__ = inspect.Signature(params)  # type: ignore[attr-defined]
    return fn


def _xy(p: Any, what: str) -> tuple[float, float]:
    try:
        x, y = p[0], p[1]
        return float(x), float(y)
    except (TypeError, IndexError, KeyError, ValueError):
        raise TypeError(f"{what} is a point, (x, y) in metres, not {p!r}.") from None


_creators = {spec["name"]: _make(spec) for spec in SPECS}
wall = _creators["wall"]
slab = _creators["slab"]
column = _creators["column"]
beam = _creators["beam"]
door = _creators["door"]
window = _creators["window"]
room = _creators["room"]

# ------------------------------------------------------------------------------------------------------ queries


class _Query:
    """``walls(storey=…, where=…)``: the elements of some IFC classes, as a list; also names its classes for ``selected(walls)``."""

    def __init__(self, name: str, *classes: str):
        self.__name__ = name
        self.classes = classes
        self.__doc__ = f"The model's {name} ({', '.join(classes)}), optionally of one storey (``storey=``, a name, an elevation or the storey) and those ``where`` is true for."

    def __call__(self, storey: Any = None, where: Any = None) -> list[Element]:
        return _find(self.classes, storey, where)

    def __repr__(self) -> str:
        return f"<lapinbim.easy.{self.__name__}>"


def _classes_of(cls: Any) -> tuple[str, ...]:
    if isinstance(cls, _Query):
        return cls.classes
    if isinstance(cls, str):
        if cls in _BY_NAME:
            return _BY_NAME[cls].classes
        return (cls,)
    if isinstance(cls, (list, tuple, set)):
        return tuple(c for one in cls for c in _classes_of(one))
    raise TypeError(f"A class is an IFC class name (\"IfcWall\"), a query (walls) or a list of them, not {type(cls).__name__}.")


def _test(where: Any) -> Callable[[Element], bool] | None:
    if where is None:
        return None
    if callable(where):
        return where
    if isinstance(where, dict):
        def match(e: Element) -> bool:
            for k, v in where.items():
                have = e.name if k == "name" else getattr(e, k, None)
                if not (v(have) if callable(v) else have == v):
                    return False
            return True
        return match
    raise TypeError("where is a function of the element, or a dict of {field: value}.")


def _find(classes: tuple[str, ...], on: Any = None, where: Any = None) -> list[Element]:
    found = _model().of(*classes)
    if on is not None:
        sid = _storey(on).id
        found = [e for e in found if e.storey == sid]
    test = _test(where)
    return [e for e in found if test(e)] if test else found


walls = _Query("walls", "IfcWall")
slabs = _Query("slabs", "IfcSlab")
columns = _Query("columns", "IfcColumn")
beams = _Query("beams", "IfcBeam")
doors = _Query("doors", "IfcDoor")
windows = _Query("windows", "IfcWindow")
rooms = _Query("rooms", "IfcSpace")
_BY_NAME = {q.__name__: q for q in (walls, slabs, columns, beams, doors, windows, rooms)}
_BY_NAME.update({k[:-1]: v for k, v in list(_BY_NAME.items())})


def elements(cls: Any = None, storey: Any = None, where: Any = None) -> list[Element]:
    """The model's elements of a class (``"IfcWall"``, ``walls``, a list of them; none: every one), of one storey, where a test is true.

    ``where`` is a function of the element (``lambda e: e.height > 3``) or a dict of fields (``{"name": "W1"}``)."""
    if cls is None:
        found = _model().all()
        if storey is not None:
            sid = _storey(storey).id
            found = [e for e in found if e.storey == sid]
        test = _test(where)
        return [e for e in found if test(e)] if test else found
    return _find(_classes_of(cls), storey, where)


def selected(*kinds: Any) -> list[Element]:
    """What the window has selected now, as elements; ``selected(walls)`` only the walls (or ``"IfcWall"``, or several)."""
    chosen = _client().selection()
    if not kinds:
        return chosen
    classes = set(_classes_of(list(kinds)))
    return [e for e in chosen if e.type in classes]


# ------------------------------------------------------------------------------------------------------ space layouts


def layout_from_text(text: str, name: str | None = None, **values: float) -> Any:
    """A space layout from its text (docs/plan-space-layout.md); the names its positions use are your numbers (``bay = 4.2``)."""
    import lapinbim

    return lapinbim.layout.from_text(text, name, namespace=inspect.currentframe().f_back.f_globals, **values)


def shell(layout: Any, storey: str | None = None) -> Any:
    """The layout's silhouette per storey (loops, area, T-junctions, terraces and cantilevers against the storey below)."""
    import lapinbim

    return lapinbim.layout.shell(layout, storey)


def build(layout: Any, rules: dict | None = None, name: str | None = None) -> dict:
    """Build a space layout: walls by role (``rules["types"]``: shell, structural, partition, a type's name or a thickness),
    floors (``rules["slab"]``), rooms and outdoor spaces (``rules["outdoor"]``: their floors, falls, railings or parapets),
    doors and windows by function or by ``rules["openings"]`` (``{"bed1": [{"kind": "door", "toward": "hall"}]}``), the
    stair (``rules["stair"]``), terraces (``rules["terraces"] = "build"``) and the roof (``rules["roof"] = {"kind": "hipped",
    "pitch": 30}``); one undo step, run again the same GlobalIds. ``help(lapin.layout.build)`` lists every rule."""
    import lapinbim

    return lapinbim.layout.build(layout, rules, name)


def adjust(layout: Any, rules: dict | None = None, **options: Any) -> dict:
    """Adjust a space layout (decision 3588): its lines moved toward each space's target net area, who touches whom kept,
    shell and structural lines on their axes, partitions on the 10 cm module. Not applied: ``text``, ``layout`` (the
    proposal), ``spaces`` (target, before, after), ``unmet`` (what could not be met, and why), ``moved``. Options:
    ``allow_axis_change``, ``max_move``, ``door``, ``locked``, ``spaces``, ``access``, ``thickness``."""
    import lapinbim

    return lapinbim.layout.adjust(layout, rules, **options)


def style(name: str, **overrides: Any) -> dict:
    """A layout style of the project with local overrides merged over it (docs/plan-shell-volume.md §2.5):
    ``build(house, style("Brick house", roof={"pitch": 30}))``. ``lapin.styles.save(name, rules)`` writes one."""
    import lapinbim

    return lapinbim.styles(name, **overrides)


def layout_from_shell(shell: Any) -> str:
    """The space layout's text a shell makes (its axes, programme, and a cut tree per storey on its knives' references)."""
    import lapinbim

    return lapinbim.layout_from_shell(shell)


#: What ``from lapinbim.easy import *`` brings: the creators, the queries, the units.
__all__ = [
    "wall", "slab", "column", "beam", "door", "window", "room",
    "walls", "slabs", "columns", "beams", "doors", "windows", "rooms", "elements", "selected", "storey", "storeys", "use_storey",
    "layout_from_text", "shell", "build", "adjust", "style", "layout_from_shell",
    *UNITS,
]


def exports() -> dict[str, Any]:
    """The names ``__all__`` lists, with their values (what the notebook's namespace is given)."""
    g = globals()
    return {n: g[n] for n in __all__}
