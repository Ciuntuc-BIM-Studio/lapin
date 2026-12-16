"""``lapin.shell``: the project's shells in Python (docs/plan-shell-volume.md, decisions 3668–3676, stages 1 and 2).

A shell (*Anvelopă*) is a building's body kept in the project only: a parametric part cut at the project's storeys into one
footprint per storey, read at each storey's plan cut. A storey is "as below" (it takes the edits of the one under it) until it
has edits of its own: a side pushed in (a setback, so a terrace on the roof below) or pulled out (a cantilever), or a footprint
drawn. ::

    body = lapin.shell.get("Shell 1")
    for s in body.storeys:
        print(s["name"], s["area"], "as below" if not s["own"] else "own")
    body.footprint("E1")            # [[(x, y), ...], ...]: its rings, an outline then its courtyards
    body.push("E1", "S", -2.0)       # the south side set back 2 m on E1 (one undo step); above=True for every storey above
    body.build()                     # walls, floors and a room per storey, through the space layout's build (same GlobalIds)

The engine works the footprints out on every ask (``architecture.readShell``); a storey's height changed in the project and the
shell follows, nothing is copied.
"""

from __future__ import annotations

from typing import Any, Callable


class Shell:
    """A shell of the project as the engine reads it now (``read()`` asks again)."""

    def __init__(self, ident: str, client: Callable[[], Any]):
        self.id = ident
        self._client = client
        self._read: dict | None = None

    def read(self) -> dict:
        """What the engine reads: ``name``, ``ok``, ``problems``, ``params``, ``axes``, ``storeys`` (each with its ``rings``,
        ``segments``, ``own``/``from``, ``terraces``, ``cantilevers``, ``built``), ``upToDate``."""
        self._read = self._client().query("architecture.readShell", {"id": self.id}) or {}
        return self._read

    def _r(self) -> dict:
        return self._read if self._read is not None else self.read()

    @property
    def name(self) -> str:
        return self._r().get("name", "")

    @property
    def ok(self) -> bool:
        return bool(self._r().get("ok"))

    @property
    def problems(self) -> list[str]:
        return list(self._r().get("problems") or []) + [p for s in self.storeys for p in s.get("problems") or []]

    @property
    def storeys(self) -> list[dict]:
        """The storeys the shell reaches, lowest first."""
        return list(self._r().get("storeys") or [])

    @property
    def params(self) -> dict[str, float]:
        """The source's parameters with the values they take now (``Top`` given by the project unless set)."""
        return {p["key"]: p.get("value") for p in self._r().get("params") or []}

    def storey(self, name: str) -> dict:
        """One storey's read, by its name or id."""
        for s in self.storeys:
            if s.get("name") == name or s.get("storeyId") == name:
                return s
        raise KeyError(f"The shell reaches no storey {name!r}.")

    @property
    def footprints(self) -> dict[str, list[list[tuple[float, float]]]]:
        """Each storey's footprint by its name: its rings (an outline counter-clockwise, then its courtyards clockwise)."""
        return {s["name"]: self.footprint(s["name"]) for s in self.storeys}

    def footprint(self, storey: str) -> list[list[tuple[float, float]]]:
        """A storey's rings, as (x, y) corners in metres."""
        return [[(p[0], p[1]) for p in r["points"]] for r in self.storey(storey).get("rings") or []]

    def area(self, storey: str) -> float:
        return float(self.storey(storey).get("area") or 0.0)

    def segments(self, storey: str) -> list[dict]:
        """A storey's sides: ``id`` (``l0s2``), ``a``, ``b``, ``facing`` (N, S, E, W), ``length``, ``axis`` (the grid axis it lies on)."""
        return list(self.storey(storey).get("segments") or [])

    def walls(self, storey: str) -> dict[str, list[str]]:
        """What the last build made of each side of a storey: side id → wall ids."""
        return dict((self.storey(storey).get("built") or {}).get("walls") or {})

    def _edit(self, op: dict) -> "Shell":
        self._client().execute("architecture.editShell", {"id": self.id, "op": op})
        self._read = None
        return self

    def push(self, storey: str, side: str, by: float, above: bool = False) -> "Shell":
        """A side moved along its outward normal (negative: in, a setback), on that storey or, with ``above``, every storey above
        it too. ``side`` is a side's id (``l0s2``) or its facing (``"S"``: the longest side facing south). One undo step."""
        s = self.storey(storey)
        seg = side
        if side in ("N", "S", "E", "W"):
            match = [x for x in s.get("segments") or [] if x.get("facing") == side]
            if not match:
                raise KeyError(f"No side of {storey!r} faces {side}.")
            seg = max(match, key=lambda x: x.get("length") or 0)["id"]
        return self._edit({"op": "push", "storeyId": s["storeyId"], "segment": seg, "by": by, "above": above})

    def outline(self, storey: str, loops: list, above: bool = False) -> "Shell":
        """A storey's own footprint drawn: rings of (x, y) corners."""
        rings = loops if loops and isinstance(loops[0][0], (list, tuple)) else [loops]
        return self._edit({"op": "outline", "storeyId": self.storey(storey)["storeyId"], "loops": [[list(p) for p in r] for r in rings], "above": above})

    def reset(self, storey: str) -> "Shell":
        """A storey back to "as below"."""
        return self._edit({"op": "reset", "storeyId": self.storey(storey)["storeyId"]})

    def set(self, **values: Any) -> "Shell":
        """The source's parameters set (``None`` takes a value of the shell's own away)."""
        return self._edit({"op": "values", "values": values})

    def build(self) -> dict:
        """Built through the space layout's build: walls, floors and one room per storey, again with the same GlobalIds."""
        r = self._client().execute("architecture.applyShell", {"id": self.id}) or {}
        self._read = None
        return r

    def __repr__(self) -> str:
        return f"<Shell {self.name!r}: {len(self.storeys)} storeys>"


class Shells:
    """``lapin.shell``: the project's shells."""

    def __init__(self, client: Callable[[], Any]):
        self._client = client

    def list(self) -> list[dict]:
        """The project's shells: ``[{id, name}]``."""
        return list((self._client().query("architecture.shells", {}) or {}).get("shells") or [])

    def get(self, name: str) -> Shell:
        """A shell by its name (or id)."""
        for s in self.list():
            if s.get("name") == name or s.get("id") == name:
                return Shell(s["id"], self._client)
        raise KeyError(f"The project has no shell {name!r}.")

    def create(self, name: str | None = None, footprint: list | None = None, rectangle: tuple | None = None) -> Shell:
        """A new shell: a footprint drawn (rings of (x, y)), a rectangle (x1, y1, x2, y2), else the grid's extent. One undo step."""
        args: dict[str, Any] = {}
        if name:
            args["name"] = name
        if footprint is not None:
            args["footprint"] = [list(p) for p in footprint] if footprint and not isinstance(footprint[0][0], (list, tuple)) else [[list(p) for p in r] for r in footprint]
        if rectangle is not None:
            args["rectangle"] = list(rectangle)
        r = self._client().execute("architecture.createShell", args) or {}
        return Shell(r["id"], self._client)
