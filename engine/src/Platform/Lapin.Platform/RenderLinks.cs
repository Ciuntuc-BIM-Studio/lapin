using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A render link as the project keeps it (docs/plan-render-bridge.md R2, decision 1009): the renderer it is for
/// (<c>twinmotion</c>, <c>d5</c>, <c>godot</c>, <c>other</c>), the format it writes (GLB, glTF, or one an extension registered: FBX for D5),
/// the file (an absolute path, fixed for the link's life), what goes into it (a 3D view or the whole model, a phase, the origin,
/// the lights, the saved views' cameras, the sun, storeys or flat), whether it is rewritten at each save (<see cref="Live"/>),
/// and the material names the user had taken into the file on request (<see cref="MaterialNames"/>, "Rename in renderer too").
/// </summary>
public sealed record RenderLink(string Id, string Name, string Target, string Format, string Path, string? ViewId, string? Phase, string Origin,
    bool Lights, bool Cameras, bool Sun, string? SunDate, double? SunHour, bool Flat, bool Live, IReadOnlyDictionary<string, string> MaterialNames)
{
    /// <summary>
    /// How the plantings go (docs/plan-render-bridge.md R5): <c>realistic</c> (the default), the realistic view's plants the
    /// interface grew; <c>simple</c>, their simple bodies, to replace with the renderer's own plants.
    /// </summary>
    public string Plants { get; init; } = "realistic";
}

/// <summary>
/// What writes a render link's file (Lapin.Mesh's <c>RenderLinkWriter</c>, made by the desktop's dispatcher; none in the
/// browser, which has no files). It never throws for the disk: a write that fails (a locked file, no permission) is told in
/// the link's state. What it remembers of each write (the material and node names written, each element's parent, the
/// file's hash) is this copy's, kept with the project's history (<see cref="ICopyState"/>), never in the model or in undo.
/// </summary>
public interface IRenderLinkWriter
{
    /// <summary>Why <paramref name="format"/> cannot be written for <paramref name="target"/> here (an FBX without its extension); null when it can.</summary>
    string? FormatProblem(string target, string format);

    /// <summary>The file extension <paramref name="format"/> writes (glb, gltf, a registered format's first).</summary>
    string ExtensionOf(string format);

    /// <summary>The link's file written now, on the session's thread; with <paramref name="force"/>, even when nothing changed. Its state.</summary>
    JsonObject Write(RenderLink link, bool force);

    /// <summary>What became of the link's last write (<see cref="RenderLinks.StateJson"/>'s shape).</summary>
    JsonObject State(RenderLink link);

    /// <summary>The material names the file has (Lapin material id → name), as first written.</summary>
    IReadOnlyDictionary<string, string> WrittenMaterials(string linkId);

    /// <summary>
    /// The realistic look the interface gives (the protocol's <c>mesh.realistic</c>, docs/plan-render-bridge.md R5): the plants it
    /// grew and the textures it draws, held for the writes; answers what is held and its epoch.
    /// </summary>
    JsonObject Realistic(JsonObject payload);

    /// <summary>A write of the link waiting or running, stopped (the link removed, or a newer write asked for).</summary>
    void Cancel(string linkId);

    /// <summary>The project saved: every live link's file written again in the background, unless nothing it carries changed.</summary>
    void Saved();

    /// <summary>What remembers the writes, put where the project's file keeps it (before a save).</summary>
    void Flush();

    /// <summary>Another project open: the writes waiting stopped, what was remembered of the last one let go.</summary>
    void Reset();

    /// <summary>
    /// How work that reads the session runs off the call that asks for it: the host runs it between its calls (the session is
    /// single-threaded); null runs it at once. The disk write then goes on another thread.
    /// </summary>
    Action<Action>? Between { get; set; }

    /// <summary>Where each change of a link's state goes (the host tells the interface, the event <c>render.linkState</c>).</summary>
    Action<JsonObject>? Told { get; set; }
}

/// <summary>
/// Send to renderer (docs/plan-render-bridge.md R2, decision 1009): a file Twinmotion or D5 Render reloads from the same path,
/// written once when the link is made and again after each save while the link is live, keeping what makes the renderer keep
/// its own materials on reload: the node names (the GlobalId with the name it was first written with), the material names
/// (frozen at their first write; renamed in the file only on request), and the hierarchy (the root, a group per storey, the
/// elements; or flat). The links are resources of the project (<see cref="Class"/>, never in an IFC export); their commands
/// are the host's (<see cref="Register"/>).
/// </summary>
public static class RenderLinks
{
    public const string Class = "LapinRenderLink";
    public static readonly string[] Targets = ["twinmotion", "d5", "godot", "other"];
    public static readonly string[] Origins = ["base", "internal", "survey"];

    /// <summary>Where a link's written state is kept in this copy's state (<see cref="ICopyState"/>).</summary>
    public static string CopyKey(string linkId) => "renderLink:" + linkId;

    public const string BrowserRefused = "Send to renderer needs the desktop app: the browser has no file it could keep up to date. Export the model with File → Export 3D… instead.";

    public static string TargetName(string target) => target switch { "twinmotion" => "Twinmotion", "d5" => "D5 Render", "godot" => "Godot", _ => "Renderer" };

    /// <summary>
    /// Where a link to Godot keeps Lapin's viewer project (Lapin.Mesh's GodotViewer): a folder beside the GLB named after it,
    /// <c>house.render.glb</c> → <c>house.render-godot/</c>. Opening its <c>project.godot</c> in Godot shows the file.
    /// </summary>
    public static string GodotFolder(string glbPath) =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(glbPath) ?? "", System.IO.Path.GetFileNameWithoutExtension(glbPath) + "-godot");

    /// <summary>The format a target writes unless asked otherwise: FBX for D5 (an extension's), GLB for the others.</summary>
    public static string DefaultFormat(string target) => target == "d5" ? "fbx" : "glb";

    public static IEnumerable<Entity> All(IModelView m) => m.OfClass(Class).OrderBy(e => e.Name, StringComparer.Ordinal).ThenBy(e => e.Id, StringComparer.Ordinal);

    public static RenderLink? Get(IModelView m, string? id) => id != null && m.Get(id) is { Class: Class } e ? Read(e) : null;

    static RenderLink Require(IModelView m, JsonObject a) => Get(m, (string?)a["id"]) ?? throw new CommandException("There is no such render link.");

    public static RenderLink Read(Entity e)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (e.Attrs["materialNames"] is JsonObject mn)
            foreach (var (k, v) in mn) if (v is JsonValue jv && jv.TryGetValue<string>(out var s)) names[k] = s;
        var target = e.Str("target") ?? "other";
        return new(e.Id, e.Name, target, e.Str("format") ?? DefaultFormat(target), e.Str("path") ?? "", e.Str("viewId"), e.Str("phase"), e.Str("origin") ?? "base",
            e.Attrs["lights"] is null || e.Bool("lights"), e.Attrs["cameras"] is null || e.Bool("cameras"), e.Bool("sun"), e.Str("sunDate"), e.NumOrNull("sunHour"),
            e.Bool("flat"), e.Attrs["live"] is null || e.Bool("live"), names) { Plants = e.Str("plants") == "simple" ? "simple" : "realistic" };
    }

    /// <summary>A link as <c>render.links</c> and the commands answer it, with its state.</summary>
    public static JsonObject ToJson(RenderLink l, JsonObject state) => new()
    {
        ["id"] = l.Id, ["name"] = l.Name, ["target"] = l.Target, ["format"] = l.Format, ["path"] = l.Path, ["file"] = System.IO.Path.GetFileName(l.Path),
        ["viewId"] = l.ViewId, ["phase"] = l.Phase, ["origin"] = l.Origin, ["lights"] = l.Lights, ["cameras"] = l.Cameras,
        ["sun"] = l.Sun, ["sunDate"] = l.SunDate, ["sunHour"] = l.SunHour, ["flat"] = l.Flat, ["live"] = l.Live, ["plants"] = l.Plants,
        ["renamedMaterials"] = l.MaterialNames.Count,
        // A link to Godot: its viewer project, which the interface opens in Godot.
        ["viewer"] = l.Target == "godot" && l.Path.Length > 0 ? System.IO.Path.Combine(GodotFolder(l.Path), "project.godot") : null,
        ["state"] = state,
    };

    /// <summary>
    /// A link's state: <c>state</c> (none, writing, written, unchanged, failed), <c>at</c> (when it came to be), <c>writtenAt</c>
    /// (the file's last write by Lapin), <c>message</c> (why it failed), <c>notes</c> (the export's), <c>reparented</c> (the
    /// node names of the elements whose parent changed in the last write), <c>exists</c> and <c>bytes</c> (the file on disk now).
    /// </summary>
    public static JsonObject StateJson(string id, string state, string? at, string? writtenAt, string? message, IEnumerable<string> notes, IEnumerable<string> reparented, string path)
    {
        var info = path.Length > 0 && !OperatingSystem.IsBrowser() ? new FileInfo(path) : null;
        var exists = info?.Exists == true;
        return new JsonObject
        {
            ["id"] = id, ["state"] = state, ["at"] = at, ["writtenAt"] = writtenAt, ["message"] = message,
            ["notes"] = new JsonArray([.. notes.Select(n => (JsonNode)n)]),
            ["reparented"] = new JsonArray([.. reparented.Select(n => (JsonNode)n)]),
            ["path"] = path, ["exists"] = exists, ["bytes"] = exists ? info!.Length : null,
        };
    }

    /// <summary>The state kept in this copy's state, for a host that cannot write (the browser): what the last write on the desktop left.</summary>
    static JsonObject KeptState(IQueryContext q, RenderLink l)
    {
        var kept = q.CopyState?.Get(CopyKey(l.Id));
        static IEnumerable<string> Strings(JsonNode? n) => (n as JsonArray ?? []).Select(x => (string?)x).OfType<string>();
        return StateJson(l.Id, (string?)kept?["state"] ?? "none", (string?)kept?["at"], (string?)kept?["writtenAt"], (string?)kept?["message"], Strings(kept?["notes"]), Strings(kept?["reparented"]), l.Path);
    }

    /// <summary>The material names a link's file has (material id → name), as the copy state keeps them (no writer: the browser).</summary>
    public static Dictionary<string, string> KeptMaterials(ICopyState? state, string linkId)
    {
        var o = new Dictionary<string, string>(StringComparer.Ordinal);
        if (state?.Get(CopyKey(linkId))?["materials"] is JsonObject m)
            foreach (var (k, v) in m) if (v is JsonValue jv && jv.TryGetValue<string>(out var s)) o[k] = s;
        return o;
    }

    /// <summary><paramref name="name"/>, or with " (2)", " (3)" … after it when another material of the file has it already.</summary>
    public static string Unique(string name, ISet<string> taken)
    {
        if (!taken.Contains(name)) return name;
        for (var i = 2; ; i++) if (!taken.Contains($"{name} ({i})")) return $"{name} ({i})";
    }

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Render link", [], "#888888", Kind: "resource", Template: false));

        // A file a renderer reloads (Twinmotion: Reimport; D5: Reload), written now and again at each save while live: {target, path,
        // format?, viewId?, phase?, origin?, lights?, cameras?, sun?, sunDate?, sunHour?, flat?, live?, plants?}: plants "realistic" (the
        // default: the realistic view's plants, R5) or "simple" (the plantings' bodies). The path is absolute and stays
        // the link's: another path is another link. Answers {link, write}: the link with its state, and the first write's state.
        r.Command("render.link", "Send to renderer", (ctx, a) =>
        {
            var writer = ctx.Query.RenderLinks ?? throw new CommandException(BrowserRefused);
            var target = ((string?)a["target"])?.Trim().ToLowerInvariant() is { Length: > 0 } t ? t : throw new CommandException("Which renderer: twinmotion, d5, godot or other?");
            if (!Targets.Contains(target)) throw new CommandException($"„{target}” is not twinmotion, d5, godot or other.");
            var format = ((string?)a["format"])?.Trim().ToLowerInvariant() is { Length: > 0 } f ? f : DefaultFormat(target);
            if (writer.FormatProblem(target, format) is { } problem) throw new CommandException(problem);
            var path = PathOf(ctx.Model, (string?)a["path"], writer.ExtensionOf(format));
            var attrs = new JsonObject { ["target"] = target, ["format"] = format, ["path"] = path };
            Options(ctx.Model, a, attrs);
            if (attrs["live"] is null) attrs["live"] = true;
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"{TargetName(target)} · {System.IO.Path.GetFileName(path)}";
            var entity = new Entity(ctx.NewId(), Class, name, attrs);
            ctx.Add(entity);
            var link = Read(entity);
            var write = writer.Write(link, force: true);
            return new JsonObject { ["link"] = ToJson(link, (JsonObject)write.DeepClone()), ["write"] = write };
        });

        // What goes into a link's file, changed: {id, name?, viewId?, phase?, origin?, lights?, cameras?, sun?, sunDate?, sunHour?, flat?,
        // live?, plants?}; an empty viewId or phase, the whole model or no phase. Not its renderer, format or path (another link). Written at the
        // next save, or now with render.write.
        r.Command("render.update", "Change render link", (ctx, a) =>
        {
            var link = Require(ctx.Model, a);
            if (new[] { "path", "target", "format" }.Any(a.ContainsKey))
                throw new CommandException("A render link keeps its renderer, format and file: remove it and send to the renderer again to write elsewhere.");
            var e = ctx.Model.Get(link.Id)!;
            var attrs = e.CloneAttrs();
            Options(ctx.Model, a, attrs);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : e.Name;
            ctx.Replace(e.With(name: name, attrs: attrs));
            var now = Read(ctx.Model.Get(link.Id)!);
            return ToJson(now, ctx.Query.RenderLinks?.State(now) ?? KeptState(ctx.Query, now));
        });

        // The link removed (one undo step); its file stays on the disk, and the renderer keeps what it read.
        r.Command("render.unlink", "Stop sending to renderer", (ctx, a) =>
        {
            var link = Require(ctx.Model, a);
            ctx.Query.RenderLinks?.Cancel(link.Id);
            ctx.Remove(link.Id);
            return new JsonObject { ["id"] = link.Id, ["path"] = link.Path };
        });

        // "Rename in renderer too": the materials renamed in Lapin since the file first had them (all, or materialIds) take their
        // Lapin names in the file at its next write. Answers {renamed: [{id, from, to}], warning}: the renderer sees them as new
        // materials, so what was set on them there is not carried over.
        r.Command("render.renameMaterials", "Rename materials in renderer", (ctx, a) =>
        {
            var link = Require(ctx.Model, a);
            var only = (a["materialIds"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet();
            var written = new Dictionary<string, string>(ctx.Query.RenderLinks?.WrittenMaterials(link.Id) ?? KeptMaterials(ctx.Query.CopyState, link.Id), StringComparer.Ordinal);
            foreach (var (k, v) in link.MaterialNames) written[k] = v;
            var renamed = new JsonArray();
            var names = new Dictionary<string, string>(link.MaterialNames, StringComparer.Ordinal);
            foreach (var (id, name) in written.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                if (only != null && !only.Contains(id)) continue;
                if (ctx.Model.Get(id) is not { Class: IfcClass.Material } material || material.Name == name) continue;
                var taken = written.Where(x => x.Key != id).Select(x => names.GetValueOrDefault(x.Key, x.Value)).ToHashSet(StringComparer.Ordinal);
                var to = Unique(material.Name, taken);
                if (to == name) continue;
                names[id] = to;
                renamed.Add((JsonNode)new JsonObject { ["id"] = id, ["from"] = name, ["to"] = to });
            }
            if (renamed.Count == 0) return new JsonObject { ["renamed"] = renamed, ["warning"] = null };
            var e = ctx.Model.Get(link.Id)!;
            var attrs = e.CloneAttrs();
            attrs["materialNames"] = new JsonObject(names.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Value)));
            ctx.Replace(e.With(attrs: attrs));
            return new JsonObject
            {
                ["renamed"] = renamed,
                ["warning"] = $"{TargetName(link.Target)} will see {(renamed.Count == 1 ? "this material as a new one" : "these materials as new ones")} at the next reload: what was set on {(renamed.Count == 1 ? "it" : "them")} there is not carried over.",
            };
        });

        // "Write now": the link's file written at once, even when nothing it carries changed. Its state; the model is not edited.
        r.Command("render.write", "Write render file", (ctx, a) =>
        {
            var writer = ctx.Query.RenderLinks ?? throw new CommandException(BrowserRefused);
            var link = Require(ctx.Model, a);
            writer.Cancel(link.Id);
            return writer.Write(link, force: true);
        });

        // The project's render links, each with its state (render.link's shape); `available`: whether this engine writes them (not the browser's).
        r.Query("render.links", (q, a) => new JsonObject
        {
            ["available"] = q.RenderLinks != null,
            ["links"] = new JsonArray([.. All(q.Model).Select(Read).Select(l => (JsonNode)ToJson(l, q.RenderLinks?.State(l) ?? KeptState(q, l)))]),
        });
    }

    /// <summary>The options a call gives (render.link, render.update), checked and put into <paramref name="attrs"/>; those it leaves out kept.</summary>
    static void Options(IModelView m, JsonObject a, JsonObject attrs)
    {
        if (a.ContainsKey("viewId"))
        {
            var viewId = ((string?)a["viewId"])?.Trim() is { Length: > 0 } v ? v : null;
            if (viewId != null && viewId != GraphicsSets.View3d && !(m.Get(viewId) is { Class: Views.Class } view && view.Str("kind") == "3d"))
                throw new CommandException("A render link shows a 3D view, or the whole model.");
            attrs["viewId"] = viewId;
        }
        if (a.ContainsKey("phase")) attrs["phase"] = ((string?)a["phase"])?.Trim() is { Length: > 0 } ph ? ph : null;
        if (a.ContainsKey("origin"))
        {
            var origin = (string?)a["origin"] ?? "base";
            if (!Origins.Contains(origin)) throw new CommandException($"„{origin}” is not base, internal or survey.");
            attrs["origin"] = origin;
        }
        foreach (var key in new[] { "lights", "cameras", "sun", "flat", "live" })
            if (a[key] is JsonValue bv && bv.TryGetValue<bool>(out var b)) attrs[key] = b;
        if (a.ContainsKey("plants"))
        {
            var plants = ((string?)a["plants"])?.Trim().ToLowerInvariant() ?? "realistic";
            if (plants is not ("realistic" or "simple")) throw new CommandException($"„{plants}” is not realistic or simple.");
            attrs["plants"] = plants;
        }
        if (a.ContainsKey("sunDate"))
        {
            var date = ((string?)a["sunDate"])?.Trim() is { Length: > 0 } d ? d : null;
            if (date != null && !DateOnly.TryParseExact(date, "yyyy-MM-dd", out _)) throw new CommandException($"„{date}” is not a date (yyyy-mm-dd).");
            attrs["sunDate"] = date;
        }
        if (a.ContainsKey("sunHour"))
        {
            var hour = Json.Number(a["sunHour"]);
            if (hour is { } h && (!double.IsFinite(h) || h < 0 || h > 24)) throw new CommandException("The sun's hour is from 0 to 24.");
            attrs["sunHour"] = hour;
        }
    }

    /// <summary>
    /// A link's file: an absolute path (the host's, never a guest's), with the format's extension (added when it has none), and
    /// never a file the project reads (a link's, an import's source) nor one another render link writes.
    /// </summary>
    static string PathOf(IModelView m, string? given, string extension)
    {
        var path = HostFiles.Check(given?.Trim() is { Length: > 0 } p ? p : throw new CommandException("Where should the file go? Give its full path."));
        if (!System.IO.Path.IsPathFullyQualified(path)) throw new CommandException("A render link's file needs its full path (the folder and the name).");
        path = System.IO.Path.GetFullPath(path);
        var ext = System.IO.Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        if (ext.Length == 0) path += "." + extension;
        else if (ext != extension) throw new CommandException($"This renderer's file is .{extension}, not .{ext}.");
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        bool Same(string? other)
        {
            if (string.IsNullOrEmpty(other)) return false;
            try { return string.Equals(System.IO.Path.GetFullPath(other), path, comparison); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
        }
        if (m.OfClass(Links.Class).Any(l => Same(l.Str("path"))) || m.OfClass(Groups.Class).Any(g => Same(g.Str("source"))))
            throw new CommandException($"{System.IO.Path.GetFileName(path)} is a file this project reads: a render link never writes over it. Choose another name.");
        if (m.OfClass(Class).FirstOrDefault(l => Same(l.Str("path"))) is { } other)
            throw new CommandException($"The render link „{other.Name}” writes this file already.");
        return path;
    }
}
