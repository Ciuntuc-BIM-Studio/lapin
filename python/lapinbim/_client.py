"""The connection to Lapin's engine: JSON-RPC over a WebSocket on 127.0.0.1, replies in LPF1 frames.

Every Lapin tool is an engine command with JSON arguments and one undo step (``doc.execute``); questions that change
nothing are queries (``doc.query``). A script's edits go through the same engine as the window's, so they show at once
and undo like the user's own.
"""

from __future__ import annotations

import json
import os
import queue
import sys
import threading
import time
import traceback
import warnings
from typing import TYPE_CHECKING, Any, Callable

from . import _discovery as discovery
from ._catalogue import Catalogue, Namespace, bind, bundled, merge
from ._frame import Obj, decode
from ._model import Element, Model
from ._names import camel
from ._ws import TEXT, ConnectionClosed, WebSocket

if TYPE_CHECKING:
    from ._ui import UI


# The Script panel's kernel: the engine that started it gives its Python a token (docs/python.md, The kernel's own
# connections). Each connection made here to that engine shows it (script.join), so one a script opens itself
# (lapinbim.Lapin()) joins its run's step. Taken out of the environment as the package loads: a process the script starts
# does not inherit it.
_KERNEL_TOKEN = os.environ.pop("LAPIN_SCRIPT_TOKEN", None)
_KERNEL_PORT = os.environ.get("LAPIN_PORT") if _KERNEL_TOKEN else None


class LapinWarning(UserWarning):
    """What the engine told beside a call that went through: a save that left a damaged part out, the journal not written."""


class LapinError(Exception):
    """The engine refused a call (its message is the user's), or there is no engine to call."""

    def __init__(self, message: str, method: str | None = None, name: str | None = None, reply: dict | None = None):
        super().__init__(message)
        self.method = method
        self.name = name
        reply = reply or {}
        #: The refusal's stable code ("not-found", "refused-pinned", …), when the engine gave one; None otherwise.
        self.code: str | None = reply.get("code")
        #: The ids of the elements the refusal is about (the one pinned, the host to select).
        self.focus_ids: list[str] = list(reply.get("focusIds") or [])
        #: What the window shows the user (no ids, no IFC class names); the message itself is the engine's text.
        self.user_message: str | None = reply.get("userMessage")


def _jsonable(o: Any) -> Any:
    """What json cannot write as it is: an element as its id, an array view as a list, a numpy value as a number."""
    if isinstance(o, Element):
        return o.id
    if isinstance(o, Deferred):
        return o.result
    if isinstance(o, memoryview):
        return o.tolist()
    if isinstance(o, (set, frozenset)):
        return list(o)
    if hasattr(o, "tolist"):
        return o.tolist()
    if hasattr(o, "__float__"):
        return float(o)
    raise TypeError(f"{type(o).__name__} cannot be sent to Lapin.")


class _Slot:
    __slots__ = ("done", "msg", "error", "progress")

    def __init__(self) -> None:
        self.done = threading.Event()
        self.msg: Any = None
        self.error: BaseException | None = None
        #: ``progress(stage, done, total)`` for the engine's progress events while this call runs (on the reader's thread).
        self.progress: Callable[[str, int, int], Any] | None = None


def _printed(label: str) -> Callable[[str, int, int], None]:
    """A progress shown on stderr, one line rewritten: ``Bars: Running the batch 1200 / 4800``."""
    def show(stage: str, done: int, total: int) -> None:
        line = f"{label}: {stage}" + (f" {done} / {total}" if total else "")
        print("\r" + line, end="\n" if total and done >= total else "", file=sys.stderr, flush=True)
    return show


class Deferred:
    """A command's result inside ``with lapin.batch():``, known once the batch has run: ``w.id`` after the block."""

    __slots__ = ("command", "_value", "_ready")

    def __init__(self, command: str):
        self.command = command
        self._value: Any = None
        self._ready = False

    def _set(self, value: Any) -> None:
        self._value, self._ready = value, True

    @property
    def ready(self) -> bool:
        return self._ready

    @property
    def result(self) -> Any:
        if not self._ready:
            raise LapinError(f"{self.command}'s result is known when the batch ends (after the with block).")
        return self._value

    def __getattr__(self, name: str) -> Any:
        return getattr(self.result, name)

    def __getitem__(self, key: Any) -> Any:
        return self.result[key]

    def __repr__(self) -> str:
        return f"<{self.command}: {self._value!r}>" if self._ready else f"<{self.command}: pending until the batch ends>"


class Batch:
    """Commands gathered and sent as one ``edit.batch``: one undo step, named ``label``, all or nothing.

    ::

        with lapin.batch("Facades") as b:
            for x in range(10):
                lapin.architecture.add_wall(x1=x, y1=0, x2=x, y2=3)
        print(b.results)

    Inside the block a command returns a ``Deferred``, filled when the block ends; queries go at once (they see the
    model before the batch). A batch inside a batch joins the outer one. An exception in the block sends nothing.
    """

    def __init__(self, client: "Lapin", label: str | None = None, *, progress: Any = None, idle: float | None = None,
                 timeout: float | None = None):
        self._client = client
        self.label = label
        #: How it is shown while it runs: True prints its steps done on stderr, a callable gets ``(stage, done, total)``.
        self.progress = progress
        #: Seconds the engine may stay silent (no progress, no heartbeat) before the batch fails; None: wait for it.
        self.idle = idle
        #: Seconds the whole batch may take; None: as long as it takes.
        self.timeout = timeout
        self.steps: list[dict] = []
        self.deferred: list[Deferred] = []
        self.results: list[Any] | None = None
        self._outer: Batch | None = None

    def add(self, command: str, args: dict) -> Deferred:
        d = Deferred(command)
        self.steps.append({"command": command, "args": args})
        self.deferred.append(d)
        return d

    def __enter__(self) -> "Batch":
        self._outer = self._client._batch()
        if self._outer is None:
            self._client._local.batch = self
        return self._outer or self

    def __exit__(self, kind, value, tb) -> None:
        if self._outer is not None:
            return
        self._client._local.batch = None
        if kind is not None or not self.steps:
            return
        args: dict[str, Any] = {"steps": self.steps}
        if self.label:
            args["label"] = self.label
        show = _printed(self.label or "Batch") if self.progress is True else self.progress or None
        results = self._client.call("doc.execute", {"command": "edit.batch", "args": args}, timeout=self.timeout, idle=self.idle, progress=show) or []
        for d, r in zip(self.deferred, results):
            d._set(r)
        self.results = list(results)


class Step:
    """A step held open on the engine: every command inside, each run at once, is one undo step named ``label``.

    ::

        with lapin.step("Facades"):
            w = lapin.architecture.add_wall(x1=0, y1=0, x2=5, y2=0)   # its result now: w.id
            lapin.architecture.add_door(wall_id=w.id, offset=1.2)

    Unlike a batch, each command answers at once (a later one may use an id an earlier one made); while it is open no
    other connection edits (the window says a script is editing). It ends with ``doc.commit`` when the block ends well
    and ``doc.rollback`` when it raises (the exception goes on): the model as it was. A step inside a step joins it, as
    the Script panel's Run is one: only the outermost decides. A connection lost rolls it back. A batch may go inside a
    step, not a step inside a batch.
    """

    def __init__(self, client: "Lapin", label: str | None = None):
        self._client = client
        self.label = label or "Script"
        self.joined = False
        self.kept: bool | None = None

    def __enter__(self) -> "Step":
        if self._client._batch() is not None:
            raise LapinError("lapin.step inside a batch: end the batch first (a batch may go inside a step).")
        r = self._client.call("doc.begin", {"label": self.label})
        self.joined = bool(isinstance(r, dict) and r.get("joined"))
        return self

    def __exit__(self, kind, value, tb) -> None:
        if kind is None:
            self._client.call("doc.commit")
            self.kept = not self.joined
            return
        self.kept = False
        try:
            self._client.call("doc.rollback")
        except Exception:  # noqa: BLE001 - the block's own exception is what goes on; a lost engine rolled it back already
            pass


class Lapin:
    """One connection to an open Lapin (the desktop app, or ``pnpm dev``).

    ``Lapin()`` finds the engine (``LAPIN_PORT``, else the engines' host files, else the ports from 14912 probed:
    docs/python.md, How a program finds Lapin) and connects to the only one open; with several open,
    ``Lapin(project="House.lapin")`` or ``Lapin(product="lapin")`` names which (else LapinError lists them).
    ``Lapin(port)`` names the port. Calls are made one at a time, from any thread; the engine sends every change as a
    ``diff`` event, which ``on("diff", f)`` receives.
    """

    def __init__(self, port: int | None = None, *, project: str | None = None, product: str | None = None,
                 connect_timeout: float = 5.0):
        tried = port or discovery.env_port()
        #: What the engine said it is (engine.hello) when it was found by looking; None when the port was named.
        self.engine: dict | None = None
        if not tried:
            try:
                self.engine = discovery.choose(discovery.find_engines(), project, product)
            except LookupError as e:
                raise LapinError(str(e)) from None
            tried = self.engine["port"]
        try:
            ws = WebSocket("127.0.0.1", tried, timeout=connect_timeout)
        except OSError as e:
            raise LapinError(f"Lapin's engine did not answer on port {tried}: {e}") from None
        self.port = tried
        self._ws: WebSocket = ws
        self._next = 1
        self._pending: dict[int, _Slot] = {}
        self._pending_lock = threading.Lock()
        self._call_lock = threading.RLock()
        self._local = threading.local()
        self._handlers: dict[str, list[Callable[[Any], Any]]] = {}
        self._events: queue.Queue = queue.Queue()
        self._dispatcher: threading.Thread | None = None
        self._collecting: list | None = None
        self._dirty = True
        self._state: Any = None
        self._elements_cache: dict[str, Element] | None = None
        self._catalogue: Catalogue | None = None
        self.closed = False
        # When the engine last said anything (a reply, an event, the heartbeat a long call sends): what ``idle`` measures.
        self._heard = time.monotonic()
        self._current: _Slot | None = None
        self._reader = threading.Thread(target=self._read, name="lapinbim-reader", daemon=True)
        self._reader.start()
        # In the Script panel: one of its Python's connections, so it edits in the run's step (docs/python.md).
        self.joined = False
        if _KERNEL_TOKEN and _KERNEL_PORT == str(self.port):
            try:
                self.call("script.join", {"token": _KERNEL_TOKEN}, timeout=connect_timeout)
                self.joined = True
            except LapinError:
                pass

    # ------------------------------------------------------------------ the wire

    def _read(self) -> None:
        error: BaseException = LapinError("The engine closed.")
        try:
            while True:
                opcode, data = self._ws.recv()
                try:
                    msg = decode(data.decode("utf-8") if opcode == TEXT else data)
                except ValueError as e:
                    print(f"lapinbim: a message from the engine could not be read: {e}", file=sys.stderr)
                    continue
                if not isinstance(msg, dict):
                    continue
                self._heard = time.monotonic()
                if "event" in msg:
                    self._event(msg["event"], msg.get("data"))
                    continue
                with self._pending_lock:
                    key = msg.get("id")
                    slot = self._pending.pop(key, None) if isinstance(key, int) else None
                if slot is not None:
                    slot.msg = msg
                    slot.done.set()
        except (ConnectionClosed, OSError) as e:
            if not self.closed:
                error = LapinError(f"The engine closed ({e}).")
        finally:
            self.closed = True
            with self._pending_lock:
                slots = list(self._pending.values())
                self._pending.clear()
            for s in slots:
                s.error = error
                s.done.set()
            self._events.put(None)

    def _event(self, name: str, data: Any) -> None:
        # The call running's own progress (another window's batch comes marked "others").
        current = self._current
        if name == "progress" and current is not None and current.progress is not None and isinstance(data, dict) and not data.get("others"):
            try:
                current.progress(str(data.get("stage") or ""), int(data.get("done") or 0), int(data.get("total") or 0))
            except Exception:
                traceback.print_exc()
        if name == "diff":
            self._dirty = True
            if isinstance(data, dict) and data.get("state") is not None:
                self._state = data["state"]
            if self._collecting is not None:
                self._collecting.append(data)
        if self._handlers.get(name) or self._handlers.get("*"):
            self._events.put((name, data))

    def _dispatch(self) -> None:
        while True:
            item = self._events.get()
            if item is None:
                return
            name, data = item
            calls = [(f, (data,)) for f in self._handlers.get(name, ())] + [(f, (name, data)) for f in self._handlers.get("*", ())]
            for f, args in calls:
                try:
                    f(*args)
                except Exception:
                    traceback.print_exc()

    def call(self, method: str, params: dict | None = None, timeout: float | None = None, *, idle: float | None = None,
             progress: Callable[[str, int, int], Any] | None = None) -> Any:
        """One protocol call (``doc.execute``, ``doc.query``, ``session.info``…): its result, or LapinError.

        ``timeout``: the most seconds to wait for the answer. ``idle``: the most seconds the engine may stay silent (a long
        call sends its progress, and a heartbeat every 5 s, while it runs): an engine that stopped answering fails the call,
        a long one does not. ``progress(stage, done, total)``: told how the call goes (a batch's steps done of all).
        """
        with self._call_lock:
            if self.closed:
                raise LapinError("The connection to Lapin is closed.", method)
            id = self._next
            self._next += 1
            slot = _Slot()
            slot.progress = progress
            with self._pending_lock:
                self._pending[id] = slot
            text = json.dumps({"id": id, "method": method, "params": params or {}}, default=_jsonable, separators=(",", ":"), ensure_ascii=False)
            # Before the send, not after: the reader's thread may already be handling the engine's first progress when
            # send_text returns, and a progress that arrives while no call is current is dropped.
            self._current = slot
            try:
                try:
                    self._ws.send_text(text)
                except OSError as e:
                    with self._pending_lock:
                        self._pending.pop(id, None)
                    raise LapinError(f"The engine closed ({e}).", method) from e
                answered, silent = self._wait(slot, timeout, idle)
            finally:
                self._current = None
            if not answered:
                with self._pending_lock:
                    self._pending.pop(id, None)
                if silent:
                    raise LapinError(f"{method}: the engine said nothing for {idle} s.", method)
                raise LapinError(f"{method} had no answer in {timeout} s.", method)
            if slot.error is not None:
                raise slot.error
            msg = slot.msg
            if msg.get("error"):
                raise LapinError(msg["error"], method, (params or {}).get("command") or (params or {}).get("name"), msg)
            # What went wrong beside a call that still went through (a save that could not carry a damaged version part
            # over, the recovery journal not written): a Python warning each.
            for w in msg.get("warnings") or []:
                warnings.warn(f"{method}: {w}", LapinWarning, stacklevel=3)
            return msg.get("result")

    def _wait(self, slot: _Slot, timeout: float | None, idle: float | None) -> tuple[bool, bool]:
        """Waits for the answer: (answered, gave up because the engine was silent for ``idle`` s)."""
        if idle is None:
            return slot.done.wait(timeout), False
        start = time.monotonic()
        self._heard = max(self._heard, start)
        while True:
            now = time.monotonic()
            left = idle - (now - self._heard)
            if timeout is not None:
                left = min(left, timeout - (now - start))
            if slot.done.wait(max(0.0, min(left, 0.5))):
                return True, False
            now = time.monotonic()
            if timeout is not None and now - start >= timeout:
                return False, False
            if now - self._heard >= idle:
                return False, True

    # ------------------------------------------------------------------ layer 1: the raw calls

    def _batch(self) -> Batch | None:
        return getattr(self._local, "batch", None)

    def execute(self, command: str, args: dict | None = None) -> Any:
        """One command, one undo step: ``execute("architecture.addWall", {"x1": 0, "y1": 0, "x2": 5, "y2": 0})``.

        Returns what the command returns (often ``{"id": …}``); inside ``with batch():`` a Deferred.
        """
        b = self._batch()
        if b is not None:
            return b.add(command, dict(args or {}))
        return self.call("doc.execute", {"command": command, "args": args or {}})

    def query(self, name: str, args: dict | None = None) -> Any:
        """A question that changes nothing: ``query("schedule.csv", {"id": …})``."""
        return self.call("doc.query", {"name": name, "args": args or {}})

    def preview(self, command: str, args: dict | None = None) -> Any:
        """A command tried on a copy of the model and given back (``doc.preview``): nothing changes, no undo step.

        Returns ``{"changed": [{"id", "type", "props", "created"?}], "removed": [ids]}`` as the entities would be after
        it, or ``{"problem": "…"}`` when the command refuses; an unknown command is a LapinError. Not inside a batch.
        """
        if self._batch() is not None:
            raise LapinError("Preview inside a batch: end the batch first.")
        return self.call("doc.preview", {"command": command, "args": args or {}})

    def undo(self) -> None:
        if self._batch() is not None:
            raise LapinError("Undo inside a batch: end the batch first.")
        self.call("doc.undo")

    def redo(self) -> None:
        if self._batch() is not None:
            raise LapinError("Redo inside a batch: end the batch first.")
        self.call("doc.redo")

    def save(self, path: str | None = None) -> Any:
        """Save the project: to its own file, or to the ``.lapin`` path given (absolute)."""
        return self.call("project.save", {"path": str(path)} if path else {})

    def export_mesh(self, path: str | None = None, *, ids: Any = None, format: str = "glb", **options: Any) -> Any:
        """The model as a 3D mesh (``project.exportMesh``; docs/plan-mesh-export.md): written to ``path`` (absolute), else its
        bytes in the reply's ``data``. ``ids`` (GlobalIds, elements or the replies that name them) exports only those, each node keeping its GlobalId in
        its ``extras``; a storey's, a building's or the site's id brings the elements it holds. The reply's ``unknown_ids`` and
        ``skipped_ids`` name those the model lacks and those it did not carry (a storey with nothing to export).
        Other options go as the engine spells them (``view_id``, ``phase``, ``edges``, ``origin``…)."""
        params: dict[str, Any] = {"format": format}
        if ids is not None:
            one = isinstance(ids, (str, Element)) or (isinstance(ids, dict) and "id" in ids)
            params["ids"] = [i.id if isinstance(i, Element) else str(i["id"]) if isinstance(i, dict) else str(i) for i in ([ids] if one else ids)]
        if path:
            params["path"] = str(path)
        else:
            params["binary"] = True
        for k, v in options.items():
            if v is not None:
                params[camel(k)] = v
        r = self.call("project.exportMesh", params)
        if not path and isinstance(r, dict) and r.get("data") is not None:
            r["data"] = bytes(r["data"])
        return r

    def info(self) -> Obj:
        """The product, its modules, the commands (name, label) and the classes with their fields (``session.info``)."""
        return self.call("session.info")

    def quantities(self, id: str | Element) -> Any:
        """An element's quantity sets."""
        return self.call("quantities.of", {"id": id.id if isinstance(id, Element) else id})

    # ------------------------------------------------------------------ bodies an external program computes (L1)

    def create_body(self, ifc_class: str, body: Any, *, storey: str | Element | None = None, name: str | None = None,
                    type: str | Element | None = None, material: str | dict | None = None, global_id: str | None = None,
                    owner: str | None = None, placement: Any = None, attrs: dict | None = None, units: str | None = None,
                    predefined_type: str | None = None, object_type: str | None = None, ifc_bridge_part: str | None = None,
                    ifc_bridge_part_name: str | None = None, ifc_bridge: str | None = None, ifc_bridge_type: str | None = None) -> Any:
        """An element whose body this program computes (``element.createBody``; docs/plan-external-geometry.md): one undo
        step, its id (its GlobalId) in the result as ``r.id``.

        ``body`` is ``{"positions": [x, y, z, …], "indices": [a, b, c, …]}`` (a triangle mesh, metres; numpy arrays are
        fine), ``{"faces": [{"outer": [[x, y, z], …], "holes": [...]}, …]}`` (planar polygons), or ``{"parts": [...]}``
        of either with a ``name``, ``color`` and ``material`` each (a part with no material is of the element's
        ``material``). ``placement``: a 4×4 matrix or ``{"at": [x, y, z], "angle": deg}``.
        ``global_id`` pins the element's IFC GlobalId (refused when the model has it); ``owner`` names the program
        (``"script:<id>"``); ``attrs`` are the program's own values, kept with the element and in its IFC. ``units``:
        ``"m"`` (the default) or ``"mm"`` for a body and placement in millimetres. A mesh's lists may be flat or rows of
        three (``vertices`` N×3, ``faces``/``triangles`` M×3, as manifold3d or trimesh give them).
        ``material`` (the element's, or a part's): a material's id or name, or ``{"name", "color", "category", "drawsAs"}``;
        ``drawsAs`` (``"concrete"``, ``"steel"``, ``"asphalt"``, ``"elastomer"``…) says what it draws as whatever its name's language.
        ``predefined_type`` and ``object_type``: its IFC PredefinedType and ObjectType (a type its class lacks is written
        USERDEFINED, named by the object type). ``ifc_bridge_part``: the IFC 4.3 bridge part it stands in (``"PIER"``,
        ``"DECK"``…); elements with the same ``ifc_bridge_part_name`` stand in one part. ``ifc_bridge``: the bridge it stands in,
        by name (one IfcBridge each), ``ifc_bridge_type`` what that bridge is (``"GIRDER"``, ``"ARCHED"``…). These six alone can
        be changed later with ``element.update``. A part ``{"smooth": True}`` is drawn without the folds between its flats.
        ``lapinbim.global_id(name)`` makes a GlobalId that is the same each time for the same name.
        """
        a: dict[str, Any] = {"ifcClass": ifc_class, "body": body}
        for key, value in (("storey", storey), ("name", name), ("type", type), ("material", material), ("globalId", global_id),
                           ("owner", owner), ("placement", placement), ("attrs", attrs), ("units", units),
                           ("predefinedType", predefined_type), ("objectType", object_type), ("ifcBridgePart", ifc_bridge_part),
                           ("ifcBridgePartName", ifc_bridge_part_name), ("ifcBridge", ifc_bridge), ("ifcBridgeType", ifc_bridge_type)):
            if value is not None:
                a[key] = value
        return self.execute("element.createBody", a)

    def set_body(self, id: str | Element, body: Any, *, placement: Any = None, units: str | None = None, attrs: Any = ...) -> Any:
        """A new body for an element made by ``create_body`` (``element.setBody``): one undo step, its GlobalId kept;
        without ``placement`` it stays where it stood. ``attrs``: the program's own values set again with it (a dict
        replaces them, ``None`` takes them off; not given, they stay)."""
        a: dict[str, Any] = {"id": id, "body": body}
        if placement is not None:
            a["placement"] = placement
        if units is not None:
            a["units"] = units
        if attrs is not ...:
            a["attrs"] = attrs
        return self.execute("element.setBody", a)

    # ------------------------------------------------------------------ topologicpy (the user's own; docs/python.md)

    def bodies(self, ids: Any, layers: str | None = None) -> Any:
        """The elements' bodies as the engine builds them, exact (``element.bodies``): for each, its ``id``, ``ifcClass``,
        ``name``, ``storey`` and ``parts``, each part's ``vertices`` and planar ``faces`` (``outer`` and ``holes``, indices
        into the vertices). A storey's id brings what it contains; rooms come as their volume of air. ``layers``:
        ``"all"`` (the default), ``"noFinishes"`` or ``"core"``."""
        from ._topologic import bodies

        return bodies(self, ids, layers)

    def from_topologic(self, topology: Any, ifc_class: str = "IfcBuildingElementProxy", **options: Any) -> Any:
        """A topologicpy topology as a Lapin element (``create_body``), or the same element's body set again (``set_body``)
        when ``global_id`` names one the model has: see ``lapinbim.from_topologic``."""
        from ._topologic import from_topologic

        return from_topologic(self, topology, ifc_class, **options)

    def to_topologic(self, ids: Any, kind: str = "cells", **options: Any) -> Any:
        """Lapin's elements as topologicpy topologies: see ``lapinbim.to_topologic``."""
        from ._topologic import to_topologic

        return to_topologic(self, ids, kind, **options)

    def room_adjacency(self, ids: Any = None, **options: Any) -> dict:
        """Each room's neighbours and what is between them, from the rooms' exact faces: see ``lapinbim.room_adjacency``."""
        from ._adjacency import room_adjacency

        return room_adjacency(self, ids, **options)

    def snapshot(self) -> Obj:
        """The whole model as the engine sends it to a window (``doc.snapshot``): nodes, relations, render, meshes, state.

        A big model comes in parts (the first as events before the reply): they are joined here. A render part with ``of``
        is another's render placed (a bar set's copies): the part ``of["part"]`` of the mesh ``of["mesh"]`` in ``meshes``,
        moved by ``of["matrix"]`` (12 numbers: the images of X, Y, Z and the origin).
        """
        return self._snapshot("doc.snapshot")

    def _snapshot(self, method: str) -> Obj:
        with self._call_lock:
            self._collecting = []
            try:
                last = self.call(method)
            finally:
                parts, self._collecting = self._collecting, None
        start = max((i for i, d in enumerate(parts) if isinstance(d, dict) and d.get("reset")), default=None)
        chunks = (parts[start:] if start is not None else []) + [last]
        out = Obj(last)
        if last.get("state") is not None:
            self._state = last["state"]
        for key in ("nodes", "relations", "render", "meshes"):
            out[key] = [x for c in chunks for x in (c.get(key) or [])]
        return out

    def state(self) -> Obj:
        """The document's state: canUndo, canRedo, undoLabel, redoLabel, dirty, path. Every diff carries it (one comes
        before the reply of each edit), so it is the last one's; before any, a snapshot's."""
        if self._state is None:
            self._state = self.snapshot().get("state")
        return self._state or Obj()

    def batch(self, label: str | None = None, *, progress: Any = None, idle: float | None = None, timeout: float | None = None) -> Batch:
        """``with lapin.batch("Facades"):`` the commands inside as one undo step (see Batch). ``progress=True`` prints its
        steps done on stderr as it runs (a callable gets ``(stage, done, total)``); ``idle=60`` fails it when the engine says
        nothing for a minute (a long batch sends its progress and a heartbeat, so it is not cut short); ``timeout`` bounds it."""
        return Batch(self, label, progress=progress, idle=idle, timeout=timeout)

    def step(self, label: str | None = None) -> Step:
        """``with lapin.step("Facades"):`` the commands inside, each answered at once, as one undo step (see Step)."""
        return Step(self, label)

    def selection(self) -> list[Element]:
        """What the window has selected now, as elements (a part selected on its own, a grid's axis, is left out).
        The desktop's Lapin with the scripting module tells it; elsewhere a LapinError says why."""
        ids = (self.call("script.selection") or {}).get("ids") or []
        elements = self._elements()
        return [elements[i] for i in ids if i in elements]

    def selected(self) -> list[Obj]:
        """What the window has selected now, each with what it is: ``id`` (its GlobalId), ``ifc_class``, ``name``,
        ``storey``, ``path`` (the wholes it is part of, outermost first, itself last) and ``bbox`` (``[[xmin, ymin, zmin],
        [xmax, ymax, zmax]]`` of its body). The same as the ``selection`` event carries (``on("selection", f)``)."""
        return list((self.call("script.selection", {"details": True}) or {}).get("items") or [])

    # ------------------------------------------------------------------ measures (L2) and watches (L3)

    def measure(self, name: str, *, query: str | None = None, args: dict | None = None, expr: str | None = None,
                id: str | Element | None = None) -> Any:
        """A named measure kept by the engine for this connection (``measure.define``); its value now.

        ``query`` (a catalogue query's name, with ``args``): its result is the value; ``expr`` with ``id``: a formula of
        Lapin's over one element (``attr.<field>``, ``qty.<Quantity>``, ``bbox.zmax``…); neither: a built-in name
        (``storey.<name>.elevation``, ``storey.<name>.height``, ``element.<id>.bbox``, ``wall.<id>.top``). After a change
        that touches what it reads, a new value comes as the ``measure`` event (``on("measure", f)``)."""
        p: dict[str, Any] = {"name": name}
        for key, value in (("query", query), ("args", args), ("expr", expr), ("id", id)):
            if value is not None:
                p[key] = value
        r = self.call("measure.define", p) or {}
        if r.get("error"):
            raise LapinError(r["error"], "measure.define", name)
        return r.get("value")

    def measure_value(self, name: str) -> Any:
        """A measure's value now: one this connection defined, or a built-in (``measure.get``)."""
        r = self.call("measure.get", {"name": name}) or {}
        if r.get("error"):
            raise LapinError(r["error"], "measure.get", name)
        return r.get("value")

    def remove_measure(self, name: str) -> bool:
        return bool((self.call("measure.remove", {"name": name}) or {}).get("removed"))

    def watch(self, ids: Any = None, measures: Any = None, *, script: str | None = None) -> Any:
        """Be told when elements or measures change (``script.watch``; docs/plan-external-geometry.md, L3).

        Without ``script``: this connection's watch; after another connection's change (the user's, an undo) that touches
        one of ``ids`` (an attribute, or its body rebuilt) or changes one of ``measures`` (names this connection defined,
        or built-ins), the ``watch`` event comes ``{watch, ids, measures}`` (``on("watch", f)``); this connection's own
        edits never fire it. Returns ``{watch, ids, measures}``; ``unwatch(r.watch)`` ends it.

        With ``script`` (a project script's name or id): kept in the project (one undo step); Lapin runs that script
        again, trusted only, as its own undo step "<script> regenerated"."""
        p: dict[str, Any] = {}
        if ids is not None:
            p["ids"] = [ids] if isinstance(ids, (str, Element)) else list(ids)
        if measures is not None:
            p["measures"] = [measures] if isinstance(measures, str) else list(measures)
        if script is not None:
            p["script"] = script
        return self.call("script.watch", p)

    def unwatch(self, watch: str | None = None, *, script: str | None = None) -> Any:
        """A watch ended: this connection's by its id, or a project script's (``script``)."""
        return self.call("script.unwatch", {"script": script} if script is not None else {"watch": watch})

    def on(self, event: str, handler: Callable[[Any], Any]) -> Callable[[], None]:
        """``handler(data)`` for each ``event`` the engine sends ("diff", "progress", "presence", "delivery", "selection", "measure", "watch"); "*" gets
        ``handler(name, data)`` for all. Handlers run one at a time on a thread of their own. Returns what removes it."""
        self._handlers.setdefault(event, []).append(handler)
        if self._dispatcher is None:
            self._dispatcher = threading.Thread(target=self._dispatch, name="lapinbim-events", daemon=True)
            self._dispatcher.start()

        def off() -> None:
            if handler in self._handlers.get(event, []):
                self._handlers[event].remove(handler)

        return off

    def close(self) -> None:
        if self.closed:
            return
        self.closed = True
        self._ws.close()
        self._reader.join(timeout=2)

    def __enter__(self) -> "Lapin":
        return self

    def __exit__(self, *exc) -> None:
        self.close()

    # ------------------------------------------------------------------ layer 2: typed, from the catalogue

    def catalogue(self, refresh: bool = False) -> Catalogue:
        """The commands, queries and classes this engine has, with their arguments (``session.catalogue`` and ``session.info``)."""
        if self._catalogue is None or refresh:
            info = self.info()
            try:
                served = self.call("session.catalogue")
            except LapinError:
                served = bundled()  # an engine from before the catalogue
            self._catalogue = Catalogue(merge(info, served))
        return self._catalogue

    def ns(self, name: str) -> Namespace:
        """A namespace by its engine prefix or Python name (``ns("cutOrder")``, ``ns("architecture")``)."""
        calls = self.catalogue().namespace(name)
        if calls is None:
            raise AttributeError(f"Lapin has no commands under {name!r}.")
        return Namespace(self, name, calls)

    def command(self, name: str) -> Callable[..., Any]:
        """A command or query by its engine name (``command("architecture.addWall")``), typed as the namespaces are."""
        e = self.catalogue().entry(name)
        if e is None:
            raise AttributeError(f"Lapin has no command or query {name!r}.")
        return bind(self, e)

    @property
    def model(self) -> Model:
        """The open model's entities (``lapin.model.walls``)."""
        return Model(self)

    @property
    def ui(self) -> UI:
        """Questions to the user and tools in My tools (``l.ui.ask(...)``; see lapinbim._ui)."""
        from ._ui import UI

        return UI(lambda: self)

    def _elements(self) -> dict[str, Element]:
        if self._elements_cache is None or self._dirty:
            # Cleared before asking: a diff while the snapshot is on its way marks it stale again.
            self._dirty = False
            nodes = self._nodes()
            self._elements_cache = {n["id"]: Element(self, n) for n in nodes}
        return self._elements_cache

    def _nodes(self) -> list:
        """The model's entities without its render (``doc.nodes``: nothing is built); an engine from before it, a snapshot's."""
        if not getattr(self, "_no_nodes", False):
            try:
                return self._snapshot("doc.nodes").get("nodes") or []
            except LapinError as e:
                if "doc.nodes" not in str(e) and "nknown" not in str(e):
                    raise
                self._no_nodes = True
        return self.snapshot().get("nodes") or []

    def __getattr__(self, name: str) -> Namespace:
        if name.startswith("_"):
            raise AttributeError(name)
        return self.ns(name)

    def __dir__(self):
        names = list(super().__dir__())
        if self._catalogue is not None:
            names += list(self._catalogue.namespaces)
        return names

    def __repr__(self) -> str:
        return f"<Lapin on 127.0.0.1:{self.port}{' (closed)' if self.closed else ''}>"
