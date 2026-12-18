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

Knives (stage 3) cut a storey's footprint into cells; each keeps its reference, never a loose coordinate::

    body.knife("x", axis="B", offset=1.20)            # B + 1.20 on the storey edited… every storey by default here
    body.knife("y", at=4.20, storey="E1", to="k1")   # free on the 10 cm module, on E1 only, as far as k1 (a T)
    body.knife("x", axis="A", value="hall_w")        # where the notebook's value puts it: body.inputs(hall_w=1.5)
    body.cells("P")                                   # [{id: "B.1", area, rects, space}, ...]: the grid's axes cut every storey
    print(body.layout_text())                         # the space layout's text the shell builds from (layout_from_shell)

``body.show("knives", storey="E1")`` shows the shell in the window as its edit mode does (the panel's steps, the plan and the
3D view) and keeps following it: each edit the script makes is drawn as the cells run, and the script never waits for it.

The engine works the footprints out on every ask (``architecture.readShell``); a storey's height changed in the project and the
shell follows, nothing is copied.
"""

from __future__ import annotations

from typing import Any, Callable


SHOW_STEPS = ("body", "knives", "rooms", "roles", "style", "roof")
"""The steps :meth:`Shell.show` shows (the edit mode's stack; Adjust and Build are actions)."""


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

    def add_storey(self, height: float | None = None, carry: bool = True, name: str | None = None) -> dict:
        """A storey made on top of the shell's highest (at its top; as high as it unless ``height`` is given; named ``name``,
        else after the storey below: "First floor" over "Ground floor", "Etaj 2" over "Etaj 1", else "Level N" as the project
        browser's *New level above* names one; a project storey already at that level is taken) and, with ``carry``,
        that storey's plan copied up: its footprint as below, its lines with their references, its rooms as rooms of their own
        (ids with ``_n``, the new storey's place from the shell's lowest), the stair going on up, its boundaries' roles. One undo
        step (decision 3885). Returns ``{storeyId, name, made, from}``."""
        args: dict[str, Any] = {"id": self.id, "carry": carry}
        if height is not None:
            args["height"] = height
        if name is not None:
            args["name"] = name
        r = self._client().execute("architecture.shellAddStorey", args) or {}
        self._read = None
        return {k: r.get(k) for k in ("storeyId", "name", "made", "from")}

    def set(self, **values: Any) -> "Shell":
        """The source's parameters set (``None`` takes a value of the shell's own away)."""
        return self._edit({"op": "values", "values": values})

    def build(self, on_conflict: str = "replace", axes: dict | None = None, follow: bool = True, exact: bool | None = None) -> dict:
        """Built through the space layout's build: walls on the footprint and the knives, floors, a room per cell (or per room
        of the programme its cells are given to), again with the same GlobalIds. A wall built on a free knife or one at an
        offset and only moved by hand since moves its knife (``follow=False``: it does not). A wall on an axis moved by hand:
        ``axes={"B": "move"}`` moves the axis with it, ``{"B": "keep"}`` keeps the wall as it is. Anything else changed by hand
        since: ``on_conflict="replace"`` builds it again, ``"keep"`` keeps it as it is (for good), ``"ask"`` builds nothing
        and answers ``{"conflict": [{id, class, name}], "axes": [{wall, axis, by, …}], "follows": [...], "offModule": bool}``.
        A wall on the footprint's side moved by hand pushes the side (the part its walls ran along). A free knife's wall moved
        off the 10 cm module: ``exact=True`` keeps the knife exactly there (to the millimetre, marked exact), ``exact=False``
        rounds it to the module; unsaid, it is rounded (and ``"ask"`` asks, ``offModule``). What it built is one group, named as
        the shell and the same at every build: the answer's ``group`` is its id (decision 3811).

        Since decision 3841 what a shell builds cannot be edited by hand (a command aimed at one of its elements is refused), so
        ``on_conflict``, ``axes``, ``follow`` and ``exact`` only matter for a project saved before then, whose elements may have
        been moved or changed by hand since their last build; they work as they always did."""
        args: dict[str, Any] = {"id": self.id, "conflict": on_conflict}
        if axes:
            args["axes"] = dict(axes)
        if not follow:
            args["follow"] = False
        if exact is not None:
            args["exact"] = bool(exact)
        r = self._client().execute("architecture.applyShell", args) or {}
        self._read = None
        return r

    @property
    def group(self) -> str | None:
        """The id of the group holding what the shell built (one group, the same at every build), or ``None`` while unbuilt."""
        return self._r().get("group")

    def explode(self) -> list[str]:
        """What the shell built made plain Lapin elements (its group ungrouped): no reference to the shell is left on them, so a
        later :meth:`build` neither finds nor replaces them; the shell stays, unbuilt, and building it again makes new elements.
        One undo step. The ids of the elements that were in the group."""
        gid = self.group
        if not gid:
            return []
        r = self._client().execute("group.ungroup", {"ids": [gid]}) or {}
        self._read = None
        return list(r.get("ids") or [])

    def edited(self) -> list[dict]:
        """What the last build made that was changed by hand since: ``[{id, class, name}]``."""
        return list((self._client().query("architecture.shellEdited", {"id": self.id}) or {}).get("edited") or [])

    def moved(self) -> dict:
        """The walls the last build made that were only moved by hand since: ``follows`` (on a free or offset knife: they move
        their knife on the next build; on the footprint's side, ``kind: side``: they push the side), ``axes`` (on an axis: the
        next build asks whether to move the axis) and ``offModule`` (a free knife would land off the 10 cm module: say ``exact``
        to :meth:`build`). Each move is ``{wall, storeyId, kind, by, knife | side, axis | facing}``.

        Kept for projects saved before decision 3841: a shell built since cannot have its walls moved by hand (the window and
        the engine refuse it), so it answers nothing moved."""
        r = self._client().query("architecture.shellEdited", {"id": self.id}) or {}
        return {"follows": list(r.get("follows") or []), "axes": list(r.get("axes") or []), "offModule": bool(r.get("offModule"))}

    # ─── Rooms (stage 4) ────────────────────────────────────────────────

    @property
    def programme(self) -> list[dict]:
        """The programme: ``id``, ``kind`` (room, stair, outdoor), ``function``, ``name``, ``target`` (net m²), ``area`` (the
        cells' gross m² it has), ``storeys`` ({storeyId: m²})."""
        return list(self._r().get("programme") or [])

    @property
    def checks(self) -> list[dict]:
        """The checks: cells no room is given (``kind: assigned``), each ``need``, each target, the stair, the indicative minimums."""
        return list(self._r().get("checks") or [])

    def room(self, id: str, function: str | None = None, target: float | None = None, kind: str = "room",
             name: str | None = None, **more: Any) -> "Shell":
        """A programme entry added or changed: ``room("living", "Living", 28)``; ``kind="stair"`` or ``"outdoor"``
        (function terrace, loggia, balcony, porch); ``width=``, ``ratio=``, ``locked=``, ``style=`` as the layout's."""
        op: dict[str, Any] = {"op": "room", "id": id, "kind": kind}
        for k, v in (("function", function), ("target", target), ("name", name), *more.items()):
            if v is not None:
                op[k] = v
        return self._edit(op)

    def delete_room(self, id: str) -> "Shell":
        """A programme entry taken away; its cells are unassigned."""
        return self._edit({"op": "deleteRoom", "id": id})

    def assign(self, storey: str, cells: str | list[str], space: str | None) -> "Shell":
        """Cells of a storey given to a programme entry (several cells make one room, no wall between them); None frees them."""
        return self._edit({"op": "assign", "storeyId": self.storey(storey)["storeyId"],
                           "cells": [cells] if isinstance(cells, str) else list(cells), "space": space})

    def needs(self, *lines: str) -> "Shell":
        """The requirements, as the layout's ``need`` lines: ``needs("kitchen ~ living", "bed1 facade S")``."""
        return self._edit({"op": "needs", "needs": list(lines)})

    # ─── Sloped tops and double heights (stage 7) ───────────────────────

    @property
    def roof(self) -> dict | None:
        """The roof the body's sloped faces propose: ``{kind, pitch, faces, why}``, or None when its top is flat."""
        return self._r().get("roof")

    def roof_from_body(self) -> "Shell":
        """The proposed roof written into the shell's rules (``rules["roof"]``: kind and pitch)."""
        return self._edit({"op": "roofFromBody"})

    def attic(self, storey: str) -> dict | None:
        """A storey's areas by clear height under a sloped body: ``{full, reduced, low}`` (m²), or None at full height."""
        return self.storey(storey).get("attic")

    def attic_limits(self, low: float | None = None, high: float | None = None) -> "Shell":
        """The clear heights the attic's areas are counted by (Lapin's indicative 1.80 and 2.20 m unless set; None resets)."""
        return self._edit({"op": "attic", "low": low, "high": high})

    def attic_counts(self, low: float | None = None, reduced: float | None = None) -> "Shell":
        """The share of each band an attic room's net area counts (0..1): Lapin's indicative rule leaves the band under the lower
        limit out (``low=0``) and counts the reduced band in full (``reduced=1``); both None takes the user's rule away."""
        count = {k: v for k, v in (("low", low), ("reduced", reduced)) if v is not None}
        return self._edit({"op": "attic", "count": count or None})

    def void(self, storey: str, cells: str | list[str], on: bool = True) -> "Shell":
        """Cells of a storey left open to the room below (a double height: a void in its floor, a railing round it)."""
        return self._edit({"op": "void", "storeyId": self.storey(storey)["storeyId"], "cells": [cells] if isinstance(cells, str) else list(cells), "on": on})

    def style(self, name: str | None) -> "Shell":
        """The project's layout style the shell builds with (its rules under the shell's own); None: none."""
        return self._edit({"op": "style", "style": name})

    def edge(self, storey: str, a: str | None = None, b: str | None = None, role: str | None = None, *,
             dir: str | None = None, at: float | None = None, from_: float | None = None, to: float | None = None,
             p: tuple[float, float] | None = None, q: tuple[float, float] | None = None) -> "Shell":
        """A boundary given a role (shell, structural, partition, open, glazed, railing, none); ``role=None`` takes the edge
        away (back to the role from code). Three forms:

        - the whole boundary between two spaces: ``edge("E", "hall", "living", "open")`` (``outside`` for the footprint);
        - a piece of a line on the axes: ``edge("E", role="glazed", dir="x", at=6.0, from_=0.0, to=4.5)`` (``dir="x"``: the
          line at that x, from and to along y), as the Roles step's brush gives it;
        - a piece of a leaning line (a leaning side, a diagonal knife), on a cut storey: ``edge("E", role="glazed",
          p=(12, 2.25), q=(10.5, 6.75))``."""
        op: dict[str, Any] = {"op": "edge", "storeyId": self.storey(storey)["storeyId"], "role": role}
        if p is not None and q is not None:
            op["p"], op["q"] = list(p), list(q)
        elif dir is not None:
            if at is None or from_ is None or to is None:
                raise ValueError("A piece of a line says its at, from_ and to.")
            op.update({"dir": dir, "at": at, "from": from_, "to": to})
        elif a is not None and b is not None:
            op["a"], op["b"] = a, b
        else:
            raise ValueError("An edge is between two spaces (a, b), a piece of a line (dir, at, from_, to) or of a leaning line (p, q).")
        return self._edit(op)

    # ─── Knives (stage 3) ───────────────────────────────────────────────

    def knives(self, storey: str) -> list[dict]:
        """The knives on a storey (the grid's axes first, ``auto``): ``id``, ``dir`` (``x``: a line at an x), ``at``, ``kind``
        (axis, offset, value, free, ref: following another knife or a side), ``label`` (``B + 1.20``, ``k1 + 1.50``), ``ref`` (as
        the layout's text writes it), ``parent`` (what it is placed from: ``ax.B``, ``k1``, ``face:N``), ``parentAt``, ``locked``
        (kept by the padlock), ``from``/``to``."""
        return list(self.storey(storey).get("knives") or [])

    def cells(self, storey: str) -> list[dict]:
        """The cells the knives cut a storey into: ``id`` (``B.1``: what bounds its south-west corner), ``area``, ``rects``
        ([x1, y1, x2, y2]), ``seed`` (a point inside), ``space`` (the programme entry it is given to, or None)."""
        return list(self.storey(storey).get("cells") or [])

    def knife(self, dir: str, at: float | None = None, axis: str | None = None, offset: float | None = None,
              value: str | None = None, storey: str | None = None, storeys: list[str] | None = None,
              to: str | None = None, from_: str | None = None, id: str | None = None,
              a: tuple[float, float] | None = None, b: tuple[float, float] | None = None, exact: bool = False,
              ref: str | None = None) -> "Shell":
        """A knife: across ``dir`` (``"x"``: a line at an x, running north–south; ``"y"``: at a y). On an ``axis`` (and an
        ``offset`` from it), at a notebook ``value`` (from the axis, or from 0), else free ``at`` (on the 10 cm module).
        On one ``storey`` (its name), the ``storeys`` named, else every storey. ``from_``/``to``: the knives it stops at (a T).
        ``dir="d"`` with ``a`` and ``b``: a diagonal knife through two points (its storey is then cut into polygons).
        ``exact=True``: a free knife kept where it is put, to the millimetre, not on the 10 cm module.
        ``ref``: placed ``offset`` m from another knife (``ref="k1"``) or a side of the body (``ref="face:N"``: each storey's own
        north face; ``ref="side:l0s2"``: that side), so it follows it when it moves; a loop is refused (decision 3848)."""
        op: dict[str, Any] = {"op": "knife", "dir": dir}
        if exact:
            op["exact"] = True
        if a is not None and b is not None:
            op["a"], op["b"] = list(a), list(b)
        for k, v in (("at", at), ("axis", axis), ("offset", offset), ("value", value), ("to", to), ("from", from_), ("id", id), ("ref", ref)):
            if v is not None:
                op[k] = v
        if storeys is not None:
            op["storeys"] = [self.storey(n)["storeyId"] for n in storeys]
        elif storey is not None:
            op["storeyId"] = self.storey(storey)["storeyId"]
        else:
            op["every"] = True
        return self._edit(op)

    def move_knife(self, knife: str, to: float | None = None, detach: bool = False, bind: str | None = None) -> "Shell":
        """A knife moved to ``to`` (m) as its reference allows: a free one there (on the module), one on an axis by its offset;
        ``detach`` frees it from its axis or value; ``bind`` puts it on an axis."""
        op: dict[str, Any] = {"op": "moveKnife", "id": knife}
        if to is not None:
            op["to"] = to
        if detach:
            op["detach"] = True
        if bind:
            op["bind"] = bind
        return self._edit(op)

    def set_knife(self, knife: str, **fields: Any) -> "Shell":
        """A knife's reference or extent set (``axis``, ``offset``, ``value``, ``at``, ``ref``, ``to``, ``from``; None takes one away;
        ``every=True`` for every storey)."""
        return self._edit({"op": "setKnife", "id": knife, **{("from" if k == "from_" else k): v for k, v in fields.items()}})

    def delete_knife(self, knife: str) -> "Shell":
        """A knife deleted; the knives that followed it keep their place, measured from what it followed."""
        return self._edit({"op": "deleteKnife", "id": knife})

    # ─── Temporary dimensions and the padlock (decision 3848) ───────────

    def _line(self, line: str) -> dict[str, Any]:
        """A knife's id, or a side of the body (``l0s2``, or ``side:l0s2``), as the dimension ops name it."""
        if line.startswith("side:"):
            return {"side": line[5:]}
        if line.startswith("l") and "s" in line[1:] and line[1:].replace("s", "").isdigit():
            return {"side": line}
        return {"id": line}

    def dims(self, line: str, storey: str) -> list[dict]:
        """A line's temporary dimensions on a storey, as edit mode shows them: to the nearest axis, knife or side on each side,
        its own reference among them. ``[{to, kind, name, side, at, value, parent, locked}]``; ``line`` a knife's id or a side's
        (``l0s2``)."""
        args = {"id": self.id, "storeyId": self.storey(storey)["storeyId"], **{("knife" if k == "id" else k): v for k, v in self._line(line).items()}}
        return list((self._client().query("architecture.shellDims", args) or {}).get("dims") or [])

    def set_dim(self, line: str, to: str, value: float, storey: str | None = None) -> "Shell":
        """Typing into a temporary dimension: the knife (or the side, pushed) moved so that it is ``value`` m from ``to`` (an
        axis ``ax.B``, a knife, ``side:l0s2``, ``face:N``), exactly; a knife keeps its reference, its offset changed."""
        op: dict[str, Any] = {"op": "setDim", **self._line(line), "to": to, "value": value}
        if storey is not None:
            op["storeyId"] = self.storey(storey)["storeyId"]
        return self._edit(op)

    def lock(self, knife: str, to: str, storey: str | None = None) -> "Shell":
        """The padlock: the dimension to ``to`` (an axis ``ax.B``, a knife, ``side:l0s2``, ``face:N``) made the knife's reference,
        at the distance it is, for good ("1.50 from the hall's line", "0.90 from the north face"); Adjust holds it."""
        op: dict[str, Any] = {"op": "lock", "id": knife, "to": to}
        if storey is not None:
            op["storeyId"] = self.storey(storey)["storeyId"]
        return self._edit(op)

    def unlock(self, knife: str, storey: str | None = None) -> "Shell":
        """The padlock opened: a knife on an axis keeps it (Adjust may move it again); one following a knife or a side is free
        where it stands."""
        op: dict[str, Any] = {"op": "unlock", "id": knife}
        if storey is not None:
            op["storeyId"] = self.storey(storey)["storeyId"]
        return self._edit(op)

    def axes(self, on: bool = True) -> "Shell":
        """Whether the grid's axes cut every storey (they do unless turned off)."""
        return self._edit({"op": "axes", "on": on})

    def inputs(self, **values: float) -> "Shell":
        """The notebook's values the knives name (``hall_w=1.5``), so Run all moves them; None takes one away."""
        return self._edit({"op": "inputs", "inputs": values})

    def layout_text(self) -> str:
        """The space layout's text the shell builds from: the axes, the programme, each storey's cells as a cut tree on the
        knives' references (``x@B,B+1.2 [...]``). ``layout_from_shell(shell)`` says the same."""
        r = self._client().query("architecture.shellLayout", {"id": self.id}) or {}
        if not r.get("ok"):
            raise ValueError(r.get("message") or "The shell makes no layout.")
        return r["text"]

    def adjust(self, apply: bool = False, **options: Any) -> dict:
        """Adjust's proposal on the shell: free knives and knives at an offset moved toward the rooms' targets, axes and the
        footprint kept. ``{ok, knives: [{id, from, to}], adjust: {...}}``; ``apply=True`` writes the moved knives (one undo step)."""
        r = self._client().query("architecture.adjustShell", {"id": self.id, "options": options} if options else {"id": self.id}) or {}
        if apply and r.get("ok") and r.get("knives"):
            self._client().execute("architecture.applyShell", {"id": self.id, "spec": r["spec"], "build": False})
            self._read = None
        return r

    def body(self) -> dict:
        """The source solid before it is cut (decision 3785): the part's bodies as the engine builds them, ``{ok, key, volume,
        bodies: [{positions, indices, edges, volume}]}`` in metres in the project's frame (``positions`` flat x, y, z triangles'
        corners, ``indices`` three per triangle, ``edges`` its folds as x1, y1, z1, x2, y2, z2). ``volume`` is m³; ``ok`` is false
        with a ``message`` when the source builds nothing. ``key`` changes only when the solid does (``read()["bodyKey"]``)."""
        return self._client().query("architecture.shellBody", {"id": self.id}) or {}

    # ─── Shown in the window (decision 3776) ─────────────────────────────

    def show(self, step: str | None = None, storey: str | None = None) -> "Shell":
        """The shell shown in the window as its edit mode shows it: the panel's steps, the abstract model over the plan and the
        body in 3D (each storey's slice at its plan cut, the knives, the cells), on ``step`` (one of :data:`SHOW_STEPS`: ``body``,
        ``knives``, ``rooms``, ``roles``, ``style``, ``roof``; None keeps the window's) and ``storey`` (its name or id; the plan
        goes there). The window then follows the shell: every edit the script makes (``push``, ``knife``, ``assign``…) is drawn
        again by itself, so a notebook shows how the house is made cell by cell. It never waits: the window is told and the
        script goes on. Esc or Done leaves it, applying nothing. A draft of the user's own not applied yet is never replaced
        (the window keeps it and says so). Only this computer's windows show it (not a shared session's guests)."""
        if step is not None and step not in SHOW_STEPS:
            raise ValueError(f"A shell shows no step {step!r}: {', '.join(SHOW_STEPS)}.")
        args: dict[str, Any] = {"what": "shell", "id": self.id}
        if step is not None:
            args["step"] = step
        if storey is not None:
            args["storey"] = self.storey(storey)["storeyId"]
        self._client().call("script.show", args)
        return self

    def __repr__(self) -> str:
        return f"<Shell {self.name!r}: {len(self.storeys)} storeys>"


def layout_from_shell(shell: "Shell | str") -> str:
    """The space layout's text a shell makes (its axes, programme and a cut tree per storey on its knives' references):
    a shell or its name."""
    from . import shell as _shells
    return (shell if isinstance(shell, Shell) else _shells.get(shell)).layout_text()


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

    def show(self, shell: "Shell | str", step: str | None = None, storey: str | None = None) -> Shell:
        """A shell (or its name or id) shown in the window, followed as the script edits it: :meth:`Shell.show`."""
        return (shell if isinstance(shell, Shell) else self.get(shell)).show(step, storey)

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
