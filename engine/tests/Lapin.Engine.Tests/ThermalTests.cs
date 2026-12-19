using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The R and U-value of a layered type or element (issue #67, decision 717), after EN ISO 6946: R = Rsi + Σ d/λ + Rse, U = 1/R,
/// worked out on every ask; λ the material's own, else Lapin's indicative one by name; a layer without λ named, U not given; the
/// surface resistances by case, the project's over Lapin's; tags, schedules and formulas read it; IFC writes it unless one was typed.
/// </summary>
public sealed class ThermalTests
{
    static Fixture F() => new(new ArchitectureModule());

    static void Lambda(Fixture f, string material, double lambda)
    {
        var id = Materials.Find(f.Model, material)!.Id;
        f.Run("material.setData", new JsonObject { ["id"] = id, ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialThermal", ["name"] = "ThermalConductivity", ["value"] = lambda }) });
    }

    /// <summary>Render 10 / Mineral wool 150 / Brick 250 (core) / Plaster 15, every λ the material's own.</summary>
    static (Fixture F, string Type, string Wall) Etics()
    {
        var f = F();
        var type = f.Type("ETICS 150", ("Render", 0.01, false), ("Mineral wool", 0.15, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        Lambda(f, "Render", 0.87);
        Lambda(f, "Mineral wool", 0.035);
        Lambda(f, "Brick", 0.80);
        Lambda(f, "Plaster", 0.87);
        var wall = f.Wall(0, 0, 6, 0, type);
        return (f, type, wall);
    }

    // By hand: 0.13 + 0.01/0.87 + 0.15/0.035 + 0.25/0.80 + 0.015/0.87 + 0.04 = 4.796949 m²K/W, U = 0.208466 W/m²K.
    const double HandR = 0.13 + 0.01 / 0.87 + 0.15 / 0.035 + 0.25 / 0.80 + 0.015 / 0.87 + 0.04;

    [Fact]
    public void A_wall_type_with_known_layers_gives_the_hand_computed_u()
    {
        var (f, type, wall) = Etics();
        Assert.Equal(4.796949, HandR, 5);
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.Equal("wall", t.Kind);
        Assert.Equal("wall", t.Case);
        Assert.Equal((0.13, 0.04), (t.Rsi, t.Rse));
        Assert.Equal(HandR, t.RTotal, 9);
        Assert.Equal(0.208466, t.U!.Value, 6);
        Assert.True(t.Complete);
        Assert.All(t.Layers, l => Assert.Equal("material", l.Source));
        Assert.Equal(0.15 / 0.035, t.Layers[1].R!.Value, 9);
        // The element reads its type's layers, and so does the query.
        var e = Thermal.Of(f.Model, f.Model.Get(wall)!)!;
        Assert.Equal("type", e.From);
        Assert.Equal(t.U, e.U);
        var q = (JsonObject)f.Session.Query("thermal.of", new JsonObject { ["id"] = wall })!;
        Assert.Equal(0.2085, (double)q["u"]!, 4);
        Assert.True((bool)q["complete"]!);
        // Lapin's surface resistances are indicative; the project's own make it its own.
        Assert.True((bool)q["indicative"]!);
        f.Run("thermal.setSettings", new JsonObject { ["cases"] = new JsonObject { ["wall"] = new JsonObject { ["rsi"] = 0.13, ["rse"] = 0.04 } } });
        Assert.False(Thermal.Of(f.Model, f.Model.Get(wall)!)!.Indicative);
        // A change of λ follows at once: nothing is stored.
        Lambda(f, "Mineral wool", 0.040);
        Assert.Equal(1 / (HandR - 0.15 / 0.035 + 0.15 / 0.040), Thermal.Of(f.Model, f.Model.Get(wall)!)!.U!.Value, 9);
    }

    [Fact]
    public void A_layer_without_lambda_is_named_and_the_u_is_not_guessed()
    {
        var f = F();
        var type = f.Type("Odd wall", ("Mystery board", 0.02, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.False(t.Complete);
        Assert.Null(t.U);
        Assert.Equal(["Mystery board"], t.Missing);
        // Brick and plaster take Lapin's indicative λ by their names, marked so.
        Assert.Equal(("indicative", 0.80), (t.Layers[1].Source, t.Layers[1].Lambda!.Value));
        Assert.Equal("solid brick masonry", t.Layers[1].As);
        Assert.True(t.Indicative);
        // Without Lapin's indicative values, they are missing too; and back.
        f.Run("thermal.setSettings", new JsonObject { ["indicative"] = false });
        Assert.Equal(["Mystery board", "Brick", "Plaster"], Thermal.Of(f.Model, f.Model.Get(type)!)!.Missing);
        f.Run("thermal.setSettings", new JsonObject { ["indicative"] = true });
        Assert.Equal(["Mystery board"], Thermal.Of(f.Model, f.Model.Get(type)!)!.Missing);
        // The fields: no U, the layers missing named.
        var wall = f.Model.Get(f.Wall(0, 0, 5, 0, type))!;
        Assert.Equal("", TagText.Value(f.Model, wall, "UValue"));
        Assert.Equal("Mystery board", TagText.Value(f.Model, wall, "UValueMissing"));
        // A layer of no thickness is skipped, never missing; an air layer takes its R from Table 8.
        var cavity = f.Type("Cavity wall", ("Brick", 0.12, false), ("Air cavity", 0.05, false), ("Paint", 0, false), ("Brick", 0.25, true));
        var c = Thermal.Of(f.Model, f.Model.Get(cavity)!)!;
        Assert.True(c.Complete);
        Assert.Equal(("air", 0.18), (c.Layers[1].Source, c.Layers[1].R!.Value));
        Assert.Equal("skipped", c.Layers[2].Source);
    }

    [Fact]
    public void The_surface_resistances_come_by_case_the_projects_over_lapins()
    {
        var (f, type, wall) = Etics();
        f.Run("thermal.setCase", new JsonObject { ["ids"] = new JsonArray(type), ["case"] = "wallUnheated" });
        var t = Thermal.Of(f.Model, f.Model.Get(wall)!)!;
        Assert.Equal(("wallUnheated", 0.13, 0.13), (t.Case, t.Rsi, t.Rse));
        Assert.Equal(HandR + 0.09, t.RTotal, 9);
        // The project's own values for a case, one undo step; null back to Lapin's.
        f.Run("thermal.setSettings", new JsonObject { ["cases"] = new JsonObject { ["wallUnheated"] = new JsonObject { ["rsi"] = 0.13, ["rse"] = 0.10 } } });
        Assert.Equal(0.10, Thermal.Of(f.Model, f.Model.Get(wall)!)!.Rse);
        f.Session.Undo();
        Assert.Equal(0.13, Thermal.Of(f.Model, f.Model.Get(wall)!)!.Rse);
        Assert.Throws<CommandException>(() => f.Run("thermal.setSettings", new JsonObject { ["cases"] = new JsonObject { ["wall"] = new JsonObject { ["rsi"] = -1, ["rse"] = 0 } } }));
        Assert.Throws<CommandException>(() => f.Run("thermal.setCase", new JsonObject { ["ids"] = new JsonArray(wall), ["case"] = "sideways" }));
        // The element's own case over its type's; null: by its type again.
        f.Run("thermal.setCase", new JsonObject { ["ids"] = new JsonArray(wall), ["case"] = "wallGround" });
        Assert.Equal(0, Thermal.Of(f.Model, f.Model.Get(wall)!)!.Rse);
        f.Run("thermal.setCase", new JsonObject { ["ids"] = new JsonArray(wall), ["case"] = null });
        Assert.Equal("wallUnheated", Thermal.Of(f.Model, f.Model.Get(wall)!)!.Case);
        var settings = (JsonObject)f.Session.Query("thermal.settings", new JsonObject())!;
        Assert.Equal(8, ((JsonArray)settings["cases"]!).Count);
        // A floor's heat flows down, a base slab's onto the ground.
        var slabType = Thermal.Of(f.Model, f.Model.OfClass(IfcClass.SlabType).FirstOrDefault() ?? f.Model.Get((string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Screed", ["thickness"] = 0.05 }, new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = 0.15, ["core"] = true }),
        })!["id"]!)!)!;
        Assert.Equal(("floor", 0.17, 0.04), (slabType.Case, slabType.Rsi, slabType.Rse));
    }

    [Fact]
    public void Tags_schedules_and_formulas_read_it_and_a_typed_value_wins()
    {
        var (f, type, wall) = Etics();
        var w = f.Model.Get(wall)!;
        // UValue and RValue to six decimals (as a formula reads them), ThermalTransmittance to three (as a tag shows it).
        Assert.Equal("0.208466", TagText.Value(f.Model, w, "UValue"));
        Assert.Equal("0.208", TagText.Value(f.Model, w, "ThermalTransmittance"));
        Assert.Equal("4.79695", TagText.Value(f.Model, w, "RValue"));
        Assert.Equal("U = 0.208", TagText.Fill("U = {ThermalTransmittance}", f.Model, w, null, "mm", null));
        // A field schedule's column.
        var id = (string)f.Run("architecture.createSchedule", new JsonObject
        {
            ["kind"] = "fields", ["name"] = "U-values",
            ["fields"] = new JsonObject
            {
                ["filter"] = new JsonObject { ["classes"] = new JsonArray("IfcWall") },
                ["columns"] = new JsonArray(new JsonObject { ["field"] = "type" }, new JsonObject { ["field"] = "UValue", ["heading"] = "U", ["decimals"] = 3 }, new JsonObject { ["formula"] = "UValue * 2", ["heading"] = "2U", ["decimals"] = 3 }),
            },
        })!["id"]!;
        var g = new FieldSchedule().Grid(f.Session.Reader, f.Model.Get(id)!);
        var row = g.Rows.First(r => r[0] == "ETICS 150");
        Assert.Equal("0.208", row[1]);
        Assert.Equal("0.417", row[2]);
        // The type assemblies schedule: R and U on the type's row, λ and R on each layer's.
        var types = new TypeAssemblies().Grid(f.Session.Reader);
        Assert.Equal(["λ (W/mK)", "R (m²K/W)", "U (W/m²K)"], types.Columns.TakeLast(3));
        var typeRow = types.Rows.First(r => r[1] == "ETICS 150");
        Assert.Equal(("4.797", "0.208"), (typeRow[9], typeRow[10]));
        Assert.Contains(types.Rows, r => r[4] == "Mineral wool" && r[8] == "0.035" && r[9] == "4.286");
        // Typed on the type, it wins over the worked-out one in tags; UValue stays the worked-out one.
        f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(type), ["pset"] = "Pset_WallCommon", ["name"] = "ThermalTransmittance", ["value"] = 0.25 });
        w = f.Model.Get(wall)!;
        Assert.Equal(0.25, Thermal.Typed(f.Model, w));
        Assert.Equal("0.208466", TagText.Value(f.Model, w, "UValue"));
        Assert.StartsWith("0.25", TagText.Value(f.Model, w, "ThermalTransmittance"));
    }

    [Fact]
    public void Ifc_writes_the_worked_out_u_unless_one_was_typed()
    {
        var (f, type, _) = Etics();
        string Export()
        {
            var path = Path.Combine(Path.GetTempPath(), $"thermal-{Guid.NewGuid():N}.ifc");
            try { IfcExport.Write(f.Session, path); return File.ReadAllText(path); }
            finally { File.Delete(path); }
        }
        var text = Export();
        Assert.Contains("'Pset_WallCommon'", text);
        Assert.Contains("'ThermalTransmittance',$,IFCTHERMALTRANSMITTANCEMEASURE(0.2085)", text);
        // A layer without λ: nothing written.
        f.Run("material.setData", new JsonObject { ["id"] = Materials.Find(f.Model, "Mineral wool")!.Id, ["params"] = new JsonArray() });
        f.Run("thermal.setSettings", new JsonObject { ["indicative"] = false });
        Assert.DoesNotContain("IFCTHERMALTRANSMITTANCEMEASURE(", Export());
        // Typed: the user's value is written, not Lapin's.
        Lambda(f, "Mineral wool", 0.035);
        f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(type), ["pset"] = "Pset_WallCommon", ["name"] = "ThermalTransmittance", ["value"] = 0.25 });
        text = Export();
        // As IFC 4 types the property (StandardPsetTypes), as Lapin's own value is.
        Assert.Contains("'ThermalTransmittance',$,IFCTHERMALTRANSMITTANCEMEASURE(0.25)", text);
        Assert.DoesNotContain("IFCTHERMALTRANSMITTANCEMEASURE(0.2085)", text);
    }

    [Fact]
    public void Lapins_indicative_lambdas_know_the_common_materials_by_name()
    {
        foreach (var (name, lambda) in new[]
        {
            ("Reinforced concrete", 2.30), ("Beton armat C25/30", 2.30), ("Concrete", 2.00), ("AAC block", 0.16), ("BCA", 0.16), ("Mineral wool", 0.040), ("Vată minerală", 0.040),
            ("EPS insulation", 0.040), ("Polistiren extrudat", 0.035), ("XPS", 0.035), ("Timber", 0.13), ("Gypsum board", 0.25), ("Plasterboard", 0.25), ("Plaster", 0.87),
            ("Gypsum plaster", 0.40), ("Screed", 1.40), ("Glass", 1.00), ("Brick", 0.80), ("Cărămidă cu goluri", 0.46),
        })
            Assert.Equal(lambda, Thermal.IndicativeLambda(name)!.Value.Lambda);
        Assert.Null(Thermal.IndicativeLambda("Floor finish"));
        Assert.Null(Thermal.IndicativeLambda("Material"));
        Assert.Equal(0.15, Thermal.AirResistance(0.01, "horizontal"), 9);
        Assert.Equal(0.21, Thermal.AirResistance(0.05, "downward"), 9);
    }

    static JsonObject P(string pset, string name, double value) => new() { ["pset"] = pset, ["name"] = name, ["value"] = value };

    [Fact]
    public void Each_layer_reads_its_materials_density_specific_heat_and_mu_and_works_out_sd()
    {
        var f = F();
        var type = f.Type("Mass wall", ("Render", 0.01, false), ("Mineral wool", 0.15, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        void Data(string material, params JsonObject[] ps) =>
            f.Run("material.setData", new JsonObject { ["id"] = Materials.Find(f.Model, material)!.Id, ["params"] = new JsonArray([.. ps]) });
        // Mineral wool: μ the same both ways, one value. Brick: μ 5 wet, 10 dry, both kept, upper first.
        Data("Mineral wool", P("Pset_MaterialThermal", "ThermalConductivity", 0.035), P("Pset_MaterialCommon", "MassDensity", 40),
            P("Pset_MaterialThermal", "SpecificHeatCapacity", 1030),
            P("Pset_MaterialHygroscopic", "UpperVaporResistanceFactor", 1), P("Pset_MaterialHygroscopic", "LowerVaporResistanceFactor", 1));
        Data("Brick", P("Pset_MaterialThermal", "ThermalConductivity", 0.80), P("Pset_MaterialCommon", "MassDensity", 1800),
            P("Pset_MaterialThermal", "SpecificHeatCapacity", 1000),
            P("Pset_MaterialHygroscopic", "UpperVaporResistanceFactor", 5), P("Pset_MaterialHygroscopic", "LowerVaporResistanceFactor", 10));
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        var wool = t.Layers[1];
        Assert.Equal((40.0, 1030.0), (wool.Density, wool.SpecificHeat));
        Assert.Equal([1.0], wool.Mu);
        Assert.Equal(0.15, Assert.Single(wool.Sd), 9);           // by hand: 1 × 0.15 m
        var brick = t.Layers[2];
        Assert.Equal((1800.0, 1000.0), (brick.Density, brick.SpecificHeat));
        Assert.Equal([5.0, 10.0], brick.Mu);
        Assert.Equal(1.25, brick.Sd[0], 9);                       // by hand: 5 × 0.25 m
        Assert.Equal(2.5, brick.Sd[1], 9);                        // by hand: 10 × 0.25 m
        // Render and plaster have none of the three: they stay empty, never indicative (their λ is).
        foreach (var l in new[] { t.Layers[0], t.Layers[3] })
        {
            Assert.Equal("indicative", l.Source);
            Assert.Null(l.Density);
            Assert.Null(l.SpecificHeat);
            Assert.Empty(l.Mu!);
            Assert.Empty(l.Sd);
        }
        // The query gives them; derived, not stored: a change follows at once.
        var q = (JsonObject)f.Session.Query("thermal.of", new JsonObject { ["id"] = type })!;
        var qb = (JsonObject)((JsonArray)q["layers"]!)[2]!;
        Assert.Equal(1800, (double)qb["density"]!);
        Assert.Equal(1000, (double)qb["specificHeat"]!);
        Assert.Equal([5.0, 10.0], ((JsonArray)qb["mu"]!).Select(x => (double)x!));
        Assert.Equal([1.25, 2.5], ((JsonArray)qb["sd"]!).Select(x => (double)x!));
        Assert.Null(((JsonObject)((JsonArray)q["layers"]!)[0]!)["density"]);
        Data("Brick", P("Pset_MaterialThermal", "ThermalConductivity", 0.80), P("Pset_MaterialHygroscopic", "LowerVaporResistanceFactor", 8));
        brick = Thermal.Of(f.Model, f.Model.Get(type)!)!.Layers[2];
        Assert.Null(brick.Density);
        Assert.Equal([8.0], brick.Mu);
        Assert.Equal(2.0, Assert.Single(brick.Sd), 9);           // by hand: 8 × 0.25 m
    }

    [Fact]
    public void A_declared_layer_r_wins_over_d_over_lambda_and_goes_to_ifc_and_back()
    {
        var f = F();
        var type = f.Type("Declared board", ("Insulation board", 0.10, false), ("Brick", 0.25, true));
        Lambda(f, "Insulation board", 0.035);
        Lambda(f, "Brick", 0.80);
        f.Wall(0, 0, 6, 0, type);
        JsonObject Layer(string material, double d, bool core = false, double? r = null)
        {
            var o = new JsonObject { ["material"] = material, ["thickness"] = d, ["core"] = core };
            if (r != null) o["thermalResistance"] = r;
            return o;
        }
        void Relayer(double? r) => f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["layers"] = new JsonArray(Layer("Insulation board", 0.10, r: r), Layer("Brick", 0.25, true)) });
        Relayer(3.00);
        Assert.Equal(3.00, LayerSets.LayersOf(f.Model, type)[0].ThermalResistance);
        // By hand: R = 0.13 + 3.00 (declared) + 0.25/0.80 + 0.04 = 3.4825 m²K/W, U = 1/3.4825 = 0.287150 W/m²K.
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.Equal("declared", t.Layers[0].Source);
        Assert.Null(t.Layers[0].Lambda);
        Assert.Equal(3.00, t.Layers[0].R!.Value, 9);
        Assert.Equal("material", t.Layers[1].Source);
        Assert.Equal(0.3125, t.Layers[1].R!.Value, 9);
        Assert.Equal(3.4825, t.RTotal, 9);
        Assert.Equal(0.287150, t.U!.Value, 6);
        Assert.Equal("declared", (string?)((JsonObject)((JsonArray)((JsonObject)f.Session.Query("thermal.of", new JsonObject { ["id"] = type })!)["layers"]!)[0]!)["source"]);
        // To IFC, on the layer in Lapin's own set, and back.
        var dir = Path.Combine(Path.GetTempPath(), $"thermal-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var ifc = Path.Combine(dir, "declared.ifc");
            IfcExport.Write(f.Session, ifc, null);
            var text = File.ReadAllText(ifc);
            Assert.Contains("'Lapin_LayerThermal'", text);
            Assert.Contains("'ThermalResistance',$,IFCTHERMALRESISTANCEMEASURE(3.)", text);
            var b = new Fixture(new ArchitectureModule());
            IfcImport.Run(b.Session, ifc, null, out _);
            var back = b.Model.OfClass(IfcClass.WallType).Single(x => x.Name == "Declared board");
            Assert.Equal(new double?[] { 3.00, null }, LayerSets.LayersOf(b.Model, back.Id).Select(l => l.ThermalResistance));
        }
        finally { Directory.Delete(dir, true); }
        // Cleared: back to d/λ. By hand: R = 0.13 + 0.10/0.035 + 0.25/0.80 + 0.04 = 3.339643, U = 0.299433.
        Relayer(null);
        t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.Equal("material", t.Layers[0].Source);
        Assert.Equal(0.13 + 0.10 / 0.035 + 0.3125 + 0.04, t.RTotal, 9);
        Assert.Equal(0.299433, t.U!.Value, 6);
        // Not a resistance: refused.
        Assert.Throws<CommandException>(() => Relayer(-1));
        Assert.Throws<CommandException>(() => Relayer(0));
    }

    /// <summary>A wall type "Declared board": Insulation board 100 (λ 0.035, its R declared <paramref name="r"/>) and Brick 250 (core, λ 0.80).</summary>
    static string DeclaredBoard(Fixture f, double? r, string name = "Declared board", double brick = 0.25)
    {
        var type = f.Type(name, ("Insulation board", 0.10, false), ("Brick", brick, true));
        Lambda(f, "Insulation board", 0.035);
        Lambda(f, "Brick", 0.80);
        var board = new JsonObject { ["material"] = "Insulation board", ["thickness"] = 0.10 };
        if (r != null) board["thermalResistance"] = r;
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["layers"] = new JsonArray(board, new JsonObject { ["material"] = "Brick", ["thickness"] = brick, ["core"] = true }) });
        return type;
    }

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    [Fact]
    public void The_energy_export_takes_a_declared_layer_r_as_the_thermal_section_does()
    {
        // PR #247's worked case in a room of four walls: R = 0.13 + 3.00 (declared) + 0.25/0.80 + 0.04 = 3.4825, U = 0.287150.
        var f = F();
        var type = DeclaredBoard(f, 3.00);
        string[] walls = [f.Wall(0, 0, 5, 0, type), f.Wall(5, 0, 5, 4, type), f.Wall(5, 4, 0, 4, type), f.Wall(0, 4, 0, 0, type)];
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2, ["height"] = 2.8, ["name"] = "Office" });
        var thermal = Thermal.Of(f.Model, f.Model.Get(walls[0])!)!;
        Assert.Equal(0.287150, thermal.U!.Value, 6);
        var e = Lapin.Architecture.Energy.EnergyModel.Build(new Q(f));
        var wall = e.Surfaces.First(x => x.Type == "ExteriorWall");
        var con = e.Construction(wall.ConstructionId);
        Assert.Equal(3.4825, con.Rsi + con.RLayers + con.Rse, 9);
        Assert.Equal(0.287150, con.U!.Value, 6);
        Assert.Equal(thermal.U!.Value, con.U!.Value, 9);
        Assert.DoesNotContain(e.Issues, i => i.Kind == "noThermal");
        // The board: R as declared, written with the conductivity it implies (0.10 / 3.00), so EnergyPlus's d/λ gives the same R.
        var board = e.Materials.Single(x => x.Name == "Insulation board");
        Assert.Equal("declared", board.Source);
        Assert.Equal(3.00, board.R!.Value, 9);
        Assert.Equal(0.10 / 3.00, board.Lambda!.Value, 12);
        Assert.Contains("R declared for the layer", System.Text.Encoding.UTF8.GetString(Lapin.Architecture.Energy.GbXml.Write(e)));

        // Two build-ups differing only in the declared R are two constructions; with none, d/λ as before (U = 0.299433).
        var plain = DeclaredBoard(f, null, "Plain board");
        f.Run("architecture.setWallType", new JsonObject { ["ids"] = new JsonArray(walls[0]), ["typeId"] = plain });
        e = Lapin.Architecture.Energy.EnergyModel.Build(new Q(f));
        var cons = e.Surfaces.Where(x => x.Type == "ExteriorWall").Select(x => e.Construction(x.ConstructionId)).DistinctBy(c => c.Id).ToList();
        Assert.Equal(2, cons.Count);
        Assert.Equal([0.287150, 0.299433], cons.Select(c => Math.Round(c.U!.Value, 6)).Order());
    }

    [Fact]
    public void A_new_wall_thickness_never_takes_a_type_that_differs_only_in_the_declared_r()
    {
        var f = F();
        var declared = DeclaredBoard(f, 3.00);
        // The same build-up at 400 mm, its board without R: the resize must not pick it.
        var plain = DeclaredBoard(f, null, "Declared board 400mm", brick: 0.30);
        var a = f.Wall(0, 0, 4, 0, declared);
        var b = f.Wall(0, 3, 4, 3, declared);
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = new JsonArray(a), ["thickness"] = 0.40 });
        var made = Walls.TypeOf(f.Model, a)!;
        Assert.NotEqual(plain, made.Id);
        Assert.Equal(new double?[] { 3.00, null }, LayerSets.LayersOf(f.Model, made.Id).Select(l => l.ThermalResistance));
        // Equal R: the same type again.
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = new JsonArray(b), ["thickness"] = 0.40 });
        Assert.Equal(made.Id, Walls.TypeOf(f.Model, b)!.Id);
        Assert.NotEqual(WallThickness.Key(LayerSets.LayersOf(f.Model, made.Id)), WallThickness.Key(LayerSets.LayersOf(f.Model, plain)));
    }

    [Fact]
    public void One_limit_for_a_declared_r_an_import_above_it_keeps_d_over_lambda_and_stays_saveable()
    {
        Assert.Equal(50, LayerSets.MaxDeclaredResistance);
        var f = F();
        var type = DeclaredBoard(f, 3.00);
        f.Wall(0, 0, 6, 0, type);
        // The limit itself is taken; above it, refused by the command.
        void Relayer(double r) => f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["layers"] = new JsonArray(
            new JsonObject { ["material"] = "Insulation board", ["thickness"] = 0.10, ["thermalResistance"] = r }, new JsonObject { ["material"] = "Brick", ["thickness"] = 0.25, ["core"] = true }) });
        Relayer(50);
        Assert.Throws<CommandException>(() => Relayer(50.5));
        Relayer(3.00);
        var dir = Path.Combine(Path.GetTempPath(), $"thermal-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var ifc = Path.Combine(dir, "declared.ifc");
            IfcExport.Write(f.Session, ifc, null);
            // A file declaring 75 m²K/W (a slip: no 100 mm board is that): left out, said, the layer back on d/λ.
            var text = File.ReadAllText(ifc);
            Assert.Contains("IFCTHERMALRESISTANCEMEASURE(3.)", text);
            File.WriteAllText(ifc, text.Replace("IFCTHERMALRESISTANCEMEASURE(3.)", "IFCTHERMALRESISTANCEMEASURE(75.)"));
            var b = new Fixture(new ArchitectureModule());
            var result = IfcImport.Run(b.Session, ifc, null, out _);
            Assert.Contains(result.Notes, n => n.StartsWith("1 layer(s) declared a thermal resistance above 50 m²K/W", StringComparison.Ordinal));
            var back = b.Model.OfClass(IfcClass.WallType).Single(x => x.Name == "Declared board");
            Assert.All(LayerSets.LayersOf(b.Model, back.Id), l => Assert.Null(l.ThermalResistance));
            // Saved again as the editor sends it: accepted.
            var layers = new JsonArray([.. LayerSets.LayersOf(b.Model, back.Id).Select(l => (JsonNode)new JsonObject { ["material"] = b.Model.Get(l.Material)!.Name, ["thickness"] = l.Thickness, ["core"] = l.Core })]);
            b.Run("architecture.updateWallType", new JsonObject { ["id"] = back.Id, ["layers"] = layers });
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Specific_heat_is_read_under_the_names_the_energy_export_reads()
    {
        var f = F();
        var type = f.Type("Brick wall", ("Brick", 0.25, true));
        f.Run("material.setData", new JsonObject { ["id"] = Materials.Find(f.Model, "Brick")!.Id, ["params"] = new JsonArray(new JsonObject { ["name"] = "Specific heat", ["kind"] = "number", ["value"] = 840 }) });
        Assert.Equal(840, Thermal.Of(f.Model, f.Model.Get(type)!)!.Layers[0].SpecificHeat);
        Assert.Contains("Specific heat", Thermal.SpecificHeatKeys);
    }
}
