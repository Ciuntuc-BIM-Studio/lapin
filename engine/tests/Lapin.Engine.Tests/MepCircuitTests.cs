using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Circuits as records of their own (forum topic 451, post 7; docs/plan-mep-circuits.md, decisions 3696–3700): a run carries several
/// circuits; a circuit's data are its own, its system holds several; its length is its runs', its load its devices', its voltage drop
/// along its own runs (IEC 60364-5-52 Annex G, u = 2 ρ₁ L / S I at cos φ 1); a derived circuit and an older project's become records
/// with the same numbers and GlobalIds.
/// </summary>
public sealed class MepCircuitTests
{
    static JsonObject On(string node) => new() { ["nodeId"] = node };

    static (MepFixture F, string System, string Board) Board()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        return (f, s, f.Node(s, "panel", 0, 0));
    }

    static string Direct(MepFixture f, string s, (double, double) a, (double, double) b, string from, string to) =>
        f.Draw(s, MepFixture.Pts(a, b), On(from), On(to), new JsonObject { ["direct"] = true });

    static string Load(MepFixture f, string s, string role, double x, double y, double watts) =>
        f.Node(s, role, x, y, new JsonObject { ["elevation"] = role == "light" ? 1.3 : 1.32, ["duty"] = watts });

    static double Len(MepFixture f, string run) => MepRunSchedule.Length(f.Model, f.Model.Get(run)!, Runs.SettingOf(f.Model, f.Model.Get(run)!));

    static CircuitResult C(MepFixture f, string id) => ElectricalCalc.Network(f.Model).Circuits[id];

    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    /// <summary>
    /// A board, a junction box 10 m away, a light 5 m past it and an outlet 6 m to the other side: one conduit from the board to the box
    /// carries the kitchen's lights (C1) and the oven's line (C2), each then on its own run.
    /// </summary>
    static (MepFixture F, string S, string Board, string Box, string Light, string Oven, string Trunk, string ToLight, string ToOven, string C1, string C2) Kitchen()
    {
        var (f, s, board) = Board();
        var box = f.Node(s, Frames.Role, 10, 0, new JsonObject { ["elevation"] = 1.365 });
        var light = Load(f, s, "light", 10, 5, 100);
        var oven = Load(f, s, "outlet", 10, -6, 2300);
        var trunk = Direct(f, s, (0, 0), (10, 0), board, box);
        var toLight = Direct(f, s, (10, 0), (10, 5), box, light);
        var toOven = Direct(f, s, (10, 0), (10, -6), box, oven);
        var c1 = f.Id("mep.createCircuit", new JsonObject { ["systemId"] = s, ["name"] = "Kitchen lights", ["ids"] = Ids(trunk, toLight, light) });
        var c2 = f.Id("mep.createCircuit", new JsonObject { ["systemId"] = s, ["name"] = "Oven", ["ids"] = Ids(trunk, toOven, oven) });
        foreach (var c in new[] { c1, c2 }) f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = c, ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        return (f, s, board, box, light, oven, trunk, toLight, toOven, c1, c2);
    }

    [Fact]
    public void A_run_carries_several_circuits_each_summed_and_dropped_along_its_own_runs()
    {
        var k = Kitchen();
        var (f, board) = (k.F, k.Board);
        // The trunk lists both circuits; nothing on the board is derived any more (each of its runs carries a record).
        Assert.Equal([k.C1, k.C2], Circuits.Listed(f.Model.Get(k.Trunk)!));
        var b = ElectricalCalc.Of(f.Model, f.Model.Get(k.S)!).Boards.Single();
        Assert.Equal(new[] { k.C1, k.C2 }.Order(), b.Circuits.Select(c => c.Id).Order());
        Assert.All(b.Circuits, c => Assert.True(c.Record));
        var lights = C(f, k.C1);
        var oven = C(f, k.C2);
        Assert.Equal(board, lights.BoardId);
        // Each circuit's load is its own device's, its length its own runs'.
        Assert.Equal(100, lights.Connected, 6);
        Assert.Equal(2300, oven.Connected, 6);
        Assert.Equal([k.Light], lights.Loads);
        Assert.Equal([k.Oven], oven.Loads);
        Assert.Equal(Len(f, k.Trunk) + Len(f, k.ToLight), lights.Length, 6);
        Assert.Equal(Len(f, k.Trunk) + Len(f, k.ToOven), oven.Length, 6);
        // The oven's 10 A (2300 W at 230 V, cos φ 1) along the trunk and its own run: u = 2 × 0.0225 × L / 2.5 × 10 for each.
        double U(double l, double i) => 2 * 0.0225 * l / 2.5 * i;
        Assert.Equal(10, oven.Current, 6);
        Assert.Equal(U(Len(f, k.Trunk), 10) + U(Len(f, k.ToOven), 10), oven.Drops[k.Oven], 6);
        Assert.Equal(k.Oven, oven.Farthest);
        Assert.Equal(U(Len(f, k.Trunk), 100 / 230.0) + U(Len(f, k.ToLight), 100 / 230.0), lights.Drops[k.Light], 6);
        // The trunk groups the two (Lapin's 2:0.75): what its 2.5 mm² carries there is 20 × 0.75 = 15 A; the oven's own run alone 20 A.
        Assert.Equal(15, oven.Runs.Single(r => r.RunId == k.Trunk).Capacity!.Value, 6);
        Assert.Equal(2, oven.Runs.Single(r => r.RunId == k.Trunk).Laid!.Grouped);
        Assert.Equal(20, oven.Runs.Single(r => r.RunId == k.ToOven).Capacity!.Value, 6);
        Assert.Equal(15, oven.Iz!.Value, 6);
        // Properties of the trunk: both circuits, each with its piece.
        var of = (JsonObject)f.Session.Query("mep.electricalOf", new JsonObject { ["id"] = k.Trunk })!;
        Assert.Equal("run", (string?)of["kind"]);
        var listed = ((JsonArray)of["circuits"]!).Select(x => (string)x!["circuit"]!["name"]!).ToList();
        Assert.Equal(["Kitchen lights", "Oven"], listed.Order());
        Assert.Equal(2, ElectricalCalc.RunsAll(b.Circuits)[k.Trunk].Count);
        // A circuit's own Properties: its results, its board's name, its system's.
        var rec = (JsonObject)f.Session.Query("mep.electricalOf", new JsonObject { ["id"] = k.C2 })!;
        Assert.Equal("record", (string?)rec["kind"]);
        Assert.Equal(10, (double)rec["circuit"]!["current"]!, 6);
        // The schedule: a row per circuit, its system and its runs.
        var rows = new CircuitSchedule().Grid(f.Session.Reader).Rows;
        var row = rows.First(r => r[1] == "Oven");
        Assert.Equal("Electrical", row[22]);
        Assert.Equal("2", row[23]);
        Assert.Equal("230", row[24]);
    }

    [Fact]
    public void Circuits_are_created_assigned_moved_and_deleted_each_in_one_step()
    {
        var (f, s, board) = Board();
        var o = Load(f, s, "outlet", 10, 0, 1000);
        var run = Direct(f, s, (0, 0), (10, 0), board, o);
        // Without records the board's run is a derived circuit, as before.
        Assert.False(ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.Single().Circuits.Single().Record);
        var c1 = f.Id("mep.createCircuit", new JsonObject { ["systemId"] = s, ["ids"] = Ids(run, o) });
        Assert.Equal("C1", f.Model.Get(c1)!.Name);
        Assert.Equal(c1, f.Model.Get(o)!.Str(Circuits.NodeKey));
        Assert.True(GlobalId.IsValid(c1));
        // One step: undone, the circuit and the lists go together.
        f.Session.Undo();
        Assert.Null(f.Model.Get(c1));
        Assert.Empty(Circuits.Listed(f.Model.Get(run)!));
        Assert.Null(f.Model.Get(o)!.Str(Circuits.NodeKey));
        f.Session.Redo();
        Assert.Equal(1000, C(f, c1).Connected, 6);
        // Renamed, its board set, its data its own.
        f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = c1, ["name"] = "Sockets", ["boardId"] = board, ["use"] = "power", ["phases"] = 1 });
        Assert.Equal("Sockets", f.Model.Get(c1)!.Name);
        Assert.Equal(board, f.Model.Get(c1)!.Str("boardId"));
        Assert.Throws<CommandException>(() => f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = c1, ["boardId"] = o }));
        Assert.Throws<CommandException>(() => f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = c1, ["name"] = " " }));
        // A second circuit on the same run; the run's own data go to it alone only when it carries one.
        var c2 = f.Id("mep.createCircuit", new JsonObject { ["systemId"] = s, ["ids"] = Ids(run) });
        Assert.Equal("C1", f.Model.Get(c2)!.Name);
        Assert.Throws<CommandException>(() => f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["cosPhi"] = 1 }));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["method"] = "conduit" });
        Assert.Equal("conduit", f.Model.Get(run)!.Str("method"));
        // A board is no circuit's load; a run of another service carries none.
        Assert.Throws<CommandException>(() => f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = c2, ["ids"] = Ids(board) }));
        var heating = f.System(Services.Heating);
        var pipe = f.Draw(heating, MepFixture.Pts((0, 3), (4, 3)));
        Assert.Throws<CommandException>(() => f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = c2, ["ids"] = Ids(pipe) }));
        // Taken off the run; moved to another electrical system (a heating one refused).
        f.Run("mep.unassignCircuit", new JsonObject { ["circuitId"] = c2, ["ids"] = Ids(run) });
        Assert.Equal([c1], Circuits.Listed(f.Model.Get(run)!));
        var kitchen = f.Id("mep.createSystem", new JsonObject { ["service"] = Services.Electrical, ["name"] = "Kitchen" });
        f.Run("mep.moveCircuit", new JsonObject { ["circuitId"] = c1, ["systemId"] = kitchen });
        Assert.Equal(kitchen, C(f, c1).SystemId);
        Assert.Throws<CommandException>(() => f.Run("mep.moveCircuit", new JsonObject { ["circuitId"] = c1, ["systemId"] = heating }));
        var listed = (JsonArray)f.Session.Query("mep.circuits", new JsonObject { ["systemId"] = kitchen })!;
        Assert.Equal(c1, (string?)Assert.Single(listed)!["id"]);
        // Deleted: its run and device let go of it, in one step; the board's run is a derived circuit again.
        f.Run("mep.deleteCircuit", new JsonObject { ["id"] = c1 });
        Assert.Null(f.Model.Get(c1));
        Assert.Empty(Circuits.Listed(f.Model.Get(run)!));
        Assert.Null(f.Model.Get(o)!.Str(Circuits.NodeKey));
        Assert.False(ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.Single().Circuits.Single().Record);
        f.Session.Undo();
        Assert.Equal([c1], Circuits.Listed(f.Model.Get(run)!));
    }

    [Fact]
    public void A_circuits_nominal_voltage_is_its_own_or_its_systems()
    {
        var (f, s, board) = Board();
        var o = Load(f, s, "outlet", 10, 0, 2400);
        var run = Direct(f, s, (0, 0), (10, 0), board, o);
        var c = f.Id("mep.createCircuit", new JsonObject { ["systemId"] = s, ["ids"] = Ids(run, o), ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        Assert.Equal(230, C(f, c).Voltage, 6);
        Assert.Equal(2400 / 230.0, C(f, c).Current, 6);
        // 240 V of its own: 10 A; the drop 2 × 0.0225 × 10 / 2.5 × 10 = 1.8 V is 0.75 % of it.
        f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = c, ["voltage"] = 240 });
        Assert.Equal(240, C(f, c).Voltage, 6);
        Assert.Equal(10, C(f, c).Current, 6);
        Assert.Equal(0.75, C(f, c).DropPercent, 6);
        // Three phase at its system's 400 V: 2400 / (√3 × 400).
        f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = c, ["voltage"] = null, ["phases"] = 3 });
        Assert.Equal(400, C(f, c).Voltage, 6);
        Assert.Equal(2400 / (Math.Sqrt(3) * 400), C(f, c).Current, 6);
    }

    [Fact]
    public void A_load_counts_for_its_circuit_and_one_assigned_to_none_only_when_one_circuits_runs_reach_it()
    {
        var k = Kitchen();
        var f = k.F;
        // A second outlet on the oven's run, assigned to none: only the oven's runs reach it, so it is the oven's.
        var extra = Load(f, k.S, "outlet", 14, -6, 500);
        var toExtra = Direct(f, k.S, (10, -6), (14, -6), k.Oven, extra);
        f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = k.C2, ["ids"] = Ids(toExtra) });
        Assert.Equal(2800, C(f, k.C2).Connected, 6);
        Assert.Equal(k.C2, ((JsonObject)f.Session.Query("mep.electricalOf", new JsonObject { ["id"] = extra })!)["circuit"]!["id"]!.GetValue<string>());
        // The lights' circuit on that run too: reached by two circuits, assigned to none, counted by none and listed.
        f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = k.C1, ["ids"] = Ids(toExtra) });
        Assert.Equal(2300, C(f, k.C2).Connected, 6);
        Assert.Contains(extra, ElectricalCalc.Of(f.Model, f.Model.Get(k.S)!).Unreached);
        // Assigned: its circuit's again.
        f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = k.C1, ["ids"] = Ids(extra) });
        Assert.Equal(600, C(f, k.C1).Connected, 6);
        // A device assigned to a circuit whose runs do not reach it: in its load and current, said, its drop unknown.
        var far = Load(f, k.S, "outlet", 40, 40, 1000);
        f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = k.C2, ["ids"] = Ids(far) });
        var oven = C(f, k.C2);
        Assert.Equal(3300, oven.Connected, 6);
        Assert.Equal([far], oven.Unrouted);
        Assert.False(oven.Drops.ContainsKey(far));
        // A device in a box takes the box's circuit unless it has its own.
        var box = f.Node(k.S, Frames.Role, 20, 20, new JsonObject { ["elevation"] = 1.365 });
        f.Run("mep.fitDevice", new JsonObject { ["frameId"] = box, ["kind"] = "socket" });
        f.Run("mep.fitDevice", new JsonObject { ["frameId"] = box, ["kind"] = "doubleSocket" });
        f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = k.C1, ["ids"] = Ids(box) });
        var devices = Frames.DevicesIn(f.Model, f.Model.Get(box)!);
        Assert.All(devices, d => Assert.Equal(k.C1, Circuits.Index.AssignedId(f.Model, d)));
        f.Run("mep.assignCircuit", new JsonObject { ["circuitId"] = k.C2, ["ids"] = Ids(devices[1].Id) });
        Assert.Equal(k.C2, Circuits.Index.AssignedId(f.Model, f.Model.Get(devices[1].Id)!));
        Assert.Contains(devices[1].Id, C(f, k.C2).Unrouted);
        Assert.Contains(devices[0].Id, C(f, k.C1).Unrouted);
    }

    [Fact]
    public void A_derived_circuit_made_a_record_keeps_its_numbers_and_its_ifc_globalids()
    {
        var (f, s, board) = Board();
        var a = Load(f, s, "outlet", 10, 0, 1000);
        var b = Load(f, s, "outlet", 20, 0, 1000);
        var r1 = Direct(f, s, (0, 0), (10, 0), board, a);
        var r2 = Direct(f, s, (10, 0), (20, 0), a, b);
        f.Run("mep.setBoard", new JsonObject { ["id"] = board, ["faultCurrent"] = 6 });
        var derived = ElectricalCalc.Network(f.Model).Circuits[r1];
        Assert.False(derived.Record);
        var before = Export(f);
        // Its data set through its home run, as before this stage: the circuit becomes a record.
        var id = (string)f.Run("mep.setCircuit", new JsonObject { ["runId"] = r1, ["circuit"] = "C7", ["protection"] = "mcb", ["rated"] = 10, ["curve"] = "B", ["cosPhi"] = 1 })!["id"]!;
        Assert.Equal(Circuits.LegacyGid("lapin", r1 + "/circuit"), id);
        var rec = f.Model.Get(id)!;
        Assert.Equal("C7", rec.Name);
        Assert.Equal(r1, rec.Str(Circuits.LegacyHomeKey));
        Assert.Null(f.Model.Get(r1)!.Str("circuit"));
        Assert.Equal([id], Circuits.Listed(f.Model.Get(r2)!));
        Assert.Equal(id, f.Model.Get(b)!.Str(Circuits.NodeKey));
        var c = C(f, id);
        Assert.Equal(derived.Connected, c.Connected, 9);
        Assert.Equal(derived.Length, c.Length, 9);
        Assert.Equal(r1, c.HomeRunId);
        // Its GlobalId in IFC and its protective device's are the ones the derived circuit had (the device's from its home run).
        var after = Export(f);
        Assert.Contains(after.Circuits, x => x == before.Circuits.Single());
        f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = id, ["protection"] = null, ["rated"] = null });
        f.Session.Undo();
        Assert.Equal(Circuits.LegacyGid("lapin", r1 + "/device"), Assert.Single(Export(f).Devices));
        // createCircuit {fromRunId} does the same for a derived circuit with nothing set.
        var o = Load(f, s, "outlet", 0, 10, 500);
        var r3 = Direct(f, s, (0, 0), (0, 10), board, o);
        var made = f.Id("mep.createCircuit", new JsonObject { ["fromRunId"] = r3, ["name"] = "Hall" });
        Assert.Equal(Circuits.LegacyGid("lapin", r3 + "/circuit"), made);
        Assert.Equal("Hall", f.Model.Get(made)!.Name);
        Assert.Equal(500, C(f, made).Connected, 6);
        Assert.Throws<CommandException>(() => f.Run("mep.createCircuit", new JsonObject { ["fromRunId"] = r2 }));
    }

    static (List<string> Circuits, List<string> Devices) Export(MepFixture f)
    {
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "c.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        return ([.. ifc.OfType("IFCDISTRIBUTIONCIRCUIT").Select(x => StepFile.Decode((string)x[0]!))], [.. ifc.OfType("IFCPROTECTIVEDEVICE").Select(x => StepFile.Decode((string)x[0]!))]);
    }

    [Fact]
    public void An_older_projects_home_run_data_become_a_circuit_record_as_it_opens_with_the_same_numbers()
    {
        var (f, s, board) = Board();
        var a = Load(f, s, "outlet", 10, 0, 1000);
        var b = Load(f, s, "outlet", 20, 0, 1000);
        var r1 = Direct(f, s, (0, 0), (10, 0), board, a);
        var r2 = Direct(f, s, (10, 0), (20, 0), a, b);
        var lone = Load(f, s, "outlet", 0, 10, 300);
        var r3 = Direct(f, s, (0, 0), (0, 10), board, lone);
        // As an older build saved it: the circuit's name and data on its home run.
        var es = f.Model.Entities.Select(e =>
        {
            if (e.Id != r1) return e;
            var attrs = e.CloneAttrs();
            attrs["circuit"] = "Kitchen";
            attrs["cosPhi"] = 1;
            attrs["demandFactor"] = 1;
            attrs["section"] = 2.5;
            attrs["protection"] = "mcb";
            attrs["rated"] = 16;
            return e.With(attrs: attrs);
        }).ToList();
        var rs = f.Model.Relations.ToList();
        var old = ElectricalCalc.Network(new ModelSnapshot(es, rs)).Circuits[r1];
        Assert.False(old.Record);
        var (ues, urs) = f.Session.Upgraded(es, rs);
        var view = new ModelSnapshot(ues, urs);
        var id = Circuits.LegacyGid("lapin", r1 + "/circuit");
        var rec = view.Get(id)!;
        Assert.Equal(Circuits.Class, rec.Class);
        Assert.Equal("Kitchen", rec.Name);
        Assert.Equal(16, rec.Num("rated"));
        Assert.Null(view.Get(r1)!.Str("circuit"));
        Assert.Null(view.Get(r1)!.NumOrNull("section"));
        Assert.Equal([id], Circuits.Listed(view.Get(r2)!));
        var now = ElectricalCalc.Network(view).Circuits[id];
        foreach (var (x, y) in new[] { (old.Connected, now.Connected), (old.Current, now.Current), (old.Drop, now.Drop), (old.Length, now.Length), (old.Iz ?? 0, now.Iz ?? 0) }) Assert.Equal(x, y, 9);
        Assert.Equal(old.Device!.Rated, now.Device!.Rated);
        Assert.Equal(old.DeviceKey, now.DeviceKey);
        // The circuit with nothing set stays derived; upgraded again, nothing changes.
        Assert.False(ElectricalCalc.Network(view).Circuits[r3].Record);
        var (again, _) = new CircuitsUpgrade().Upgrade(ues, urs);
        Assert.Same(ues, again);
        // Its old id taken by something else: one derived from the circuit's, the same at every load (audit 24.12.2026, E4).
        List<Entity> clash = [.. es, new Entity(id, IfcClass.Annotation, "Taken", new JsonObject())];
        var (c1, _) = new CircuitsUpgrade().Upgrade(clash, rs);
        var (c2, _) = new CircuitsUpgrade().Upgrade(clash, rs);
        Assert.Equal(c1.Select(e => e.Id), c2.Select(e => e.Id));
        Assert.Contains(c1, e => e.Id == GlobalId.Derive(r1, "circuit/record") && e.Class == Circuits.Class);
    }

    [Fact]
    public void Ifc_writes_each_record_aggregated_by_its_system_with_its_set_and_a_shared_run_once()
    {
        var k = Kitchen();
        var f = k.F;
        f.Run("mep.setCircuit", new JsonObject { ["circuitId"] = k.C2, ["protection"] = "mcb", ["rated"] = 16, ["curve"] = "C" });
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "kitchen.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var circuits = ifc.OfType("IFCDISTRIBUTIONCIRCUIT").ToDictionary(x => StepFile.Decode((string)x[0]!));
        Assert.Contains(k.C1, circuits.Keys);
        Assert.Contains(k.C2, circuits.Keys);
        Assert.Equal("LIGHTING", ((StepEnum)circuits[k.C1][6]!).Value);
        Assert.Equal("ELECTRICAL", ((StepEnum)circuits[k.C2][6]!).Value);
        // The system aggregates its circuits.
        string Gid(object? r) => StepFile.Decode((string)ifc.Get(r)![0]!);
        static List<object?> List(object? x) => (List<object?>)x!;
        var agg = ifc.OfType("IFCRELAGGREGATES").Single(r => ifc.Get(r[4])!.Type == "IFCDISTRIBUTIONSYSTEM" && Gid(r[4]) == k.S);
        Assert.Equal(new[] { k.C1, k.C2 }.Order(), List(agg[5]).Select(Gid).Order());
        // The trunk is a member of both; its set names both circuits once.
        bool Has(object? list, string gid) => List(list).Any(x => Gid(x) == gid);
        var groupsOfTrunk = ifc.OfType("IFCRELASSIGNSTOGROUP").Where(r => Has(r[4], k.Trunk)).Select(r => Gid(r[6])).ToList();
        Assert.Contains(k.C1, groupsOfTrunk);
        Assert.Contains(k.C2, groupsOfTrunk);
        var runSets = ifc.OfType("IFCRELDEFINESBYPROPERTIES").Where(r => Has(r[4], k.Trunk)).Select(r => ifc.Get(r[5])!).Where(p => StepFile.Decode((string)p[2]!) == "Lapin_ElectricalRun").ToList();
        var set = Assert.Single(runSets);
        Assert.Contains(List(set[4]).Select(ifc.Get), p => StepFile.Decode((string)p![0]!) == "CircuitCount");
        // Each circuit's set on the circuit itself; its device in the board.
        var circuitSets = ifc.OfType("IFCRELDEFINESBYPROPERTIES").Where(r => Has(r[4], k.C2)).Select(r => StepFile.Decode((string)ifc.Get(r[5])![2]!)).ToList();
        Assert.Equal(["Lapin_ElectricalCircuit"], circuitSets);
        Assert.Single(ifc.OfType("IFCPROTECTIVEDEVICE"));
    }

    [Fact]
    public void The_records_globalid_from_a_home_run_is_the_exports_own()
    {
        Assert.Equal(Step.Guid("lapin", "abc/circuit"), Circuits.LegacyGid("lapin", "abc/circuit"));
        Assert.Equal(Step.Guid("lapin", "0x1/device"), Circuits.LegacyGid("lapin", "0x1/device"));
    }

    [Fact]
    public void An_editor_guest_runs_the_circuit_commands_and_a_viewer_none()
    {
        foreach (var c in new[] { "mep.createCircuit", "mep.assignCircuit", "mep.unassignCircuit", "mep.setCircuit", "mep.moveCircuit", "mep.deleteCircuit" })
        {
            var call = new JsonObject { ["command"] = c, ["args"] = new JsonObject() };
            Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", call, "editor"));
            Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", call, "viewer"));
        }
    }
}
