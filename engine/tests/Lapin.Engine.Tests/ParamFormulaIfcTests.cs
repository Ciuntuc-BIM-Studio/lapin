using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Lapin's own parameters through IFC (decision 1016): the export writes a formula's value and, as the property's description,
/// the formula (<c>= …</c>); Lapin's import makes the same parameters again on the recognised element, the formula a formula
/// (worked out again, never stored), a plain value a value. The Revit import writes a family's formulas this way.
/// </summary>
public sealed class ParamFormulaIfcTests
{
    [Fact]
    public void A_walls_parameters_and_formulas_come_back_from_its_IFC()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 5, 0);
        void Set(string name, JsonObject more)
        {
            var a = new JsonObject { ["ids"] = new JsonArray(wall), ["name"] = name };
            foreach (var (k, v) in more) a[k] = v?.DeepClone();
            f.Run("element.setParam", a);
        }
        Set("Courses", new JsonObject { ["kind"] = "number", ["value"] = 12 });
        Set("Leg height", new JsonObject { ["kind"] = "length", ["value"] = 0.152 });
        Set("Depth", new JsonObject { ["formula"] = "height + LegHeight" });
        var path = Path.Combine(Path.GetTempPath(), $"lapin-param-formulas-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            Assert.Contains("'= height + LegHeight'", File.ReadAllText(path));
            var g = new Fixture(new ArchitectureModule());
            IfcImport.Run(g.Session, path, null, out _);
            var w = g.Model.OfClass(IfcClass.Wall).Single();
            Assert.False(StoredBodies.Has(w));
            var ps = (w.Attrs["params"] as JsonArray)!.OfType<JsonObject>().ToDictionary(p => (string)p["name"]!);
            Assert.Equal(12, (double)ps["Courses"]["value"]!);
            Assert.Equal(("length", 0.152), ((string)ps["Leg height"]["kind"]!, (double)ps["Leg height"]["value"]!));
            Assert.Equal("height + LegHeight", (string)ps["Depth"]["formula"]!);
            Assert.Null(ps["Depth"]["value"]);
            Assert.Equal((w.Num("height") + 0.152).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), TagText.Value(g.Model, w, "Depth"));
        }
        finally { File.Delete(path); }
    }
}
