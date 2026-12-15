"""``lapin.layout``: space layouts in Python (docs/plan-space-layout.md, decisions 3581–3591, stage 1).

A layout is a short text: the structure's axes, a 10 cm module, a programme of spaces and, per storey, a cut tree and/or
blocks (the text's rules are in docs/python.md, *Space layouts*)::

    x: A=0, B=+4.20, C=+3.60
    y: 1=0, 2=+3.60, 3=+4.20
    living = room Living 28 "Living room"
    P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]

The engine reads it (``architecture.readLayout``: spaces, segments with their roles, the silhouette, storeys compared) and
builds it (``architecture.buildLayout``: walls by role, floors, rooms, outdoor spaces; one undo step, built again with the
same GlobalIds). A name in a position (``B=+bay``) is a number of the namespace, as a calculation cell's.

Requirements are ``need`` lines in the text (stage 4): ``need kitchen ~ living: open``, ``need bed1 !~ kitchen``, ``need wc door
hall``, ``need living facade S``, ``need bath over bath``, ``need hall width 1.20``, ``need living area 25..30``, ``need bed1
ratio 1.5``; ``lapin.layout.checks(layout)`` gives each one met or not and why, with the programme's target areas, the stair
through the floors and Lapin's indicative minimums (warnings, never a norm).

In a notebook, a ``# %% [layout] id="house"`` cell runs ``lapin.layout.cell("house", text)``: the layout is bound to the
name ``house`` (``layout_<id>`` when the id is not a Python name) and kept in ``lapin.layout.cells``.
"""

from __future__ import annotations

import re
import sys
from typing import Any, Callable


class LayoutError(Exception):
    """A layout's text that does not read: its errors, each with its line."""


class Layout:
    """A layout's text with the values it may name; what the engine reads of it is asked once (``read()``)."""

    def __init__(self, text: str, inputs: dict | None = None, name: str | None = None, client: Callable[[], Any] | None = None):
        self.text = text
        self.inputs = dict(inputs or {})
        self.name = name
        self._client = client
        self._read: dict | None = None

    def _c(self) -> Any:
        if self._client is not None:
            return self._client()
        import lapinbim

        return lapinbim.client()

    def read(self) -> dict:
        """What the engine reads of the layout: ``ok``, ``errors``, ``warnings``, ``axes``, ``programme``, ``storeys``."""
        if self._read is None:
            self._read = self._c().query("architecture.readLayout", {"text": self.text, "inputs": self.inputs}) or {}
        return self._read

    @property
    def ok(self) -> bool:
        return bool(self.read().get("ok"))

    @property
    def errors(self) -> list[str]:
        return [f"line {e.get('line')}: {e.get('message')}" for e in self.read().get("errors") or []]

    @property
    def warnings(self) -> list[str]:
        return [f"line {e.get('line')}: {e.get('message')}" for e in self.read().get("warnings") or []]

    @property
    def storeys(self) -> list[dict]:
        return list(self.read().get("storeys") or [])

    def storey(self, name: str) -> dict:
        for s in self.storeys:
            if s.get("name") == name:
                return s
        raise KeyError(f"The layout has no storey {name!r} (it has {', '.join(s.get('name', '?') for s in self.storeys)}).")

    def spaces(self, storey: str | None = None) -> list[dict]:
        """Each storey's spaces (id, kind, function, name, target, area on the layout's lines, rects, outline), or one storey's."""
        chosen = [self.storey(storey)] if storey is not None else self.storeys
        return [dict(sp, storey=s.get("name")) for s in chosen for sp in s.get("spaces") or []]

    @property
    def checks(self) -> list[dict]:
        """Its requirements checked: ``{need, kind, ok, why, spaces, storeys, line, level}`` each (the project's true north, the default walls)."""
        return list(self.read().get("checks") or [])

    def check(self) -> "Layout":
        """The layout itself; ``LayoutError`` with its errors when it does not read."""
        if not self.ok:
            raise LayoutError("The layout has errors:\n" + "\n".join(self.errors))
        return self

    def __repr__(self) -> str:
        first = next((l for l in self.text.splitlines() if l.strip() and not l.strip().startswith("#")), "")
        return f"<Layout {self.name or ''} {first[:40]!r}>"


def _identifier(cell: str) -> str:
    return cell if cell.isidentifier() else "layout_" + re.sub(r"\W", "_", cell)


class Layouts:
    """``lapin.layout``: layouts from text, a notebook's layout cells, their shell, and building them."""

    def __init__(self, client: Callable[[], Any]):
        self._client = client
        #: Each layout cell's layout, by the cell's id.
        self.cells: dict[str, Layout] = {}
        #: Set by the notebook's kernel: what a cell read, for the window (``sink(cell, read)``).
        self._sink: Callable[[str, dict], None] | None = None

    def _inputs(self, namespace: dict | None) -> dict:
        if not namespace:
            return {}
        from . import calc

        return calc.inputs(namespace)

    def from_text(self, text: str, name: str | None = None, namespace: dict | None = None, **values: float) -> Layout:
        """A layout of ``text``; the names its positions use are the namespace's numbers (the caller's), and ``values``."""
        ns = namespace if namespace is not None else sys._getframe(1).f_globals
        inputs = self._inputs(ns)
        inputs.update({k: float(v) for k, v in values.items()})
        return Layout(text, inputs, name, self._client)

    def cell(self, cell: str, text: str, namespace: dict | None = None) -> Layout:
        """Run a layout cell: the layout read (``LayoutError`` when it does not), bound to the cell's id in the namespace."""
        ns = namespace if namespace is not None else sys._getframe(1).f_globals
        layout = Layout(text, self._inputs(ns), cell, self._client)
        read = layout.read()
        if self._sink is not None:
            try:
                self._sink(cell, read)
            except Exception:  # noqa: BLE001 - the window missing a drawing never stops a run
                pass
        layout.check()
        self.cells[cell] = layout
        ns[_identifier(cell)] = layout
        return layout

    def shell(self, layout: Layout | str, storey: str | None = None) -> Any:
        """The silhouette (decision 3584): per storey ``{storey, loops, area, tees, terraces, cantilevers}``; one storey's when named."""
        lay = layout if isinstance(layout, Layout) else Layout(layout, client=self._client)
        lay.check()
        out = []
        for s in lay.storeys:
            below = s.get("below") or {}
            sil = s.get("silhouette") or {}
            out.append({
                "storey": s.get("name"), "loops": sil.get("loops") or [], "area": sil.get("area"), "tees": sil.get("tees") or [],
                "roomArea": s.get("roomArea"), "outdoorArea": s.get("outdoorArea"),
                "below": below.get("storey"), "terraces": below.get("terraces") or [], "cantilevers": below.get("cantilevers") or [],
            })
        if storey is not None:
            for s in out:
                if s["storey"] == storey:
                    return s
            raise KeyError(f"The layout has no storey {storey!r}.")
        return out

    def checks(self, layout: Layout | str, walls: dict | None = None, north: float | None = None, failing: bool = False) -> list[dict]:
        """The layout's requirements checked (stage 4): each ``need`` line, the programme's target net areas (within 10 %), the
        stair in one place, the indicative minimums a space misses (``level == "indicative"``: warnings, not a norm). Each is
        ``{need, kind, ok, why, spaces, storeys, line, level}``. ``walls``: each role's thickness for the net sizes
        (``{"shell": 0.38, "partition": 0.10}``, as ``build``'s ``types``); ``north``: true north in degrees (else the
        project's); ``failing``: only those not met. ``LayoutError`` when the text does not read."""
        lay = layout if isinstance(layout, Layout) else Layout(layout, client=self._client)
        lay.check()
        if walls is None and north is None:
            out = lay.checks
        else:
            args: dict = {"text": lay.text, "inputs": lay.inputs}
            if walls is not None:
                args["walls"] = walls
            if north is not None:
                args["north"] = float(north)
            out = list((lay._c().query("architecture.readLayout", args) or {}).get("checks") or [])
        return [c for c in out if not c.get("ok")] if failing else out

    def build(self, layout: Layout | str, rules: dict | None = None, name: str | None = None) -> dict:
        """Build the layout (``architecture.buildLayout``, one undo step; built again, the same GlobalIds): what it made."""
        lay = layout if isinstance(layout, Layout) else Layout(layout, client=self._client)
        args: dict = {"text": lay.text, "inputs": lay.inputs, "rules": rules or {}}
        if name or lay.name:
            args["name"] = name or lay.name
        return self._client().execute("architecture.buildLayout", args)
