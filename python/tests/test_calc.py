"""Stage 7 of docs/plan-python-notebook-2.md (decision 3506): ``lapin.calc``. A calculation cell run from Python sends the
namespace's numbers (the calculation cells' own with their units), puts the names it defines back as floats in SI, keeps
their units in ``lapin.calc.values``, tells the window what it gave, and raises at a failing line; against a real engine,
the plan's beam."""

from __future__ import annotations

import unittest

from lapinbim import Lapin
from lapinbim._calc import Calc, CalcError

from .engine import require
from .test_kernel import Kernel


class _Fake:
    def __init__(self, answer: dict):
        self.answer = answer
        self.asked: list[tuple[str, dict]] = []

    def query(self, name: str, args: dict | None = None):
        self.asked.append((name, args or {}))
        return self.answer


ANSWER = {
    "lines": [{"line": 1, "kind": "assign", "name": "M", "text": "M = q·L²/8 = 54.0 kNm"}],
    "values": {"M": {"si": 54000.0, "unit": "kNm", "value": 54.0, "display": "54.0 kNm"}},
    "errors": 0,
}


class CalcTests(unittest.TestCase):
    def test_a_cell_reads_the_namespace_and_defines_floats_in_si(self):
        fake = _Fake(ANSWER)
        calc = Calc(lambda: fake)
        seen = []
        calc._sink = lambda cell, result, inputs: seen.append((cell, result["errors"], inputs))
        ns = {"q": 12000, "flag": True, "name": "x", "_hidden": 1.0, "lst": [1], "nan": float("nan"), "L": 6.0}
        calc.run("beam", "M = q·L²/8", ns)
        self.assertEqual(fake.asked[0][0], "calc.evaluate")
        self.assertEqual(fake.asked[0][1]["source"], "M = q·L²/8")
        self.assertEqual(fake.asked[0][1]["inputs"], {"q": 12000.0, "L": 6.0})
        self.assertEqual(ns["M"], 54000.0)
        self.assertIsInstance(ns["M"], float)
        self.assertEqual(calc.values["M"]["unit"], "kNm")
        self.assertEqual(calc.values["M"]["cell"], "beam")
        self.assertEqual(seen, [("beam", 0, {"q": 12000.0, "L": 6.0})])
        # A name the cells defined goes on with its unit while it holds their value; changed in Python, it is a plain number.
        self.assertEqual(calc.inputs(ns)["M"], {"si": 54000.0, "unit": "kNm"})
        ns["M"] = 1.0
        self.assertEqual(calc.inputs(ns)["M"], 1.0)

    def test_the_short_apis_units_are_not_read_as_names(self):
        from lapinbim import easy
        calc = Calc(lambda: _Fake(ANSWER))
        ns = {**easy.exports(), "L": 6.0}
        given = calc.inputs(ns)
        self.assertEqual(given, {"L": 6.0})  # cm, m, kN… stay units in `30 cm`
        ns["m"] = 5.0  # a name the user set themselves is read
        self.assertEqual(calc.inputs(ns)["m"], 5.0)

    def test_a_failing_line_raises_after_the_window_was_told(self):
        fake = _Fake({"lines": [{"line": 2, "kind": "error", "text": "x = 2 m + 1", "error": {"message": "the units do not match", "column": 9}}],
                      "values": {}, "errors": 1})
        calc = Calc(lambda: fake)
        told = []
        calc._sink = lambda cell, result, inputs: told.append(cell)
        with self.assertRaises(CalcError) as e:
            calc.run("c1", "x = 2 m + 1", {})
        self.assertIn("line 2", str(e.exception))
        self.assertIn("do not match", str(e.exception))
        self.assertEqual(told, ["c1"])

    def test_run_takes_the_callers_globals_by_default(self):
        fake = _Fake(ANSWER)
        calc = Calc(lambda: fake)
        calc.run("beam", "M = 1")
        self.assertEqual(globals().pop("M"), 54000.0)


class CalcLiveTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        cls.lapin = Lapin(cls.engine.port)

    @classmethod
    def tearDownClass(cls):
        cls.lapin.close()

    def test_the_plans_beam(self):
        calc = Calc(lambda: self.lapin)
        ns: dict = {"n": 2}
        calc.run("beam", "L = 6.0 m\nq = 12 kN/m\nM = q·L²/8 * n", ns)
        self.assertAlmostEqual(ns["L"], 6.0)
        self.assertAlmostEqual(ns["q"], 12000.0)
        self.assertAlmostEqual(ns["M"], 108000.0)
        self.assertEqual(calc.values["M"]["display"], "108.0 kNm")
        # The next cell reads M with its unit.
        calc.run("next", "M2 = M / 2", ns)
        self.assertEqual(calc.values["M2"]["display"], "54.0 kNm")
        with self.assertRaises(CalcError):
            calc.run("bad", "x = L + q", ns)


class CalcKernelTests(unittest.TestCase):
    """A Run all with a calculation cell between two Python cells, in the notebook's kernel against a real engine."""

    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        cls.k = Kernel(cls.engine.port)

    @classmethod
    def tearDownClass(cls):
        cls.k.close()

    def test_a_run_all_reads_python_above_and_python_below_reads_it(self):
        cells = [
            {"id": "spans", "code": "n = 3"},
            {"id": "beam", "code": 'lapin.calc.run("beam", "L = 6.0 m\\nq = 12 kN/m\\nM = q·L²/8 * n")'},
            {"id": "use", "code": "print(round(M / 1000, 1), lapin.calc.values['M']['display'])"},
        ]
        out, done = self.k.run("", name="calc.py", echo=True, outputs={"source": "mine:calc.py", "cells": [{"id": c["id"], "mode": "replace"} for c in cells]}, cells=cells)
        self.assertTrue(done["ok"], done)
        self.assertEqual(out, "162.0 162.0 kNm\n")
        calc = [e for e in self.k.events if e.get("type") == "calc"]
        self.assertEqual(len(calc), 1)
        self.assertEqual(calc[0]["cell"], "beam")
        self.assertEqual(calc[0]["inputs"], {"n": 3.0})
        self.assertEqual(calc[0]["result"]["lines"][2]["text"], "M = q·L²/8·n = 12 kN/m · (6.0 m)² / 8 · 3 = 162.0 kNm")

    def test_a_failing_line_fails_the_cell(self):
        out, done = self.k.run('lapin.calc.run("bad", "x = 2 m + 1")', name="calc.py")
        self.assertFalse(done["ok"])
        self.assertIn("do not match", done["error"])
        self.assertEqual([e["cell"] for e in self.k.events if e.get("type") == "calc"], ["bad"])


if __name__ == "__main__":
    unittest.main()
