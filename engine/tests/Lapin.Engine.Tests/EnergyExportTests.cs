using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Lapin.Architecture;
using Lapin.Architecture.Energy;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The energy model export (GitHub issue #25): rooms as spaces, their second-level boundaries (exterior, ground, roof, shared with
/// another room), windows on their walls, constructions from the layers with their U-values after EN ISO 6946, written as gbXML
/// (0.37) and an EnergyPlus IDF; the pre-flight check. The numbers are worked out by hand.
/// </summary>
public sealed class EnergyExportTests
{
    static void Lambda(Fixture f, string material, double lambda)
    {
        var id = Materials.Find(f.Model, material)!.Id;
        f.Run("material.setData", new JsonObject { ["id"] = id, ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialThermal", ["name"] = "ThermalConductivity", ["value"] = lambda }) });
    }

    static string SlabType(Fixture f, string name, string kind, params (string Material, double Thickness)[] layers) =>
        (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = name, ["predefinedType"] = kind,
            ["layers"] = new JsonArray([.. layers.Select((l, i) => (JsonNode)new JsonObject { ["material"] = l.Material, ["thickness"] = l.Thickness, ["core"] = i == layers.Length - 1 })]),
        })!["id"]!;

    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    const double Height = 2.8;

    /// <summary>
    /// A 5 × 4 box (wall axes) of ETICS walls (render 10, mineral wool 150, brick 250, plaster 15), a floor on the ground (screed 50,
    /// concrete 150) under it, a roof slab (XPS 100, reinforced concrete 200) with its underside at the room's top, one window
    /// 1.2 × 1.5 on a 0.9 sill in the south wall, its U 1.1 and g 0.5; a room 2.8 high placed inside.
    /// </summary>
    static (Fixture F, string Room, string Window, string[] Walls) Box()
    {
        var f = new Fixture(new ArchitectureModule());
        var wallType = f.Type("ETICS 150", ("Render", 0.01, false), ("Mineral wool", 0.15, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        var floorType = SlabType(f, "Ground floor", "BASESLAB", ("Screed", 0.05), ("Concrete", 0.15));
        var roofType = SlabType(f, "Flat roof", "ROOF", ("XPS", 0.10), ("Reinforced concrete", 0.20));
        foreach (var (m, l) in new[] { ("Render", 0.87), ("Mineral wool", 0.035), ("Brick", 0.80), ("Plaster", 0.87), ("Screed", 1.4), ("Concrete", 2.0), ("XPS", 0.035), ("Reinforced concrete", 2.3) })
            Lambda(f, m, l);
        string[] walls = [f.Wall(0, 0, 5, 0, wallType), f.Wall(5, 0, 5, 4, wallType), f.Wall(5, 4, 0, 4, wallType), f.Wall(0, 4, 0, 0, wallType)];
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = floorType, ["points"] = Rect(-1, -1, 6, 5), ["offset"] = 0 });
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = roofType, ["points"] = Rect(-1, -1, 6, 5), ["offset"] = Height + 0.3 });
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = 2.5, ["sill"] = 0.9, ["width"] = 1.2, ["height"] = 1.5 })!["id"]!;
        f.Run("architecture.setJoineryData", new JsonObject { ["ids"] = new JsonArray(window), ["data"] = new JsonObject { ["uValue"] = "1.1", ["gValue"] = "0.5" } });
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2, ["height"] = Height, ["name"] = "Office" })!["id"]!;
        return (f, room, window, walls);
    }

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static EnergyModel Model(Fixture f) => EnergyModel.Build(new Q(f));

    [Fact]
    public void A_box_room_with_one_window_gives_its_surfaces_orientations_and_hand_computed_u_values()
    {
        var (f, room, window, walls) = Box();
        var m = Model(f);
        Assert.DoesNotContain(m.Issues, i => i.Kind is "roomOpen" or "noMaterial" or "noThermal" or "noRooms");
        var s = Assert.Single(m.Spaces);
        Assert.Equal(room, s.RoomId);
        // The room between the walls' inner faces: a rectangle inside the box's axes.
        var (minX, maxX, minY, maxY) = (s.Outer.Min(p => p.X), s.Outer.Max(p => p.X), s.Outer.Min(p => p.Y), s.Outer.Max(p => p.Y));
        var (w, d) = (maxX - minX, maxY - minY);
        Assert.Equal(4, s.Outer.Count);
        Assert.InRange(w, 4.5, 5);
        Assert.InRange(d, 3.5, 4);
        Assert.Equal(0, s.Z0, 9);
        Assert.Equal(Height, s.Z1, 9);
        Assert.Equal(w * d * Height, s.Volume, 6);

        // Four exterior walls, a floor on the ground, a roof: their areas and outward normals.
        Assert.Equal(6, m.Surfaces.Count);
        var exterior = m.Surfaces.Where(x => x.Type == "ExteriorWall").ToList();
        Assert.Equal(4, exterior.Count);
        Assert.All(exterior, x => Assert.Equal("Outdoors", x.Boundary));
        EnergySurface Facing(double nx, double ny) => exterior.Single(x => Math.Abs(x.Normal.X - nx) < 1e-9 && Math.Abs(x.Normal.Y - ny) < 1e-9 && Math.Abs(x.Normal.Z) < 1e-9);
        var south = Facing(0, -1);
        Assert.Equal(w * Height, south.Area, 6);
        Assert.Equal(w * Height, Facing(0, 1).Area, 6);
        Assert.Equal(d * Height, Facing(1, 0).Area, 6);
        Assert.Equal(d * Height, Facing(-1, 0).Area, 6);
        Assert.Equal(180, EnergyGeometry.Azimuth(south.Normal), 9);
        Assert.Equal(90, EnergyGeometry.Azimuth(Facing(1, 0).Normal), 9);
        Assert.Equal(90, EnergyGeometry.Tilt(south.Normal), 9);
        Assert.Equal(walls[0], south.ElementId);
        // Upper-left corner first, counter-clockwise seen from outside: from the south, x grows to the right.
        Assert.Equal(new Vec3(minX, minY, Height), south.Points[0]);
        Assert.Equal(new Vec3(minX, minY, 0), south.Points[1]);
        Assert.Equal(new Vec3(maxX, minY, 0), south.Points[2]);
        var floor = m.Surfaces.Single(x => x.Type == "SlabOnGrade");
        Assert.Equal("Ground", floor.Boundary);
        Assert.Equal(new Vec3(0, 0, -1), floor.Normal);
        Assert.Equal(w * d, floor.Area, 6);
        var roof = m.Surfaces.Single(x => x.Type == "Roof");
        Assert.Equal(new Vec3(0, 0, 1), roof.Normal);
        Assert.Equal(w * d, roof.Area, 6);
        Assert.All(roof.Points, p => Assert.Equal(Height, p.Z, 9));

        // The window on the south wall: its area, the wall's orientation, its own glazing.
        var op = Assert.Single(south.Openings);
        Assert.Equal(window, op.ElementId);
        Assert.Equal("OperableWindow", op.Type);
        Assert.Equal(1.2 * 1.5, op.Area, 6);
        Assert.Equal(south.Normal, op.Normal());
        Assert.Equal(0.9, op.Points.Min(p => p.Z), 6);
        Assert.Equal(2.4, op.Points.Max(p => p.Z), 6);
        Assert.Equal(2.5, op.Points.Average(p => p.X), 6);
        var glazing = m.WindowTypes.Single(x => x.Id == op.WindowTypeId);
        Assert.Equal((1.1, 0.5, false), (glazing.U, glazing.G, glazing.Indicative));
        Assert.Empty(exterior.Where(x => x != south).SelectMany(x => x.Openings));

        // The walls' build-up from outside in, and U = 1 / (0.13 + 0.01/0.87 + 0.15/0.035 + 0.25/0.80 + 0.015/0.87 + 0.04).
        var wallCon = m.Construction(south.ConstructionId);
        Assert.All(exterior, x => Assert.Equal(south.ConstructionId, x.ConstructionId));
        Assert.Equal(["Render", "Mineral wool", "Brick", "Plaster"], wallCon.Materials.Select(x => m.Material(x).Name));
        Assert.Equal(1 / (0.13 + 0.01 / 0.87 + 0.15 / 0.035 + 0.25 / 0.80 + 0.015 / 0.87 + 0.04), wallCon.U!.Value, 9);
        Assert.Equal(0.208466, wallCon.U!.Value, 6);
        // The floor on the ground from its underside up: U = 1 / (0.17 + 0.15/2.0 + 0.05/1.4 + 0).
        var floorCon = m.Construction(floor.ConstructionId);
        Assert.Equal(["Concrete", "Screed"], floorCon.Materials.Select(x => m.Material(x).Name));
        Assert.Equal(1 / (0.17 + 0.15 / 2.0 + 0.05 / 1.4), floorCon.U!.Value, 9);
        // The roof from its top down: U = 1 / (0.10 + 0.10/0.035 + 0.20/2.3 + 0.04).
        var roofCon = m.Construction(roof.ConstructionId);
        Assert.Equal(["XPS", "Reinforced concrete"], roofCon.Materials.Select(x => m.Material(x).Name));
        Assert.Equal(1 / (0.10 + 0.10 / 0.035 + 0.20 / 2.3 + 0.04), roofCon.U!.Value, 9);
        var wool = m.Materials.Single(x => x.Name == "Mineral wool");
        Assert.Equal((0.15, 0.035, "material"), (wool.Thickness, wool.Lambda!.Value, wool.Source));
        Assert.Equal(0.15 / 0.035, wool.R!.Value, 9);
        // ρ and c not given: Lapin's indicative ones by the name, marked.
        Assert.Equal((50.0, 1030.0, true), (wool.Density!.Value, wool.SpecificHeat!.Value, wool.MassIndicative));
    }

    [Fact]
    public void The_gbxml_reads_back_to_the_same_surfaces_and_constructions()
    {
        var (f, _, _, _) = Box();
        var r = f.Session.Query("architecture.energyExport", new JsonObject())!.AsObject();
        Assert.EndsWith(".xml", (string)r["name"]!);
        var doc = XDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String((string)r["data"]!)));
        XNamespace ns = GbXml.Ns;
        var root = doc.Root!;
        Assert.Equal("gbXML", root.Name.LocalName);
        Assert.Equal("0.37", (string?)root.Attribute("version"));
        Assert.Equal("Meters", (string?)root.Attribute("lengthUnit"));
        var surfaces = root.Descendants(ns + "Surface").ToList();
        Assert.Equal(6, surfaces.Count);
        Assert.Equal(4, surfaces.Count(s => (string?)s.Attribute("surfaceType") == "ExteriorWall"));
        Assert.Single(surfaces, s => (string?)s.Attribute("surfaceType") == "SlabOnGrade");
        Assert.Single(surfaces, s => (string?)s.Attribute("surfaceType") == "Roof");
        var space = Assert.Single(root.Descendants(ns + "Space"));
        Assert.All(surfaces, s => Assert.Equal((string?)space.Attribute("id"), (string?)s.Element(ns + "AdjacentSpaceId")!.Attribute("spaceIdRef")));
        // Every polygon's normal by the right-hand rule points away from the space: the space's centre lies behind it.
        var c = new Vec3(2.5, 2, Height / 2);
        foreach (var s in surfaces)
        {
            var pts = Points(s.Element(ns + "PlanarGeometry")!, ns);
            var n = EnergyGeometry.Normal(pts);
            var mid = new Vec3(pts.Average(p => p.X), pts.Average(p => p.Y), pts.Average(p => p.Z));
            Assert.True((mid.X - c.X) * n.X + (mid.Y - c.Y) * n.Y + (mid.Z - c.Z) * n.Z > 0, $"{s.Attribute("surfaceType")} faces in");
        }
        var opening = Assert.Single(root.Descendants(ns + "Opening"));
        Assert.Equal("OperableWindow", (string?)opening.Attribute("openingType"));
        Assert.Equal(1.8, EnergyGeometry.Area(Points(opening.Element(ns + "PlanarGeometry")!, ns)), 6);
        var wt = root.Elements(ns + "WindowType").Single(x => (string?)x.Attribute("id") == (string?)opening.Attribute("windowTypeIdRef"));
        Assert.Equal(1.1, (double)wt.Element(ns + "U-value")!, 9);
        Assert.Equal(0.5, (double)wt.Element(ns + "SolarHeatGainCoeff")!, 9);
        // The south wall's construction: its layers in order outside to inside, each one material, U as worked out.
        var southCon = (string?)surfaces.First(s => (string?)s.Attribute("surfaceType") == "ExteriorWall").Attribute("constructionIdRef");
        var con = root.Elements(ns + "Construction").Single(x => (string?)x.Attribute("id") == southCon);
        Assert.Equal(0.208466, (double)con.Element(ns + "U-value")!, 6);
        var names = con.Elements(ns + "LayerId").Select(l => root.Elements(ns + "Layer").Single(x => (string?)x.Attribute("id") == (string?)l.Attribute("layerIdRef")))
            .Select(l => root.Elements(ns + "Material").Single(x => (string?)x.Attribute("id") == (string?)l.Element(ns + "MaterialId")!.Attribute("materialIdRef")))
            .Select(x => (string)x.Element(ns + "Name")!).ToList();
        Assert.Equal(["Render", "Mineral wool", "Brick", "Plaster"], names);
        var wool = root.Elements(ns + "Material").First(x => (string?)x.Element(ns + "Name") == "Mineral wool");
        Assert.Equal(0.035, (double)wool.Element(ns + "Conductivity")!, 9);
        Assert.Equal(0.15, (double)wool.Element(ns + "Thickness")!, 9);
        // Every reference resolves.
        var ids = root.Descendants().Select(x => (string?)x.Attribute("id")).OfType<string>().ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var a in root.Descendants().SelectMany(x => x.Attributes()).Where(a => a.Name.LocalName.EndsWith("IdRef") || a.Name.LocalName == "layerIdRef" || a.Name.LocalName == "materialIdRef"))
            Assert.Contains(a.Value, ids);
    }

    static List<Vec3> Points(XElement planar, XNamespace ns) =>
        [.. planar.Element(ns + "PolyLoop")!.Elements(ns + "CartesianPoint").Select(p => p.Elements(ns + "Coordinate").Select(x => (double)x).ToArray()).Select(v => new Vec3(v[0], v[1], v[2]))];

    [Fact]
    public void The_idf_has_a_zone_its_surfaces_and_the_window_with_its_glazing()
    {
        var (f, _, _, _) = Box();
        var r = f.Session.Query("architecture.energyExport", new JsonObject { ["format"] = "idf" })!.AsObject();
        Assert.EndsWith(".idf", (string)r["name"]!);
        var idf = Encoding.UTF8.GetString(Convert.FromBase64String((string)r["data"]!));
        Assert.Contains($"Version,\n    {EnergyIdf.Version};", idf);
        Assert.Contains("GlobalGeometryRules,\n    UpperLeftCorner,", idf);
        Assert.Equal(1, Count(idf, "\nZone,\n"));
        Assert.Equal(6, Count(idf, "BuildingSurface:Detailed,\n"));
        Assert.Equal(1, Count(idf, "FenestrationSurface:Detailed,\n"));
        Assert.Contains("WindowMaterial:SimpleGlazingSystem,", idf);
        Assert.Contains("    1.1,", idf);
        Assert.Contains("    Ground,", idf);
        Assert.DoesNotContain("Missing build-up", idf);
    }

    static int Count(string s, string what) { var n = 0; for (var i = s.IndexOf(what, StringComparison.Ordinal); i >= 0; i = s.IndexOf(what, i + 1, StringComparison.Ordinal)) n++; return n; }

    [Fact]
    public void Two_rooms_across_a_wall_share_one_interior_surface_written_twice_in_the_idf()
    {
        var (f, room, _, walls) = Box();
        // A partition at x = 3.5 splits the box: the room on the west, a second one on the east.
        var inner = f.Type("Partition", ("Plaster", 0.015, false), ("Brick", 0.10, true), ("Plaster", 0.015, false));
        f.Wall(3.5, 0, 3.5, 4, inner);
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 4.2, ["y"] = 2, ["height"] = Height, ["name"] = "Store" });
        var m = Model(f);
        Assert.Equal(2, m.Spaces.Count);
        var shared = Assert.Single(m.Surfaces, x => x.Type == "InteriorWall");
        Assert.Equal(2, shared.Spaces.Count);
        Assert.Equal("Surface", shared.Boundary);
        // Its area: the partition's face up the rooms' height, the depth between the outer walls' faces.
        var d = m.Spaces[0].Outer.Max(p => p.Y) - m.Spaces[0].Outer.Min(p => p.Y);
        Assert.Equal(d * Height, shared.Area, 6);
        var con = m.Construction(shared.ConstructionId);
        Assert.Equal("wallUnheated", con.Case);
        Assert.Equal(1 / (0.13 + 0.015 / 0.87 + 0.10 / 0.80 + 0.015 / 0.87 + 0.13), con.U!.Value, 9);
        // The window stays with the room whose wall it is in.
        Assert.Single(m.Surfaces, x => x.Openings.Count > 0);
        var idf = Encoding.UTF8.GetString(EnergyIdf.Write(m));
        Assert.Equal(2, Count(idf, "\nZone,\n"));
        Assert.Equal(12, Count(idf, "BuildingSurface:Detailed,\n"));
        Assert.Equal(2, Count(idf, "    Surface,"));
    }

    [Fact]
    public void A_room_over_another_shares_the_floor_between_them_and_the_lower_one_reaches_up_to_it()
    {
        var (f, room, _, _) = Box();
        var lower = Model(f).Spaces.Single();
        // A storey at the roof slab's top, a room drawn over the whole of the one below.
        var up = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = Height + 0.3, ["height"] = 3 })!["id"]!;
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = up, ["points"] = new JsonArray([.. lower.Outer.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]), ["height"] = 2.7, ["name"] = "Attic" });
        var m = Model(f);
        Assert.Equal(2, m.Spaces.Count);
        var (below, above) = (m.Spaces.Single(x => x.RoomId == room), m.Spaces.Single(x => x.RoomId != room));
        Assert.Equal(Height + 0.3, below.Z1, 9);
        Assert.Equal(Height + 0.3, above.Z0, 9);
        var floor = Assert.Single(m.Surfaces, x => x.Type == "InteriorFloor");
        Assert.Equal([above.Id, below.Id], floor.Spaces);
        Assert.Equal(new Vec3(0, 0, -1), floor.Normal);
        Assert.Equal(below.Area, floor.Area, 6);
        Assert.All(floor.Points, p => Assert.Equal(Height + 0.3, p.Z, 9));
        // The lower room has no roof any more; its walls run up to the floor above.
        Assert.DoesNotContain(m.Surfaces, x => x.Type == "Roof" && x.Spaces[0] == below.Id);
        Assert.All(m.Surfaces.Where(x => x.Type == "ExteriorWall" && x.Spaces[0] == below.Id), x => Assert.Equal(Height + 0.3, x.Points.Max(p => p.Z), 9));
        // The slab between them, from the lower room (its underside) up: U = 1 / (0.17 + 0.20/2.3 + 0.10/0.035 + 0.17).
        var con = m.Construction(floor.ConstructionId);
        Assert.Equal(["Reinforced concrete", "XPS"], con.Materials.Select(x => m.Material(x).Name));
        Assert.Equal(1 / (0.17 + 0.20 / 2.3 + 0.10 / 0.035 + 0.17), con.U!.Value, 9);
        // In the IDF: the upper zone's Floor and the lower zone's Ceiling, each naming the other.
        var idf = Encoding.UTF8.GetString(EnergyIdf.Write(m));
        Assert.Contains("    Ceiling,", idf);
        Assert.Contains("    Floor,", idf);
    }

    [Fact]
    public void The_check_lists_missing_thermal_data_and_no_rooms_blocks_the_export()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = f.Session.Query("architecture.energyPreview", new JsonObject())!.AsObject();
        Assert.True((bool)r["blocking"]!);
        Assert.Throws<CommandException>(() => f.Session.Query("architecture.energyExport", new JsonObject()));

        var type = f.Type("Odd wall", ("Mystery board", 0.02, false), ("Brick", 0.25, true));
        f.Wall(0, 0, 4, 0, type);
        f.Wall(4, 0, 4, 3, type);
        f.Wall(4, 3, 0, 3, type);
        f.Wall(0, 3, 0, 0, type);
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 1.5 });
        var m = Model(f);
        Assert.Contains(m.Issues, i => i.Kind == "noThermal" && i.Name == "Mystery board");
        // No floor and nothing over the room: written with no build-up, and said.
        Assert.Contains(m.Issues, i => i.Kind == "noMaterial" && i.Text.StartsWith("No floor"));
        Assert.Contains(m.Issues, i => i.Kind == "noMaterial" && i.Text.StartsWith("Nothing over"));
        // Brick has no λ of its own: Lapin's indicative one, said.
        Assert.Contains(m.Issues, i => i.Kind == "indicative" && i.Name == "Brick");
        Assert.Null(m.Construction(m.Surfaces.First(x => x.Type == "ExteriorWall").ConstructionId).U);
        var report = m.Report();
        Assert.False((bool)report["ready"]!);
        Assert.False((bool)report["blocking"]!);
    }
}

file static class OpeningNormal
{
    public static Vec3 Normal(this EnergyOpening o) => EnergyGeometry.Normal(o.Points);
}
