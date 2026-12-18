"""Run a percent-format Lapin notebook (``# %%`` cells, ``[calc]`` cells, ``[markdown]`` notes) against the Lapin that is open,
from a terminal, as the Script panel's Run all does: the same namespace (``lapin`` and the short API), the calculation cells
through the engine's formula language, the code cells in order.

    python3 run_notebook.py house.py                      # every cell, against the only Lapin open
    python3 run_notebook.py house.py --only compare       # those cells, after the [calc] cells and the cell "setup"
    python3 run_notebook.py house.py --from rooms         # the parameter and setup cells, then from "rooms" on
    python3 run_notebook.py house.py --port 14913         # one Lapin of several (else --project NAME, or LAPIN_PORT)
    python3 run_notebook.py house.py --pause 0            # no pause between steps (PAUSE in the notebook)
    python3 run_notebook.py house.py --save mine          # also saved in the user's scripts (Script panel → Mine)
    python3 run_notebook.py house.py --save project       # … or in the project (scripting.save), shown under Project's

Each cell is one undo step (``--no-steps``: each command its own). What the shell built is compared before and after the
run, by GlobalId: ``kept / new / deleted`` is printed at the end, so a second run shows the ids kept.

It needs the ``lapinbim`` package of the same Lapin: the installed app carries it in its resources, beside the MCP script
that *? → Connect an AI agent* shows (``<resources>/python``); this script looks there by itself on macOS, and is told
with ``--package <resources>/python`` (or ``LAPINBIM_PATH``) elsewhere. In a checkout of lapin-pro: ``--package
<repo>/python``. ``pip install lapinbim`` (Python 3.11 or newer) also works when its version matches the app. It never starts, closes or saves a project by itself (``--new-project`` starts an empty one,
only when the user asked for it: what is open and unsaved is lost).
"""

from __future__ import annotations

import argparse
import re
import sys
import time
import traceback
from pathlib import Path


def cells(path: Path) -> list[tuple[str, str, str]]:
    """The notebook's cells as (kind, id, source); a commented cell (markdown, calc) uncommented, as the window reads it."""
    out: list[tuple[str, str, list[str]]] = []
    for line in path.read_text(encoding="utf-8").splitlines():
        m = re.match(r"^#\s*%%(?:\s+\[(\w+)\])?(?:\s+(.*))?$", line)
        if m:
            idm = re.search(r'id="([^"]+)"', m.group(2) or "")
            out.append((m.group(1) or "code", idm.group(1) if idm else f"cell{len(out) + 1}", []))
            continue
        if out:
            out[-1][2].append(line)
    res = []
    for kind, cid, lines in out:
        if kind != "code":
            lines = [l[2:] if l.startswith("# ") else "" if l == "#" else l[1:] if l.startswith("#") else l for l in lines]
        res.append((kind, cid, "\n".join(lines).strip("\n")))
    return res


def built_ids(lapin) -> set[str]:
    """The elements a shell (or a space layout) built: they carry ``spaceLayout``."""
    return {e.id for e in lapin.model.all() if isinstance(e.attrs.get("spaceLayout"), dict)}


def main(argv: list[str] | None = None) -> int:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("notebook")
    p.add_argument("--port", type=int)
    p.add_argument("--project")
    p.add_argument("--only", help="cell ids, comma separated")
    p.add_argument("--from", dest="start", help="the [calc] cells and the cell with id 'setup', then from this cell on")
    p.add_argument("--pause", type=float, help="seconds each shown step stays on screen (the notebook's PAUSE)")
    p.add_argument("--no-steps", action="store_true", help="no undo step per cell")
    p.add_argument("--save", choices=("mine", "project"))
    p.add_argument("--package", help="the folder holding lapinbim (the app's <resources>/python, or <lapin-pro>/python)")
    p.add_argument("--new-project", action="store_true", help="start an empty project first (only when the user asked)")
    a = p.parse_args(argv)

    import os
    here = Path(__file__).resolve()
    candidates = [a.package, os.environ.get("LAPINBIM_PATH"),
                  # the skill inside a lapin-pro checkout (.claude/skills/plan-to-shell): the checkout's own package
                  *[str(d / "python") for d in here.parents if (d / "python/lapinbim/__init__.py").exists()][:1],
                  "/Applications/Lapin.app/Contents/Resources/resources/python",
                  str(Path.home() / "Applications/Lapin.app/Contents/Resources/resources/python")]
    for c in candidates:
        if c and (Path(c) / "lapinbim/__init__.py").exists():
            sys.path.insert(0, str(Path(c)))
            break
    try:
        import lapinbim
        from lapinbim import easy
    except ImportError:
        print("lapinbim not found: --package <the app's resources>/python, or pip install lapinbim", file=sys.stderr)
        return 2

    shell_api = getattr(getattr(lapinbim, "_shell", None), "Shell", None)
    missing = [m for m in ("show", "add_storey", "lock", "set_knife", "edge") if not hasattr(shell_api, m)]
    if missing:
        print(f"! This lapinbim ({Path(lapinbim.__file__).parent}) has no Shell.{', Shell.'.join(missing)}: the Lapin it came "
              "with is older than the shell's notebook steps. Update Lapin (? → Check for updates) or pass --package.",
              file=sys.stderr)

    nb = Path(a.notebook).resolve()
    client = lapinbim.connect(a.port, project=a.project) if (a.port or a.project) else lapinbim.connect()
    print(f"Lapin on port {client.port} (lapinbim {lapinbim.__version__} from {Path(lapinbim.__file__).parent})")
    if a.new_project:
        client.call("project.new")
        print("A new, empty project.")
    if a.save:
        code = nb.read_text(encoding="utf-8")
        if a.save == "mine":
            client.call("script.save", {"name": nb.name, "code": code})
        else:
            have = [s for s in (client.query("scripting.list", {}) or []) if s.get("name") == nb.name]
            client.execute("scripting.save", {**({"id": have[0]["id"]} if have else {}), "name": nb.name, "code": code})
        print(f"Saved as {nb.name} ({'Mine' if a.save == 'mine' else 'the project'}).")

    all_cells = cells(nb)
    only = set(a.only.split(",")) if a.only else None
    started = a.start is None
    ns = {"__name__": "__main__", "lapin": lapinbim, **easy.exports()}
    if a.pause is not None:
        ns["PAUSE"] = a.pause
    before = built_ids(lapinbim)
    t0 = time.perf_counter()
    for kind, cid, source in all_cells:
        if a.start is not None and cid == a.start:
            started = True
        run = (cid in only or kind == "calc" or cid == "setup") if only else (started or kind == "calc" or cid == "setup")
        if not run or kind == "markdown" or not source.strip():
            continue
        print(f"\n── [{kind}] {cid}")
        try:
            if kind == "calc":
                lapinbim.calc.run(cid, source, ns)
                print("  " + ", ".join(f"{k} = {v['si']:g}" for k, v in lapinbim.calc.values.items() if v.get("cell") == cid))
            elif kind == "code":
                code = compile(source, f"{nb.name}#{cid}", "exec")
                if a.no_steps:
                    exec(code, ns)
                else:
                    with lapinbim.step(f"{nb.stem} · {cid}"):
                        exec(code, ns)
            else:
                print(f"  (a {kind} cell: not run from a terminal)")
        except Exception:
            traceback.print_exc()
            print(f"\nStopped at cell {cid!r}: the cells run before it are kept (each its own undo step); this one was rolled back.", file=sys.stderr)
            return 1
    after = built_ids(lapinbim)
    print(f"\nRan in {time.perf_counter() - t0:.1f} s. Built elements: {len(after & before)} kept, "
          f"{len(after - before)} new, {len(before - after)} deleted (by GlobalId).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
