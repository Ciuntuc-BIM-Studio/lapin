using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A part that says its own IFC kind (<see cref="GeometryPart.Ifc"/>, contract 1.4, decision 1137): an extension's element written
/// as an IfcElementAssembly over its parts (a greenhouse: hoops IfcMember, film IfcCovering ROOFING) gets each part as the class it
/// names, its predefined type when the class has it, else user-defined and named; parts that say nothing keep the export's table;
/// each part's GlobalId comes from the element's and the part's key, so it stays as long as they do.
/// </summary>
public sealed class PartIfcClassTests
{
    const string Class = "LapinTestShelter";

    sealed class Shelter : ILapinModule
    {
        public string Id => "shelter";
        public string Name => "Shelter";
        public void Register(IModuleRegistry r)
        {
            r.Class(new(Class, "Shelter", []));
            r.Geometry(Class, (e, _, _) =>
            {
                static Solid Box(double x) => Prism.ExtrudeFootprint([new(x, 0), new(x + 0.1, 0), new(x + 0.1, 0.1), new(x, 0.1)], 0, 2)!;
                return new ElementGeometry(
                [
                    new GeometryPart("Hoop", "#999999", Box(0), Key: "hoop:1") { Ifc = new PartIfcClass("IfcMember", "USERDEFINED", "Hoop") },
                    new GeometryPart("Purlin", "#999999", Box(1), Key: "purlin:1") { Ifc = new PartIfcClass("IfcMember", "PURLIN") },
                    new GeometryPart("Film", "#dde8ee", Box(2), Key: "film") { Ifc = new PartIfcClass("IfcCovering", "ROOFING") },
                    new GeometryPart("Stake", "#666666", Box(3), Key: "anchors") { Ifc = new PartIfcClass("IfcDiscreteAccessory", "GROUNDANCHOR", "Ground anchor") },
                    new GeometryPart("Odd", "#666666", Box(4), Key: "odd") { Ifc = new PartIfcClass("IfcNoSuchThing") },
                    new GeometryPart("Diagonal", "#666666", Box(5), Key: "diagonals"),
                ], [new PlanItem("symbol", true, [new(0, 0), new(6, 0), new(6, 1), new(0, 1)])]);
            });
            r.Command("add", "Add", (ctx, a) =>
            {
                var e = new Entity(ctx.NewId(), Class, "Shelter", new JsonObject { ["exportAs"] = "IfcElementAssembly", ["objectType"] = "Polytunnel" }, "USERDEFINED");
                ctx.Add(e);
                Spatial.Contain(ctx, (string)a["storeyId"]!, e.Id);
                return new JsonObject { ["id"] = e.Id };
            });
        }
    }

    [Fact]
    public void An_assemblys_parts_are_written_as_the_classes_they_name_with_their_ids_from_their_keys()
    {
        var f = new Fixture(new Shelter());
        f.Run("shelter.add", new JsonObject { ["storeyId"] = f.Storey });
        var path = Path.Combine(Path.GetTempPath(), $"lapin-partifc-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path, new IfcExportOptions("IFC4"));
            var step = StepFile.Read(path);
            var asm = Assert.Single(step.OfType("IFCELEMENTASSEMBLY"));
            Assert.Equal("Polytunnel", asm[4] as string);
            var members = step.OfType("IFCMEMBER").ToList();
            Assert.Equal(3, members.Count);
            Assert.Contains(members, m => m[8] is StepEnum { Value: "USERDEFINED" } && m[4] as string == "Hoop");
            Assert.Contains(members, m => m[8] is StepEnum { Value: "PURLIN" });
            // A part that says nothing keeps the export's table: an assembly's diagonals a brace.
            Assert.Contains(members, m => m[8] is StepEnum { Value: "BRACE" });
            Assert.True(Assert.Single(step.OfType("IFCCOVERING"))[8] is StepEnum { Value: "ROOFING" });
            // A predefined type the class has not (IFC4's discrete accessory has no ground anchor): user-defined, named.
            var stake = Assert.Single(step.OfType("IFCDISCRETEACCESSORY"));
            Assert.True(stake[8] is StepEnum { Value: "USERDEFINED" });
            Assert.Equal("Ground anchor", stake[4] as string);
            // A class the schema has not: a proxy named by the part.
            Assert.Contains(step.OfType("IFCBUILDINGELEMENTPROXY"), x => x[4] as string == "Odd");
            // Each part's GlobalId from the element's and its key: written again, the same.
            var ids = members.Select(m => (string)m[0]!).ToHashSet();
            IfcExport.Write(f.Session, path, new IfcExportOptions("IFC4"));
            Assert.Equal(ids, StepFile.Read(path).OfType("IFCMEMBER").Select(m => (string)m[0]!).ToHashSet());
        }
        finally { File.Delete(path); }
    }
}
