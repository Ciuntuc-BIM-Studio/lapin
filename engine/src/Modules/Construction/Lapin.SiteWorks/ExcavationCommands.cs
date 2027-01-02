using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.SiteWorks;

/// <summary>The excavations' commands (decision 5253): dug from foundations, house by house, and changed.</summary>
public static class ExcavationCommands
{
    /// <summary>The settings an excavation keeps of a command's arguments, those given only.</summary>
    static readonly string[] Numbers = ["workingSpace", "swell", "blinding", "minBerm", "top", "margin"];

    /// <summary>The footings named (footingIds, or ids), else those of the storey named, else every footing of the project.</summary>
    static List<Entity> Footings(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var named = ((a["footingIds"] as JsonArray)?.Select(x => (string?)x).OfType<string>() ?? []).Concat(Args.Ids(a)).Distinct().ToList();
        if (named.Count > 0)
            return named.Select(id => m.Get(id) is { Class: IfcClass.Footing } f ? f : throw new CommandException("An excavation is dug for footings: select the strip or pad foundations.")).ToList();
        if ((string?)a["storeyId"] is { } sid)
            return m.RelatedOf(Spatial.Require(m, sid, IfcClass.BuildingStorey).Id, IfcClass.RelContainedInSpatialStructure).Where(e => e.Class == IfcClass.Footing).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        return m.OfClass(IfcClass.Footing).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>The settings the arguments give, checked.</summary>
    static JsonObject Settings(JsonObject a)
    {
        var o = new JsonObject();
        if ((string?)a["kind"] is { } kind)
        {
            if (!Excavations.Kinds.Contains(kind) || kind == "topsoil") throw new CommandException("An excavation from foundations is a trench, a pit or either (auto); the topsoil is stripped by its own depth (topsoil).");
            o["kind"] = kind;
        }
        foreach (var k in Numbers)
            if (Json.Number(a[k]) is { } v)
            {
                if (k != "top" && v < 0) throw new CommandException($"The {k} cannot be negative.");
                if (k == "swell" && v < 1) throw new CommandException("A swell factor is 1 or more: loose earth takes more room than in the bank.");
                o[k] = v;
            }
        if (Excavations.BatterFrom(a) is { } batter) o["batter"] = batter;
        if (a["shoring"] is JsonValue sv && sv.TryGetValue<bool>(out var shoring)) o["shoring"] = shoring;
        return o;
    }

    /// <summary>
    /// Excavations for the footings: grouped into houses (footings whose digs meet, or come within the berm of each other, are
    /// one), each house's dug by one excavation (a trench or a pit, as its kind or the berm rule says) and, with a topsoil
    /// depth, a topsoil strip over it. An excavation already dug for one of a house's footings is laid out again (its id kept)
    /// with the settings given over its own.
    /// </summary>
    public static JsonObject FromFoundations(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var footings = Footings(ctx, a);
        if (footings.Count == 0) throw new CommandException("There are no foundations to dig for: draw the footings first, or select them.");
        var settings = Settings(a);
        var topsoil = Json.Number(a["topsoil"]);
        if (topsoil is < 0) throw new CommandException("The topsoil's depth cannot be negative.");
        // The houses, by the settings given (the samples for the rest).
        var probe = new Entity("probe", Excavations.Class, "", (JsonObject)settings.DeepClone());
        if (topsoil > 0) probe.Attrs["topsoil"] = topsoil;
        var spec = Excavations.SpecOf(probe);
        var problems = new List<string>();
        var pieces = Excavations.Pieces(m, ctx.Services, footings, spec.WorkingSpace, spec.Blinding, problems);
        if (pieces.Count == 0) throw new CommandException(problems.FirstOrDefault() ?? "The footings have no body to dig for.");
        var top = Excavations.TopLevel(m, ctx.Services, spec, pieces.SelectMany(p => p.Bottom));
        var groups = Houses(pieces, top, spec);
        var phase = ctx.Services.Get<IPhaseService>()?.EnsureExecutionPhase(ctx);
        var existing = m.OfClass(Excavations.Class).ToList();
        var taken = new HashSet<string>();
        var ids = new JsonArray();
        var topsoilIds = new JsonArray();
        foreach (var group in groups)
        {
            var ids0 = group.Select(p => p.Footing).Distinct().ToList();
            var kind = Excavations.Resolve(spec, group.Where(p => p.Z < top - 1e-3).ToList(), top);
            var dig = Upsert(ctx, existing, taken, ids0, topsoil: false, settings, topsoil, phase, kind);
            ids.Add((JsonNode)dig);
            if (topsoil > 0)
            {
                var strip = new JsonObject { ["kind"] = "topsoil", ["depth"] = topsoil };
                if (Json.Number(a["margin"]) is { } margin) strip["margin"] = margin;
                if (Json.Number(a["top"]) is { } own) strip["top"] = own;
                topsoilIds.Add((JsonNode)Upsert(ctx, existing, taken, ids0, topsoil: true, strip, null, phase, "topsoil"));
            }
        }
        var o = new JsonObject { ["ids"] = ids };
        if (topsoilIds.Count > 0) o["topsoilIds"] = topsoilIds;
        return o;
    }

    /// <summary>The pieces grouped into houses: two footings' pieces whose tops overlap or come within the berm are one house.</summary>
    static List<List<Excavations.Piece>> Houses(List<Excavations.Piece> pieces, double top, Excavations.Spec spec)
    {
        var parent = Enumerable.Range(0, pieces.Count).ToArray();
        int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        var tops = pieces.Select(p => spec.Batter * Math.Max(0, top - p.Z) > 1e-9 ? Polygon2.Offset(p.Bottom, [spec.Batter * Math.Max(0, top - p.Z)]) : p.Bottom).ToList();
        for (var i = 0; i < pieces.Count; i++)
            for (var j = i + 1; j < pieces.Count; j++)
                if (Find(i) != Find(j) && (pieces[i].Footing == pieces[j].Footing || Excavations.Distance(tops[i], tops[j]) < spec.MinBerm + 1e-9)) parent[Find(i)] = Find(j);
        return pieces.Select((p, i) => (p, i)).GroupBy(x => Find(x.i)).Select(g => g.Select(x => x.p).ToList()).ToList();
    }

    /// <summary>An excavation for the footings: the one already dug for one of them (not yet taken by another house), laid out again, else a new one.</summary>
    static string Upsert(ICommandContext ctx, List<Entity> existing, HashSet<string> taken, List<string> footings, bool topsoil, JsonObject settings, double? below, string? phase, string kind)
    {
        var mine = existing.FirstOrDefault(x => !taken.Contains(x.Id) && (x.Str("kind") == "topsoil") == topsoil && Excavations.FootingsOf(ctx.Model, x).Any(f => footings.Contains(f.Id)));
        var list = new JsonArray(footings.Select(f => (JsonNode)f).ToArray());
        if (mine != null && ctx.Model.Get(mine.Id) is { } e)
        {
            taken.Add(e.Id);
            var attrs = e.CloneAttrs();
            attrs["footings"] = list;
            foreach (var (k, v) in settings) attrs[k] = v?.DeepClone();
            if (!topsoil) { if (below > 0) attrs["topsoil"] = below; else if (below == 0) attrs.Remove("topsoil"); }
            var predefined = Excavations.Predefined(kind);
            ctx.Replace(e.With(name: e.Name.StartsWith(Excavations.NameOf(Kind(e.PredefinedType)), StringComparison.Ordinal) ? Renamed(e.Name, Kind(e.PredefinedType), kind) : e.Name, attrs: attrs, predefinedType: predefined));
            return e.Id;
        }
        var o = (JsonObject)settings.DeepClone();
        o["footings"] = list;
        if (!topsoil && below > 0) o["topsoil"] = below;
        o["exportAs"] = IfcClass.EarthworksCut;
        o["material"] = Material(ctx).Id;
        if (phase != null) { o["phaseCreated"] = phase; o["phaseDemolished"] = phase; }
        var n = ctx.Model.OfClass(Excavations.Class).Count(x => (x.Str("kind") == "topsoil") == topsoil) + 1;
        var made = new Entity(ctx.NewId(), Excavations.Class, $"{Excavations.NameOf(kind)} {n}", o, Excavations.Predefined(kind));
        ctx.Add(made);
        var first = footings.Select(ctx.Model.Get).OfType<Entity>().Select(f => Spatial.StoreyOf(ctx.Model, f.Id)).OfType<Entity>().MinBy(s => s.Num("elevation"));
        Spatial.Contain(ctx, first?.Id ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey."), made.Id);
        taken.Add(made.Id);
        return made.Id;
    }

    static string Kind(string? predefined) => predefined switch { "EXCAVATION" => "pit", "TOPSOILREMOVAL" => "topsoil", _ => "trench" };

    static string Renamed(string name, string was, string now) => was == now ? name : Excavations.NameOf(now) + name[Excavations.NameOf(was).Length..];

    /// <summary>The excavations' material: an earth colour, see-through so the foundations show in it.</summary>
    static Entity Material(ICommandContext ctx)
    {
        if (Materials.Find(ctx.Model, Excavations.MaterialName) is { } found) return found;
        var made = Materials.Ensure(ctx, Excavations.MaterialName, Excavations.Color);
        var attrs = made.CloneAttrs();
        attrs["transparency"] = 0.55;
        ctx.Replace(made.With(attrs: attrs));
        return ctx.Model.Get(made.Id)!;
    }

    /// <summary>An excavation's settings changed: {id, kind?, workingSpace?, slope? | slopeAngle?, shoring?, swell?, blinding?, minBerm?, top? (null: the ground), topsoil?, depth?, margin?, digDays?, backfillDays?}.</summary>
    public static JsonNode? Update(ICommandContext ctx, JsonObject a)
    {
        var e = Spatial.Require(ctx.Model, (string?)a["id"], Excavations.Class);
        var attrs = e.CloneAttrs();
        var topsoilKind = e.Str("kind") == "topsoil";
        if ((string?)a["kind"] is { } kind)
        {
            if (!Excavations.Kinds.Contains(kind) || (kind == "topsoil") != topsoilKind) throw new CommandException(topsoilKind ? "A topsoil strip stays one." : "An excavation is a trench, a pit or either (auto).");
            attrs["kind"] = kind;
        }
        foreach (var k in Numbers.Append("topsoil").Append("depth").Append("digDays").Append("backfillDays"))
        {
            if (a.ContainsKey(k) && a[k] is null) { attrs.Remove(k); continue; }
            if (Json.Number(a[k]) is not { } v) continue;
            if (k != "top" && v < 0) throw new CommandException($"The {k} cannot be negative.");
            if (k == "swell" && v < 1) throw new CommandException("A swell factor is 1 or more: loose earth takes more room than in the bank.");
            attrs[k] = v;
        }
        if (Excavations.BatterFrom(a) is { } batter) attrs["batter"] = batter;
        if (a["shoring"] is JsonValue sv && sv.TryGetValue<bool>(out var shoring)) { if (shoring) attrs["shoring"] = true; else attrs.Remove("shoring"); }
        // A kind of its own (trench or pit) renames it and sets its IFC type as a dig laid out again does; auto is worked out at the build.
        if ((string?)a["kind"] is { } now && now != "auto" && !topsoilKind && Kind(e.PredefinedType) is var was && was != now)
        {
            var name = e.Name.StartsWith(Excavations.NameOf(was), StringComparison.Ordinal) ? Renamed(e.Name, was, now) : e.Name;
            ctx.Replace(e.With(name: name, attrs: attrs, predefinedType: Excavations.Predefined(now)));
            return null;
        }
        ctx.Replace(e.With(attrs: attrs));
        return null;
    }
}
