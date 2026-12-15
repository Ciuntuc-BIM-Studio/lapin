"""``lapin.out``: what a notebook cell shows in its result cell (docs/plan-python-notebook-2.md §1.4, decision 3503).

::

    lapin.out.value("A_slab", 84.2, "m²", label="Floor area")
    lapin.out.table(rows, columns=["Mark", "Length", "Volume"], total=True)
    lapin.out.md("All 12 beams pass: utilisation ≤ 0.87")
    lapin.out.chart(x=spans, y=moments, kind="line", title="M_max per span")
    lapin.out.view("Plan Ground floor", scale=100)      # a picture of a view, drawn by the engine
    lapin.out.to("loads")                               # which result cell (default: the cell right below)

In the Script panel each run of a cell clears its result and fills it again: what the cell wrote is sent to the engine
at the end of the run (``scripting.writeResults``), inside the run's one undo step, and kept with the project for its
own scripts (for the session for any other notebook), with when it ran, the code's SHA-256, Lapin's version and the
model as it was. Outside the panel (a script run from a terminal) nothing is kept: each item is printed as a line and
``lapin.out.items()`` gives what was written.
"""

from __future__ import annotations

import math
import re
from typing import Any, Iterable

_ID = re.compile(r"^[A-Za-z0-9_-]{1,100}$")

MAX_ITEMS = 200
MAX_ROWS = 5000
MAX_COLUMNS = 50
MAX_POINTS = 5000


class Written(dict):
    """An item ``lapin.out`` wrote, as a dict; a cell ending with one does not echo it (it is shown in the result cell)."""


def _number(v: Any, what: str) -> float:
    if isinstance(v, (bool, str, bytes)):
        raise TypeError(f"{what} is a number, not {v!r}.")
    try:
        f = float(v)
    except (TypeError, ValueError):
        raise TypeError(f"{what} is a number, not {v!r}.") from None
    if not math.isfinite(f):
        raise ValueError(f"{what} is a finite number, not {f}.")
    return int(f) if isinstance(v, int) else f


def _cell(v: Any) -> Any:
    """A table's cell as JSON: a number, a text, a yes/no or nothing; anything else as its text."""
    if v is None or isinstance(v, (bool, str)):
        return v
    if isinstance(v, int):
        return v
    if isinstance(v, float):
        return v if math.isfinite(v) else None
    if hasattr(v, "__float__") and not hasattr(v, "__len__"):
        try:
            f = float(v)
            return f if math.isfinite(f) else None
        except (TypeError, ValueError):
            pass
    return str(v)


def _list(values: Iterable[Any] | None, what: str) -> list:
    if values is None:
        raise TypeError(f"{what} is a list.")
    if isinstance(values, (str, bytes, dict)):
        raise TypeError(f"{what} is a list, not {type(values).__name__}.")
    return list(values)


def text_of(item: dict) -> str:
    """One item as a line of text (a terminal's, and the summary a prompt sees)."""
    kind = item.get("kind")
    if kind == "value":
        unit = f" {item['unit']}" if item.get("unit") else ""
        label = f"{item['label']} ({item['name']})" if item.get("label") else item["name"]
        return f"{label} = {item['value']:g}{unit}"
    if kind == "table":
        cols = len(item.get("columns") or (item["rows"][0] if item["rows"] else []))
        return f"Table: {len(item['rows'])} rows × {cols} columns"
    if kind == "md":
        first = next((line.strip() for line in item["text"].splitlines() if line.strip()), "")
        return first
    if kind == "chart":
        return f"Chart ({item['chartKind']}): {item.get('title') or ''} {len(item['x'])} points".replace("  ", " ")
    if kind == "view":
        scale = f" at 1:{item['scale']:g}" if item.get("scale") else ""
        return f"Picture of the view {item['view']}{scale}"
    return str(item)


class Out:
    """``lapin.out``: items written into a result cell of the notebook."""

    def __init__(self) -> None:
        self._reset()

    # ── the kernel's side ──

    def _reset(self) -> None:
        #: The cell running now (its id), and where its items go; None outside the Script panel.
        self._cell: str | None = None
        self._target: str | None = None
        self._default: str | None = None
        #: Per cell of the run: its code's SHA-256 and its results in the order first written ({id: [items]}).
        self._cells: dict[str, dict] = {}
        #: Outside the panel: what was written, by result.
        self._loose: dict[str, list] = {}

    def _begin(self, cell: str, result: str | None, sha256: str | None = None) -> None:
        """A cell of the run starts: its items go to ``result`` (the result cell below it) until it says ``to``."""
        self._cell = cell
        self._default = result if result and _ID.match(result) else f"{cell}-out"
        self._target = self._default
        self._cells.setdefault(cell, {"id": cell, "sha256": sha256, "results": {}})

    def _payload(self) -> list[dict]:
        """``scripting.writeResults``'s cells: each cell run, with the results it wrote (none: its earlier results go)."""
        cells = [
            {"id": c["id"], **({"sha256": c["sha256"]} if c.get("sha256") else {}),
             "results": [{"id": rid, "items": items} for rid, items in c["results"].items()]}
            for c in self._cells.values()
        ]
        return cells

    # ── what a script writes ──

    def to(self, result_id: str) -> "Out":
        """Write what follows into the result cell ``result_id`` (made under the cell when the notebook has none)."""
        if not isinstance(result_id, str) or not _ID.match(result_id):
            raise ValueError(f"A result's id is made of letters, digits, _ and - (at most 100), not {result_id!r}.")
        self._target = result_id
        return self

    def _add(self, item: dict) -> dict:
        item = Written(item)
        if self._cell is None:
            target = self._target or "_"
            self._loose.setdefault(target, []).append(item)
            print(text_of(item))
            return item
        results = self._cells[self._cell]["results"]
        items = results.setdefault(self._target or self._default or f"{self._cell}-out", [])
        if len(items) >= MAX_ITEMS:
            raise ValueError(f"A result holds at most {MAX_ITEMS} items.")
        items.append(item)
        return item

    def value(self, name: str, number: Any, unit: str = "", label: str | None = None) -> dict:
        """A named number with its unit: ``value("A_slab", 84.2, "m²", label="Floor area")``."""
        if not isinstance(name, str) or not name.strip():
            raise ValueError("A value has a name.")
        item = {"kind": "value", "name": name[:100], "value": _number(number, f"The value {name!r}"), "unit": str(unit or "")[:30]}
        if label:
            item["label"] = str(label)[:200]
        return self._add(item)

    def table(self, rows: Iterable[Any], columns: Iterable[Any] | None = None, total: bool = False) -> dict:
        """A table: rows as lists (or dicts, their keys the columns); ``total=True`` adds a row of the numeric columns' sums."""
        rows = _list(rows, "A table's rows")
        cols = [str(c) for c in columns] if columns is not None else None
        if rows and all(isinstance(r, dict) for r in rows):
            if cols is None:
                cols = []
                for r in rows:
                    for k in r:
                        if str(k) not in cols:
                            cols.append(str(k))
            rows = [[r.get(c, r.get(_key(r, c))) for c in cols] for r in rows]
        out_rows = []
        for r in rows:
            r = [r] if isinstance(r, (str, bytes)) or not hasattr(r, "__iter__") else list(r)
            if len(r) > MAX_COLUMNS:
                raise ValueError(f"A table in a result has at most {MAX_COLUMNS} columns.")
            out_rows.append([_cell(v) for v in r])
        if len(out_rows) > MAX_ROWS:
            raise ValueError(f"A table in a result has at most {MAX_ROWS} rows.")
        if cols is not None and len(cols) > MAX_COLUMNS:
            raise ValueError(f"A table in a result has at most {MAX_COLUMNS} columns.")
        item: dict = {"kind": "table", "rows": out_rows}
        if cols is not None:
            item["columns"] = cols
        if total:
            item["total"] = True
        return self._add(item)

    def md(self, text: str) -> dict:
        """Text in Markdown."""
        return self._add({"kind": "md", "text": str(text)})

    def chart(self, x: Iterable[Any] | None = None, y: Iterable[Any] | None = None, kind: str = "line", title: str | None = None,
              series: Iterable[str] | None = None, x_label: str | None = None, y_label: str | None = None) -> dict:
        """A small chart: ``x`` (numbers or labels) and ``y`` (numbers, or a list of series), a line or a bar chart."""
        if kind not in ("line", "bar"):
            raise ValueError(f'A chart is kind="line" or kind="bar", not {kind!r}.')
        xs = _list(x, "A chart's x")
        ys = _list(y, "A chart's y")
        many = bool(ys) and all(not isinstance(s, (str, bytes)) and hasattr(s, "__iter__") for s in ys)
        lines = [_list(s, "A chart's series") for s in ys] if many else [ys]
        if len(xs) > MAX_POINTS:
            raise ValueError(f"A chart has at most {MAX_POINTS} points.")
        for s in lines:
            if len(s) != len(xs):
                raise ValueError(f"A chart's x and y have as many values ({len(xs)} and {len(s)}).")
        item: dict = {
            "kind": "chart", "chartKind": kind,
            "x": [v if isinstance(v, str) else _number(v, "A chart's x") for v in xs],
            "y": [[None if v is None else _number(v, "A chart's y") for v in s] for s in lines],
        }
        if title:
            item["title"] = str(title)[:200]
        if series is not None:
            item["series"] = [str(s)[:100] for s in series][: len(lines)]
        if x_label:
            item["xLabel"] = str(x_label)[:100]
        if y_label:
            item["yLabel"] = str(y_label)[:100]
        return self._add(item)

    def view(self, view: Any, scale: float | None = None) -> dict:
        """A picture of a view (its name or id; a level's name for its plan), drawn by the engine as it prints, at its scale or 1:``scale``."""
        ref = getattr(view, "id", view)
        if not isinstance(ref, str) or not ref.strip():
            raise ValueError("Which view? Give its name or its id.")
        item: dict = {"kind": "view", "view": ref}
        if scale is not None:
            item["scale"] = _number(scale, "A picture's scale")
        return self._add(item)

    def items(self, result_id: str | None = None) -> list:
        """What was written so far (in the panel: by the running cell; outside it: into ``result_id``, else every item)."""
        if self._cell is not None:
            results = self._cells[self._cell]["results"]
            return list(results.get(result_id or self._target or "", []))
        if result_id is not None:
            return list(self._loose.get(result_id, []))
        return [i for items in self._loose.values() for i in items]

    def clear(self) -> None:
        """Forget what was written into the result being written (the running cell's, in the panel)."""
        if self._cell is not None:
            self._cells[self._cell]["results"][self._target or ""] = []
        else:
            self._loose.pop(self._target or "_", None)


def _key(row: dict, col: str) -> Any:
    """A dict row's key whose text is ``col`` (a key that is not a string)."""
    for k in row:
        if str(k) == col:
            return k
    return col
