using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Light strings (the Christmas model's gap 3): copies of a part hung along a line in space, Modify → Light string. One command
/// (<c>studio.lightString</c>, one undo step) places the first copy at the line's start and keeps the rest as an array strung along
/// it (<see cref="Arrays.StringKind"/>): its rule (points, an element followed, or a spiral; spacing or count; sag between supports;
/// start and end) is kept on the array, so changing it (<c>studio.updateLightString</c>, or the path followed being edited) places
/// the copies again, those that stay keeping their ids and GlobalIds, as Modify → Array does. Several parts alternate along one
/// string, one array each (<c>cycle</c>, <c>phase</c>), changed together: a strand. Every copy is a placed part moved by its place
/// and its z, never turned or stepped, so all are instances of the part's one shared body. A cable (<c>cable</c>: its radius, off
/// by default) is a thin closed body swept along the string's line (<see cref="CableOperation"/>), made again with it.
/// </summary>
public static class LightStrings
{
    /// <summary>The Studio solid of a string's cable: a small circle swept along <c>points</c>, <c>radius</c> its radius.</summary>
    public const string CableOperation = "cable";
    /// <summary>On a string's arrays: the strand they are of (the first array's id), and on its first the cable's id.</summary>
    public const string StrandKey = "strand";
    public const string CableKey = "cableId";
    /// <summary>On a cable: the string array it runs along.</summary>
    public const string ArrayKey = "lightString";

    static readonly string[] OwnKeys = ["cable", "cableMaterial", "edges"];

    public static void Register(IModuleRegistry r)
    {
        r.Command("lightString", "Light string", Make);
        r.Command("updateLightString", "Change light string", Update);
        r.Service<IArrayLines3D>(new Lines3D());
        r.Service<IDrivenElements>(new CableFollows());
    }

    /// <summary>
    /// {id? (a placed part: the first copy) | typeId | typeIds (alternating), storeyId?, points? [[x, y, z]…] | edges? [[[x, y, z],
    /// [x, y, z]]…] | along? (an element) | spiral?, z?, spacing? | count?, start?, end?, closed?, sag?, sagEvery?, sagShape?,
    /// cable? (radius, m), cableMaterial?, name?} → {strand, arrays, ids (every copy), cable?, count}.
    /// </summary>
    static JsonNode? Make(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var first = (string?)a["id"] is { Length: > 0 } fid ? m.Get(fid) ?? throw new CommandException("The part to string is not in the model.") : null;
        if (first != null && !Parts.IsInstance(first)) throw new CommandException($"„{first.Name}” is not a placed part: a light string strings copies of a part.");
        var types = a["typeIds"] is JsonArray tl ? tl.Select(x => (string?)x).OfType<string>().ToList()
            : (string?)a["typeId"] is { Length: > 0 } t ? [t]
            : first != null && Parts.TypeOf(m, first) is { } ft ? [ft.Id] : [];
        if (types.Count == 0) throw new CommandException("Which part to string: select a placed part, or give its part (typeId).");
        foreach (var typeId in types) Parts.Require(m, typeId);
        var storey = (string?)a["storeyId"] is { Length: > 0 } sid ? Spatial.Require(m, sid, IfcClass.BuildingStorey)
            : (first != null ? Spatial.StoreyOf(m, first.Id) : null) ?? Spatial.Storeys(m).FirstOrDefault() ?? throw new CommandException("The project has no storey.");
        var rule = RuleOf(a);
        var (places, line) = Arrays.StringPlacesOf(m, ctx.Services, rule);
        if (places.Count < types.Count) throw new CommandException($"The string has {places.Count} places for {types.Count} parts: make it longer or closer.");
        var elevation = storey.Num("elevation");
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : NextName(m);
        var arrays = new JsonArray();
        var ids = new JsonArray();
        string? strand = null;
        for (var k = 0; k < types.Count; k++)
        {
            string original;
            var args = (JsonObject)rule.DeepClone();
            args["kind"] = Arrays.StringKind;
            if (types.Count > 1) { args["cycle"] = types.Count; args["phase"] = k; }
            if (k == 0 && first != null && types[0] == Parts.TypeOf(m, first)?.Id)
            {
                // The selected copy goes onto the string's start: its own point is its base.
                original = first.Id;
                var at = Args.PointOf(first.Attrs["at"]);
                var fe = Spatial.StoreyOf(m, first.Id)?.Num("elevation") ?? 0;
                args["base"] = new JsonArray(at.X, at.Y, fe + first.Num("z"));
            }
            else
            {
                var p = places[k];
                original = (string)((JsonObject)Parts.Place(ctx, new JsonObject { ["typeId"] = types[k], ["storeyId"] = storey.Id, ["at"] = new JsonArray(p.X, p.Y), ["z"] = Math.Round(p.Z - elevation, 9) }, Parts.Require(m, types[k]))!)["id"]!;
            }
            args["id"] = original;
            var made = Arrays.Make(ctx, args);
            var arrayId = (string)made["array"]!;
            strand ??= arrayId;
            var array = ctx.Model.Get(arrayId)!;
            var attrs = array.CloneAttrs();
            attrs[StrandKey] = strand;
            ctx.Replace(array.With(name: types.Count > 1 ? $"{name} ({k + 1})" : name, attrs: attrs));
            arrays.Add((JsonNode)arrayId);
            ids.Add((JsonNode)original);
            foreach (var c in (JsonArray)made["ids"]!) ids.Add((JsonNode)(string)c!);
        }
        var result = new JsonObject { ["strand"] = strand, ["arrays"] = arrays, ["ids"] = ids, ["count"] = ids.Count };
        if (Json.Number(a["cable"]) is { } radius && radius > 0)
            result["cable"] = SetCable(ctx, ctx.Model.Get(strand!)!, radius, (string?)a["cableMaterial"], storey.Id);
        return result;
    }

    /// <summary>{id (a string's array, one of its copies or its cable), the rule's keys to change, cable? (radius; null: none), cableMaterial?}.</summary>
    static JsonNode? Update(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var id = (string?)a["id"] ?? throw new CommandException("Which light string?");
        var e = m.Get(id) ?? throw new CommandException("The light string is not in the model.");
        var lead = e.Str("operation") == CableOperation && m.Get(e.Str(ArrayKey) ?? "") is { } ca ? ca
            : Arrays.Is(e) ? e : Arrays.Of(m, id)?.Array ?? throw new CommandException($"„{e.Name}” is not in a light string.");
        var strand = lead.Str(StrandKey) ?? lead.Id;
        var members = Arrays.All(m).Where(x => (x.Str(StrandKey) ?? x.Id) == strand).OrderBy(x => x.Num("phase")).ToList();
        if (members.Any(x => x.Str("kind") != Arrays.StringKind)) throw new CommandException("Only a light string is changed so: change an array in its Array section.");
        var head = members.FirstOrDefault(x => x.Id == strand) ?? members[0];
        var changes = new JsonObject();
        foreach (var key in Arrays.StringKeys) if (a.ContainsKey(key)) changes[key] = a[key]?.DeepClone();
        if (a["edges"] is JsonArray edges) changes["points"] = Points(StudioModule.Chain([.. edges.OfType<JsonArray>().Select(Line)]));
        if (changes.Count > 0)
        {
            // Every place of the strand there before each part takes its share: refused as a whole when one would have none.
            var rule = head.CloneAttrs();
            foreach (var (k, v) in changes) { if (v == null) rule.Remove(k); else rule[k] = v.DeepClone(); }
            var (places, _) = Arrays.StringPlacesOf(m, ctx.Services, rule);
            if (places.Count < members.Count) throw new CommandException($"The string would have {places.Count} places for {members.Count} parts.");
            foreach (var array in members) Arrays.Update(ctx, ctx.Model.Get(array.Id)!, changes);
        }
        var nowHead = ctx.Model.Get(head.Id)!;
        if (a.ContainsKey("cable"))
        {
            if (Json.Number(a["cable"]) is { } radius && radius > 0)
                SetCable(ctx, nowHead, radius, (string?)a["cableMaterial"], Spatial.StoreyOf(m, Arrays.Items(nowHead).FirstOrDefault()?.Ids.FirstOrDefault() ?? "")?.Id);
            else RemoveCable(ctx, nowHead);
        }
        else if (nowHead.Str(CableKey) is { } cid && ctx.Model.Get(cid) is { } cable) Follow(ctx, ctx.Model.Get(head.Id)!, cable);
        return new JsonObject { ["strand"] = strand, ["arrays"] = new JsonArray([.. members.Select(x => (JsonNode)x.Id)]) };
    }

    static JsonObject RuleOf(JsonObject a)
    {
        var o = new JsonObject();
        foreach (var key in Arrays.StringKeys) if (a[key] is { } v) o[key] = v.DeepClone();
        if (a["edges"] is JsonArray edges) o["points"] = Points(StudioModule.Chain([.. edges.OfType<JsonArray>().Select(Line)]));
        return o;
    }

    static List<Vec3> Line(JsonArray e) => [.. e.Select(p => Args.TryPoint3(p) ?? throw new CommandException("An edge's ends are [[x, y, z], [x, y, z]]."))];

    static JsonArray Points(IEnumerable<Vec3> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 9), Math.Round(p.Y, 9), Math.Round(p.Z, 9)))]);

    static string NextName(IModelView m)
    {
        var n = 1;
        while (Arrays.All(m).Any(x => x.Name.StartsWith($"Light string {n}", StringComparison.Ordinal))) n++;
        return $"Light string {n}";
    }

    // ------------------------------------------------------------ the cable

    static string SetCable(ICommandContext ctx, Entity head, double radius, string? material, string? storeyId)
    {
        var line = Arrays.StringLineOf(ctx.Model, ctx.Services, head) ?? throw new CommandException("The string has no line for a cable.");
        if (head.Str(CableKey) is { } cid && ctx.Model.Get(cid) is { } was)
        {
            var attrs = was.CloneAttrs();
            attrs["radius"] = radius;
            attrs["points"] = Points(line);
            if (material != null) attrs["material"] = material;
            ctx.Replace(was.With(attrs: attrs));
            return was.Id;
        }
        var cattrs = new JsonObject { ["operation"] = CableOperation, ["points"] = Points(line), ["radius"] = radius, [ArrayKey] = head.Id };
        if (material is { Length: > 0 }) cattrs["material"] = material;
        var cable = new Entity(ctx.NewId(), IfcClass.BuildingElementProxy, $"{head.Name} cable", cattrs);
        ctx.Add(cable);
        var storey = storeyId ?? Spatial.Storeys(ctx.Model).First().Id;
        Spatial.Contain(ctx, storey, cable.Id);
        var ha = ctx.Model.Get(head.Id)!.CloneAttrs();
        ha[CableKey] = cable.Id;
        ctx.Replace(ctx.Model.Get(head.Id)!.With(attrs: ha));
        return cable.Id;
    }

    static void RemoveCable(ICommandContext ctx, Entity head)
    {
        if (head.Str(CableKey) is not { } cid) return;
        if (ctx.Model.Get(cid) != null) ctx.Remove(cid);
        var attrs = head.CloneAttrs();
        attrs.Remove(CableKey);
        ctx.Replace(head.With(attrs: attrs));
    }

    /// <summary>A cable put on its string's line as the rule makes it now (nothing replaced when it is there already).</summary>
    static void Follow(ICommandContext ctx, Entity head, Entity cable)
    {
        if (Arrays.StringLineOf(ctx.Model, ctx.Services, head) is not { Count: >= 2 } line) return;
        var pts = Points(line);
        if (JsonNode.DeepEquals(pts, cable.Attrs["points"])) return;
        var attrs = cable.CloneAttrs();
        attrs["points"] = pts;
        ctx.Replace(cable.With(attrs: attrs));
    }

    /// <summary>A cable's body: a circle of its radius (by the chord rule) swept along its points, closed at both ends.</summary>
    internal static (Solid? Solid, string? Problem) CableBody(Entity e)
    {
        var pts = Args.StoredPoints3(e.Attrs["points"]);
        var r = e.Num("radius");
        if (pts.Count < 2) return (null, "A cable needs a line of two points.");
        if (!(r > 0)) return (null, "A cable needs a radius.");
        try { return (Braids.SweepTube(pts, Chords.Ring(default, r), tag: "studio"), null); }
        catch (InvalidOperationException ex) { return (null, ex.Message); }
    }

    /// <summary>After every command: a string's cable on its line (the path followed edited, the string changed in its Array section).</summary>
    sealed class CableFollows : IDrivenElements
    {
        public bool Drives(IModelView m, Entity e) => false;

        public void Before(ICommandContext ctx, DrivenEdit edit, DrivenOutcome outcome) { }

        public void After(ICommandContext ctx, IEdit edit, string command)
        {
            foreach (var head in Arrays.All(ctx.Model).ToList())
            {
                if (head.Str(CableKey) is not { } cid) continue;
                if (ctx.Model.Get(cid) is not { } cable)
                {
                    var attrs = head.CloneAttrs();
                    attrs.Remove(CableKey);
                    ctx.Replace(head.With(attrs: attrs));
                    continue;
                }
                Follow(ctx, head, cable);
            }
        }
    }

    sealed class Lines3D : IArrayLines3D
    {
        public IReadOnlyList<Vec3>? LineOf(IModelView m, Entity e) => StudioModule.IsPath3D(e) ? StudioModule.Path3DLine(e) : null;
    }
}
