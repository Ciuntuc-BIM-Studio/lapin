using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// The keys a part body's definition may have (the Trei Ierarhi finding 12, decision 4458): every key some op, mode or modifier of
/// <see cref="PartBodies"/>, the panels, the free forms, the sculptural ops and the editor read. A key nobody reads was silently let
/// go (a braid's <c>closed</c> for <c>closedPath</c>); a definition handed to <c>studio.createPart</c> or <c>studio.updatePart</c> is
/// refused for one, naming the nearest known key. Keys a part already had (a project or a file of another build) are kept: only a
/// key new to the part is refused, and a part file brought in (<c>studio.importPart</c>) or a saved project is never refused for one.
/// </summary>
public static class PartKeys
{
    /// <summary>Every key a body's definition is read by.</summary>
    public static readonly IReadOnlySet<string> Body = new HashSet<string>(
    [
        // What it is, what it acts on, when, of what.
        "name", "op", "mode", "of", "when", "material", "steps",
        // Where its outline comes from: a sketch's shape and holes, or its own corners on a plane.
        "sketch", "shape", "holes", "points", "plane", "offset",
        // Extrude, revolve, sweep, loft.
        "depth", "symmetric", "axis", "axisAt", "axisDir", "twistAbout", "path", "profiles", "match", "smooth", "upright",
        "dogboneStyle",
        // Its own placement modifiers.
        "origin", "rotate", "scale",
        // Free forms (SubD), fixed meshes.
        "cage", "stretch", "side", "levels", PartMesh.Key,
        // Braids, carvings, reliefs.
        "points3d", "closedPath", "pattern", "profile", "hand", "mergeStrands", "sides", "surfaceNormal", "cutter", "imageBase64",
        "invert", "reliefMode", "maxSamples", "smoothPasses",
        // Boards (grain, the part type a board is of).
        StudioBoards.GrainKey, StudioBoards.PartTypeKey,
        .. PartPanels.Keys, .. PartBodies.BodyNumbers,
    ], StringComparer.Ordinal);

    /// <summary>
    /// Refused when a body of <paramref name="def"/> has a key nobody reads and that no body of <paramref name="before"/> (the part as
    /// it was) had: „Rope”: unknown key „closed”; did you mean closedPath?
    /// </summary>
    public static void Refuse(JsonNode? def, JsonNode? before)
    {
        if (def?["bodies"] is not JsonArray bodies) return;
        HashSet<string>? had = null;
        var i = 0;
        foreach (var b in bodies)
        {
            i++;
            if (b is not JsonObject bo) continue;
            foreach (var (key, _) in bo)
            {
                if (Body.Contains(key)) continue;
                had ??= [.. (before?["bodies"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(x => x.Select(kv => kv.Key))];
                if (had.Contains(key)) continue;
                var near = Nearest(key, Body);
                throw new CommandException($"„{Parts.BodyName(bo, i)}”: unknown key „{key}”{(near != null ? $"; did you mean {near}?" : ".")}");
            }
        }
    }

    /// <summary>The known key a mistyped one most likely is: the same but for case, one it begins (or that begins it), else the closest by a few edits.</summary>
    public static string? Nearest(string key, IEnumerable<string> known)
    {
        var all = known.ToList();
        if (all.FirstOrDefault(k => k.Equals(key, StringComparison.OrdinalIgnoreCase)) is { } same) return same;
        if (key.Length >= 3 && all.Where(k => k.StartsWith(key, StringComparison.OrdinalIgnoreCase) || key.StartsWith(k, StringComparison.OrdinalIgnoreCase) && k.Length >= 3)
                .OrderBy(k => Math.Abs(k.Length - key.Length)).ThenBy(k => k, StringComparer.Ordinal).FirstOrDefault() is { } begins)
            return begins;
        var most = Math.Clamp(key.Length / 3, 1, 3);
        return all.Select(k => (K: k, D: Edits(key.ToLowerInvariant(), k.ToLowerInvariant()))).Where(x => x.D <= most)
            .OrderBy(x => x.D).ThenBy(x => x.K, StringComparer.Ordinal).Select(x => x.K).FirstOrDefault();
    }

    /// <summary>The edits from one word to another: a letter put in, taken out, changed, or two next to each other swapped.</summary>
    static int Edits(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var x = 0; x <= a.Length; x++) d[x, 0] = x;
        for (var y = 0; y <= b.Length; y++) d[0, y] = y;
        for (var x = 1; x <= a.Length; x++)
            for (var y = 1; y <= b.Length; y++)
            {
                var cost = a[x - 1] == b[y - 1] ? 0 : 1;
                d[x, y] = Math.Min(Math.Min(d[x - 1, y] + 1, d[x, y - 1] + 1), d[x - 1, y - 1] + cost);
                if (x > 1 && y > 1 && a[x - 1] == b[y - 2] && a[x - 2] == b[y - 1]) d[x, y] = Math.Min(d[x, y], d[x - 2, y - 2] + 1);
            }
        return d[a.Length, b.Length];
    }
}
