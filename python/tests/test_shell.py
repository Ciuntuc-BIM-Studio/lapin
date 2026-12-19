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

    def call(self, method, params=None, timeout=None):
        self.asked.append(("call", method, params))
        return {"shown": True}


class ShellTests(unittest.TestCase):
    def test_the_source_solid_is_asked_for_by_its_own_query(self):
        fake = _Fake()
        Shell("s1", lambda: fake).body()
        self.assertEqual(fake.asked[-1], ("query", "architecture.shellBody", {"id": "s1"}))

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
        # Unbuilt (no group read): nothing to explode, nothing asked.
        n = len(fake.asked)
        self.assertIsNone(body.group)
        self.assertEqual(body.explode(), [])
        self.assertEqual(fake.asked[n:], [("query", "architecture.readShell", {"id": "s1"})])
        made = Shells(lambda: fake).create("Other", rectangle=(0, 0, 10, 8))
        self.assertEqual(made.id, "s2")
        self.assertEqual(fake.asked[-1][2], {"name": "Other", "rectangle": [0, 0, 10, 8]})

    def test_styles_merge_local_overrides_over_the_projects(self):
        # Stage 5: style(name, **overrides): objects merged key by key, the rest replaced.
        from lapinbim._styles import Styles, merge

        self.assertEqual(merge({"roof": {"kind": "hipped", "pitch": 35}, "slab": 0.2}, {"roof": {"pitch": 30}}),
                         {"roof": {"kind": "hipped", "pitch": 30}, "slab": 0.2})

        class F:
            asked: list = []

            def query(self, name, args=None):
                return {"styles": [{"id": "st1", "name": "Brick house", "rules": {"roof": {"kind": "hipped", "pitch": 35}}}]}

            def execute(self, name, args=None):
                F.asked.append((name, args))
                return {"id": "st1"}

        styles = Styles(lambda: F())
        self.assertEqual(styles("brick house", roof={"pitch": 30}), {"roof": {"kind": "hipped", "pitch": 30}})
        styles.save("Brick house", {"slab": 0.25})
        self.assertEqual(F.asked[-1], ("architecture.saveLayoutStyle", {"name": "Brick house", "rules": {"slab": 0.25}, "id": "st1"}))
        with self.assertRaises(KeyError):
            styles.get("Nope")
        self.assertIs(lapinbim.style, lapinbim.styles)

    def test_a_built_in_style_is_read_and_saved_as_the_project_s_copy(self):
        # Decision 3812: Modern is listed beside the project's styles; saving it makes the project's own copy, never deletes it.
        from lapinbim._styles import Styles

        class F:
            asked: list = []

            def query(self, name, args=None):
                return {"styles": [{"id": "builtin:modern", "name": "Modern", "rules": {"roof": {"kind": "flat", "parapet": 0.6}}, "builtIn": True}]}

            def execute(self, name, args=None):
                F.asked.append((name, args))
                return {"id": "st9"}

        styles = Styles(lambda: F())
        self.assertEqual(styles("Modern", roof={"parapet": 0.9}), {"roof": {"kind": "flat", "parapet": 0.9}})
        styles.save("Modern", {"slab": 0.25})
        self.assertEqual(F.asked[-1], ("architecture.saveLayoutStyle", {"name": "Modern", "rules": {"slab": 0.25}}))
        with self.assertRaises(KeyError):
            styles.delete("Modern")

    def test_show_tells_the_window_at_once_with_the_storey_by_its_id(self):
        fake = _Fake()
        shells = Shells(lambda: fake)
        body = shells.get("Body")
        self.assertIs(body.show("knives", storey="E"), body)
        self.assertEqual(fake.asked[-1], ("call", "script.show", {"what": "shell", "id": "s1", "step": "knives", "storey": "e"}))
        body.show()
        self.assertEqual(fake.asked[-1], ("call", "script.show", {"what": "shell", "id": "s1"}))
        shells.show("Body", "rooms")
        self.assertEqual(fake.asked[-1], ("call", "script.show", {"what": "shell", "id": "s1", "step": "rooms"}))
        with self.assertRaises(ValueError):
            body.show("build")
        with self.assertRaises(KeyError):
            body.show(storey="E9")

    def test_the_module_has_lapin_shell(self):
        self.assertIsInstance(lapinbim.shell, Shells)
        self.assertTrue(callable(lapinbim.layout_from_shell))

    def test_knives_go_to_the_engine_with_their_references(self):
        # Stage 3: a knife on an axis with an offset on every storey, a free one on one storey stopping at another knife.
        fake = _Fake()
        body = Shells(lambda: fake).get("s1")
        body.knife("x", axis="B", offset=1.2)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "knife", "dir": "x", "axis": "B", "offset": 1.2, "every": True})
        body.knife("y", at=4.2, storey="E", to="k1")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "knife", "dir": "y", "at": 4.2, "to": "k1", "storeyId": "e"})
        body.move_knife("k1", 7.0)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "moveKnife", "id": "k1", "to": 7.0})
        body.move_knife("k1", 2.0, detach=True)
        self.assertTrue(fake.asked[-1][2]["op"]["detach"])
        body.set_knife("k2", from_="k1", every=True)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "setKnife", "id": "k2", "from": "k1", "every": True})
        body.inputs(hall_w=1.5)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "inputs", "inputs": {"hall_w": 1.5}})
        body.delete_knife("k2")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "deleteKnife", "id": "k2"})
        body.void("E", "A.1")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "void", "storeyId": "e", "cells": ["A.1"], "on": True})
        body.attic_limits(1.5, 2.0)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "attic", "low": 1.5, "high": 2.0})
        body.attic_counts(low=0, reduced=0.5)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "attic", "count": {"low": 0, "reduced": 0.5}})
        body.attic_counts()
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "attic", "count": None})
        body.roof_from_body()
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "roofFromBody"})
        body.knife("d", a=(0, 0), b=(12, 9), storey="P")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "knife", "dir": "d", "a": [0, 0], "b": [12, 9], "storeyId": "p"})

    def test_references_dimensions_and_the_padlock_go_to_the_engine(self):
        # Decision 3848: a knife 1.50 from another, 0.90 inside the north face; a value typed; the padlock locked and opened.
        fake = _Fake()
        body = Shells(lambda: fake).get("s1")
        body.knife("x", ref="k1", offset=1.5)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "knife", "dir": "x", "offset": 1.5, "ref": "k1", "every": True})
        body.knife("y", ref="face:N", offset=-0.9, storey="P")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "knife", "dir": "y", "offset": -0.9, "ref": "face:N", "storeyId": "p"})
        body.set_dim("k3", to="k1", value=1.6, storey="P")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "setDim", "id": "k3", "to": "k1", "value": 1.6, "storeyId": "p"})
        body.set_dim("l0s1", to="ax.B", value=7.0, storey="P")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "setDim", "side": "l0s1", "to": "ax.B", "value": 7.0, "storeyId": "p"})
        body.lock("k3", to="k1", storey="P")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "lock", "id": "k3", "to": "k1", "storeyId": "p"})
        body.unlock("k3")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "unlock", "id": "k3"})
        body.set_knife("k3", ref="k2")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "setKnife", "id": "k3", "ref": "k2"})
        body.dims("k3", "P")
        self.assertEqual(fake.asked[-1], ("query", "architecture.shellDims", {"id": "s1", "storeyId": "p", "knife": "k3"}))
        body.dims("side:l0s0", "E")
        self.assertEqual(fake.asked[-1], ("query", "architecture.shellDims", {"id": "s1", "storeyId": "e", "side": "l0s0"}))

    def test_add_storey_goes_to_the_engine_as_one_command(self):
        fake = _Fake()
        body = Shell("s1", lambda: fake)
        body.add_storey()
        self.assertEqual(fake.asked[-1], ("execute", "architecture.shellAddStorey", {"id": "s1", "carry": True}))
        body.add_storey(height=2.8, carry=False)
        self.assertEqual(fake.asked[-1], ("execute", "architecture.shellAddStorey", {"id": "s1", "carry": False, "height": 2.8}))
        body.add_storey(name="Mansarda")
        self.assertEqual(fake.asked[-1], ("execute", "architecture.shellAddStorey", {"id": "s1", "carry": True, "name": "Mansarda"}))

    def test_rooms_go_to_the_engine(self):
        # Stage 4: the programme, cells given to it, needs, an edge's role, the conflict answer.
        fake = _Fake()
        body = Shells(lambda: fake).get("s1")
        body.room("living", "Living", 28)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "room", "id": "living", "kind": "room", "function": "Living", "target": 28})
        body.assign("P", ["A.1", "B.1"], "living")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "assign", "storeyId": "p", "cells": ["A.1", "B.1"], "space": "living"})
        body.needs("kitchen ~ living")
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "needs", "needs": ["kitchen ~ living"]})
        body.edge("P", "kitchen", "living", "open")
        self.assertEqual(fake.asked[-1][2]["op"]["role"], "open")
        body.build(on_conflict="keep")
        self.assertEqual(fake.asked[-1][2], {"id": "s1", "conflict": "keep"})
        body.build(on_conflict="ask", axes={"B": "move"})
        self.assertEqual(fake.asked[-1][2], {"id": "s1", "conflict": "ask", "axes": {"B": "move"}})
        body.build(follow=False)
        self.assertEqual(fake.asked[-1][2], {"id": "s1", "conflict": "replace", "follow": False})
        # The piece forms of an edge (a line on the axes, a leaning line), a knife kept exact, and the answer to keep one exact.
        body.edge("P", role="glazed", dir="x", at=6.0, from_=0.0, to=4.5)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "edge", "storeyId": "p", "role": "glazed", "dir": "x", "at": 6.0, "from": 0.0, "to": 4.5})
        body.edge("P", role=None, p=(12, 2.25), q=(10.5, 6.75))
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "edge", "storeyId": "p", "role": None, "p": [12, 2.25], "q": [10.5, 6.75]})
        with self.assertRaises(ValueError):
            body.edge("P", role="open", dir="x", at=6.0)
        body.knife("y", at=4.537, storey="P", exact=True)
        self.assertEqual(fake.asked[-1][2]["op"], {"op": "knife", "dir": "y", "exact": True, "at": 4.537, "storeyId": "p"})
        body.build(on_conflict="ask", exact=True)
        self.assertEqual(fake.asked[-1][2], {"id": "s1", "conflict": "ask", "exact": True})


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
        group = body.build()["group"]
        self.assertEqual(self.made(), first)
        self.assertAlmostEqual(body.area(names[0]), 117.0, places=6)
        # What it built is one group, the same at every build (decision 3811); exploded, its elements are plain ones.
        self.assertEqual(r["group"], group)
        self.assertEqual(body.group, group)
        ids = body.explode()
        self.assertTrue(set(ids) <= first)
        self.assertEqual(self.made(), set())
        self.assertIsNone(body.group)

    def test_knives_cut_the_storeys_into_cells_and_the_shell_writes_its_layout(self):
        # Stage 3: a knife at a notebook value on every storey, one free knife on the ground floor only.
        self.lapin.execute("storey.create", {"name": "Top floor", "height": 3})
        body = lapinbim.shell.create("Body", rectangle=(0, 0, 12, 9))
        names = [s["name"] for s in body.storeys]
        body.knife("x", value="hall_w").inputs(hall_w=5.0)
        body.knife("y", at=4.2, storey=names[0])
        self.assertEqual(len(body.cells(names[0])), 4)
        self.assertEqual(len(body.cells(names[-1])), 2)
        self.assertEqual([k["label"] for k in body.knives(names[0])], ["hall_w", "4.20"])
        text = lapinbim.layout_from_shell("Body")
        self.assertIn("x@hall_w [", text)
        r = body.build()
        self.assertTrue(r["built"])
        # The notebook's value changed: the knife follows, and the rooms with it.
        body.inputs(hall_w=6.0)
        cells = {c["id"]: c["area"] for c in body.cells(names[-1])}
        self.assertAlmostEqual(min(cells.values()), 54.0, places=6)
        # Stage 4: the west cell is the living room on every storey; the rest is said unassigned.
        body.room("living", "Living", 50)
        given = 0.0
        for n in names:
            west = min(body.cells(n), key=lambda c: (c["seed"][0], c["seed"][1]))
            body.assign(n, west["id"], "living")
            given += west["area"]
        self.assertTrue(any(c["kind"] == "assigned" and not c["ok"] for c in body.checks))
        self.assertAlmostEqual(body.programme[0]["area"], given, places=4)
        self.assertTrue(body.build()["built"])
        # Stage 5: a [layout] cell drawn from the shell, read and built through lapin.layout.
        layout = lapinbim.layout.from_text("shell: Body\nkitchen = room Kitchen 20\nneed kitchen ~ living\n")
        r = lapinbim.layout.build(layout)
        self.assertTrue(r.get("built") or r.get("upToDate"))
        self.assertIn("kitchen", [p["id"] for p in lapinbim.shell.get("Body").programme])

    def test_a_storey_added_above_copies_the_ground_floor_and_the_stair_goes_up(self):
        # Decision 3885: a shell on the ground floor only, a hall with rooms on both sides and a stair open to it; a storey added
        # above copies them, the stair goes from the ground floor to it, and the ground floor keeps its elements.
        first = lapinbim.shell.create("Probe", rectangle=(0, 0, 12, 9))
        extra = [s["storeyId"] for s in first.storeys[1:]]
        if extra:
            self.lapin.execute("element.delete", {"ids": extra})
        body = lapinbim.shell.create("Body", rectangle=(0, 0, 12, 9))
        g = body.storeys[0]["name"]
        self.assertEqual(len(body.storeys), 1)
        body.knife("y", at=3.7, storey=g)
        body.knife("y", ref="k1", offset=1.5, storey=g)
        body.knife("x", at=8, storey=g)
        body.room("hall", "Circulation", 18).room("living", "Living", 40).room("bed", "Bedroom", 25)
        body.room("stair", kind="stair")

        def cell(storey, x, y):
            return next(c["id"] for c in body.cells(storey) if any(r[0] < x < r[2] and r[1] < y < r[3] for r in c["rects"]))

        body.assign(g, [cell(g, 4, 4.5), cell(g, 10, 4.5)], "hall").assign(g, [cell(g, 4, 1), cell(g, 10, 1)], "living")
        body.assign(g, cell(g, 4, 7), "bed").assign(g, cell(g, 10, 7), "stair")
        body.edge(g, "stair", "hall", "open")
        self.assertTrue(body.build()["built"])
        ground = self.made()
        up = body.add_storey()
        self.assertTrue(up["made"])
        names = [s["name"] for s in body.storeys]
        self.assertEqual(names, [g, up["name"]])
        spaces = {c["space"] for c in body.cells(up["name"])}
        self.assertEqual(spaces, {"hall_2", "living_2", "bed_2", "stair"})
        r = body.build()
        self.assertTrue(r["built"])
        self.assertTrue(ground <= self.made())
        stair = r["stairs"][0]
        self.assertEqual(stair["space"], "stair")
        self.assertEqual(stair["arrival"], "ahead")

    def test_a_knife_follows_its_reference_and_the_padlock_keeps_it(self):
        # Decision 3848: a knife 1.50 from the hall's line follows it; one 0.90 inside the north face follows each storey's own
        # face; a loop is refused naming it; a typed value moves exactly; the parent deleted leaves the child measured again.
        self.lapin.execute("storey.create", {"name": "Top floor", "height": 3})
        body = lapinbim.shell.create("Body", rectangle=(0, 0, 12, 9))
        names = [s["name"] for s in body.storeys]
        body.knife("x", at=2.0, id="hall").knife("x", ref="hall", offset=1.5, id="bath")
        at = {k["id"]: k for k in body.knives(names[0])}
        self.assertAlmostEqual(at["bath"]["at"], 3.5, places=6)
        self.assertEqual(at["bath"]["parent"], "hall")
        self.assertTrue(at["bath"]["locked"])
        body.move_knife("hall", 2.3)
        self.assertAlmostEqual({k["id"]: k for k in body.knives(names[0])}["bath"]["at"], 3.8, places=6)
        with self.assertRaises(Exception) as e:
            body.set_knife("hall", ref="bath")
        self.assertIn("hall → bath → hall", str(e.exception))
        body.knife("y", ref="face:N", offset=-0.9, id="north")
        north = next(s for s in body.segments(names[-1]) if s["facing"] == "N")["id"]
        body.push(names[-1], north, -1.0)
        self.assertAlmostEqual({k["id"]: k for k in body.knives(names[0])}["north"]["at"], 8.1, places=6)
        self.assertAlmostEqual({k["id"]: k for k in body.knives(names[-1])}["north"]["at"], 7.1, places=6)
        dims = body.dims("bath", names[0])
        self.assertTrue(any(d["to"] == "hall" and d["parent"] and d["locked"] for d in dims))
        body.set_dim("bath", to="hall", value=1.37, storey=names[0])
        self.assertAlmostEqual({k["id"]: k for k in body.knives(names[0])}["bath"]["at"], 3.67, places=6)
        body.unlock("bath", storey=names[0])
        self.assertEqual({k["id"]: k for k in body.knives(names[0])}["bath"]["kind"], "free")
        body.lock("bath", to="hall", storey=names[0])
        body.delete_knife("hall")
        bath = {k["id"]: k for k in body.knives(names[0])}["bath"]
        self.assertAlmostEqual(bath["at"], 3.67, places=6)
        self.assertEqual(bath["kind"], "free")
        self.assertTrue(body.build()["built"])

    def test_the_built_house_is_edited_through_the_shell_only(self):
        # Decision 3841: a wall the shell built cannot be moved by hand; moved() answers nothing moved (it stays for older projects).
        body = lapinbim.shell.create("Body", rectangle=(0, 0, 12, 9))
        name = body.storeys[0]["name"]
        body.knife("y", at=4.0, storey=name, id="k1")
        self.assertTrue(body.build()["built"])
        wall = body.storey(name)["built"]["knives"]["k1"][0]
        with self.assertRaises(lapinbim.LapinError) as refused:
            self.lapin.execute("architecture.updateWall", {"id": wall, "y1": 4.5, "y2": 4.5})
        self.assertIn("double-click", str(refused.exception))
        self.assertEqual(body.moved(), {"follows": [], "axes": [], "offModule": False})
        self.assertEqual(body.edited(), [])
        # The shell moves it: the same wall, its id kept.
        body.move_knife("k1", to=4.5)
        body.build()
        self.assertEqual(body.storey(name)["built"]["knives"]["k1"][0], wall)

    def test_show_reaches_the_window_at_once(self):
        # A window of this computer (another connection) is told; the script's own call is answered without waiting for it.
        import threading
        body = lapinbim.shell.create("Body", rectangle=(0, 0, 12, 9))
        name = body.storeys[0]["name"]
        window = lapinbim.Lapin(self.engine.port)
        self.addCleanup(window.close)
        got = threading.Event()
        shown: list = []

        def on_output(data):
            if isinstance(data, dict) and data.get("type") == "show":
                shown.append(data)
                got.set()

        window.on("script.output", on_output)
        body.show("knives", storey=name)
        self.assertTrue(got.wait(10))
        self.assertEqual(shown[0], {"type": "show", "what": "shell", "id": body.id, "step": "knives", "storey": body.storeys[0]["storeyId"]})


if __name__ == "__main__":
    unittest.main()
