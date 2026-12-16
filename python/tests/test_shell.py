"""Shells in Python (docs/plan-shell-volume.md, stages 1 and 2): ``lapin.shell`` with a fake connection, and against a real
engine a shell made, read per storey, set back on the upper storey and built twice with the same GlobalIds."""

from __future__ import annotations

import unittest
from unittest import mock

import lapinbim
from lapinbim._shell import Shell, Shells

from .engine import require

READ = {
    "id": "s1", "name": "Body", "ok": True, "problems": [], "upToDate": False,
    "params": [{"key": "W", "value": 12.0}, {"key": "Top", "value": 6.0}],
    "storeys": [
        {"storeyId": "p", "name": "P", "area": 108.0, "own": False, "problems": [],
         "rings": [{"points": [[0, 0], [12, 0], [12, 9], [0, 9]], "hole": False, "area": 108.0}],
         "segments": [{"id": "l0s0", "facing": "S", "length": 12.0}, {"id": "l0s1", "facing": "E", "length": 9.0}],
         "built": {"walls": {"l0s0": ["w1"]}}},
        {"storeyId": "e", "name": "E", "area": 84.0, "own": True, "problems": ["On E: …"],
         "rings": [{"points": [[0, 2], [12, 2], [12, 9], [0, 9]], "hole": False, "area": 84.0}],
         "segments": [{"id": "l0s0", "facing": "S", "length": 12.0}]},
    ],
}


class _Fake:
    def __init__(self):
        self.asked: list[tuple[str, str, dict]] = []

    def query(self, name, args=None):
        self.asked.append(("query", name, args))
        if name == "architecture.shells":
            return {"shells": [{"id": "s1", "name": "Body"}]}
        return READ

    def execute(self, name, args=None):
        self.asked.append(("execute", name, args))
        return {"id": "s2"} if name == "architecture.createShell" else {"built": True}


class ShellTests(unittest.TestCase):
    def test_a_shell_is_found_by_name_and_reads_its_footprints_per_storey(self):
        fake = _Fake()
        shells = Shells(lambda: fake)
        body = shells.get("Body")
        self.assertIsInstance(body, Shell)
        self.assertEqual(body.name, "Body")
        self.assertEqual([s["name"] for s in body.storeys], ["P", "E"])
        self.assertEqual(body.footprint("P"), [[(0, 0), (12, 0), (12, 9), (0, 9)]])
        self.assertEqual(list(body.footprints), ["P", "E"])
        self.assertEqual(body.area("E"), 84.0)
        self.assertEqual(body.params["Top"], 6.0)
        self.assertEqual(body.walls("P"), {"l0s0": ["w1"]})
        self.assertEqual(body.problems, ["On E: …"])
        with self.assertRaises(KeyError):
            shells.get("Nope")

    def test_edits_go_to_the_engine_as_one_command_each(self):
        fake = _Fake()
        body = Shells(lambda: fake).get("s1")
        body.push("E", "S", -2.0, above=True)
        name, args = fake.asked[-1][1], fake.asked[-1][2]
        self.assertEqual(name, "architecture.editShell")
        self.assertEqual(args["op"], {"op": "push", "storeyId": "e", "segment": "l0s0", "by": -2.0, "above": True})
        body.reset("E")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "reset", "storeyId": "e"})
        body.set(W=14)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "values", "values": {"W": 14}})
        body.outline("P", [(0, 0), (10, 0), (10, 8), (0, 8)])
        self.assertEqual(fake.asked[-1][2]["op"]["loops"], [[[0, 0], [10, 0], [10, 8], [0, 8]]])
        self.assertEqual(body.build(), {"built": True})
        self.assertEqual(fake.asked[-1][1], "architecture.applyShell")
        made = Shells(lambda: fake).create("Other", rectangle=(0, 0, 10, 8))
        self.assertEqual(made.id, "s2")
        self.assertEqual(fake.asked[-1][2], {"name": "Other", "rectangle": [0, 0, 10, 8]})

    def test_the_module_has_lapin_shell(self):
        self.assertIsInstance(lapinbim.shell, Shells)


class LiveShellTests(unittest.TestCase):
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

    def made(self) -> set[str]:
        return {e.id for e in self.lapin.model.all() if isinstance(e.attrs.get("spaceLayout"), dict)}

    def test_a_shell_read_set_back_and_built_twice_keeps_its_ids(self):
        # A storey of 3 m on top of the new project's.
        self.lapin.execute("storey.create", {"name": "Top floor", "height": 3})
        body = lapinbim.shell.create("Body", rectangle=(0, 0, 12, 9))
        self.assertEqual(lapinbim.shell.get("Body").id, body.id)
        names = [s["name"] for s in body.storeys]
        self.assertGreaterEqual(len(names), 2)
        self.assertAlmostEqual(body.area(names[0]), 108.0, places=6)
        body.push(names[-1], "S", -2.0)
        self.assertAlmostEqual(body.area(names[-1]), 84.0, places=6)
        self.assertAlmostEqual(body.storey(names[-1])["terraces"][0]["area"], 24.0, places=6)
        r = body.build()
        self.assertTrue(r["built"])
        first = self.made()
        self.assertTrue(first)
        self.assertEqual(len(body.walls(names[0])), 4)
        # Built again after a parameter changed: the same elements, the same ids.
        body.set(W=13)
        body.build()
        self.assertEqual(self.made(), first)
        self.assertAlmostEqual(body.area(names[0]), 117.0, places=6)


if __name__ == "__main__":
    unittest.main()
