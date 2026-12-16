"""``lapin.layout``: space layouts in Python (docs/plan-space-layout.md, decisions 3581–3592, stages 1 and 5).

A layout is a short text: the structure's axes, a 10 cm module, a programme of spaces and, per storey, a cut tree and/or
blocks (the text's rules are in docs/python.md, *Space layouts*)::

    x: A=0, B=+4.20, C=+3.60
    y: 1=0, 2=+3.60, 3=+4.20
    living = room Living 28 "Living room"
    P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]

The engine reads it (``architecture.readLayout``: spaces, segments with their roles, the silhouette, storeys compared) and
builds it (``architecture.buildLayout``: walls by role, floors, rooms, outdoor spaces with their floors and railings, doors and
windows by rules, the stair, the roof; one undo step, built again with the same GlobalIds). ``adjust`` (``architecture.adjustLayout``, stage 3) proposes the same layout with its lines moved toward each
space's target net area, its topology kept; nothing is applied until its text is used. A name in a position (``B=+bay``) is a number of the namespace, as a calculation cell's.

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
    """``lapin.layout``: layouts from text, a notebook's layout cells, their shell, adjusting and building them."""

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
        """The layout's requirements checked (stage 4): the brief's (``brief P: …`` lines, ``level == "brief"``: the storeys,
        each storey's rooms by function and count, nothing else on it, the stair on every storey), each ``need`` line, the
        programme's target net areas (within 10 %), the stair in one place, the indicative minimums a space misses
        (``level == "indicative"``: warnings, not a norm). Each is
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

    def adjust(self, layout: Layout | str, rules: dict | None = None, **options: Any) -> dict:
        """Adjust (decision 3588): the layout's lines moved, who touches whom kept, toward each space's target net area with
        its widths, proportions and doors, and toward its ``need`` lines that moving lines can meet (``door``, ``width``,
        ``area``, ``ratio``, a side shared kept usable, a façade side, a stacking kept); shell and structural lines on their
        axes, partitions on the module. Not applied: ``{ok, text, layout, spaces, unmet, moved, score, sameTopology, checks,
        ms}``, ``layout`` the proposal as a ``Layout`` (build it, or write its ``text`` into the layout cell). ``checks`` is
        ``{before: {passed, failed}, after: {passed, failed}, fixed, stillFailing, broken}``, each a list of checks as
        ``checks()`` gives them; ``unmet`` says why each requirement still fails (``kind`` ``cut``: it needs a different cut,
        ``role``: another role on a side, ``need``: held by the rest; ``need`` names the requirement). ``rules`` as for
        ``build`` (its ``types`` give the thicknesses); options: ``allow_axis_change``, ``max_move`` (m, 1.5), ``door`` (m,
        0.90), ``locked`` (ids), ``spaces`` (``{id: {target, width, ratio, locked}}``), ``access`` (pairs needing a door
        beyond the ``door`` needs), ``thickness`` (``{role: m}``), ``north`` (degrees; else the project's true north)."""
        lay = layout if isinstance(layout, Layout) else Layout(layout, client=self._client)
        camel = {"allow_axis_change": "allowAxisChange", "max_move": "maxMove"}
        opts: dict = {}
        for k, v in options.items():
            if v is None:
                continue
            if k == "locked":
                v = list(v)
            elif k == "access":
                v = [p if isinstance(p, str) else list(p) for p in v]
            opts[camel.get(k, k)] = v
        args: dict = {"text": lay.text, "inputs": lay.inputs, "options": opts}
        if rules:
            args["rules"] = rules
        out = dict(self._client().query("architecture.adjustLayout", args) or {})
        if out.get("ok") and out.get("text") is not None:
            out["layout"] = Layout(out["text"], lay.inputs, lay.name, self._client)
        elif not out.get("ok"):
            raise LayoutError("The layout has errors:\n" + "\n".join(f"line {e.get('line')}: {e.get('message')}" for e in out.get("errors") or []))
        return out

    def build(self, layout: Layout | str, rules: dict | None = None, name: str | None = None) -> dict:
        """Build the layout (``architecture.buildLayout``, one undo step; built again, the same GlobalIds): what it made.

        ``rules`` (every key optional; docs/python.md, *Space layouts*)::

            rules = {
                "types": {"shell": 0.38, "structural": 0.25, "partition": 0.10},   # wall types by role: a thickness or a type's name
                "slab": 0.20,                                                        # the floors' type: a thickness or a name
                # Doors and windows (stage 5): by function in code (a bedroom: a door toward the hall, windows of >= 1/8 of its
                # net floor; an inner bath: no window; ...), replaced for a room ("E/bed1" or "bed1") or a function ("bedroom"):
                "openings": {
                    "living": [{"kind": "window", "facade": "S", "glazing": True},        # windows on the south until 1/8 is glazed
                               {"kind": "door", "toward": ["hall", "kitchen"]}],          # toward the first of them it touches
                    "bedroom": [{"kind": "door", "toward": "hall", "from": "start", "offset": 0.6, "type": "Door 800×2100"},
                                {"kind": "window", "facade": "any", "count": 2}],
                    "P/wc": [],                                                           # none
                },
                "openingDefaults": True,           # False: only the rooms listed get doors and windows
                "glazing": 0.125,                  # the glazed share of a habitable room's net floor (indicative)
                "entrance": "S",                   # the entrance door on the ground-floor hall's south side ({facade, type, room}; False: none)
                "doorType": "Door 900×2100", "windowType": "Window 1200×1500",   # the defaults' types, by name or id
                "stair": {"shape": "auto", "width": 1.0},   # straight or dog-leg fitted in the stair block, storey to storey; False: none
                "outdoor": {"terrace": {"edge": "parapet", "edgeHeight": 1.0, "fall": 1.5, "slab": "roof"}},   # by id or kind
                "terraces": "build",               # the roof the storey above leaves uncovered made an outdoor terrace
                "roof": {"kind": "hipped", "pitch": 30, "overhang": 0.6},   # on the top storey's silhouette (hipped, gable, shed, flat)
            }

        The answer: ``counts``, ``rooms``, ``areas``, ``glazing`` (per habitable room: needed, glazed, ok), ``stairs``, ``roofs``,
        ``terraces`` (proposed or built), ``keptIds``, ``keptOpenings``, ``warnings``. Doors and windows are the rooms' configurator
        entries: one moved or turned by hand keeps it when built again, one added in the configurator stays.
        """
        lay = layout if isinstance(layout, Layout) else Layout(layout, client=self._client)
        args: dict = {"text": lay.text, "inputs": lay.inputs, "rules": rules or {}}
        if name or lay.name:
            args["name"] = name or lay.name
        return self._client().execute("architecture.buildLayout", args)
