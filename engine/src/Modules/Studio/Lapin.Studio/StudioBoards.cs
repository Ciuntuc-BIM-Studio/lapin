using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Studio's parts as boards (docs/plan-woodworking.md, decision 1573, stage S1): a <c>grain</c> and a <c>partType</c> on a body of a
/// part's definition, on a placed part or on a solid (the element's own wins, then its body's, then "along the longest side"); the
/// board facts the part list and STEP by property read (<see cref="IBoardFacts"/>); the grain laid on the bodies for the 3D view's
/// textures; the part list (<see cref="PartListSchedule"/>); and the set <c>Lapin_Woodworking</c> in IFC. Nothing derived is stored.
/// </summary>
public sealed class StudioBoards : IBoardFacts, IIfcElementSets
{
    public const string GrainKey = "grain";
    public const string PartTypeKey = "partType";
    /// <summary>A placed part's grain per board (decision 2880): <c>{"&lt;body name&gt;": grain}</c>, what Rotate grain turns on one board of a kit.</summary>
    public const string GrainsKey = "grains";
    public const string SetName = "Lapin_Woodworking";
    static readonly string[] FurnitureClasses = ["IfcFurnishingElement", "IfcFurniture", "IfcSystemFurnitureElement"];

    /// <summary>The part types the interface suggests (indicative: any word of the user's is kept).</summary>
    public static readonly string[] Suggested =
        ["Carcass side", "Top", "Bottom", "Shelf", "Back", "Front", "Door", "Drawer front", "Drawer side", "Drawer bottom", "Plinth", "Rail", "Stile", "Panel", "Solid wood", "Worktop"];

    static bool IsSolid(Entity e) => e.Str("operation") != null && StudioModule.Classes.Contains(e.Class);

    /// <summary>Whether its bodies are listed as boards: a placed part, or a solid of a furniture class or with a grain or part type of its own; never a cutter or a void.</summary>
    public static bool IsBoardElement(Entity e) =>
        IsSolid(e) && !StudioModule.IsVoid(e) && !Cutters.IsWhole(e)
        && (Parts.IsInstance(e) || FurnitureClasses.Contains(e.Class) || FurnitureClasses.Contains(e.Str("exportAs") ?? "") || e.Attrs[GrainKey] != null || e.Attrs[GrainsKey] is JsonObject || e.Str(PartTypeKey) != null);

    /// <summary>The definition body a geometry part was built from (its key <c>part:&lt;name&gt;</c>), when it is a placed part's.</summary>
    static JsonObject? BodyOf(IModelView m, Entity e, GeometryPart p)
    {
        if (!Parts.IsInstance(e) || p.Key is not { } key || !key.StartsWith("part:", StringComparison.Ordinal)) return null;
        if (Parts.DefOf(Parts.TypeOf(m, e)) is not { } def) return null;
        var name = key["part:".Length..];
        return (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => (b, i)).FirstOrDefault(x => string.Equals(Parts.BodyName(x.b, x.i + 1), name, StringComparison.OrdinalIgnoreCase)).b;
    }

    /// <summary>The name of the definition body a placed part's geometry part was built from (its key <c>part:&lt;name&gt;</c>); null otherwise.</summary>
    internal static string? BodyKeyName(Entity e, GeometryPart p) =>
        Parts.IsInstance(e) && p.Key is { } key && key.StartsWith("part:", StringComparison.Ordinal) ? key["part:".Length..] : null;

    /// <summary>A placed part's own grain for one of its boards (<see cref="GrainsKey"/>), by the body's name (any case).</summary>
    static Grain? BoardOwn(Entity e, string? body) =>
        body != null && e.Attrs[GrainsKey] is JsonObject per && per.FirstOrDefault(kv => string.Equals(kv.Key, body, StringComparison.OrdinalIgnoreCase)) is { Value: { } v } ? Grain.Read(v) : null;

    /// <summary>Its grain and part type: the board's own on the placed part, the element's own, then its body's; and whether a grain was set on any.</summary>
    static (Grain Grain, bool Set, string? PartType) Own(IModelView m, Entity e, GeometryPart p)
    {
        var body = BodyOf(m, e, p);
        var grain = BoardOwn(e, BodyKeyName(e, p)) ?? Grain.Read(e.Attrs[GrainKey]) ?? PanelGrain(m, e, body, BodyKeyName(e, p)) ?? Grain.Read(body?[GrainKey]);
        var type = e.Str(PartTypeKey) is { Length: > 0 } t ? t : (string?)body?[PartTypeKey] is { Length: > 0 } bt ? bt : null;
        return (grain ?? Grain.Default, grain != null, type);
    }

    /// <summary>A panel's grain from the edge that leads it (decision 3188): that edge's direction in the part's frame, found again on its outline, naming the edge.</summary>
    static Grain? PanelGrain(IModelView m, Entity e, JsonObject? body, string? name)
    {
        if (body == null || name == null || !PartPanels.Is(body) || body[PartPanels.GrainEdgeKey] == null || Parts.DefOf(Parts.TypeOf(m, e)) is not { } def) return null;
        return PartPanels.GrainDir(def, body, Parts.ValuesIn(m, def, e), name) is { } d ? new Grain(Grain.Drawn, d, ((string?)body[PartPanels.GrainEdgeKey])?.ToLowerInvariant()) : null;
    }

    /// <summary>A placed part's own X in the world (turned with it); a solid's is the world's.</summary>
    static Vec3 XOf(IModelView m, Entity e) => Parts.IsInstance(e) ? Parts.Placing(e, m).Dir(new Vec3(1, 0, 0)) : new Vec3(1, 0, 0);

    public BoardFacts? Of(IModelView m, Entity e, GeometryPart part)
    {
        if (!IsBoardElement(e) || part.Key?.StartsWith(Cutters.KeyPrefix, StringComparison.Ordinal) == true) return null;
        var (grain, set, type) = Own(m, e, part);
        return new BoardFacts(grain, type, XOf(m, e), Vec3.UnitZ, set);
    }

    /// <summary>
    /// The grain laid on the bodies whose grain is set (the world's for the parts, the part's own for a shared body, whose key then
    /// carries the element's own grain so only placed parts of the same grain share it); the geometry as it was when none is set.
    /// </summary>
    internal static ElementGeometry WithGrain(Entity e, IModelView m, ElementGeometry g)
    {
        if (g.Parts.Count == 0 || !IsBoardElement(e)) return g;
        var any = false;
        GeometryPart Laid(GeometryPart p, Vec3 x)
        {
            if (p.Key?.StartsWith(Cutters.KeyPrefix, StringComparison.Ordinal) == true) return p;
            var (grain, set, _) = Own(m, e, p);
            if (!set) return p;
            any = true;
            return p with { Grain = Boards.Measure(p.Solid, x, Vec3.UnitZ, grain).Along };
        }
        var x = XOf(m, e);
        var parts = g.Parts.Select(p => Laid(p, x)).ToList();
        if (!any) return g;
        var instance = g.Instance;
        if (instance?.Local is { } local)
        {
            // Only placed parts of the same grain (and the same grain per board) share the mesh.
            var own = Grain.Read(e.Attrs[GrainKey]);
            var per = e.Attrs[GrainsKey] is JsonObject { Count: > 0 } byBoard ? byBoard.ToJsonString() : null;
            var suffix = (own != null ? $"|grain:{own.ToJson().ToJsonString()}" : "") + (per != null ? $"|grains:{per}" : "");
            instance = new SharedInstance(instance.Body + suffix, instance.Xf)
            {
                Local = [.. local.Select(p => Laid(p, new Vec3(1, 0, 0)))],
            };
        }
        return g with { Parts = parts, Instance = instance };
    }

    // ------------------------------------------------------------ IFC

    public IEnumerable<IfcStandardSet> Sets(IModelView model, Entity element)
    {
        if (!IsBoardElement(element)) yield break;
        var props = new List<IfcStandardProperty>();
        if (Grain.Read(element.Attrs[GrainKey]) is { } g) props.Add(new IfcStandardProperty("Grain", "IFCLABEL", g.Label, "The grain of its boards"));
        if (element.Str(PartTypeKey) is { Length: > 0 } t) props.Add(new IfcStandardProperty("PartType", "IFCLABEL", t, null));
        if (Parts.IsInstance(element) && Parts.DefOf(Parts.TypeOf(model, element)) is { } def)
            foreach (var (b, i) in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => (b, i)))
            {
                var name = Parts.BodyName(b, i + 1);
                if ((BoardOwn(element, name) ?? (element.Attrs[GrainKey] == null ? Grain.Read(b[GrainKey]) : null)) is { } bg) props.Add(new IfcStandardProperty($"{name} grain", "IFCLABEL", bg.Label, null));
                if ((string?)b[PartTypeKey] is { Length: > 0 } bt && element.Str(PartTypeKey) == null) props.Add(new IfcStandardProperty($"{name} part type", "IFCLABEL", bt, null));
            }
        if (props.Count > 0) yield return new IfcStandardSet(SetName, props);
    }

    // ------------------------------------------------------------ commands

    internal static void Register(IModuleRegistry r)
    {
        var boards = new StudioBoards();
        r.Service<IBoardFacts>(boards);
        r.Service<IIfcElementSets>(boards);
        r.Service<IScheduleSource>(new PartListSchedule());

        // {ids, grain?: longest | vertical | horizontal | [x, y, z] | null, partType?: text | null}: Studio solids and placed parts
        // given a grain and a part type of their own (null or empty: their part's again). One undo step.
        r.Command("setBoard", "Grain and part type", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select a Studio solid or a placed part.");
            Grain? grain = a.ContainsKey("grain") && a["grain"] != null ? Grain.Check(a["grain"]) : null;
            var partType = ((string?)a["partType"])?.Trim();
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { } x && IsSolid(x) ? x : throw new CommandException("A grain and a part type go on a Studio solid or a placed part.");
                var attrs = e.CloneAttrs();
                // A grain for the whole part replaces what was turned on its boards one by one (Rotate grain).
                if (a.ContainsKey("grain")) { if (grain != null) attrs[GrainKey] = grain.ToJson(); else attrs.Remove(GrainKey); attrs.Remove(GrainsKey); }
                if (a.ContainsKey("partType")) { if (partType is { Length: > 0 }) attrs[PartTypeKey] = partType; else attrs.Remove(PartTypeKey); }
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });

        // {ids, point?: [x, y, z], normal?: [x, y, z]}: Rotate grain (decision 2880). Each board's grain turned a quarter on its face:
        // vertical ↔ horizontal, along the longest side → across it, a drawn direction → square to it on the face. With a point (one
        // element, a click in 3D or in plan), only the board there; else every board of each element. A placed part with several
        // boards keeps each board's turn as its own (grains), a solid or a one-board part its grain. One undo step.
        r.Command("rotateGrain", "Rotate grain", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Pick a board: a Studio solid or a placed part.");
            var point = Args.TryPoint3(a["point"], needZ: false);
            var normal = Args.TryPoint3(a["normal"]);
            var turned = new JsonArray();
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { } x && IsSolid(x) && !StudioModule.IsVoid(x) && !Cutters.IsWhole(x) ? x : throw new CommandException("Rotate grain works on a Studio solid or a placed part.");
                foreach (var (board, label) in Rotate(ctx, e, ids.Count == 1 ? point : null, normal)) turned.Add((JsonNode)new JsonObject { ["id"] = id, ["board"] = board, ["grain"] = label });
            }
            return new JsonObject { ["turned"] = turned };
        });

        // {id, point, normal} → {label, normal, outline, arrow} or null: what Rotate grain shows under the cursor in 3D (decision 2880):
        // the board's face lit, its grain now as an arrow on it, and in words what a click makes of it.
        r.Query("studio.grainAt", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { } e || !IsBoardElement(e) || Args.TryPoint3(a["point"]) is not { } p || Args.TryPoint3(a["normal"]) is not { } n || n.Length < 1e-9) return null;
            var boards = q.Geometry(e.Id)?.Parts.Where(x => x.Solid.Faces.Length > 0 && x.Key?.StartsWith(Cutters.KeyPrefix, StringComparison.Ordinal) != true).ToList() ?? [];
            if (boards.Count == 0) return null;
            var part = boards.Count > 1 ? Nearest(boards, p, n) : boards[0];
            if (BrepPick.Face([part.Solid], p, n) is not { } face) return null;
            var x = XOf(q.Model, e);
            var (grain, _, _) = Own(q.Model, e, part);
            var size = Boards.Measure(part.Solid, x, Vec3.UnitZ, grain);
            var next = Turned(grain, part.Solid, x);
            static JsonArray P(Vec3 v) => new(Math.Round(v.X, 6), Math.Round(v.Y, 6), Math.Round(v.Z, 6));
            // The arrow: through the face's middle along the grain, a third of the board long, its head at the far end.
            var mid = face.Outer.Aggregate(Vec3.Zero, (acc, v) => acc + v) * (1.0 / face.Outer.Count);
            var along = size.Along - face.Normal * Vec3.Dot(size.Along, face.Normal);
            var arrow = new JsonArray();
            if (along.Length > 1e-6)
            {
                along = along.Normalized();
                var side = Vec3.Cross(face.Normal, along).Normalized();
                var half = Math.Max(0.03, size.Length / 6);
                var (tail, tip) = (mid - along * half, mid + along * half);
                var head = Math.Min(half * 0.4, 0.06);
                arrow.Add((JsonNode)new JsonArray(P(tail), P(tip)));
                arrow.Add((JsonNode)new JsonArray(P(tip), P(tip - along * head + side * head * 0.6)));
                arrow.Add((JsonNode)new JsonArray(P(tip), P(tip - along * head - side * head * 0.6)));
            }
            var name = BodyKeyName(e, part) ?? (boards.Count == 1 ? e.Name : part.Name);
            return new JsonObject
            {
                ["label"] = $"{name}: {grain.Label} → {next.Label}", ["board"] = name, ["grain"] = grain.Label, ["next"] = next.Label,
                ["normal"] = P(face.Normal), ["outline"] = new JsonArray([.. face.Outer.Select(v => (JsonNode)P(v))]), ["arrow"] = arrow,
            };
        });

        // {id} → [{board, part, partType, material, length, width, thickness (m), grain, grainLabel, grainSet, along}]: its boards as measured.
        r.Query("studio.boards", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("There is no such element.");
            return new JsonArray([.. BoardList.Of(q, [e]).Select(b => (JsonNode)new JsonObject
            {
                ["board"] = b.Board, ["partType"] = b.PartType, ["material"] = b.Material,
                ["length"] = Math.Round(b.Size.Length, 6), ["width"] = Math.Round(b.Size.Width, 6), ["thickness"] = Math.Round(b.Size.Thickness, 6),
                ["grain"] = b.Grain.ToJson(), ["grainLabel"] = b.Grain.Label, ["grainSet"] = b.GrainSet,
                ["along"] = new JsonArray(Math.Round(b.Size.Along.X, 6), Math.Round(b.Size.Along.Y, 6), Math.Round(b.Size.Along.Z, 6)),
            })]);
        });
        // The part types the interface suggests, as a catalogue (session info's catalogs["studio.partTypes"]): the one list.
        r.Catalog("partTypes", new JsonArray([.. Suggested.Select(s => (JsonNode)s)]));
    }

    /// <summary>
    /// One element's boards turned a quarter (<c>rotateGrain</c>): the board under <paramref name="point"/> (facing
    /// <paramref name="normal"/> when given), else all of them; written as the placed part's grain per board, or the element's grain.
    /// </summary>
    static List<(string Board, string Grain)> Rotate(ICommandContext ctx, Entity e, Vec3? point, Vec3? normal)
    {
        var m = ctx.Model;
        var geo = ctx.Query.Geometry(e.Id) ?? throw new CommandException("It has no body to turn the grain of.");
        var boards = geo.Parts.Where(p => p.Solid.Faces.Length > 0 && p.Key?.StartsWith(Cutters.KeyPrefix, StringComparison.Ordinal) != true).ToList();
        if (boards.Count == 0) throw new CommandException("It has no board to turn the grain of.");
        var perBoard = Parts.IsInstance(e) && boards.Count(p => BodyKeyName(e, p) != null) > 1;
        if (!perBoard) boards = [boards[0]];
        else if (point is { } at) boards = [Nearest(boards, at, normal)];
        var x = XOf(m, e);
        var attrs = e.CloneAttrs();
        var per = perBoard ? (attrs[GrainsKey] as JsonObject)?.DeepClone() as JsonObject ?? [] : null;
        var done = new List<(string, string)>();
        foreach (var p in boards)
        {
            var (grain, _, _) = Own(m, e, p);
            var next = Turned(grain, p.Solid, x);
            if (per != null && BodyKeyName(e, p) is { } name)
            {
                foreach (var k in per.Select(kv => kv.Key).Where(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase)).ToList()) per.Remove(k);
                per[name] = next.ToJson();
                done.Add((name, next.Label));
            }
            else { attrs[GrainKey] = next.ToJson(); done.Add((p.Name, next.Label)); }
        }
        if (per != null) attrs[GrainsKey] = per;
        ctx.Replace(e.With(attrs: attrs));
        return done;
    }

    /// <summary>
    /// A grain turned a quarter on a board's face: vertical ↔ horizontal; along the longest side → whichever of vertical and
    /// horizontal runs across it now; a drawn direction → the direction square to it on the face, in the part's axes.
    /// </summary>
    internal static Grain Turned(Grain grain, Solid board, Vec3 partX)
    {
        switch (grain.Mode)
        {
            case Grain.Vertical: return new Grain(Grain.Horizontal);
            case Grain.Horizontal: return new Grain(Grain.Vertical);
            case Grain.Drawn:
                var across = Boards.Measure(board, partX, Vec3.UnitZ, grain).Across;
                var px = partX.Normalized();
                var py = Vec3.Cross(Vec3.UnitZ, px).Normalized();
                return new Grain(Grain.Drawn, new Vec3(Math.Round(Vec3.Dot(across, px), 6), Math.Round(Vec3.Dot(across, py), 6), Math.Round(Vec3.Dot(across, Vec3.UnitZ), 6)));
            default:
                var now = Boards.Measure(board, partX, Vec3.UnitZ, grain).Along;
                var up = Boards.Measure(board, partX, Vec3.UnitZ, new Grain(Grain.Vertical)).Along;
                return new Grain(Math.Abs(Vec3.Dot(now, up)) > 0.999 ? Grain.Horizontal : Grain.Vertical);
        }
    }

    /// <summary>The board a pick lands on: the one with a face there facing the way picked (as Studio's face tools find it), else the nearest box.</summary>
    static GeometryPart Nearest(List<GeometryPart> boards, Vec3 at, Vec3? normal)
    {
        double Score(GeometryPart p)
        {
            if (normal is { } n && n.Length > 1e-9)
                foreach (var f in BrepPick.Faces(p.Solid))
                    if (Vec3.Dot(f.Normal, n.Normalized()) >= 0.996 && Math.Abs(Vec3.Dot(at - f.Outer[0], f.Normal)) <= 0.002 && BrepPick.Inside(f, at)) return -1;
            var vs = p.Solid.Vertices;
            if (vs.Length == 0) return double.MaxValue;
            double D(Func<Vec3, double> c) { var lo = vs.Min(c); var hi = vs.Max(c); var v = c(at); return v < lo ? lo - v : v > hi ? v - hi : 0; }
            // A point in plan (no height) is measured in plan only.
            var dz = normal == null && Math.Abs(at.Z) < 1e-12 ? 0 : D(v => v.Z);
            return Math.Sqrt(Math.Pow(D(v => v.X), 2) + Math.Pow(D(v => v.Y), 2) + dz * dz);
        }
        return boards.Select(p => (p, s: Score(p))).OrderBy(t => t.s).ThenBy(t => t.p.Solid.Vertices.Length).First().p;
    }

    /// <summary>A body's grain and part type as given to <c>addPartBody</c> or <c>updatePartBody</c> (null or empty clears), checked.</summary>
    internal static void BodyFields(JsonObject body, JsonObject a)
    {
        if (a.ContainsKey(GrainKey)) { if (a[GrainKey] != null) body[GrainKey] = Grain.Check(a[GrainKey]).ToJson(); else body.Remove(GrainKey); }
        if (a.ContainsKey(PartTypeKey)) { if (((string?)a[PartTypeKey])?.Trim() is { Length: > 0 } t) body[PartTypeKey] = t; else body.Remove(PartTypeKey); }
    }
}

/// <summary>
/// The part list (docs/plan-woodworking.md §3.3, decision 1573): every board of the placed parts and of the solids that are boards
/// (<see cref="StudioBoards.IsBoardElement"/>), as built (cut by cutters, steps done), grouped as the casework cut list groups: equal
/// in assembly, part, board, part type, material, sizes and grain, one row with its count. Sizes in whole millimetres, the length
/// along the grain. Derived on every ask.
/// </summary>
public sealed class PartListSchedule : IScheduleSource
{
    public string Kind => "partList";
    public string Label => "Part list";

    public static readonly string[] Columns = ["Assembly", "Part", "Board", "Part type", "Material", "Length (mm)", "Width (mm)", "Thickness (mm)", "Grain", "Count"];

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var boards = BoardList.Of(q, m.Entities.Where(StudioBoards.IsBoardElement));
        string PartName(Entity e) => Parts.IsInstance(e) && Parts.TypeOf(m, e) is { } t ? t.Name : e.Name;
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        foreach (var g in boards
            .GroupBy(b => (Assembly: b.Assembly ?? "", Part: PartName(b.Element), b.Board, PartType: b.PartType ?? "", b.Material, L: Boards.Mm(b.Size.Length), W: Boards.Mm(b.Size.Width), T: Boards.Mm(b.Size.Thickness), Grain: b.Grain.Label))
            .OrderBy(g => g.Key.Assembly, NaturalOrder.IgnoreCase).ThenBy(g => g.Key.Part, NaturalOrder.IgnoreCase).ThenBy(g => g.Min(b => b.Index)).ThenBy(g => g.Key.Board, NaturalOrder.IgnoreCase))
        {
            var k = g.Key;
            rows.Add([k.Assembly, k.Part, k.Board, k.PartType, k.Material, k.L, k.W, k.T, k.Grain, g.Count().ToString(CultureInfo.InvariantCulture)]);
            keys.Add(g.First().Element.Id);
        }
        return new ScheduleGrid(Label, Columns, rows, keys);
    }
}
