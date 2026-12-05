using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The IFC export's owner history (forum topic 387, GitHub issue 138, decision 1198): an option, off by default, for readers that
/// stop on a file without one (CYPECAD MEP 2027.a, with spaces). On, one IfcOwnerHistory (the project information's author and
/// designer, Lapin and its version, NOCHANGE, the export's time) that every rooted entity refers to; the GlobalIds as they were;
/// the choice kept on the project. Off, the file as it was.
/// </summary>
public sealed class IfcOwnerHistoryTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-owner-history").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    /// <summary>A 5 × 4 m box of walls with a room inside, a door, a floor: spaces, types, materials, property sets and quantities.</summary>
    static Fixture House()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var type = f.Type("Core 20", ("Brick", 0.2, true));
        f.Wall(0, 0, 5, 0, type); f.Wall(5, 0, 5, 4, type); f.Wall(5, 4, 0, 4, type); f.Wall(0, 4, 0, 0, type);
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 2, ["name"] = "Living" });
        return f;
    }

    string Export(Fixture f, string name, IfcExportOptions? options = null)
    {
        var path = Path.Combine(_dir, name);
        IfcExport.Write(f.Session, path, options);
        return path;
    }

    static IEnumerable<string> Lines(string path) => File.ReadAllLines(path).Where(l => !l.StartsWith("FILE_NAME", StringComparison.Ordinal));

    static Dictionary<string, string> Ids(StepFile file) =>
        file.Rooted.ToDictionary(e => (string)e[0]!, e => e.Type);

    [Fact]
    public void Off_by_default_no_owner_history_and_the_file_unchanged()
    {
        var f = House();
        var path = Export(f, "default.ifc");
        var file = StepFile.Read(path);
        Assert.Empty(file.OfType("IFCOWNERHISTORY"));
        Assert.All(file.Rooted, e => Assert.Null(e[1]));
        Assert.Equal(Lines(path), Lines(Export(f, "off.ifc", new IfcExportOptions(OwnerHistory: false))));
    }

    [Theory]
    [InlineData("IFC4")]
    [InlineData("IFC4X3")]
    public void On_every_rooted_entity_refers_to_one_owner_history_and_the_ids_stay(string schema)
    {
        var f = House();
        f.Run("project.setInfo", new JsonObject { ["author"] = "Ana Pop", ["designer"] = "Studio Exemplu SRL" });
        var plain = StepFile.Read(Export(f, "plain.ifc", new IfcExportOptions(schema)));
        var path = Export(f, "owned.ifc", new IfcExportOptions(schema, OwnerHistory: true));
        var file = StepFile.Read(path);

        var oh = Assert.Single(file.OfType("IFCOWNERHISTORY"));
        Assert.Equal("NOCHANGE", Assert.IsType<StepEnum>(oh[3]).Value);
        Assert.Null(oh[4]);
        var created = DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(oh[7], System.Globalization.CultureInfo.InvariantCulture));
        Assert.InRange(created, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(1));

        var user = file.Get(oh[0])!;
        Assert.Equal("IFCPERSONANDORGANIZATION", user.Type);
        Assert.Equal("Ana Pop", (string?)file.Get(user[0])![1]);
        Assert.Equal("Studio Exemplu SRL", (string?)file.Get(user[1])![1]);
        var app = file.Get(oh[1])!;
        Assert.Equal("IFCAPPLICATION", app.Type);
        Assert.Equal(IfcExport.ApplicationDeveloper, (string?)file.Get(app[0])![1]);
        Assert.Equal(Session.AppVersion, (string?)app[1]);
        Assert.Equal(f.Session.Product.Name, (string?)app[2]); // the product's name: Lapin, or an edition's
        Assert.Equal("Lapin", (string?)app[3]);

        // Every rooted entity (the project, the spaces, the walls, the types, the relationships, the property sets) refers to it…
        Assert.NotEmpty(file.OfType("IFCSPACE"));
        Assert.All(file.Rooted, e => Assert.Equal(new StepRef(oh.Id), e[1]));
        // …and nothing else does: a property, a quantity or a material is no IfcRoot.
        var rooted = file.Rooted.Select(e => e.Id).ToHashSet();
        foreach (var e in file.Entities.Values.Where(e => e.Type != "IFCOWNERHISTORY" && e.Args.Count > 1 && e[1] is StepRef r && r.Id == oh.Id))
            Assert.Contains(e.Id, rooted);
        Assert.All(file.OfType("IFCPROPERTYSINGLEVALUE").Concat(file.OfType("IFCQUANTITYAREA")).Concat(file.OfType("IFCMATERIAL")), e => Assert.IsNotType<StepRef>(e[1]));

        // The same entities with the same GlobalIds as without it.
        Assert.Equal(Ids(plain), Ids(file));

        // Lapin reads it back.
        var g = new Fixture(new ArchitectureModule(), new StructureModule());
        g.Session.New(plain: true);
        IfcImport.Run(g.Session, path, null, out _);
        Assert.Single(g.Model.OfClass(IfcClass.Space));
    }

    [Fact]
    public void Without_project_information_the_owning_user_is_a_neutral_one()
    {
        var file = StepFile.Read(Export(House(), "neutral.ifc", new IfcExportOptions(OwnerHistory: true)));
        var user = file.Get(Assert.Single(file.OfType("IFCOWNERHISTORY"))[0])!;
        var person = file.Get(user[0])!;
        Assert.Equal("", (string?)person[1]);
        Assert.Equal("", (string?)person[2]);
        Assert.Equal("", (string?)file.Get(user[1])![1]);
    }

    [Fact]
    public void The_projects_setting_is_kept_and_undone_in_one_step()
    {
        var f = House();
        Assert.False(IfcOwnerHistorySetting.Of(f.Model));
        f.Run("project.setIfcOwnerHistory", new JsonObject { ["on"] = true });
        Assert.True(IfcOwnerHistorySetting.Of(f.Model));
        // An export that does not say takes the project's setting; one that says, what it says.
        Assert.Single(StepFile.Read(Export(f, "kept.ifc")).OfType("IFCOWNERHISTORY"));
        Assert.Empty(StepFile.Read(Export(f, "asked-off.ifc", new IfcExportOptions(OwnerHistory: false))).OfType("IFCOWNERHISTORY"));
        f.Session.Undo();
        Assert.False(IfcOwnerHistorySetting.Of(f.Model));
        Assert.Empty(StepFile.Read(Export(f, "undone.ifc")).OfType("IFCOWNERHISTORY"));
    }

    [Theory]
    [InlineData("IFCWALL", true)]
    [InlineData("IFCSPACE", true)]
    [InlineData("IFCRELAGGREGATES", true)]
    [InlineData("IFCPROPERTYSET", true)]
    [InlineData("IFCELEMENTQUANTITY", true)]
    [InlineData("IFCSTRUCTURALLOADCASE", true)]
    [InlineData("IFCALIGNMENTSEGMENT", true)]
    [InlineData("IFCPROPERTYSINGLEVALUE", false)]
    [InlineData("IFCQUANTITYLENGTH", false)]
    [InlineData("IFCMATERIAL", false)]
    [InlineData("IFCSURFACESTYLE", false)]
    [InlineData("IFCSTRUCTURALLOADSINGLEFORCE", false)]
    [InlineData("IFCALIGNMENTHORIZONTALSEGMENT", false)]
    public void A_class_is_told_rooted_or_a_resource(string entity, bool rooted)
    {
        var step = new Step { OwnerHistory = "#1" };
        var id = step.Add(entity, Step.S("0123456789ABCDEFGHIJKL"), Step.Null, Step.S("x"));
        var file = StepFile.Parse($"ISO-10303-21;HEADER;ENDSEC;DATA;\n{Encoding(step)}ENDSEC;END-ISO-10303-21;");
        Assert.Equal(rooted, file.Entities[int.Parse(id[1..])][1] is StepRef);
    }

    static string Encoding(Step s) => System.Text.Encoding.UTF8.GetString(s.ToArray("x", "x")).Split("DATA;\n")[1].Split("ENDSEC;")[0];
}
