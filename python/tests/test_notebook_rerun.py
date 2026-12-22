"""A notebook that builds a house through the shell, Run all twice as the Script panel runs it (decision 3895): ``script.run``
with the notebook's key and its cells, so the engine's replace path (``doc.begin {outputs}``, decision 3502) is the one taken,
not ``lapin.step`` as ``run_notebook.py`` does. The second run is refused nothing, and the house keeps every GlobalId:
the shell and what it built are the shell's, never a cell's outputs to delete. Against a real engine (tests/engine.py)."""

from __future__ import annotations

import json
import queue
import re
import time
import unittest
from collections import Counter
from pathlib import Path

from lapinbim import Lapin

from .engine import ROOT, require

DELIMITER = re.compile(r"^#\s*%%(?:\s*\[(\w+)\])?(.*)$")


def run_all_cells(text: str) -> list[dict]:
    """The cells a Run all sends (ui/src/modules/scripting/notebook.ts: parseNotebook, then runCode): code cells as they are,
    a calc cell as ``lapin.calc.run(id, source)``, markdown left out; each with its id and its mode (``append`` or replace)."""
    lines = text.replace("\r\n", "\n").split("\n")
    marks = [(i, m) for i, line in enumerate(lines) if (m := DELIMITER.match(line))]
    cells = []
    for n, (i, m) in enumerate(marks):
        end = marks[n + 1][0] if n + 1 < len(marks) else len(lines)
        kind = (m.group(1) or "code").lower()
        meta = m.group(2) or ""
        cid = (re.search(r'id="([^"]+)"', meta) or [None, f"cell{n}"])[1]
        body = lines[i + 1:end]
        if kind != "code":
            body = [l[2:] if l.startswith("# ") else "" if l == "#" else l[1:] if l.startswith("#") else l for l in body]
        source = "\n".join(body).strip("\n")
        if not source.strip():
            continue
        mode = "append" if re.search(r"\bappend\b", meta) else "replace"
        if kind == "code":
            cells.append({"id": cid, "code": source, "mode": mode})
        elif kind == "calc":
            cells.append({"id": cid, "code": f"lapin.calc.run({json.dumps(cid)}, {json.dumps(source)})", "mode": mode})
    return cells


class ShellNotebookRerunTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        cls.lapin = Lapin(cls.engine.port)

    @classmethod
    def tearDownClass(cls):
        cls.lapin.close()

    def setUp(self):
        status = self.lapin.call("script.status", {})
        if not status.get("ok"):
            self.skipTest(f"the engine runs no Python: {status.get('message')}")
        self.lapin.call("project.new")

    def run_all(self, name: str, cells: list[dict]) -> dict:
        events: queue.Queue = queue.Queue()
        off = self.lapin.on("script.output", events.put)
        try:
            args = {"code": "\n\n".join(c["code"] for c in cells), "name": name, "echo": True, "source": f"project:{name}", "cells": cells}
            run = self.lapin.call("script.run", args)
            self.assertIsNotNone(run.get("run"), run)
            errors, deadline = [], time.time() + 600
            while True:
                e = events.get(timeout=max(0.01, deadline - time.time()))
                if e.get("id") != run["run"]:
                    continue
                if e.get("type") == "err":
                    errors.append(e["text"])
                if e.get("type") == "done":
                    self.assertTrue(e.get("ok"), "".join(errors) or e)
                    return e
        finally:
            off()

    SHARED = ("IfcMaterial", "IfcDoorType", "IfcWindowType", "IfcStairType")

    def state(self):
        """The ids of what the house stands on, by class (SHARED), beside the ids of what the shell built and every class's count."""
        everything = [e for e in self.lapin.model.all() if e.type != "LapinScriptOutputs"]
        built = {e.id for e in everything if isinstance(e.attrs.get("spaceLayout"), dict)}
        shared = {c: {e.id for e in everything if e.type == c} for c in self.SHARED}
        return built, Counter(e.type for e in everything), shared

    def test_the_shell_house_example_runs_all_again_with_the_same_house(self):
        path = ROOT / "python/examples/shell_house.py"
        text = re.sub(r"^PAUSE = .*$", "PAUSE = 0", path.read_text(encoding="utf-8"), flags=re.M)
        cells = run_all_cells(text)
        self.assertIn("build", [c["id"] for c in cells])
        self.run_all(path.name, cells)
        built, counts, shared = self.state()
        self.assertGreater(len(built), 20)
        self.assertGreater(counts["IfcDoor"], 0)
        # Run all again: nothing refused, the same elements with the same GlobalIds, none twice, the doors and windows still there with
        # the materials their types name (by name, never by id) and the types they have.
        self.run_all(path.name, cells)
        again, counts_again, shared_again = self.state()
        self.assertEqual(built, again)
        self.assertEqual(1, len(self.lapin.query("architecture.shells", {})["shells"]))
        self.assertEqual({c: n for c, n in counts.items() if c != "IfcStairType"}, {c: n for c, n in counts_again.items() if c != "IfcStairType"})
        for c in self.SHARED[:3]:
            self.assertEqual(shared[c], shared_again[c], c)
        # The one thing a re-run takes away is a stair type the build tried and no stair uses (decision 3978: what nothing uses is
        # replaced, and the build, up to date, makes none again); the stair keeps the type it has.
        self.assertTrue(shared_again["IfcStairType"] and shared_again["IfcStairType"] <= shared["IfcStairType"])
        # After that the project holds still: a third Run all changes nothing.
        self.run_all(path.name, cells)
        self.assertEqual((again, counts_again, shared_again), self.state())


if __name__ == "__main__":
    unittest.main()
