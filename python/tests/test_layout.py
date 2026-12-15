"""Space layouts in Python (docs/plan-space-layout.md, stage 1): ``lapin.layout`` and the short API's ``layout_from_text``,
``shell`` and ``build`` with a fake connection; against a real engine, a layout read and built twice with the same GlobalIds,
and the example notebook ``python/examples/house_p1e.py`` run cell by cell as the notebook runs it."""

from __future__ import annotations

import io
import re
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

import lapinbim
from lapinbim import easy
from lapinbim._layout import Layout, LayoutError, Layouts

from .engine import require

EXAMPLE = Path(__file__).resolve().parents[1] / "examples" / "house_p1e.py"

TEXT = """x: A=0, B=+bay, C=+3.60
y: 1=0, 2=+3.60, 3=+4.20
P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
"""


class _Fake:
    def __init__(self, ok: bool = True):
        self.asked: list[tuple[str, str, dict]] = []
        self.ok = ok

    def query(self, name, args=None):
        self.asked.append(("query", name, args))
        if not self.ok:
            return {"ok": False, "errors": [{"line": 3, "col": 1, "message": "x@1 cuts in 2 parts, but 3 are given"}], "storeys": []}
        return {"ok": True, "errors": [], "warnings": [], "storeys": [
            {"name": "P", "roomArea": 60.0, "outdoorArea": 0.0, "spaces": [{"id": "kitchen", "area": 15.12}],
             "silhouette": {"loops": [], "area": 60.84, "tees": [[4.2, 0]]}},
            {"name": "E", "roomArea": 40.0, "outdoorArea": 7.0, "spaces": [],
             "silhouette": {"loops": [], "area": 40.0, "tees": []}, "below": {"storey": "P", "terraces": [{"area": 20.0, "outdoor": ["deck"]}], "cantilevers": []}},
        ]}

    def execute(self, name, args=None):
        self.asked.append(("execute", name, args))
        return {"counts": {"walls": 9}}


class LayoutTests(unittest.TestCase):
    def test_the_namespace_numbers_go_with_the_text(self):
        fake = _Fake()
        layouts = Layouts(lambda: fake)
        lay = layouts.from_text(TEXT, namespace={"bay": 4.2, "name": "x", "_private": 1.0, "flag": True})
        self.assertEqual(lay.inputs, {"bay": 4.2})
        self.assertTrue(lay.ok)
        self.assertEqual(fake.asked[0][1], "architecture.readLayout")
        self.assertEqual(fake.asked[0][2], {"text": TEXT, "inputs": {"bay": 4.2}})
        lay.read()
        self.assertEqual(len(fake.asked), 1)  # read once
        self.assertEqual(lay.spaces("P"), [{"id": "kitchen", "area": 15.12, "storey": "P"}])

    def test_a_cell_binds_its_layout_to_its_id_and_a_bad_one_stops_the_run(self):
        fake = _Fake()
        layouts = Layouts(lambda: fake)
        ns: dict = {"bay": 4.2}
        lay = layouts.cell("house", TEXT, ns)
        self.assertIs(ns["house"], lay)
        self.assertIs(layouts.cells["house"], lay)
        layouts.cell("check-2", TEXT, ns)
        self.assertIn("layout_check_2", ns)
        bad = Layouts(lambda: _Fake(ok=False))
        with self.assertRaises(LayoutError) as e:
            bad.cell("bad", "P: x@1 [a, b, c]", {})
        self.assertIn("line 3: x@1 cuts in 2 parts", str(e.exception))

    def test_shell_and_build(self):
        fake = _Fake()
        layouts = Layouts(lambda: fake)
        lay = Layout(TEXT, {"bay": 4.2}, "house", lambda: fake)
        s = layouts.shell(lay)
        self.assertEqual([x["storey"] for x in s], ["P", "E"])
        self.assertEqual(layouts.shell(lay, "E")["terraces"][0]["outdoor"], ["deck"])
        r = layouts.build(lay, {"types": {"shell": 0.38}})
        self.assertEqual(r, {"counts": {"walls": 9}})
        self.assertEqual(fake.asked[-1], ("execute", "architecture.buildLayout", {"text": TEXT, "inputs": {"bay": 4.2}, "rules": {"types": {"shell": 0.38}}, "name": "house"}))

    def test_the_short_api_has_them(self):
        fake = _Fake()
        with mock.patch.object(lapinbim, "layout", Layouts(lambda: fake)):
            bay = 4.2  # noqa: F841 - read from this frame by layout_from_text
            lay = easy.layout_from_text(TEXT)
            self.assertEqual(lay.inputs.get("bay"), None)  # a local is not the module's namespace
            lay = easy.layout_from_text(TEXT, bay=4.2)
            self.assertEqual(lay.inputs["bay"], 4.2)
            self.assertEqual(len(easy.shell(lay)), 2)
            easy.build(lay)
        for n in ("layout_from_text", "shell", "build"):
            self.assertIn(n, easy.exports())


def notebook_cells(path: Path) -> list[tuple[str, str, str]]:
    """A percent-format notebook's cells: (kind, id, source), commented cells uncommented, as the window reads them."""
    cells: list[tuple[str, str, list[str]]] = []
    for line in path.read_text(encoding="utf-8").splitlines():
        m = re.match(r"^#\s*%%(?:\s+\[(\w+)\])?(?:\s+(.*))?$", line)
        if m:
            idm = re.search(r'id="([^"]+)"', m.group(2) or "")
            cells.append((m.group(1) or "code", idm.group(1) if idm else "", []))
            continue
        if cells:
            cells[-1][2].append(line)
    out = []
    for kind, cid, lines in cells:
        if kind != "code":
            lines = [l[2:] if l.startswith("# ") else "" if l == "#" else l[1:] if l.startswith("#") else l for l in lines]
        out.append((kind, cid, "\n".join(lines).strip("\n")))
    return out


class LiveLayoutTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        cls.lapin = lapinbim.Lapin(cls.engine.port)

    @classmethod
    def tearDownClass(cls):
        cls.lapin.close()

    def setUp(self):
        self.lapin.call("project.new")
        self.patch = mock.patch.object(lapinbim, "client", lambda: self.lapin)
        self.patch.start()
        self.addCleanup(self.patch.stop)

    def made(self) -> dict[str, str]:
        return {e.attrs["spaceLayout"]["key"]: e.id for e in self.lapin.model.all() if isinstance(e.attrs.get("spaceLayout"), dict)}

    def test_a_layout_read_and_built_twice_keeps_its_ids(self):
        lay = lapinbim.layout.from_text(TEXT, namespace={"bay": 4.2})
        self.assertTrue(lay.ok, lay.errors)
        self.assertEqual([s["name"] for s in lay.storeys], ["P"])
        r = lapinbim.layout.build(lay)
        self.assertEqual(r["counts"]["rooms"], 5)
        first = self.made()
        self.assertTrue(first)
        lapinbim.layout.build(lay)
        self.assertEqual(self.made(), first)

    def test_the_example_notebook_builds_the_house(self):
        ns: dict = dict(easy.exports())
        ns["lapin"] = lapinbim
        out = io.StringIO()
        with redirect_stdout(out):
            for kind, cid, source in notebook_cells(EXAMPLE):
                if kind == "calc":
                    lapinbim.calc.run(cid, source, ns)
                elif kind == "layout":
                    lapinbim.layout.cell(cid, source, ns)
                elif kind == "code":
                    exec(compile(source, f"{EXAMPLE.name}#{cid}", "exec"), ns)  # noqa: S102 - the repository's own example
        built = ns["built"]
        self.assertEqual(built["counts"]["outdoor"], 1)
        self.assertEqual(sorted(built["storeys"]), ["E", "P"])
        self.assertGreater(built["counts"]["walls"], 10)
        self.assertGreater(len([e for e in self.lapin.model.of("IfcDoor")]), 4)
        # Stage 5: the rules' and the defaults' doors and windows, the glazing said, the stair, the terrace's floor and parapet, the roof.
        self.assertTrue(built["glazing"])
        self.assertTrue(all(g["ok"] for g in built["glazing"]), built["glazing"])
        self.assertEqual(built["counts"]["stairs"], 1)
        self.assertEqual(len(list(self.lapin.model.of("IfcStair"))), 1)
        self.assertEqual(built["counts"]["roofs"], 1)
        self.assertEqual(built["roofs"][0]["shape"], "hip")
        self.assertEqual(built["counts"]["parapets"], 2)
        self.assertEqual(built["counts"]["outdoorFloors"], 1)
        self.assertTrue(any(isinstance(e.attrs.get("spaceLayout"), dict) and "|opening|entrance" in e.attrs["spaceLayout"]["key"]
                            for e in self.lapin.model.of("IfcDoor")))
        self.assertIn("Stair on P", out.getvalue())
        self.assertIn("Roof over E: hip", out.getvalue())
        parts = sorted(e.id for e in self.lapin.model.all() if e.attrs.get("outdoorOf"))
        self.assertIn("uncovered below", out.getvalue())
        self.assertIn("Living room", out.getvalue())
        # Run all again: the same elements, the same GlobalIds.
        first = self.made()
        with redirect_stdout(io.StringIO()):
            exec(compile(next(s for k, c, s in notebook_cells(EXAMPLE) if c == "build"), "build", "exec"), ns)  # noqa: S102
        self.assertEqual(self.made(), first)
        self.assertEqual(sorted(e.id for e in self.lapin.model.all() if e.attrs.get("outdoorOf")), parts)


if __name__ == "__main__":
    unittest.main()
