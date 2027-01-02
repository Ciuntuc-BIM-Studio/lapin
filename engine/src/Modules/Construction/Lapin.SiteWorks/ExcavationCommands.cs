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

    /// <summary>A swell factor checked: 1 to 3, as the excavation's class says (loose earth takes up to three times its room in the bank).</summary>
    static void Swell(double v)
    {
        if (v < 1) throw new CommandException("A swell factor is 1 or more: loose earth takes more room than in the bank.");
        if (v > 3) throw new CommandException("A swell factor is at most 3: even rock broken loose takes under three times its room in the bank.");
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
                if (k == "swell") Swell(v);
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
    /// with the settings given over its own, and keeps the footings it already digs for: run on some of a dig's footings, the
    /// new ones join it and the others keep their dig (decision 5359). The houses are grouped by the dig's own settings under
    /// those given; a footing taken into a dig leaves any other dig it was in, and a dig left with none goes.
    /// </summary>
    public static JsonObject FromFoundations(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var footings = Footings(ctx, a);
        if (footings.Count == 0) throw new CommandException("There are no foundations to dig for: draw the footings first, or select them.");
        var settings = Settings(a);
        var topsoil = Json.Number(a["topsoil"]);
        if (topsoil is < 0) throw new CommandException("The topsoil's depth cannot be negative.");
        var existing = m.OfClass(Excavations.Class).ToList();
        var named = footings.Select(x => x.Id).ToHashSet();
        // The footings the digs already dig for are grouped with those named, so a footing named beside a dig joins its house; only
        // the houses holding a footing named are laid out, the others left as they are.
        var digs = existing.Where(x => x.Str("kind") != "topsoil").ToList();
        var held = digs.SelectMany(x => Excavations.FootingsOf(m, x)).Where(f => !named.Contains(f.Id)).DistinctBy(f => f.Id).ToList();
        Excavations.Spec SpecOf(Entity? dig)
        {
            // The settings given over those of the dig (the samples for the rest).
            var attrs = new JsonObject();
            if (dig != null)
                foreach (var k in Numbers.Append("kind").Append("batter").Append("shoring"))
                    if (dig.Attrs[k] is { } v) attrs[k] = v.DeepClone();
            foreach (var (k, v) in settings) attrs[k] = v?.DeepClone();
            if (topsoil > 0) attrs["topsoil"] = topsoil;
            return Excavations.SpecOf(new Entity("probe", Excavations.Class, "", attrs));
        }
        var problems = new List<string>();
        (Excavations.Spec Spec, double Top, List<List<Excavations.Piece>> Groups) Lay(Entity? dig)
        {
            var sp = SpecOf(dig);
            problems.Clear();
            var pieces = Excavations.Pieces(m, ctx.Services, footings, sp.WorkingSpace, sp.Blinding, problems);
            if (pieces.Count == 0) throw new CommandException(problems.FirstOrDefault() ?? "The footings have no body to dig for.");
            List<Excavations.Piece> all = held.Count == 0 ? pieces : [.. pieces, .. Excavations.Pieces(m, ctx.Services, held, sp.WorkingSpace, sp.Blinding, [])];
            var tp = Excavations.TopLevel(m, ctx.Services, sp, pieces.SelectMany(p => p.Bottom));
            return (sp, tp, Houses(all, tp, sp).Where(g => g.Any(p => named.Contains(p.Footing))).ToList());
        }
        // Grouped by the settings of the dig holding a footing named, else of the first dig the footings named join.
        var holding = digs.FirstOrDefault(x => Excavations.FootingsOf(m, x).Any(f => named.Contains(f.Id)));
        var (spec, top, groups) = Lay(holding);
        if (holding == null && digs.FirstOrDefault(x => groups.Any(g => g.Any(p => Excavations.FootingsOf(m, x).Any(f => f.Id == p.Footing)))) is { } joined)
            (spec, top, groups) = Lay(joined);
        var phase = ctx.Services.Get<IPhaseService>()?.EnsureExecutionPhase(ctx);
        var taken = new HashSet<string>();
        var ids = new JsonArray();
        var topsoilIds = new JsonArray();
        foreach (var group in groups)
        {
            var ids0 = group.Select(p => p.Footing).Distinct().ToList();
            // The dig's kind over every footing it will dig for: those given and those it already digs for.
            var mine = Mine(m, existing, taken, ids0, topsoil: false);
            // A footing it digs for that is not named stays; one named goes where its house is laid out.
            var kept = mine == null ? new List<Entity>() : Excavations.FootingsOf(m, mine).Where(f => !ids0.Contains(f.Id) && !named.Contains(f.Id)).ToList();
            List<Excavations.Piece> all = kept.Count == 0 ? group : [.. group, .. Excavations.Pieces(m, ctx.Services, kept, spec.WorkingSpace, spec.Blinding, [])];
            var kind = Excavations.Resolve(spec, all.Where(p => p.Z < top - 1e-3).ToList(), top);
            var dig = Upsert(ctx, mine, taken, ids0, named, topsoil: false, settings, topsoil, phase, kind);
            ids.Add((JsonNode)dig);
            if (topsoil > 0)
            {
                var strip = new JsonObject { ["kind"] = "topsoil", ["depth"] = topsoil };
                if (Json.Number(a["margin"]) is { } margin) strip["margin"] = margin;
                if (Json.Number(a["top"]) is { } own) strip["top"] = own;
                topsoilIds.Add((JsonNode)Upsert(ctx, Mine(m, existing, taken, ids0, topsoil: true), taken, ids0, named, topsoil: true, strip, null, phase, "topsoil"));
            }
        }
        // A footing taken into a dig leaves the other digs of its kind (a footing is dug once); a dig left with none goes.
        foreach (var soil in new[] { false, true })
        {
            var into = taken.Select(m.Get).OfType<Entity>().Where(x => (x.Str("kind") == "topsoil") == soil).SelectMany(x => Excavations.FootingsOf(m, x)).Select(f => f.Id).ToHashSet();
            foreach (var other in existing.Where(x => !taken.Contains(x.Id) && (x.Str("kind") == "topsoil") == soil).Select(x => m.Get(x.Id)).OfType<Entity>())
            {
                var own = Excavations.FootingsOf(m, other).Select(f => f.Id).ToList();
                if (!own.Any(into.Contains)) continue;
                var left = own.Where(id => !into.Contains(id)).ToList();
                if (left.Count == 0) { ctx.Remove(other.Id); continue; }
                var attrs = other.CloneAttrs();
                attrs["footings"] = new JsonArray([.. left.Select(id => (JsonNode)id)]);
                ctx.Replace(other.With(attrs: attrs));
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

    /// <summary>The excavation already dug for one of the footings (not yet taken by another house), as it is now.</summary>
    static Entity? Mine(IModelView m, List<Entity> existing, HashSet<string> taken, List<string> footings, bool topsoil) =>
        existing.FirstOrDefault(x => !taken.Contains(x.Id) && (x.Str("kind") == "topsoil") == topsoil && m.Get(x.Id) is { } now
            && Excavations.FootingsOf(m, now).Any(f => footings.Contains(f.Id))) is { } found ? m.Get(found.Id) : null;

    /// <summary>
    /// An excavation for the footings: <paramref name="mine"/> (<see cref="Mine"/>) laid out again, the footings it digs for kept (but
    /// those <paramref name="named"/> by the run that another house took) and those given added, else a new one.
    /// </summary>
    static string Upsert(ICommandContext ctx, Entity? mine, HashSet<string> taken, List<string> footings, IReadOnlySet<string> named, bool topsoil, JsonObject settings, double? below, string? phase, string kind)
    {
        var list = new JsonArray(footings.Select(f => (JsonNode)f).ToArray());
        if (mine != null && ctx.Model.Get(mine.Id) is { } e)
        {
            taken.Add(e.Id);
            var attrs = e.CloneAttrs();
            // The footings it digs for, in their order, and the new ones after them; one of them named that another house took goes.
            var before = Excavations.FootingsOf(ctx.Model, e).Select(f => f.Id).Where(id => footings.Contains(id) || !named.Contains(id)).ToList();
            attrs["footings"] = new JsonArray([.. before.Concat(footings.Where(id => !before.Contains(id))).Select(id => (JsonNode)id)]);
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
        // Numbered after those of its kind, past any name already taken (a dig deleted would otherwise give its number again, audit P5).
        var names = ctx.Model.OfClass(Excavations.Class).Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        var n = ctx.Model.OfClass(Excavations.Class).Count(x => (x.Str("kind") == "topsoil") == topsoil) + 1;
        while (names.Contains($"{Excavations.NameOf(kind)} {n}")) n++;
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
            if (k == "swell") Swell(v);
            if (k == "depth" && v < 0.01) throw new CommandException("A topsoil strip is at least 0.01 m deep.");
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
