using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Scan;
using Xunit.Abstractions;
using static Lapin.Engine.Tests.ScanDetectTests;

namespace Lapin.Engine.Tests;

/// <summary>
/// Scan to BIM, stage S2 (docs/plan-scan-to-bim.md, algorithm 5): doors, windows and bare openings found as holes in the walls'
/// faces and accepted through the architecture module's own commands. The room of <see cref="ScanDetectTests"/> (interior 4 × 5 m,
/// walls 20 cm, 2.70 m high, noise σ = 3 mm) scanned with three holes through its walls, their reveals scanned too:
/// <list type="bullet">
/// <item>a door 900 × 2100 in the wall at y = 0, from x = 0.6, its frame (10 cm wide) 6 cm into the wall from the room;</item>
/// <item>a window 1200 × 1500 in the wall at x = 4, sill 900, from y = 1.5, its frame (12 cm) 12 cm in; its glass not scanned;</item>
/// <item>a bare opening 800 × 2000 in the wall at y = 5, from x = 2.2: its reveals only.</item>
/// </list>
/// Measured within 2 cm, told apart, accepted in one undo step on the right walls (in the same batch as their walls, or on walls
/// already made), refused while their wall is only a candidate.
/// </summary>
public class ScanOpeningsTests(ITestOutputHelper output)
{
    static ScanOpeningsTests() => PointCloudSamples.UseOwnCache();

    internal record Box(double X0, double X1, double Y0, double Y1, double Z0, double Z1)
    {
        public bool In(double x, double y, double z) => x > X0 && x < X1 && y > Y0 && y < Y1 && z > Z0 && z < Z1;
    }

    // The holes through the walls (their boxes across the whole thickness).
    internal static readonly Box DoorHole = new(0.6, 1.5, -T - 0.05, 0.05, -1, 2.1);
    internal static readonly Box WindowHole = new(4 - 0.05, 4 + T + 0.05, 1.5, 2.7, 0.9, 2.4);
    internal static readonly Box BareHole = new(2.2, 3.0, 5 - 0.05, 5 + T + 0.05, -1, 2.0);

    /// <summary>The room of <see cref="ScanDetectTests"/> with a door, a window and a bare opening (their reveals and frames scanned).</summary>
    internal static List<(double X, double Y, double Z)> RoomWithOpenings(int seed = 21, double density = 2500, bool outside = true)
    {
        var r = new Random(seed);
        var o = new List<(double, double, double)>();
        bool Hole(double x, double y, double z) => DoorHole.In(x, y, z) || WindowHole.In(x, y, z) || BareHole.In(x, y, z);
        // The walls' interior faces, the floor and the ceiling.
        Patch(o, r, (0, 0, 0), (0, 5, 0), (0, 0, H), density, Hole);
        Patch(o, r, (4, 0, 0), (0, 5, 0), (0, 0, H), density, Hole);
        Patch(o, r, (0, 0, 0), (4, 0, 0), (0, 0, H), density, Hole);
        Patch(o, r, (0, 5, 0), (4, 0, 0), (0, 0, H), density, Hole);
        Patch(o, r, (0, 0, 0), (4, 0, 0), (0, 5, 0), density);
        Patch(o, r, (0, 0, H), (4, 0, 0), (0, 5, 0), density);
        if (outside)
        {
            Patch(o, r, (-T, -T, -0.3), (0, 5 + 2 * T, 0), (0, 0, H + 0.6), density, Hole);
            Patch(o, r, (4 + T, -T, -0.3), (0, 5 + 2 * T, 0), (0, 0, H + 0.6), density, Hole);
            Patch(o, r, (-T, -T, -0.3), (4 + 2 * T, 0, 0), (0, 0, H + 0.6), density, Hole);
            Patch(o, r, (-T, 5 + T, -0.3), (4 + 2 * T, 0, 0), (0, 0, H + 0.6), density, Hole);
        }
        // The door's reveals (its sides and head across the wall) and its frame, 10 cm wide, 6 cm in from the room.
        Patch(o, r, (0.6, -T, 0), (0, T, 0), (0, 0, 2.1), density);
        Patch(o, r, (1.5, -T, 0), (0, T, 0), (0, 0, 2.1), density);
        Patch(o, r, (0.6, -T, 2.1), (0.9, 0, 0), (0, T, 0), density);
        Patch(o, r, (0.6, -0.06, 0), (0.1, 0, 0), (0, 0, 2.1), density);
        Patch(o, r, (1.4, -0.06, 0), (0.1, 0, 0), (0, 0, 2.1), density);
        Patch(o, r, (0.7, -0.06, 2.0), (0.7, 0, 0), (0, 0, 0.1), density);
        // The window's reveals (sides, head and sill) and its frame, 12 cm wide, 12 cm in; its glass not scanned.
        Patch(o, r, (4, 1.5, 0.9), (T, 0, 0), (0, 0, 1.5), density);
        Patch(o, r, (4, 2.7, 0.9), (T, 0, 0), (0, 0, 1.5), density);
        Patch(o, r, (4, 1.5, 2.4), (T, 0, 0), (0, 1.2, 0), density);
        Patch(o, r, (4, 1.5, 0.9), (T, 0, 0), (0, 1.2, 0), density);
        Patch(o, r, (4.12, 1.5, 0.9), (0, 0.12, 0), (0, 0, 1.5), density);
        Patch(o, r, (4.12, 2.58, 0.9), (0, 0.12, 0), (0, 0, 1.5), density);
        Patch(o, r, (4.12, 1.62, 0.9), (0, 0.96, 0), (0, 0, 0.12), density);
        Patch(o, r, (4.12, 1.62, 2.28), (0, 0.96, 0), (0, 0, 0.12), density);
        // The bare opening's reveals only.
        Patch(o, r, (2.2, 5, 0), (0, T, 0), (0, 0, 2.0), density);
        Patch(o, r, (3.0, 5, 0), (0, T, 0), (0, 0, 2.0), density);
        Patch(o, r, (2.2, 5, 2.0), (0.8, 0, 0), (0, T, 0), density);
        return o;
    }

    /// <summary>An opening's middle in plan, from its wall's axis and its place along it.</summary>
    static (double X, double Y) Middle(ScanDetect.Wall w, ScanDetect.Opening x)
    {
        var l = w.Length;
        return (w.A.X + (w.B.X - w.A.X) / l * x.Along, w.A.Y + (w.B.Y - w.A.Y) / l * x.Along);
    }

    void Show(ScanDetect.Result r)
    {
        foreach (var x in r.Openings)
        {
            var (mx, my) = Middle(r.Walls[x.Wall], x);
            output.WriteLine($"{x.Kind} at ({mx:0.000}, {my:0.000}) w={x.Width:0.000} h={x.Height:0.000} sill={x.Sill:0.000} frame={x.FrameFromInterior:0.000} reveal={x.Reveal:0.000} " +
                $"cover {x.FrameCover}/{x.LeafCover} conf={x.Confidence} fit p95={x.P95:0.0000} both={x.BothFaces} {string.Join(" ", x.Notes)}");
        }
    }

    [Fact]
    public void A_door_a_window_and_a_bare_opening_are_measured_within_two_centimetres()
    {
        var pts = RoomWithOpenings();
        var r = ScanDetect.Run(Floats(pts), pts.Count, new ScanDetect.Options { Openings = true });
        foreach (var w in r.Walls) output.WriteLine($"wall {w.A} → {w.B} t={w.Thickness:0.000} single={w.Single}");
        Show(r);
        // The walls are still found, each 20 cm thick: what the scanner saw through the holes is not taken for air between faces.
        Assert.Equal(4, r.Walls.Count);
        Assert.All(r.Walls, w => Assert.Equal(T, w.Thickness!.Value, 0.01));
        Assert.Equal(3, r.Openings.Count);

        var door = Assert.Single(r.Openings, x => x.Kind == "door");
        var (dx, dy) = Middle(r.Walls[door.Wall], door);
        Assert.Equal(1.05, dx, 0.02);
        Assert.Equal(-T / 2, dy, 0.02);
        Assert.Equal(0.9, door.Width, 0.02);
        Assert.Equal(2.1, door.Height, 0.02);
        Assert.Equal(0, door.Sill, 0.02);
        Assert.True(door.Floor && door.BothFaces);
        Assert.Equal(0.06, door.FrameFromInterior!.Value, 0.02);
        Assert.Equal(T, door.Reveal!.Value, 0.02);

        var window = Assert.Single(r.Openings, x => x.Kind == "window");
        var (wx, wy) = Middle(r.Walls[window.Wall], window);
        Assert.Equal(4 + T / 2, wx, 0.02);
        Assert.Equal(2.1, wy, 0.02);
        Assert.Equal(1.2, window.Width, 0.02);
        Assert.Equal(1.5, window.Height, 0.02);
        Assert.Equal(0.9, window.Sill, 0.02);
        Assert.False(window.Floor);
        Assert.Equal(0.12, window.FrameFromInterior!.Value, 0.02);

        var bare = Assert.Single(r.Openings, x => x.Kind == "opening");
        var (bx, by) = Middle(r.Walls[bare.Wall], bare);
        Assert.Equal(2.6, bx, 0.02);
        Assert.Equal(5 + T / 2, by, 0.02);
        Assert.Equal(0.8, bare.Width, 0.02);
        Assert.Equal(2.0, bare.Height, 0.02);
        Assert.Null(bare.FrameOffset);
        Assert.All(r.Openings, x => Assert.True(x.Confidence >= 0.7, $"{x.Kind} confidence {x.Confidence}"));
        Assert.All(r.Openings, x => Assert.True(x.P95 <= 0.02, $"{x.Kind} fit {x.P95}"));
    }

    // ---- The commands ----

    static Fixture F() => new(new ArchitectureModule(), new ScanModule());

    static List<JsonObject> Detect(Fixture f, params string[] kinds) =>
        [.. ((JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray([.. kinds.Select(k => (JsonNode)k)]) })!)["candidates"]!.AsArray().Select(x => (JsonObject)x!)];

    static JsonArray Ids(IEnumerable<JsonObject> cands) => new([.. cands.Select(c => (JsonNode)(string)c["id"]!)]);

    /// <summary>The wall an opening element (a door's or window's opening, or a bare one) voids.</summary>
    static Entity WallOfOpening(Fixture f, string openingId) => f.Model.RelatingOf(openingId, IfcClass.RelVoidsElement)!;

    static Entity OpeningOfFill(Fixture f, string fillId) => f.Model.RelatingOf(fillId, IfcClass.RelFillsElement)!;

    /// <summary>A wall's axis as (along y?, offset): x = c for a wall along y, y = c for one along x.</summary>
    static (bool AlongY, double C) AxisOf(Entity w)
    {
        var s = w.Attrs["start"]!.AsArray().Select(v => D(v)).ToArray();
        var e = w.Attrs["end"]!.AsArray().Select(v => D(v)).ToArray();
        var alongY = Math.Abs(e[1] - s[1]) > Math.Abs(e[0] - s[0]);
        return (alongY, alongY ? (s[0] + e[0]) / 2 : (s[1] + e[1]) / 2);
    }

    [Fact]
    public void Doors_windows_and_openings_are_accepted_with_their_walls_in_one_undo_step()
    {
        var f = F();
        f.Type("Brick 200", ("Brick", 0.2, true));
        var doorType = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = JoinerySpecs.Door.ToJson() })!["id"]!;
        Link(f, RoomWithOpenings(), "room.ply");

        // Walls and slabs only by default: the openings when asked.
        var plain = Detect(f, "wall", "slab");
        Assert.DoesNotContain(plain, c => (string?)c["kind"] is "door" or "window" or "opening");
        var cands = Detect(f, "wall", "door", "window", "opening");
        foreach (var c in cands) output.WriteLine(c.ToJsonString());
        var walls = cands.Where(c => (string?)c["kind"] == "wall").ToList();
        Assert.Equal(4, walls.Count);
        var door = Assert.Single(cands, c => (string?)c["kind"] == "door");
        var window = Assert.Single(cands, c => (string?)c["kind"] == "window");
        var bare = Assert.Single(cands, c => (string?)c["kind"] == "opening");
        Assert.Equal(0.9, D(door["width"]), 0.02);
        Assert.Equal(2.1, D(door["height"]), 0.02);
        Assert.Equal(1.2, D(window["width"]), 0.02);
        Assert.Equal(0.9, D(window["sill"]), 0.02);
        Assert.Null(door["host"]);
        Assert.All(new[] { door, window, bare }, c => Assert.Equal("ok", (string?)c["deviation"]!["verdict"]));
        // Each names its wall among the candidates.
        Assert.Contains(walls, w => (string?)w["id"] == (string?)door["wall"]);

        // The preview: a box through its wall, its width along it and the wall's thickness across.
        var pv = (JsonObject)f.Session.Query("scan.preview", new JsonObject { ["candidates"] = Ids([door]) })!;
        var item = pv["items"]![0]!;
        var outline = item["outline"]!.AsArray().Select(p => (X: D(p![0]), Y: D(p[1]))).ToList();
        Assert.Equal(4, outline.Count);
        Assert.Equal(0.9, outline.Max(p => p.X) - outline.Min(p => p.X), 0.02);
        Assert.Equal(T, outline.Max(p => p.Y) - outline.Min(p => p.Y), 0.01);
        Assert.Equal(2.1, D(item["height"]), 0.02);

        // An opening whose wall is still a candidate is refused alone.
        var ex = Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = Ids([door]) }));
        Assert.Contains("accept the wall first", ex.Message);
        Assert.Empty(f.Model.OfClass(IfcClass.Door));

        // With its walls in the same batch (listed after them or before: the walls are made first), one undo step.
        var r = (JsonObject)f.Run("scan.accept", new JsonObject { ["candidates"] = Ids([door, window, bare, .. walls]), ["createTypes"] = true })!;
        output.WriteLine(r.ToJsonString());
        Assert.Equal(4, f.Model.OfClass(IfcClass.Wall).Count());
        var d = Assert.Single(f.Model.OfClass(IfcClass.Door));
        var w = Assert.Single(f.Model.OfClass(IfcClass.Window));
        // The door in the wall at y = 0 (axis y = −0.10), of the project's 900 × 2100 type (within the tolerance: no size of its own).
        var dw = WallOfOpening(f, OpeningOfFill(f, d.Id).Id);
        Assert.Equal((false, -T / 2), (AxisOf(dw).AlongY, Math.Round(AxisOf(dw).C, 2)));
        Assert.Equal(doorType, f.Model.RelatingOf(d.Id, IfcClass.RelDefinesByType)!.Id);
        Assert.Null(d.NumOrNull("width"));
        var dop = OpeningOfFill(f, d.Id);
        Assert.Equal(0, dop.Num("sill"), 0.001);
        // Its middle 1.05 m along x: the wall's start at its exterior corner (x = −0.20, or 4.20 drawn the other way).
        var ws = dw.Attrs["start"]!.AsArray().Select(v => D(v)).ToArray();
        Assert.Equal(1.05, ws[0] + Math.Sign(1.05 - ws[0]) * dop.Num("along"), 0.02);
        // Its frame where it was scanned: 6 cm in from the room, 4 cm towards the interior from the wall's middle.
        Assert.Equal("centre", (string?)d.Attrs["position"]!["from"]);
        Assert.Equal(0.04, D(d.Attrs["position"]!["distance"]), 0.02);
        // The window in the wall at x = 4 (axis x = 4.10), of a type made at its size, its sill at 900.
        var wwall = WallOfOpening(f, OpeningOfFill(f, w.Id).Id);
        Assert.Equal((true, 4 + T / 2), (AxisOf(wwall).AlongY, Math.Round(AxisOf(wwall).C, 2)));
        var wtype = f.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)!;
        Assert.StartsWith("Scanned window", wtype.Name);
        var wspec = JoinerySpec.From(wtype.Attrs["spec"])!;
        Assert.Equal(1.2, wspec.Width, 0.02);
        Assert.Equal(1.5, wspec.Height, 0.02);
        Assert.Equal(0.9, OpeningOfFill(f, w.Id).Num("sill"), 0.02);
        // The bare opening: an opening alone in the wall at y = 5, 800 × 2000.
        var lone = f.Model.OfClass(IfcClass.OpeningElement).Single(o => f.Model.RelatedOf(o.Id, IfcClass.RelFillsElement).FirstOrDefault() == null);
        Assert.Equal((false, 5 + T / 2), (AxisOf(WallOfOpening(f, lone.Id)).AlongY, Math.Round(AxisOf(WallOfOpening(f, lone.Id)).C, 2)));
        Assert.Equal(0.8, lone.Num("width"), 0.02);
        Assert.Equal(2.0, lone.Num("height"), 0.02);
        // Every element measured against the scan.
        var els = r["elements"]!.AsArray().Select(x => (JsonObject)x!).ToList();
        Assert.Equal(7, els.Count);
        Assert.All(els, e => Assert.NotNull(e["deviation"]));
        Assert.Equal(d.Id, (string?)els.Single(e => (string?)e["kind"] == "door")["id"]);

        // The walls still measure within the tolerance: the doors, windows and openings took the reveals' and frames' points.
        var dev = (JsonObject)f.Session.Query("scan.deviation", new JsonObject { ["ids"] = new JsonArray([.. f.Model.OfClass(IfcClass.Wall).Select(x => (JsonNode)x.Id)]) })!;
        foreach (var e in dev["elements"]!.AsArray()) output.WriteLine($"wall p95 {e!["p95"]} median {e["median"]} {e["verdict"]}");

        // One undo step takes them all away.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(IfcClass.Wall));
        Assert.Empty(f.Model.OfClass(IfcClass.Door));
        Assert.Empty(f.Model.OfClass(IfcClass.Window));
        Assert.Empty(f.Model.OfClass(IfcClass.OpeningElement));
    }

    [Fact]
    public void Openings_go_into_walls_accepted_before_and_into_the_model_s_own_walls()
    {
        var f = F();
        f.Type("Brick 200", ("Brick", 0.2, true));
        Link(f, RoomWithOpenings(seed: 4), "room.ply");
        var cands = Detect(f, "wall", "door", "window", "opening");
        var walls = cands.Where(c => (string?)c["kind"] == "wall").ToList();
        f.Run("scan.accept", new JsonObject { ["candidates"] = Ids(walls) });
        // Accepted before: the door goes into its wall, made from its candidate.
        var door = cands.Single(c => (string?)c["kind"] == "door");
        f.Run("scan.accept", new JsonObject { ["candidates"] = Ids([door]), ["createTypes"] = true });
        var d = Assert.Single(f.Model.OfClass(IfcClass.Door));
        Assert.Equal((false, -T / 2), (AxisOf(WallOfOpening(f, OpeningOfFill(f, d.Id).Id)).AlongY, Math.Round(AxisOf(WallOfOpening(f, OpeningOfFill(f, d.Id).Id)).C, 2)));
        Assert.StartsWith("Scanned door", f.Model.RelatingOf(d.Id, IfcClass.RelDefinesByType)!.Name);

        // Detected again for its openings only: no wall listed, each names the model's wall it lies in, and goes into it.
        var again = Detect(f, "window", "opening");
        Assert.DoesNotContain(again, c => (string?)c["kind"] is "wall" or "door");
        Assert.Equal(2, again.Count);
        var wallIds = f.Model.OfClass(IfcClass.Wall).Select(x => x.Id).ToHashSet();
        Assert.All(again, c => Assert.Contains((string?)c["host"] ?? "", wallIds));
        // A bare opening may be made a window, and a window a bare opening (the person decides).
        var bare = again.Single(c => (string?)c["kind"] == "opening");
        var window = again.Single(c => (string?)c["kind"] == "window");
        f.Run("scan.accept", new JsonObject
        {
            ["candidates"] = Ids(again),
            ["overrides"] = new JsonObject { [(string)window["id"]!] = new JsonObject { ["kind"] = "opening" } },
        });
        Assert.Empty(f.Model.OfClass(IfcClass.Window));
        // The door's opening, and two bare ones.
        Assert.Equal(3, f.Model.OfClass(IfcClass.OpeningElement).Count());
        Assert.Equal(2, f.Model.OfClass(IfcClass.OpeningElement).Count(o => f.Model.RelatedOf(o.Id, IfcClass.RelFillsElement).FirstOrDefault() == null));
        // Each accepted once.
        Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = Ids([bare]) }));
    }

    [Fact]
    public void The_same_points_give_the_same_openings()
    {
        var pts = RoomWithOpenings(seed: 9);
        var a = ScanDetect.Run(Floats(pts), pts.Count, new ScanDetect.Options { Openings = true });
        var b = ScanDetect.Run(Floats(pts), pts.Count, new ScanDetect.Options { Openings = true });
        Assert.Equal(a.Openings.Select(x => (x.Wall, x.Kind, x.Along, x.Width, x.Height, x.Sill)), b.Openings.Select(x => (x.Wall, x.Kind, x.Along, x.Width, x.Height, x.Sill)));
        Assert.Equal(3, a.Openings.Count);
    }

    [Fact]
    public void A_room_seen_from_inside_has_its_openings_too()
    {
        var pts = RoomWithOpenings(outside: false);
        var r = ScanDetect.Run(Floats(pts), pts.Count, new ScanDetect.Options { Openings = true });
        foreach (var w in r.Walls) output.WriteLine($"wall {w.A} → {w.B} single={w.Single}");
        Show(r);
        Assert.Equal(4, r.Walls.Count);
        Assert.Equal(["door", "opening", "window"], r.Openings.Select(x => x.Kind).Order());
        Assert.All(r.Openings, x => Assert.False(x.BothFaces));
        var window = r.Openings.Single(x => x.Kind == "window");
        Assert.Equal(1.2, window.Width, 0.02);
        Assert.Equal(0.9, window.Sill, 0.02);
        // The reveals give the wall's thickness the face alone cannot.
        Assert.Equal(T, window.Reveal!.Value, 0.02);
        Assert.Contains(window.Notes, n => n.Contains("seen from one side"));
    }

    /// <summary>Rosedown's dining room (CC0, docs/plan-scan-to-bim.md S0): its openings found in a time like its walls', each of a plausible size.</summary>
    [Fact]
    public void Rosedown_s_dining_room_gives_plausible_openings()
    {
        if (Thinned("rosedown/dining-room.laz") is not { } scan) { output.WriteLine($"No {Data}/rosedown/dining-room.laz: skipped."); return; }
        var r = ScanDetect.Run(scan.Xyz, scan.Count, new ScanDetect.Options { Openings = true });
        output.WriteLine($"{r.Walls.Count} walls, {r.Openings.Count} openings, {r.Seconds:0.0} s");
        Show(r);
        Assert.InRange(r.Openings.Count, 0, 80);
        Assert.All(r.Openings, x =>
        {
            Assert.InRange(x.Width, 0.25, r.Walls[x.Wall].Length);
            Assert.InRange(x.Height, 0.25, r.Walls[x.Wall].Height + 0.01);
            Assert.InRange(x.Sill, -0.01, r.Walls[x.Wall].Height);
        });
        Assert.True(r.Seconds < 120, $"{r.Seconds} s");
    }
}
