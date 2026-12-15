"""Stage 8 of docs/plan-python-notebook-2.md (decision 3507): ``lapinbim.easy``. Units as plain numbers; the creators' arguments
placed as the full commands read them (a fake connection); queries and the storey lookups; the kernel's namespace; and, against
a real engine, a wall made by ``wall((0, 0), (5, 0), h=3)`` and found by ``walls()``."""

from __future__ import annotations

import unittest
from unittest import mock

import lapinbim
from lapinbim import easy
from lapinbim._client import Deferred
from lapinbim._model import Element

from .engine import require
from .test_kernel import Kernel


class _Fake:
    """A connection of the tests' own: a few entities, and the commands it was asked to run."""

    def __init__(self, window_storey: str | None = None):
        self.ran: list[tuple[str, dict]] = []
        self.window_storey = window_storey
        nodes = [
            {"id": "L-1", "type": "IfcBuildingStorey", "name": "Foundations", "props": {"elevation": -1.5}},
            {"id": "L0", "type": "IfcBuildingStorey", "name": "Ground floor", "props": {"elevation": 0.0}},
            {"id": "L1", "type": "IfcBuildingStorey", "name": "First floor", "props": {"elevation": 3.0}},
            {"id": "W1", "type": "IfcWall", "name": "North", "storeyId": "L0", "props": {"height": 3.0}},
            {"id": "W2", "type": "IfcWall", "name": "South", "storeyId": "L1", "props": {"height": 2.5}},
            {"id": "S1", "type": "IfcSlab", "name": "Floor", "storeyId": "L0"},
            {"id": "WT1", "type": "IfcWallType", "name": "Brick 250"},
            {"id": "ST1", "type": "IfcSlabType", "name": "Floor 200"},
        ]
        self.elements = {n["id"]: Element(self, n) for n in nodes}
        self.selected_ids: list[str] = []
        from lapinbim._model import Model

        self.model = Model(self)
        self._n = 0

    def _elements(self):
        return self.elements

    def call(self, method, params=None, timeout=None):
        if method == "script.selection":
            return {"ids": self.selected_ids, "storey": self.window_storey}
        raise AssertionError(method)

    def selection(self):
        return [self.elements[i] for i in self.selected_ids]

    def execute(self, command, args=None):
        self.ran.append((command, dict(args or {})))
        self._n += 1
        new = f"N{self._n}"
        if command == "architecture.addWall":
            self.elements[new] = Element(self, {"id": new, "type": "IfcWall", "name": "wall", "storeyId": args.get("storeyId")})
        if command == "architecture.createSlabType":
            self.elements[new] = Element(self, {"id": new, "type": "IfcSlabType", "name": args["name"]})
        return {"id": new}


def fake(window_storey: str | None = None):
    f = _Fake(window_storey)
    return f, mock.patch.object(easy, "_client", lambda: f)


class UnitTests(unittest.TestCase):
    def test_units_are_plain_numbers_in_si(self):
        self.assertAlmostEqual(30 * easy.cm, 0.3)
        self.assertEqual(easy.m, 1.0)
        self.assertIsInstance(12 * easy.kN / easy.m, float)
        self.assertAlmostEqual(12 * easy.kN / easy.m, 12000.0)
        self.assertAlmostEqual(180 * easy.deg, 3.141592653589793)
        self.assertAlmostEqual(2.5 * easy.MPa, 2.5e6)
        self.assertAlmostEqual(3 * easy.t, 3000.0)
        self.assertAlmostEqual(500 * easy.mm, 0.5)
        self.assertAlmostEqual(2 * easy.km, 2000.0)
        self.assertAlmostEqual(4 * easy.cm2 / easy.m2, 4e-4)

    def test_every_unit_listed_is_defined_and_exported(self):
        for name in easy.UNITS:
            self.assertIsInstance(getattr(easy, name), float, name)
            self.assertIn(name, easy.__all__)


class CreatorTests(unittest.TestCase):
    def test_a_wall_takes_its_usual_arguments_by_position_on_the_current_storey(self):
        f, p = fake()
        with p:
            made = easy.wall((0, 0), (5, 0), h=3)
        self.assertEqual(f.ran, [("architecture.addWall", {"x1": 0.0, "y1": 0.0, "x2": 5.0, "y2": 0.0, "height": 3.0, "storeyId": "L0"})])
        self.assertEqual(made.type, "IfcWall")

    def test_positional_height_and_keywords_from_the_command(self):
        f, p = fake()
        with p:
            easy.wall((0, 0), (0, 4), 2.8, base=0.1, flip=True, storey="First floor")
        cmd, args = f.ran[0]
        self.assertEqual((args["height"], args["baseOffset"], args["flip"], args["storeyId"]), (2.8, 0.1, True, "L1"))

    def test_the_window_s_storey_is_the_current_one_and_a_name_or_an_elevation_picks_another(self):
        f, p = fake(window_storey="L1")
        with p:
            easy.wall((0, 0), (1, 0))
            easy.wall((0, 0), (1, 0), storey="Ground floor")
            easy.wall((0, 0), (1, 0), storey=3.0)
            easy.wall((0, 0), (1, 0), storey=f.elements["L-1"])
        self.assertEqual([a["storeyId"] for _, a in f.ran], ["L1", "L0", "L1", "L-1"])

    def test_without_the_window_the_ground_floor_not_the_foundations(self):
        f, p = fake()
        with p:
            self.assertEqual(easy.storey().id, "L0")
            easy.use_storey("First floor")
            try:
                self.assertEqual(easy.storey().id, "L1")
            finally:
                easy.use_storey(None)
            self.assertEqual(easy.storey().id, "L0")

    def test_an_unknown_storey_says_which_exist(self):
        f, p = fake()
        with p, self.assertRaises(KeyError) as e:
            easy.storey("Ground flor")
        self.assertIn("Ground floor", str(e.exception))

    def test_a_type_by_name_or_element_else_the_default(self):
        f, p = fake()
        with p:
            easy.wall((0, 0), (1, 0), type="Brick 250")
            easy.wall((0, 0), (1, 0), type=f.elements["WT1"])
            easy.wall((0, 0), (1, 0))
        self.assertEqual([a.get("typeId") for _, a in f.ran], ["WT1", "WT1", None])
        with p, self.assertRaises(KeyError):
            easy.wall((0, 0), (1, 0), type="Nope")

    def test_a_slab_of_a_thickness_finds_or_makes_its_type(self):
        f, p = fake()
        with p:
            easy.slab([(0, 0), (5, 0), (5, 4), (0, 4)], t=0.2)
            easy.slab([(0, 0), (5, 0), (5, 4)], t=0.3)
        self.assertEqual(f.ran[0][1]["typeId"], "ST1")
        self.assertEqual(f.ran[1][0], "architecture.createSlabType")
        self.assertEqual(f.ran[1][1]["layers"][0]["thickness"], 0.3)
        self.assertEqual(f.ran[2][0], "architecture.addSlab")
        self.assertEqual(f.ran[2][1]["points"], [[0.0, 0.0], [5.0, 0.0], [5.0, 4.0]])
        with p, self.assertRaises(ValueError):
            easy.slab([(0, 0), (1, 0)], t=0.2)

    def test_a_column_a_beam_a_door_and_a_window(self):
        f, p = fake()
        with p:
            easy.column((2, 3), h=2.8, rotation=0.5)
            easy.beam((0, 0), (5, 0), top=-0.1)
            easy.door(f.elements["W1"], at=1.2, width=0.9)
            easy.window("W1", at=3.5, sill=0.9, width=1.2, height=1.2)
        self.assertEqual(f.ran[0], ("structure.addColumn", {"x": 2.0, "y": 3.0, "rotation": 0.5, "storeyId": "L0"}))
        self.assertEqual(f.ran[1], ("element.update", {"id": "N1", "attrs": {"height": 2.8}}))
        self.assertEqual(f.ran[2][1], {"x1": 0.0, "y1": 0.0, "x2": 5.0, "y2": 0.0, "topOffset": -0.1, "storeyId": "L0"})
        self.assertEqual(f.ran[3], ("architecture.addDoor", {"wallId": "W1", "along": 1.2, "width": 0.9}))
        self.assertEqual(f.ran[4], ("architecture.addWindow", {"wallId": "W1", "along": 3.5, "sill": 0.9, "width": 1.2, "height": 1.2}))

    def test_a_room_with_its_name(self):
        f, p = fake()
        with p:
            easy.room([(0, 0), (4, 0), (4, 3), (0, 3)], name="Kitchen", number="1.01")
        self.assertEqual(f.ran[0][0], "architecture.addRoom")
        self.assertEqual((f.ran[0][1]["name"], f.ran[0][1]["number"]), ("Kitchen", "1.01"))

    def test_wrong_calls_say_what_is_wrong(self):
        f, p = fake()
        with p:
            with self.assertRaisesRegex(TypeError, "Did you mean height"):
                easy.wall((0, 0), (1, 0), heigth=3)
            with self.assertRaisesRegex(TypeError, "needs end"):
                easy.wall((0, 0))
            with self.assertRaisesRegex(TypeError, "at most"):
                easy.column((0, 0), 3, 4)
            with self.assertRaisesRegex(TypeError, "has no storey"):
                easy.door("W1", storey="Ground floor")
            with self.assertRaisesRegex(TypeError, "is a point"):
                easy.wall(5, (1, 0))
        self.assertEqual(f.ran, [])

    def test_a_batch_gives_a_deferred(self):
        f, p = fake()
        f.execute = lambda c, a=None: Deferred(c)
        with p:
            self.assertIsInstance(easy.wall((0, 0), (1, 0)), Deferred)

    def test_the_signature_shows_the_arguments(self):
        import inspect

        sig = inspect.signature(easy.wall)
        self.assertEqual(list(sig.parameters)[:3], ["start", "end", "h"])
        self.assertIn("storey", sig.parameters)
        self.assertIn("base", sig.parameters)

    def test_the_table_is_what_the_catalogue_makes(self):
        import json
        import subprocess
        from pathlib import Path

        root = Path(__file__).resolve().parents[2]
        r = subprocess.run(["node", str(root / "scripts/python-easy.mjs"), "--check"], capture_output=True, text=True)
        if r.returncode and "ENOENT" in r.stderr:
            self.skipTest("node is not available")
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertEqual({s["name"] for s in json.loads(json.dumps(easy.SPECS))}, {"wall", "slab", "column", "beam", "door", "window", "room"})


class QueryTests(unittest.TestCase):
    def test_walls_by_storey_and_where(self):
        f, p = fake()
        with p:
            self.assertEqual([w.id for w in easy.walls()], ["W1", "W2"])
            self.assertEqual([w.id for w in easy.walls(storey="First floor")], ["W2"])
            self.assertEqual([w.id for w in easy.walls(storey=0)], ["W1"])
            self.assertEqual([w.id for w in easy.walls(where=lambda w: w.height > 2.8)], ["W1"])
            self.assertEqual([w.id for w in easy.walls(where={"name": "South"})], ["W2"])
            self.assertEqual(easy.slabs()[0].id, "S1")
            self.assertEqual(easy.columns(), [])

    def test_elements_by_class_name_or_query(self):
        f, p = fake()
        with p:
            self.assertEqual({e.id for e in easy.elements("IfcWall")}, {"W1", "W2"})
            self.assertEqual({e.id for e in easy.elements(easy.walls, storey="Ground floor")}, {"W1"})
            self.assertEqual({e.id for e in easy.elements(["IfcWall", "IfcSlab"], storey="Ground floor")}, {"W1", "S1"})
            self.assertEqual({e.id for e in easy.elements("wall")}, {"W1", "W2"})
            self.assertGreater(len(easy.elements()), 5)
            self.assertEqual(len(easy.storeys()), 3)
            self.assertEqual(easy.storeys()[0].id, "L-1")

    def test_selected_all_or_of_a_kind(self):
        f, p = fake()
        f.selected_ids = ["W1", "S1", "W2"]
        with p:
            self.assertEqual([e.id for e in easy.selected()], ["W1", "S1", "W2"])
            self.assertEqual([e.id for e in easy.selected(easy.walls)], ["W1", "W2"])
            self.assertEqual([e.id for e in easy.selected("IfcSlab")], ["S1"])
            self.assertEqual([e.id for e in easy.selected(easy.walls, easy.slabs)], ["W1", "S1", "W2"])


class ImportTests(unittest.TestCase):
    def test_plain_import_does_not_bring_the_short_names(self):
        self.assertNotIn("wall", lapinbim.__dict__)
        self.assertNotIn("walls", lapinbim.__dict__)
        self.assertNotIn("cm", lapinbim.__dict__)
        self.assertIs(lapinbim.easy, easy)

    def test_star_import_brings_creators_queries_and_units(self):
        ns: dict = {}
        exec("from lapinbim.easy import *", ns)
        for n in ("wall", "slab", "walls", "selected", "storey", "cm", "kN", "MPa"):
            self.assertIn(n, ns)
        self.assertNotIn("current_storey", ns)


class KernelNamespaceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.k = Kernel()

    @classmethod
    def tearDownClass(cls):
        cls.k.close()

    def test_the_notebook_has_the_short_names_ready(self):
        out, done = self.k.run("print(30*cm, 12*kN/m, wall.__name__, callable(walls), storey.__name__)")
        self.assertTrue(done["ok"], done)
        self.assertEqual(out, "0.3 12000.0 wall True storey\n")

    def test_they_are_not_listed_among_the_users_variables(self):
        self.k.run("mine = 5\ncm = 7", console=True)
        self.k.send({"op": "inspect", "id": 99})
        names = {v["name"]: v for v in self.k.next("inspect")["vars"]}
        self.assertIn("mine", names)
        self.assertIn("cm", names)  # rebound by the user: theirs now
        self.assertNotIn("wall", names)
        self.assertNotIn("kN", names)


class LiveEasyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        cls.lapin = lapinbim.Lapin(cls.engine.port)

    @classmethod
    def tearDownClass(cls):
        cls.lapin.close()

    def setUp(self):
        self.lapin.call("project.new")
        self.patch = mock.patch.object(easy, "_client", lambda: self.lapin)
        self.patch.start()
        self.addCleanup(self.patch.stop)

    def test_a_wall_made_short_is_found_by_walls(self):
        made = easy.wall((0, 0), (5, 0), h=3)
        self.assertEqual(made.type, "IfcWall")
        found = easy.walls()
        self.assertEqual([w.id for w in found], [made.id])
        self.assertAlmostEqual(float(found[0].height), 3.0)
        self.assertEqual(found[0].storey, easy.storey().id)
        self.assertEqual(easy.walls(storey=easy.storey()), found)

    def test_slab_column_beam_door_window_room(self):
        slab = easy.slab([(0, 0), (5, 0), (5, 4), (0, 4)], t=20 * easy.cm)
        self.assertEqual(slab.type, "IfcSlab")
        self.assertEqual(easy.slabs()[0].id, slab.id)
        again = easy.slab([(6, 0), (8, 0), (8, 2)], t=0.2)
        self.assertEqual(again.type, "IfcSlab")
        self.assertEqual(len([t for t in self.lapin.model.of("IfcSlabType") if t.name == "Floor 200"]), 1)
        col = easy.column((1, 1), h=2.8)
        self.assertEqual(col.type, "IfcColumn")
        self.assertEqual([c.id for c in easy.columns()], [col.id])
        beam = easy.beam((0, 0), (5, 0))
        self.assertEqual([b.id for b in easy.beams()], [beam.id])
        w = easy.wall((0, 0), (5, 0), h=3)
        d = easy.door(w, at=1.2)
        win = easy.window(w, at=3.5, sill=0.9, width=1.2, height=1.2)
        self.assertEqual([x.id for x in easy.doors()], [d.id])
        self.assertEqual([x.id for x in easy.windows()], [win.id])
        r = easy.room([(0, 0), (4, 0), (4, 3), (0, 3)], name="Kitchen")
        self.assertEqual([x.id for x in easy.rooms()], [r.id])
        self.assertEqual(r.name, "Kitchen")

    def test_a_storey_by_name_and_a_batch(self):
        top = self.lapin.storey.create(name="Roof level", elevation=3.0) if hasattr(self.lapin.storey, "create") else None
        with self.lapin.batch("Four walls"):
            for a, b in [((0, 0), (5, 0)), ((5, 0), (5, 4)), ((5, 4), (0, 4)), ((0, 4), (0, 0))]:
                easy.wall(a, b, h=3)
        self.assertEqual(len(easy.walls()), 4)
        if top is not None:
            easy.wall((0, 0), (5, 0), storey="Roof level")
            self.assertEqual(len(easy.walls(storey="Roof level")), 1)

    def test_selected_follows_the_window(self):
        w = easy.wall((0, 0), (5, 0))
        s = easy.slab([(0, 0), (5, 0), (5, 4)])
        self.lapin.call("script.selected", {"ids": [w.id, s.id], "storey": s.storey})
        self.assertEqual({e.id for e in easy.selected()}, {w.id, s.id})
        self.assertEqual([e.id for e in easy.selected(easy.walls)], [w.id])
        self.assertEqual(easy.storey().id, s.storey)
        self.lapin.call("script.selected", {"ids": []})


if __name__ == "__main__":
    unittest.main()
