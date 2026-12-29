using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A dome's settings (docs/plan-studio-domes.md §6): the type's (the system: tessellation, planarity, members, nodes, panels and
/// the fill rule) under the element's own (its shell and size, its entrance, the cells picked), each with a default.
/// </summary>
public sealed record DomeSpec
{
    public static readonly string[] Planarizers = ["tangent", "iterative", "none"];
    public static readonly string[] Fills = ["all", "alternate", "random", "height", "orientation"];
    public static readonly string[] PanelKinds = ["glass", "opaque", "open", "vent"];
    public static readonly string[] Sections = ["tube", "rect", "library"];
    public static readonly string[] NodeKinds = ["sphere", "plate", "none"];

    /// <summary>What the element keeps of its own; every other setting is its type's.</summary>
    public static readonly string[] InstanceKeys = ["shell", "span", "spanY", "rise", "entranceWidth", "entranceHeight", "entranceAzimuth", "cells"];
    public static readonly string[] TypeKeys =
    [
        "tessellation", "frequency", "meridians", "rings", "cellCount", "seed", "relax", "gradient", "cellSize", "planarize", "tolerance", "closeness", "offset",
        "memberSection", "memberWidth", "memberDepth", "memberDiameter", "memberWall", "memberProfile", "memberMaterial", "node", "nodeSize",
        "panelThickness", "panelInset", "glassMaterial", "opaqueMaterial", "markOffPlane", "ventOpen",
        "fill", "fillKind", "fillOther", "fillShare", "fillSeed", "fillHeight", "fillAzimuth", "fillSpread",
    ];

    public string Shell { get; init; } = "hemisphere";
    public double Span { get; init; } = 10;
    public double SpanY { get; init; }
    public double Rise { get; init; } = 3.5;
    public double EntranceWidth { get; init; }
    public double EntranceHeight { get; init; } = 2.4;
    public double EntranceAzimuth { get; init; } = 180;
    public IReadOnlyDictionary<string, string> Cells { get; init; } = new Dictionary<string, string>();

    public string Tessellation { get; init; } = "geodesic";
    public int Frequency { get; init; } = 3;
    public int Meridians { get; init; } = 16;
    public int Rings { get; init; } = 6;
    public int CellCount { get; init; } = 60;
    public int Seed { get; init; } = 1;
    public int Relax { get; init; } = 3;
    public double Gradient { get; init; }
    public double CellSize { get; init; } = 1.5;
    public string Planarize { get; init; } = "tangent";
    /// <summary>Planarity tolerance (mm).</summary>
    public double Tolerance { get; init; } = 1;
    public double Closeness { get; init; } = 0.2;
    /// <summary>Tangent cells: "balanced" (planes moved in so the polyhedron straddles the shell) or "tangent" (wholly outside it).</summary>
    public string Offset { get; init; } = "balanced";
    public string MemberSection { get; init; } = "tube";
    public double MemberWidth { get; init; } = 0.06;
    public double MemberDepth { get; init; } = 0.12;
    public double MemberDiameter { get; init; } = 0.0603;
    public double MemberWall { get; init; } = 0.004;
    public string? MemberProfile { get; init; }
    public string MemberMaterial { get; init; } = "Steel";
    public string Node { get; init; } = "sphere";
    public double NodeSize { get; init; } = 0.12;
    public double PanelThickness { get; init; } = 0.024;
    public double PanelInset { get; init; }
    public string GlassMaterial { get; init; } = "Glass";
    public string OpaqueMaterial { get; init; } = "Insulated panel";
    public bool MarkOffPlane { get; init; } = true;
    /// <summary>How far the vents stand open (degrees, 0 shut to 75): each turned out about its highest side, a top-hung sash.</summary>
    public double VentOpen { get; init; }
    public string Fill { get; init; } = "all";
    public string FillKind { get; init; } = "glass";
    public string FillOther { get; init; } = "opaque";
    public double FillShare { get; init; } = 30;
    public int FillSeed { get; init; } = 1;
    public double FillHeight { get; init; } = 1;
    public double FillAzimuth { get; init; }
    public double FillSpread { get; init; } = 45;

    /// <summary>The defaults, as the configurator starts from them (the catalogue <c>studio.dome</c>).</summary>
    public static JsonObject DefaultJson()
    {
        var d = new DomeSpec();
        return new JsonObject
        {
            ["shell"] = d.Shell, ["span"] = d.Span, ["rise"] = d.Rise, ["entranceWidth"] = d.EntranceWidth, ["entranceHeight"] = d.EntranceHeight, ["entranceAzimuth"] = d.EntranceAzimuth,
            ["tessellation"] = d.Tessellation, ["frequency"] = d.Frequency, ["meridians"] = d.Meridians, ["rings"] = d.Rings, ["cellCount"] = d.CellCount, ["seed"] = d.Seed,
            ["relax"] = d.Relax, ["gradient"] = d.Gradient, ["cellSize"] = d.CellSize, ["planarize"] = d.Planarize, ["tolerance"] = d.Tolerance, ["closeness"] = d.Closeness,
            ["offset"] = d.Offset, ["memberSection"] = d.MemberSection, ["memberWidth"] = d.MemberWidth, ["memberDepth"] = d.MemberDepth, ["memberDiameter"] = d.MemberDiameter,
            ["memberWall"] = d.MemberWall, ["memberMaterial"] = d.MemberMaterial, ["node"] = d.Node, ["nodeSize"] = d.NodeSize, ["panelThickness"] = d.PanelThickness,
            ["panelInset"] = d.PanelInset, ["glassMaterial"] = d.GlassMaterial, ["opaqueMaterial"] = d.OpaqueMaterial, ["markOffPlane"] = d.MarkOffPlane, ["ventOpen"] = d.VentOpen, ["fill"] = d.Fill,
            ["fillKind"] = d.FillKind, ["fillOther"] = d.FillOther, ["fillShare"] = d.FillShare, ["fillSeed"] = d.FillSeed, ["fillHeight"] = d.FillHeight,
            ["fillAzimuth"] = d.FillAzimuth, ["fillSpread"] = d.FillSpread,
            ["choices"] = new JsonObject
            {
                ["shell"] = Arr(DomeShell.Kinds), ["tessellation"] = Arr(DomeTessellation.Kinds), ["planarize"] = Arr(Planarizers), ["offset"] = Arr(["balanced", "tangent"]),
                ["memberSection"] = Arr(Sections), ["node"] = Arr(NodeKinds), ["fill"] = Arr(Fills), ["fillKind"] = Arr(PanelKinds), ["fillOther"] = Arr(PanelKinds),
            },
        };
        static JsonArray Arr(string[] a) => new([.. a.Select(x => (JsonNode)x)]);
    }

    /// <summary>The settings of <paramref name="type"/>'s spec under <paramref name="own"/> (either may be null).</summary>
    public static DomeSpec Read(JsonObject? type, JsonObject? own)
    {
        JsonNode? N(string k) => own?[k] ?? type?[k];
        double D(string k, double d) => Json.Number(N(k)) is { } v && double.IsFinite(v) ? v : d;
        int I(string k, int d) => Json.Number(N(k)) is { } v && double.IsFinite(v) ? (int)Math.Round(v) : d;
        string S(string k, string d, string[]? allowed = null) => N(k) is JsonValue v && v.TryGetValue<string>(out var s) && s.Length > 0 && (allowed == null || allowed.Contains(s)) ? s : d;
        bool B(string k, bool d) => N(k) is JsonValue v && v.TryGetValue<bool>(out var b) ? b : d;
        var d = new DomeSpec();
        var cells = new Dictionary<string, string>(StringComparer.Ordinal);
        if (own?["cells"] is JsonObject co)
            foreach (var (k, v) in co)
                if (v is JsonValue jv && jv.TryGetValue<string>(out var kind) && PanelKinds.Contains(kind)) cells[k] = kind;
        return new DomeSpec
        {
            Shell = S("shell", d.Shell, DomeShell.Kinds), Span = D("span", d.Span), SpanY = D("spanY", 0), Rise = D("rise", d.Rise),
            EntranceWidth = Math.Max(0, D("entranceWidth", 0)), EntranceHeight = D("entranceHeight", d.EntranceHeight), EntranceAzimuth = D("entranceAzimuth", d.EntranceAzimuth),
            Cells = cells,
            Tessellation = S("tessellation", d.Tessellation, DomeTessellation.Kinds), Frequency = Math.Clamp(I("frequency", d.Frequency), 1, 8),
            Meridians = Math.Clamp(I("meridians", d.Meridians), 3, 96), Rings = Math.Clamp(I("rings", d.Rings), 1, 48), CellCount = Math.Clamp(I("cellCount", d.CellCount), 4, 1500),
            Seed = I("seed", d.Seed), Relax = Math.Clamp(I("relax", d.Relax), 0, 50), Gradient = Math.Clamp(D("gradient", 0), -0.9, 0.9), CellSize = Math.Max(0.2, D("cellSize", d.CellSize)),
            Planarize = S("planarize", d.Planarize, Planarizers), Tolerance = Math.Max(0.001, D("tolerance", d.Tolerance)), Closeness = Math.Clamp(D("closeness", d.Closeness), 0, 1),
            Offset = S("offset", d.Offset, ["balanced", "tangent"]),
            MemberSection = S("memberSection", d.MemberSection, Sections), MemberWidth = Math.Max(0.005, D("memberWidth", d.MemberWidth)), MemberDepth = Math.Max(0.005, D("memberDepth", d.MemberDepth)),
            MemberDiameter = Math.Max(0.005, D("memberDiameter", d.MemberDiameter)), MemberWall = Math.Max(0, D("memberWall", d.MemberWall)),
            MemberProfile = N("memberProfile") is JsonValue pv && pv.TryGetValue<string>(out var prof) && prof.Length > 0 ? prof : null,
            MemberMaterial = S("memberMaterial", d.MemberMaterial), Node = S("node", d.Node, NodeKinds), NodeSize = Math.Max(0.01, D("nodeSize", d.NodeSize)),
            PanelThickness = Math.Max(0.002, D("panelThickness", d.PanelThickness)), PanelInset = D("panelInset", 0), GlassMaterial = S("glassMaterial", d.GlassMaterial),
            OpaqueMaterial = S("opaqueMaterial", d.OpaqueMaterial), MarkOffPlane = B("markOffPlane", true), VentOpen = Math.Clamp(D("ventOpen", 0), 0, 75),
            Fill = S("fill", d.Fill, Fills), FillKind = S("fillKind", d.FillKind, PanelKinds), FillOther = S("fillOther", d.FillOther, PanelKinds),
            FillShare = Math.Clamp(D("fillShare", d.FillShare), 0, 100), FillSeed = I("fillSeed", 1), FillHeight = D("fillHeight", d.FillHeight),
            FillAzimuth = D("fillAzimuth", 0), FillSpread = Math.Clamp(D("fillSpread", d.FillSpread), 0, 180),
        };
    }

    /// <summary>The spec's own key for the type (true) or the element (false); null: not a dome setting.</summary>
    public static bool? IsTypeKey(string key) => TypeKeys.Contains(key) ? true : InstanceKeys.Contains(key) ? false : null;
}

/// <summary>A cell as built: its corners (planar, or as they lie), its fill, how far off its plane it was before and is now (m).</summary>
public sealed record DomeBuiltCell(string Id, IReadOnlyList<Vec3> Corners, string Kind, bool Entrance, bool Overridden, double Before, double After, Vec3 Normal, double Area);

/// <summary>A member: the edge between two nodes, its cells, its length.</summary>
public sealed record DomeBuiltMember(string Key, int A, int B, double Length, bool OnBase);

/// <summary>
/// A dome as its settings build it, in its own frame (the base's middle at the origin, unturned): the net, each cell's fill and
/// planarity, its members and nodes, and the derived quantities (docs/plan-studio-domes.md §8). Worked out on every ask (kept a
/// moment by its settings), never stored.
/// </summary>
public sealed class DomeBuild
{
    public required DomeSpec Spec { get; init; }
    public DomeShell? Shell { get; init; }
    public DomeMesh Mesh { get; init; } = new();
    public List<DomeBuiltCell> Cells { get; } = [];
    public List<DomeBuiltMember> Members { get; } = [];
    public List<int> Nodes { get; } = [];
    public List<string> Problems { get; } = [];
    public List<string> Notes { get; } = [];
    public double PlanarityBefore { get; set; }
    public double PlanarityAfter { get; set; }
    public double ShellGap { get; set; }
    public int Iterations { get; set; }
    public string Method { get; set; } = "";

    static readonly LinkedList<(string Key, DomeBuild Build)> Kept = new();

    /// <summary>The dome <paramref name="spec"/> builds; <paramref name="northDeg"/> and <paramref name="turnDeg"/> only for the orientation fill.</summary>
    public static DomeBuild Of(DomeSpec spec, double northDeg = 0, double turnDeg = 0)
    {
        var key = spec + string.Join(",", spec.Cells.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => c.Key + "=" + c.Value)) + "|" + northDeg.ToString(CultureInfo.InvariantCulture) + "|" + turnDeg.ToString(CultureInfo.InvariantCulture);
        lock (Kept)
            for (var n = Kept.First; n != null; n = n.Next)
                if (n.Value.Key == key) { Kept.Remove(n); Kept.AddFirst(n); return n.Value.Build; }
        var b = Make(spec, northDeg, turnDeg);
        lock (Kept)
        {
            Kept.AddFirst((key, b));
            while (Kept.Count > 12) Kept.RemoveLast();
        }
        return b;
    }

    static DomeBuild Make(DomeSpec s, double northDeg, double turnDeg)
    {
        var (shell, problem) = DomeShell.Of(s.Shell, s.Span, s.SpanY > 0 ? s.SpanY : s.Span, s.Rise);
        if (shell == null)
        {
            var failed = new DomeBuild { Spec = s };
            failed.Problems.Add(problem!);
            return failed;
        }
        DomeMesh mesh;
        double before, after;
        string method;
        var tess = s.Tessellation;
        var iterations = 0;
        var notes = new List<string>();
        if (DomeTessellation.FromSeeds(tess))
        {
            var (seeds, ids) = tess switch
            {
                "goldberg" => DomeTessellation.GoldbergSeeds(shell, s.Frequency),
                "honeycomb" => DomeTessellation.HoneycombSeeds(shell, s.CellSize),
                _ => DomeTessellation.VoronoiSeeds(shell, s.CellCount, s.Seed, s.Relax, s.Gradient),
            };
            if (seeds.Count < 3)
            {
                var few = new DomeBuild { Spec = s, Shell = shell };
                few.Problems.Add("Too few cells for this dome: make the cells smaller or the dome larger.");
                return few;
            }
            var planar = DomeTessellation.Tangent(shell, seeds, ids, s.Offset == "balanced");
            var curved = DomeTessellation.OnShell(planar, shell);
            before = DomePlanarity.PerCell(curved).DefaultIfEmpty(0).Max();
            switch (s.Planarize)
            {
                case "none":
                    mesh = curved;
                    after = before;
                    method = "none";
                    break;
                case "iterative":
                {
                    mesh = curved;
                    var r = DomePlanarizer.Run(mesh, shell, s.Tolerance / 1000, s.Closeness);
                    (after, iterations, method) = (r.After, r.Iterations, "iterative");
                    break;
                }
                default:
                    mesh = planar;
                    after = DomePlanarity.PerCell(planar).DefaultIfEmpty(0).Max();
                    method = "tangent";
                    break;
            }
        }
        else
        {
            mesh = tess == "geodesic" ? DomeTessellation.Geodesic(shell, s.Frequency) : DomeTessellation.Rings(shell, tess, s.Meridians, s.Rings);
            before = DomePlanarity.PerCell(mesh).DefaultIfEmpty(0).Max();
            if (DomeTessellation.Triangles(tess))
            {
                (after, method) = (0, "triangles");
                notes.Add("Every cell is a triangle: planar whatever is done.");
            }
            else if (s.Planarize == "none" || before <= s.Tolerance / 1000)
            {
                (after, method) = (before, before <= s.Tolerance / 1000 ? "planar" : "none");
                if (before <= s.Tolerance / 1000 && s.Planarize != "none") notes.Add("Every cell is planar already (quads between rings and meridians are, on a sphere and on an ellipsoid alike).");
            }
            else
            {
                if (s.Planarize == "tangent") notes.Add("Tangent planes make cells of seeds; this net is planarized by the iterative method.");
                var r = DomePlanarizer.Run(mesh, shell, s.Tolerance / 1000, s.Closeness);
                (after, iterations, method) = (r.After, r.Iterations, "iterative");
            }
        }
        var b = new DomeBuild
        {
            Spec = s, Shell = shell, Mesh = mesh, PlanarityBefore = before, PlanarityAfter = after, ShellGap = DomePlanarity.ShellGap(mesh, shell),
            Iterations = iterations, Method = method,
        };
        b.Notes.AddRange(notes);
        if (method == "iterative" && after > s.Tolerance / 1000) b.Problems.Add($"The planarizer stopped at {after * 1000:0.##} mm, over the {s.Tolerance:0.##} mm asked: raise the tolerance or lower the closeness.");
        b.Fill(northDeg, turnDeg);
        return b;
    }

    /// <summary>Each cell's fill: a picked cell's own, an entrance's open, else the type's rule; then the members and nodes left.</summary>
    void Fill(double northDeg, double turnDeg)
    {
        var s = Spec;
        var th = northDeg * Math.PI / 180;
        var turn = turnDeg * Math.PI / 180;
        // Compass directions in the dome's frame (unturned): north and east in plan, turned back by the dome's turn.
        Vec2 Local(Vec2 w) => new(w.X * Math.Cos(-turn) - w.Y * Math.Sin(-turn), w.X * Math.Sin(-turn) + w.Y * Math.Cos(-turn));
        var north = Local(new Vec2(-Math.Sin(th), Math.Cos(th)));
        var east = Local(new Vec2(Math.Cos(th), Math.Sin(th)));
        Vec2 Compass(double az) => north * Math.Cos(az * Math.PI / 180) + east * Math.Sin(az * Math.PI / 180);
        var door = Compass(s.EntranceAzimuth);
        var tol = s.Tolerance / 1000;
        for (var i = 0; i < Mesh.Cells.Count; i++)
        {
            var c = Mesh.Cells[i];
            var pts = Mesh.Corners(c);
            var nw = VecMath.NewellNormal(pts);
            var area = nw.Length;
            var normal = nw.Length > 1e-15 ? nw.Normalized() : Vec3.UnitZ;
            var centre = DomeTessellation.Centroid(pts);
            var entrance = s.EntranceWidth > 0 && Vec2.Dot(centre.Xy, door) > 0 && Math.Abs(Vec2.Cross(door, centre.Xy)) < s.EntranceWidth / 2 && centre.Z < s.EntranceHeight;
            string kind;
            var overridden = s.Cells.TryGetValue(c.Id, out var own);
            if (overridden) kind = own!;
            else if (entrance) kind = "open";
            else kind = s.Fill switch
            {
                "alternate" => i % 2 == 0 ? s.FillKind : s.FillOther,
                "random" => DomeRandom.Hash(c.Id, s.FillSeed) * 100 < s.FillShare ? s.FillOther : s.FillKind,
                "height" => centre.Z < s.FillHeight ? s.FillOther : s.FillKind,
                "orientation" => Facing(normal) ? s.FillOther : s.FillKind,
                _ => s.FillKind,
            };
            Cells.Add(new DomeBuiltCell(c.Id, pts, kind, entrance, overridden, 0, DomePlanarity.Deviation(pts), normal, area));
        }
        // Each cell's planarity before: as it lay on the shell (tangent cells), unknown cell by cell once the planarizer moved the nodes.
        var before = DomePlanarity.PerCell(Method == "tangent" ? DomeTessellation.OnShell(Mesh, Shell!) : Mesh);
        for (var i = 0; i < Cells.Count; i++) Cells[i] = Cells[i] with { Before = Method == "iterative" ? double.NaN : before[i] };

        // The members: every edge, but those an entrance leaves open (every cell beside it is the entrance's).
        var used = new HashSet<int>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (a, bn, cells) in Mesh.Edges())
        {
            if (cells.All(ci => Cells[ci].Entrance && !Cells[ci].Overridden)) continue;
            var ids = cells.Select(ci => Mesh.Cells[ci].Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var key = ids.Count == 1 ? $"{ids[0]}|{(Mesh.OnBase(a) && Mesh.OnBase(bn) ? "base" : "edge")}" : string.Join("|", ids);
            var unique = key;
            for (var k = 2; !keys.Add(unique); k++) unique = $"{key}#{k}";
            Members.Add(new DomeBuiltMember(unique, a, bn, (Mesh.Nodes[a] - Mesh.Nodes[bn]).Length, Mesh.OnBase(a) && Mesh.OnBase(bn)));
            used.Add(a);
            used.Add(bn);
        }
        Nodes.AddRange(used.OrderBy(x => x));
        if (Cells.Any(c => c.After > tol) && Method != "triangles") Notes.Add($"{Cells.Count(c => c.After > tol)} cells are off their plane by more than {s.Tolerance:0.##} mm.");

        bool Facing(Vec3 n)
        {
            if (Math.Abs(n.Z) > 0.97) return false;
            var h = new Vec2(n.X, n.Y).Normalized();
            var target = Compass(s.FillAzimuth);
            var angle = Math.Acos(Math.Clamp(Vec2.Dot(h, target), -1, 1)) * 180 / Math.PI;
            return angle <= s.FillSpread;
        }
    }

    // ------------------------------------------------------------ measures

    public int Count(string kind) => Cells.Count(c => c.Kind == kind);
    public double Area(string kind) => Cells.Where(c => c.Kind == kind).Sum(c => c.Area);
    public double MemberLength => Members.Sum(m => m.Length);
    public double SurfaceArea => Cells.Sum(c => c.Area);

    /// <summary>What the dome stands on: the convex hull of its nodes in plan.</summary>
    public double Footprint => Mesh.Nodes.Count < 3 ? 0 : Math.Abs(Polygon2.SignedArea(Polygon2.ConvexHull(Mesh.Nodes.Select(p => p.Xy))));

    /// <summary>What it encloses: the cells' fans against the base's middle (the base plane holds the origin, so it adds nothing).</summary>
    public double Volume => Math.Abs(Cells.Sum(c =>
    {
        var v = 0.0;
        for (var i = 1; i + 1 < c.Corners.Count; i++) v += Vec3.Dot(c.Corners[0], Vec3.Cross(c.Corners[i], c.Corners[i + 1])) / 6;
        return v;
    }));

    /// <summary>How many members meet at each node, by count: valence → nodes.</summary>
    public SortedDictionary<int, int> Valences()
    {
        var count = new Dictionary<int, int>();
        foreach (var m in Members) { count[m.A] = count.GetValueOrDefault(m.A) + 1; count[m.B] = count.GetValueOrDefault(m.B) + 1; }
        var o = new SortedDictionary<int, int>();
        foreach (var v in count.Values) o[v] = o.GetValueOrDefault(v) + 1;
        return o;
    }

    /// <summary>
    /// How many different panels there are to cut (a fabrication measure): cells with a panel compared by their sides and corners
    /// (to the millimetre and the tenth of a degree), whichever corner they start from and either way round.
    /// </summary>
    public int DistinctPanels() => Cells.Where(c => c.Kind is "glass" or "opaque" or "vent").Select(c => ShapeKey(c.Corners)).Distinct().Count();

    public static string ShapeKey(IReadOnlyList<Vec3> pts)
    {
        var n = pts.Count;
        var sides = Enumerable.Range(0, n).Select(i => Math.Round((pts[(i + 1) % n] - pts[i]).Length * 1000)).ToArray();
        var angles = Enumerable.Range(0, n).Select(i =>
        {
            var (a, b) = ((pts[(i + n - 1) % n] - pts[i]).Normalized(), (pts[(i + 1) % n] - pts[i]).Normalized());
            return Math.Round(Math.Acos(Math.Clamp(Vec3.Dot(a, b), -1, 1)) * 1800 / Math.PI);
        }).ToArray();
        string Seq(int start, int dir) => string.Join(",", Enumerable.Range(0, n).Select(k =>
        {
            var i = ((start + dir * k) % n + n) % n;
            var side = dir > 0 ? sides[i] : sides[(i - 1 + n) % n];
            return $"{angles[i]}/{side}";
        }));
        return Enumerable.Range(0, n).SelectMany(i => new[] { Seq(i, 1), Seq(i, -1) }).Min(StringComparer.Ordinal)!;
    }

    /// <summary>The member's section rings in its own (across, up) plane, centred: the outer first, then its holes.</summary>
    public List<List<Vec2>> Section()
    {
        var s = Spec;
        switch (s.MemberSection)
        {
            case "rect":
            {
                var (w, d) = (s.MemberWidth / 2, s.MemberDepth / 2);
                return [[new(-w, -d), new(w, -d), new(w, d), new(-w, d)]];
            }
            case "library" when s.MemberProfile != null && Lapin.Platform.ProfileLibraries.BuiltInProfiles.All.FirstOrDefault(p => string.Equals(p.Name, s.MemberProfile, StringComparison.OrdinalIgnoreCase)) is { } prof:
            {
                var rings = prof.Outline().Select(r => r.ToList()).Where(r => r.Count >= 3).OrderByDescending(r => Math.Abs(Polygon2.SignedArea(r))).ToList();
                if (rings.Count == 0) break;
                var (x0, x1, y0, y1) = (rings[0].Min(p => p.X), rings[0].Max(p => p.X), rings[0].Min(p => p.Y), rings[0].Max(p => p.Y));
                var mid = new Vec2((x0 + x1) / 2, (y0 + y1) / 2);
                return rings.Select(r => r.Select(p => p - mid).ToList()).ToList();
            }
        }
        var r0 = s.MemberDiameter / 2;
        var outer = Chords.Ring(new Vec2(0, 0), r0);
        var wall = Math.Min(s.MemberWall, r0 * 0.95);
        return wall > 0 && wall < r0 ? [outer, Chords.Ring(new Vec2(0, 0), r0 - wall)] : [outer];
    }

    /// <summary>Half the member's width across the shell (what a panel stays clear of).</summary>
    public double MemberHalfWidth
    {
        get
        {
            var outer = Section()[0];
            return (outer.Max(p => p.X) - outer.Min(p => p.X)) / 2;
        }
    }

    public string SectionName => Spec.MemberSection switch
    {
        "rect" => $"{Spec.MemberWidth * 1000:0.#}×{Spec.MemberDepth * 1000:0.#}",
        "library" when Spec.MemberProfile != null => Spec.MemberProfile,
        _ => Spec.MemberWall > 0 ? $"Ø{Spec.MemberDiameter * 1000:0.#}×{Spec.MemberWall * 1000:0.#}" : $"Ø{Spec.MemberDiameter * 1000:0.#}",
    };

    /// <summary>The report the configurator shows (and the tests read): counts, areas, lengths, planarity, distinct panels, problems.</summary>
    public JsonObject Report()
    {
        var o = new JsonObject
        {
            ["problems"] = new JsonArray([.. Problems.Select(p => (JsonNode)p)]),
            ["notes"] = new JsonArray([.. Notes.Select(p => (JsonNode)p)]),
        };
        if (Shell == null) return o;
        static double R(double v, int d = 3) => Math.Round(v, d);
        o["method"] = Method;
        o["cells"] = Cells.Count;
        o["byKind"] = new JsonObject { ["glass"] = Count("glass"), ["opaque"] = Count("opaque"), ["open"] = Count("open"), ["vent"] = Count("vent") };
        o["glassArea"] = R(Area("glass") + Area("vent"));
        o["opaqueArea"] = R(Area("opaque"));
        o["members"] = Members.Count;
        o["memberLength"] = R(MemberLength);
        o["section"] = SectionName;
        o["nodes"] = Nodes.Count;
        o["valences"] = new JsonObject(Valences().Select(kv => KeyValuePair.Create(kv.Key.ToString(CultureInfo.InvariantCulture), (JsonNode?)kv.Value)));
        o["distinctPanels"] = DistinctPanels();
        o["footprint"] = R(Footprint);
        o["surfaceArea"] = R(SurfaceArea);
        o["volume"] = R(Volume);
        o["planarityBefore"] = R(PlanarityBefore * 1000, 4);
        o["planarityAfter"] = R(PlanarityAfter * 1000, 4);
        o["shellGap"] = R(ShellGap * 1000, 2);
        o["iterations"] = Iterations;
        o["tolerance"] = Spec.Tolerance;
        o["offPlane"] = new JsonArray([.. Cells.Where(c => c.After > Spec.Tolerance / 1000).Select(c => (JsonNode)c.Id)]);
        o["rise"] = R(Shell.Rise);
        return o;
    }
}
