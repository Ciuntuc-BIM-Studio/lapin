using System.Text.Json.Nodes;
using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// What a foreign railing's body says of its parts (docs/plan-bim-bridge.md AC3, decision 982), read along its straight line:
/// <see cref="Roles"/>, each body's role in the order given (<c>rail:top</c>, <c>rail:hand</c>, <c>rail:middle</c>, <c>rail:bottom</c>, <c>posts</c>,
/// <c>balusters</c>, <c>hardware</c>; a rail's extension pieces its rail's); <see cref="From"/> and <see cref="To"/>, its line
/// (the posts' centres, else the balusters'), in plan; <see cref="Parts"/>, Lapin's railing parts (<c>Railings.Built</c>) with
/// heights over <c>baseZ</c>.
/// </summary>
public sealed record RailingFit(IReadOnlyList<string> Roles, Vec2 From, Vec2 To, JsonObject Parts);

public static class RailingFits
{
    const double Tol = 1e-3;

    /// <summary>The roles measured by the gate (hardware, brackets and plates, left out).</summary>
    public static readonly string[] Measured = ["rail:top", "rail:hand", "rail:middle", "rail:bottom", "posts", "balusters"];

    readonly record struct Box(double U0, double U1, double N0, double N1, double Z0, double Z1)
    {
        public double Du => U1 - U0;
        public double Dn => N1 - N0;
        public double Dz => Z1 - Z0;
        public double Uc => (U0 + U1) / 2;
        public double Nc => (N0 + N1) / 2;
        public double Zc => (Z0 + Z1) / 2;
    }

    /// <summary>
    /// The parts of a railing's body (each body's vertices, in the world) along <paramref name="dir"/>, heights over
    /// <paramref name="baseZ"/>, or why not. Long horizontal bars are rails: the highest on the posts' line its top rail, the lowest
    /// its bottom rail, one beside the line its handrail; short bars in line with a rail past its end its extension; upright bars
    /// standing from the lowest foot are posts, the others balusters; anything else hardware.
    /// </summary>
    public static (RailingFit? Fit, string? Why) Read(IReadOnlyList<IReadOnlyList<Vec3>> bodies, Vec2 dir, double baseZ)
    {
        var left = dir.Perp;
        var boxes = bodies.Select(b => b.Count == 0 ? (Box?)null
            : new Box(b.Min(v => Vec2.Dot(v.Xy, dir)), b.Max(v => Vec2.Dot(v.Xy, dir)), b.Min(v => Vec2.Dot(v.Xy, left)), b.Max(v => Vec2.Dot(v.Xy, left)), b.Min(v => v.Z), b.Max(v => v.Z))).ToList();
        var real = boxes.Where(b => b != null).Select(b => b!.Value).ToList();
        if (real.Count == 0) return (null, "a railing without a body");
        var length = real.Max(b => b.U1) - real.Min(b => b.U0);
        var roles = new string[boxes.Count];
        var rails = new List<int>();
        var uprights = new List<int>();
        for (var i = 0; i < boxes.Count; i++)
        {
            roles[i] = "hardware";
            if (boxes[i] is not { } b) continue;
            if (b.Du >= length / 4 && b.Du > 3 * Math.Max(b.Dz, b.Dn)) rails.Add(i);
            else if (b.Dz > 0.2 && b.Dz > 3 * Math.Max(b.Du, b.Dn)) uprights.Add(i);
        }
        if (rails.Count == 0) return (null, "a railing without rails");
        if (uprights.Count == 0) return (null, "a railing without posts or balusters");
        // Posts stand from the lowest foot; balusters start above it (else, all from one foot, the thicker are posts).
        var foot = uprights.Min(i => boxes[i]!.Value.Z0);
        var posts = uprights.Where(i => boxes[i]!.Value.Z0 < foot + Tol).ToList();
        if (posts.Count == uprights.Count && uprights.Select(i => Math.Round(boxes[i]!.Value.Du, 3)).Distinct().Count() > 1)
        {
            var thick = uprights.Max(i => boxes[i]!.Value.Du);
            posts = [.. uprights.Where(i => boxes[i]!.Value.Du > thick - Tol)];
        }
        var balusters = uprights.Except(posts).ToList();
        foreach (var i in posts) roles[i] = "posts";
        foreach (var i in balusters) roles[i] = "balusters";
        var line = (posts.Count > 0 ? posts : balusters).Average(i => boxes[i]!.Value.Nc);
        // Rails: on the line (top, bottom) or beside it (the handrail).
        var on = rails.Where(i => Math.Abs(boxes[i]!.Value.Nc - line) < Math.Max(Tol, boxes[i]!.Value.Dn / 2)).OrderByDescending(i => boxes[i]!.Value.Zc).ToList();
        var beside = rails.Except(on).ToList();
        if (beside.Count > 1) return (null, "a railing of more than one handrail beside its line");
        if (on.Count > 0) roles[on[0]] = "rail:top";
        if (on.Count > 1) roles[on[^1]] = "rail:bottom";
        // Rails between the top and the bottom one (Revit's horizontal rails, decision 1028): its middle rails.
        var middle = on.Skip(1).SkipLast(1).ToList();
        foreach (var i in middle) roles[i] = "rail:middle";
        if (beside.Count == 1) roles[beside[0]] = "rail:hand";
        // Extensions: short bars at a rail's height and side, past its ends.
        var extension = 0.0;
        foreach (var r in rails)
        {
            var rb = boxes[r]!.Value;
            for (var i = 0; i < boxes.Count; i++)
            {
                if (roles[i] != "hardware" || boxes[i] is not { } b) continue;
                var inLine = Math.Abs(b.Zc - rb.Zc) < rb.Dz / 2 && Math.Abs(b.Nc - rb.Nc) < rb.Dn / 2;
                var past = b.U1 <= rb.U0 + Tol || b.U0 >= rb.U1 - Tol;
                if (!inLine || !past) continue;
                roles[i] = roles[r];
                if (roles[r] is "rail:top" or "rail:hand") extension = Math.Max(extension, Math.Max(rb.U0 - b.U0, b.U1 - rb.U1));
            }
        }
        // Hardware is small (brackets, plates, caps): anything larger, a panel or an infill, Lapin's railing of parts does not make.
        if (boxes.Where((b, i) => roles[i] == "hardware" && b is { } h && Math.Max(h.Du, Math.Max(h.Dn, h.Dz)) > 0.2).Any())
            return (null, "a railing with panels or infills (in a later stage)");
        if (posts.Count < 2) return (null, "a railing without posts at its ends");
        var ends = posts.Select(i => boxes[i]!.Value.Uc).Order().ToList();
        var (u0, u1) = (ends[0], ends[^1]);
        var parts = new JsonObject();
        JsonObject Rail(int i) { var b = boxes[i]!.Value; return new JsonObject { ["size"] = R(b.Dn), ["height"] = R(b.Zc - baseZ), ["offset"] = R(b.Nc - line) }; }
        if (on.Count > 0) parts["top"] = Rail(on[0]);
        if (beside.Count == 1) parts["hand"] = Rail(beside[0]);
        if (on.Count > 1) parts["bottom"] = Rail(on[^1]);
        if (middle.Count > 0) parts["middle"] = new JsonArray([.. middle.Select(i => (JsonNode)Rail(i))]);
        parts["extension"] = R(extension);
        var pb = boxes[posts[0]]!.Value;
        parts["posts"] = new JsonObject { ["size"] = R(pb.Du), ["spacing"] = R((u1 - u0) / (posts.Count - 1)), ["top"] = R(posts.Max(i => boxes[i]!.Value.Z1) - baseZ) };
        if (balusters.Count > 0)
        {
            var bb = boxes[balusters[0]]!.Value;
            var cs = balusters.Select(i => boxes[i]!.Value.Uc).Order().ToList();
            var gaps = cs.Zip(cs.Skip(1), (a, b) => b - a).Where(g => g > Tol).ToList();
            var spacing = gaps.Count > 0 ? gaps.Min() : (u1 - u0) / 2;
            parts["balusters"] = new JsonObject
            {
                ["size"] = R(bb.Du), ["spacing"] = R(spacing), ["from"] = R(balusters.Min(i => boxes[i]!.Value.Z0) - baseZ), ["to"] = R(balusters.Max(i => boxes[i]!.Value.Z1) - baseZ),
            };
            // Where they stand when a spacing from each post does not say it (Revit's laid to the run's end, the last one by the end post,
            // decision 1028): along the line from its start.
            var bays = Math.Max(1, (int)Math.Round((u1 - u0) / ((u1 - u0) / (posts.Count - 1))));
            var laid = new List<double>();
            for (var j = 0; j < bays; j++)
            {
                var (b0, bay) = (u0 + (u1 - u0) * j / bays, (u1 - u0) / bays);
                for (var k = 1; k * spacing < bay - spacing / 2 + 1e-9; k++) laid.Add(b0 + k * spacing);
            }
            if (laid.Count != cs.Count || laid.Zip(cs).Any(p => Math.Abs(p.First - p.Second) > Tol))
                parts["balusters"]!["at"] = new JsonArray([.. cs.Select(c => (JsonNode)R(c - u0))]);
        }
        var from = dir * u0 + left * line;
        var to = dir * u1 + left * line;
        return (new RailingFit(roles, from, to, parts), null);
    }

    /// <summary>Only the roles of a railing's bodies (the gate's reading), null when they do not read as a railing.</summary>
    public static IReadOnlyList<string>? Roles(IReadOnlyList<IReadOnlyList<Vec3>> bodies, Vec2 dir) => Read(bodies, dir, 0).Fit?.Roles;

    static double R(double x) => Math.Round(x, 5);
}
