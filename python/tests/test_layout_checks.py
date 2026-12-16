"""A space layout's requirements checked (docs/plan-space-layout.md §1.7, stage 4): ``lapin.layout.checks`` with a fake
connection, and against a real engine: each need line met or not, the walls given, and the net areas it counts against
what the build makes."""

from __future__ import annotations

import unittest
from unittest import mock

import lapinbim
from lapinbim._layout import Layout, LayoutError, Layouts

from .engine import require

TEXT = """x: A=0, B=+4.20, C=+3.60
y: 1=0, 2=+3.60, 3=+4.20
living  = room Living 28 "Living room"
kitchen = room Kitchen 12
need kitchen ~ living: open
need hall facade S
P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
"""

CHECKS = [
    {"need": "kitchen ~ living: open", "kind": "adjacent", "ok": False, "why": "but structural, not open", "spaces": ["kitchen", "living"], "storeys": ["P"], "line": 5, "level": "need"},
    {"need": "hall facade S", "kind": "facade", "ok": True, "why": "hall has 2.40 m on S", "spaces": ["hall"], "storeys": ["P"], "line": 6, "level": "need"},
]


class _Fake:
    def __init__(self):
        self.asked: list[tuple[str, dict]] = []

    def query(self, name, args=None):
        self.asked.append((name, args))
        return {"ok": True, "errors": [], "warnings": [], "storeys": [], "checks": CHECKS}


class ChecksTests(unittest.TestCase):
    def test_checks_come_from_the_read_or_from_a_query_with_walls_and_north(self):
        fake = _Fake()
        layouts = Layouts(lambda: fake)
        lay = Layout(TEXT, {}, "house", lambda: fake)
        self.assertEqual(layouts.checks(lay), CHECKS)
        self.assertEqual(lay.checks, CHECKS)
        self.assertEqual(len(fake.asked), 1)  # read once
        self.assertEqual([c["need"] for c in layouts.checks(TEXT, failing=True)], ["kitchen ~ living: open"])
        layouts.checks(lay, walls={"partition": 0.2}, north=12)
        self.assertEqual(fake.asked[-1], ("architecture.readLayout", {"text": TEXT, "inputs": {}, "walls": {"partition": 0.2}, "north": 12.0}))

    def test_a_layout_that_does_not_read_raises(self):
        class Bad(_Fake):
            def query(self, name, args=None):
                return {"ok": False, "errors": [{"line": 1, "col": 1, "message": "Not a requirement"}], "storeys": [], "checks": []}

        with self.assertRaises(LayoutError):
            Layouts(lambda: Bad()).checks("need a near b")


class LiveChecksTests(unittest.TestCase):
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

    def test_needs_are_checked_by_the_engine(self):
        checks = lapinbim.layout.checks(TEXT)
        by = {c["need"]: c for c in checks}
        self.assertFalse(by["kitchen ~ living: open"]["ok"])
        self.assertIn("structural, not open", by["kitchen ~ living: open"]["why"])
        self.assertFalse(by["hall facade S"]["ok"])
        self.assertTrue(lapinbim.layout.checks(TEXT + "P edge kitchen|living: open\n", failing=False)[0]["ok"])
        # True north given: north toward -x, the hall's east side faces south.
        turned = {c["need"]: c for c in lapinbim.layout.checks(TEXT, north=90)}
        self.assertTrue(turned["hall facade S"]["ok"])
        self.assertEqual({c["level"] for c in checks}, {"need", "target"})

    def test_net_areas_match_what_the_build_makes(self):
        walls = {"shell": 0.38, "structural": 0.25, "partition": 0.10}
        lay = lapinbim.layout.from_text(TEXT, namespace={})
        targets = {c["spaces"][0]: c for c in lapinbim.layout.checks(lay, walls=walls) if c["level"] == "target"}
        built = lapinbim.layout.build(lay, {"types": walls})
        for a in built["areas"]:
            if a.get("target"):
                net = float(targets[a["space"]]["why"].split(" m²")[0])
                self.assertAlmostEqual(net, float(a["net"]), delta=0.05, msg=a)


if __name__ == "__main__":
    unittest.main()
