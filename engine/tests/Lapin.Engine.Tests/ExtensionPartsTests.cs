using System.Text.Json.Nodes;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The extension hooks of contract 1.5 (decisions 5015–5016): an extension's engine half makes part types of bodies and places
/// them (<see cref="IPartImports"/>), and reads a STEP file through Lapin's STEP import as data (<see cref="StepProducts"/>).
/// </summary>
public class ExtensionPartsTests
{
    /// <summary>A fake extension: <c>fakeext.import</c> brings in a type of two boxes and three placed parts of it, one command.</summary>
    sealed class FakeExtension : ILapinModule
    {
        public string Id => "fakeext";
        public string Name => "Fake extension";
        public Func<PartImport>? Next;
        public PartImportResult? Last;

        public void Register(IModuleRegistry r) =>
            r.Command("import", "Import fake parts", (ctx, _) =>
            {
                var imports = ctx.Services.Get<IPartImports>() ?? throw new CommandException("No Studio.");
                Last = imports.Import(ctx, Next!());
                return null;
            });
    }

    /// <summary>A box's triangles, from <paramref name="min"/> to <paramref name="max"/> (metres), outward.</summary>
    static (List<Vec3> V, List<(int, int, int)> T) Box(Vec3 min, Vec3 max)
    {
        var v = new List<Vec3>();
        for (var i = 0; i < 8; i++) v.Add(new Vec3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z));
        List<(int, int, int)> t =
        [
            (0, 2, 1), (1, 2, 3), (4, 5, 6), (5, 7, 6), (0, 1, 4), (1, 5, 4),
            (2, 6, 3), (3, 6, 7), (0, 4, 2), (2, 4, 6), (1, 3, 5), (3, 7, 5),
        ];
        return (v, t);
    }

    static PartBodyImport Body(string name, Vec3 min, Vec3 max, string? material = null, string? colour = null)
    {
        var (v, t) = Box(min, max);
        return new PartBodyImport(name, v, t) { Material = material, Colour = colour };
    }

    static PartPlacement Move(double x, double y, double z) => PartPlacement.Identity with { Origin = new Vec3(x, y, z) };

    static PartImport Shelf(string name = "Shelf", int instances = 3, double boardLength = 0.6) => new("fakeext",
        [
            new PartTypeImport("design/shelf", name,
                [Body("Side", new Vec3(0, 0, 0), new Vec3(0.018, 0.3, 0.72), "Oak", "#b5895a"), Body("Board", new Vec3(0.018, 0, 0), new Vec3(boardLength, 0.3, 0.018), colour: "#d9c3a0")])
            {
                PropertySet = "Lapin_Fake", Properties = new Dictionary<string, string> { ["Source"] = "shelf.fake", ["Revision"] = "A" },
            },
        ],
        [
            new PartInstanceImport("occ/1", "design/shelf", Move(0, 0, 0)),
            new PartInstanceImport("occ/2", "design/shelf", Move(2, 0, 0)) { Name = "Shelf 2" },
            .. instances >= 3 ? [new PartInstanceImport("occ/3", "design/shelf", Move(4, 1, 0.5))] : Array.Empty<PartInstanceImport>(),
        ]);

    static (Fixture F, FakeExtension X) Setup()
    {
        var x = new FakeExtension();
        return (new Fixture(new DraftingModule(), new StudioModule(), x), x);
    }

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    static (Vec3 Min, Vec3 Max) Extent(Fixture f, string id)
    {
        var l = f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        return (new(l.Min(p => p.X), l.Min(p => p.Y), l.Min(p => p.Z)), new(l.Max(p => p.X), l.Max(p => p.Y), l.Max(p => p.Z)));
    }

    [Fact]
    public void A_type_of_two_bodies_comes_in_with_three_placed_parts_in_one_undo_step()
    {
        var (f, x) = Setup();
        var before = f.Model.Entities.Count();
        x.Next = () => Shelf();
        f.Run("fakeext.import", []);
        var r = x.Last!;
        Assert.Empty(r.Problems);
        var type = f.Model.Get(Assert.Single(r.Types).Id)!;
        Assert.Equal(Parts.TypeClass, type.Class);
        Assert.Equal("Shelf", type.Name);
        Assert.Equal(IfcClass.BuildingElementProxy, (string?)Parts.DefOf(type)!["ifcClass"]);
        Assert.Equal(2, Parts.DefOf(type)!["bodies"]!.AsArray().Count);
        Assert.Equal(3, r.Instances.Count);
        // The extension's own set on the type, never Pset_.
        var props = type.Attrs["params"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.All(props, p => Assert.Equal("Lapin_Fake", (string?)p["pset"]));
        Assert.Contains(props, p => (string?)p["name"] == "Revision" && (string?)p["value"] == "A");
        // Each placed part is the type's bodies where the import put it: the side and the board, 0.018×0.3×0.72 + 0.582×0.3×0.018.
        var volume = 0.018 * 0.3 * 0.72 + (0.6 - 0.018) * 0.3 * 0.018;
        foreach (var i in r.Instances)
        {
            var e = f.Model.Get(i.Id)!;
            Assert.True(Parts.IsInstance(e));
            Assert.Equal(type.Id, Parts.TypeOf(f.Model, e)!.Id);
            Assert.Equal(volume, Volume(f, i.Id), 9);
        }
        var third = Extent(f, r.Instances[2].Id);
        Assert.True((third.Min - new Vec3(4, 1, 0.5)).Length < 1e-9 && (third.Max - new Vec3(4.6, 1.3, 1.22)).Length < 1e-9, $"{third}");
        Assert.Equal("Shelf 2", f.Model.Get(r.Instances[1].Id)!.Name);
        // Materials: the one named, and the colour alone made one.
        Assert.NotNull(Materials.Find(f.Model, "Oak"));
        Assert.Equal("#d9c3a0", Materials.Find(f.Model, "Colour #d9c3a0")!.Str("color"));
        // Instanced: the three share one body.
        var keys = r.Instances.Select(i => Parts.BuildShared(f.Model.Get(i.Id)!, f.Model).Shared!.Body).Distinct().ToList();
        Assert.Single(keys);

        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
    }

    [Fact]
    public void Imported_again_by_its_keys_the_type_and_its_parts_keep_their_GlobalIds_and_the_user_s_changes()
    {
        var (f, x) = Setup();
        x.Next = () => Shelf();
        f.Run("fakeext.import", []);
        var first = x.Last!;
        var typeId = first.Types[0].Id;
        var ids = first.Instances.Select(i => i.Id).ToList();
        // The user remaps the type in Lapin: its class and a body's material, and renames it.
        var walnut = (string)f.Run("material.create", new JsonObject { ["name"] = "Walnut", ["color"] = "#5a3a22" })!["id"]!;
        var def = Parts.DefOf(f.Model.Get(typeId))!.DeepClone().AsObject();
        def["ifcClass"] = "IfcFurniture";
        def["bodies"]![0]!["material"] = walnut;
        f.Run("studio.updatePart", new JsonObject { ["id"] = typeId, ["def"] = def, ["name"] = "Bookshelf" });
        Assert.Equal("IfcFurniture", f.Model.Get(ids[0])!.Str("exportAs"));

        // Imported again, the board longer and the third occurrence gone.
        x.Next = () => Shelf(instances: 2, boardLength: 0.8);
        f.Run("fakeext.import", []);
        var again = x.Last!;
        Assert.Empty(again.Problems);
        Assert.Equal(typeId, again.Types[0].Id);
        Assert.False(again.Types[0].Created);
        Assert.Equal(["name", "ifcClass", "material:Side"], again.Types[0].Kept);
        Assert.Equal(ids.Take(2), again.Instances.Select(i => i.Id));
        Assert.All(again.Instances, i => Assert.False(i.Created));
        Assert.Equal(1, again.Removed);
        Assert.Null(f.Model.Get(ids[2]));
        var type = f.Model.Get(typeId)!;
        Assert.Equal("Bookshelf", type.Name);
        Assert.Equal("IfcFurniture", (string?)Parts.DefOf(type)!["ifcClass"]);
        Assert.Equal(walnut, (string?)Parts.DefOf(type)!["bodies"]![0]!["material"]);
        Assert.Equal("IfcFurniture", f.Model.Get(ids[0])!.Str("exportAs"));
        // The new geometry: the board 0.8 m long now.
        Assert.Equal(0.018 * 0.3 * 0.72 + (0.8 - 0.018) * 0.3 * 0.018, Volume(f, ids[0]), 9);
        // The types as they stand, the user's remapping in them (what a translation profile is saved from).
        var listed = Assert.Single(f.Session.Catalog.All<IPartImports>()).Types(f.Model, "fakeext");
        Assert.Equal("Walnut", Assert.Single(listed).Materials["Side"]);
        Assert.Equal(2, listed[0].Instances);
    }

    [Fact]
    public void A_placement_turned_about_any_axis_or_mirrored_is_kept_whole()
    {
        var (f, x) = Setup();
        // Turned a quarter about x (y → z), then moved: the side lies down.
        var lying = new PartPlacement(new Vec3(1, 2, 3), new Vec3(1, 0, 0), new Vec3(0, 0, 1), new Vec3(0, -1, 0));
        // Mirrored in x and turned a quarter about z.
        var mirrored = new PartPlacement(new Vec3(0, 0, 0), new Vec3(0, -1, 0), new Vec3(-1, 0, 0), Vec3.UnitZ);
        x.Next = () => new PartImport("fakeext",
            [new PartTypeImport("t", "Side", [Body("Side", new Vec3(0, 0, 0), new Vec3(0.018, 0.3, 0.72))])],
            [new PartInstanceImport("lying", "t", lying), new PartInstanceImport("mirrored", "t", mirrored), new PartInstanceImport("scaled", "t", lying with { X = new Vec3(2, 0, 0) })]);
        f.Run("fakeext.import", []);
        var r = x.Last!;
        Assert.Contains(r.Problems, p => p.Key == "scaled" && p.Reason.Contains("scales", StringComparison.Ordinal));
        var a = Extent(f, r.Instances[0].Id);
        Assert.True((a.Min - new Vec3(1, 2 - 0.72, 3)).Length < 1e-9 && (a.Max - new Vec3(1.018, 2, 3.3)).Length < 1e-9, $"{a}");
        Assert.NotNull(f.Model.Get(r.Instances[0].Id)!.Attrs[Parts.TiltKey]);
        var m = f.Model.Get(r.Instances[1].Id)!;
        Assert.True(m.Bool("mirror"));
        Assert.Null(m.Attrs[Parts.TiltKey]);
        var b = Extent(f, m.Id);
        // x → −y, y → −x: the side spans x −0.3…0, y −0.018…0.
        Assert.True((b.Min - new Vec3(-0.3, -0.018, 0)).Length < 1e-9 && (b.Max - new Vec3(0, 0, 0.72)).Length < 1e-9, $"{b}");
        Assert.Equal(0.018 * 0.3 * 0.72, Volume(f, m.Id), 9);
    }

    [Fact]
    public void An_open_body_is_left_out_with_why_and_a_Pset_set_is_refused()
    {
        var (f, x) = Setup();
        var (v, t) = Box(Vec3.Zero, new Vec3(1, 1, 1));
        t.RemoveAt(0);
        x.Next = () => new PartImport("fakeext",
            [new PartTypeImport("open", "Open", [new PartBodyImport("Lid", v, t)]), new PartTypeImport("ok", "Ok", [Body("B", Vec3.Zero, new Vec3(1, 1, 1))])],
            [new PartInstanceImport("1", "open", PartPlacement.Identity), new PartInstanceImport("2", "ok", PartPlacement.Identity)]);
        f.Run("fakeext.import", []);
        var r = x.Last!;
        Assert.Contains(r.Problems, p => p.Key == "open" && p.Reason.Contains("do not close", StringComparison.Ordinal));
        Assert.Contains(r.Problems, p => p.Key == "1" && p.Reason.Contains("not brought in", StringComparison.Ordinal));
        Assert.Single(r.Types);
        Assert.Single(r.Instances);
        // Told before importing as the import tells it.
        IPartImports check = new ExtensionParts();
        Assert.Contains("do not close", check.Check(new PartBodyImport("Lid", v, t)), StringComparison.Ordinal);
        Assert.Null(check.Check(Body("B", Vec3.Zero, new Vec3(1, 1, 1))));

        // All of a type or none: one body of two that closes no solid keeps the whole type out, never a part with a piece missing.
        x.Next = () => new PartImport("fakeext",
            [new PartTypeImport("half", "Half", [Body("A", Vec3.Zero, new Vec3(1, 1, 1)), new PartBodyImport("B", v, t)])],
            [new PartInstanceImport("3", "half", PartPlacement.Identity)]) { RemoveMissing = false };
        f.Run("fakeext.import", []);
        Assert.Contains(x.Last!.Problems, p => p.Key == "half" && p.Reason.Contains("1 of its 2 bodies", StringComparison.Ordinal));
        Assert.Empty(x.Last!.Types);

        x.Next = () => Shelf() with { Types = [Shelf().Types[0] with { PropertySet = "Pset_Mine" }] };
        Assert.Contains("Pset_", Assert.ThrowsAny<CommandException>(() => f.Run("fakeext.import", [])).Message);
    }

    [Fact]
    public void A_body_wound_partly_backwards_is_faced_out_and_a_hollow_kept_hollow()
    {
        var (f, x) = Setup();
        // A box whose top two triangles are wound inwards (a reader that turned one face round).
        var (v, t) = Box(Vec3.Zero, new Vec3(1, 1, 1));
        for (var i = 0; i < 2; i++) { var (a, b, c) = t[i]; t[i] = (a, c, b); }
        // A hollow box: its outside facing out, its 0.5 m hollow facing in, as one body (a shell 0.25 m thick).
        var (ov, ot) = Box(Vec3.Zero, new Vec3(1, 1, 1));
        var (iv, it) = Box(new Vec3(0.25, 0.25, 0.25), new Vec3(0.75, 0.75, 0.75));
        var hv = ov.Concat(iv).ToList();
        var ht = ot.Concat(it.Select(q => (q.Item1 + ov.Count, q.Item3 + ov.Count, q.Item2 + ov.Count))).ToList();
        // And a whole box given inside out.
        var (rv, rt) = Box(Vec3.Zero, new Vec3(1, 2, 1));
        x.Next = () => new PartImport("fakeext",
            [new PartTypeImport("lid", "Lid", [new PartBodyImport("Lid", v, t)]), new PartTypeImport("hollow", "Hollow", [new PartBodyImport("Shell", hv, ht)]),
             new PartTypeImport("inside-out", "Inside out", [new PartBodyImport("Block", rv, rt.Select(q => (q.Item1, q.Item3, q.Item2)).ToList())])],
            [new PartInstanceImport("1", "lid", PartPlacement.Identity), new PartInstanceImport("2", "hollow", PartPlacement.Identity),
             new PartInstanceImport("3", "inside-out", PartPlacement.Identity)]);
        f.Run("fakeext.import", []);
        var r = x.Last!;
        Assert.Empty(r.Problems);
        Assert.Equal(1, Volume(f, r.Instances.Single(i => i.Key == "1").Id), 9);
        Assert.Equal(1 - 0.125, Volume(f, r.Instances.Single(i => i.Key == "2").Id), 9);
        Assert.Equal(2, Volume(f, r.Instances.Single(i => i.Key == "3").Id), 9);
    }

    /// <summary>A fake extension's remap: a translation profile applied to an imported type, as the type's own editing does it.</summary>
    sealed class Remapper : ILapinModule
    {
        public string Id => "remapext";
        public string Name => "Remapper";
        public PartImported? Last;

        public void Register(IModuleRegistry r) =>
            r.Command("remap", "Remap", (ctx, a) =>
            {
                Last = ctx.Services.Get<IPartImports>()!.Remap(ctx, "fakeext", (string)a["key"]!, new PartRemap
                {
                    IfcClass = "IfcFurniture", PredefinedType = "SHELF", Materials = new Dictionary<string, string> { ["Board"] = "Birch" },
                });
                return null;
            });
    }

    [Fact]
    public void A_profile_remaps_an_imported_type_and_its_placed_parts_follow_in_one_undo_step()
    {
        var x = new FakeExtension();
        var remap = new Remapper();
        var f = new Fixture(new DraftingModule(), new StudioModule(), x, remap);
        x.Next = () => Shelf();
        f.Run("fakeext.import", []);
        var typeId = x.Last!.Types[0].Id;
        var placed = x.Last.Instances.Select(i => i.Id).ToList();
        f.Run("remapext.remap", new JsonObject { ["key"] = "design/shelf" });
        Assert.Equal(["ifcClass", "material:Board", "predefinedType"], remap.Last!.Kept);
        var type = f.Model.Get(typeId)!;
        Assert.Equal("IfcFurniture", (string?)Parts.DefOf(type)!["ifcClass"]);
        Assert.Equal("SHELF", type.PredefinedType);
        Assert.Equal(Materials.Find(f.Model, "Birch")!.Id, (string?)Parts.DefOf(type)!["bodies"]![1]!["material"]);
        Assert.All(placed, id => Assert.Equal("IfcFurniture", f.Model.Get(id)!.Str("exportAs")));
        Assert.All(placed, id => Assert.Equal("SHELF", f.Model.Get(id)!.PredefinedType));
        f.Session.Undo();
        Assert.Equal(IfcClass.BuildingElementProxy, (string?)Parts.DefOf(f.Model.Get(typeId))!["ifcClass"]);
        Assert.Null(Materials.Find(f.Model, "Birch"));
        // Imported again as it was, the remapping stays: the source gave nothing new. It is the extension's, not the user's, so
        // nothing is reported kept (decision 5359).
        f.Session.Redo();
        f.Run("fakeext.import", []);
        Assert.Empty(x.Last!.Types[0].Kept);
        Assert.Equal("IfcFurniture", (string?)Parts.DefOf(f.Model.Get(typeId))!["ifcClass"]);
        Assert.Equal("SHELF", f.Model.Get(typeId)!.PredefinedType);
        Assert.Equal(Materials.Find(f.Model, "Birch")!.Id, (string?)Parts.DefOf(f.Model.Get(typeId))!["bodies"]![1]!["material"]);
    }

    [Fact]
    public void What_an_extension_remapped_is_updated_by_a_later_import_that_changes_it_but_a_user_s_own_edit_still_wins()
    {
        // Decision 5359 (3), audit P10: an extension's own Remap counted as the user's change, so an import giving a new class or
        // name no longer reached the type.
        var x = new FakeExtension();
        var remap = new Remapper();
        var f = new Fixture(new DraftingModule(), new StudioModule(), x, remap);
        x.Next = () => Shelf();
        f.Run("fakeext.import", []);
        var typeId = x.Last!.Types[0].Id;
        f.Run("remapext.remap", new JsonObject { ["key"] = "design/shelf" });
        // The source now gives a class, a predefined type, a material and a name of its own: each reaches the type.
        PartImport Changed() => new("fakeext",
            [
                new PartTypeImport("design/shelf", "Shelf unit",
                    [Body("Side", new Vec3(0, 0, 0), new Vec3(0.018, 0.3, 0.72), "Oak", "#b5895a"), Body("Board", new Vec3(0.018, 0, 0), new Vec3(0.6, 0.3, 0.018), "Pine", "#e0c890")])
                { IfcClass = "IfcMember", PredefinedType = "USERDEFINED" },
            ], []);
        x.Next = Changed;
        f.Run("fakeext.import", []);
        Assert.Empty(x.Last!.Problems);
        Assert.Empty(x.Last!.Types[0].Kept);
        var type = f.Model.Get(typeId)!;
        Assert.Equal("IfcMember", (string?)Parts.DefOf(type)!["ifcClass"]);
        Assert.Equal("USERDEFINED", type.PredefinedType);
        Assert.Equal("Shelf unit", type.Name);
        Assert.Equal(Materials.Find(f.Model, "Pine")!.Id, (string?)Parts.DefOf(type)!["bodies"]![1]!["material"]);
        // Remapped again, then the user renames it and sets its class: their edit wins over the next import.
        f.Run("remapext.remap", new JsonObject { ["key"] = "design/shelf" });
        var def = Parts.DefOf(f.Model.Get(typeId))!.DeepClone().AsObject();
        def["ifcClass"] = "IfcFurniture";
        f.Run("studio.updatePart", new JsonObject { ["id"] = typeId, ["def"] = def, ["name"] = "My shelf" });
        x.Next = () => Shelf();
        f.Run("fakeext.import", []);
        Assert.Equal(["name"], x.Last!.Types[0].Kept);
        type = f.Model.Get(typeId)!;
        Assert.Equal("My shelf", type.Name);
        // The class the user set is the one the remap set, so it is still the extension's: the source's change reaches it.
        Assert.Equal(IfcClass.BuildingElementProxy, (string?)Parts.DefOf(type)!["ifcClass"]);
    }

    [Fact]
    public void A_type_imported_again_with_properties_that_do_not_parse_is_left_as_it_was()
    {
        // Audit P9: a re-import whose extension properties failed to parse after Parts.Update left the type's new bodies in with
        // its tag and properties of before, and the type out of the result.
        var (f, x) = Setup();
        x.Next = () => Shelf();
        f.Run("fakeext.import", []);
        var typeId = x.Last!.Types[0].Id;
        var before = f.Model.Get(typeId)!.Attrs.ToJsonString();
        x.Next = () =>
        {
            var p = Shelf(boardLength: 0.9);
            var t = p.Types[0] with { Properties = new Dictionary<string, string> { ["Revision"] = "B", ["Revision "] = "C" } };
            return p with { Types = [t] };
        };
        f.Run("fakeext.import", []);
        Assert.Contains(x.Last!.Problems, p => p.Reason.Contains("twice"));
        Assert.Equal(before, f.Model.Get(typeId)!.Attrs.ToJsonString());
    }

    // ------------------------------------------------------------ STEP as data

    static byte[] ShelfStep() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "step", "shelf-assembly.step"));

    /// <summary>
    /// A shelf of two components (Side placed twice, Board three times) and two bodies at the top (Fixtures/step/README.md): each shape
    /// once in its own frame, each placement with its transform and occurrence, nothing placed in the project.
    /// </summary>
    [Fact]
    public void A_STEP_file_s_products_shapes_and_placements_come_back_as_data()
    {
        var read = StepProducts.Read(ShelfStep(), "shelf-assembly.step");
        Assert.Equal(0.001, read.Unit);
        Assert.Equal(4, read.Shapes.Count);
        Assert.Equal(7, read.Placements.Count);
        var side = read.Shapes.Single(s => s.Name == "Side panel");
        Assert.Equal("Side", side.Product);
        Assert.Equal("#b5895a", side.Colour);
        Assert.Equal(side.Faces, side.Read);
        // Its own frame: 18 × 300 × 720 mm from the origin.
        var (min, max) = (new Vec3(side.Vertices.Min(p => p.X), side.Vertices.Min(p => p.Y), side.Vertices.Min(p => p.Z)), new Vec3(side.Vertices.Max(p => p.X), side.Vertices.Max(p => p.Y), side.Vertices.Max(p => p.Z)));
        Assert.True(min.Length < 1e-9 && (max - new Vec3(0.018, 0.3, 0.72)).Length < 1e-9, $"{min} {max}");
        var sides = read.Placements.Where(p => p.Shape == side.Id).ToList();
        Assert.Equal(["Side:1", "Side:2"], sides.Select(p => p.Occurrences.Single()).Order());
        Assert.True((sides.Single(p => p.Occurrences[0] == "Side:2").At.Origin - new Vec3(0.582, 0, 0)).Length < 1e-9);
        var boards = read.Placements.Where(p => p.Product == "Board").ToList();
        Assert.Equal(3, boards.Count);
        Assert.Equal([0, 0.351, 0.702], boards.Select(p => Math.Round(p.At.Origin.Z, 9)).Order());
        // The two bodies at the top: placed once each, through no occurrence.
        var top = read.Placements.Where(p => p.Occurrences.Count == 0).ToList();
        Assert.Equal(2, top.Count);
        Assert.Equal(["Body1", "Foot"], top.Select(p => read.Shapes.Single(s => s.Id == p.Shape).Name).Order());
    }

    [Fact]
    public void A_file_that_is_not_STEP_is_refused_with_its_name()
    {
        var ex = Assert.ThrowsAny<CommandException>(() => StepProducts.Read("ISO-10303-21;\nDATA;\n#1=FOO(;\n"u8.ToArray(), "broken.step"));
        Assert.Contains("broken.step", ex.Message);
    }

    // ------------------------------------------------------------ contract 1.6: parametric definitions

    /// <summary>
    /// A board as another program's parametric part would be translated: W, D and T, the length a formula of W and T, a box pushed up
    /// by T, its front top edge chamfered by points at the defaults (no anchors), its material by name with a colour.
    /// </summary>
    static JsonObject BoardDefinition(string? edgeAt = null) => new()
    {
        ["params"] = new JsonArray(
            new JsonObject { ["key"] = "W", ["kind"] = "length", ["default"] = 0.6, ["description"] = "Overall width" },
            new JsonObject { ["key"] = "D", ["kind"] = "length", ["default"] = 0.3 },
            new JsonObject { ["key"] = "T", ["kind"] = "length", ["default"] = 0.018 },
            new JsonObject { ["key"] = "L", ["kind"] = "length", ["formula"] = "W - 2 * T" }),
        ["bodies"] = new JsonArray(new JsonObject
        {
            ["name"] = "Board", ["plane"] = "xy",
            ["points"] = new JsonArray(new JsonArray("T", 0), new JsonArray("T + L", 0), new JsonArray("T + L", "D"), new JsonArray("T", "D")),
            ["depth"] = "T", ["material"] = "Bench oak", ["colour"] = "#b5895a",
        }),
        ["features"] = new JsonArray(new JsonObject
        {
            ["op"] = "chamfer", ["distance"] = 0.002,
            ["a"] = new JsonArray(0.018, 0, edgeAt == null ? 0.018 : 0.5), ["b"] = new JsonArray(0.582, 0, edgeAt == null ? 0.018 : 0.5),
        }),
    };

    static double BoardVolume(double w, double d = 0.3, double t = 0.018) => (w - 2 * t) * d * t - (w - 2 * t) * 0.002 * 0.002 / 2;

    [Fact]
    public void A_definition_is_built_and_measured_before_import_and_again_with_other_values()
    {
        var (f, _) = Setup();
        var imports = f.Session.Catalog.Get<IPartImports>()!;
        var e = imports.Evaluate(f.Session.Catalog, BoardDefinition());
        var board = Assert.Single(e.Bodies);
        Assert.Empty(e.Problems);
        Assert.Equal("Board", board.Name);
        Assert.Equal(BoardVolume(0.6), board.Volume, 9);
        Assert.True((board.Min - new Vec3(0.018, 0, 0)).Length < 1e-9 && (board.Max - new Vec3(0.582, 0.3, 0.018)).Length < 1e-9, $"{board.Min} {board.Max}");
        // W doubled: the board 1.2 m wider, its chamfer along with it (anchored to the corners, not left at its points).
        var wide = Assert.Single(imports.Evaluate(f.Session.Catalog, BoardDefinition(), new Dictionary<string, double> { ["W"] = 1.2 }).Bodies);
        Assert.Equal(BoardVolume(1.2), wide.Volume, 9);
        Assert.Equal(1.182, wide.Max.X, 9);
        // A derived parameter takes no value; an edge no body has is named.
        Assert.Contains("formula", Assert.ThrowsAny<CommandException>(() => imports.Evaluate(f.Session.Catalog, BoardDefinition(), new Dictionary<string, double> { ["L"] = 1 })).Message);
        Assert.Contains("no body has its edge", Assert.ThrowsAny<CommandException>(() => imports.Evaluate(f.Session.Catalog, BoardDefinition(edgeAt: "high"))).Message);
    }

    /// <summary>
    /// A value for a parameter the definition lacks is refused, as a placed part's values are (studio.setPartValues): before, a key
    /// mistyped was passed over and the part measured at its defaults, as if measured with the value (audit 02.01.2027).
    /// </summary>
    [Fact]
    public void A_definition_measured_with_a_value_for_no_parameter_is_refused()
    {
        var (f, _) = Setup();
        var imports = f.Session.Catalog.Get<IPartImports>()!;
        var refused = Assert.ThrowsAny<CommandException>(() => imports.Evaluate(f.Session.Catalog, BoardDefinition(), new Dictionary<string, double> { ["Width"] = 1.2 }));
        Assert.Contains("„Width”", refused.Message);
        Assert.Equal(BoardVolume(1.2), Assert.Single(imports.Evaluate(f.Session.Catalog, BoardDefinition(), new Dictionary<string, double> { ["w"] = 1.2 }).Bodies).Volume, 9);
    }

    [Fact]
    public void A_type_given_a_definition_comes_in_parametric_and_its_placed_parts_follow_its_parameters()
    {
        var (f, x) = Setup();
        var before = f.Model.Entities.Count();
        x.Next = () => new PartImport("fakeext",
            [new PartTypeImport("design/board", "Board", []) { Definition = BoardDefinition(), PropertySet = "Lapin_Fake", Properties = new Dictionary<string, string> { ["Source"] = "shelf.fake" } }],
            [new PartInstanceImport("occ/1", "design/board", Move(0, 0, 0)), new PartInstanceImport("occ/2", "design/board", Move(0, 0, 0.351))]);
        f.Run("fakeext.import", []);
        var r = x.Last!;
        Assert.Empty(r.Problems);
        var type = f.Model.Get(Assert.Single(r.Types).Id)!;
        var def = Parts.DefOf(type)!;
        Assert.Equal(["W", "D", "T", "L"], def["params"]!.AsArray().Select(p => (string)p!["key"]!));
        Assert.Equal("W - 2 * T", (string?)def["params"]![3]!["formula"]);
        // The material made by its name in its colour; the step found on its body and anchored.
        var body = def["bodies"]![0]!;
        Assert.Equal("Bench oak", f.Model.Get((string)body["material"]!)!.Name);
        Assert.Null(body["colour"]);
        var step = def["features"]![0]!;
        Assert.Equal("Board", (string?)step["on"]);
        Assert.NotNull(step["anchors"]);
        Assert.All(r.Instances, i => Assert.Equal(BoardVolume(0.6), Volume(f, i.Id), 9));

        // A placed part's own W: its body rebuilt, the other one as it was.
        f.Run("studio.setPartValues", new JsonObject { ["ids"] = new JsonArray(r.Instances[0].Id), ["values"] = new JsonObject { ["W"] = 1.2 } });
        Assert.Equal(BoardVolume(1.2), Volume(f, r.Instances[0].Id), 9);
        Assert.Equal(1.182, Extent(f, r.Instances[0].Id).Max.X, 9);
        Assert.Equal(BoardVolume(0.6), Volume(f, r.Instances[1].Id), 9);

        // Imported again: the same type and GlobalIds, its definition the import's.
        f.Run("fakeext.import", []);
        Assert.Equal(type.Id, x.Last!.Types[0].Id);
        Assert.Equal(r.Instances.Select(i => i.Id), x.Last.Instances.Select(i => i.Id));
        f.Session.Undo();
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
    }

    [Fact]
    public void A_definition_that_does_not_build_keeps_its_type_out_and_parameters_alone_go_with_fixed_bodies()
    {
        var (f, x) = Setup();
        var bad = BoardDefinition(edgeAt: "high");
        var staticWithParams = new JsonObject { ["params"] = new JsonArray(new JsonObject { ["key"] = "W", ["kind"] = "length", ["default"] = 0.6, ["instance"] = false, ["description"] = "Does not drive this part." }) };
        x.Next = () => new PartImport("fakeext",
            [
                new PartTypeImport("design/bad", "Bad board", []) { Definition = bad },
                new PartTypeImport("design/fixed", "Fixed board", [Body("Board", new Vec3(0.018, 0, 0), new Vec3(0.582, 0.3, 0.018))]) { Definition = staticWithParams },
            ],
            [new PartInstanceImport("occ/1", "design/fixed", Move(0, 0, 0))]);
        f.Run("fakeext.import", []);
        var r = x.Last!;
        Assert.Contains(r.Problems, p => p.Key == "design/bad" && p.Reason.Contains("no body has its edge", StringComparison.Ordinal));
        var type = f.Model.Get(Assert.Single(r.Types).Id)!;
        Assert.Equal("Fixed board", type.Name);
        Assert.Equal("W", (string?)Parts.DefOf(type)!["params"]![0]!["key"]);
        Assert.True(PartMesh.Is(Parts.DefOf(type)!["bodies"]![0]!.AsObject()));
        Assert.Equal(0.564 * 0.3 * 0.018, Volume(f, r.Instances[0].Id), 9);
    }

    /// <summary>
    /// A type brought in parametric, then again as fixed bodies (the extension could not translate it this time), is the fixed
    /// bodies alone: the first import's parameters, steps and sizes go with its bodies, as a definition without them gives none.
    /// Before, the chamfer, the sketch-less parameters W, D, T and L and their steps stayed in the type's definition beside the fixed
    /// board (audit 02.01.2027).
    /// </summary>
    [Fact]
    public void A_parametric_type_brought_in_again_as_fixed_bodies_keeps_nothing_of_its_definition()
    {
        var (f, x) = Setup();
        x.Next = () => new PartImport("fakeext",
            [new PartTypeImport("design/board", "Board", []) { Definition = BoardDefinition() }],
            [new PartInstanceImport("occ/1", "design/board", Move(0, 0, 0))]);
        f.Run("fakeext.import", []);
        var id = x.Last!.Instances[0].Id;
        Assert.Equal(BoardVolume(0.6), Volume(f, id), 9);
        x.Next = () => new PartImport("fakeext",
            [new PartTypeImport("design/board", "Board", [Body("Board", new Vec3(0.018, 0, 0), new Vec3(0.582, 0.3, 0.018))])],
            [new PartInstanceImport("occ/1", "design/board", Move(0, 0, 0))]);
        f.Run("fakeext.import", []);
        Assert.Empty(x.Last!.Problems);
        var def = Parts.DefOf(f.Model.Get(x.Last.Types[0].Id)!)!;
        Assert.True(PartMesh.Is(def["bodies"]![0]!.AsObject()));
        Assert.Null(def["features"]);
        Assert.Empty(def["params"]!.AsArray());
        Assert.Equal(0.564 * 0.3 * 0.018, Volume(f, id), 9);
    }

    /// <summary>
    /// A definition that does not build makes nothing: its type stays out with why, and so do the materials its bodies name. Before,
    /// „Bench oak” was made before the chamfer was found on no body, and stayed in the project with nothing using it (audit 02.01.2027).
    /// </summary>
    [Fact]
    public void A_definition_that_does_not_build_makes_none_of_its_materials()
    {
        var (f, x) = Setup();
        x.Next = () => new PartImport("fakeext", [new PartTypeImport("design/bad", "Bad board", []) { Definition = BoardDefinition(edgeAt: "high") }], []);
        f.Run("fakeext.import", []);
        Assert.Contains(x.Last!.Problems, p => p.Key == "design/bad");
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.Material), m => m.Name == "Bench oak");
    }
}
