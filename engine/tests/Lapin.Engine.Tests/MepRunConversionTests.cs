using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Ducts and pipes a file brought as references made native runs (in-app idea #301, decisions 3330–3335): a FreeCAD-like IFC4
/// file of swept segments (round, rectangular; level, vertical, sloped), a fitting between two of them, their ports nested and
/// connected, their system, tags and property sets; the preview reads each, the conversion makes runs of the straight ones in one
/// step, keeping what the file said, and leaves the rest references with the reason.
/// </summary>
public class MepRunConversionTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-runconv").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    /// <summary>A small IFC4 file as FreeCAD's exporter writes ductwork: swept solids placed absolutely, ports nested, a distribution system.</summary>
    sealed class Ductwork
    {
        readonly StringBuilder _s = new();
        readonly List<int> _contained = [];
        readonly Dictionary<string, int> _entity = [];
        int _id = 100;
        static string R(double v) => v.ToString("0.0#########", CultureInfo.InvariantCulture);
        public static string Gid(string key) => Step.Guid("runconv-test", key);

        public Ductwork(double storeyZ = 3.0)
        {
            _s.Append($"""
                ISO-10303-21;
                HEADER;
                FILE_DESCRIPTION(('ViewDefinition [DesignTransferView]'),'2;1');
                FILE_NAME('ducts.ifc','2026-12-12T00:00:00',(''),(''),'IfcOpenShell','FreeCAD','');
                FILE_SCHEMA(('IFC4'));
                ENDSEC;
                DATA;
                #1=IFCCARTESIANPOINT((0.,0.,0.));
                #2=IFCAXIS2PLACEMENT3D(#1,$,$);
                #3=IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.E-05,#2,$);
                #4=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);
                #5=IFCUNITASSIGNMENT((#4));
                #6=IFCPROJECT('{Gid("project")}',$,'Ducts',$,$,$,$,(#3),#5);
                #7=IFCLOCALPLACEMENT($,#2);
                #8=IFCSITE('{Gid("site")}',$,'Site',$,$,#7,$,$,.ELEMENT.,$,$,$,$,$);
                #9=IFCLOCALPLACEMENT(#7,#2);
                #10=IFCBUILDING('{Gid("building")}',$,'Building',$,$,#9,$,$,.ELEMENT.,$,$,$);
                #20=IFCCARTESIANPOINT((0.,0.,{R(storeyZ)}));
                #21=IFCAXIS2PLACEMENT3D(#20,$,$);
                #11=IFCLOCALPLACEMENT(#9,#21);
                #12=IFCBUILDINGSTOREY('{Gid("storey")}',$,'Level 1',$,$,#11,$,$,.ELEMENT.,{R(storeyZ)});
                #13=IFCRELAGGREGATES('{Gid("agg1")}',$,$,$,#6,(#8));
                #14=IFCRELAGGREGATES('{Gid("agg2")}',$,$,$,#8,(#10));
                #15=IFCRELAGGREGATES('{Gid("agg3")}',$,$,$,#10,(#12));

                """);
        }

        int Add(string entity) { var id = _id++; _s.Append($"#{id}={entity};\n"); return id; }
        string P3(Vec3 p) => $"IFCCARTESIANPOINT(({R(p.X)},{R(p.Y)},{R(p.Z)}))";
        string D3(Vec3 d) => $"IFCDIRECTION(({R(d.X)},{R(d.Y)},{R(d.Z)}))";

        /// <summary>An absolute placement at <paramref name="at"/>, its z along <paramref name="axis"/>, its x along <paramref name="refDir"/>.</summary>
        int Place(Vec3 at, Vec3 axis, Vec3 refDir) =>
            Add($"IFCLOCALPLACEMENT($,#{Add($"IFCAXIS2PLACEMENT3D(#{Add(P3(at))},#{Add(D3(axis))},#{Add(D3(refDir))})")})");

        int Element(string cls, string name, string predefined, int place, int solid, string? tag, string repType)
        {
            var rep = Add($"IFCSHAPEREPRESENTATION(#3,'Body','{repType}',(#{solid}))");
            var pds = Add($"IFCPRODUCTDEFINITIONSHAPE($,$,(#{rep}))");
            var e = Add($"{cls}('{Gid(name)}',$,'{name}',$,$,#{place},#{pds},{(tag == null ? "$" : $"'{tag}'")},.{predefined}.)");
            _contained.Add(e);
            _entity[name] = e;
            return e;
        }

        /// <summary>A round segment from <paramref name="a"/> to <paramref name="b"/> (world), its diameter <paramref name="d"/>: a circle swept along its placement's z.</summary>
        public string Round(string cls, string name, Vec3 a, Vec3 b, double d, string? tag = null, double wall = 0)
        {
            var dir = (b - a).Normalized();
            var (u, _) = VecMath.PlaneBasis(dir);
            var profile = wall > 0
                ? Add($"IFCCIRCLEHOLLOWPROFILEDEF(.AREA.,$,#{Add($"IFCAXIS2PLACEMENT2D(#{Add("IFCCARTESIANPOINT((0.,0.))")},$)")},{R(d / 2)},{R(wall)})")
                : Add($"IFCCIRCLEPROFILEDEF(.AREA.,$,#{Add($"IFCAXIS2PLACEMENT2D(#{Add("IFCCARTESIANPOINT((0.,0.))")},$)")},{R(d / 2)})");
            var solid = Add($"IFCEXTRUDEDAREASOLID(#{profile},#2,#{Add(D3(new Vec3(0, 0, 1)))},{R((b - a).Length)})");
            Element(cls, name, cls == "IFCPIPESEGMENT" ? "RIGIDSEGMENT" : "RIGIDSEGMENT", Place(a, dir, u), solid, tag, "SweptSolid");
            return Gid(name);
        }

        /// <summary>A rectangular segment: <paramref name="w"/> along its placement's x (<paramref name="across"/>), <paramref name="h"/> along y.</summary>
        public string Rect(string name, Vec3 a, Vec3 b, double w, double h, Vec3 across, string? tag = null)
        {
            var dir = (b - a).Normalized();
            var profile = Add($"IFCRECTANGLEPROFILEDEF(.AREA.,$,#{Add($"IFCAXIS2PLACEMENT2D(#{Add("IFCCARTESIANPOINT((0.,0.))")},$)")},{R(w)},{R(h)})");
            var solid = Add($"IFCEXTRUDEDAREASOLID(#{profile},#2,#{Add(D3(new Vec3(0, 0, 1)))},{R((b - a).Length)})");
            Element("IFCDUCTSEGMENT", name, "RIGIDSEGMENT", Place(a, dir, across), solid, tag, "SweptSolid");
            return Gid(name);
        }

        /// <summary>A body of triangles from 8 corners (a box's order: the four of its first end, then the four of its other) as an element of the class given.</summary>
        public string Hexa(string cls, string name, string predefined, Vec3[] c)
        {
            var list = Add($"IFCCARTESIANPOINTLIST3D(({string.Join(",", c.Select(p => $"({R(p.X)},{R(p.Y)},{R(p.Z)})"))}),$)");
            var set = Add($"IFCTRIANGULATEDFACESET(#{list},$,.T.,((1,3,2),(1,4,3),(5,6,7),(5,7,8),(1,2,6),(1,6,5),(2,3,7),(2,7,6),(3,4,8),(3,8,7),(4,1,5),(4,5,8)),$)");
            Element(cls, name, predefined, Add("IFCLOCALPLACEMENT($,#2)"), set, null, "Tessellation");
            return Gid(name);
        }

        /// <summary>A port nested in an element (IFC4), its flow SOURCE, SINK or SOURCEANDSINK.</summary>
        public string Port(string element, string port, string flow, string kind = "DUCT")
        {
            var p = Add($"IFCDISTRIBUTIONPORT('{Gid(element + "/" + port)}',$,'{port}',$,$,$,$,.{flow}.,.{kind}.,.NOTDEFINED.)");
            if (_entity.TryGetValue(element, out var e)) Add($"IFCRELNESTS('{Gid(element + "/nests/" + port)}',$,$,$,#{e},(#{p}))");
            _entity[element + "/" + port] = p;
            return Gid(element + "/" + port);
        }

        public void Connect(string a, string b) => Add($"IFCRELCONNECTSPORTS('{Gid("connect/" + a + "/" + b)}',$,$,$,#{_entity[a]},#{_entity[b]},$)");

        public string System(string name, string predefined, params string[] members)
        {
            var s = Add($"IFCDISTRIBUTIONSYSTEM('{Gid("system/" + name)}',$,'{name}',$,$,$,.{predefined}.)");
            Add($"IFCRELASSIGNSTOGROUP('{Gid("assign/" + name)}',$,$,$,({string.Join(",", members.Select(m => "#" + _entity[m]))}),$,#{s})");
            return Gid("system/" + name);
        }

        /// <summary>An IfcDistributionCircuit of the members given (decision 3700), its system aggregating it.</summary>
        public string Circuit(string name, string predefined, string system, params string[] members)
        {
            var c = Add($"IFCDISTRIBUTIONCIRCUIT('{Gid("circuit/" + name)}',$,'{name}',$,$,$,.{predefined}.)");
            Add($"IFCRELASSIGNSTOGROUP('{Gid("assign-circuit/" + name)}',$,$,$,({string.Join(",", members.Select(m => "#" + _entity[m]))}),$,#{c})");
            return Gid("circuit/" + name);
        }

        public void Pset(string element, string set, string prop, string value)
        {
            var v = Add($"IFCPROPERTYSINGLEVALUE('{prop}',$,IFCLABEL('{value}'),$)");
            var ps = Add($"IFCPROPERTYSET('{Gid(element + "/pset/" + set)}',$,'{set}',$,(#{v}))");
            Add($"IFCRELDEFINESBYPROPERTIES('{Gid(element + "/defines/" + set)}',$,$,$,(#{_entity[element]}),#{ps})");
        }

        public string Bytes(string dir)
        {
            Add($"IFCRELCONTAINEDINSPATIALSTRUCTURE('{Gid("contained")}',$,$,$,({string.Join(",", _contained.Select(c => "#" + c))}),#12)");
            _s.Append("ENDSEC;\nEND-ISO-10303-21;\n");
            var path = Path.Combine(dir, $"ducts-{Guid.NewGuid():N}.ifc");
            File.WriteAllText(path, _s.ToString());
            return path;
        }
    }

    /// <summary>
    /// The model of the tests: a supply duct Ø200 at 5.6 m (2.6 m over the 3 m storey) along x from 0 to 3, an elbow box after it,
    /// a vertical Ø200 riser from 5.7 m up to 7.0 m, a 400×200 rectangular duct along y, a sloped Ø110 drain pipe, and three
    /// it cannot make runs of: a tapered transition, a rectangular duct turned 30° about its axis, a hollow pipe.
    /// </summary>
    static (MepFixture F, Dictionary<string, string> Ids) Model(string dir)
    {
        var x = new Ductwork();
        var ids = new Dictionary<string, string>
        {
            ["main"] = x.Round("IFCDUCTSEGMENT", "SA main", new(0, 0, 5.6), new(3, 0, 5.6), 0.2, tag: "D-101"),
            ["elbow"] = x.Hexa("IFCDUCTFITTING", "SA elbow", "BEND", [new(3, -0.1, 5.5), new(3.2, -0.1, 5.5), new(3.2, 0.1, 5.5), new(3, 0.1, 5.5), new(3, -0.1, 5.7), new(3.2, -0.1, 5.7), new(3.2, 0.1, 5.7), new(3, 0.1, 5.7)]),
            ["riser"] = x.Round("IFCDUCTSEGMENT", "SA riser", new(3.1, 0, 5.7), new(3.1, 0, 7.0), 0.2, tag: "D-102"),
            ["rect"] = x.Rect("SA branch", new(5, 0, 5.6), new(5, 4, 5.6), 0.4, 0.2, new(1, 0, 0), tag: "D-103"),
            ["drain"] = x.Round("IFCPIPESEGMENT", "Drain", new(0, 5, 3.4), new(4, 5, 3.32), 0.11),
            ["taper"] = x.Hexa("IFCDUCTSEGMENT", "Transition", "RIGIDSEGMENT", [new(8, 0, 5.5), new(8.4, 0, 5.5), new(8.4, 0, 5.7), new(8, 0, 5.7), new(8.05, 1, 5.5), new(8.35, 1, 5.5), new(8.35, 1, 5.7), new(8.05, 1, 5.7)]),
            ["turned"] = x.Rect("Turned", new(10, 0, 5.6), new(10, 3, 5.6), 0.4, 0.2, new(Math.Cos(Math.PI / 6), 0, Math.Sin(Math.PI / 6))),
            ["hollow"] = x.Round("IFCPIPESEGMENT", "Hollow", new(0, 8, 3.5), new(3, 8, 3.5), 0.1, wall: 0.005),
        };
        // The main's ports: in at its start (open), out at its end into the elbow; the elbow's out into the riser's in.
        x.Port("SA main", "in", "SINK");
        x.Port("SA main", "out", "SOURCE");
        x.Port("SA elbow", "a", "SINK");
        x.Port("SA elbow", "b", "SOURCE");
        x.Port("SA riser", "in", "SINK");
        x.Port("SA riser", "out", "SOURCE");
        x.Connect("SA main/out", "SA elbow/a");
        x.Connect("SA elbow/b", "SA riser/in");
        // The branch's in is connected to a port of something the file does not hold (an orphan port).
        x.Port("SA branch", "in", "SINK");
        x.Port("AHU (not exported)", "out", "SOURCE");
        x.Connect("SA branch/in", "AHU (not exported)/out");
        ids["system"] = x.System("Supply air AHU-1", "VENTILATION", "SA main", "SA elbow", "SA riser", "SA branch");
        ids["drainSystem"] = x.System("Waste", "WASTEWATER", "Drain");
        x.Pset("SA main", "Pset_ManufacturerOccurrence", "SerialNumber", "SN-42");
        var path = x.Bytes(dir);
        var f = new MepFixture();
        IfcImport.Run(f.Session, path, new IfcImportOptions(), out _);
        return (f, ids);
    }

    static Dictionary<string, JsonObject> Items(JsonNode? preview) =>
        ((JsonArray)preview!["items"]!).OfType<JsonObject>().ToDictionary(o => (string)o["id"]!);

    static double[] Xyz(JsonNode? a) => ((JsonArray)a!).Select(v => (double)v!).ToArray();

    [Fact]
    public void The_preview_reads_each_segments_centreline_section_ends_system_and_ports_and_says_what_stays_a_reference()
    {
        var (f, ids) = Model(_dir);
        // Imported as references: drawn, no route.
        Assert.All(new[] { "main", "riser", "rect", "drain" }, k => Assert.False(Runs.IsRun(f.Model.Get(ids[k])!)));
        var p = f.Session.Query("mep.convertPreview", new JsonObject())!;
        var items = Items(p);
        Assert.True(4 == (int)p["convert"]!, p.ToJsonString());
        Assert.Equal(3, (int)p["review"]!);
        Assert.Equal(1, (int)p["fittings"]!);

        // The main: round Ø200, from x 0 to 3 at 2.6 m over its storey, level; its system the file's, ventilation as supply air; its Tag.
        var main = items[ids["main"]];
        Assert.Equal("convert", (string)main["status"]!);
        Assert.Equal("round", (string)main["shape"]!);
        Assert.Equal(0.2, (double)main["diameter"]!, 6);
        Assert.Equal(new[] { 0.0, 0, 5.6 }, Xyz(main["start"]), new Tol(1e-6));
        Assert.Equal(new[] { 3.0, 0, 5.6 }, Xyz(main["end"]), new Tol(1e-6));
        Assert.Equal(2.6, (double)main["startElevation"]!, 6);
        Assert.Equal(2.6, (double)main["endElevation"]!, 6);
        Assert.Equal(0.0, (double)main["slope"]!, 6);
        Assert.Equal("D-101", (string)main["tag"]!);
        Assert.Equal("Supply air AHU-1", (string)main["system"]!["name"]!);
        Assert.Equal(Services.SupplyAir, (string)main["system"]!["service"]!);
        Assert.Equal(ids["system"], (string)main["system"]!["fileId"]!);
        Assert.False((bool)main["system"]!["assumed"]!);
        // Its "out" port on its end, toward the elbow, connected to the elbow's "a"; its "in" on its start, open.
        var ports = ((JsonArray)main["ports"]!).OfType<JsonObject>().ToDictionary(o => (string)o["name"]!);
        Assert.Equal("end", (string)ports["out"]["end"]!);
        Assert.Equal(ids["elbow"], (string)ports["out"]["to"]!);
        Assert.Equal("start", (string)ports["in"]["end"]!);
        Assert.Null(ports["in"]["to"]);

        // The riser: vertical, from 2.7 m to 4.0 m over the storey; its "in" at its foot (by the elbow).
        var riser = items[ids["riser"]];
        Assert.True((bool)riser["vertical"]!);
        Assert.Equal(2.7, (double)riser["startElevation"]!, 6);
        Assert.Equal(4.0, (double)riser["endElevation"]!, 6);
        Assert.Equal("start", (string)((JsonArray)riser["ports"]!).OfType<JsonObject>().Single(o => (string)o["name"]! == "in")["end"]!);

        // The rectangular branch: 400 across, 200 up; its port's other side is not in the project: flagged, still converted.
        var rect = items[ids["rect"]];
        Assert.Equal("rectangular", (string)rect["shape"]!);
        Assert.Equal(0.4, (double)rect["width"]!, 6);
        Assert.Equal(0.2, (double)rect["height"]!, 6);
        Assert.Equal("convert", (string)rect["status"]!);
        Assert.Contains((JsonArray)rect["notes"]!, n => ((string)n!).Contains("not in the project"));

        // The drain falls 80 mm over 4 m (2 %), in its file's waste system as drainage.
        var drain = items[ids["drain"]];
        Assert.Equal(0.02, (double)drain["slope"]!, 6);
        Assert.Equal(0.4, (double)drain["startElevation"]!, 6);
        Assert.Equal(0.32, (double)drain["endElevation"]!, 6);
        Assert.Equal(Services.Drainage, (string)drain["system"]!["service"]!);

        // The main, the elbow and the riser are one chain; the branch another.
        Assert.Equal((int)main["chain"]!, (int)items[ids["elbow"]]["chain"]!);
        Assert.Equal((int)main["chain"]!, (int)riser["chain"]!);
        Assert.NotEqual((int)main["chain"]!, (int)rect["chain"]!);
        Assert.Equal("keep", (string)items[ids["elbow"]]["status"]!);

        // What cannot be a run, and why.
        Assert.Contains("tapered", (string)((JsonArray)items[ids["taper"]]["review"]!)[0]!);
        Assert.Contains("turned about its axis", (string)((JsonArray)items[ids["turned"]]["review"]!)[0]!);
        Assert.Contains("hollow", (string)((JsonArray)items[ids["hollow"]]["review"]!)[0]!);
        Assert.All(new[] { "taper", "turned", "hollow" }, k => Assert.Equal("review", (string)items[ids[k]]["status"]!));
    }

    [Fact]
    public void Converting_makes_runs_of_the_same_elements_in_one_step_keeping_their_ids_tags_sets_and_file_systems()
    {
        var (f, ids) = Model(_dir);
        var bodies = new Dictionary<string, (Vec3 Lo, Vec3 Hi)>();
        foreach (var k in new[] { "main", "riser", "rect", "drain" }) bodies[k] = Box(f, ids[k]);
        var r = f.Run("mep.convertToRuns", new JsonObject())!;
        Assert.Equal(4, (int)r["count"]!);
        Assert.Equal(3, ((JsonArray)r["kept"]!).Count);
        foreach (var k in new[] { "main", "riser", "rect", "drain" })
        {
            // The same element, now a run: its id, class, name; its body where the file's was (to a millimetre).
            var e = f.Model.Get(ids[k])!;
            Assert.True(Runs.IsRun(e), k);
            Assert.False(StoredBodies.Has(e));
            var (lo, hi) = Box(f, ids[k]);
            var (flo, fhi) = bodies[k];
            Assert.True((lo - flo).Length < 0.0015 && (hi - fhi).Length < 0.0015, $"{k}: {lo} {hi} vs {flo} {fhi}");
            Assert.True((bool)((JsonArray)r["converted"]!).OfType<JsonObject>().Single(o => (string)o["id"]! == ids[k])["fidelity"]!["pass"]!);
        }
        var main = f.Model.Get(ids["main"])!;
        Assert.Equal("IfcDuctSegment", main.Class);
        Assert.Equal("SA main", main.Name);
        Assert.Equal("RIGIDSEGMENT", main.PredefinedType);
        Assert.Equal("D-101", main.Str("mark"));
        Assert.Equal(0.2, main.Num("size"), 6);
        Assert.Equal("SN-42", (string)main.Attrs["properties"]!["Pset_ManufacturerOccurrence"]!["SerialNumber"]!);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, main.Id)!.Id);
        // Bare as its file's body (decision 3710): no insulation of its own, whatever its system's; a project converted before
        // runs had insulation gets the same 0 as it opens.
        Assert.Equal(0, main.Num("insulation"), 6);
        Assert.Equal(0, Runs.SettingOf(f.Model, main).Insulation, 6);
        var older = main.CloneAttrs();
        older.Remove("insulation");
        var (upgraded, _) = new ConvertedRunsInsulationUpgrade().Upgrade([main.With(attrs: older)], []);
        Assert.Equal(0, upgraded.Single().Num("insulation"), 6);
        // Its system: a native one with the file's GlobalId and name, supply air; the drain's the waste system, drainage.
        var system = f.Model.Get(ids["system"])!;
        Assert.Equal(Systems.Class, system.Class);
        Assert.Equal("Supply air AHU-1", system.Name);
        Assert.Equal(Services.SupplyAir, Systems.Service(system));
        Assert.Equal(ids["system"], main.Str("systemId"));
        Assert.Equal(Services.Drainage, Systems.Service(f.Model.Get(f.Model.Get(ids["drain"])!.Str("systemId")!)!));
        // The riser's centreline: straight up at x 3.1 from 5.7 to 7.0; the drain's falling 80 mm.
        var line = Runs.Centreline(f.Model, f.Model.Get(ids["riser"])!, Runs.SettingOf(f.Model, f.Model.Get(ids["riser"])!), out _);
        Assert.Equal(2, line.Count);
        Assert.Equal(3.1, line[0].X, 6); Assert.Equal(3.1, line[1].X, 6);
        Assert.Equal(5.7, line[0].Z, 6); Assert.Equal(7.0, line[1].Z, 6);
        var drain = Runs.Centreline(f.Model, f.Model.Get(ids["drain"])!, Runs.SettingOf(f.Model, f.Model.Get(ids["drain"])!), out _);
        Assert.Equal(3.4, drain[0].Z, 6); Assert.Equal(3.32, drain[^1].Z, 6);
        // The rectangular one's box: 400 across, 200 up.
        var rect = f.Model.Get(ids["rect"])!;
        Assert.Equal(0.4, rect.Num("size"), 6);
        Assert.Equal(0.2, rect.Num("height"), 6);
        // What it could not convert stays the reference it was.
        foreach (var k in new[] { "taper", "turned", "hollow", "elbow" }) Assert.True(StoredBodies.Has(f.Model.Get(ids[k])!), k);

        // One step: undone, every one is its reference again and the systems go.
        f.Session.Undo();
        foreach (var k in new[] { "main", "riser", "rect", "drain" }) Assert.True(StoredBodies.Has(f.Model.Get(ids[k])!), k);
        Assert.Null(f.Model.Get(ids["system"]));
    }

    [Fact]
    public void A_converted_run_is_edited_as_any_run_and_the_export_keeps_its_files_ports_and_their_connections()
    {
        var (f, ids) = Model(_dir);
        f.Run("mep.convertToRuns", new JsonObject { ["ids"] = new JsonArray(ids["main"], ids["riser"], ids["elbow"]) });
        Assert.True(Runs.IsRun(f.Model.Get(ids["main"])!));
        // Only those asked: the branch stays a reference.
        Assert.False(Runs.IsRun(f.Model.Get(ids["rect"])!));
        // Its ports at its ends keep their GlobalIds.
        Assert.Equal(Ductwork.Gid("SA main/in"), RunConversion.PortAt(f.Model.Get(ids["main"])!, "start"));
        Assert.Equal(Ductwork.Gid("SA main/out"), RunConversion.PortAt(f.Model.Get(ids["main"])!, "end"));

        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "ducts.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var ports = ifc.OfType("IFCDISTRIBUTIONPORT").ToDictionary(p => StepFile.Decode((string)p[0]!));
        Assert.Contains(Ductwork.Gid("SA main/out"), ports.Keys);
        Assert.Contains(Ductwork.Gid("SA elbow/a"), ports.Keys);
        // The main's end is connected to the elbow's "a" as in the file, the elbow's "b" to the riser's "in".
        var connects = ifc.OfType("IFCRELCONNECTSPORTS").Select(c => (A: StepFile.Decode((string)ifc.Get(c[4])![0]!), B: StepFile.Decode((string)ifc.Get(c[5])![0]!))).ToList();
        Assert.Contains(connects, c => c == (Ductwork.Gid("SA main/out"), Ductwork.Gid("SA elbow/a")));
        Assert.Contains(connects, c => c == (Ductwork.Gid("SA elbow/b"), Ductwork.Gid("SA riser/in")));
        // The run is written under its own GlobalId, its Tag the file's, in the system with the file's GlobalId.
        var duct = ifc.OfType("IFCDUCTSEGMENT").Single(d => StepFile.Decode((string)d[0]!) == ids["main"]);
        Assert.Equal("D-101", StepFile.Decode((string)duct[7]!));
        Assert.Contains(ifc.OfType("IFCDISTRIBUTIONSYSTEM"), s => StepFile.Decode((string)s[0]!) == ids["system"]);

        // Rerouted as any run: its end moved, it stays a run of its system.
        f.Run("mep.setRunPoints", new JsonObject { ["id"] = ids["main"], ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(2, 0), new JsonArray(2, 1)) });
        var line = Runs.Centreline(f.Model, f.Model.Get(ids["main"])!, Runs.SettingOf(f.Model, f.Model.Get(ids["main"])!), out _);
        Assert.Equal(5.6, line[^1].Z, 6);
        Assert.Equal(1.0, line[^1].Y, 6);
    }

    [Fact]
    public void A_body_is_read_round_or_rectangular_from_its_triangles_the_axis_of_a_box_toward_what_it_joins()
    {
        // A short box, 0.3 along x and 0.28×0.28 across: too short to tell alone; toward a neighbour beyond x it runs along x.
        Vec3[] c = [new(0, 0, 0), new(0.3, 0, 0), new(0.3, 0.28, 0), new(0, 0.28, 0), new(0, 0, 0.28), new(0.3, 0, 0.28), new(0.3, 0.28, 0.28), new(0, 0.28, 0.28)];
        int[][] quads = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]];
        var tris = quads.SelectMany(q => new[] { (c[q[0]], c[q[1]], c[q[2]]), (c[q[0]], c[q[2]], c[q[3]]) }).ToList();
        Assert.Contains("too short", RunConversion.Read(tris, []).Problem);
        var read = RunConversion.Read(tris, [new Vec3(1, 0.14, 0.14)]);
        Assert.Null(read.Problem);
        Assert.Equal(0.14, read.A.Y, 9); Assert.Equal(0.14, read.A.Z, 9);
        Assert.Equal(0.3, Math.Abs(read.B.X - read.A.X), 9);
        Assert.Equal(0.28, read.Section!.Width, 9);
        // A Lapin tube read back: its diameter, its ends.
        var tube = Pipes.Tube(new Vec3(1, 2, 3), new Vec3(1, 2, 4.5), 0.08)!;
        var t = Measure.Triangles(tube).Select(x => (tube.Vertices[x.A], tube.Vertices[x.B], tube.Vertices[x.C])).ToList();
        var r = RunConversion.Read(t, []);
        Assert.Equal("round", r.Section!.Shape);
        Assert.Equal(0.16, r.Section.Diameter, 6);
        Assert.Equal(1.5, (r.B - r.A).Length, 6);
        Assert.Equal(1.0, r.A.X, 6); Assert.Equal(2.0, r.A.Y, 6);
    }

    static (Vec3 Lo, Vec3 Hi) Box(MepFixture f, string id)
    {
        var v = RunConversion.Triangles(f.Session.Geometry(id)).SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
        return (new(v.Min(p => p.X), v.Min(p => p.Y), v.Min(p => p.Z)), new(v.Max(p => p.X), v.Max(p => p.Y), v.Max(p => p.Z)));
    }

    sealed class Tol(double eps) : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) <= eps;
        public int GetHashCode(double v) => 0;
    }

    [Fact]
    public void A_cable_converted_keeps_the_circuits_its_file_assigns_it_to_with_their_globalids()
    {
        // Decision 3700: two cables in one electrical system, the first carrying a lighting and a power circuit, the second the power one.
        var x = new Ductwork();
        var a = x.Round("IFCCABLESEGMENT", "W1", new(0, 0, 4.0), new(4, 0, 4.0), 0.02);
        var b = x.Round("IFCCABLESEGMENT", "W2", new(4, 0, 4.0), new(8, 0, 4.0), 0.02);
        var system = x.System("Kitchen", "ELECTRICAL", "W1", "W2");
        var lights = x.Circuit("Kitchen lights", "LIGHTING", "Kitchen", "W1");
        var oven = x.Circuit("Oven", "ELECTRICAL", "Kitchen", "W1", "W2");
        var path = x.Bytes(_dir);
        var f = new MepFixture();
        IfcImport.Run(f.Session, path, new IfcImportOptions(), out _);
        var r = f.Run("mep.convertToRuns", new JsonObject())!;
        Assert.Equal(2, (int)r["count"]!);
        var rec = f.Model.Get(lights)!;
        Assert.Equal(Circuits.Class, rec.Class);
        Assert.Equal("Kitchen lights", rec.Name);
        Assert.Equal(ElectricalCalc.Lighting, rec.Str("use"));
        Assert.Equal(system, rec.Str("systemId"));
        Assert.Equal("Oven", f.Model.Get(oven)!.Name);
        Assert.Equal(new[] { lights, oven }.Order(StringComparer.Ordinal), Circuits.Listed(f.Model.Get(a)!).Order(StringComparer.Ordinal));
        Assert.Equal([oven], Circuits.Listed(f.Model.Get(b)!));
        // Written back: the same GlobalIds.
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "cables.ifc");
        var ids = StepFile.Read(ms.ToArray()).OfType("IFCDISTRIBUTIONCIRCUIT").Select(c => StepFile.Decode((string)c[0]!)).ToList();
        Assert.Contains(lights, ids);
        Assert.Contains(oven, ids);
    }
}
