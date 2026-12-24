using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// Member frames, the element (docs/plan-members-from-lines.md, decisions 3262–3266): <c>LapinMemberFrame</c> stands where its
/// lines were drawn (its origin, storey-relative, and its plane's two axes) and takes its members from its type,
/// <c>LapinMemberFrameType</c>, which holds the lines with each one's profile, grade, role, offset and joints (the template every
/// frame of it follows). Made from drafted lines by Convert to… (<c>memberFrame</c>), placed again, repeated at a spacing, its
/// members' profiles changed, its lines drawn back into a view and replaced. IFC: an IfcElementAssembly of its type's kind over
/// its members (each an IfcMember of its role); the Member frames schedule; the timber ones in the wood module's Timber schedule.
/// </summary>
public static class MemberFrameCommands
{
    const string Origin = "origin", XAxis = "xAxis", YAxis = "yAxis";

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(MemberFrames.Class, "Member frame", [], MemberFrames.Color));
        r.Class(new(MemberFrames.TypeClass, "Member frame type",
        [
            new("kind", "Material kind", "choice", Choices: MemberFrames.Kinds),
            new("assembly", "Assembly (IFC)", "choice", Choices: MemberFrames.Assemblies),
            new("grade", "Grade", "text"),
            new("material", "Material", "materialRef"),
        ], MemberFrames.Color, Kind: "type"));
        r.Geometry(MemberFrames.Class, Geometry);
        r.Quantities(MemberFrames.Class, Quantities);
        r.Service<IIfcExportKind>(new ExportKind());
        r.Service<IScheduleSource>(new MemberFramesSchedule());
        r.Service<LineworkConverter>(Converter);
        // Moved, turned, mirrored, copied, arrayed (along a ridge's line too) and raised by the generic tools.
        r.Service<IElementPlacement>(new FramePlacement());
        r.Service<IElementRise>(new FramePlacement());
        r.Catalog("memberFrameProfiles", new JsonObject
        {
            ["timber"] = new JsonArray([.. MemberFrames.TimberSizes.Select(x => (JsonNode)x)]),
            ["steel"] = new JsonArray([.. Section.CommonNames.Select(x => (JsonNode)x)]),
            ["grades"] = new JsonArray([.. MemberFrames.Grades.Select(x => (JsonNode)x)]),
            ["roles"] = new JsonArray([.. MemberFrames.Roles.Select((x, i) => (JsonNode)new JsonObject { ["role"] = x, ["label"] = MemberFrames.RoleLabels[i] })]),
            ["joints"] = new JsonArray([.. MemberFrames.Joints.Select(x => (JsonNode)x)]),
        });

        // {viewId, lines: [{a, b, layer?}] in the view's 2D, chordProfile?, webProfile?, grade?, assembly?, profilesFromLayers?, name?}
        // → {id, typeId}: a frame type of the lines, and a frame where they were drawn.
        r.Command("createFrame", "Member frame from lines", (ctx, a) =>
        {
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var lines = (a["lines"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(l => (A: Args.Point(l["a"], "a line's start"), B: Args.Point(l["b"], "a line's end"), Layer: (string?)l["layer"]))
                .Where(l => (l.B - l.A).Length >= 0.005).ToList();
            if (lines.Count < 2) throw new CommandException("A member frame needs two lines or more, each 5 mm long at least.");
            var midX = lines.Average(l => (l.A.X + l.B.X) / 2);
            var plane = Views.PlaneOf(ctx.Model, ctx.Services, view, midX) ?? throw new CommandException("The view lies on no plane (an elevation without one yet, a 3D view): draw the lines on a section, an elevation, a reference plane or a plan.");
            var min = new Vec2(lines.Min(l => Math.Min(l.A.X, l.B.X)), lines.Min(l => Math.Min(l.A.Y, l.B.Y)));
            var local = lines.Select(l => (A: l.A - min, B: l.B - min, l.Layer)).ToList();
            var roles = MemberFrames.RolesOf([.. local.Select(l => (l.A, l.B))]);
            var chord = (string?)a["chordProfile"] is { Length: > 0 } cp ? cp : "45x145 mm";
            var web = (string?)a["webProfile"] is { Length: > 0 } wp ? wp : "45x95 mm";
            var fromLayers = a["profilesFromLayers"] is not JsonValue fl || !fl.TryGetValue<bool>(out var flv) || flv;
            var members = new List<FrameMember>();
            for (var i = 0; i < local.Count; i++)
            {
                var role = roles[i];
                var profile = fromLayers && local[i].Layer is { Length: > 0 } layer && MemberFrames.Resolve(JsonValue.Create(layer.Trim())) != null ? layer.Trim()
                    : MemberFrames.RankOf(role) >= 2 ? chord : web;
                members.Add(new FrameMember($"m{i + 1}", role, local[i].A, local[i].B, JsonValue.Create(profile)));
            }
            foreach (var x in members.Select(x => (string)x.Section!).Distinct())
                if (MemberFrames.Resolve(JsonValue.Create(x)) == null) throw new CommandException($"No profile reads as „{x}”: a timber size (45x145 mm) or a profile's name (IPE 200, RHS 100×100×5).");
            var timber = members.Count(x => MemberFrames.IsTimber(x.Section));
            var kind = timber == members.Count ? "timber" : timber == 0 ? "steel" : "other";
            var assembly = (string?)a["assembly"] is { } asm && MemberFrames.Assemblies.Contains(asm) ? asm : "TRUSS";
            var grade = (string?)a["grade"] is { Length: > 0 } g ? g : kind == "steel" ? "S235" : "C24";
            var type = CreateType(ctx, (string?)a["name"], members, kind, assembly, grade);
            var world = plane.World(min);
            var storey = StoreyAt(ctx.Model, lines.SelectMany(l => new[] { plane.World(l.A).Z, plane.World(l.B).Z }).Min());
            var id = Add(ctx, storey, type, world, plane.Right, plane.Up);
            return new JsonObject { ["id"] = id, ["typeId"] = type.Id };
        });

        // {typeId, storeyId?, origin: [x, y, z] (storey-relative), xAxis?, yAxis?} → {id}: another frame of a type, upright along x by default.
        // catalogue description: Another frame of a member-frame type at a point: {typeId, storeyId?, origin: [x, y, z] (storey-relative), xAxis?, yAxis?} → {id}; upright along x by default.
        r.Command("placeFrame", "Place member frame", (ctx, a) =>
        {
            var type = TypeOrThrow(ctx.Model, (string?)a["typeId"]);
            var storey = Spatial.Require(ctx.Model, (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id, IfcClass.BuildingStorey);
            var o = Args.TryPoint3(a[Origin]) ?? throw new CommandException("Where? Give the frame's origin [x, y, z].");
            var x = (Args.TryPoint3(a[XAxis]) ?? new Vec3(1, 0, 0));
            var y = (Args.TryPoint3(a[YAxis]) ?? Vec3.UnitZ);
            var (ux, uy) = Orthonormal(x, y);
            return new JsonObject { ["id"] = Add(ctx, storey, type, o with { Z = o.Z + storey.Num("elevation") }, ux, uy) };
        });

        // {id, spacing, count, reverse?} → {ids}: count − 1 copies at the spacing along the frame's normal, each a frame of the same type.
        r.Command("repeatFrame", "Repeat member frame", (ctx, a) =>
        {
            var e = FrameOrThrow(ctx.Model, (string?)a["id"]);
            var spacing = Args.Number(a, "spacing");
            if (!(spacing >= 0.01)) throw new CommandException("The spacing is 10 mm at least.");
            var count = (int)Math.Round(Args.Number(a, "count"));
            if (count is < 2 or > 1000) throw new CommandException("Repeat makes 2 to 1000 frames (the one selected among them).");
            var (o, x, y, n) = PlacementOf(ctx.Model, e);
            if (a["reverse"] is JsonValue rv && rv.TryGetValue<bool>(out var rev) && rev) n = -n;
            var type = TypeOf(ctx.Model, e) ?? throw new CommandException("The frame has no type.");
            var storey = Spatial.StoreyOf(ctx.Model, e.Id) ?? Spatial.Storeys(ctx.Model).First();
            var ids = new JsonArray();
            for (var k = 1; k < count; k++)
            {
                var id = Add(ctx, storey, type, o + n * (spacing * k), x, y);
                if (e.Name != type.Name) ctx.Replace(ctx.Model.Get(id)!.With(name: e.Name));
                ids.Add((JsonNode)id);
            }
            return new JsonObject { ["ids"] = ids };
        });

        // {id | typeId, keys | key, role?, section?, grade? ("": the type's), offset?, rank? (null: the role's), startJoint?, endJoint?, a?, b?}:
        // members of the type changed; every frame of it follows.
        r.Command("updateFrameMember", "Change frame member", (ctx, a) =>
        {
            var type = (string?)a["typeId"] is { } tid ? TypeOrThrow(ctx.Model, tid) : TypeOf(ctx.Model, FrameOrThrow(ctx.Model, (string?)a["id"])) ?? throw new CommandException("The frame has no type.");
            var keys = a["keys"] is JsonArray ka ? ka.Select(k => (string?)k).OfType<string>().ToHashSet() : (string?)a["key"] is { } one ? [one] : [];
            if (keys.Count == 0) throw new CommandException("Which members? Give their keys.");
            var members = MemberFrames.Members(type);
            if (keys.Except(members.Select(m => m.Key)).FirstOrDefault() is { } missing) throw new CommandException($"The frame has no member „{missing}”.");
            if ((a["a"] != null || a["b"] != null) && keys.Count != 1) throw new CommandException("A member's ends are moved one member at a time.");
            var next = members.Select(m =>
            {
                if (!keys.Contains(m.Key)) return m;
                if ((string?)a["role"] is { } role) m = m with { Role = MemberFrames.Roles.Contains(role) ? role : throw new CommandException($"A member's role is one of {string.Join(", ", MemberFrames.Roles)}.") };
                if (a["section"] is { } sec)
                {
                    if (MemberFrames.Resolve(sec) == null) throw new CommandException($"No profile reads as „{MemberFrames.Label(sec)}”: a timber size (45x145 mm) or a profile's name (IPE 200).");
                    m = m with { Section = sec is JsonValue sv && sv.TryGetValue<string>(out var st) ? JsonValue.Create(st.Trim()) : sec.DeepClone() };
                }
                if (a.ContainsKey("grade")) m = m with { Grade = (string?)a["grade"] is { Length: > 0 } g ? g.Trim() : null };
                if (Json.Number(a["offset"]) is { } off) m = m with { Offset = off };
                if (a.ContainsKey("rank")) m = m with { OwnRank = Json.Number(a["rank"]) is { } rk ? Math.Clamp((int)Math.Round(rk), 0, 9) : null };
                if ((string?)a["startJoint"] is { } sj) m = m with { StartJoint = Joint(sj) };
                if ((string?)a["endJoint"] is { } ej) m = m with { EndJoint = Joint(ej) };
                if (Args.TryPoint(a["a"]) is { } pa) m = m with { A = pa };
                if (Args.TryPoint(a["b"]) is { } pb) m = m with { B = pb };
                if (m.LineLength < 0.005) throw new CommandException("A member is 5 mm long at least.");
                return m;
            }).ToList();
            SetMembers(ctx, type, next);
            return null;
        });

        // {id, viewId, ids, keep?}: the frame's type takes the drafted lines chosen (on the frame's plane) as its lines; a line where a
        // member was (its ends nearest) stays that member (its key, profile, role, GlobalId), a new one is a new member.
        r.Command("replaceFrameLines", "Replace frame lines", (ctx, a) =>
        {
            var e = FrameOrThrow(ctx.Model, (string?)a["id"]);
            var type = TypeOf(ctx.Model, e) ?? throw new CommandException("The frame has no type.");
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var drafted = Args.Ids(a).Select(ctx.Model.Get).OfType<Entity>().Where(x => x.Class == IfcClass.Annotation && x.PredefinedType == "DRAFT").ToList();
            var pieces = drafted.SelectMany(Pieces).ToList();
            if (pieces.Count < 2) throw new CommandException("Select two drafted lines or more (lines or polylines) to be the frame's lines.");
            var plane = Views.PlaneOf(ctx.Model, ctx.Services, view, pieces.Average(p => (p.A.X + p.B.X) / 2)) ?? throw new CommandException("The view lies on no plane.");
            var (o, x, y, n) = PlacementOf(ctx.Model, e);
            Vec2 Local(Vec2 p)
            {
                var w = plane.World(p);
                if (Math.Abs(Vec3.Dot(w - o, n)) > 0.001) throw new CommandException("The lines are not on the frame's plane: draw them on a view lying on it (Edit lines puts its lines there).");
                return new Vec2(Vec3.Dot(w - o, x), Vec3.Dot(w - o, y));
            }
            var lines = pieces.Select(p => (A: Local(p.A), B: Local(p.B), p.Layer)).Where(l => (l.B - l.A).Length >= 0.005).ToList();
            SetMembers(ctx, type, Matched(MemberFrames.Members(type), lines));
            if (!(a["keep"] is JsonValue kv && kv.TryGetValue<bool>(out var keep) && keep))
                foreach (var d in drafted) ctx.Remove(d.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        // {id, viewId} → {ids}: the frame's lines as drafted lines on the view (which must lie on its plane), each on a layer named after its profile.
        r.Command("frameLinesToDrafting", "Edit frame lines", (ctx, a) =>
        {
            var e = FrameOrThrow(ctx.Model, (string?)a["id"]);
            var type = TypeOf(ctx.Model, e) ?? throw new CommandException("The frame has no type.");
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var (o, x, y, n) = PlacementOf(ctx.Model, e);
            var plane = Views.PlaneOf(ctx.Model, ctx.Services, view) ?? throw new CommandException("The view lies on no plane.");
            var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("No drafting here.");
            var draw = catalog.Command("drafting.draw") ?? throw new CommandException("This edition has no drafting.");
            var layer = catalog.Command("drafting.setLayer");
            var ids = new JsonArray();
            foreach (var g in MemberFrames.Members(type).GroupBy(m => MemberFrames.Label(m.Section)))
            {
                var shapes = new JsonArray();
                foreach (var m in g)
                {
                    var (pa, pb) = (o + x * m.A.X + y * m.A.Y, o + x * m.B.X + y * m.B.Y);
                    var (la, oa) = plane.Local(pa);
                    var (lb, ob) = plane.Local(pb);
                    if (Math.Abs(oa) > 0.001 || Math.Abs(ob) > 0.001) throw new CommandException("The frame does not lie on this view's plane: open a section or a reference plane through it.");
                    shapes.Add((JsonNode)new JsonObject { ["type"] = "line", ["a"] = new JsonArray(la.X, la.Y), ["b"] = new JsonArray(lb.X, lb.Y) });
                }
                // The layer named after the profile, made when the project has none of that name (a layer there is kept as it is).
                layer?.Handler(ctx, new JsonObject { ["name"] = g.Key });
                var made = draw.Handler(ctx, new JsonObject { ["viewId"] = view.Id, ["layer"] = g.Key, ["shapes"] = shapes });
                if (made?["ids"] is JsonArray mi) foreach (var i in mi) ids.Add(i?.DeepClone());
            }
            return new JsonObject { ["ids"] = ids };
        });

        r.Command("setFrameType", "Change member frame type", (ctx, a) =>
        {
            var type = TypeOrThrow(ctx.Model, (string?)a["typeId"]);
            foreach (var id in Args.Ids(a))
            {
                var e = FrameOrThrow(ctx.Model, id);
                var named = e.Name == TypeOf(ctx.Model, e)?.Name;
                ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
                if (named) ctx.Replace(ctx.Model.Get(e.Id)!.With(name: type.Name));
            }
            return null;
        });

        // {id} (a frame or its type): its type and every member as built (length, volume, the cuts at each end).
        r.Query("frameMembers", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("There is no such frame.");
            var type = e.Class == MemberFrames.TypeClass ? e : e.Class == MemberFrames.Class ? TypeOf(q.Model, e) : null;
            if (type == null) throw new CommandException("Not a member frame.");
            var grade = type.Str("grade");
            JsonArray Cuts(IEnumerable<FrameCut> cs) => new([.. cs.Select(c => (JsonNode)new JsonObject { ["kind"] = c.Kind, ["against"] = c.Against, ["angle"] = c.Angle })]);
            return new JsonObject
            {
                ["typeId"] = type.Id, ["name"] = type.Name, ["kind"] = type.Str("kind"), ["assembly"] = type.Str("assembly"), ["grade"] = grade,
                ["frames"] = q.Model.OfClass(MemberFrames.Class).Count(f => TypeOf(q.Model, f)?.Id == type.Id),
                ["members"] = new JsonArray([.. MemberFrames.BuildOf(type).Select(b => (JsonNode)new JsonObject
                {
                    ["key"] = b.Member.Key, ["role"] = b.Member.Role, ["roleLabel"] = MemberFrames.RoleLabel(b.Member.Role),
                    ["section"] = b.Member.Section?.DeepClone(), ["sectionLabel"] = MemberFrames.Label(b.Member.Section),
                    ["grade"] = b.Member.Grade, ["effectiveGrade"] = b.Member.Grade ?? grade, ["offset"] = b.Member.Offset, ["rank"] = b.Member.Rank,
                    ["startJoint"] = b.Member.StartJoint, ["endJoint"] = b.Member.EndJoint,
                    ["a"] = new JsonArray(b.Member.A.X, b.Member.A.Y), ["b"] = new JsonArray(b.Member.B.X, b.Member.B.Y),
                    ["length"] = Math.Round(b.Length, 6), ["volume"] = Math.Round(b.Volume, 9),
                    ["startCuts"] = Cuts(b.StartCuts), ["endCuts"] = Cuts(b.EndCuts), ["problem"] = b.Problem,
                })]),
            };
        });
    }

    static string Joint(string j) => MemberFrames.Joints.Contains(j) ? j : throw new CommandException($"A joint is one of {string.Join(", ", MemberFrames.Joints)}.");

    // ------------------------------------------------------------ the model

    public static Entity? TypeOf(IModelView m, Entity frame) => m.RelatingOf(frame.Id, IfcClass.RelDefinesByType) is { Class: MemberFrames.TypeClass } t ? t : null;

    static Entity TypeOrThrow(IModelView m, string? id) => m.Get(id ?? "") is { Class: MemberFrames.TypeClass } t ? t : throw new CommandException("There is no such member frame type.");

    static Entity FrameOrThrow(IModelView m, string? id) => m.Get(id ?? "") is { Class: MemberFrames.Class } e ? e : throw new CommandException("Not a member frame.");

    public static Entity CreateType(IEdit edit, string? name, IReadOnlyList<FrameMember> members, string kind, string assembly, string grade)
    {
        var material = Materials.Ensure(edit, kind == "steel" ? "Steel" : "Timber");
        var stem = assembly == "TRUSS" ? "Truss" : "Frame";
        var taken = edit.Model.OfClass(MemberFrames.TypeClass).Select(t => t.Name).ToHashSet();
        var n = 1;
        while (taken.Contains($"{stem} {n}")) n++;
        var attrs = new JsonObject
        {
            ["members"] = MemberFrames.ToJson(members), ["kind"] = kind, ["assembly"] = assembly, ["grade"] = grade, ["material"] = material.Id, ["rev"] = 1,
        };
        var type = new Entity(edit.NewId(), MemberFrames.TypeClass, string.IsNullOrWhiteSpace(name) ? $"{stem} {n}" : name.Trim(), attrs, null);
        edit.Add(type);
        return type;
    }

    /// <summary>A frame of a type on a storey: its origin (world, kept storey-relative) and its plane's axes (made square).</summary>
    public static string Add(IEdit edit, Entity storey, Entity type, Vec3 origin, Vec3 x, Vec3 y)
    {
        var (ux, uy) = Orthonormal(x, y);
        var level = storey.Num("elevation");
        var attrs = new JsonObject { [Origin] = P3(origin with { Z = origin.Z - level }), [XAxis] = P3(ux), [YAxis] = P3(uy) };
        var e = new Entity(edit.NewId(), MemberFrames.Class, type.Name, attrs, null);
        edit.Add(e);
        Spatial.Contain(edit, storey.Id, e.Id);
        edit.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
        return e.Id;
    }

    static void SetMembers(IEdit edit, Entity type, IReadOnlyList<FrameMember> members)
    {
        var attrs = type.CloneAttrs();
        attrs["members"] = MemberFrames.ToJson(members);
        edit.Replace(type.With(attrs: attrs));
    }

    static (Vec3 X, Vec3 Y) Orthonormal(Vec3 x, Vec3 y)
    {
        if (x.Length < 1e-9) throw new CommandException("The frame's x axis has no length.");
        var ux = x.Normalized();
        var py = y - ux * Vec3.Dot(y, ux);
        if (py.Length < 1e-9) throw new CommandException("The frame's two axes are in line.");
        return (ux, py.Normalized());
    }

    /// <summary>A frame's origin (world), its plane's axes, and its normal (x × y).</summary>
    public static (Vec3 O, Vec3 X, Vec3 Y, Vec3 N) PlacementOf(IModelView m, Entity e)
    {
        var o = Args.TryPoint3(e.Attrs[Origin]) ?? Vec3.Zero;
        o = o with { Z = o.Z + Spatial.Elevation(m, e) };
        var x = Args.TryPoint3(e.Attrs[XAxis]) ?? new Vec3(1, 0, 0);
        var y = Args.TryPoint3(e.Attrs[YAxis]) ?? Vec3.UnitZ;
        var (ux, uy) = (x.Normalized(), y.Normalized());
        return (o, ux, uy, Vec3.Cross(ux, uy).Normalized());
    }

    /// <summary>The storey a frame whose lowest point is at <paramref name="z"/> stands on: the highest at or below it.</summary>
    static Entity StoreyAt(IModelView m, double z) =>
        Spatial.Storeys(m).LastOrDefault(s => s.Num("elevation") <= z + 1e-6) ?? Spatial.Storeys(m).First();

    static JsonArray P3(Vec3 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9), Math.Round(p.Z, 9));

    /// <summary>A drafted line's or polyline's straight pieces (in its view's 2D) with its layer; nothing for any other shape.</summary>
    static IEnumerable<(Vec2 A, Vec2 B, string? Layer)> Pieces(Entity d)
    {
        if (d.Attrs["shape"] is not JsonObject s) yield break;
        var layer = d.Str("layer");
        switch ((string?)s["type"])
        {
            case "line" when Args.TryPoint(s["a"]) is { } a && Args.TryPoint(s["b"]) is { } b:
                yield return (a, b, layer);
                break;
            case "polyline":
            {
                var pts = Args.StoredPoints(s["pts"]);
                for (var i = 0; i + 1 < pts.Count; i++) yield return (pts[i], pts[i + 1], layer);
                if (s["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var closed) && closed && pts.Count > 2) yield return (pts[^1], pts[0], layer);
                break;
            }
        }
    }

    /// <summary>
    /// New lines given to the members they were (decision 3262): pairs taken nearest first by the sum of their ends' distances (either
    /// way round), each within a quarter of the member's length or 300 mm; a matched line keeps its member (key, role, profile…, turned
    /// to run as the member did), a new one is a new member of the role its place gives and the profile of its layer or of its role's
    /// members; members no line matched go.
    /// </summary>
    public static List<FrameMember> Matched(IReadOnlyList<FrameMember> old, IReadOnlyList<(Vec2 A, Vec2 B, string? Layer)> lines)
    {
        var pairs = new List<(double Cost, int Line, int Member, bool Reversed)>();
        for (var i = 0; i < lines.Count; i++)
            for (var j = 0; j < old.Count; j++)
            {
                var same = (lines[i].A - old[j].A).Length + (lines[i].B - old[j].B).Length;
                var back = (lines[i].A - old[j].B).Length + (lines[i].B - old[j].A).Length;
                var cost = Math.Min(same, back);
                if (cost <= Math.Max(0.25 * old[j].LineLength, 0.3)) pairs.Add((cost, i, j, back < same));
            }
        var lineOf = new Dictionary<int, (int Member, bool Reversed)>();
        var usedMembers = new HashSet<int>();
        foreach (var p in pairs.OrderBy(p => p.Cost))
        {
            if (lineOf.ContainsKey(p.Line) || usedMembers.Contains(p.Member)) continue;
            lineOf[p.Line] = (p.Member, p.Reversed);
            usedMembers.Add(p.Member);
        }
        var roles = MemberFrames.RolesOf([.. lines.Select(l => (l.A, l.B))]);
        JsonNode? Common(bool chords) => old.Where(m => (m.Rank >= 2) == chords).GroupBy(m => MemberFrames.Label(m.Section)).OrderByDescending(g => g.Count()).FirstOrDefault()?.First().Section
            ?? old.FirstOrDefault()?.Section;
        var keys = old.Select(m => m.Key).ToList();
        var o = new List<FrameMember>();
        for (var i = 0; i < lines.Count; i++)
        {
            var (a, b, layer) = lines[i];
            if (lineOf.TryGetValue(i, out var hit))
            {
                o.Add(hit.Reversed ? old[hit.Member] with { A = b, B = a } : old[hit.Member] with { A = a, B = b });
                continue;
            }
            var key = MemberFrames.NextKey(keys);
            keys.Add(key);
            var role = roles[i];
            JsonNode? section = layer is { Length: > 0 } && MemberFrames.Resolve(JsonValue.Create(layer.Trim())) != null ? JsonValue.Create(layer.Trim()) : Common(MemberFrames.RankOf(role) >= 2)?.DeepClone();
            o.Add(new FrameMember(key, role, a, b, section ?? JsonValue.Create("45x95 mm")));
        }
        return o;
    }

    // ------------------------------------------------------------ geometry, quantities

    static ElementGeometry? Geometry(Entity e, IModelView m, IServices? services)
    {
        if (TypeOf(m, e) is not { } type) return new ElementGeometry([], Diagnostics: ["The member frame has no type."]);
        var (o, x, y, n) = PlacementOf(m, e);
        var material = type.Str("material");
        var color = material != null ? Materials.ColorOf(m, material) : MemberFrames.Color;
        var grade = type.Str("grade");
        var parts = new List<GeometryPart>();
        var problems = new List<string>();
        foreach (var b in MemberFrames.BuildOf(type))
        {
            if (b.Body == null) { problems.Add($"{MemberFrames.RoleLabel(b.Member.Role)} {b.Member.Key}: {b.Problem}"); continue; }
            var body = SolidBuilder.Transform(b.Body, p => o + x * p.X + y * p.Y + n * p.Z);
            var section = MemberFrames.Label(b.Member.Section);
            var g = b.Member.Grade ?? grade;
            var props = new List<(string, string)> { ("Role", MemberFrames.RoleLabel(b.Member.Role)), ("Section", section), ("Length", Math.Round(b.Length, 3).ToString(CultureInfo.InvariantCulture)) };
            if (g != null) props.Insert(2, ("Grade", g));
            parts.Add(new GeometryPart($"{MemberFrames.RoleLabel(b.Member.Role)} {section}", color, body, material, $"member:{b.Member.Key}")
            {
                Ifc = MemberFrames.IfcOf(b.Member.Role), Properties = props, PropertySet = "Lapin_FrameMember",
            });
        }
        return new ElementGeometry(parts, Diagnostics: problems.Count > 0 ? problems : null);
    }

    static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        if (TypeOf(m, e) is not { } type) yield break;
        var built = MemberFrames.BuildOf(type).Where(b => b.Body != null).ToList();
        var members = MemberFrames.Members(type);
        if (members.Count == 0) yield break;
        var us = members.SelectMany(x => new[] { x.A.X, x.B.X }).ToList();
        var vs = members.SelectMany(x => new[] { x.A.Y, x.B.Y }).ToList();
        yield return new QuantitySet("Lapin_FrameQuantities",
        [
            new("MemberCount", built.Count, "COUNT", "Members"),
            new("MemberLength", built.Sum(b => b.Length), "LENGTH", "Members' length"),
            new("NetVolume", built.Sum(b => b.Volume), "VOLUME", "Net volume"),
            new("Span", us.Max() - us.Min(), "LENGTH"),
            new("Height", vs.Max() - vs.Min(), "LENGTH"),
        ]);
    }

    /// <summary>A frame carried by a move, a turn, a mirror, a copy or an array: its origin and its axes in plan; raised, its origin.</summary>
    sealed class FramePlacement : IElementPlacement, IElementRise
    {
        public bool Handles(Entity e) => e.Class == MemberFrames.Class;

        public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving) => ctx.Replace(Carried(e, t));

        public string? Copy(ICommandContext ctx, Entity e, Placement2D t)
        {
            var id = Placement.DeepCopy(ctx, e, Placement2D.Move(new Vec2(0, 0)));
            ctx.Replace(Carried(ctx.Model.Get(id)!, t));
            return id;
        }

        public bool Lift(ICommandContext ctx, Entity e, double dz)
        {
            var attrs = e.CloneAttrs();
            var o = Args.TryPoint3(e.Attrs[Origin]) ?? Vec3.Zero;
            attrs[Origin] = P3(o with { Z = o.Z + dz });
            ctx.Replace(e.With(attrs: attrs));
            return true;
        }

        static Entity Carried(Entity e, Placement2D t)
        {
            var attrs = e.CloneAttrs();
            var o = Args.TryPoint3(e.Attrs[Origin]) ?? Vec3.Zero;
            var p = t.Point(o.Xy);
            attrs[Origin] = P3(new Vec3(p.X, p.Y, o.Z));
            foreach (var k in new[] { XAxis, YAxis })
            {
                var v = Args.TryPoint3(e.Attrs[k]) ?? (k == XAxis ? new Vec3(1, 0, 0) : Vec3.UnitZ);
                var d = t.Dir(v.Xy);
                attrs[k] = P3(new Vec3(d.X, d.Y, v.Z));
            }
            return e.With(attrs: attrs);
        }
    }

    /// <summary>A frame is written as an IfcElementAssembly of its type's kind (TRUSS by default), over its members.</summary>
    sealed class ExportKind : IIfcExportKind
    {
        public IfcExportKind? KindOf(IModelView m, Entity e)
        {
            if (e.Class != MemberFrames.Class) return null;
            var type = TypeOf(m, e);
            var asm = type?.Str("assembly") is { } s && MemberFrames.Assemblies.Contains(s) ? s : "TRUSS";
            return new("IfcElementAssembly", asm, asm == "USERDEFINED" ? type?.Name : null, true);
        }
    }

    // ------------------------------------------------------------ Convert to…

    /// <summary>
    /// Drafted lines made one member frame (decision 3262): every straight piece of the lines and polylines chosen, on a section, an
    /// elevation, a reference plane or a plan; their profiles from the options (chords and webs) or from their layers' names.
    /// </summary>
    public static readonly LineworkConverter Converter = new("memberFrame", "Member frame (truss)", "structure", "any", ["section", "elevation", "plane", "plan"],
    [
        new("chordProfile", "Chords' profile", "choice", JsonValue.Create("45x145 mm"), [.. MemberFrames.TimberSizes, .. Section.CommonNames]),
        new("webProfile", "Webs' profile", "choice", JsonValue.Create("45x95 mm"), [.. MemberFrames.TimberSizes, .. Section.CommonNames]),
        new("grade", "Grade", "choice", JsonValue.Create("C24"), MemberFrames.Grades),
        new("profilesFromLayers", "A layer named as a profile gives its lines that profile", "bool", JsonValue.Create(true)),
        new("assembly", "Kind", "choice", JsonValue.Create("TRUSS"), MemberFrames.Assemblies, ChoiceLabels: ["Truss", "Braced frame", "Girder", "Rigid frame", "Beam grid", "Other"]),
    ],
    (q, view, s, o) =>
    {
        if (s.Curved) throw new CommandException($"A member is straight: the {s.Kind} is not converted (draw its chords as lines).");
        if (!s.Pieces().Any(p => (p.B - p.A).Length >= 0.005)) throw new CommandException("It has no length.");
        return [];
    }, "One element of all the lines chosen: each straight piece a member of the profile chosen (chords and webs), cut where they meet.")
    {
        Together = (q, view, shapes, o) =>
        {
            var lines = new JsonArray();
            foreach (var s in shapes)
                foreach (var (a, b) in s.Pieces())
                    if ((b - a).Length >= 0.005)
                        lines.Add((JsonNode)new JsonObject { ["a"] = new JsonArray(a.X, a.Y), ["b"] = new JsonArray(b.X, b.Y), ["layer"] = s.Layer });
            if (lines.Count < 2) return [new LineworkGroup([.. shapes.Select(s => s.Id)], []) { Why = "A member frame needs two lines or more." }];
            var args = new JsonObject { ["viewId"] = view.Id, ["lines"] = lines };
            foreach (var k in new[] { "chordProfile", "webProfile", "grade", "profilesFromLayers", "assembly" })
                if (o[k] is { } v) args[k] = v.DeepClone();
            return [new LineworkGroup([.. shapes.Select(s => s.Id)], [new TableStep("structure.createFrame", args, $"A member frame of {lines.Count} members")])];
        },
    };
}

/// <summary>
/// The Member frames schedule (decision 3264): every member frame's members, of every material, grouped by frame (its name), member,
/// profile, grade and length (to 1 mm): the pieces (repeats add theirs), the total length and the volume; totals per profile and grade.
/// </summary>
public sealed class MemberFramesSchedule : IScheduleSource
{
    public string Kind => "memberFrames";
    public string Label => "Member frames";

    public sealed record Row(string Frame, string Member, string Profile, string Grade, double Length, int Count, double Volume);

    public static List<Row> Rows(IModelView m)
    {
        var items = new List<(string Frame, int Order, string Member, string Profile, string Grade, double Length, double Volume)>();
        foreach (var e in m.OfClass(MemberFrames.Class))
        {
            if (MemberFrameCommands.TypeOf(m, e) is not { } type) continue;
            var grade = type.Str("grade") ?? "";
            foreach (var b in MemberFrames.BuildOf(type).Where(b => b.Body != null))
                items.Add((e.Name, Array.IndexOf(MemberFrames.Roles, b.Member.Role), MemberFrames.RoleLabel(b.Member.Role), MemberFrames.Label(b.Member.Section), b.Member.Grade ?? grade, Math.Round(b.Length, 3), b.Volume));
        }
        return [.. items.GroupBy(x => (x.Frame, x.Order, x.Member, x.Profile, x.Grade, x.Length))
            .OrderBy(g => g.Key.Frame, NaturalOrder.IgnoreCase).ThenBy(g => g.Key.Order).ThenBy(g => g.Key.Profile, NaturalOrder.IgnoreCase).ThenByDescending(g => g.Key.Length)
            .Select(g => new Row(g.Key.Frame, g.Key.Member, g.Key.Profile, g.Key.Grade, g.Key.Length, g.Count(), g.Sum(x => x.Volume)))];
    }

    public ScheduleGrid Grid(IQueryContext q)
    {
        static string N(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
        var rows = Rows(q.Model);
        var grid = rows.Select(x => (IReadOnlyList<string>)[x.Frame, x.Member, x.Profile, x.Grade, N(x.Length * 1000, "0"), x.Count.ToString(CultureInfo.InvariantCulture), N(x.Length * x.Count, "0.00"), N(x.Volume, "0.000")]).ToList();
        foreach (var t in rows.GroupBy(x => (x.Profile, x.Grade)).OrderBy(g => g.Key.Profile, NaturalOrder.IgnoreCase))
            grid.Add(["Total", "", t.Key.Profile, t.Key.Grade, "", t.Sum(x => x.Count).ToString(CultureInfo.InvariantCulture), N(t.Sum(x => x.Length * x.Count), "0.00"), N(t.Sum(x => x.Volume), "0.000")]);
        return new ScheduleGrid(Label, ["Frame", "Member", "Profile", "Grade", "Length (mm)", "Pieces", "Total length (m)", "Volume (m³)"], grid);
    }
}
