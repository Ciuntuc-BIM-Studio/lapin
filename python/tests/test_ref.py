"""Stage 3 of docs/plan-python-notebook-2.md (decision 3504): ``lapin.ref``. References to elements read as the
selection's elements, a gone one failing with its name and count; named edges and faces read from ``elements.part`` with
their geometry, the wrong kind refused; points with a storey; and, against a real engine, a wall's axis and exterior face,
a raw face marked fragile, a deleted wall's reference failing."""

from __future__ import annotations

import unittest

from lapinbim import Lapin, LapinError
from lapinbim._model import Element
from lapinbim._ref import EdgeRef, ElementsRef, FaceRef, PointRef, Refs

from .engine import require


class _Catalogue:
    plurals = {"walls": "IfcWall", "slabs": "IfcSlab", "storeys": "IfcBuildingStorey"}


class _Fake:
    """A connection of the tests' own: a few entities and the parts the engine would give."""

    def __init__(self):
        self.asked: list[tuple[str, dict]] = []
        nodes = [
            {"id": "W1", "type": "IfcWall", "name": "North 1"},
            {"id": "W2", "type": "IfcWall", "name": "North 2"},
            {"id": "S1", "type": "IfcSlab", "name": "Floor"},
            {"id": "L0", "type": "IfcBuildingStorey", "name": "Ground floor", "props": {"elevation": 0.0}},
            {"id": "L1", "type": "IfcBuildingStorey", "name": "First floor", "props": {"elevation": 3.0}},
        ]
        self.elements = {n["id"]: Element(self, n) for n in nodes}
        self.parts = {
            ("W1", "axis"): {"name": "axis", "label": "Axis", "kind": "edge", "points": [[0, 0, 0], [6, 0, 0]], "closed": False,
                             "length": 6.0, "fragile": False, "normal": [0, 0, 1]},
            ("W1", "exterior"): {"name": "exterior", "label": "Exterior face", "kind": "face", "points": [[0, -0.15, 0], [6, -0.15, 0], [6, -0.15, 3], [0, -0.15, 3]],
                                 "normal": [0, -1, 0], "area": 18.0, "fragile": False, "plane": {"origin": [0, -0.15, 0], "normal": [0, -1, 0]}},
            ("W1", "face:2"): {"name": "face:2", "label": "Face 2", "kind": "face", "points": [[0, 0, 3], [6, 0, 3], [6, 0.3, 3]], "normal": [0, 0, 1],
                               "area": 0.9, "fragile": True},
        }

    def _elements(self):
        return self.elements

    def catalogue(self):
        return _Catalogue()

    def query(self, name, args=None):
        self.asked.append((name, dict(args or {})))
        if name == "elements.part":
            p = self.parts.get((args["id"], args["part"]))
            if p is None:
                raise LapinError(f"IfcWall {args['id']} has no part '{args['part']}'; it has axis, exterior.")
            return dict(p)
        if name == "elements.parts":
            return {"id": args["id"], "parts": [p for (i, _), p in self.parts.items() if i == args["id"]], "faces": 6, "edges": 12}
        raise AssertionError(name)

    @property
    def model(self):
        from lapinbim._model import Model

        return Model(self)


class RefTests(unittest.TestCase):
    def setUp(self):
        self.fake = _Fake()
        self.ref = Refs(lambda: self.fake)

    def test_elements_are_the_models_elements_in_order(self):
        north_walls = self.ref.elements("W2", "W1")
        self.assertIsInstance(north_walls, ElementsRef)
        self.assertEqual([e.id for e in north_walls], ["W2", "W1"])
        self.assertEqual(north_walls.ids, ["W2", "W1"])
        self.assertEqual(north_walls.name, "north_walls")
        self.assertEqual(north_walls[0].name, "North 2")
        both = self.ref.elements(["W1", self.fake.elements["S1"]])
        self.assertEqual(both.ids, ["W1", "S1"])

    def test_a_gone_element_fails_naming_the_reference_and_how_many(self):
        with self.assertRaises(LapinError) as e:
            north_walls = self.ref.elements("W1", "GONE")  # noqa: F841
        self.assertIn("north_walls: 1 of 2 walls no longer exists: GONE", str(e.exception))
        with self.assertRaises(LapinError) as e:
            self.ref.elements("X", "Y", "W1")
        self.assertIn("2 of 3 walls no longer exist: X, Y", str(e.exception))
        with self.assertRaises(LapinError) as e:
            ridge = self.ref.edge("GONE", "ridge")  # noqa: F841
        self.assertIn("ridge: 1 of 1 element no longer exists: GONE", str(e.exception))

    def test_an_edge_and_a_face_carry_their_geometry(self):
        axis = self.ref.edge("W1", "axis")
        self.assertIsInstance(axis, EdgeRef)
        self.assertEqual((axis.start, axis.end), ((0.0, 0.0, 0.0), (6.0, 0.0, 0.0)))
        self.assertEqual(axis.length, 6.0)
        self.assertEqual(axis.element.id, "W1")
        self.assertEqual(axis.ifc_class, "IfcWall")
        self.assertFalse(axis.fragile)
        self.assertEqual(self.fake.asked[-1], ("elements.part", {"id": "W1", "part": "axis"}))

        ext = self.ref.face(self.fake.elements["W1"], "exterior")
        self.assertIsInstance(ext, FaceRef)
        self.assertEqual(ext.normal, (0.0, -1.0, 0.0))
        self.assertEqual(ext.area, 18.0)
        self.assertEqual(ext.plane, ((0.0, -0.15, 0.0), (0.0, -1.0, 0.0)))
        self.assertAlmostEqual(ext.centre[2], 1.5)
        self.assertTrue(self.ref.face("W1", "face:2").fragile)

    def test_the_wrong_kind_is_refused_saying_which_to_use(self):
        with self.assertRaises(LapinError) as e:
            self.ref.face("W1", "axis")
        self.assertIn("is a edge", str(e.exception))
        self.assertIn("lapin.ref.edge", str(e.exception))
        with self.assertRaises(LapinError):
            self.ref.edge("W1", "nothing")

    def test_a_point_with_a_storey_has_its_world_height(self):
        p_entry = self.ref.point(12.4, 3.05, 0.5, storey="First floor")
        self.assertIsInstance(p_entry, PointRef)
        self.assertEqual(tuple(p_entry), (12.4, 3.05, 0.5))
        self.assertEqual(p_entry.world, (12.4, 3.05, 3.5))
        self.assertEqual(p_entry.storey.id, "L1")
        self.assertEqual(p_entry.name, "p_entry")
        self.assertEqual(self.ref.point(1, 2, storey="L0").storey.name, "Ground floor")
        self.assertEqual(self.ref.point(1, 2).world, (1.0, 2.0, 0.0))
        with self.assertRaises(LapinError) as e:
            self.ref.point(0, 0, storey="Roof")
        self.assertIn("no storey 'Roof'", str(e.exception))
        with self.assertRaises(LapinError):
            self.ref.point(float("nan"), 0)

    def test_parts_lists_an_elements_parts(self):
        self.assertEqual([p["name"] for p in self.ref.parts("W1")], ["axis", "exterior", "face:2"])


class RefEngineTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        cls.lapin = Lapin(cls.engine.port)
        cls.ref = Refs(lambda: cls.lapin)

    @classmethod
    def tearDownClass(cls):
        cls.lapin.close()

    def test_a_walls_parts_from_the_engine(self):
        self.lapin.call("project.new")
        storey = self.lapin.model.storeys[0].id
        w = self.lapin.execute("architecture.addWall", {"storeyId": storey, "x1": 0, "y1": 0, "x2": 6, "y2": 0, "height": 3})["id"]
        walls = self.ref.elements(w)
        self.assertEqual(walls[0].type, "IfcWall")
        axis = self.ref.edge(w, "axis")
        self.assertEqual((round(axis.start[0], 6), round(axis.end[0], 6)), (0.0, 6.0))
        ext = self.ref.face(w, "exterior")
        self.assertAlmostEqual(ext.normal[1], -1.0)
        self.assertAlmostEqual(ext.area, 18.0, places=4)
        self.assertTrue(self.ref.face(w, "face:0").fragile)
        self.assertIn("axis", [p["name"] for p in self.ref.parts(w)])
        self.lapin.execute("element.delete", {"ids": [w]})
        with self.assertRaises(LapinError) as e:
            gone = self.ref.elements(w)  # noqa: F841
        self.assertIn("gone: 1 of 1 element no longer exists", str(e.exception))
