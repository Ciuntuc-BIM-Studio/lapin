"""Layout styles (docs/plan-shell-volume.md §2.5, decision 3672, stage 5): named sets of the space layout's build rules, kept in
the project (edited in the shell's Style dialog) and in code. ::

    lapin.styles.save("Brick house", {"types": {"shell": 0.38, "partition": 0.10}, "roof": {"kind": "hipped", "pitch": 35}})
    rules = style("Brick house", roof={"pitch": 30})   # the project's style with a local override, objects merged
    build(house, rules)                                 # or name it: build(house, {"style": "Brick house"})

Lapin's built-in styles are listed too (``builtIn: True``), ``Modern`` (decision 3811: a flat roof behind a parapet, rendered walls,
large windows, glass railings): ``shell.style("Modern")``, or ``style("Modern", roof={"parapet": 0.9})``; saved under its name, the
project's copy wins over it.

A shell carries one (``shell.style("Brick house")``) and a space on its programme line too
(``living = room Living 25 style=glazed-south``: that style's ``openings``, a list, or by the space's id or function).
"""

from __future__ import annotations

import copy
from typing import Any, Callable


def merge(under: dict, over: dict) -> dict:
    """``over`` merged over ``under``: objects key by key, anything else replaced (what the engine does)."""
    out = copy.deepcopy(under)
    for k, v in over.items():
        out[k] = merge(out[k], v) if isinstance(v, dict) and isinstance(out.get(k), dict) else copy.deepcopy(v)
    return out


class Styles:
    """``lapin.styles``: the project's layout styles."""

    def __init__(self, client: Callable[[], Any]):
        self._client = client

    def list(self) -> list[dict]:
        """``[{id, name, rules, builtIn?}]``: the project's, then the built-in ones it has none of the same name of."""
        return list((self._client().query("architecture.layoutStyles", {}) or {}).get("styles") or [])

    def get(self, name: str) -> dict:
        """A style's rules, by its name or id (a copy)."""
        for s in self.list():
            if s.get("name", "").lower() == name.lower() or s.get("id") == name:
                return copy.deepcopy(s.get("rules") or {})
        raise KeyError(f"The project has no layout style {name!r}.")

    def save(self, name: str, rules: dict) -> str:
        """A style written to the project (a new one, or the one of that name changed). One undo step. Its id."""
        existing = next((s for s in self.list() if s.get("name", "").lower() == name.lower() and not s.get("builtIn")), None)
        args: dict[str, Any] = {"name": name, "rules": rules}
        if existing:
            args["id"] = existing["id"]
        return (self._client().execute("architecture.saveLayoutStyle", args) or {}).get("id", "")

    def delete(self, name: str) -> None:
        for s in self.list():
            if (s.get("name", "").lower() == name.lower() or s.get("id") == name) and not s.get("builtIn"):
                self._client().execute("architecture.deleteLayoutStyle", {"id": s["id"]})
                return
        raise KeyError(f"The project has no layout style {name!r}.")

    def __call__(self, name: str, **overrides: Any) -> dict:
        """The project's style ``name`` with local overrides merged over it: ``style("Brick house", roof={"pitch": 30})``."""
        return merge(self.get(name), overrides)
