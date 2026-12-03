"""topologicpy and Lapin (docs/python.md, *Using topologicpy*): lapinbim's helpers with a stand-in for topologicpy (no
dependency), the kernel's word for a missing module, and, when a Python with topologicpy is on this computer (a conda
environment, or ``LAPINBIM_TOPOLOGIC_PYTHON``), a round trip through a real engine run by that Python."""

from __future__ import annotations

import glob
import os
import subprocess
import sys
import textwrap
import unittest
from contextlib import contextmanager
from pathlib import Path
from types import ModuleType
from unittest import mock

from lapinbim import _topologic as T
import lapinbim.kernel as kernel

from .engine import ROOT, require


# ---------------------------------------------------------------- a stand-in for topologicpy


class Top:
    """A topology of the stand-in: its kind, faces, cells, members and dictionary."""

    def __init__(self, kind, faces=(), cells=(), members=(), d=None):
        self.kind, self.faces, self.cells, self.members, self.d = kind, list(faces), list(cells), list(members), d or {}


class FFace(Top):
    def __init__(self, outer, holes=()):
        super().__init__("Face")
        self.outer, self.holes = [list(map(float, p)) for p in outer], [[list(map(float, p)) for p in h] for h in holes]
        self.faces = [self]


def box_faces(a=1.0, b=1.0, c=1.0, x=0.0):
    p = [(x, 0, 0), (x + a, 0, 0), (x + a, b, 0), (x, b, 0), (x, 0, c), (x + a, 0, c), (x + a, b, c), (x, b, c)]
    rings = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return [FFace([p[i] for i in r]) for r in rings]


def fake_topologicpy() -> dict[str, ModuleType]:
    made: list[Top] = []

    class Topology:
        TypeAsString = staticmethod(lambda t: t.kind)
        Faces = staticmethod(lambda t: t.faces)
        Cells = staticmethod(lambda t: t.cells)
        Dictionary = staticmethod(lambda t: t.d)

        @staticmethod
        def SetDictionary(t, d):
            t.d = dict(d)
            return t

        InternalVertex = staticmethod(lambda c, tolerance=0: Top("Vertex", d={}))

        @staticmethod
        def TransferDictionariesBySelectors(cc, selectors, tranCells=False, tolerance=0):
            for c, s in zip(cc.cells, selectors):
                c.d = dict(s.d)
            return cc

        @staticmethod
        def AdjacentTopologies(c, cc, topologyType="cell"):
            i = cc.cells.index(c)
            return [x for j, x in enumerate(cc.cells) if abs(j - i) == 1]

    class Dictionary:
        PythonDictionary = staticmethod(lambda d: dict(d))
        ByKeysValues = staticmethod(lambda k, v: dict(zip(k, v)))

    class Face:
        ExternalBoundary = staticmethod(lambda f: ("wire", f.outer))
        InternalBoundaries = staticmethod(lambda f: [("wire", h) for h in f.holes])

        @staticmethod
        def Triangulate(f):
            o = f.outer
            return [FFace([o[0], o[i], o[i + 1]]) for i in range(1, len(o) - 1)]

        @staticmethod
        def ByWires(outer, holes, tolerance=0):
            return FFace(outer[1], [h[1] for h in holes])

    class Wire:
        Vertices = staticmethod(lambda w: w[1])

        @staticmethod
        def ByVertices(vs, close=True, tolerance=0):
            return ("wire", vs)

    class Vertex:
        Coordinates = staticmethod(lambda v: list(v))
        ByCoordinates = staticmethod(lambda x, y, z: (x, y, z))

    class Cell:
        @staticmethod
        def ByFaces(faces, tolerance=0):
            t = Top("Cell", faces=faces)
            made.append(t)
            return t

        ByShell = staticmethod(lambda s, tolerance=0: Top("Cell", faces=s.faces))

    class Shell:
        ByFaces = staticmethod(lambda faces, tolerance=0: Top("Shell", faces=faces))

    class CellComplex:
        ByCells = staticmethod(lambda cells, tolerance=0: Top("CellComplex", cells=list(cells), faces=[f for c in cells for f in c.faces]))
        ExternalBoundary = staticmethod(lambda cc: Top("Shell", faces=cc.faces))

    class Cluster:
        FreeTopologies = staticmethod(lambda c: c.members)
        ByTopologies = staticmethod(lambda tops: Top("Cluster", members=list(tops)))

    root = ModuleType("topologicpy")
    mods = {"topologicpy": root}
    for name, cls in (("Topology", Topology), ("Dictionary", Dictionary), ("Face", Face), ("Wire", Wire), ("Vertex", Vertex),
                      ("Cell", Cell), ("Shell", Shell), ("CellComplex", CellComplex), ("Cluster", Cluster)):
        m = ModuleType(f"topologicpy.{name}")
        setattr(m, name, cls)
        mods[f"topologicpy.{name}"] = m
    return mods


@contextmanager
def topologicpy(present: bool = True):
    """The stand-in imported as topologicpy (or topologicpy missing), the real one, if any, put back after."""
    saved = {k: v for k, v in sys.modules.items() if k == "topologicpy" or k.startswith("topologicpy.")}
    for k in saved:
        del sys.modules[k]
    try:
        with mock.patch.dict(sys.modules, fake_topologicpy() if present else {"topologicpy": None}):
            yield
    finally:
        sys.modules.update(saved)


class FakeModel(dict):
    pass


class FakeLapin:
    """What from_topologic and to_topologic ask of a connection, recorded."""

    def __init__(self, bodies=None):
        self.calls: list[tuple] = []
        self.model = FakeModel()
        self._bodies = bodies or {"elements": []}

    def create_body(self, ifc_class, body, **kw):
        gid = kw.get("global_id") or f"id{len(self.calls)}"
        self.calls.append(("create", ifc_class, body, kw))
        self.model[gid] = mock.Mock(name=kw.get("name"))
        self.model[gid].name = kw.get("name")
        return {"id": gid}

    def set_body(self, gid, body, **kw):
        self.calls.append(("set", gid, body, kw))
        return {"id": gid}

    def execute(self, command, args):
        self.calls.append(("execute", command, args))

    def query(self, name, args):
        self.calls.append(("query", name, args))
        return self._bodies


def volume(faces):
    return sum(sum(c * n for c, n in zip(f["outer"][0], T._area(f))) for f in faces) / 3


# ---------------------------------------------------------------- without topologicpy


class WithoutTopologicTests(unittest.TestCase):
    def test_missing_topologicpy_names_this_python_and_how_to_install_it(self):
        with topologicpy(present=False):
            with self.assertRaises(ModuleNotFoundError) as e:
                T.from_topologic(FakeLapin(), object())
        self.assertEqual(e.exception.name, "topologicpy")
        text = str(e.exception)
        self.assertIn(sys.executable, text)
        self.assertIn("Preferences → Python", text)
        self.assertIn("conda-forge", text)

    def test_lapinbim_itself_imports_no_topologicpy(self):
        code = "import sys, lapinbim, lapinbim.kernel; print('topologicpy' in sys.modules)"
        r = subprocess.run([sys.executable, "-I", "-c", f"import sys; sys.path.insert(0, {str(ROOT / 'python')!r}); {code}"],
                           capture_output=True, text=True, check=True)
        self.assertEqual(r.stdout.strip(), "False")

    def test_the_kernel_says_which_module_is_missing_and_where(self):
        m = kernel._missing("topologicpy.Topology")
        self.assertEqual(m["module"], "topologicpy")
        self.assertEqual(m["python"], sys.executable)
        self.assertIn("pythonocc-core", m["hint"])
        self.assertIsNone(kernel._missing("no_such_module_here")["hint"])

    def test_a_run_importing_a_missing_module_ends_with_missing(self):
        was, kernel._out = kernel._out, open(os.devnull, "w")
        try:
            r = kernel._run({"id": 1, "code": "import no_such_module_for_lapin_tests\n", "name": "t.py"}, {"__name__": "__main__"}, False)
        finally:
            kernel._out.close()
            kernel._out = was
        self.assertFalse(r["ok"])
        self.assertEqual(r["missing"]["module"], "no_such_module_for_lapin_tests")
        self.assertEqual(r["missing"]["python"], sys.executable)


class StandInTests(unittest.TestCase):
    def test_a_cell_is_one_element_its_dictionary_its_attrs_and_name(self):
        cell = Top("Cell", faces=box_faces(2, 3, 4), d={"name": "Prism", "zone": 3})
        l = FakeLapin()
        with topologicpy():
            r = T.from_topologic(l, cell, "IfcSlab", storey="Ground floor", attrs={"zone": 4})
        (_, cls, body, kw), = l.calls
        self.assertEqual(cls, "IfcSlab")
        self.assertEqual(len(body["faces"]), 6)
        self.assertAlmostEqual(volume(body["faces"]), 24.0)
        self.assertEqual(kw["name"], "Prism")
        self.assertEqual(kw["attrs"], {"name": "Prism", "zone": 4})
        self.assertEqual(kw["owner"], "script:topologic")
        self.assertEqual(r["id"], "id0")

    def test_holes_are_kept_and_faces_turned_outwards(self):
        faces = box_faces()
        faces[1] = FFace(faces[1].outer[::-1])  # the top turned inwards
        hole = FFace([(0, 0, 0), (4, 0, 0), (4, 4, 0), (0, 4, 0)], [[(1, 1, 0), (1, 2, 0), (2, 2, 0), (2, 1, 0)]])
        with topologicpy():
            body = T.body_of(T._tp(), Top("Cell", faces=faces))
            plate = T.body_of(T._tp(), hole)
        self.assertAlmostEqual(volume(body["faces"]), 1.0)
        self.assertEqual(len(plate["faces"][0]["holes"]), 1)

    def test_a_face_that_is_not_planar_goes_as_triangles(self):
        bent = FFace([(0, 0, 0), (1, 0, 0), (1, 1, 0.2), (0, 1, 0)])
        with topologicpy():
            body = T.body_of(T._tp(), bent)
        self.assertEqual(len(body["faces"]), 2)
        self.assertTrue(all(len(f["outer"]) == 3 for f in body["faces"]))

    def test_a_cellcomplex_is_one_element_with_a_part_per_cell(self):
        cc = Top("CellComplex", cells=[Top("Cell", faces=box_faces(), d={"name": "Kitchen"}), Top("Cell", faces=box_faces(x=1))])
        with topologicpy():
            body = T.body_of(T._tp(), cc)
        self.assertEqual([p["name"] for p in body["parts"]], ["Kitchen", "Cell 2"])

    def test_a_cluster_is_an_element_per_member_with_stable_ids_or_one_with_parts(self):
        cl = Top("Cluster", members=[Top("Cell", faces=box_faces(), d={"name": "A"}), Top("Cell", faces=box_faces(x=2))])
        with topologicpy():
            l = FakeLapin()
            rs = T.from_topologic(l, cl, global_id="my-script", name="Block")
            self.assertEqual(len(rs), 2)
            names = [c[3]["name"] for c in l.calls]
            ids = [c[3]["global_id"] for c in l.calls]
            self.assertEqual(names, ["A", "Block 2"])
            from lapinbim import global_id
            self.assertEqual(ids, [global_id("0", "my-script"), global_id("1", "my-script")])
            one = FakeLapin()
            T.from_topologic(one, cl, as_parts=True, name="Both")
            (_, _, body, kw), = one.calls
            self.assertEqual([p["name"] for p in body["parts"]], ["A", "Part 2"])
            with self.assertRaises(ValueError):
                T.from_topologic(FakeLapin(), Top("Cell", faces=box_faces()), name=["a", "b"])

    def test_run_again_with_its_global_id_sets_the_same_elements_body(self):
        cell = Top("Cell", faces=box_faces())
        with topologicpy():
            l = FakeLapin()
            T.from_topologic(l, cell, global_id="0Lapin$Topologic0000001", name="Box")
            r = T.from_topologic(l, Top("Cell", faces=box_faces(2)), global_id="0Lapin$Topologic0000001", name="Bigger box")
        kinds = [c[0] for c in l.calls]
        self.assertEqual(kinds, ["create", "set", "execute"])
        self.assertEqual(l.calls[1][3]["attrs"], None)  # its dictionary (empty here) set again with the body (decision 1030)
        with topologicpy():
            T.from_topologic(l, Top("Cell", faces=box_faces(3), d={"zone": 5}), global_id="0Lapin$Topologic0000001", attrs={"by": "me"})
        self.assertEqual(l.calls[-1][3]["attrs"], {"zone": 5, "by": "me"})
        self.assertEqual(l.calls[2], ("execute", "element.rename", {"id": "0Lapin$Topologic0000001", "name": "Bigger box"}))
        self.assertTrue(r["updated"])

    def test_to_topologic_makes_cells_named_by_the_elements_and_a_cellcomplex(self):
        verts = [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]]
        faces = [{"outer": list(r)} for r in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]]
        part = {"name": "Body", "vertices": verts, "faces": faces}
        bodies = {"elements": [{"id": "R1", "ifcClass": "IfcSpace", "name": "Kitchen", "storey": "S", "parts": [part]},
                               {"id": "W1", "ifcClass": "IfcWall", "name": "Wall", "storey": "S", "parts": [part, part]},
                               {"id": "R2", "ifcClass": "IfcSpace", "name": "Hall", "storey": "S", "parts": [part]}]}
        with topologicpy():
            l = FakeLapin(bodies)
            cells = T.to_topologic(l, ["R1", "W1", "R2"], layers="core")
            self.assertEqual(l.calls[0], ("query", "element.bodies", {"ids": ["R1", "W1", "R2"], "layers": "core"}))
            self.assertEqual([c.kind for c in cells], ["Cell", "Cell", "Cell"])
            self.assertEqual(cells[0].d, {"IFC_global_id": "R1", "IFC_name": "Kitchen", "IFC_type": "IfcSpace", "lapin_storey": "S"})
            self.assertEqual(len(cells[1].faces), 12)  # the wall's two parts: one cell of their outside
            cc = T.to_topologic(l, ["R1", "W1", "R2"], kind="cellcomplex")
            self.assertEqual(cc.kind, "CellComplex")
            self.assertEqual(T.adjacency(T._tp(), cc), {"R1": ["W1"], "W1": ["R1", "R2"], "R2": ["W1"]})
            with self.assertRaises(ValueError):
                T.to_topologic(l, ["R1"], kind="graph")


# ---------------------------------------------------------------- with the real topologicpy, against an engine


def topologic_python() -> str | None:
    """A Python with topologicpy: LAPINBIM_TOPOLOGIC_PYTHON, else the conda and mamba environments under the home folder."""
    if os.environ.get("LAPINBIM_TOPOLOGIC_PYTHON"):
        return os.environ["LAPINBIM_TOPOLOGIC_PYTHON"]
    home = Path.home()
    exe = "python.exe" if os.name == "nt" else "bin/python"
    for root in ("miniconda3", "anaconda3", "miniforge3", "mambaforge", "micromamba", ".local/share/mamba"):
        for env in sorted(glob.glob(str(home / root / "envs" / "*"))):
            py = Path(env) / exe
            if py.exists() and glob.glob(str(Path(env) / "lib" / "python3*" / "site-packages" / "topologicpy")) + glob.glob(str(Path(env) / "Lib" / "site-packages" / "topologicpy")):
                return str(py)
    return None


ROUND_TRIP = textwrap.dedent('''
    import sys
    sys.path.insert(0, sys.argv[2])
    import lapinbim as lapin
    from topologicpy.Cell import Cell
    from topologicpy.Vertex import Vertex
    from topologicpy.Topology import Topology
    from topologicpy.Dictionary import Dictionary

    lapin.connect(int(sys.argv[1]))
    lapin.call("project.new")
    storey = lapin.model.storeys[0].id
    # A prism made by topologicpy (centred on its origin), pushed into Lapin, then made again bigger: the same element.
    p = Cell.Prism(origin=Vertex.ByCoordinates(5, 5, 1.5), width=2, length=3, height=3)
    p = Topology.SetDictionary(p, Dictionary.ByKeysValues(["name", "zone"], ["Prism", 7]))
    gid = lapin.global_id("prism", "lapinbim-tests")
    r = lapin.from_topologic(p, "IfcBuildingElementProxy", storey=storey, global_id=gid)
    e = lapin.model[gid]
    assert r.closed, r
    assert abs(e.quantity("NetVolume") - 18.0) < 1e-6, e.quantity("NetVolume")
    assert e.name == "Prism" and e.attrs["externalAttrs"]["zone"] == 7, (e.name, e.attrs)
    q = Cell.Prism(origin=Vertex.ByCoordinates(5, 5, 1.5), width=2, length=4, height=3)
    q = Topology.SetDictionary(q, Dictionary.ByKeysValues(["zone"], [8]))
    r2 = lapin.from_topologic(q, global_id=gid, name="Prism")
    assert r2.updated and len([x for x in lapin.model.of("IfcBuildingElementProxy")]) == 1
    assert abs(lapin.model[gid].quantity("NetVolume") - 24.0) < 1e-6
    assert lapin.model[gid].attrs["externalAttrs"] == {"zone": 8}, lapin.model[gid].attrs  # its values set again too

    # Rooms between walls: two rooms 4 x 4 m with a wall between them, as Cells, then a CellComplex and its adjacency.
    with lapin.batch("Walls"):
        for (x1, y1, x2, y2) in [(0, 0, 8, 0), (8, 0, 8, 4), (8, 4, 0, 4), (0, 4, 0, 0)]:
            lapin.architecture.add_wall(storey_id=storey, x1=x1, y1=y1, x2=x2, y2=y2, height=2.8)
    middle = [lapin.architecture.add_wall(storey_id=storey, x1=4, y1=0, x2=4, y2=4, height=2.8).id]
    a = lapin.architecture.add_room(storey_id=storey, x=2, y=2)
    b = lapin.architecture.add_room(storey_id=storey, x=6, y=2)
    cells = lapin.to_topologic([a.id, b.id])
    assert [Topology.TypeAsString(c) for c in cells] == ["Cell", "Cell"], cells
    names = [Dictionary.PythonDictionary(Topology.Dictionary(c))["IFC_type"] for c in cells]
    assert names == ["IfcSpace", "IfcSpace"], names
    cc = lapin.to_topologic([a.id, b.id, *middle], kind="cellcomplex")
    adj = lapin.topologic_adjacency(cc)
    assert adj[a.id] == middle and adj[b.id] == middle, adj
    print("OK", Cell.Volume(cells[0]))
''')


class RealTopologicTests(unittest.TestCase):
    def test_a_round_trip_with_topologicpy_through_an_engine(self):
        py = topologic_python()
        if py is None:
            self.skipTest("no Python with topologicpy here (a conda environment, or LAPINBIM_TOPOLOGIC_PYTHON)")
        engine = require()
        r = subprocess.run([py, "-I", "-c", ROUND_TRIP, str(engine.port), str(ROOT / "python")], capture_output=True, text=True, timeout=300)
        self.assertEqual(r.returncode, 0, r.stdout[-2000:] + r.stderr[-3000:])
        self.assertIn("OK", r.stdout)

    def test_the_example_finds_each_rooms_neighbours_and_pushes_its_l_once(self):
        py = topologic_python()
        if py is None:
            self.skipTest("no Python with topologicpy here (a conda environment, or LAPINBIM_TOPOLOGIC_PYTHON)")
        from lapinbim import Lapin

        engine = require()
        with Lapin(engine.port) as l:
            l.call("project.new")
            s = l.model.storey().id
            for (x1, y1, x2, y2) in [(0, 0, 12, 0), (12, 0, 12, 5), (12, 5, 0, 5), (0, 5, 0, 0), (4, 0, 4, 5), (8, 0, 8, 5)]:
                l.architecture.add_wall(storey_id=s, x1=x1, y1=y1, x2=x2, y2=y2, height=2.8)
            for i, x in enumerate([2, 6, 10]):
                l.architecture.add_room(storey_id=s, x=x, y=2.5, name=f"Room {i + 1}")
            run = ("import sys, runpy; sys.path.insert(0, sys.argv[1]); sys.argv = sys.argv[2:]; "
                   "runpy.run_path(sys.argv[0], run_name='__main__')")
            for _ in range(2):
                r = subprocess.run([py, "-I", "-c", run, str(ROOT / "python"), str(ROOT / "python/examples/topologic_bridge.py"), "--port", str(engine.port)],
                                   capture_output=True, text=True, timeout=300)
                self.assertEqual(r.returncode, 0, r.stdout[-2000:] + r.stderr[-3000:])
            lines = {x.split(":")[0].strip(): x for x in r.stdout.splitlines() if x.startswith("  Room")}
            self.assertIn("Room 2 (through", lines["Room 1"])
            self.assertNotIn("Room 3", lines["Room 1"])  # along the same long walls, not across one
            self.assertIn("Room 1", lines["Room 2"])
            self.assertIn("Room 3", lines["Room 2"])
            self.assertIn("Updated the topologicpy L", r.stdout)
            self.assertIn("In topologicpy: a CellComplex of 9 cells", r.stdout)
            made = l.model.of("IfcBuildingElementProxy")
            self.assertEqual(len(made), 1)
            self.assertAlmostEqual(made[0].quantity("NetVolume"), 10.0, places=6)


if __name__ == "__main__":
    unittest.main()
