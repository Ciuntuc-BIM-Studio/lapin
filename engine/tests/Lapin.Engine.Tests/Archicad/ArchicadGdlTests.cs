using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Doors and windows by their GDL parameters (decision 973; fixtures/gdl-joinery, recorded on 02.12.2026 from Archicad 29 in demo mode
/// through Tapir 2.0.1): two walls (one flipped) with Archicad's standard "Window" and "Door". Windows: Side Hung (no handle), Tilt-Turn
/// with a handle, Fixed Glass, Top Hung, Side Hung Mirrored with a handle. Doors: one as placed, one reflected, one opening the other way
/// (oSide), and two more on the other wall. Each comes native, opening the way Archicad's does, with the hand Archicad's plan swing shows.
/// </summary>
public sealed class ArchicadGdlTests(ITestOutputHelper output)
{
    static (Fixture F, JsonObject R, ArchicadAnswers A) Receive()
    {
        var a = ArchicadAnswers.Load("gdl-joinery");
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new ArchicadModule(a.Transport()));
        return (f, (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!, a);
    }

    static (JsonObject Details, JoinerySpec Spec) Of(Fixture f, ArchicadAnswers a, Entity e)
    {
        var guid = (string)((JsonObject)e.Attrs[ArchicadReceive.Key]!)["guid"]!;
        return (a.DetailsOf(guid), JoinerySpec.From(f.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!);
    }

    [Fact]
    public void Doors_and_windows_open_as_their_GDL_parameters_say()
    {
        var (f, r, a) = Receive();
        var fills = f.Model.Entities.Where(e => e.Class is IfcClass.Window or IfcClass.Door).ToList();
        Assert.Equal(10, fills.Count);
        Assert.All(fills, e => Assert.Equal("native", (string?)((JsonObject)e.Attrs[ArchicadReceive.Key]!)["recognition"]));
        var seen = new List<string>();
        foreach (var e in fills)
        {
            var (d, s) = Of(f, a, e);
            var op = s.Panels.Single().Operation;
            var line = $"{e.Class} at {d["centerOffset"]} oSide={d["oSide"]} reflected={d["reflected"]}: {op}, handle {s.Hardware?.Handle ?? "auto"}, flipped {e.Bool("flipSide")}";
            output.WriteLine(line);
            seen.Add(line);
            // Opening towards the wall's right (oSide false) is placed flipped; towards its left, as it is.
            Assert.Equal(!(bool)d["oSide"]!, e.Bool("flipSide"));
        }
        // The windows on the second wall: Tilt-Turn with a handle, Fixed Glass, Top Hung, Side Hung Mirrored (the other hand) with a handle.
        Assert.Contains(seen, l => l.StartsWith("IfcWindow at 2 ") && l.Contains(": side-right, handle none"));
        Assert.Contains(seen, l => l.StartsWith("IfcWindow at 0.9 ") && l.Contains(": tilt-turn-right, handle auto"));
        Assert.Contains(seen, l => l.StartsWith("IfcWindow at 3.7 ") && l.Contains(": fixed, handle none"));
        Assert.Contains(seen, l => l.StartsWith("IfcWindow at 4.8 ") && l.Contains(": top-hung, handle none"));
        Assert.Contains(seen, l => l.StartsWith("IfcWindow at 7.3 ") && l.Contains(": side-left, handle auto"));
        // Doors (Archicad's plan swing, measured): as placed, hinged at the wall's start, opening to its right: Lapin's right hand;
        // reflected: the left; opening to the wall's left (oSide), hinged at its end: still the right.
        Assert.Contains(seen, l => l.StartsWith("IfcDoor at 4 ") && l.Contains("reflected=true: swing-left"));
        Assert.Equal(4, seen.Count(l => l.StartsWith("IfcDoor") && l.Contains(": swing-right, handle none")));
        // Each part where Archicad's is.
        foreach (var c in ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().Where(c => (string?)c["class"] is IfcClass.Window or IfcClass.Door))
            Assert.True((bool)c["pass"]! && (double)c["boxMm"]! <= 1, c.ToJsonString());
        // The GDL parameters kept among its properties.
        var gdl = (JsonObject)fills[0].Attrs["properties"]!["GDL"]!;
        Assert.NotNull(gdl["ac_OpeningSide"]);
    }

    [Fact]
    public void The_GDL_words_become_the_configurator_s_operations()
    {
        JsonObject G(string op, string side = "L", string key = "gs_optype_01") => new() { [key] = op, ["ac_OpeningSide"] = side };
        Assert.Equal("side-right", ArchicadGdl.Operation(G("Side Hung"), false));
        Assert.Equal("side-left", ArchicadGdl.Operation(G("Side Hung Mirrored", "R"), false));
        Assert.Equal("tilt-turn-right", ArchicadGdl.Operation(G("Tilt-Turn"), false));
        Assert.Equal("fixed", ArchicadGdl.Operation(G("Fixed Glass", ""), false));
        Assert.Null(ArchicadGdl.Operation(G("Fixed Sash", ""), false));
        Assert.Null(ArchicadGdl.Operation(G("Double Sash"), false));
        Assert.Equal("top-hung", ArchicadGdl.Operation(G("Top Hung", ""), false));
        Assert.Equal("bottom-hung", ArchicadGdl.Operation(G("Bottom Hung", ""), false));
        Assert.Equal("pivot-horizontal", ArchicadGdl.Operation(G("Reversible Horizontal", ""), false));
        Assert.Equal("pivot-vertical", ArchicadGdl.Operation(G("Reversible"), false));
        Assert.Equal("sliding-vertical", ArchicadGdl.Operation(G("Double Hung", ""), false));
        Assert.Equal("sliding-right", ArchicadGdl.Operation(G("Sliding"), false));
        Assert.Equal("swing-right", ArchicadGdl.Operation(G("Side Hung", "L", "gs_leaf_optype"), true));
        Assert.Equal("swing-left", ArchicadGdl.Operation(G("Side Hung", "R", "gs_leaf_optype"), true));
        Assert.Equal("double-acting-right", ArchicadGdl.Operation(G("Double Acting", "L", "gs_leaf_optype"), true));
        Assert.False(ArchicadGdl.Handle(new JsonObject { ["gs_handle_type"] = "None" }, true));
        Assert.True(ArchicadGdl.Handle(new JsonObject { ["gs_handle_type"] = "Handle 3" }, true));
        Assert.True(ArchicadGdl.Handle(new JsonObject { ["gs_window_handle"] = true }, false));
        Assert.Null(ArchicadGdl.Handle(new JsonObject(), false));
    }
}
