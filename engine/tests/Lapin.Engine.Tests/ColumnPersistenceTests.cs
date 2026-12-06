using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Columns placed, saved and opened again are all there (forum chat, Akani 06.12.2026: "the columns were gone"): on several
/// storeys (one under the ground floor), of the default type, of a type of their own and of a catalogue section, turned and
/// raised; copied, arrayed, copied to a storey, one undone and done again, one deleted and the deletion undone; saved as a
/// .lapin and opened, and brought back from the recovery journal after a crash. Each column comes back with its attributes,
/// its storey and its type.
/// </summary>
public sealed class ColumnPersistenceTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-columns-").FullName;
    string At(string name) => Path.Combine(_dir, name);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StructureModule());

    /// <summary>Every column: its id, attributes, storey and type, in a form two models compare by.</summary>
    static SortedDictionary<string, string> Columns(IModelView m) => new(m.OfClass(IfcClass.Column).ToDictionary(c => c.Id,
        c => $"{c.Name}|{Canonical(c.Attrs)}|{Spatial.StoreyOf(m, c.Id)?.Id}|{m.RelatingOf(c.Id, IfcClass.RelDefinesByType)?.Id}"), StringComparer.Ordinal);

    /// <summary>Attributes as text with their keys in order (a file read back may list them otherwise).</summary>
    static string Canonical(JsonNode? n) => n switch
    {
        JsonObject o => "{" + string.Join(",", o.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}:{Canonical(kv.Value)}")) + "}",
        JsonArray a => "[" + string.Join(",", a.Select(Canonical)) + "]",
        null => "null",
        _ => n.ToJsonString(),
    };

    /// <summary>The columns a user places over a working session; how many there are.</summary>
    static int Place(Fixture f)
    {
        var ground = f.Storey;
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3 })!["id"]!;
        var basement = (string)f.Run("storey.create", new JsonObject { ["name"] = "Basement", ["elevation"] = -3 })!["id"]!;
        var ct = (string)f.Run("structure.createColumnType", new JsonObject { ["name"] = "C 40x40", ["section"] = new JsonObject { ["shape"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 } })!["id"]!;
        f.Wall(0, 0, 8, 0);
        var a = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = ground, ["x"] = 0, ["y"] = 0 })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = ground, ["typeId"] = ct, ["x"] = 4, ["y"] = 0, ["rotation"] = 30 });
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = upper, ["typeId"] = ct, ["x"] = 4, ["y"] = 0, ["baseOffset"] = 0.2 });
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = basement, ["section"] = "HEA 200", ["x"] = 8, ["y"] = 0 });
        var undone = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = upper, ["x"] = 9, ["y"] = 9 })!["id"]!;
        f.Session.Undo();
        f.Session.Redo();
        Assert.NotNull(f.Model.Get(undone));
        // Copied (with a repeat), arrayed, copied to the floor above.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(a), ["op"] = "copy", ["by"] = new JsonArray(0.0, 5.0), ["repeat"] = new JsonArray(1, 2) });
        f.Run("element.array", new JsonObject { ["ids"] = new JsonArray(a), ["count"] = 3, ["step"] = new JsonArray(-4.0, 0.0, 0.0) });
        f.Run("element.copyToStoreys", new JsonObject { ["ids"] = new JsonArray(a), ["storeyIds"] = new JsonArray(upper) });
        // One deleted, the deletion undone; another deleted for good.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(a) });
        f.Session.Undo();
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(undone) });
        var n = f.Model.OfClass(IfcClass.Column).Count();
        // 4 placed + the one kept and deleted (0) + 2 copies + 2 arrayed + 1 upstairs.
        Assert.Equal(9, n);
        return n;
    }

    [Fact]
    public void Columns_on_every_storey_come_back_from_the_saved_file()
    {
        var f = F();
        var n = Place(f);
        var before = Columns(f.Model);
        var files = PackageFiles.Create();
        var path = At("columns.lapin");
        files.Save(f.Session, path);
        Assert.False(f.Session.History.Dirty);

        var g = F();
        PackageFiles.Create().Open(g.Session, path);
        Assert.Equal(n, g.Model.OfClass(IfcClass.Column).Count());
        Assert.Equal(before, Columns(g.Model));

        // Edited after the opening (one more, one copied), saved over and opened again.
        var c = g.Model.OfClass(IfcClass.Column).First().Id;
        g.Run("structure.addColumn", new JsonObject { ["storeyId"] = g.Storey, ["x"] = 20, ["y"] = 20 });
        g.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(c), ["op"] = "copy", ["by"] = new JsonArray(1.0, 1.0) });
        Assert.True(g.Session.History.Dirty);
        var again = Columns(g.Model);
        files.Save(g.Session, path);
        var h = F();
        PackageFiles.Create().Open(h.Session, path);
        Assert.Equal(n + 2, h.Model.OfClass(IfcClass.Column).Count());
        Assert.Equal(again, Columns(h.Model));
    }

    /// <summary>A session that places the columns over a saved file and stops without closing (its journal let go as a crash lets it go).</summary>
    static SortedDictionary<string, string> Crashed(string userDir, string path)
    {
        var columns = Run();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return columns;

        [MethodImpl(MethodImplOptions.NoInlining)]
        SortedDictionary<string, string> Run()
        {
            var f = F();
            _ = new Recovery(userDir, f.Session);
            PackageFiles.Create().Open(f.Session, path);
            Place(f);
            return Columns(f.Model);
        }
    }

    [Fact]
    public void Columns_placed_since_the_last_save_come_back_from_the_recovery_journal()
    {
        var empty = F();
        var path = At("start.lapin");
        PackageFiles.Create().Save(empty.Session, path);
        var user = At("user");
        var before = Crashed(user, path);

        var h = F();
        using var recovery = new Recovery(user, h.Session);
        recovery.Restore(recovery.List().Single().File);
        Assert.Equal(before, Columns(h.Model));
        // And saved from there, opened again: the same.
        var back = At("back.lapin");
        PackageFiles.Create().Save(h.Session, back);
        var k = F();
        PackageFiles.Create().Open(k.Session, back);
        Assert.Equal(before, Columns(k.Model));
    }
}
