"""``lapin.calc``: the notebook's calculation cells in Python (docs/plan-python-notebook-2.md §5.1, decision 3506).

A ``# %% [calc]`` cell is lines of Lapin's formula language with units, evaluated by the engine (``calc.evaluate``)::

    # %% [calc] id="beam"
    # L = 6.0 m
    # q = 12 kN/m
    # M = q·L²/8

When a Run all reaches such a cell, the kernel runs ``lapin.calc.run("beam", source)``: the numbers of the namespace are
sent with it (a name the calculation cells defined, still holding the value they gave it, goes with its unit), the engine
evaluates the lines, and each name they define comes back into the namespace as a plain ``float`` in SI (``M`` is
``54000.0``, in N·m). ``lapin.calc.values`` keeps each name's value, its unit and how it is shown::

    lapin.calc.values["M"]   # {"si": 54000.0, "unit": "kNm", "value": 54.0, "display": "54.0 kNm", "cell": "beam"}

A line that fails raises ``CalcError`` (the Run all stops there, as at a Python error), after the window was given the
cell's lines to show which line failed and why.
"""

from __future__ import annotations

import math
import re
import sys
from typing import Any, Callable

_NAME = re.compile(r"^[^\W\d]\w*$")

#: The most numbers of the namespace a cell is given.
MAX_INPUTS = 500


class CalcError(Exception):
    """A calculation cell's line that fails: its line number, its text and why."""


class Calc:
    """``lapin.calc``: what the calculation cells defined, and how a cell is run from Python."""

    def __init__(self, client: Callable[[], Any]):
        self._client = client
        #: Each name a calculation cell defined: ``{"si", "unit", "value", "display", "cell"}``.
        self.values: dict[str, dict] = {}
        #: Set by the notebook's kernel: what each cell gave, for the window (``sink(cell, result, inputs)``).
        self._sink: Callable[[str, dict, dict], None] | None = None

    def inputs(self, namespace: dict) -> dict:
        """The numbers of ``namespace`` a cell may read: plain ones as they are (SI), the calculation cells' own with their unit."""
        out: dict[str, Any] = {}
        from . import easy  # the short API's units (``cm = 0.01``) are units to a calculation cell, not names it reads
        units = {n: getattr(easy, n) for n in easy.UNITS}
        for name, value in namespace.items():
            if name in units and value == units[name]:
                continue
            if len(out) >= MAX_INPUTS:
                break
            if name.startswith("_") or not _NAME.match(name) or isinstance(value, bool) or not isinstance(value, (int, float)):
                continue
            v = float(value)
            if not math.isfinite(v):
                continue
            own = self.values.get(name)
            out[name] = {"si": v, "unit": own["unit"]} if own is not None and own.get("unit") and own.get("si") == v else v
        return out

    def evaluate(self, source: str, inputs: dict | None = None) -> dict:
        """The engine's evaluation of a cell's lines (``calc.evaluate``), with ``inputs`` as names and values."""
        return self._client().query("calc.evaluate", {"source": source, "inputs": inputs or {}})

    def run(self, cell: str, source: str, namespace: dict | None = None) -> None:
        """Run a calculation cell: its lines evaluated with the namespace's numbers, the names it defines put back in it."""
        ns = namespace if namespace is not None else sys._getframe(1).f_globals
        given = self.inputs(ns)
        result = self.evaluate(source, given) or {}
        for name, v in (result.get("values") or {}).items():
            si = v.get("si")
            if si is None or not name.isidentifier():
                continue
            ns[name] = float(si)
            self.values[name] = {**v, "cell": cell}
        if self._sink is not None:
            self._sink(cell, result, given)
        failed = [line for line in result.get("lines") or [] if line.get("error")]
        if failed:
            first = failed[0]
            raise CalcError(f"line {first.get('line')}: {first.get('text', '').strip()} — {first['error'].get('message')}")

    def __repr__(self) -> str:
        return f"<lapin.calc: {len(self.values)} values>"
