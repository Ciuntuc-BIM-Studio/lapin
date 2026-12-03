using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Decision 1018: piles. A pile is an IfcPile of an IfcPileType (its section, length, kind, how it is made, a bell), its top
/// under the footing it carries (worked out on every ask), else from its storey; a pile cap is a pad footing PILE_CAP on n × m
/// piles, one step to undo; quantities as Qto_PileBaseQuantities; IFC as IfcPile with PredefinedType and ConstructionType, a round
/// one's body an IfcCircleProfileDef extruded; read back natively from Lapin's intent.
/// </summary>
public class PileTests
{
    static Fixture Make() => new(new ArchitectureModule(), new StructureModule(), new Lapin.Drafting.DraftingModule());

    static double Elevation(Fixture f) => f.Model.Get(f.Storey)!.Num("elevation");

    static string PileType(Fixture f, JsonObject? more = null)
    {
        var a = new JsonObject { ["name"] = "P60", ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.6, ["depth"] = 0.6 }, ["length"] = 12, ["predefinedType"] = "BORED", ["construction"] = "CAST_IN_PLACE" };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("structure.createPileType", a)!["id"]!;
    }

    static double Q(Fixture f, string id, string set, string name, string? part = null) =>
        f.Session.Quantities(id).Single(s => s.Name == set && s.Part == part).Quantities.Single(q => q.Name == name).Value;

    [Fact]
    public void A_pile_clicked_under_a_pad_carries_it_its_head_into_the_pad()
    {
        var f = Make();
        var padType = (string)f.Run("structure.createPadType", new JsonObject { ["steps"] = new JsonArray(new JsonObject { ["length"] = 1.5, ["width"] = 1.5, ["height"] = 0.6 }), ["bottom"] = -1.0 })!["id"]!;
        var pad = (string)f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = padType, ["x"] = 3, ["y"] = 2 })!["id"]!;
        var type = PileType(f);
        var pile = (string)f.Run("structure.addPile", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 3, ["y"] = 2 })!["id"]!;
        var e = f.Model.Get(pile)!;
        Assert.Equal(IfcClass.Pile, e.Class);
        Assert.Equal("BORED", e.PredefinedType);
        Assert.Equal(pad, e.Str(Piles.CapKey));

        // Its top 50 mm into the pad (NP 123 9.4.4.1, a pinned head), whose bottom is 1 m under the storey; its toe 12 m down.
        var bottom = Elevation(f) - 1.0;
        var level = Piles.Level(e, f.Model);
        Assert.Equal("cap", level.Rule);
        Assert.Equal(bottom + 0.05, level.Top, 9);
        var (min, max) = f.Bounds(pile);
        Assert.Equal(bottom + 0.05, max.Z, 6);
        Assert.Equal(bottom + 0.05 - 12, min.Z, 6);
        Assert.Equal(0.6, max.X - min.X, 2);

        // The pad moves up: the pile follows (its level is never stored).
        f.Run("structure.setPadLevel", new JsonObject { ["id"] = pad, ["top"] = Elevation(f) });
        Assert.Equal(Elevation(f) - 0.6 + 0.05, Piles.Level(f.Model.Get(pile)!, f.Model).Top, 9);

        // Quantities: its length, its true section, its gross volume worked out, its net from its body (the chords' circle).
        Assert.Equal(12, Q(f, pile, "Qto_PileBaseQuantities", "Length"), 9);
        Assert.Equal(Math.PI * 0.09, Q(f, pile, "Qto_PileBaseQuantities", "CrossSectionArea"), 9);
        Assert.Equal(Math.PI * 0.09 * 12, Q(f, pile, "Qto_PileBaseQuantities", "GrossVolume"), 9);
        Assert.Equal(Math.PI * 0.6 * 12, Q(f, pile, "Qto_PileBaseQuantities", "OuterSurfaceArea"), 9);
        Assert.InRange(Q(f, pile, "Qto_PileBaseQuantities", "NetVolume") / (Math.PI * 0.09 * 12), 0.99, 1.0);

        // The pad is cut round the pile's head (a pile cuts before a footing): it loses the head's 50 mm.
        var padVolume = f.Session.Geometry(pad)!.Parts.Sum(p => Measure.Volume(p.Solid));
        Assert.InRange(1.5 * 1.5 * 0.6 - padVolume, Math.PI * 0.09 * 0.05 * 0.99, Math.PI * 0.09 * 0.05 * 1.001);

        // In plan: its outline, crossed, as a pile's symbol.
        var plan = f.Session.Geometry(pile)!.Plan!;
        Assert.Single(plan, p => p.Kind == "outline");
        Assert.Equal(2, plan.Count(p => p.Kind == "symbol"));
    }

    [Fact]
    public void A_pile_under_nothing_hangs_from_its_storey_by_its_offset()
    {
        var f = Make();
        var type = PileType(f, new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["length"] = 8, ["predefinedType"] = "DRIVEN", ["construction"] = "PRECAST_CONCRETE" });
        var pile = (string)f.Run("structure.addPile", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["topOffset"] = -1.2, ["rotation"] = 30 })!["id"]!;
        var e = f.Model.Get(pile)!;
        Assert.Null(e.Str(Piles.CapKey));
        Assert.Equal("DRIVEN", e.PredefinedType);
        var level = Piles.Level(e, f.Model);
        Assert.Equal("storey", level.Rule);
        Assert.Equal(Elevation(f) - 1.2, level.Top, 9);
        Assert.Equal(0.3 * 0.3 * 8, Q(f, pile, "Qto_PileBaseQuantities", "NetVolume"), 6);
        Assert.Equal(1.2 * 8, Q(f, pile, "Qto_PileBaseQuantities", "OuterSurfaceArea"), 6);

        // Its own length, then back to its type's.
        f.Run("structure.updatePile", new JsonObject { ["id"] = pile, ["length"] = 10 });
        Assert.Equal(10, Q(f, pile, "Qto_PileBaseQuantities", "Length"), 9);
        f.Run("structure.updatePile", new JsonObject { ["id"] = pile, ["length"] = null });
        Assert.Equal(8, Q(f, pile, "Qto_PileBaseQuantities", "Length"), 9);
    }

    [Fact]
    public void A_bell_is_one_solid_with_the_shaft_its_volume_worked_out_from_its_sizes()
    {
        var f = Make();
        var type = PileType(f, new JsonObject { ["bell"] = new JsonObject { ["diameter"] = 1.5, ["height"] = 1.0, ["foot"] = 0.3 } });
        var pile = (string)f.Run("structure.addPile", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0 })!["id"]!;
        var g = f.Session.Geometry(pile)!;
        Assert.Single(g.Parts);
        var (R, r) = (0.75, 0.3);
        var gross = Math.PI * r * r * (12 - 1.3) + Math.PI * 1.0 / 3 * (R * R + R * r + r * r) + Math.PI * R * R * 0.3;
        Assert.Equal(gross, Q(f, pile, "Qto_PileBaseQuantities", "GrossVolume"), 9);
        Assert.InRange(Measure.Volume(g.Parts[0].Solid) / gross, 0.99, 1.0);
        var (min, max) = f.Bounds(pile);
        Assert.Equal(1.5, max.X - min.X, 2);
        // In plan, the bell dashed round the shaft.
        Assert.Single(g.Plan!, p => p.Kind == "dashed");

        // A bell on a square pile, or narrower than its shaft, is refused.
        Assert.Throws<CommandException>(() => PileType(f, new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["bell"] = new JsonObject { ["diameter"] = 1.2, ["height"] = 0.8 } }));
        Assert.Throws<CommandException>(() => PileType(f, new JsonObject { ["bell"] = new JsonObject { ["diameter"] = 0.5, ["height"] = 0.8 } }));
        Assert.Throws<CommandException>(() => PileType(f, new JsonObject { ["predefinedType"] = "SCREWED" }));
    }

    [Fact]
    public void A_pile_cap_on_two_by_two_piles_is_one_step_and_its_piles_follow_it()
    {
        var f = Make();
        var type = PileType(f);
        var r = f.Run("structure.addPileCap", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 5, ["y"] = 5, ["columns"] = 2, ["rows"] = 2 })!;
        var cap = f.Model.Get((string)r["id"]!)!;
        Assert.Equal("PILE_CAP", cap.PredefinedType);
        var capType = f.Model.RelatingOf(cap.Id, IfcClass.RelDefinesByType)!;
        // NP 123: 2d + D/100 = 1.32 m apart (9.3.1), the outer face d from the sides (9.4.3): 3.12 × 3.12, 0.8 deep.
        var step = PadFootings.Steps(capType).Single();
        Assert.Equal((3.12, 3.12, 0.8), (Math.Round(step.Length, 9), Math.Round(step.Width, 9), Math.Round(step.Height, 9)));
        var piles = ((JsonArray)r["piles"]!).Select(x => f.Model.Get((string)x!)!).ToList();
        Assert.Equal(4, piles.Count);
        Assert.All(piles, p => Assert.Equal(cap.Id, p.Str(Piles.CapKey)));
        var xs = piles.Select(p => Math.Round(Place2(p).X, 6)).Distinct().OrderBy(x => x).ToList();
        Assert.Equal([4.34, 5.66], xs);
        // The cap's top on the storey, the piles 50 mm into its bottom.
        Assert.Equal(Elevation(f) - 0.8 + 0.05, Piles.Level(piles[0], f.Model).Top, 9);

        // One step: undone, the cap and its piles go together.
        f.Session.Undo();
        Assert.Null(f.Model.Get(cap.Id));
        Assert.Empty(f.Model.OfClass(IfcClass.Pile));
    }

    static Vec2 Place2(Entity e) => Args.Point(e.Attrs["at"], "at");

    [Fact]
    public void Piles_under_a_pad_in_a_pattern_of_three_by_two()
    {
        var f = Make();
        var padType = (string)f.Run("structure.createPadType", new JsonObject { ["steps"] = new JsonArray(new JsonObject { ["length"] = 4.0, ["width"] = 2.5, ["height"] = 0.8 }) })!["id"]!;
        var pad = (string)f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = padType, ["x"] = 0, ["y"] = 0 })!["id"]!;
        var type = PileType(f, new JsonObject { ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.5, ["depth"] = 0.5 } });
        var ids = (JsonArray)f.Run("structure.pilesUnderFootings", new JsonObject { ["ids"] = new JsonArray(pad), ["typeId"] = type, ["columns"] = 3, ["rows"] = 2, ["edge"] = 0.5 })!["ids"]!;
        Assert.Equal(6, ids.Count);
        var pts = ids.Select(x => Place2(f.Model.Get((string)x!)!)).ToList();
        Assert.Equal([-1.5, 0, 1.5], pts.Select(p => Math.Round(p.X, 6)).Distinct().OrderBy(x => x));
        Assert.Equal([-0.75, 0.75], pts.Select(p => Math.Round(p.Y, 6)).Distinct().OrderBy(x => x));
        // Asked again, nothing: the pad has its piles.
        Assert.Throws<CommandException>(() => f.Run("structure.pilesUnderFootings", new JsonObject { ["ids"] = new JsonArray(pad), ["typeId"] = type }));
    }

    [Fact]
    public void IFC_writes_an_IfcPile_with_its_kind_and_construction_and_reads_it_back_natively()
    {
        var f = Make();
        var type = PileType(f);
        var round = (string)f.Run("structure.addPile", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 1, ["y"] = 1, ["topOffset"] = -0.5 })!["id"]!;
        var belled = PileType(f, new JsonObject { ["name"] = "P60 bell", ["bell"] = new JsonObject { ["diameter"] = 1.4, ["height"] = 0.9 } });
        var bell = (string)f.Run("structure.addPile", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = belled, ["x"] = 4, ["y"] = 1 })!["id"]!;
        var dir = Directory.CreateTempSubdirectory("lapin-piles").FullName;
        try
        {
            var path = Path.Combine(dir, "piles.ifc");
            IfcExport.Write(f.Session, path);
            var text = File.ReadAllText(path);
            Assert.Contains($"IFCPILE('{GlobalIdOf(f, round)}'", text);
            Assert.Contains(".BORED.,.CAST_IN_PLACE.);", text);
            Assert.Contains("IFCPILETYPE(", text);
            Assert.Contains("IFCCIRCLEPROFILEDEF(", text);
            Assert.Contains("'Qto_PileBaseQuantities'", text);
            Assert.Contains("'Pset_PileCommon'", text);

            var back = Make();
            IfcImport.Run(back.Session, path, null, out _);
            var p = back.Model.Get(round)!;
            Assert.Equal(IfcClass.Pile, p.Class);
            Assert.False(StoredBodies.Has(p));
            Assert.Equal("BORED", p.PredefinedType);
            Assert.Equal(f.Bounds(round).Min.Z, back.Bounds(round).Min.Z, 6);
            var b = back.Model.Get(bell)!;
            Assert.NotNull(PileBell.From(back.Model.RelatingOf(b.Id, IfcClass.RelDefinesByType)!.Attrs[Piles.BellKey]));
            Assert.Equal(f.Session.Geometry(bell)!.Parts.Sum(x => Measure.Volume(x.Solid)), back.Session.Geometry(bell)!.Parts.Sum(x => Measure.Volume(x.Solid)), 6);
        }
        finally { Directory.Delete(dir, true); }
    }

    static string GlobalIdOf(Fixture f, string id) => GlobalId.IsValid(id) ? id : Lapin.Ifc.Step.Guid("lapin", id);

    [Fact]
    public void The_pile_types_preview_stands_a_pile_under_a_cap()
    {
        var f = Make();
        var o = (JsonObject)f.Session.Query("types.preview", new JsonObject
        {
            ["class"] = IfcClass.PileType,
            ["type"] = new JsonObject { ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.6, ["depth"] = 0.6 }, ["length"] = 6, ["bell"] = new JsonObject { ["diameter"] = 1.2, ["height"] = 0.6 } },
            ["sample"] = new JsonObject(),
            ["views"] = new JsonArray("plan", "section", "3d"),
        })!;
        Assert.Null(o["problem"]);
        Assert.NotNull(o["section"]);
    }
}
