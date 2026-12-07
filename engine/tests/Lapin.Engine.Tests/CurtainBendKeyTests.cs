using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Stable keys for the grid lines laid where a curtain wall's top bends (docs/plan-curtain-wall-attach.md C2, decisions 1556-1557):
/// a bend line keyed after the line before it (<c>i.1</c>) for every profiled or attached curtain wall, so a roof that moves never
/// renames the pieces right of it; the upgrade of an older project's keys, its pieces keeping the GlobalIds they were exported with.
/// </summary>
public sealed class CurtainBendKeyTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-curtain-bend-keys").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static JsonArray P(double x, double y) => new(x, y);

    /// <summary>A 10 × 6.6 m gable roof on the attic (+3.00), its ridge along x at y 3.3; a 5 m curtain wall across under it at x 1, attached.</summary>
    static (Fixture F, string Roof, string Cw) Gable()
    {
        var f = new Fixture();
        var attic = (string)f.Run("storey.create", new JsonObject { ["name"] = "Attic" })!["id"]!;
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = attic, ["points"] = new JsonArray(P(0, 0), P(10, 0), P(10, 6.6), P(0, 6.6)) })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["shape"] = "gable", ["ridgeDirection"] = "x", ["pitch"] = 30 } });
        var cw = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 1, ["y1"] = 0.5, ["x2"] = 1, ["y2"] = 5.5, ["height"] = 3 })!["id"]!;
        f.Run("architecture.attachToRoof", new JsonObject { ["ids"] = new JsonArray(cw), ["roofIds"] = new JsonArray(roof) });
        return (f, roof, cw);
    }

    static CurtainLayout Layout(Fixture f, string cw, bool legacy = false)
    {
        var w = f.Model.Get(cw)!;
        return CurtainWalls.Layout(CurtainWalls.SpecOf(f.Model, w), PathCurve.Of(w).Length, w.Num("height", 3), CurtainWalls.ProfileOf(f.Model, w, f.Session.Catalog),
            CurtainGridEdits.Of(w), legacy);
    }

    /// <summary>The GlobalIds of the IfcPlate and IfcMember parts an IFC export writes, by their tag's key.</summary>
    Dictionary<string, string> Exported(Fixture f, string cw, string name)
    {
        var path = Path.Combine(_dir, name);
        IfcExport.Write(f.Session, path, null);
        var o = new Dictionary<string, string>();
        foreach (var l in File.ReadAllLines(path).Where(l => l.Contains("=IFCPLATE(") || l.Contains("=IFCMEMBER(")))
        {
            var args = l[(l.IndexOf('(') + 1)..].Split(',');
            var tag = args.FirstOrDefault(a => a.StartsWith("'" + cw + "/", StringComparison.Ordinal));
            if (tag != null) o[tag.Trim('\'')[(cw.Length + 1)..]] = args[0].Trim('\'');
        }
        return o;
    }

    [Fact]
    public void A_bend_line_is_keyed_after_the_line_before_it_and_the_lines_right_of_it_keep_their_labels()
    {
        var (f, _, cw) = Gable();
        var now = Layout(f, cw);
        var then = Layout(f, cw, legacy: true);
        var bend = Enumerable.Range(0, now.U.Count).Single(i => now.UKind(i) == "bend");
        // Under the ridge (u 2.8), between two of the type's lines: i.1 after the line before it, the lines after it as the rule lays them.
        Assert.Equal(2.8, now.U[bend], 2);
        Assert.Equal($"{bend - 1}.1", now.UL(bend));
        Assert.Equal($"{bend}", then.UL(bend));
        for (var i = bend + 1; i < now.U.Count; i++) Assert.Equal($"{i - 1}", now.UL(i));
        Assert.Equal(then.Pieces.Count, now.Pieces.Count);
        Assert.Contains(now.Pieces, p => p.Key == $"mullion:{bend - 1}.1");
        Assert.Contains(now.Pieces, p => p.Key == $"panel:{bend - 1}.1:top");
        // The geometry is the same: only the keys differ.
        Assert.Equal(then.Pieces.Select(p => (p.I0, p.I1, p.Z0, p.Z1)), now.Pieces.Select(p => (p.I0, p.I1, p.Z0, p.Z1)));
    }

    [Fact]
    public void A_roof_moved_so_its_ridge_crosses_a_line_keeps_the_keys_right_of_it()
    {
        var (f, roof, cw) = Gable();
        var before = f.Session.Geometry(cw)!.Parts.Select(p => p.Key!).ToHashSet();
        var last = Layout(f, cw).U.Count - 1;
        // The roof 0.6 m narrower: its ridge at y 3.0, u 2.5, another bay; the end mullion and the last bays keep their keys.
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["points"] = new JsonArray(P(0, 0), P(10, 0), P(10, 6.0), P(0, 6.0)) });
        var after = Layout(f, cw);
        Assert.Equal($"mullion:{Layout(f, cw).UL(after.U.Count - 1)}", $"mullion:{last - 1}");
        var keys = f.Session.Geometry(cw)!.Parts.Select(p => p.Key!).ToHashSet();
        Assert.Contains($"mullion:{last - 1}", keys);
        Assert.Contains($"mullion:{last - 1}", before);
    }

    [Fact]
    public void An_old_project_with_a_gable_curtain_wall_opens_with_its_pieces_keeping_their_GlobalIds_and_overrides_and_a_later_roof_change_keeps_them()
    {
        var (f, roof, cw) = Gable();
        var then = Layout(f, cw, legacy: true);
        var bend = Enumerable.Range(0, then.U.Count).Single(i => then.UKind(i) == "bend");
        // As an older build kept it: a panel type, a member style and an unlock right of the bend under their keys by place; the GlobalIds
        // it exported its pieces under, the same derivation from those keys.
        var spandrel = (string)f.Run("architecture.createCurtainPanelType", new JsonObject { ["name"] = "Spandrel", ["panel"] = new JsonObject { ["kind"] = "solid", ["thickness"] = 0.03 } })!["id"]!;
        var right = then.UL(bend + 1);
        f.Session.Edit("old keys", e =>
        {
            var w = e.Model.Get(cw)!;
            var a = w.CloneAttrs();
            a[CurtainCells.PanelTypesKey] = new JsonObject { [$"panel:{right}:0"] = spandrel };
            a[CurtainWalls.MemberStylesKey] = new JsonObject { [$"mullion:{right}"] = new JsonObject { ["plain"] = true } };
            a[CurtainGridEdits.Key] = new JsonObject { ["unlock"] = new JsonArray($"u:{right}", $"panel:{bend}:top") };
            e.Replace(w.With(attrs: a));
            var p = e.Model.OfClass(IfcClass.Project).Single();
            var pa = p.CloneAttrs();
            pa.Remove(ProjectRevs.CurtainKeysKey);
            e.Replace(p.With(attrs: pa));
        });
        var oldIds = then.Pieces.ToDictionary(p => p.Key, p => Step.Guid(cw, p.Key));
        var g = new Fixture();
        g.Session.Load(f.Model.Entities.ToList(), f.Model.Relations.ToList(), null);
        var w2 = g.Model.Get(cw)!;
        Assert.Equal(ProjectRevs.CurtainKeys, g.Model.OfClass(IfcClass.Project).Single().Num(ProjectRevs.CurtainKeysKey));
        Assert.Null(g.Model.OfClass(IfcClass.Project).Single().Attrs[CurtainBendKeysUpgrade.ReportKey]);
        // The overrides on the same pieces, under their stable keys.
        var now = Layout(g, cw);
        var renamed = now.UL(bend + 1);
        Assert.Equal($"{bend}", renamed);
        Assert.Equal(spandrel, (string?)w2.Attrs[CurtainCells.PanelTypesKey]![$"panel:{renamed}:0"]);
        Assert.NotNull(w2.Attrs[CurtainWalls.MemberStylesKey]![$"mullion:{renamed}"]);
        Assert.Equal(new[] { $"u:{renamed}", $"panel:{bend - 1}.1:top" }, CurtainGridEdits.Of(w2).Unlock);
        // Every piece keeps the GlobalId it was exported under (matched by its place: the same layout, renamed).
        var ids = Exported(g, cw, "upgraded.ifc");
        Assert.Equal(then.Pieces.Count(p => p.Role is "panel" or "mullion" or "transom"), ids.Count(x => !x.Key.StartsWith("frame:", StringComparison.Ordinal)));
        for (var k = 0; k < now.Pieces.Count; k++)
            if (ids.TryGetValue(now.Pieces[k].Key, out var gid)) Assert.Equal(oldIds[then.Pieces[k].Key], gid);
        Assert.Equal(Step.Guid(cw, $"panel:{bend}:top"), ids[$"panel:{bend - 1}.1:top"]);
        // Opened again: the upgrade has run; nothing changes.
        var h = new Fixture();
        h.Session.Load(g.Model.Entities.ToList(), g.Model.Relations.ToList(), null);
        Assert.Equal(g.Model.Get(cw)!.Attrs.ToJsonString(), h.Model.Get(cw)!.Attrs.ToJsonString());
        // A later roof change (steeper, the ridge where it was): the same keys and GlobalIds; the overrides stay on their pieces.
        g.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["pitch"] = 35 } });
        var steeper = Exported(g, cw, "steeper.ifc");
        foreach (var (key, gid) in steeper) Assert.Equal(ids[key], gid);
        // A roof moved so the ridge crosses a line: the pieces right of it keep their keys and GlobalIds (by place they would all shift).
        g.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["points"] = new JsonArray(P(0, 0), P(10, 0), P(10, 6.0), P(0, 6.0)) });
        var moved = Exported(g, cw, "moved.ifc");
        var last = now.UL(now.U.Count - 1);
        Assert.Equal(ids[$"mullion:{last}"], moved[$"mullion:{last}"]);
        Assert.Equal(ids[$"mullion:{renamed}"], moved[$"mullion:{renamed}"]);
        Assert.Equal(spandrel, (string?)g.Model.Get(cw)!.Attrs[CurtainCells.PanelTypesKey]![$"panel:{renamed}:0"]);
        Assert.Equal(moved.Count, moved.Values.Distinct().Count());
    }

    [Fact]
    public void A_project_made_by_this_build_is_not_upgraded_again()
    {
        var (f, _, cw) = Gable();
        var attrs = f.Model.Get(cw)!.Attrs.ToJsonString();
        var g = new Fixture();
        g.Session.Load(f.Model.Entities.ToList(), f.Model.Relations.ToList(), null);
        Assert.Equal(attrs, g.Model.Get(cw)!.Attrs.ToJsonString());
        Assert.Null(g.Model.Get(cw)!.Attrs[CurtainWalls.IdLabelsKey]);
    }
}
