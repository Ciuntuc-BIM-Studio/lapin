# Written by scripts/python-easy.mjs from the command catalogue: do not edit.
from typing import Any, Sequence

from ._frame import Obj
from ._model import Element

Storey = str | float | Element | None

def wall(start: Sequence[float], end: Sequence[float], h: float | None = None, *, storey: Storey = None, type: Any = None, join: bool | None = None, join_style: Any = None, no_type: bool | None = None, thickness: float | None = None, material: str | None = None, reference: Any = None, remember_reference: bool | None = None, top: float | None = None, flip: bool | None = None, lean: Any = None, lean_from: Any = None, opening_cut: Any = None, thickness_top: float | None = None, plumb_face: str | None = None, taper_layer: float | None = None, x3: float | None = None, y3: float | None = None, base: float | None = None, height: float | None = None, base_offset: float | None = None, top_offset: float | None = None) -> Element | Obj:
    """A wall from `start` to `end` ((x, y) in metres), `h` high."""

def slab(points: Sequence[Sequence[float]], t: float | None = None, *, storey: Storey = None, type: Any = None, arcs: Any = None, offset: float | None = None, no_type: bool | None = None, thickness: float | None = None, material: str | None = None) -> Element | Obj:
    """A slab over the polygon `points`; `t` its thickness (a slab type of that thickness is found or made)."""

def column(at: Sequence[float], h: float | None = None, *, storey: Storey = None, type: Any = None, section: str | None = None, rotation: float | None = None, top_offset: float | None = None, height: float | None = None, lean: float | None = None, lean_toward: float | None = None, top_x: float | None = None, top_y: float | None = None, base_cut: str | None = None, top_cut: str | None = None, base: float | None = None, base_offset: float | None = None) -> Element | Obj:
    """A column at `at` ((x, y)), `h` high; `lean` its degrees from vertical towards `lean_toward` (a leaning column)."""

def beam(start: Sequence[float], end: Sequence[float], *, storey: Storey = None, type: Any = None, view_id: str | None = None, a: list | None = None, b: list | None = None, z1: float | None = None, z2: float | None = None, insertion: str | None = None, start_cut: Any = None, end_cut: Any = None, under: str | None = None, under_offset: float | None = None, join_style: Any = None, x3: float | None = None, y3: float | None = None, top: float | None = None, top_end: float | None = None, top_offset: float | None = None, top_offset_end: float | None = None) -> Element | Obj:
    """A beam from `start` to `end` ((x, y)); `top_end` its end's top offset (a sloped beam), `insertion` the line the heights give (top, center, bottom)."""

def door(wall: Any, at: float | None = None, *, type: Any = None, x: float | None = None, y: float | None = None, sill_from: str | None = None, sill: float | None = None, width: float | None = None, height: float | None = None, flip_hand: bool | None = None, flip_side: bool | None = None) -> Element | Obj:
    """A door in `wall`, `at` metres along it."""

def window(wall: Any, at: float | None = None, *, type: Any = None, x: float | None = None, y: float | None = None, sill_from: str | None = None, sill: float | None = None, width: float | None = None, height: float | None = None, flip_hand: bool | None = None, flip_side: bool | None = None) -> Element | Obj:
    """A window in `wall`, `at` metres along it, `sill` above the floor."""

def room(points: Sequence[Sequence[float]], *, storey: Storey = None, region: Any = None, number: str | None = None, height: float | None = None, name: str | None = None, function: str | None = None, department: str | None = None, finish_floor: str | None = None, arcs: Any = None) -> Element | Obj:
    """A room over the polygon `points`."""
