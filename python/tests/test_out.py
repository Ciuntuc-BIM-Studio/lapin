"""``lapin.out`` (docs/plan-python-notebook-2.md §1.4, decision 3503): what a notebook cell writes into its result cell.
Outside the Script panel each item is printed; in the panel's kernel the items are kept per cell and result, sent to the
engine at the end of the run (``scripting.writeResults``) in the run's one undo step."""

from __future__ import annotations

import contextlib
import io
import math
import unittest

from lapinbim._out import Out, text_of

from .engine import require
from .test_kernel import Kernel


class OutTests(unittest.TestCase):
    def setUp(self):
        self.out = Out()

    def test_outside_the_panel_each_item_is_printed_and_kept(self):
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            self.out.value("A_slab", 84.2, "m²", label="Floor area")
            self.out.md("All 12 beams pass\nsecond line")
        self.assertEqual(buf.getvalue(), "Floor area (A_slab) = 84.2 m²\nAll 12 beams pass\n")
        self.assertEqual([i["kind"] for i in self.out.items()], ["value", "md"])

    def test_a_cells_items_go_to_its_default_result_until_it_says_to(self):
        self.out._begin("calc", "loads", "a" * 64)
        self.out.value("q", 12, "kN/m")
        self.out.to("other").md("text")
        self.out._begin("next", None)
        self.out.value("n", 1)
        payload = self.out._payload()
        self.assertEqual(payload[0]["id"], "calc")
        self.assertEqual(payload[0]["sha256"], "a" * 64)
        self.assertEqual([r["id"] for r in payload[0]["results"]], ["loads", "other"])
        self.assertEqual(payload[0]["results"][0]["items"], [{"kind": "value", "name": "q", "value": 12, "unit": "kN/m"}])
        # A cell with no result below it (the window not saying): one named after the cell.
        self.assertEqual(payload[1]["results"][0]["id"], "next-out")

    def test_a_cell_that_writes_nothing_is_still_in_the_payload_so_its_old_results_go(self):
        self.out._begin("quiet", "r1")
        self.assertEqual(self.out._payload(), [{"id": "quiet", "results": []}])

    def test_tables_from_lists_and_dicts(self):
        self.out._begin("c", "r")
        t = self.out.table([{"Mark": "B1", "L": 6.0}, {"Mark": "B2", "L": 4.5, "Note": None}], total=True)
        self.assertEqual(t["columns"], ["Mark", "L", "Note"])
        self.assertEqual(t["rows"], [["B1", 6.0, None], ["B2", 4.5, None]])
        self.assertTrue(t["total"])
        t2 = self.out.table([(1, 2), (3, object)], columns=["a", "b"])
        self.assertEqual(t2["rows"][1][0], 3)
        self.assertIsInstance(t2["rows"][1][1], str)

    def test_charts_one_or_several_series_line_or_bar(self):
        self.out._begin("c", "r")
        c = self.out.chart(x=[1, 2, 3], y=[10, 20.5, 15], kind="bar", title="M")
        self.assertEqual((c["chartKind"], c["y"]), ("bar", [[10, 20.5, 15]]))
        c2 = self.out.chart(x=["a", "b"], y=[[1, 2], [3, 4]], series=["one", "two"])
        self.assertEqual(c2["y"], [[1, 2], [3, 4]])
        self.assertEqual(c2["series"], ["one", "two"])
        with self.assertRaises(ValueError):
            self.out.chart(x=[1, 2], y=[1], kind="line")
        with self.assertRaises(ValueError):
            self.out.chart(x=[1], y=[1], kind="pie")

    def test_values_are_finite_numbers_and_ids_are_checked(self):
        self.out._begin("c", "r")
        with self.assertRaises(ValueError):
            self.out.value("x", math.inf)
        with self.assertRaises(TypeError):
            self.out.value("x", "12")
        with self.assertRaises(ValueError):
            self.out.to("no spaces")

    def test_a_view_is_asked_by_name_or_id_the_engine_draws_it(self):
        self.out._begin("c", "r")
        v = self.out.view("Plan Ground floor", scale=100)
        self.assertEqual(v, {"kind": "view", "view": "Plan Ground floor", "scale": 100})

    def test_text_of_each_kind(self):
        self.assertEqual(text_of({"kind": "value", "name": "M", "value": 54.0, "unit": "kNm"}), "M = 54 kNm")
        self.assertEqual(text_of({"kind": "table", "rows": [[1, 2]], "columns": ["a", "b"]}), "Table: 1 rows × 2 columns")


class KernelOutTests(unittest.TestCase):
    """The kernel with no engine: lapin.out in a cell keeps its items for the run, sends nothing, and the run ends well."""

    @classmethod
    def setUpClass(cls):
        cls.k = Kernel()

    @classmethod
    def tearDownClass(cls):
        cls.k.close()

    def test_a_cell_writing_results_runs_without_an_engine(self):
        outputs = {"source": "mine:t.py", "cells": [{"id": "a", "mode": "replace"}]}
        out, done = self.k.run("lapin.out.value('x', 1, 'm')\nprint(len(lapin.out.items()))", outputs=outputs, result="ra")
        self.assertTrue(done["ok"], done)
        self.assertEqual(out, "1\n")
        self.assertFalse([e for e in self.k.events if e.get("type") == "results"])

    def test_a_cell_ending_with_what_it_writes_does_not_echo_it(self):
        outputs = {"source": "mine:t.py", "cells": [{"id": "a", "mode": "replace"}]}
        out, done = self.k.run("x = 2\nlapin.out.view('Ground floor', scale=100)", outputs=outputs, result="ra", echo=True)
        self.assertTrue(done["ok"], done)
        self.assertEqual(out, "")
        out, done = self.k.run("x * 3", echo=True)
        self.assertEqual(out, "6\n")


class KernelOutEngineTests(unittest.TestCase):
    """Against a real engine: the results go into the run's one undo step, Undo brings back the previous ones."""

    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        from lapinbim import Lapin

        cls.lapin = Lapin(cls.engine.port)
        cls.k = Kernel(cls.engine.port)

    @classmethod
    def tearDownClass(cls):
        cls.k.close()
        cls.lapin.close()

    def setUp(self):
        self.lapin.call("project.new")

    def results(self):
        return self.lapin.query("scripting.results", {"source": "mine:calc.py", "items": True})

    def test_a_cells_results_are_kept_in_its_step_and_undo_brings_back_the_ones_before(self):
        outputs = {"source": "mine:calc.py", "cells": [{"id": "calc", "mode": "replace"}]}
        _, done = self.k.run("lapin.out.value('q', 12, 'kN/m')\nlapin.out.table([[1, 2]], columns=['a', 'b'])", name="calc", outputs=outputs, result="loads")
        self.assertTrue(done["ok"], done)
        self.assertEqual([e for e in self.k.events if e.get("type") == "results"][0]["results"], ["loads"])
        first = self.results()
        self.assertEqual(len(first), 1)
        self.assertEqual(first[0]["id"], "loads")
        self.assertEqual(first[0]["cell"], "calc")
        self.assertEqual([i["kind"] for i in first[0]["items"]], ["value", "table"])
        self.assertTrue(first[0]["sessionOnly"])
        self.assertFalse(first[0]["stale"])

        _, done = self.k.run("lapin.out.value('q', 15, 'kN/m')", name="calc", outputs=outputs, result="loads")
        self.assertTrue(done["ok"], done)
        again = self.results()
        self.assertEqual([i["value"] for i in again[0]["items"]], [15])
        self.lapin.undo()
        self.assertEqual([i.get("value") for i in self.results()[0]["items"]], [12, None])


if __name__ == "__main__":
    unittest.main()
