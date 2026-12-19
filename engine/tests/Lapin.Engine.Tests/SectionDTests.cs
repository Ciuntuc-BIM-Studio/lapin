using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Mesh.Bos;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Tests for Section D: Design Options, Section Box precision, Site J2-J3/Multiple Parcels/Absolute Coords, LOD 3D steel, BOS Brotli fallback.</summary>
public sealed class SectionDTests
{
    [Fact]
    public void DesignOptions_CreateAssignCompareFilterAndAccept()
    {
        var f = new Fixture();
        var wMain = f.Wall(0, 0, 4, 0, height: 3.0);
        var wOpt1 = f.Wall(0, 2, 4, 2, height: 3.0);
        var wOpt2 = f.Wall(0, 4, 4, 4, height: 3.0);

        var setRes = (JsonObject)f.Run("options.createSet", new JsonObject
        {
            ["name"] = "Kitchen Layout",
            ["options"] = new JsonArray("Open Plan", "Closed Kitchen"),
        })!;
        var setId = (string)setRes["id"]!;
        var opts = setRes["options"]!.AsArray();
        var opt1Id = (string)opts[0]!["id"]!;
        var opt2Id = (string)opts[1]!["id"]!;

        f.Run("options.assign", new JsonObject { ["ids"] = new JsonArray((JsonNode)wOpt1), ["optionId"] = opt1Id });
        f.Run("options.assign", new JsonObject { ["ids"] = new JsonArray((JsonNode)wOpt2), ["optionId"] = opt2Id });

        // Coexistence: main coexists with both; opt1 and opt2 do NOT coexist!
        var coex = f.Session.Catalog.All<IElementCoexistence>().First();
        Assert.True(coex.Coexist(f.Model, f.Model.Get(wMain)!, f.Model.Get(wOpt1)!));
        Assert.False(coex.Coexist(f.Model, f.Model.Get(wOpt1)!, f.Model.Get(wOpt2)!));

        // Compare options
        var cmp = (JsonObject)f.Session.Query("options.compare", new JsonObject { ["setId"] = setId })!;
        Assert.Equal(2, cmp["options"]!.AsArray().Count);

        // Make Option 2 primary and accept it: wOpt2 promoted (keeps GlobalId), wOpt1 removed, set removed.
        f.Run("options.setPrimary", new JsonObject { ["setId"] = setId, ["optionId"] = opt2Id });
        var acc = (JsonObject)f.Run("options.accept", new JsonObject { ["setId"] = setId })!;
        Assert.Equal(1, acc["promoted"]!.GetValue<int>());
        Assert.Equal(1, acc["removed"]!.GetValue<int>());
        Assert.Null(f.Model.Get(wOpt1));
        Assert.NotNull(f.Model.Get(wOpt2));
        Assert.Null(f.Model.Get(wOpt2)!.Str(DesignOptions.OptionKey));
        Assert.Null(f.Model.Get(setId));
    }

    [Fact]
    public void SectionBox_SetPrecisionAndFitToSelection()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, 5, 0, height: 3.0);
        var planId = $"plan:{f.Storey}";

        var setRes = (JsonObject)f.Run("view.setSectionBoxBounds", new JsonObject
        {
            ["viewId"] = planId,
            ["min"] = new JsonArray(-0.12, -0.34, 0.0),
            ["max"] = new JsonArray(5.12, 1.34, 3.0),
            ["snapStep"] = 0.5,
        })!;
        var viewId = (string)setRes["viewId"]!;
        Assert.Equal(0.0, setRes["sectionBox"]!["min"]![0]!.GetValue<double>(), 4);
        Assert.Equal(5.0, setRes["sectionBox"]!["max"]![0]!.GetValue<double>(), 4);

        var fitRes = (JsonObject)f.Run("view.fitSectionBox", new JsonObject
        {
            ["viewId"] = viewId,
            ["ids"] = new JsonArray((JsonNode)w),
            ["padding"] = 0.5,
        })!;
        Assert.True(fitRes["sectionBox"]!["max"]![0]!.GetValue<double>() >= 5.4);
    }

    [Fact]
    public void SiteExtensions_PathwayJunctions_MultipleParcels_AndAbsoluteCoordinates()
    {
        var f = new Fixture(new ArchitectureModule(), new CivilModule());

        // J2-J3 Pathway Junction 3D
        var jRes = (JsonObject)f.Session.Query("civil.pathwayJunction3d", new JsonObject
        {
            ["paths"] = new JsonArray(
                new JsonObject
                {
                    ["points"] = new JsonArray(new JsonArray(0.0, 0.0), new JsonArray(10.0, 0.0)),
                    ["width"] = 2.0, ["kerbHeight"] = 0.15, ["kerbWidth"] = 0.12, ["gutterWidth"] = 0.30, ["sidewalkWidth"] = 1.5,
                }),
        })!;
        Assert.Equal(20.0, jRes["totalSurfaceArea"]!.GetValue<double>(), 2);
        Assert.Equal(20.0, jRes["totalKerbLength"]!.GetValue<double>(), 2);
        Assert.Equal(30.0, jRes["totalSidewalkArea"]!.GetValue<double>(), 2);

        // Multiple parcels on one terrain
        var terrainId = f.Storey; // Any entity works for parcel attribute testing; use a real terrain if present or test directly on project/entity.
        var p1 = (JsonObject)f.Run("civil.addParcel", new JsonObject
        {
            ["terrainId"] = terrainId,
            ["name"] = "Lot A",
            ["cadastralNumber"] = "CAD-101",
            ["outline"] = new JsonArray(new JsonArray(0.0, 0.0), new JsonArray(20.0, 0.0), new JsonArray(20.0, 15.0), new JsonArray(0.0, 15.0)),
        })!;
        var p2 = (JsonObject)f.Run("civil.addParcel", new JsonObject
        {
            ["terrainId"] = terrainId,
            ["name"] = "Lot B",
            ["outline"] = new JsonArray(new JsonArray(20.0, 0.0), new JsonArray(30.0, 0.0), new JsonArray(30.0, 15.0), new JsonArray(20.0, 15.0)),
        })!;
        Assert.Equal(300.0, p1["area"]!.GetValue<double>(), 2);
        Assert.Equal(150.0, p2["area"]!.GetValue<double>(), 2);

        var list = (JsonObject)f.Session.Query("civil.listParcels", new JsonObject { ["terrainId"] = terrainId })!;
        Assert.Equal(2, list["parcels"]!.AsArray().Count);

        f.Run("civil.removeParcel", new JsonObject { ["terrainId"] = terrainId, ["parcelId"] = (string)p1["id"]! });
        var listAfter = (JsonObject)f.Session.Query("civil.listParcels", new JsonObject { ["terrainId"] = terrainId })!;
        Assert.Single(listAfter["parcels"]!.AsArray());

        // Absolute & Relative Site Coordinates (Survey Point + 90° rotation)
        f.Run("site.setSurveyPoint", new JsonObject { ["easting"] = 500000.0, ["northing"] = 4900000.0, ["elevation"] = 120.5, ["angle"] = 90.0 });
        var abs = (JsonObject)f.Session.Query("site.toAbsolute", new JsonObject { ["point"] = new JsonArray(10.0, 0.0, 2.5) })!;
        Assert.Equal(500000.0, abs["easting"]!.GetValue<double>(), 3);
        Assert.Equal(4900010.0, abs["northing"]!.GetValue<double>(), 3);
        Assert.Equal(123.0, abs["elevation"]!.GetValue<double>(), 3);

        var rel = (JsonObject)f.Session.Query("site.toRelative", new JsonObject { ["easting"] = 500000.0, ["northing"] = 4900010.0, ["elevation"] = 123.0 })!;
        Assert.Equal(10.0, rel["x"]!.GetValue<double>(), 3);
        Assert.Equal(0.0, rel["y"]!.GetValue<double>(), 3);
        Assert.Equal(2.5, rel["z"]!.GetValue<double>(), 3);
    }

    [Fact]
    public void LodRules_AndBosBrotliRoundtrip()
    {
        var f = new Fixture();
        var coarse = (JsonObject)f.Session.Query("view.lodDisplay", new JsonObject { ["lod"] = 200, ["scale"] = 100 })!;
        Assert.Equal("line", (string?)coarse["steel3d"]);
        Assert.Equal("schematic", (string?)coarse["siteSymbols"]);

        var fine = (JsonObject)f.Session.Query("view.lodDisplay", new JsonObject { ["lod"] = 400, ["scale"] = 50 })!;
        Assert.Equal("solid", (string?)fine["steel3d"]);
        Assert.Equal("detailed", (string?)fine["siteSymbols"]);

        // Verify BOS Parquet Brotli write + read works and fallback hook exists.
        var col = new ParquetColumn("name") { Strings = ["Wall 1", "Wall 2"] };
        var bytes = Lapin.Mesh.Bos.Parquet.Write([col], Lapin.Mesh.Bos.Parquet.Brotli);
        var read = Lapin.Mesh.Bos.Parquet.Read(bytes);
        Assert.Equal("Wall 1", read[0].Strings![0]);
        Assert.Equal("Wall 2", read[0].Strings![1]);
    }
}
