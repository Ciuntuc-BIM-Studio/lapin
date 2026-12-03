"""Rooms and their neighbours (decision 1030): ``lapin.room_adjacency`` from the engine's exact faces, no topologicpy; and
a body set again with its program's values (``set_body(..., attrs=…)``)."""

from __future__ import annotations

import unittest

from lapinbim import Lapin, global_id
from lapinbim import _adjacency as A

from .engine import require


def box(x0, y0, z0, x1, y1, z1, holes=None) -> dict:
    """A box as element.bodies gives a part: 8 points, 6 faces facing out; ``holes``: {face index: [[points]]} (an opening)."""
    v = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], [x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]]
    rings = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    faces = []
    for i, r in enumerate(rings):
        f = {"outer": list(r)}
        for ring in (holes or {}).get(i, []):
            start = len(v)
            v.extend(ring)
            f.setdefault("holes", []).append(list(range(start, start + len(ring))))
        faces.append(f)
    return {"vertices": v, "faces": faces}


class Model(list):
    def of(self, *classes):
        return [e for e in self if e.type in classes]


class E:
    def __init__(self, id, type):
        self.id, self.type = id, type


class FakeLapin:
    def __init__(self, elements):
        self.elements = {e["id"]: e for e in elements}
        self.model = Model(E(e["id"], e["ifcClass"]) for e in elements)

    def query(self, name, args):
        assert name == "element.bodies"
        return {"elements": [self.elements[i] for i in args["ids"] if i in self.elements]}


def el(id, cls, *parts):
    return {"id": id, "ifcClass": cls, "name": id, "parts": list(parts)}


class GeometryTests(unittest.TestCase):
    def test_an_l_outline_is_cut_into_triangles_of_its_area(self):
        l_shape = [(0, 0), (4, 0), (4, 1), (1, 1), (1, 3), (0, 3)]
        tris = A._triangles(l_shape)
        self.assertAlmostEqual(sum(A._area2(t) for t in tris), 6.0)
        self.assertTrue(all(A._area2(t) > 0 for t in tris))

    def test_two_squares_clip_to_their_overlap(self):
        piece = A._clip([(0, 0), (2, 0), (2, 2), (0, 2)], [(1, 1), (3, 1), (3, 3), (1, 3)])
        self.assertAlmostEqual(A._area2(piece), 1.0)

    def test_a_point_in_a_wall_and_one_in_its_door_opening(self):
        # A wall 4 m long, 0.25 thick, 3 high, with a door 1 x 2.1 m through it (holes in both sides, the reveals left out:
        # the ray test needs the sides only for points in the opening's middle).
        door_front = [[1.5, 0, 0.0], [1.5, 0, 2.1], [2.5, 0, 2.1], [2.5, 0, 0.0]]
        door_back = [[p[0], 0.25, p[2]] for p in reversed(door_front)]
        wall = A._faces(el("W", "IfcWall", box(0, 0, 0, 4, 0.25, 3, {2: [door_front], 4: [door_back]})))[0]
        self.assertTrue(A._inside((0.5, 0.125, 1.0), wall))
        self.assertFalse(A._inside((2.0, 0.125, 1.0), wall))  # in the opening
        self.assertFalse(A._inside((0.5, 1.0, 1.0), wall))


class StandInTests(unittest.TestCase):
    def setUp(self):
        # Two rooms 4 x 4 x 3 with a 0.25 m wall between them, a third room touching the second (a divider, no wall),
        # a room upstairs over the first, a slab between (its top at +3.00, the room below reaching it).
        self.lapin = FakeLapin([
            el("R1", "IfcSpace", box(0, 0, 0, 4, 4, 3)),
            el("W", "IfcWall", box(4, 0, 0, 4.25, 4, 3)),
            el("R2", "IfcSpace", box(4.25, 0, 0, 8.25, 4, 3)),
            el("R3", "IfcSpace", box(8.25, 0, 0, 12, 4, 3)),
            el("S", "IfcSlab", box(0, 0, 2.8, 4, 4, 3)),
            el("U1", "IfcSpace", box(0, 0, 3, 4, 4, 6)),
            el("Far", "IfcSpace", box(20, 0, 0, 24, 4, 3)),
        ])

    def test_neighbours_through_a_wall_a_slab_and_touching(self):
        adj = A.room_adjacency(self.lapin)
        by = {k: {n["room"]: n for n in v} for k, v in adj.items()}
        self.assertEqual(by["R1"]["R2"]["through"], ["W"])
        self.assertEqual(by["R1"]["R2"]["direction"], "horizontal")
        self.assertAlmostEqual(by["R1"]["R2"]["area"], 12.0)
        self.assertEqual(by["R2"]["R3"]["through"], [])  # touching
        self.assertEqual(by["R1"]["U1"]["through"], ["S"])
        self.assertEqual(by["R1"]["U1"]["direction"], "up")
        self.assertEqual(by["U1"]["R1"]["direction"], "down")
        self.assertNotIn("R3", by["R1"])
        self.assertEqual(adj["Far"], [])

    def test_only_the_rooms_asked_for_and_what_through_names(self):
        adj = A.room_adjacency(self.lapin, ["R1", "R2"], through=["IfcSlab"])
        self.assertEqual(set(adj), {"R1", "R2"})
        self.assertEqual(adj["R1"][0]["through"], [])  # the wall is not looked for
        self.assertEqual(A.room_adjacency(self.lapin, ["R1", "R2"], max_gap=0.1)["R1"], [])  # the wall is thicker


class LiveTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = require()
        cls.lapin = Lapin(cls.engine.port)

    @classmethod
    def tearDownClass(cls):
        cls.lapin.close()

    def test_rooms_of_a_real_model_through_walls_with_a_door_a_divider_and_a_floor(self):
        l = self.lapin
        l.call("project.new")
        g, f1 = l.model.storey("Ground floor").id, l.model.storey("First floor").id
        walls = [l.architecture.add_wall(storey_id=g, x1=x1, y1=y1, x2=x2, y2=y2).id
                 for (x1, y1, x2, y2) in [(0, 0, 12, 0), (12, 0, 12, 5), (12, 5, 0, 5), (0, 5, 0, 0), (4, 0, 4, 5)]]
        l.architecture.add_door(wall_id=walls[4], along=2.5)
        l.architecture.add_room_divider(storey_id=g, points=[[8, 0], [8, 5]])
        for (x1, y1, x2, y2) in [(0, 0, 4, 0), (4, 0, 4, 5), (4, 5, 0, 5), (0, 5, 0, 0)]:
            l.architecture.add_wall(storey_id=f1, x1=x1, y1=y1, x2=x2, y2=y2)
        slab = l.architecture.add_slab(storey_id=f1, points=[[0, 0], [12, 0], [12, 5], [0, 5]]).id
        r = {n: l.architecture.add_room(storey_id=s, x=x, y=2.5, name=n).id for n, s, x in [("G1", g, 2), ("G2", g, 6), ("G3", g, 10), ("F1", f1, 2)]}
        adj = l.room_adjacency()
        by = {k: {n["room"]: n for n in v} for k, v in adj.items()}
        self.assertEqual(by[r["G1"]][r["G2"]]["through"], [walls[4]], "through the wall, its door notwithstanding")
        self.assertEqual(by[r["G2"]][r["G3"]]["through"], [], "the divider: touching")
        self.assertEqual(by[r["G1"]][r["F1"]]["through"], [slab])
        self.assertEqual(by[r["G1"]][r["F1"]]["direction"], "up")
        self.assertNotIn(r["G3"], by[r["G1"]])
        self.assertEqual(set(l.room_adjacency(g)), {r["G1"], r["G2"], r["G3"]}, "a storey's id: its rooms")

    def test_a_body_set_again_takes_its_values_too(self):
        l = self.lapin
        l.call("project.new")
        gid = global_id("attrs-again", "lapinbim-tests")
        unit = box(0, 0, 0, 1, 1, 1)
        b = {"faces": [{"outer": [unit["vertices"][i] for i in f["outer"]]} for f in unit["faces"]]}
        l.create_body("IfcMember", b, global_id=gid, attrs={"zone": 1})
        l.set_body(gid, b)
        self.assertEqual(l.model[gid].attrs["externalAttrs"], {"zone": 1}, "not given: kept")
        l.set_body(gid, b, attrs={"zone": 2, "made_by": "topologicpy"})
        self.assertEqual(l.model[gid].attrs["externalAttrs"], {"zone": 2, "made_by": "topologicpy"})
        self.assertEqual(l.state().undo_label, "Set body")
        l.undo()
        self.assertEqual(l.model[gid].attrs["externalAttrs"], {"zone": 1}, "one undo step, body and values together")
        l.set_body(gid, b, attrs=None)
        self.assertNotIn("externalAttrs", l.model[gid].attrs)


if __name__ == "__main__":
    unittest.main()
