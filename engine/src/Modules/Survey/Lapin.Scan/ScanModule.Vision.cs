using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Scan;

/// <summary>
/// Scan to BIM, stage S5 (docs/plan-scan-to-bim.md, Vision): the scanned points round one candidate, for the interface to draw
/// pictures of it that a local multimodal model looks at. <c>scan.candidatePoints</c> reads the linked clouds (a Gaussian splat's
/// centres and colours as well) in the candidate's box grown by a margin, never the whole cloud, thins them evenly to a cap and
/// sends them with their colours, the candidate's box and, for a wall or an opening, the side of the room it faces. The engine
/// draws nothing and asks no model: the pictures and the model's hint are the interface's, and a hint is never applied alone.
/// </summary>
public sealed partial class ScanModule
{
    /// <summary>The margin round a candidate's box when the call does not say, and the largest one taken (m).</summary>
    public const double DefaultLookMargin = 0.5, MaxLookMargin = 2.0;
    /// <summary>The points <c>scan.candidatePoints</c> sends when the call does not say, and the most it sends.</summary>
    public const int DefaultLookPoints = 60_000, MaxLookPoints = 250_000;

    static void RegisterVision(IModuleRegistry r)
    {
        // {candidate, margin? (m, default 0.5, at most 2), max? (points, default 60 000, at most 250 000), links?}: the points round one
        // candidate with their colours (base64), thinned evenly; for the interface's pictures of it (S5, vision hints).
        r.Query("candidatePoints", (q, a) => CandidatePoints(q, a));
    }

    /// <summary>A candidate's box [x0, y0, z0, x1, y1, z1] in the project, from its geometry as <c>scan.preview</c> gives it.</summary>
    internal static double[]? CandidateBox(JsonObject preview)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
        void Xy(JsonNode? p)
        {
            if (p is not JsonArray { Count: >= 2 } v) return;
            double x = (double)v[0]!, y = (double)v[1]!;
            x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
            if (v.Count >= 3) Z((double)v[2]!);
        }
        void Z(double z) { z0 = Math.Min(z0, z); z1 = Math.Max(z1, z); }
        if (preview["outline"] is JsonArray outline) foreach (var p in outline) Xy(p);
        Xy(preview["start"]); Xy(preview["end"]);
        if (preview["axis"] is JsonArray axis)
        {
            var radius = Json.Number(preview["radius"]) ?? 0;
            foreach (var p in axis)
                if (p is JsonArray { Count: 3 } v) { Z((double)v[2]! - radius); Z((double)v[2]! + radius); }
        }
        if (Json.Number(preview["base"]) is { } b) { Z(b); if (Json.Number(preview["height"]) is { } h) Z(b + h); }
        double? top = Json.Number(preview["top"]), bottom = Json.Number(preview["bottom"]);
        if (top is { } t) { Z(t); if (bottom is null) Z(t - 0.2); }
        if (bottom is { } bo) { Z(bo); if (top is null) Z(bo + 0.2); }
        if (preview["treads"] is JsonArray treads) foreach (var tr in treads) if (Json.Number(tr?["z"]) is { } tz) Z(tz);
        if (x0 > x1 || y0 > y1 || z0 > z1) return null;
        return [x0, y0, z0, x1, y1, z1];
    }

    /// <summary>The side a wall or an opening is seen from in a picture: the room's (the left of the wall's axis; the exterior is its right). Null for the rest.</summary>
    static (double X, double Y)? FacingOf(Candidate c)
    {
        var w = c.Wall ?? (c.Opening != null ? c.HostWall : null);
        if (w is null) return null;
        var (rx, ry) = RightOf(w);
        return (-rx, -ry);
    }

    static JsonObject CandidatePoints(IQueryContext q, JsonObject a)
    {
        // catalogue candidate: a candidate's id (from scan.detect).
        // catalogue margin: metres round the candidate's box (default 0.5, at most 2): its surroundings in the picture.
        // catalogue max: the most points sent (default 60 000, at most 250 000), thinned evenly.
        // catalogue links: the point cloud links read (default: every cloud shown).
        // catalogue returns: {candidate, kind, box [x0, y0, z0, x1, y1, z1] (the candidate's), zone (the box grown by the margin), facing ([x, y, 0]: the side a wall or an
        // catalogue returns: opening is seen from, else null), origin, count, total, positions (base64 float32 x y z relative to origin), colours (base64 r g b bytes),
        // catalogue returns: coloured (the clouds have colours of their own; else grey), notes}. Never the whole cloud: only the zone, capped.
        var id = (string?)a["candidate"] ?? throw new CommandException("Which candidate (its id)?");
        var c = Require(id);
        var margin = Json.Number(a["margin"]) ?? DefaultLookMargin;
        if (!(margin >= 0 && margin <= MaxLookMargin)) throw new CommandException($"The margin is between 0 and {MaxLookMargin} m.");
        var max = (int)Math.Round(Json.Number(a["max"]) ?? DefaultLookPoints);
        if (max < 1 || max > MaxLookPoints) throw new CommandException($"max is between 1 and {MaxLookPoints:N0} points.");
        var box = CandidateBox(PreviewOf(c, null)) ?? throw new CommandException($"{id} has no place to look at.");
        var min = new Vec3(box[0] - margin, box[1] - margin, box[2] - margin);
        var top = new Vec3(box[3] + margin, box[4] + margin, box[5] + margin);
        var origin = new Vec3(Math.Floor(min.X), Math.Floor(min.Y), Math.Floor(min.Z));
        var cloud = ScanClouds.Gather(q, LinksOf(q, a), origin, min, top, colours: true);
        var total = cloud.Count;
        var step = total > max ? (int)Math.Ceiling((double)total / max) : 1;
        var n = (total + step - 1) / step;
        var pos = new float[3 * n];
        var rgb = new byte[3 * n];
        var src = cloud.Rgb ?? [];
        for (var k = 0; k < n; k++)
        {
            var i = k * step;
            pos[3 * k] = cloud.Xyz[3 * i]; pos[3 * k + 1] = cloud.Xyz[3 * i + 1]; pos[3 * k + 2] = cloud.Xyz[3 * i + 2];
            if (src.Length >= 3 * i + 3) { rgb[3 * k] = src[3 * i]; rgb[3 * k + 1] = src[3 * i + 1]; rgb[3 * k + 2] = src[3 * i + 2]; }
        }
        var notes = new List<string>(cloud.Notes);
        if (step > 1) notes.Add($"{total:N0} points lie round the candidate: one in {step} is sent.");
        if (total == 0) notes.Add("No scanned point lies round the candidate in the clouds shown.");
        var facing = FacingOf(c);
        return new JsonObject
        {
            ["candidate"] = id, ["kind"] = c.Kind,
            ["box"] = Arr(box), ["zone"] = Arr(min.X, min.Y, min.Z, top.X, top.Y, top.Z), ["margin"] = margin,
            ["facing"] = facing is { } f ? Arr(f.X, f.Y, 0) : null,
            ["origin"] = Arr(origin.X, origin.Y, origin.Z),
            ["count"] = n, ["total"] = total,
            ["positions"] = Convert.ToBase64String(MemoryMarshal.AsBytes(pos.AsSpan())),
            ["colours"] = Convert.ToBase64String(rgb),
            ["coloured"] = cloud.Coloured,
            ["notes"] = new JsonArray([.. notes.Select(x => (JsonNode)x)]),
        };
    }
}
