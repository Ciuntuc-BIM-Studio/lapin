using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;

namespace Lapin.Protocol;

/// <summary>
/// Another Lapin project linked into this one (docs/links.md, Hotlinks), read-only, as a module placed where asked: the
/// source is read into a session of its own, placed, written as IFC with Lapin's intent and brought in as an IFC link is,
/// its walls, doors and floors coming back native. Each link has its own GlobalIds, made from a seed it keeps (so reading it
/// again finds the same ids), so one project can be placed many times, and a source copied from this very project never
/// touches its elements. What the source links itself comes along as its own, unless hidden there; references drawn from
/// files move with the rest.
/// </summary>
public static class HotLinks
{
    public const string Kind = "lapin";

    /// <summary>
    /// Where a link stands: mirrored first, left and right swapped about its own origin (x to −x), then turned, then moved; and
    /// raised by <see cref="Z"/> (forum topic 394, decision 1221). <see cref="Elevation"/> <c>absolute</c> keeps the source's altitude:
    /// the raise is worked out again at each reading from the two base points' elevations (<see cref="Raise"/>); otherwise
    /// (null, a link made before, or <c>fixed</c>) it is <see cref="Z"/> as given, 0 for a link made before.
    /// </summary>
    public sealed record Placing(double X, double Y, double Degrees, bool Mirrored = false, double Z = 0, string? Elevation = null)
    {
        public const string Absolute = "absolute", Fixed = "fixed";
        public bool KeepsAltitude => Elevation == Absolute;
        public JsonObject ToJson(string seed, DateTime? modified)
        {
            var o = new JsonObject { ["x"] = X, ["y"] = Y, ["rotation"] = Degrees, ["mirror"] = Mirrored, ["seed"] = seed, ["modified"] = modified?.ToString("O") };
            // Nothing new on a link that stands as one made before did (origin to origin, not raised).
            if (Z != 0 || Elevation != null) { o["z"] = Math.Round(Z, 6); o["elevation"] = Elevation ?? Fixed; }
            return o;
        }
        public static Placing Of(JsonObject? o) => new(Json.Number(o?["x"]) ?? 0, Json.Number(o?["y"]) ?? 0, Json.Number(o?["rotation"]) ?? 0, o?["mirror"] is JsonValue m && m.TryGetValue<bool>(out var b) && b,
            Json.Number(o?["z"]) ?? 0, ModeOf((string?)o?["elevation"]));
        /// <summary>absolute or fixed, else null.</summary>
        public static string? ModeOf(string? s) => s is Absolute or Fixed ? s : null;
    }

    /// <summary>
    /// How high a link stands over the host's ±0.00 (forum topic 394, decision 1221). Keeping its altitude, the source's ±0.00
    /// goes where its altitude is in the host: its base point's elevation less the host's (5.00 linked into 1.00: 4.00 up); when
    /// either project has no elevation (0, never set) nothing ties the two and it stays origin to origin (0). Otherwise the raise given.
    /// </summary>
    public static double Raise(Placing place, double source, double host) =>
        !place.KeepsAltitude ? place.Z
        : Math.Abs(source) < 1e-9 || Math.Abs(host) < 1e-9 ? 0
        : Math.Round(source - host, 9);

    /// <summary>A new link of the project in <paramref name="bytes"/>, or (<paramref name="existing"/>) the link read again.</summary>
    public static IfcImportResult Link(Session session, byte[] bytes, string name, string? path, Placing place, out Diff diff, string? existing = null)
    {
        var old = existing == null ? null : Links.Require(session.Model, existing).Attrs["options"] as JsonObject;
        var seed = (string?)old?["seed"] is { Length: > 0 } kept ? kept : Guid.NewGuid().ToString("N");
        session.Progress?.Invoke("Reading the project", 0, 0);
        var host = Location.Base(session.Model).Elevation;
        var (placed, source, z) = Placed(session, bytes, place, host);
        var ifc = Seeded(placed, seed);
        session.Progress?.Invoke("Indexing the file", 0, 0);
        var options = (place with { Z = z }).ToJson(seed, path != null && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null);
        var r = IfcImport.Link(session, StepFile.Read(ifc), name, path, new IfcImportOptions("auto"), out diff, existing, Kind, options);
        return r with { Notes = [.. r.Notes, .. HeightNotes(place, source, host, z)] };
    }

    /// <summary>
    /// What reads a source's bytes into a read-only session of its own for <see cref="LinkedModels"/>: the package checked, its own
    /// links made part of it as <see cref="OwnAll"/> does for an import, loaded in the catalogue and product of <paramref name="host"/>.
    /// </summary>
    public static Session Source(ModuleCatalog catalog, ProductManifest product, byte[] bytes)
    {
        using var input = new MemoryStream(bytes, writable: false);
        if (LegacyPackage.Is(input)) throw new CommandException("This is an old Lapin project: open it and save it again before linking it.");
        input.Position = 0;
        PackageContent content;
        try { content = LapinPackage.Read(input); }
        catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException) { throw new CommandException($"This is not a Lapin project: {e.Message}"); }
        var source = new Session(catalog, product);
        var (entities, relations) = OwnAll(content);
        // Its load builds and renders it all: that render is what its 3D is merged from (never built twice).
        LinkedModels.Loaded(source, source.Load(entities, relations, null, content.Classes));
        return source;
    }

    /// <summary>The protocol's reader of linked sources installed (once a session is known: its catalogue and product).</summary>
    public static bool Install(Session session)
    {
        LinkedModels.Loader ??= b => Source(session.Catalog, session.Product, b);
        return true;
    }

    /// <summary>
    /// A link held apart (docs/plan-federation-chunks.md, S2; decision 4376): the source read once into <see cref="LinkedModels"/>,
    /// the project given only its <c>LapinLink</c> (its placement, seed, the source's hash), one undo step however large the source;
    /// with <paramref name="existing"/>, that link read again or placed anew under the same seed (so the same GlobalIds).
    /// </summary>
    public static JsonObject LinkSeparate(Session session, byte[] bytes, string name, string? path, Placing place, out Diff diff, string? existing = null)
    {
        Install(session);
        var old = existing == null ? null : Links.Require(session.Model, existing);
        var seed = (string?)(old?.Attrs["options"] as JsonObject)?["seed"] is { Length: > 0 } kept ? kept : Guid.NewGuid().ToString("N");
        session.Progress?.Invoke("Reading the project", 0, 0);
        var source = LinkedModels.Hold(bytes, name, b => Source(session.Catalog, session.Product, b), keep: path == null);
        var host = Location.Base(session.Model).Elevation;
        var z = Raise(place, source.Altitude, host);
        var options = (place with { Z = z }).ToJson(seed, path != null && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null);
        options[LinkedModels.SeparateKey] = true;
        options[LinkedModels.HashKey] = source.Hash;
        string? linkId = null;
        var was = old == null ? null : LinkedModels.HashOfLink(old);
        diff = session.Edit(old != null ? $"Reload {name}" : $"Link {name}", edit =>
        {
            if (old != null)
            {
                var a = old.CloneAttrs();
                a["options"] = options;
                if (path != null) a["path"] = path;
                edit.Replace(old.With(attrs: a));
                linkId = old.Id;
            }
            else linkId = Links.Create(edit, Kind, name, path, options).Id;
        });
        // A source no link names any more (the one read before a reload) let go.
        if (was != source.Hash) LinkedModels.Release(session.Model, was);
        var notes = new JsonArray([.. HeightNotes(place, source.Altitude, host, z).Select(n => (JsonNode)n), $"Linked as {linkId}, held apart: {source.Elements} elements on {source.Storeys.Count} storeys."]);
        return new JsonObject { ["linkId"] = linkId, ["separate"] = true, ["hash"] = source.Hash, ["elements"] = source.Elements, ["storeys"] = source.Storeys.Count, ["notes"] = notes };
    }

    /// <summary>
    /// A link held apart made the project's own (Convert to native): its source imported as a hotlink is today, under the same seed
    /// (so the GlobalIds its references name), and its elements made native, the link gone: one undo step.
    /// </summary>
    public static IfcImportResult ConvertSeparate(Session session, Entity link, byte[] bytes, out Diff diff)
    {
        var place = Placing.Of(link.Attrs["options"] as JsonObject);
        var seed = LinkedModels.SeedOf(link) ?? Guid.NewGuid().ToString("N");
        var (placed, _, _) = Placed(session, bytes, place, Location.Base(session.Model).Elevation);
        var ifc = Seeded(placed, seed);
        var r = IfcImport.Link(session, StepFile.Read(ifc), link.Str("file") ?? link.Name, link.Str("path"), new IfcImportOptions("auto"), out diff, link.Id, Kind, null,
            after: (edit, l) =>
            {
                foreach (var e in Links.ElementsOf(edit.Model, l.Id).ToList())
                {
                    var attrs = e.CloneAttrs();
                    attrs.Remove(Links.Key);
                    edit.Replace(e.With(attrs: attrs));
                }
                edit.Remove(l.Id);
            }, label: $"Convert {link.Name} to native");
        LinkedModels.Release(session.Model, LinkedModels.HashOfLink(link));
        return r;
    }

    /// <summary>What the link's height says: raised to keep its altitude, or why it could not.</summary>
    static IEnumerable<string> HeightNotes(Placing place, double source, double host, double z)
    {
        static string M(double v) => v.ToString("+0.00;−0.00;0.00", System.Globalization.CultureInfo.InvariantCulture);
        if (place.KeepsAltitude && Math.Abs(z) > 1e-9)
            yield return $"Raised by {M(z)} m to keep its altitude: its ±0.00 is at {M(source)} m, the project's at {M(host)} m.";
        else if (place.KeepsAltitude && Math.Abs(source - host) > 1e-9)
            yield return $"Placed origin to origin: {(Math.Abs(source) < 1e-9 ? "the linked project" : "this project")} has no altitude (Manage → Location, the base point's elevation).";
        else if (!place.KeepsAltitude && Math.Abs(z) > 1e-9)
            yield return $"Raised by {M(z)} m.";
    }

    /// <summary>Whether the file a link was read from has changed since (desktop): false when it cannot tell.</summary>
    public static bool Changed(Entity link)
    {
        if (link.Str("kind") != Kind || link.Str("path") is not { } path || !File.Exists(path)) return false;
        return (string?)(link.Attrs["options"] as JsonObject)?["modified"] is { } was && File.GetLastWriteTimeUtc(path).ToString("O") != was;
    }

    /// <summary>The source written as IFC, mirrored, turned, moved and raised as asked; with its base point's elevation and the raise.</summary>
    static (byte[] Ifc, double Source, double Z) Placed(Session host, byte[] bytes, Placing place, double hostElevation)
    {
        using var input = new MemoryStream(bytes, writable: false);
        if (LegacyPackage.Is(input)) throw new CommandException("This is an old Lapin project: open it and save it again before linking it.");
        input.Position = 0;
        PackageContent content;
        try { content = LapinPackage.Read(input); }
        catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException) { throw new CommandException($"This is not a Lapin project: {e.Message}"); }
        var source = new Session(host.Catalog, host.Product);
        var (entities, relations) = OwnAll(content);
        source.Load(entities, relations, null, content.Classes);
        var altitude = Location.Base(source.Model).Elevation;
        var z = Raise(place, altitude, hostElevation);
        place = place with { Z = z };
        if (z != 0)
            // Raised: its storeys, which its elements stand on, go up (the references' triangles with them, in Carry).
            source.Edit("Raise", edit =>
            {
                foreach (var st in Spatial.Storeys(edit.Model).ToList())
                {
                    var attrs = st.CloneAttrs();
                    attrs["elevation"] = Math.Round(st.Num("elevation") + z, 9);
                    edit.Replace(st.With(attrs: attrs));
                }
            });
        if (place.X != 0 || place.Y != 0 || place.Degrees != 0 || place.Mirrored || z != 0)
        {
            var placed = Spatial.Storeys(source.Model).SelectMany(s => source.Model.RelatedOf(s.Id, IfcClass.RelContainedInSpatialStructure)).ToList();
            Carry(source, placed.Where(StoredBodies.Has).Select(e => e.Id).ToHashSet(), place);
            var ids = new JsonArray([.. placed.Where(e => !StoredBodies.Has(e)).Select(e => (JsonNode)e.Id)]);
            if (ids.Count > 0)
            {
                if (place.Mirrored) source.Execute("element.transform", new JsonObject { ["ids"] = ids.DeepClone(), ["op"] = "mirror", ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(0, 1) }, out _);
                if (place.Degrees != 0) source.Execute("element.transform", new JsonObject { ["ids"] = ids.DeepClone(), ["op"] = "rotate", ["center"] = new JsonArray(0, 0), ["angle"] = place.Degrees }, out _);
                if (place.X != 0 || place.Y != 0) source.Execute("element.transform", new JsonObject { ["ids"] = ids.DeepClone(), ["op"] = "move", ["by"] = new JsonArray(place.X, place.Y) }, out _);
            }
        }
        using var output = new MemoryStream();
        IfcExport.Write(source, output, "link.ifc");
        return (output.ToArray(), altitude, z);
    }

    /// <summary>
    /// The source's own links made part of it, read here as its own: their tags gone, what a hidden link holds left out
    /// with its relationships, so all of it moves and goes on to the file.
    /// </summary>
    static (List<Entity> Entities, List<Relation> Relations) OwnAll(PackageContent content)
    {
        var hidden = content.Entities.Where(e => e.Class == Links.Class && e.Attrs["visible"] is JsonValue v && v.TryGetValue<bool>(out var shown) && !shown).Select(e => e.Id).ToHashSet();
        var gone = content.Entities.Where(e => e.Class == Links.Class || (e.Str(Links.Key) is { } l && hidden.Contains(l))).Select(e => e.Id).ToHashSet();
        var entities = new List<Entity>();
        foreach (var e in content.Entities)
        {
            if (gone.Contains(e.Id)) continue;
            if (e.Str(Links.Key) == null) { entities.Add(e); continue; }
            var attrs = e.CloneAttrs();
            attrs.Remove(Links.Key);
            entities.Add(e.With(attrs: attrs));
        }
        var relations = new List<Relation>();
        foreach (var r in content.Relations)
        {
            if (gone.Contains(r.Relating)) continue;
            var related = r.Related.Where(x => !gone.Contains(x)).ToList();
            if (related.Count > 0) relations.Add(r with { Related = related });
        }
        return (entities, relations);
    }

    /// <summary>References drawn from files carried as they are: their bodies (uncut, the openings' too), their placements as instances, their own 2D.</summary>
    static void Carry(Session source, IReadOnlySet<string> ids, Placing place)
    {
        if (ids.Count == 0) return;
        var a = place.Degrees * Math.PI / 180;
        var (c, s) = (Math.Cos(a), Math.Sin(a));
        (double X, double Y) At(double x0, double y)
        {
            var x = place.Mirrored ? -x0 : x0;
            return (x * c - y * s + place.X, x * s + y * c + place.Y);
        }
        void Body(JsonNode? n)
        {
            switch (n)
            {
                case JsonArray list:
                    foreach (var x in list) Body(x);
                    break;
                case JsonObject o when o["parts"] is JsonArray parts:
                    foreach (var part in parts.OfType<JsonObject>())
                    {
                        var (v, t) = StoredBodies.ReadPart(part);
                        for (var i = 0; i + 2 < v.Length; i += 3) { (v[i], v[i + 1]) = At(v[i], v[i + 1]); v[i + 2] += place.Z; }
                        // A reflection turns the faces inside out: each triangle's order back.
                        if (place.Mirrored) for (var i = 0; i + 2 < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                        var written = StoredBodies.WritePart((string?)part["name"] ?? "Body", (string?)part["color"] ?? "#cccccc", v, t);
                        part.Remove("v"); part.Remove("t");
                        part["v64"] = written["v64"]!.DeepClone();
                        part["t64"] = written["t64"]!.DeepClone();
                    }
                    break;
                case JsonObject o:
                    foreach (var (_, x) in o) Body(x);
                    break;
            }
        }
        void Flat(JsonArray? pts)
        {
            if (pts == null) return;
            for (var i = 0; i + 1 < pts.Count; i += 2)
            {
                var (x, y) = At(Json.Number(pts[i]) ?? 0, Json.Number(pts[i + 1]) ?? 0);
                pts[i] = Math.Round(x, 4);
                pts[i + 1] = Math.Round(y, 4);
            }
        }
        source.Edit("Place", edit =>
        {
            foreach (var id in ids)
            {
                var e = edit.Model.Get(id)!;
                var attrs = e.CloneAttrs();
                Body(attrs[StoredBodies.Key]);
                Body(attrs[StoredBodies.UncutKey]);
                Body(attrs[StoredBodies.OpeningsKey]);
                if (place.Mirrored && StoredBodies.InstanceOf(e) is var (shared, placedBy))
                {
                    // A mirrored instance is no longer the same body turned: it takes a body of its own.
                    var own = edit.Model.Get(shared)!.Attrs[StoredBodies.Key]!.DeepClone();
                    foreach (var part in own["parts"]!.AsArray().OfType<JsonObject>())
                    {
                        var (v, t) = StoredBodies.ReadPart(part);
                        for (var i = 0; i + 2 < v.Length; i += 3)
                        {
                            var w = StoredBodies.Apply(placedBy, new Lapin.Geometry.Vec3(v[i], v[i + 1], v[i + 2]));
                            (v[i], v[i + 1], v[i + 2]) = (w.X, w.Y, w.Z);
                        }
                        var written = StoredBodies.WritePart((string?)part["name"] ?? "Body", (string?)part["color"] ?? "#cccccc", v, t);
                        part.Remove("v"); part.Remove("t");
                        part["v64"] = written["v64"]!.DeepClone();
                        part["t64"] = written["t64"]!.DeepClone();
                    }
                    Body(own);
                    attrs[StoredBodies.Key] = own;
                    attrs.Remove(StoredBodies.BodyOf);
                    attrs.Remove(StoredBodies.XfKey);
                }
                else if (StoredBodies.InstanceOf(e) is var (_, xf))
                {
                    // Its axes turned, its origin carried; the shared body stays in its own frame.
                    var m = xf.ToArray();
                    for (var k = 0; k < 4; k++)
                    {
                        var (x, y) = (xf[k * 3], xf[k * 3 + 1]);
                        (m[k * 3], m[k * 3 + 1]) = k == 3 ? At(x, y) : (x * c - y * s, x * s + y * c);
                    }
                    m[11] += place.Z;
                    attrs[StoredBodies.XfKey] = StoredBodies.WriteXf(m);
                }
                if (attrs[Plan2d.Key] is JsonObject plan && plan["plan"] is JsonArray items)
                    foreach (var item in items.OfType<JsonObject>())
                    {
                        Flat(item["pts"] as JsonArray);
                        foreach (var loop in (item["loops"] as JsonArray)?.OfType<JsonArray>() ?? []) Flat(loop);
                        // A text stays readable when mirrored: it runs the other way along its line.
                        if (Json.Number(item["angle"]) is { } angle) item["angle"] = Math.Round((place.Mirrored ? -angle : angle) + place.Degrees, 3);
                    }
                edit.Replace(e.With(attrs: attrs));
            }
        });
    }

    static readonly Regex RootId = new(@"=\s*IFC[A-Z0-9]+\('([0-9A-Za-z_$]{22})'", RegexOptions.Compiled);

    /// <summary>The file with every GlobalId made this link's own, wherever it is named (Lapin's intent names hosts by theirs).</summary>
    public static byte[] Seeded(byte[] ifc, string seed)
    {
        var text = Encoding.Latin1.GetString(ifc);
        var ids = RootId.Matches(text).Select(m => m.Groups[1].Value).Distinct().ToDictionary(id => id, id =>
            GlobalId.FromGuid(new Guid(MD5.HashData(Encoding.UTF8.GetBytes(seed + "/" + id)))));
        var seeded = Regex.Replace(text, @"'([0-9A-Za-z_$]{22})'", m => ids.TryGetValue(m.Groups[1].Value, out var to) ? $"'{to}'" : m.Value);
        return Encoding.Latin1.GetBytes(seeded);
    }
}
