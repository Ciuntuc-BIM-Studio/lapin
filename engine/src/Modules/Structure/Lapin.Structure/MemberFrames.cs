using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// One member of a frame type (docs/plan-members-from-lines.md §3.2): its key (stable: its part's key and its GlobalId's), its
/// role, its line in the type's own 2D (u along, v up, metres), its section (a name — "45x145 mm", "IPE 200" — or a section's
/// JSON), its grade (null: the type's), how far it is set off its line in the frame's plane (to the left of A → B), its own rank
/// (null: its role's) and how each end is joined (<see cref="MemberFrames.Joints"/>).
/// </summary>
public sealed record FrameMember(string Key, string Role, Vec2 A, Vec2 B, JsonNode? Section, string? Grade = null, double Offset = 0, int? OwnRank = null,
    string StartJoint = "auto", string EndJoint = "auto")
{
    public int Rank => OwnRank ?? MemberFrames.RankOf(Role);
    public Vec2 Dir => (B - A).Normalized();
    public double LineLength => (B - A).Length;

    public JsonObject ToJson()
    {
        var o = new JsonObject
        {
            ["key"] = Key, ["role"] = Role,
            ["a"] = new JsonArray(R(A.X), R(A.Y)), ["b"] = new JsonArray(R(B.X), R(B.Y)),
            ["section"] = Section?.DeepClone(),
        };
        if (Grade != null) o["grade"] = Grade;
        if (Math.Abs(Offset) > 1e-12) o["offset"] = R(Offset);
        if (OwnRank != null) o["rank"] = OwnRank;
        if (StartJoint != "auto") o["startJoint"] = StartJoint;
        if (EndJoint != "auto") o["endJoint"] = EndJoint;
        return o;
    }

    public static FrameMember? From(JsonObject o)
    {
        if ((string?)o["key"] is not { Length: > 0 } key || Args.TryPoint(o["a"]) is not { } a || Args.TryPoint(o["b"]) is not { } b) return null;
        var role = (string?)o["role"] is { } r && MemberFrames.Roles.Contains(r) ? r : "member";
        string J(string k) => (string?)o[k] is { } j && MemberFrames.Joints.Contains(j) ? j : "auto";
        return new FrameMember(key, role, a, b, o["section"]?.DeepClone(), (string?)o["grade"] is { Length: > 0 } g ? g : null, Json.Number(o["offset"]) ?? 0,
            Json.Number(o["rank"]) is { } rk ? (int)Math.Round(rk) : null, J("startJoint"), J("endJoint"));
    }

    static double R(double v) => Math.Round(v, 9);
}

/// <summary>How one end of a member is cut: <c>mitre</c> (on the bisector with a member of its rank), <c>face</c> (against another member's near face); the member it is cut against; how far the cut turns from square (degrees).</summary>
public sealed record FrameCut(string Kind, string Against, double Angle);

/// <summary>A member as built: its section, its body in the type's own frame (u, v in the plane, w across it), its cutting length and volume, its ends' cuts, or why it has no body.</summary>
public sealed record BuiltMember(FrameMember Member, Section? Section, Solid? Body, double Length, double Volume, IReadOnlyList<FrameCut> StartCuts, IReadOnlyList<FrameCut> EndCuts, string? Problem);

/// <summary>
/// Members from lines (docs/plan-members-from-lines.md, decisions 3262–3266): a frame type's lines made members — each its section
/// swept along its line, its depth in the frame's plane and its width across it, cut where it meets the others — and where nodes
/// are. Pure: the type's members in, the bodies out, in the type's own frame; the element (<c>LapinMemberFrame</c>) moves them into
/// place. Built once per type entity (<see cref="BuildOf"/>): every frame of a type shares the build.
/// </summary>
public static class MemberFrames
{
    public const string Class = "LapinMemberFrame";
    public const string TypeClass = "LapinMemberFrameType";
    public const string Color = "#b98a5a";
    /// <summary>Ends closer than this are one node; an end this close to another member's line, between its ends, is a node it passes through.</summary>
    public const double NodeTolerance = 0.001;

    public static readonly string[] Roles = ["topChord", "bottomChord", "web", "post", "brace", "strut", "rafter", "collar", "purlin", "member"];
    public static readonly string[] RoleLabels = ["Top chord", "Bottom chord", "Web", "Post", "Brace", "Strut", "Rafter", "Collar", "Purlin", "Member"];
    public static readonly string[] Joints = ["auto", "butt", "square"];
    public static readonly string[] Assemblies = ["TRUSS", "BRACED_FRAME", "GIRDER", "RIGID_FRAME", "BEAM_GRID", "USERDEFINED"];
    public static readonly string[] Kinds = ["timber", "steel", "other"];
    /// <summary>The grades offered (timber after EN 338 and EN 14080, steel after EN 10025); a grade is the user's text, these are suggestions.</summary>
    public static readonly string[] Grades = ["C14", "C16", "C18", "C24", "C30", "GL24h", "GL28h", "GL30c", "S235", "S275", "S355"];
    /// <summary>Timber sizes offered (b × h, mm; indicative, any "b x h mm" reads).</summary>
    public static readonly string[] TimberSizes = ["35x95 mm", "45x70 mm", "45x95 mm", "45x120 mm", "45x145 mm", "45x170 mm", "45x195 mm", "45x220 mm", "45x245 mm", "70x145 mm", "70x195 mm", "95x195 mm"];

    public static int RankOf(string role) => role is "topChord" or "bottomChord" or "rafter" ? 2 : 1;

    public static string RoleLabel(string role) => Array.IndexOf(Roles, role) is var i and >= 0 ? RoleLabels[i] : "Member";

    /// <summary>What a member is in IFC by its role (IfcMemberTypeEnum).</summary>
    public static PartIfcClass IfcOf(string role) => new("IfcMember", role switch
    {
        "topChord" or "bottomChord" => "CHORD",
        "post" => "POST",
        "brace" => "BRACE",
        "strut" => "STRUT",
        "rafter" => "RAFTER",
        "collar" => "COLLAR",
        "purlin" => "PURLIN",
        _ => "MEMBER",
    });

    // ------------------------------------------------------------ profiles

    static readonly Regex TimberSize = new(@"^\s*(\d+(?:[.,]\d+)?)\s*[x×X*]\s*(\d+(?:[.,]\d+)?)\s*(mm|cm)?\s*$", RegexOptions.CultureInvariant);

    /// <summary>A timber size written "45x145 mm", "45×145", "8x16 cm" (no unit: centimetres when both are 30 or less, as the roof's "8x16", else millimetres): a rectangle, its width across the frame; null when the text is not one.</summary>
    public static Section? Timber(string text)
    {
        var mt = TimberSize.Match(text);
        if (!mt.Success) return null;
        double P(string s) => double.Parse(s.Replace(',', '.'), CultureInfo.InvariantCulture);
        var (b, h) = (P(mt.Groups[1].Value), P(mt.Groups[2].Value));
        var unit = mt.Groups[3].Success ? mt.Groups[3].Value : b <= 30 && h <= 30 ? "cm" : "mm";
        var k = unit == "cm" ? 0.01 : 0.001;
        if (!(b > 0 && h > 0)) return null;
        return Section.Rectangle(b * k, h * k) with { Name = text.Trim() };
    }

    /// <summary>A member's section: a timber size, a profile's name (the libraries'), or a section's JSON; null when none reads.</summary>
    public static Section? Resolve(JsonNode? n)
    {
        if (n is JsonValue v && v.TryGetValue<string>(out var s)) return Timber(s) ?? Section.Named(s);
        return n is JsonObject ? Section.From(n) : null;
    }

    /// <summary>How a member's section is named in lists: the text given, or the section's label.</summary>
    public static string Label(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : Resolve(n)?.Label ?? "—";

    /// <summary>Whether the section is a timber size (a rectangle written as one).</summary>
    public static bool IsTimber(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && Timber(s) != null;

    // ------------------------------------------------------------ the type's members

    public static List<FrameMember> Members(Entity type) =>
        [.. (type.Attrs["members"] as JsonArray ?? []).OfType<JsonObject>().Select(FrameMember.From).OfType<FrameMember>()];

    public static JsonArray ToJson(IEnumerable<FrameMember> ms) => new([.. ms.Select(x => (JsonNode)x.ToJson())]);

    /// <summary>A key not used yet: m1, m2…</summary>
    public static string NextKey(IEnumerable<string> used)
    {
        var max = used.Select(k => k.StartsWith('m') && int.TryParse(k[1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : 0).DefaultIfEmpty(0).Max();
        return $"m{max + 1}";
    }

    // ------------------------------------------------------------ nodes

    /// <summary>A node: where it is, the members ending there (which end), the members passing through it.</summary>
    public sealed record Node(Vec2 At, List<(int Member, bool Start)> Ends, List<int> Passing);

    public static List<Node> Nodes(IReadOnlyList<FrameMember> ms)
    {
        var nodes = new List<Node>();
        for (var i = 0; i < ms.Count; i++)
            foreach (var (p, start) in new[] { (ms[i].A, true), (ms[i].B, false) })
            {
                var node = nodes.FirstOrDefault(n => (n.At - p).Length <= NodeTolerance);
                if (node == null) nodes.Add(node = new Node(p, [], []));
                node.Ends.Add((i, start));
            }
        foreach (var n in nodes)
            for (var j = 0; j < ms.Count; j++)
            {
                if (n.Ends.Any(x => x.Member == j)) continue;
                var (a, b) = (ms[j].A, ms[j].B);
                var len = (b - a).Length;
                if (len < 1e-9) continue;
                var t = Vec2.Dot(n.At - a, b - a) / (len * len);
                var off = Math.Abs(Vec2.Cross((b - a) * (1 / len), n.At - a));
                if (off <= NodeTolerance && t * len > NodeTolerance && (1 - t) * len > NodeTolerance) n.Passing.Add(j);
            }
        return nodes;
    }

    // ------------------------------------------------------------ the bodies

    static readonly ConditionalWeakTable<Entity, List<BuiltMember>> Built = [];

    /// <summary>A type's members built, once per type entity (an edit of the type is a new entity, built again).</summary>
    public static List<BuiltMember> BuildOf(Entity type) => Built.GetValue(type, t => Build(Members(t)));

    /// <summary>
    /// Every member's body (decision 3263): its section swept along its line (set off it by its offset), its depth in the plane
    /// and its width across it, each end cut by the planes its joint gives at the node there:
    /// <list type="bullet">
    /// <item><c>auto</c>: by the bisector with each member of its rank ending there (a mitre; in line, a square splice), by the near
    /// face of each member of a higher rank there (ending or passing), and by that of a member of its rank passing through;</item>
    /// <item><c>butt</c>: by the near face of every other member there;</item>
    /// <item><c>square</c>: square at the node.</item>
    /// </list>
    /// A member passing through a node is not cut there. Its length is the cut body's along its line.
    /// </summary>
    public static List<BuiltMember> Build(IReadOnlyList<FrameMember> ms)
    {
        var nodes = Nodes(ms);
        var sections = ms.Select(x => Resolve(x.Section)).ToList();
        var o = new List<BuiltMember>();
        for (var i = 0; i < ms.Count; i++)
        {
            var m = ms[i];
            var sec = sections[i];
            if (sec == null) { o.Add(new(m, null, null, 0, 0, [], [], $"No profile reads as „{Label(m.Section)}”.")); continue; }
            var len = m.LineLength;
            if (len < 0.005) { o.Add(new(m, sec, null, 0, 0, [], [], "The line is shorter than 5 mm.")); continue; }
            var d = m.Dir;
            var n2 = d.Perp;
            var half = sec.Depth / 2;

            (List<(Vec2 Q, Vec2 N)> Planes, List<FrameCut> Cuts, double Ext) End(bool start)
            {
                var p = start ? m.A : m.B;
                var dIn = start ? d : -d;
                var dOut = -dIn;
                var joint = start ? m.StartJoint : m.EndJoint;
                var planes = new List<(Vec2 Q, Vec2 N)>();
                var cuts = new List<FrameCut>();
                var node = nodes.First(x => x.Ends.Contains((i, start)));
                if (joint != "square")
                {
                    var others = node.Ends.Where(x => x.Member != i).Select(x => (x.Member, Ends: true, x.Start))
                        .Concat(node.Passing.Select(j => (Member: j, Ends: false, Start: false)));
                    foreach (var (j, ends, jStart) in others)
                    {
                        var other = ms[j];
                        var face = joint == "butt" || (ends ? other.Rank > m.Rank : other.Rank >= m.Rank);
                        var bisect = !face && ends && other.Rank == m.Rank;
                        if (face)
                        {
                            if (sections[j] is not { } os || other.LineLength < 1e-9) continue;
                            var hd = other.Dir;
                            var cross = Vec2.Cross(hd, dIn);
                            // In line with the other: no face to butt against (square at the node).
                            if (Math.Abs(cross) < 1e-6) continue;
                            var side = Math.Sign(cross);
                            var hn = hd.Perp;
                            var q = other.A + hn * (other.Offset + side * os.Depth / 2);
                            var nrm = hn * side;
                            if (Vec2.Dot(dOut, nrm) >= -1e-9) continue;
                            planes.Add((q, nrm));
                            cuts.Add(new FrameCut("face", other.Key, Angle(nrm, d)));
                        }
                        else if (bisect)
                        {
                            var dj = jStart ? other.Dir : -other.Dir;
                            var nb = dIn - dj;
                            if (nb.Length < 1e-9) continue;
                            var nrm = nb.Normalized();
                            if (Vec2.Dot(dOut, nrm) >= -1e-9) continue;
                            planes.Add((p, nrm));
                            cuts.Add(new FrameCut("mitre", other.Key, Angle(nrm, d)));
                        }
                    }
                }
                // How far past the node the sweep must run for every plane to take its whole end off.
                var ext = 0.0;
                foreach (var (q, nrm) in planes)
                {
                    var along = -Vec2.Dot(dOut, nrm);
                    var across = Math.Max(Vec2.Dot(n2, nrm) * (m.Offset + half), Vec2.Dot(n2, nrm) * (m.Offset - half));
                    var t = (Vec2.Dot(p - q, nrm) + across) / along;
                    ext = Math.Max(ext, t);
                }
                return (planes, cuts, planes.Count > 0 ? Math.Min(ext + 0.001, 1000) : 0);
            }

            var (sp, sc, se) = End(true);
            var (ep, ec, ee) = End(false);
            var s0 = m.A - d * se + n2 * m.Offset;
            var ring = sec.Outline().Select(q => { var at = s0 + n2 * q.Y; return new Vec3(at.X, at.Y, q.X); }).ToList();
            var sweep = new Vec3(d.X, d.Y, 0) * (len + se + ee);
            var keep = sp.Concat(ep).Select(x => (new Vec3(x.Q.X, x.Q.Y, 0), new Vec3(x.N.X, x.N.Y, 0))).ToList();
            var body = Prism.ExtrudeClipped(ring, sweep, keep, "member");
            if (body == null) { o.Add(new(m, sec, null, 0, 0, sc, ec, "Its cuts leave nothing of it: its line is shorter than the members it meets.")); continue; }
            var along = body.Vertices.Select(v => v.X * d.X + v.Y * d.Y).ToList();
            var length = along.Max() - along.Min();
            // A hollow section is drawn full and measured hollow (its area over its outline's).
            var outline = Math.Abs(Polygon2.SignedArea(sec.Outline()));
            var ratio = outline > 1e-12 ? sec.Area / outline : 1;
            o.Add(new(m, sec, body, length, Measure.Volume(body) * ratio, sc, ec, null));
        }
        return o;
    }

    /// <summary>How far a cut's plane (its normal in the frame's plane) turns from square to a member along <paramref name="d"/>, degrees.</summary>
    static double Angle(Vec2 normal, Vec2 d)
    {
        var deg = Math.Acos(Math.Clamp(Math.Abs(Vec2.Dot(normal.Normalized(), d)), 0, 1)) * 180 / Math.PI;
        return deg < 1e-6 ? 0 : Math.Round(deg, 6);
    }

    // ------------------------------------------------------------ roles from the lines' shape

    /// <summary>
    /// Each line's role from where it lies (decision 3263): on the outline (the convex hull of the ends), a bottom chord where the
    /// outside is below, a top chord where it is above, a post where it is to a side; inside, a post when it stands upright, else a web.
    /// </summary>
    public static string[] RolesOf(IReadOnlyList<(Vec2 A, Vec2 B)> lines)
    {
        var hull = Hull([.. lines.SelectMany(l => new[] { l.A, l.B })]);
        var roles = new string[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            var (a, b) = lines[i];
            var d = (b - a).Normalized();
            string? role = null;
            for (var k = 0; k < hull.Count && hull.Count >= 3 && role == null; k++)
            {
                var (h0, h1) = (hull[k], hull[(k + 1) % hull.Count]);
                var hl = (h1 - h0).Length;
                if (hl < 1e-9) continue;
                var hd = (h1 - h0) * (1 / hl);
                bool On(Vec2 p) => Math.Abs(Vec2.Cross(hd, p - h0)) <= NodeTolerance && Vec2.Dot(p - h0, hd) is var t && t >= -NodeTolerance && t <= hl + NodeTolerance;
                if (!On(a) || !On(b)) continue;
                var outward = new Vec2(hd.Y, -hd.X);
                role = outward.Y < -0.3 ? "bottomChord" : outward.Y > 0.3 ? "topChord" : "post";
            }
            roles[i] = role ?? (Math.Abs(d.X) < Math.Sin(Math.PI / 180) ? "post" : "web");
        }
        return roles;
    }

    /// <summary>The convex hull, anticlockwise (Andrew's monotone chain), without points along its edges.</summary>
    static List<Vec2> Hull(List<Vec2> pts)
    {
        var p = pts.Distinct().OrderBy(x => x.X).ThenBy(x => x.Y).ToList();
        if (p.Count < 3) return p;
        List<Vec2> Chain(IEnumerable<Vec2> seq)
        {
            var h = new List<Vec2>();
            foreach (var q in seq)
            {
                while (h.Count >= 2 && Vec2.Cross(h[^1] - h[^2], q - h[^2]) <= 1e-12) h.RemoveAt(h.Count - 1);
                h.Add(q);
            }
            h.RemoveAt(h.Count - 1);
            return h;
        }
        return [.. Chain(p), .. Chain(Enumerable.Reverse(p))];
    }
}
