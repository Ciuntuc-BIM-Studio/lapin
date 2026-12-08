using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.ProfileLibraries;

namespace Lapin.Architecture;

/// <summary>
/// Where a grid division begins or ends (forum topic 401, decision 1253): an offset <see cref="At"/> from the direction's first
/// edge (<c>start</c>; up, the base), its <c>middle</c> (signed, plus towards the end or the top) or its last edge (<c>end</c>; up,
/// the top). A division that ends 3 m from the end keeps its 3 m when the wall grows.
/// </summary>
public readonly record struct DivisionEnd(string From, double At)
{
    /// <summary>Its place from the first edge in an extent.</summary>
    public double In(double extent) => From == "middle" ? extent / 2 + At : From == "end" ? extent - At : At;

    /// <summary>Read from its JSON (<c>{from, at}</c>; up, <c>base</c> and <c>top</c> are the start and the end); null: none.</summary>
    public static DivisionEnd? Read(JsonNode? n)
    {
        if (n is not JsonObject o || Json.Number(o["at"]) is not { } at || !double.IsFinite(at)) return null;
        var from = (string?)o["from"] switch { "middle" => "middle", "end" or "top" => "end", _ => "start" };
        return new DivisionEnd(from, at);
    }

    public JsonObject ToJson() => new() { ["from"] = From, ["at"] = Math.Round(At, 6) };
}

/// <summary>A line a further grid division lays (decision 1253): its label (<c>b.2</c>; its ends <c>b.s</c>, <c>b.e</c>), its place, whether it is the division's end, the division's name.</summary>
public readonly record struct DivisionLine(string Label, double At, bool Boundary, string Division);

/// <summary>How one direction of a curtain wall's grid divides it: a count of equal bays, a fixed spacing (the rest at the start, the end or split), a widest spacing (equal bays no wider), or explicit offsets.</summary>
/// <para>
/// Named divisions (forum topic 401, decision 1253, docs/plan-curtain-systems.md "Rule-based grid divisions"): this grid is the first
/// division; <see cref="More"/> holds the further ones, each a grid of its own with its <see cref="Id"/> (<c>b</c>, <c>c</c>…), its
/// <see cref="Name"/>, and where it begins and ends (<see cref="Start"/>, <see cref="End"/>; none: the whole extent), so a set of lines
/// may cover part of the wall only. The first division's lines keep their labels (1 … n), every further one's are its id and their
/// place in it (<c>b.1</c>…), its ends <c>b.s</c> and <c>b.e</c> (the first's <c>s</c> and <c>e</c>): adding, removing or changing
/// one division never renames another's lines. A line within a member's width of an earlier division's waits and is said.
/// <see cref="Member"/>: the section a further division's mullions or transoms take (D4); none: the type's. A grid with no further
/// division and no start or end is today's, its JSON unchanged.
/// </para>
public sealed record CurtainGrid(string Mode, int Count = 1, double Spacing = 1.5, string Justify = "center", IReadOnlyList<double>? Offsets = null,
    string? Id = null, string? Name = null, DivisionEnd? Start = null, DivisionEnd? End = null, IReadOnlyList<CurtainGrid>? More = null, CurtainSection? Member = null)
{
    public static readonly string[] Modes = ["count", "spacing", "max", "offsets"];

    /// <summary>Whether it is one division over the whole extent, as every curtain wall type was before decision 1253.</summary>
    public bool Plainly => Start == null && End == null && (More?.Count ?? 0) == 0;

    /// <summary>The further divisions (none: an empty list).</summary>
    public IReadOnlyList<CurtainGrid> Further => More ?? [];

    /// <summary>The stretch the division covers in an extent, from the first edge, clamped to it.</summary>
    public (double S, double E) Range(double extent) =>
        (Math.Clamp(Start?.In(extent) ?? 0, 0, extent), Math.Clamp(End?.In(extent) ?? extent, 0, extent));

    /// <summary>The grid lines inside an extent (0 and the extent left out), ascending; a division with a start or an end lays them over its stretch only.</summary>
    public List<double> Lines(double extent)
    {
        if (Start == null && End == null) return RuleLines(extent);
        var (s, e) = Range(extent);
        if (e - s < 1e-6) return [];
        return RuleLines(e - s).Select(x => s + x).Where(x => x > 1e-6 && x < extent - 1e-6).ToList();
    }

    /// <summary>The lines its rule lays over a stretch <paramref name="extent"/> long, from its start.</summary>
    List<double> RuleLines(double extent)
    {
        const double eps = 1e-6;
        var o = new List<double>();
        switch (Mode)
        {
            case "count":
                for (var i = 1; i < Math.Max(1, Count); i++) o.Add(extent * i / Math.Max(1, Count));
                break;
            case "spacing":
            {
                var s = Math.Max(Spacing, 0.05);
                var n = (int)Math.Floor(extent / s + 1e-9);
                var rest = extent - n * s;
                var first = Justify == "start" ? rest : Justify == "end" ? 0 : rest / 2;
                for (var i = 0; i <= n; i++) o.Add(first + i * s);
                break;
            }
            case "offsets":
                o.AddRange(Offsets ?? []);
                break;
            default:   // max
            {
                var n = Math.Max(1, (int)Math.Ceiling(extent / Math.Max(Spacing, 0.05) - 1e-9));
                for (var i = 1; i < n; i++) o.Add(extent * i / n);
                break;
            }
        }
        var inside = o.Where(x => double.IsFinite(x) && x > eps && x < extent - eps).Order().ToList();
        return inside.Where((x, i) => i == 0 || x - inside[i - 1] > eps).ToList();
    }

    /// <summary>
    /// The lines besides the first division's own (1 … n), in the order they are laid: the first division's ends when it has a start
    /// or an end inside the extent (<c>s</c>, <c>e</c>), then each further division's ends and its lines. Empty for a plain grid.
    /// </summary>
    public List<DivisionLine> DivisionLines(double extent)
    {
        var o = new List<DivisionLine>();
        if (Plainly) return o;
        void Ends(CurtainGrid d, string prefix, string name)
        {
            if (d.Start == null && d.End == null) return;
            var (s, e) = d.Range(extent);
            if (e - s < 1e-6) return;
            if (s > 1e-6 && s < extent - 1e-6) o.Add(new DivisionLine(prefix + "s", s, true, name));
            if (e > 1e-6 && e < extent - 1e-6) o.Add(new DivisionLine(prefix + "e", e, true, name));
        }
        Ends(this, "", Name ?? "1");
        foreach (var d in Further)
        {
            var name = d.Name ?? d.Id!;
            Ends(d, d.Id + ".", name);
            var k = 0;
            foreach (var x in d.Lines(extent)) o.Add(new DivisionLine($"{d.Id}.{++k}", x, false, name));
        }
        return o;
    }

    /// <summary>The further division a line label belongs to (<c>b.2</c>, <c>b.s</c>: <c>b</c>); null for the first division's lines, an added line or a bend.</summary>
    public static string? DivisionOf(string label) => label.Split('.') is [var id, _] && id.Length > 0 && char.IsAsciiLetterLower(id[0]) ? id : null;

    /// <summary>The ids a further division may take, in the order they are given: b to z (a is the added lines', s and e the first division's ends).</summary>
    static readonly string[] Ids = "bcdfghijklmnopqrtuvwxyz".Select(c => c.ToString()).ToArray();

    public static CurtainGrid From(JsonNode? n, CurtainGrid fallback)
    {
        if (n is not JsonObject o) return fallback;
        var first = One(o, fallback);
        if (o["divisions"] is not JsonArray more || more.Count == 0) return first;
        var list = new List<CurtainGrid>();
        var taken = more.Select(x => (string?)x?["id"]).OfType<string>().ToHashSet();
        foreach (var x in more)
        {
            if (x is not JsonObject d) continue;
            var g = One(d, new CurtainGrid("max", Spacing: 1.5));
            var id = (string?)d["id"] is { } given && Ids.Contains(given) && list.All(l => l.Id != given) ? given : Ids.FirstOrDefault(c => !taken.Contains(c) && list.All(l => l.Id != c));
            if (id == null) continue;
            taken.Add(id);
            list.Add(g with { Id = id });
        }
        return list.Count > 0 ? first with { More = list } : first;
    }

    /// <summary>One division from its JSON, without its further ones.</summary>
    static CurtainGrid One(JsonObject o, CurtainGrid fallback)
    {
        var mode = (string?)o["mode"] is { } m && Modes.Contains(m) ? m : fallback.Mode;
        var offsets = (o["offsets"] as JsonArray)?.Select(x => Json.Number(x)).OfType<double>().ToList();
        var name = (string?)o["name"] is { } nm && nm.Trim().Length > 0 ? nm.Trim() : null;
        CurtainSection? member = o["member"] is JsonObject mo && Json.Number(mo["width"]) is > 0 and var mw && Json.Number(mo["depth"]) is > 0 and var md
            ? new CurtainSection(mw, md, mo["profile"] as JsonObject is { } p ? (JsonObject)p.DeepClone() : null) : null;
        return new CurtainGrid(mode, (int)(Json.Number(o["count"]) ?? fallback.Count), Json.Number(o["spacing"]) ?? fallback.Spacing,
            (string?)o["justify"] is "start" or "center" or "end" ? (string)o["justify"]! : fallback.Justify, offsets ?? fallback.Offsets,
            null, name, DivisionEnd.Read(o["start"]), DivisionEnd.Read(o["end"]), null, member);
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["mode"] = Mode };
        switch (Mode)
        {
            case "count": o["count"] = Count; break;
            case "spacing": o["spacing"] = Spacing; o["justify"] = Justify; break;
            case "offsets": o["offsets"] = new JsonArray((Offsets ?? []).Select(x => (JsonNode)x).ToArray()); break;
            default: o["spacing"] = Spacing; break;
        }
        if (Id != null) o["id"] = Id;
        if (Name != null) o["name"] = Name;
        if (Start is { } s) o["start"] = s.ToJson();
        if (End is { } e) o["end"] = e.ToJson();
        if (Member is { } mb)
        {
            var mj = new JsonObject { ["width"] = mb.Width, ["depth"] = mb.Depth };
            if (mb.Profile != null) mj["profile"] = mb.Profile.DeepClone();
            o["member"] = mj;
        }
        if (Further.Count > 0) o["divisions"] = new JsonArray(Further.Select(d => (JsonNode)d.ToJson()).ToArray());
        return o;
    }

    /// <summary>Why the divisions cannot be laid (null: they can).</summary>
    public string? Problem()
    {
        foreach (var d in Further.Prepend(this))
        {
            if (d.Mode == "count" && d.Count is < 1 or > 200) return "A grid divides into 1 to 200 bays.";
            if (d.Mode is "spacing" or "max" && d.Spacing < 0.1) return "A grid's spacing is at least 100 mm.";
            if (d.Start is { } s && d.End is { } e && s.From == e.From && e.From != "end" && e.At <= s.At) return "A division ends after it begins.";
            if (d.Start is { } s2 && d.End is { } e2 && s2.From == "end" && e2.From == "end" && e2.At >= s2.At) return "A division ends after it begins.";
        }
        if (Further.Count > 20) return "A direction holds at most 21 divisions.";
        return null;
    }
}

/// <summary>
/// A member's section: in the wall's plane across the member (width), and across the wall (depth), metres; <see cref="Profile"/>,
/// the library profile it was made of (a section's JSON, decision 417): its body takes that profile's real outline, its x across
/// the member, its y out of the building; its width and depth are then the profile's.
/// </summary>
/// <para>
/// <see cref="Offset"/> (decision 979): a plain member's centre across the wall, + out of the building (Archicad's frames stand off the
/// panels' plane); <see cref="Engage"/>: how far the panels run into it (Archicad's panel connection hole). Both 0: as before.
/// </para>
/// <para>
/// <see cref="Outside"/> (decision 1094): how far an edge member stands out past the wall's extent, in the wall's plane (Revit's storefront
/// sill and head, 88 mm under the base and over the top); 0: wholly inside, as before. Read only for the bottom and top members (<see cref="CurtainSpec.EdgeRails"/>).
/// </para>
public readonly record struct CurtainSection(double Width, double Depth, JsonObject? Profile = null, MemberPlace? Place = null, double Offset = 0, double Engage = 0, double Outside = 0);

/// <summary>
/// How a member's profile sits on its member (report #128): turned (degrees, counter-clockwise, in the profile's own x across the
/// member and y out of the building), mirrored across x first, aligned (<c>Across</c>: front, center or back, the profile's outer
/// or inner face on the member's axis plane; <c>Along</c>: start, center or end, its edge on the member's line) and moved
/// (<c>Dx</c> across the member, <c>Dy</c> out of the building, metres). A type holds one for its mullions and one for its
/// transoms; a curtain wall holds its own for chosen members (<c>memberStyles</c>), over the type's.
/// </summary>
public sealed record MemberPlace(double Rotate = 0, bool Mirror = false, string Across = "center", string Along = "center", double Dx = 0, double Dy = 0)
{
    public static readonly string[] AcrossModes = ["front", "center", "back"], AlongModes = ["start", "center", "end"];

    public bool IsDefault => Math.Abs(Rotate) < 1e-9 && !Mirror && Across == "center" && Along == "center" && Math.Abs(Dx) < 1e-9 && Math.Abs(Dy) < 1e-9;

    /// <summary>A place from its JSON; what it does not say is <paramref name="fallback"/>'s.</summary>
    public static MemberPlace From(JsonNode? n, MemberPlace? fallback = null)
    {
        var f = fallback ?? new MemberPlace();
        if (n is not JsonObject o) return f;
        return new MemberPlace(
            Json.Number(o["rotate"]) is { } r && double.IsFinite(r) ? ((r % 360) + 360) % 360 : f.Rotate,
            o["mirror"] is JsonValue m && m.TryGetValue<bool>(out var mirror) ? mirror : f.Mirror,
            (string?)o["across"] is { } a && AcrossModes.Contains(a) ? a : f.Across,
            (string?)o["along"] is { } l && AlongModes.Contains(l) ? l : f.Along,
            Json.Number(o["dx"]) is { } dx && double.IsFinite(dx) ? dx : f.Dx,
            Json.Number(o["dy"]) is { } dy && double.IsFinite(dy) ? dy : f.Dy);
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        if (Math.Abs(Rotate) > 1e-9) o["rotate"] = Math.Round(Rotate, 6);
        if (Mirror) o["mirror"] = true;
        if (Across != "center") o["across"] = Across;
        if (Along != "center") o["along"] = Along;
        if (Math.Abs(Dx) > 1e-9) o["dx"] = Math.Round(Dx, 6);
        if (Math.Abs(Dy) > 1e-9) o["dy"] = Math.Round(Dy, 6);
        return o;
    }

    /// <summary>The bodies of a profile as this place leaves them: mirrored, turned, aligned by their box, moved.</summary>
    public IReadOnlyList<MemberOutline> Apply(IReadOnlyList<MemberOutline> bodies)
    {
        if (IsDefault || bodies.Count == 0) return bodies;
        var (c, s) = (Math.Cos(Rotate * Math.PI / 180), Math.Sin(Rotate * Math.PI / 180));
        Vec2 T(Vec2 p) { var x = Mirror ? -p.X : p.X; return new Vec2(x * c - p.Y * s, x * s + p.Y * c); }
        IReadOnlyList<Vec2> Ring(IReadOnlyList<Vec2> r) => Mirror ? r.Select(T).Reverse().ToList() : r.Select(T).ToList();
        var turned = bodies.Select(b => new MemberOutline(Ring(b.Outer), b.Holes.Select(Ring).ToList())).ToList();
        var all = turned.SelectMany(b => b.Outer).ToList();
        var (minX, maxX, minY, maxY) = (all.Min(p => p.X), all.Max(p => p.X), all.Min(p => p.Y), all.Max(p => p.Y));
        var sx = Along switch { "start" => -minX, "end" => -maxX, _ => 0.0 } + Dx;
        var sy = Across switch { "front" => -maxY, "back" => -minY, _ => 0.0 } + Dy;
        var shift = new Vec2(sx, sy);
        return turned.Select(b => new MemberOutline(b.Outer.Select(p => p + shift).ToList(), b.Holes.Select(h => (IReadOnlyList<Vec2>)h.Select(p => p + shift).ToList()).ToList())).ToList();
    }
}

/// <summary>What a curtain wall type holds: its grid, its members and panels, their colours.</summary>
public sealed record CurtainSpec(CurtainGrid U, CurtainGrid V, CurtainSection Mullion, CurtainSection Transom, bool Edge, double PanelThickness, string PanelKind,
    string FrameColor, string GlassColor, string OpaqueColor, string? FrameMaterial = null, string? GlassMaterial = null, string? OpaqueMaterial = null,
    // The edge members' own section (decision 979: Archicad's boundary frames, wider and deeper than its mullions); null: the mullions'
    // up the ends and the transoms' along the bottom and top, as before.
    CurtainSection? Boundary = null,
    // The bottom and top members' own section (decision 1094: Revit's storefront sill and head, of another height than its end mullions
    // and standing out past the base and the top, <see cref="CurtainSection.Outside"/>); null: the boundary's, else the transoms', as before.
    CurtainSection? EdgeRails = null)
{
    public static readonly CurtainSpec Default = new(new CurtainGrid("max", Spacing: 1.5), new CurtainGrid("max", Spacing: 1.5),
        new CurtainSection(0.05, 0.15), new CurtainSection(0.05, 0.15), true, 0.024, "glass", "#3f3f46", "#9cc3e6", "#a1a1aa");

    public static CurtainSpec From(JsonNode? n)
    {
        var d = Default;
        if (n is not JsonObject o) return d;
        static CurtainSection Sec(JsonNode? x, CurtainSection f)
        {
            if (x is not JsonObject s) return f;
            var place = s["place"] is JsonObject po && MemberPlace.From(po) is { IsDefault: false } mp ? mp : null;
            // A profile turned a quarter turn stands with its width and depth exchanged.
            var quarter = place != null && Math.Abs(Math.Abs(Math.Sin(place.Rotate * Math.PI / 180)) - 1) < 1e-9;
            var (off, engage, outside) = (Json.Number(s["offset"]) ?? 0, Math.Max(0, Json.Number(s["engage"]) ?? 0), Math.Max(0, Json.Number(s["outside"]) ?? 0));
            if (s["profile"] is JsonObject p && Json.Number(p["width"]) is { } pw && Json.Number(p["depth"]) is { } pd) return quarter ? new(pd, pw, p, place, off, engage, outside) : new(pw, pd, p, place, off, engage, outside);
            return new(Json.Number(s["width"]) ?? f.Width, Json.Number(s["depth"]) ?? f.Depth, null, place, off, engage, outside);
        }
        static string Colour(JsonNode? x, string f) => HexColor.Read(x, f);
        static string? Named(JsonNode? x) => x is JsonValue v && v.TryGetValue<string>(out var t) && t.Trim().Length > 0 ? t.Trim() : null;
        var panel = o["panel"] as JsonObject;
        return new CurtainSpec(CurtainGrid.From(o["u"], d.U), CurtainGrid.From(o["v"], d.V), Sec(o["mullion"], d.Mullion), Sec(o["transom"], d.Transom),
            o["edge"] is JsonValue e && e.TryGetValue<bool>(out var edge) ? edge : d.Edge,
            Json.Number(panel?["thickness"]) ?? d.PanelThickness, (string?)panel?["kind"] is "glass" or "opaque" ? (string)panel!["kind"]! : d.PanelKind,
            Colour(o["frameColor"], d.FrameColor), Colour(o["glassColor"], d.GlassColor), Colour(o["opaqueColor"], d.OpaqueColor),
            Named(o["frameMaterial"]), Named(o["glassMaterial"]), Named(o["opaqueMaterial"]),
            o["boundary"] is JsonObject bo ? Sec(bo, d.Mullion) : null,
            o["edgeRails"] is JsonObject er ? Sec(er, d.Transom) : null);
    }

    public JsonObject ToJson() => WithMaterials(new()
    {
        ["u"] = U.ToJson(), ["v"] = V.ToJson(),
        ["mullion"] = SectionJson(Mullion),
        ["transom"] = SectionJson(Transom),
        ["edge"] = Edge,
        ["panel"] = new JsonObject { ["thickness"] = PanelThickness, ["kind"] = PanelKind },
        ["frameColor"] = FrameColor, ["glassColor"] = GlassColor, ["opaqueColor"] = OpaqueColor,
    });

    static JsonObject SectionJson(CurtainSection s)
    {
        var o = new JsonObject { ["width"] = s.Width, ["depth"] = s.Depth };
        if (s.Profile != null) o["profile"] = s.Profile.DeepClone();
        if (s.Place is { IsDefault: false } place) o["place"] = place.ToJson();
        if (Math.Abs(s.Offset) > 1e-9) o["offset"] = Math.Round(s.Offset, 6);
        if (s.Engage > 1e-9) o["engage"] = Math.Round(s.Engage, 6);
        if (s.Outside > 1e-9) o["outside"] = Math.Round(s.Outside, 6);
        return o;
    }

    /// <summary>The materials' names, those it has (a type made before report #76 is written as it was).</summary>
    internal JsonObject WithMaterials(JsonObject o)
    {
        if (FrameMaterial != null) o["frameMaterial"] = FrameMaterial;
        if (GlassMaterial != null) o["glassMaterial"] = GlassMaterial;
        if (OpaqueMaterial != null) o["opaqueMaterial"] = OpaqueMaterial;
        if (Boundary is { } b) o["boundary"] = SectionJson(b);
        if (EdgeRails is { } er) o["edgeRails"] = SectionJson(er);
        return o;
    }

    /// <summary>Why the spec cannot be built (null: it can).</summary>
    public string? Problem()
    {
        if (!(Mullion.Width > 0 && Mullion.Depth > 0 && Transom.Width > 0 && Transom.Depth > 0)) return "Mullions and transoms need a width and a depth.";
        if (!(PanelThickness > 0) || PanelThickness > Math.Max(Mullion.Depth, Transom.Depth)) return "A panel is thicker than the members that hold it.";
        if (EdgeRails is { } er && !(er.Width > 0 && er.Depth > 0 && er.Outside < er.Width)) return "The bottom and top members need a width and a depth, and stand out less than their width.";
        return U.Problem() ?? V.Problem();
    }
}

/// <summary>A curtain wall laid out: its grid lines along (U) and up (V), and every member and panel, in the wall's own terms.</summary>
/// <remarks>
/// <see cref="ULabels"/> and <see cref="VLabels"/> (decision 1175): what each grid line is called in the pieces' keys, the rule's
/// lines by their place among the rule's (0 … n + 1, as every curtain wall had them), a line the user added by its id (<c>a1</c>);
/// null: by their place. <see cref="Waiting"/>: the grid edits that cannot stand now and wait, said in words.
/// </remarks>
public sealed record CurtainLayout(IReadOnlyList<double> U, IReadOnlyList<double> V, IReadOnlyList<CurtainPiece> Pieces,
    IReadOnlyList<string>? ULabels = null, IReadOnlyList<string>? VLabels = null, IReadOnlyList<string>? Waiting = null,
    IReadOnlyList<string>? UKinds = null, IReadOnlyList<string>? VKinds = null)
{
    /// <summary>What line <paramref name="i"/> along is: <c>edge</c>, <c>rule</c> (the type's), <c>moved</c> or <c>added</c>.</summary>
    public string UKind(int i) => UKinds is { } k && i < k.Count ? k[i] : i == 0 || i == U.Count - 1 ? "edge" : "rule";
    /// <summary>What line <paramref name="j"/> up is.</summary>
    public string VKind(int j) => VKinds is { } k && j < k.Count ? k[j] : j == 0 || j == V.Count - 1 ? "edge" : "rule";

    /// <summary>The label of line <paramref name="i"/> along.</summary>
    public string UL(int i) => ULabels is { } l && i < l.Count ? l[i] : $"{i}";
    /// <summary>The label of line <paramref name="j"/> up.</summary>
    public string VL(int j) => VLabels is { } l && j < l.Count ? l[j] : $"{j}";
}

/// <summary>
/// One member or panel: its role (mullion, transom, panel), its key, the
/// stretch along the wall it covers (from line <c>I0</c> to <c>I1</c>,
/// inset by <c>A0</c> and <c>A1</c>; a mullion sits on line I0 between A0 and
/// A1 around it), the heights it spans, and its depth across the wall. Under a
/// profile (<see cref="CurtainWalls.ProfileOf"/>) a panel or a member that
/// follows the boundary has its <c>Outline</c>: the polygon in the wall's own
/// plane, (along the wall, up), which the rectangle only boxes. <c>Plain</c>: a piece round a curtain wall door (report #133),
/// a plain box between <c>A0</c> and <c>A1</c> of its bay (a mullion there too), never a library profile.
/// </summary>
/// <para><c>Clear</c> (decision 1184): a panel's cell between its members' faces when the panel runs into them (decision 979's engage),
/// as insets and heights in the piece's own terms; null: the piece's own (no engage). What a curtain wall door fills.</para>
/// <para><c>Side</c> (forum topic 420, decision U1): a member of the wall's boundary, <c>start</c> or <c>end</c> (the end mullions), <c>bottom</c> or
/// <c>top</c> (the sill and head members); null for every other piece. It takes the boundary's or the edge rails' section and place, and
/// answers the role keys <c>boundary</c>, <c>sill</c> and <c>head</c>.</para>
public readonly record struct CurtainPiece(string Role, string Key, int I0, int I1, double A0, double A1, double Z0, double Z1, double Depth, IReadOnlyList<Vec2>? Outline = null, bool Plain = false,
    double Offset = 0, CurtainClear? Clear = null, string? Side = null);

/// <summary>A cell between its members' faces (<see cref="CurtainPiece.Clear"/>): its insets along from its bay's lines and its heights.</summary>
public readonly record struct CurtainClear(double A0, double A1, double Z0, double Z1);

/// <summary>
/// Curtain walls (the old Lapin's configurator): an IfcCurtainWall drawn
/// along an axis like a wall (straight or an arc), as high as it is given,
/// divided by its IfcCurtainWallType's grid into bays: mullions up the grid
/// lines along it (and its edges), transoms across between them, a panel of
/// glass or opaque infill in each bay. On an arc the bays are straight
/// between their mullions, as built. One part per member and panel, written
/// to IFC as the IfcMember and IfcPlate parts it aggregates. Drawn inside a
/// wall, it cuts its way through it.
/// </summary>
public static class CurtainWalls
{
    public const string Class = "IfcCurtainWall";
    public const string TypeClass = "IfcCurtainWallType";
    const double PlanCut = Openings.PlanCut;

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Curtain wall",
        [
            new("height", "Height", "length", Min: 0.1),
            new("baseOffset", "Base offset", "length"),
            new(PathCurve.Key, "Arc rise", "length"),
        ], "#9cc3e6"));
        r.Class(new(TypeClass, "Curtain wall type", [], "#9cc3e6", Kind: "type"));
        r.Geometry(Class, (e, m, services) => Geometry(e, m, services));
        r.Quantities(Class, (e, g, m) => Quantities(e, g, m));
        // Over a wall (50): a curtain wall drawn in one cuts its way through it.
        r.Cutter(Class, 52, Envelope);
        // What it bounds rooms with: as deep as its members (forum topic 380, decision 1165).
        r.Service<IRoomBoundary>(new RoomBoundary());
        r.Catalog("curtainWallDefault", CurtainSpec.Default.ToJson());
        // Panel types and doors in chosen cells (report #133).
        CurtainCells.Register(r);
        // Its reference line and its grid as laid, for the interface (decisions 1174, 1175); its own grid's commands.
        r.Service<INodeProps>(new CurtainReference.Props());
        CurtainGridCommands.Register(r);

        // A curtain wall's reference line (forum topic 380, decision 1174): {ids, kind (centre, exteriorFace, interiorFace, offset),
        // offset? (metres left of its centre)}. The line it is snapped and dragged by changes; the curtain walls stay where they are.
        r.Command("setCurtainWallReference", "Reference line", (ctx, a) =>
        {
            CurtainReference.Set(ctx, Args.Ids(a), CurtainReference.Parse(a["reference"]?.DeepClone() ?? new JsonObject { ["kind"] = a["kind"]?.DeepClone(), ["offset"] = a["offset"]?.DeepClone() }));
            return null;
        });

        // {ids}: each curtain wall mirrored across its axis, out of the building to the other side (decision 1174); one that keeps a
        // reference line turns round it.
        r.Command("flipCurtainWall", "Flip curtain wall", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which curtain wall?");
            foreach (var id in ids) CurtainReference.Flip(ctx, Spatial.Require(ctx.Model, id, Class));
            return null;
        });

        r.Query("curtainWallPreview", (q, a) =>
        {
            var spec = CurtainSpec.From(a["spec"]);
            var (length, height) = (Json.Number(a["length"]) ?? 6, Json.Number(a["height"]) ?? 3);
            if (spec.Problem() is { } problem) return new JsonObject { ["problem"] = problem };
            var layout = Layout(spec, length, height);
            var problemOf = Fit(spec, layout, length);
            return new JsonObject
            {
                ["problem"] = problemOf,
                ["u"] = new JsonArray(layout.U.Select(x => (JsonNode)x).ToArray()),
                ["v"] = new JsonArray(layout.V.Select(x => (JsonNode)x).ToArray()),
                // The divisions' lines that wait (decision 1253): within a member's width of an earlier division's.
                ["waiting"] = new JsonArray((layout.Waiting ?? []).Select(x => (JsonNode)x).ToArray()),
                ["pieces"] = new JsonArray(layout.Pieces.Select(p =>
                {
                    var (x0, x1) = p.Role == "mullion" ? (layout.U[p.I0] - p.A0, layout.U[p.I0] + p.A1) : (layout.U[p.I0] + p.A0, layout.U[p.I1] - p.A1);
                    return (JsonNode)new JsonObject { ["role"] = p.Role, ["x0"] = x0, ["x1"] = x1, ["z0"] = p.Z0, ["z1"] = p.Z1 };
                }).ToArray()),
            };
        });

        r.Command("createCurtainWallType", "New curtain wall type", (ctx, a) =>
        {
            var spec = Checked(a["spec"]);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"Curtain wall {Numbering.Next(ctx.Model.OfClass(TypeClass))}";
            var type = new Entity(ctx.NewId(), TypeClass, name, new JsonObject { ["spec"] = spec.ToJson() }, "NOTDEFINED");
            ctx.Add(type);
            return new JsonObject { ["id"] = type.Id };
        });

        r.Command("updateCurtainWallType", "Change curtain wall type", (ctx, a) =>
        {
            var type = Spatial.Require(ctx.Model, (string?)a["id"], TypeClass);
            var attrs = type.CloneAttrs();
            if (a["spec"] != null)
            {
                var spec = Checked(a["spec"]);
                foreach (var w in ctx.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(x => x.Class == Class)) CheckFits(spec, w);
                attrs["spec"] = spec.ToJson();
            }
            // Its curtain walls that keep a reference line grow round it (decision 1174).
            var walls = ctx.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(x => x.Class == Class).Select(w => (w.Id, Before: CurtainReference.Before(ctx.Model, w))).ToList();
            ctx.Replace(type.With(name: ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : null, attrs: attrs));
            foreach (var (wid, before) in walls) CurtainReference.Keep(ctx, wid, before);
            return null;
        });

        r.Command("addCurtainWall", "Curtain wall", (ctx, a) =>
        {
            var (s, e) = (Args.Point(a, "x1", "y1"), Args.Point(a, "x2", "y2"));
            if ((e - s).Length < MinLength) throw new CommandException("A curtain wall needs two points at least 100 mm apart.");
            var (storeyId, type, height, baseOffset) = Placing(ctx, a);
            return new JsonObject { ["id"] = Place(ctx, storeyId, type, s, e, Args.Rise(a, s, e), height, baseOffset, ReferenceOf(a)) };
        });

        // Curtain walls along a drafted path (forum topic 282, Convert to… → Curtain walls): {storeyId, points: [[x, y], …], arcs?
        // (each segment's rise, 0 straight), closed?, typeId?, height?, baseOffset?}. One curtain wall per segment, in the path's
        // order so they follow on end to end; a segment under 100 mm is left out and counted (skipped).
        r.Command("curtainWallsAlong", "Curtain walls along a path", (ctx, a) =>
        {
            var (storeyId, type, height, baseOffset) = Placing(ctx, a);
            var pts = (a["points"] as JsonArray ?? throw new CommandException("Curtain walls along what? Give the path's points.")).Select(p => p is JsonArray { Count: >= 2 } q && Json.Number(q[0]) is { } x && Json.Number(q[1]) is { } y ? new Vec2(x, y) : throw new CommandException("A path is a list of [x, y] points.")).ToList();
            var closed = a["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c && pts.Count > 2;
            var segments = closed ? pts.Count : pts.Count - 1;
            if (segments < 1) throw new CommandException("A path needs two points at least.");
            var arcs = a["arcs"] as JsonArray;
            var ids = new JsonArray();
            var skipped = 0;
            for (var i = 0; i < segments; i++)
            {
                var (s, e) = (pts[i], pts[(i + 1) % pts.Count]);
                if ((e - s).Length < MinLength) { skipped++; continue; }
                var rise = arcs != null && i < arcs.Count && Json.Number(arcs[i]) is { } r0 ? PathCurve.CheckRise(r0, (e - s).Length) : 0;
                ids.Add((JsonNode)Place(ctx, storeyId, type, s, e, rise, height, baseOffset, ReferenceOf(a)));
            }
            if (ids.Count == 0) throw new CommandException("Every segment is shorter than 100 mm: no curtain wall is made.");
            return new JsonObject { ["ids"] = ids, ["skipped"] = skipped };
        });

        r.Command("updateCurtainWall", "Change curtain wall", (ctx, a) =>
        {
            var w = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var (s, e) = (Joins.Start(w), Joins.End(w));
            s = new Vec2(Json.Number(a["x1"]) ?? s.X, Json.Number(a["y1"]) ?? s.Y);
            e = new Vec2(Json.Number(a["x2"]) ?? e.X, Json.Number(a["y2"]) ?? e.Y);
            if ((e - s).Length < 0.1) throw new CommandException("A curtain wall needs two points at least 100 mm apart.");
            var attrs = w.CloneAttrs();
            attrs["start"] = new JsonArray(s.X, s.Y);
            attrs["end"] = new JsonArray(e.X, e.Y);
            if (Json.Number(a["height"]) is { } h) attrs["height"] = h >= 0.1 ? h : throw new CommandException("A curtain wall is at least 100 mm high.");
            if (Json.Number(a["baseOffset"]) is { } b) attrs["baseOffset"] = b;
            var rise = a.ContainsKey(PathCurve.Key) || a["x3"] != null ? Args.Rise(a, s, e) : w.NumOrNull(PathCurve.Key) ?? 0;
            if (rise != 0) attrs[PathCurve.Key] = rise; else attrs.Remove(PathCurve.Key);
            // Its own louvre angle (forum topic 420, U1): its transoms (or mullions) turned by it over the type's place; 0 takes it off.
            if (a.ContainsKey(LouvreKey))
            {
                var angle = Json.Number(a[LouvreKey]) ?? 0;
                if (!double.IsFinite(angle) || Math.Abs(angle) > 90) throw new CommandException("A louvre angle is −90° to 90°.");
                if (Math.Abs(angle) < 1e-9) { attrs.Remove(LouvreKey); attrs.Remove(LouvreOnKey); }
                else attrs[LouvreKey] = Math.Round(angle, 6);
            }
            if ((string?)a[LouvreOnKey] is { } on && attrs[LouvreKey] != null)
            {
                if (on is not ("transom" or "mullion")) throw new CommandException("A louvre angle turns the transoms or the mullions.");
                if (on == "mullion") attrs[LouvreOnKey] = on; else attrs.Remove(LouvreOnKey);
            }
            var next = w.With(attrs: attrs);
            CheckFits(SpecOf(ctx.Model, next), next);
            ctx.Replace(next);
            return null;
        });

        // A curtain wall's boundary drawn in elevation (report #127, as a wall's profile, decision 372): top = [[u, v], …] along it from
        // its start and up from its base (a step is two points at one u); null or none: flat again. The wall's height becomes its
        // highest point, so its grid divides what is there; the grid, the transoms, the panels and the boundary members follow.
        r.Command("setCurtainWallProfile", "Curtain wall profile", (ctx, a) =>
        {
            var ids = Args.Ids(a).ToList();
            if (ids.Count == 0) throw new CommandException("Which curtain wall?");
            foreach (var id in ids)
            {
                var w = Spatial.Require(ctx.Model, id, Class);
                var attrs = w.CloneAttrs();
                if (a["top"] is not JsonArray top || top.Count == 0) { attrs.Remove(WallTops.TopProfileKey); ctx.Replace(w.With(attrs: attrs)); continue; }
                var length = PathCurve.Of(w).Length;
                var pts = new List<(double U, double V)>();
                foreach (var q in top)
                {
                    if (q is not JsonArray { Count: >= 2 } pa || Json.Number(pa[0]) is not { } u || Json.Number(pa[1]) is not { } v) throw new CommandException("A profile is a list of [u, v] points.");
                    pts.Add((Math.Clamp(u, 0, length), v));
                }
                if (pts.Count < 2) throw new CommandException("A profile needs two points at least.");
                for (var i = 1; i < pts.Count; i++) if (pts[i].U < pts[i - 1].U - 1e-9) throw new CommandException("A profile runs from the wall's start to its end: its points in order along it.");
                if (pts.Any(q => q.V < 0.05)) throw new CommandException("A profile stays 50 mm over the wall's base at least.");
                if (pts.Any(q => q.V > 100)) throw new CommandException("A profile stays under 100 m.");
                attrs[WallTops.TopProfileKey] = WallTops.ProfileJson(pts);
                attrs["height"] = Math.Round(pts.Max(q => q.V), 6);
                var next = w.With(attrs: attrs);
                CheckFits(SpecOf(ctx.Model, next), next);
                ctx.Replace(next);
            }
            return null;
        });

        // The members of a curtain wall as its elevation draws them (report #128): each piece with its key, its place in the wall and what
        // its profile is now (its own style on the wall, else its type's), for the dialog that assigns profiles to chosen members.
        r.Query("curtainMembers", (q, a) =>
        {
            var w = Spatial.Require(q.Model, (string?)a["id"], Class);
            var spec = SpecOf(q.Model, w);
            var c = PathCurve.Of(w);
            var profile = ProfileOf(q.Model, w, q.Services);
            var height = Math.Max(w.Num("height", Walls.DefaultHeight), profile?.Max(p => p.V) ?? 0);
            var layout = Layout(spec, c.Length, height, profile, CurtainGridEdits.Of(w));
            var own = w.Attrs[MemberStylesKey] as JsonObject;
            return new JsonObject
            {
                ["length"] = c.Length, ["height"] = height,
                ["u"] = new JsonArray(layout.U.Select(x => (JsonNode)x).ToArray()),
                ["pieces"] = new JsonArray(layout.Pieces.Where(p => p.Role != "panel").Select(p =>
                {
                    var (x0, x1) = p.Role == "mullion" ? (layout.U[p.I0] - p.A0, layout.U[p.I0] + p.A1) : (layout.U[p.I0] + p.A0, layout.U[p.I1] - p.A1);
                    var (section, place) = StyleOf(spec, w, p);
                    var piece = new JsonObject
                    {
                        ["key"] = p.Key, ["role"] = p.Role, ["x0"] = x0, ["x1"] = x1, ["z0"] = p.Z0, ["z1"] = p.Z1,
                        ["profile"] = (string?)section.Profile?["name"], ["place"] = place?.ToJson() ?? new JsonObject(),
                        ["own"] = own != null && StyleKeys(spec, p).Any(k => own[k] != null),
                    };
                    if (p.Side != null) piece["side"] = p.Side;
                    if (p.Outline != null) piece["outline"] = new JsonArray(p.Outline.Select(o => (JsonNode)new JsonArray(o.X, o.Y)).ToArray());
                    return (JsonNode)piece;
                }).ToArray()),
                ["styles"] = own?.DeepClone() ?? new JsonObject(),
            };
        });

        // {id, keys, profile? (a section's JSON), plain?, place?, clear?}: the members chosen — by piece key (mullion:3) or by role
        // (mullion, transom: all of them) — take a profile of their own, a place (turn, mirror, align, offset), or go back to their type's.
        r.Command("setCurtainMembers", "Curtain wall members", (ctx, a) =>
        {
            var w = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var keys = (a["keys"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            if (keys.Count == 0) throw new CommandException("Which members?");
            var spec = SpecOf(ctx.Model, w);
            var c = PathCurve.Of(w);
            var profile = ProfileOf(ctx.Model, w, ctx.Services);
            var layout = Layout(spec, c.Length, Math.Max(w.Num("height", Walls.DefaultHeight), profile?.Max(p => p.V) ?? 0), profile, CurtainGridEdits.Of(w));
            // By piece, by role, or (decision 1253, D4) every member of a further division (division:b).
            var known = layout.Pieces.Where(p => p.Role != "panel").Select(p => p.Key).Concat(RoleKeys)
                .Concat(spec.U.Further.Concat(spec.V.Further).Select(d => $"division:{d.Id}")).ToHashSet();
            if (keys.FirstOrDefault(k => !known.Contains(k)) is { } bad) throw new CommandException($"The curtain wall has no member „{bad}”.");
            var attrs = w.CloneAttrs();
            var styles = attrs[MemberStylesKey] as JsonObject ?? new JsonObject();
            var clear = a["clear"] is JsonValue cv && cv.TryGetValue<bool>(out var cleared) && cleared;
            foreach (var key in keys)
            {
                if (clear) { styles.Remove(key); continue; }
                var entry = styles[key] as JsonObject ?? new JsonObject();
                styles.Remove(key);
                if (a["profile"] is JsonObject prof)
                {
                    if (Json.Number(prof["width"]) is not > 0 || Json.Number(prof["depth"]) is not > 0) throw new CommandException("A profile needs a width and a depth.");
                    entry["profile"] = prof.DeepClone();
                    entry.Remove("plain");
                }
                else if (a["plain"] is JsonValue pv && pv.TryGetValue<bool>(out var plain) && plain) { entry.Remove("profile"); entry["plain"] = true; }
                if (a["place"] is JsonObject place)
                {
                    var mp = MemberPlace.From(place);
                    if (mp.IsDefault) entry.Remove("place"); else entry["place"] = mp.ToJson();
                }
                if (entry.Count > 0) styles[key] = entry;
            }
            if (styles.Count > 0) attrs[MemberStylesKey] = styles; else attrs.Remove(MemberStylesKey);
            ctx.Replace(w.With(attrs: attrs));
            return new JsonObject { ["members"] = keys.Count };
        });

        r.Command("setCurtainWallType", "Change type", (ctx, a) =>
        {
            var type = Spatial.Require(ctx.Model, (string?)a["typeId"], TypeClass);
            foreach (var id in Args.Ids(a))
            {
                var w = Spatial.Require(ctx.Model, id, Class);
                CheckFits(SpecOf(ctx.Model, type), w);
                // Named after its type, it takes the new type's name.
                var named = w.Name == ctx.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)?.Name;
                var before = CurtainReference.Before(ctx.Model, w);
                ctx.Relate(IfcClass.RelDefinesByType, type.Id, w.Id);
                if (named) ctx.Replace(w.With(name: type.Name));
                CurtainReference.Keep(ctx, w.Id, before);
            }
            return null;
        });
    }

    static CurtainSpec Checked(JsonNode? n)
    {
        var spec = CurtainSpec.From(n);
        if (spec.Problem() is { } p) throw new CommandException(p);
        return spec;
    }

    /// <summary>The shortest curtain wall: 100 mm between its ends.</summary>
    public const double MinLength = 0.1;

    /// <summary>Where and of what new curtain walls stand, from a command's arguments: the storey, the type (the project's first, made when it has none), the height and the base offset, checked.</summary>
    static (string StoreyId, Entity Type, double Height, double BaseOffset) Placing(ICommandContext ctx, JsonObject a)
    {
        var storeyId = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        var type = (string?)a["typeId"] is { } tid ? Spatial.Require(ctx.Model, tid, TypeClass) : EnsureType(ctx);
        var height = Json.Number(a["height"]) ?? Walls.DefaultHeight;
        if (!(height >= 0.1)) throw new CommandException("A curtain wall is at least 100 mm high.");
        return (storeyId, type, height, Json.Number(a["baseOffset"]) ?? 0);
    }

    /// <summary>The reference line a curtain wall is drawn on (decision 1174): <c>reference</c>, a name or {kind, offset}; null: its centre.</summary>
    static CurtainReference.Line? ReferenceOf(JsonObject a) => a["reference"] is { } r && CurtainReference.Parse(r) is { IsCentre: false } line ? line : null;

    /// <summary>
    /// One curtain wall from s to e (an arc of that rise when not 0) on the storey, of the type: checked to fit its grid, contained and
    /// typed. Drawn on a reference line (decision 1174), s to e is that line: the axis is set off from it and the wall keeps it. Its id.
    /// </summary>
    static string Place(ICommandContext ctx, string storeyId, Entity type, Vec2 s, Vec2 e, double rise, double height, double baseOffset, CurtainReference.Line? reference = null)
    {
        if ((e - s).Length < MinLength) throw new CommandException("A curtain wall needs two points at least 100 mm apart.");
        if (reference is { } line)
        {
            var axis = CurtainReference.AxisOf(SpecOf(ctx.Model, type), line, s, e, rise);
            (s, e, rise) = (axis.Start, axis.End, axis.IsArc ? Math.Round(axis.Rise, 9) : 0);
        }
        var attrs = new JsonObject { ["start"] = new JsonArray(s.X, s.Y), ["end"] = new JsonArray(e.X, e.Y), ["height"] = height, ["baseOffset"] = baseOffset };
        if (reference is { } kept) attrs[CurtainReference.Key] = kept.ToJson();
        if (rise != 0) attrs[PathCurve.Key] = rise;
        var w = new Entity(ctx.NewId(), Class, type.Name, attrs, "NOTDEFINED");
        CheckFits(SpecOf(ctx.Model, type), w);
        ctx.Add(w);
        Spatial.Contain(ctx, storeyId, w.Id);
        ctx.Relate(IfcClass.RelDefinesByType, type.Id, w.Id);
        return w.Id;
    }

    /// <summary>
    /// A curtain wall recognised from another program's (decision 979, Archicad): its type the project's of that spec exactly, else a
    /// new one named after the source's; the wall along its axis, its base over its storey, its height; its GlobalId kept when free.
    /// </summary>
    /// <para><paramref name="grid"/> (decision 1227): the wall's own grid as the source has it (its segments with no member, its corners
    /// joined over the end mullions); null: as its type lays it.</para>
    public static string PlaceRecognised(IEdit edit, string storeyId, CurtainSpec spec, string? typeName, Vec2 s, Vec2 e, double height, double baseOffset, string? id,
        CurtainGridEdits? grid = null)
    {
        var json = spec.ToJson().ToJsonString();
        var type = edit.Model.OfClass(TypeClass).FirstOrDefault(t => SpecOf(edit.Model, t).ToJson().ToJsonString() == json);
        if (type == null)
        {
            var name = typeName is { Length: > 0 } tn ? tn : $"Curtain wall {Numbering.Next(edit.Model.OfClass(TypeClass))}";
            type = new Entity(edit.NewId(), TypeClass, name, new JsonObject { ["spec"] = spec.ToJson() }, "NOTDEFINED");
            edit.Add(type);
        }
        var attrs = new JsonObject { ["start"] = new JsonArray(s.X, s.Y), ["end"] = new JsonArray(e.X, e.Y), ["height"] = Math.Round(height, 6), ["baseOffset"] = Math.Round(baseOffset, 6) };
        if (grid?.ToJson() is { } gj) attrs[CurtainGridEdits.Key] = gj;
        var w = new Entity(id is { Length: 22 } && edit.Model.Get(id) == null ? id : edit.NewId(), Class, type.Name, attrs, "NOTDEFINED");
        CheckFits(spec, w);
        // Its own grid stands whole (a segment or corner that would wait is not the source's wall).
        if (grid is { Edits: true } && Layout(spec, PathCurve.Of(w).Length, height, null, grid).Waiting is { Count: > 0 } waits) throw new CommandException(waits[0]);
        edit.Add(w);
        Spatial.Contain(edit, storeyId, w.Id);
        edit.Relate(IfcClass.RelDefinesByType, type.Id, w.Id);
        return w.Id;
    }

    /// <summary>The project's first curtain wall type, made (the default) when it has none.</summary>
    public static Entity EnsureType(IEdit edit)
    {
        if (edit.Model.OfClass(TypeClass).FirstOrDefault() is { } t) return t;
        // Its frame and glass as materials of their own (report #76), the glass the doors' and windows'.
        var d = CurtainSpec.Default;
        var spec = d with
        {
            FrameMaterial = Openings.EnsureMaterial(edit, "Curtain wall frame", d.FrameColor, new JsonObject { ["roughness"] = 0.3, ["metalness"] = 1 }),
            GlassMaterial = Openings.EnsureMaterial(edit, "Glass", d.GlassColor, Openings.GlassLook()),
        };
        var type = new Entity(edit.NewId(), TypeClass, "Curtain wall 1500", new JsonObject { ["spec"] = spec.ToJson() }, "NOTDEFINED");
        edit.Add(type);
        return type;
    }

    /// <summary>A curtain wall's spec, axis and layout as its geometry lays it (its boundary's, up to its highest point), its doors left out.</summary>
    internal static (CurtainSpec Spec, PathCurve C, CurtainLayout Layout) LayoutOf(IModelView m, Entity w) => LayoutWith(m, w, CurtainGridEdits.Of(w));

    /// <summary>As <see cref="LayoutOf"/>, with other grid edits than the wall's own (a command trying its edit).</summary>
    internal static (CurtainSpec Spec, PathCurve C, CurtainLayout Layout) LayoutWith(IModelView m, Entity w, CurtainGridEdits edits)
    {
        // The type's spec with the divisions of the edits tried (decision 1253), not the wall's as they are.
        var spec = edits.Applied(CurtainSpec.From(m.RelatingOf(w.Id, IfcClass.RelDefinesByType)?.Attrs["spec"]));
        var c = PathCurve.Of(w);
        var profile = ProfileOf(m, w);
        return (spec, c, Layout(spec, c.Length, Math.Max(w.Num("height", Walls.DefaultHeight), profile?.Max(p => p.V) ?? 0), profile, edits));
    }

    /// <summary>A type's spec; a curtain wall's, its type's with the wall's own divisions in place when it took a copy (decision 1253).</summary>
    public static CurtainSpec SpecOf(IModelView m, Entity typeOrWall)
    {
        var spec = CurtainSpec.From((typeOrWall.Class == TypeClass ? typeOrWall : m.RelatingOf(typeOrWall.Id, IfcClass.RelDefinesByType))?.Attrs["spec"]);
        return typeOrWall.Class == TypeClass ? spec : CurtainGridEdits.Of(typeOrWall).Applied(spec);
    }

    static void CheckFits(CurtainSpec spec, Entity w)
    {
        var c = PathCurve.Of(w);
        var layout = Layout(spec, c.Length, w.Num("height", Walls.DefaultHeight), ProfileOf(w), CurtainGridEdits.Of(w));
        if (Fit(spec, layout, c.Length) is { } problem) throw new CommandException(problem);
    }

    /// <summary>Why the layout does not fit its wall: a bay narrower than its members (null: it fits).</summary>
    internal static string? Fit(CurtainSpec spec, CurtainLayout l, double length)
    {
        for (var i = 0; i + 1 < l.U.Count; i++)
            if (l.U[i + 1] - l.U[i] < spec.Mullion.Width * 1.01) return "The grid along leaves bays narrower than the mullions.";
        for (var j = 0; j + 1 < l.V.Count; j++)
            if (l.V[j + 1] - l.V[j] < spec.Transom.Width * 1.01) return "The grid up leaves bays lower than the transoms.";
        return length < 0.1 ? "The curtain wall is too short." : null;
    }

    /// <summary>
    /// The layout for a wall <paramref name="length"/> along and
    /// <paramref name="height"/> high: grid lines with 0 and the extent at the
    /// ends; mullions up every line (the edge ones inside the wall), transoms
    /// across each bay at every level (the edge ones inside it), a panel in
    /// each bay between them.
    /// </summary>
    public static CurtainLayout Layout(CurtainSpec spec, double length, double height) => Layout(spec, length, height, null);

    /// <summary>
    /// The layout under a boundary (report #127, <see cref="ProfileOf"/>): the grid along gains a line where the profile bends
    /// (one near a line of the grid is moved onto it), a bay carries the transoms that fit under its lowest top, the boundary member
    /// follows the top (a polygon, <see cref="CurtainPiece.Outline"/>), the panel above the last transom fills up to it, a mullion
    /// rises to the top where it stands (the taller side at a step). Without a profile it is the grid's rectangle as it was.
    /// </summary>
    public static CurtainLayout Layout(CurtainSpec spec, double length, double height, IReadOnlyList<(double U, double V)>? top) => Layout(spec, length, height, top, null);

    /// <summary>The layout with the wall's own grid edits on it (decision 1175, <see cref="CurtainGridEdits"/>); none: the type's grid as it lays it.</summary>
    public static CurtainLayout Layout(CurtainSpec spec, double length, double height, IReadOnlyList<(double U, double V)>? top, CurtainGridEdits? edits) =>
        Layout(spec, length, height, top, edits, legacyKeys: false);

    /// <summary>
    /// <paramref name="legacyKeys"/>: the keys a build before decision 1556 gave a grid of one division under a boundary, a bend line
    /// counted among the lines by its place (so every bay after it renumbered when a bend came or went); only the upgrade of those
    /// projects' stored keys (<see cref="CurtainBendKeysUpgrade"/>) asks for them.
    /// </summary>
    public static CurtainLayout Layout(CurtainSpec spec, double length, double height, IReadOnlyList<(double U, double V)>? top, CurtainGridEdits? edits, bool legacyKeys)
    {
        // The wall's own divisions, when it took a copy of its type's (decision 1253).
        if (edits != null) spec = edits.Applied(spec);
        var e = edits is { Edits: true } ? edits : null;
        if (top is { Count: >= 2 }) return Profiled(spec, length, Math.Max(height, top.Max(p => p.V)), top, e, legacyKeys);
        return Plain(spec, length, height, e);
    }

    /// <summary>A direction's lines as laid: the rule's with the edges, the edits on them (none: by their place, as ever).</summary>
    /// <remarks>A grid of several divisions, or one over part of the extent (decision 1253), is always resolved: its further lines are labelled by their division.</remarks>
    internal static GridAxis Axis(string dir, CurtainGrid grid, double extent, CurtainGridEdits? e, double width, bool adds = true) =>
        e == null && grid.Plainly ? GridAxis.Plain(grid.Lines(extent).Prepend(0).Append(extent).ToList()) : GridAxis.Resolve(dir, grid, extent, e?.Of(dir) ?? [], width * 1.01, adds);

    static CurtainLayout Plain(CurtainSpec spec, double length, double height, CurtainGridEdits? edits)
    {
        var (ua, va) = (Axis("u", spec.U, length, edits, spec.Mullion.Width), Axis("v", spec.V, height, edits, spec.Transom.Width));
        var (u, v) = (ua.At, va.At);
        var (uL, vL) = (ua.Labels, va.Labels);
        var waiting = ua.Waiting.Concat(va.Waiting).ToList();
        // The member segments taken out (decision 1175): the cells they part are one; a merge that would not leave rectangles waits.
        var gaps = Merges(u.Count - 1, v.Count - 1, uL, vL, edits?.Gaps ?? [], waiting);
        // The member segments left out with their cells kept apart (decision 1227): each panel runs to the line there.
        var open = Opens(u.Count - 1, v.Count - 1, uL, vL, edits?.Open ?? [], gaps, waiting);
        bool MullionAt(int i, int j) => (i > 0 && i < u.Count - 1) ? !gaps.Contains($"mullion:{uL[i]}:{vL[j]}") && !open.Contains($"mullion:{uL[i]}:{vL[j]}") : spec.Edge;
        bool TransomAt(int i, int j) => (j > 0 && j < v.Count - 1) ? !gaps.Contains($"transom:{uL[i]}:{vL[j]}") && !open.Contains($"transom:{uL[i]}:{vL[j]}") : spec.Edge;
        // The corners whose bottom or top member runs over the end mullion to its grid line (decision 1227, Revit's corner join).
        var corners = Corners(spec, edits, waiting);
        // A mullion crosses level j at line i: a segment of it under the level or over it.
        bool Crosses(int i, int j) => j > 0 && MullionAt(i, j - 1) || j < v.Count - 1 && MullionAt(i, j);
        // The members up each line along (mullions; the ends' the boundary's when the spec has one, decision 979) and across each
        // level (transoms; the bottom's and top's likewise).
        var b = spec.Boundary;
        CurtainSection Up(int i) => b is { } bu && (i == 0 || i == u.Count - 1) ? bu : MemberOf(spec, "mullion", uL[i]);
        // The bottom and top members: their own section when the spec has one (decision 1094), else the boundary's, else the transoms'.
        CurtainSection Across(int j) => (j == 0 || j == v.Count - 1) && (spec.EdgeRails ?? b) is { } ba ? ba : MemberOf(spec, "transom", vL[j]);
        // How far a bottom or top member stands out past the base or the top (0: wholly inside, as before).
        double Out(int j) => spec.Edge && (j == 0 || j == v.Count - 1) && spec.EdgeRails is { } er ? er.Outside : 0;
        var pieces = new List<CurtainPiece>();
        // Half a member's reach on each side of a line (an edge member lies wholly inside).
        double Left(int i) => i == 0 ? 0 : i == u.Count - 1 ? (spec.Edge ? Up(i).Width : 0) : Up(i).Width / 2;
        double Right(int i) => i == u.Count - 1 ? 0 : i == 0 ? (spec.Edge ? Up(i).Width : 0) : Up(i).Width / 2;
        double Below(int j) => j == 0 ? Out(j) : j == v.Count - 1 ? (spec.Edge ? Across(j).Width - Out(j) : 0) : Across(j).Width / 2;
        double Above(int j) => j == v.Count - 1 ? Out(j) : j == 0 ? (spec.Edge ? Across(j).Width - Out(j) : 0) : Across(j).Width / 2;
        // How far a panel runs into the member at a line (no member, nothing).
        double EngU(int i) => (i == 0 || i == u.Count - 1) && !spec.Edge ? 0 : Up(i).Engage;
        double EngV(int j) => (j == 0 || j == v.Count - 1) && !spec.Edge ? 0 : Across(j).Engage;
        var rows = v.Count - 1;
        for (var i = 0; i < u.Count; i++)
        {
            if ((i == 0 || i == u.Count - 1) && !spec.Edge) continue;
            // Up the line in runs: one piece while no segment of it is taken out (its key the line's, as ever); a run after a gap
            // keyed by the row it starts in.
            var first = true;
            for (var j = 0; j < rows; j++)
            {
                if (!MullionAt(i, j)) continue;
                var end = j;
                while (end + 1 < rows && MullionAt(i, end + 1)) end++;
                var (z0, z1) = (j == 0 ? 0 : v[j] - Below(j), end == rows - 1 ? height : v[end + 1] + Above(end + 1));
                // An end mullion under (over) a bottom (top) member that runs over it stops at the member's face.
                var side = i == 0 ? "start" : i == u.Count - 1 ? "end" : null;
                if (side != null && j == 0 && corners.Contains(side + "Bottom")) z0 = v[0] + Above(0);
                if (side != null && end == rows - 1 && corners.Contains(side + "Top")) z1 = height - Below(v.Count - 1);
                pieces.Add(new CurtainPiece("mullion", first ? $"mullion:{uL[i]}" : $"mullion:{uL[i]}:{vL[j]}", i, i, Left(i), Right(i), z0, z1, Up(i).Depth, Offset: Up(i).Offset, Side: side));
                first = false;
                j = end;
            }
        }
        for (var i = 0; i + 1 < u.Count; i++)
            for (var j = 0; j < v.Count; j++)
            {
                if (!TransomAt(i, j)) continue;
                // Butted at a mullion that crosses its level; where none does it runs to the line, meeting the next bay's.
                var (a0, a1) = (Crosses(i, j) ? Right(i) : 0, Crosses(i + 1, j) ? Left(i + 1) : 0);
                // At a corner it runs over the end mullion to that mullion's grid line, its middle (decision 1227).
                var level = j == 0 ? "Bottom" : j == v.Count - 1 ? "Top" : null;
                if (level != null && i == 0 && corners.Contains("start" + level)) a0 = Up(0).Width / 2;
                if (level != null && i + 1 == u.Count - 1 && corners.Contains("end" + level)) a1 = Up(u.Count - 1).Width / 2;
                pieces.Add(new CurtainPiece("transom", $"transom:{uL[i]}:{vL[j]}", i, i + 1, a0, a1, v[j] - Below(j), v[j] + Above(j), Across(j).Depth, Offset: Across(j).Offset,
                    Side: j == 0 ? "bottom" : j == v.Count - 1 ? "top" : null));
            }
        // A panel in each cell, a merged cell's from its first bay to its last and its first row to its last, keyed by its first.
        foreach (var (i0, i1, j0, j1) in Cells(u.Count - 1, rows, uL, vL, gaps))
        {
            // Each side: its member's face, or the grid line where no member stands along it (decision 1227: a segment left out).
            var rowsOf = Enumerable.Range(j0, j1 - j0 + 1);
            var baysOf = Enumerable.Range(i0, i1 - i0 + 1);
            var (ml, mr, mb, mt) = (rowsOf.Any(j => MullionAt(i0, j)), rowsOf.Any(j => MullionAt(i1 + 1, j)), baysOf.Any(i => TransomAt(i, j0)), baysOf.Any(i => TransomAt(i, j1 + 1)));
            var (ra, rb, rc, rd) = (ml ? Right(i0) : 0, mr ? Left(i1 + 1) : 0, mb ? Above(j0) : 0, mt ? Below(j1 + 1) : 0);
            // Between the members' faces, when the panel runs into them (decision 1184: what a door in the cell fills).
            var (ea, eb, ec, ed) = (ml ? EngU(i0) : 0, mr ? EngU(i1 + 1) : 0, mb ? EngV(j0) : 0, mt ? EngV(j1 + 1) : 0);
            var clear = ea + eb + ec + ed > 1e-9 ? new CurtainClear(ra, rb, v[j0] + rc, v[j1 + 1] - rd) : (CurtainClear?)null;
            pieces.Add(new CurtainPiece("panel", $"panel:{uL[i0]}:{vL[j0]}", i0, i1 + 1, ra - ea, rb - eb,
                v[j0] + rc - ec, v[j1 + 1] - rd + ed, spec.PanelThickness, Clear: clear));
        }
        return new CurtainLayout(u, v, pieces, uL, vL, waiting, ua.Kinds, va.Kinds);
    }

    /// <summary>
    /// The cells of a grid <paramref name="bays"/> × <paramref name="rows"/> with <paramref name="gaps"/> taken out: each as the
    /// bays and rows it spans, row by row from the first bay.
    /// </summary>
    internal static List<(int I0, int I1, int J0, int J1)> Cells(int bays, int rows, IReadOnlyList<string> uL, IReadOnlyList<string> vL, IReadOnlySet<string> gaps)
    {
        var parent = Enumerable.Range(0, bays * rows).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        void Join(int a, int b) => parent[Find(a)] = Find(b);
        for (var i = 1; i < bays; i++) for (var j = 0; j < rows; j++) if (gaps.Contains($"mullion:{uL[i]}:{vL[j]}")) Join((i - 1) * rows + j, i * rows + j);
        for (var i = 0; i < bays; i++) for (var j = 1; j < rows; j++) if (gaps.Contains($"transom:{uL[i]}:{vL[j]}")) Join(i * rows + j - 1, i * rows + j);
        return Enumerable.Range(0, bays * rows).GroupBy(Find).Select(g => (g.Min(c => c / rows), g.Max(c => c / rows), g.Min(c => c % rows), g.Max(c => c % rows)))
            .OrderBy(c => c.Item3).ThenBy(c => c.Item1).ToList();
    }

    /// <summary>
    /// The gaps that stand: those naming a segment inside the grid, each cell they leave a whole rectangle with no member left inside
    /// it. Those that would not (their lines gone, or a merge left L-shaped by a line that moved) wait, said in <paramref name="waiting"/>.
    /// </summary>
    internal static HashSet<string> Merges(int bays, int rows, IReadOnlyList<string> uL, IReadOnlyList<string> vL, IReadOnlyList<string> asked, List<string> waiting)
    {
        var inside = new HashSet<string>();
        for (var i = 1; i < bays; i++) for (var j = 0; j < rows; j++) inside.Add($"mullion:{uL[i]}:{vL[j]}");
        for (var i = 0; i < bays; i++) for (var j = 1; j < rows; j++) inside.Add($"transom:{uL[i]}:{vL[j]}");
        var gaps = new HashSet<string>();
        foreach (var g in asked)
            if (inside.Contains(g)) gaps.Add(g); else waiting.Add($"{g}: the segment is not in the grid now; its cells stay apart.");
        while (true)
        {
            if (Cells(bays, rows, uL, vL, gaps).Where(c => !Whole(c, uL, vL, gaps)).Cast<(int, int, int, int)?>().FirstOrDefault() is not { } bad) break;
            var (i0, i1, j0, j1) = bad;
            var drop = gaps.Where(g => Within(g, i0, i1, j0, j1, uL, vL)).ToList();
            if (drop.Count == 0) break;
            foreach (var g in drop) { gaps.Remove(g); waiting.Add($"{g}: merging there would leave a cell that is not a rectangle; its cells stay apart."); }
        }
        return gaps;
    }

    /// <summary>
    /// The member segments left out that stand (decision 1227): those naming a segment inside the grid and not taken out by a merge
    /// (a merged cell has none inside it); the rest wait, said in <paramref name="waiting"/>.
    /// </summary>
    internal static HashSet<string> Opens(int bays, int rows, IReadOnlyList<string> uL, IReadOnlyList<string> vL, IReadOnlyList<string> asked, IReadOnlySet<string> gaps, List<string> waiting)
    {
        var inside = new HashSet<string>();
        for (var i = 1; i < bays; i++) for (var j = 0; j < rows; j++) inside.Add($"mullion:{uL[i]}:{vL[j]}");
        for (var i = 0; i < bays; i++) for (var j = 1; j < rows; j++) inside.Add($"transom:{uL[i]}:{vL[j]}");
        var o = new HashSet<string>();
        foreach (var g in asked)
            if (gaps.Contains(g)) continue;
            else if (inside.Contains(g)) o.Add(g);
            else waiting.Add($"{g}: the segment is not in the grid now; its member stays.");
        return o;
    }

    /// <summary>The corners that stand (decision 1227): only where the wall has its edge members; else they wait.</summary>
    static HashSet<string> Corners(CurtainSpec spec, CurtainGridEdits? edits, List<string> waiting)
    {
        var asked = edits?.Corners ?? [];
        if (asked.Count == 0) return [];
        if (spec.Edge) return [.. asked];
        waiting.Add("The corners' joins stand once the curtain wall has its edge members.");
        return [];
    }

    /// <summary>Whether a cell spanning bays i0..i1 and rows j0..j1 is whole: every member segment inside it taken out.</summary>
    static bool Whole((int I0, int I1, int J0, int J1) c, IReadOnlyList<string> uL, IReadOnlyList<string> vL, IReadOnlySet<string> gaps)
    {
        for (var i = c.I0 + 1; i <= c.I1; i++) for (var j = c.J0; j <= c.J1; j++) if (!gaps.Contains($"mullion:{uL[i]}:{vL[j]}")) return false;
        for (var i = c.I0; i <= c.I1; i++) for (var j = c.J0 + 1; j <= c.J1; j++) if (!gaps.Contains($"transom:{uL[i]}:{vL[j]}")) return false;
        return true;
    }

    static bool Within(string gap, int i0, int i1, int j0, int j1, IReadOnlyList<string> uL, IReadOnlyList<string> vL)
    {
        var p = gap.Split(':');
        if (p.Length != 3) return false;
        var (i, j) = (IndexOf(uL, p[1]), IndexOf(vL, p[2]));
        return p[0] == "mullion" ? i > i0 && i <= i1 && j >= j0 && j <= j1 : i >= i0 && i <= i1 && j > j0 && j <= j1;
    }

    static int IndexOf(IReadOnlyList<string> labels, string label) { for (var k = 0; k < labels.Count; k++) if (labels[k] == label) return k; return -1; }

    /// <summary>
    /// A curtain wall's boundary (report #127): <c>topProfile</c>, [[u, v], …] along the wall from its start and up from its base,
    /// as a wall's own top is kept (a step is two points at one u); flat past its ends. Null without one, or with fewer than two points.
    /// </summary>
    public static List<(double U, double V)>? ProfileOf(Entity w)
    {
        if (w.Attrs[WallTops.TopProfileKey] is not JsonArray pts || pts.Count < 2) return null;
        var length = PathCurve.Of(w).Length;
        var o = new List<(double U, double V)>();
        foreach (var q in pts)
            if (q is JsonArray { Count: >= 2 } a && Json.Number(a[0]) is { } u && Json.Number(a[1]) is { } v && double.IsFinite(u) && double.IsFinite(v)) o.Add((Math.Clamp(u, 0, length), Math.Max(v, 0.05)));
        if (o.Count < 2) return null;
        o = o.OrderBy(p => p.U).ToList();
        if (o[0].U > 1e-9) o.Insert(0, (0, o[0].V));
        if (o[^1].U < length - 1e-9) o.Add((length, o[^1].V));
        return o;
    }

    /// <summary>
    /// A curtain wall's boundary as built (forum topic 332, decision 1494): its own drawn one (<see cref="ProfileOf(Entity)"/>) and,
    /// attached to roofs or bodies over it (<c>roofTop</c> attach, <c>roofIds</c>; missing is none for a curtain wall, so every one drawn
    /// before stays as it was), their underside read as a wall's top is (<see cref="WallTops.Profile"/>) along both faces of its deepest
    /// member, the lower winning, so nothing passes through a slope that falls across it. Derived on every ask, never stored. A curved
    /// curtain wall keeps its own boundary (stage C4).
    /// </summary>
    public static List<(double U, double V)>? ProfileOf(IModelView m, Entity w, IServices? services = null)
    {
        var own = ProfileOf(w);
        if (w.Str("roofTop") != "attach") return own;
        var c = PathCurve.Of(w);
        if (c.IsArc || c.Chord < 0.1) return own;
        var (start, length) = (c.Start, c.Length);
        var dir = (c.End - c.Start).Normalized();
        var spec = SpecOf(m, w);
        var depth = new[] { spec.Mullion.Depth, spec.Transom.Depth, spec.Boundary?.Depth ?? 0, spec.EdgeRails?.Depth ?? 0 }.Max();
        var (z, height) = (Base(m, w), w.Num("height", Walls.DefaultHeight));
        List<(double U, double V)>? Face(double y) => WallTops.Profile(w, new Roofs.RoofTop.WallAxis(start + dir.Perp * y, dir, length, z, height, depth), m, services);
        var (a, b) = (Face(-depth / 2), Face(depth / 2));
        var top = a == null ? b : b == null ? a : BodySampler.Merge(a, b);
        if (top == null) return own;
        var o = top.Select(p => (Math.Clamp(p.U, 0, length), Math.Max(p.V, 0.05))).ToList();
        if (o.Count < 2) return own;
        if (o[0].Item1 > 1e-9) o.Insert(0, (0, o[0].Item2));
        if (o[^1].Item1 < length - 1e-9) o.Add((length, o[^1].Item2));
        return o;
    }

    /// <summary>The boundary's height at <paramref name="u"/>; at a step, the side asked for (−1 the left's, 1 the right's).</summary>
    public static double TopAt(IReadOnlyList<(double U, double V)> p, double u, int side)
    {
        for (var i = 0; i + 1 < p.Count; i++)
        {
            var (a, b) = (p[i], p[i + 1]);
            if (b.U - a.U < 1e-9) continue;
            var inside = side < 0 ? a.U < u - 1e-9 && u <= b.U + 1e-9 : a.U <= u + 1e-9 && u < b.U - 1e-9;
            if (inside) return a.V + (b.V - a.V) * (u - a.U) / (b.U - a.U);
        }
        return side < 0 ? p[0].V : p[^1].V;
    }

    static CurtainLayout Profiled(CurtainSpec spec, double length, double height, IReadOnlyList<(double U, double V)> profile, CurtainGridEdits? edits, bool legacyKeys = false)
    {
        var (mw, tw) = (spec.Mullion.Width, spec.Transom.Width);
        // The grid edits (decision 1175): lines along moved (added and removed ones wait: the bays keep their places' keys under a
        // boundary, docs/plan-curtain-wall-attach.md), lines up moved, added and removed, transoms taken out; a mullion's segment waits.
        var waiting = new List<string>();
        var lines = spec.U.Lines(length);
        var moved = new List<double>();
        // The grid's lines keep their labels and a bend line is keyed after the line before it (i.1, i.2 for a second one in the bay;
        // docs/plan-curtain-wall-attach.md C2, decision 1556), so a bend that comes, goes or moves (a roof changed) never renames the
        // pieces right of it: every grid, of one division (by the rule's places, 0 … n + 1, as ever) or several (decision 1253).
        // Before decision 1556 a grid of one division keyed every line by its place, the bend lines among them (legacyKeys).
        var stable = !legacyKeys || !spec.U.Plainly;
        var labelAt = new List<(double At, string Label)>();
        if (edits == null && spec.U.Plainly)
            labelAt = lines.Prepend(0).Append(length).Select((x, k) => (x, $"{k}")).ToList();
        else
        {
            var ua = GridAxis.Resolve("u", spec.U, length, edits?.U ?? [], mw * 1.01, adds: false);
            lines = ua.At.Skip(1).SkipLast(1).ToList();
            moved = ua.At.Where((_, k) => ua.Kinds[k] == "moved").ToList();
            waiting.AddRange(ua.Waiting);
            labelAt = ua.At.Select((x, k) => (x, ua.Labels[k])).ToList();
        }
        // The grid gains a line where the profile bends; a bend within a mullion and a half of a line is moved onto it.
        var snapped = profile.Select(p => p).ToList();
        var bends = new List<double>();
        for (var i = 0; i < snapped.Count; i++)
        {
            var q = snapped[i];
            if (q.U <= 1e-6 || q.U >= length - 1e-6) continue;
            var near = lines.Count == 0 ? double.NaN : lines.MinBy(x => Math.Abs(x - q.U));
            if (!double.IsNaN(near) && Math.Abs(near - q.U) <= 1.5 * mw) snapped[i] = (near, q.V);
            else { lines.Add(q.U); bends.Add(q.U); }
        }
        lines = lines.Where(x => x > 1e-6 && x < length - 1e-6).Order().ToList();
        var dedup = new List<double>();
        foreach (var x in lines) if (dedup.Count == 0 || x - dedup[^1] > 1e-6) dedup.Add(x);
        var u = dedup.Prepend(0).Append(length).ToList();
        var uL = u.Select((_, k) => $"{k}").ToList();
        if (stable)
        {
            var (prev, nth) = ("0", 0);
            for (var k = 0; k < u.Count; k++)
            {
                var own = labelAt.FindIndex(l => Math.Abs(l.At - u[k]) < 1e-9);
                if (own >= 0) { (prev, nth) = (labelAt[own].Label, 0); uL[k] = prev; }
                else uL[k] = $"{prev}.{++nth}";
            }
        }
        // A line laid where the boundary bends is the boundary's (forum topic 401): told as a bend, it is not dragged (it follows the boundary).
        var uKinds = u.Select((x, k) => k == 0 || k == u.Count - 1 ? "edge" : moved.Any(m => Math.Abs(m - x) < 1e-9) ? "moved" : bends.Any(b => Math.Abs(b - x) < 1e-9) ? "bend" : "rule").ToList();
        var va = Axis("v", spec.V, height, edits, tw);
        var (v, vL) = (va.At, va.Labels);
        waiting.AddRange(va.Waiting);
        var gaps = new HashSet<string>();
        foreach (var g in edits?.Gaps ?? [])
        {
            var p = g.Split(':');
            var ok = p is ["transom", var bay, var level] && IndexOf(uL, bay) is >= 0 and var bi && bi < u.Count - 1 && IndexOf(vL, level) is > 0 and var lj && lj < v.Count - 1;
            if (ok) gaps.Add(g);
            else waiting.Add(p[0] == "mullion" ? $"{g}: cells merge across a mullion once the curtain wall has no drawn boundary." : $"{g}: the segment is not in the grid now; its cells stay apart.");
        }
        // Transom segments left out, their cells kept apart (decision 1227); a mullion's waits, as a merge across one does.
        var openT = new HashSet<string>();
        foreach (var g in edits?.Open ?? [])
        {
            var p = g.Split(':');
            var ok = p is ["transom", var bay, var level] && IndexOf(uL, bay) is >= 0 and var bi && bi < u.Count - 1 && IndexOf(vL, level) is > 0 and var lj && lj < v.Count - 1;
            if (ok) { if (!gaps.Contains(g)) openT.Add(g); }
            else waiting.Add(p[0] == "mullion" ? $"{g}: a mullion is left out once the curtain wall has no drawn boundary." : $"{g}: the segment is not in the grid now; its member stays.");
        }
        if ((edits?.Corners.Count ?? 0) > 0) waiting.Add("The corners' joins stand once the curtain wall has no drawn boundary.");
        var edge = spec.Edge;
        double Left(int i) => i == 0 ? 0 : i == u.Count - 1 ? (edge ? mw : 0) : mw / 2;
        double Right(int i) => i == u.Count - 1 ? 0 : i == 0 ? (edge ? mw : 0) : mw / 2;
        double Below(int j) => j == 0 ? 0 : j == v.Count - 1 ? (edge ? tw : 0) : tw / 2;
        double Above(int j) => j == v.Count - 1 ? 0 : j == 0 ? (edge ? tw : 0) : tw / 2;
        var pieces = new List<CurtainPiece>();
        var off = edge ? tw : 0;
        for (var i = 0; i < u.Count; i++)
        {
            if ((i == 0 || i == u.Count - 1) && !edge) continue;
            // Cut to the boundary where it stands, level at a step (the taller side's), its sides as high as the boundary is there.
            var (a0, a1) = (Left(i), Right(i));
            var (stepL, stepR) = (i == 0 ? TopAt(snapped, u[i], 1) : TopAt(snapped, u[i], -1), i == u.Count - 1 ? TopAt(snapped, u[i], -1) : TopAt(snapped, u[i], 1));
            var step = Math.Abs(stepL - stepR) > 1e-6;
            var zl = step ? Math.Max(stepL, stepR) : TopAt(snapped, Math.Max(u[i] - a0, 0), 1);
            var zr = step ? Math.Max(stepL, stepR) : TopAt(snapped, Math.Min(u[i] + a1, length), -1);
            var outline = new List<Vec2> { new(u[i] - a0, 0), new(u[i] + a1, 0), new(u[i] + a1, Math.Min(zr, height)) };
            // Where the boundary bends over the mullion (an apex, a valley) its top follows.
            if (!step && i > 0 && i < u.Count - 1 && a0 > 0 && a1 > 0 && TopAt(snapped, u[i], 1) is var bend && Math.Abs(bend - (zl + zr) / 2) > 1e-6) outline.Add(new Vec2(u[i], Math.Min(bend, height)));
            outline.Add(new Vec2(u[i] - a0, Math.Min(zl, height)));
            pieces.Add(new CurtainPiece("mullion", $"mullion:{uL[i]}", i, i, a0, a1, 0, Math.Min(Math.Max(Math.Max(zl, zr), outline.Max(q => q.Y)), height), MemberOf(spec, "mullion", uL[i]).Depth, outline,
                Side: i == 0 ? "start" : i == u.Count - 1 ? "end" : null));
        }
        for (var i = 0; i + 1 < u.Count; i++)
        {
            var (t0, t1) = (TopAt(snapped, u[i], 1), TopAt(snapped, u[i + 1], -1));
            var low = Math.Min(t0, t1);
            var (ua, ub) = (u[i] + Right(i), u[i + 1] - Left(i + 1));
            double TopIn(double x) => t0 + (t1 - t0) * (x - u[i]) / (u[i + 1] - u[i]);
            // The levels that fit under the lowest top of the bay (its first, the bottom, as ever); the rest are above its boundary.
            var kept = new List<int> { 0 };
            for (var j = 1; j + 1 < v.Count; j++) if (v[j] + Above(j) <= low - off - 0.05 && !gaps.Contains($"transom:{uL[i]}:{vL[j]}")) kept.Add(j);
            bool Open(int j) => openT.Contains($"transom:{uL[i]}:{vL[j]}");
            foreach (var j in kept)
            {
                if (j == 0 && !edge || Open(j)) continue;
                pieces.Add(new CurtainPiece("transom", $"transom:{uL[i]}:{vL[j]}", i, i + 1, Right(i), Left(i + 1), v[j] - Below(j), v[j] + Above(j), MemberOf(spec, "transom", vL[j]).Depth,
                    Side: j == 0 ? "bottom" : null));
            }
            for (var k = 0; k + 1 < kept.Count; k++)
            {
                var (j, n) = (kept[k], kept[k + 1]);
                pieces.Add(new CurtainPiece("panel", $"panel:{uL[i]}:{vL[j]}", i, i + 1, Right(i), Left(i + 1), v[j] + (Open(j) ? 0 : Above(j)), v[n] - (Open(n) ? 0 : Below(n)), spec.PanelThickness));
            }
            // Above the last transom: the panel up to the boundary, and the member that follows it.
            var za = v[kept[^1]] + (Open(kept[^1]) ? 0 : Above(kept[^1]));
            var (ya, yb) = (TopIn(ua) - off, TopIn(ub) - off);
            if (Clip(ua, ub, za, ya, yb) is { } panel)
                pieces.Add(new CurtainPiece("panel", $"panel:{uL[i]}:top", i, i + 1, Right(i), Left(i + 1), panel.Min(p => p.Y), panel.Max(p => p.Y), spec.PanelThickness, panel));
            if (edge && ub - ua > 1e-6)
            {
                var band = new Vec2[] { new(ua, ya), new(ub, yb), new(ub, yb + off), new(ua, ya + off) };
                pieces.Add(new CurtainPiece("transom", $"transom:{uL[i]}:top", i, i + 1, Right(i), Left(i + 1), Math.Min(ya, yb), Math.Max(ya + off, yb + off), spec.Transom.Depth, band, Side: "top"));
            }
        }
        return new CurtainLayout(u, v, pieces, uL, vL, waiting, uKinds, va.Kinds);
    }

    /// <summary>The part of the quadrilateral under the line from (<paramref name="ua"/>, <paramref name="ya"/>) to (<paramref name="ub"/>, <paramref name="yb"/>) and over <paramref name="z"/>; null when under 20 mm remains.</summary>
    static List<Vec2>? Clip(double ua, double ub, double z, double ya, double yb)
    {
        if (ub - ua < 1e-6 || Math.Max(ya, yb) - z < 0.02) return null;
        if (ya >= z && yb >= z) return [new(ua, z), new(ub, z), new(ub, yb), new(ua, ya)];
        // The line crosses the level: a triangle on the side that stands over it.
        var uc = ua + (ub - ua) * (z - ya) / (yb - ya);
        return ya < z ? [new(uc, z), new(ub, z), new(ub, yb)] : [new(ua, z), new(uc, z), new(ua, ya)];
    }

    /// <summary>A piece with an outline, as a solid: its polygon in the plane of its bay's chord, thick across the wall.</summary>
    static Solid? Outlined(PathCurve c, CurtainLayout l, CurtainPiece p, double baseZ, double? depth = null, double offset = 0, double side = 1)
    {
        if (p.Outline is not { Count: >= 3 } outline) return null;
        Vec2 pa, d;
        double chord, span;
        if (p.I0 == p.I1)
        {
            // A mullion: its polygon along the tangent where it stands.
            (pa, d) = (c.PointAt(l.U[p.I0]), c.TangentAt(l.U[p.I0]));
            (chord, span) = (1, 1);
        }
        else
        {
            var pb = c.PointAt(l.U[p.I1]);
            pa = c.PointAt(l.U[p.I0]);
            chord = (pb - pa).Length;
            span = l.U[p.I1] - l.U[p.I0];
            if (chord < 1e-6 || span < 1e-6) return null;
            d = (pb - pa).Normalized();
        }
        var n = d.Perp * side;
        var t = depth ?? p.Depth;
        Vec3 At(Vec2 q)
        {
            var x = (q.X - l.U[p.I0]) / span * chord;
            var o = pa + d * x - n * (offset + t / 2);
            return new Vec3(o.X, o.Y, baseZ + q.Y);
        }
        var sweep = new Vec3(n.X, n.Y, 0) * t;
        return Prism.Extrude(outline.Select(At).ToList(), null, sweep, p.Role);
    }

    /// <summary>The polygon's area (shoelace), in the wall's own plane.</summary>
    static double Area(IReadOnlyList<Vec2> poly) => Math.Abs(Polygon2.SignedArea(poly));

    /// <summary>
    /// A piece's footprint in plan: a mullion square to the axis at its line, a transom or panel (or a mullion round a door)
    /// straight along its bay's chord; <paramref name="depth"/> across the wall (null: the piece's own), its centre
    /// <paramref name="offset"/> out of the building.
    /// </summary>
    static Vec2[] Footprint(PathCurve c, CurtainLayout l, CurtainPiece p, double? depth = null, double? offset = null, double side = 1)
    {
        Vec2 a, d;
        double x0, x1;
        if (p.Role == "mullion" && p.I0 == p.I1)
        {
            var s = l.U[p.I0];
            (a, d) = (c.PointAt(s), c.TangentAt(s));
            (x0, x1) = (-p.A0, p.A1);
        }
        else
        {
            var (pa, pb) = (c.PointAt(l.U[p.I0]), c.PointAt(l.U[p.I1]));
            (a, d) = (pa, (pb - pa).Normalized());
            (x0, x1) = (p.A0, (pb - pa).Length - p.A1);
        }
        var n = d.Perp * ((depth ?? p.Depth) / 2);
        a -= d.Perp * side * (offset ?? p.Offset);
        return [a + d * x0 - n, a + d * x1 - n, a + d * x1 + n, a + d * x0 + n];
    }

    /// <summary>
    /// A mullion or transom with a library profile, as a solid: a mullion's section in plan, its x along the wall and its y out of
    /// the building (the wall's right), up its height; a transom's standing across its bay, its x up. Null for a panel or a plain member.
    /// </summary>
    static Solid? Member(CurtainSpec spec, Entity w, PathCurve c, CurtainLayout l, CurtainPiece p, double baseZ, double side = 1)
    {
        var (section, place) = StyleOf(spec, w, p);
        var outlines = p.Role is "mullion" or "transom" ? MemberOutline.Of(section.Profile) : [];
        // A plain box moved or turned by a place of its own is its rectangle, placed likewise.
        if (outlines.Count == 0 && place is { IsDefault: false } && p.Role is "mullion" or "transom")
            outlines = [new MemberOutline(
                [new(-section.Width / 2, -section.Depth / 2), new(section.Width / 2, -section.Depth / 2), new(section.Width / 2, section.Depth / 2), new(-section.Width / 2, section.Depth / 2)], [])];
        if (outlines.Count == 0) return null;
        if (place != null) outlines = place.Apply(outlines);
        var solids = new List<Solid>();
        foreach (var o in outlines)
        {
            Func<Vec2, Vec3> At;
            Vec3 sweep;
            if (p.Role == "mullion")
            {
                var s = l.U[p.I0];
                var (a, d) = (c.PointAt(s), c.TangentAt(s));
                var mid = (p.A1 - p.A0) / 2;
                At = q => (a + d * (mid + q.X) - d.Perp * side * q.Y).At(baseZ + p.Z0);
                sweep = new Vec3(0, 0, p.Z1 - p.Z0);
            }
            else
            {
                var (pa, pb) = (c.PointAt(l.U[p.I0]), c.PointAt(l.U[p.I1]));
                var d = (pb - pa).Normalized();
                var start = pa + d * p.A0;
                var zc = baseZ + (p.Z0 + p.Z1) / 2;
                At = q => new Vec3(start.X - d.Perp.X * side * q.Y, start.Y - d.Perp.Y * side * q.Y, zc + q.X);
                var run = (pb - pa).Length - p.A0 - p.A1;
                if (run <= 1e-6) return null;
                sweep = new Vec3(d.X, d.Y, 0) * run;
            }
            if (Prism.Extrude(o.Outer.Select(At).ToList(), o.Holes.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList(), sweep, p.Role) is { } solid) solids.Add(solid);
        }
        return solids.Count > 0 ? Openings.Combine(solids, p.Role) : null;
    }

    /// <summary>The key a curtain wall keeps the styles of its chosen members under (report #128): by piece (<c>mullion:3</c>), or by role (<c>mullion</c>, <c>transom</c>: every one of them).</summary>
    public const string MemberStylesKey = "memberStyles";

    /// <summary>
    /// A member's section and place: its own style on the wall (by its key, else by its role), over its type's. A style gives a library
    /// profile (<c>profile</c>, a section's JSON), <c>plain</c> (the type's profile left off) and a <c>place</c> replacing the type's.
    /// </summary>
    internal static (CurtainSection Section, MemberPlace? Place) StyleOf(CurtainSpec spec, Entity w, CurtainPiece p)
    {
        // The line it stands on (a mullion) or runs along (a transom): its division may give it a section of its own (decision 1253, D4).
        var parts = p.Key.Split(':');
        var onLine = p.Role == "mullion" && parts.Length >= 2 ? parts[1] : p.Role == "transom" && parts.Length >= 3 ? parts[2] : null;
        var type = p.Role is "mullion" or "transom" && onLine != null ? MemberOf(spec, p.Role, onLine) : p.Role == "mullion" ? spec.Mullion : p.Role == "transom" ? spec.Transom : default;
        // A boundary member takes the boundary's or the edge rails' own section and place (forum topic 420, U0: as the layout sizes it).
        if (p.Role is "mullion" or "transom" && EdgeSection(spec, p) is { } edge) type = edge;
        // The wall's own louvre angle (U1) turns its transoms or mullions over the type's place.
        var typePlace = Louvred(w, p, type.Place);
        var style = w.Attrs[MemberStylesKey] is JsonObject all ? StyleKeys(spec, p).Select(k => all[k]).FirstOrDefault(x => x != null) as JsonObject : null;
        if (style == null) return (type, typePlace);
        var section = type;
        if (style["plain"] is JsonValue pl && pl.TryGetValue<bool>(out var plain) && plain) section = new CurtainSection(type.Width, type.Depth);
        else if (style["profile"] is JsonObject prof) section = new CurtainSection(Json.Number(prof["width"]) ?? type.Width, Json.Number(prof["depth"]) ?? type.Depth, prof);
        var place = style["place"] is JsonObject po ? MemberPlace.From(po) : typePlace;
        return (section, place);
    }

    /// <summary>The section a boundary member stands in (decisions 979, 1094): the end mullions the boundary's, the bottom and top the edge rails', else the boundary's; null for any other piece, or a type without one.</summary>
    internal static CurtainSection? EdgeSection(CurtainSpec spec, CurtainPiece p) => p.Side switch
    {
        "start" or "end" => spec.Boundary,
        "bottom" or "top" => spec.EdgeRails ?? spec.Boundary,
        _ => null,
    };

    /// <summary>A curtain wall's own louvre angle (forum topic 420, U1; degrees, as a curtain system's <c>louvre</c>): 0 or missing, none.</summary>
    public const string LouvreKey = "louvre";
    /// <summary>Which members its louvre angle turns: <c>transom</c> (missing) or <c>mullion</c>.</summary>
    public const string LouvreOnKey = "louvreOn";

    /// <summary>The place a member takes from its wall's louvre angle: the type's turned by it, for the inner members of the role it turns.</summary>
    static MemberPlace? Louvred(Entity w, CurtainPiece p, MemberPlace? place)
    {
        var angle = w.NumOrNull(LouvreKey) ?? 0;
        if (Math.Abs(angle) < 1e-9 || p.Side != null || p.Plain) return place;
        if (p.Role != (w.Str(LouvreOnKey) == "mullion" ? "mullion" : "transom")) return place;
        var b = place ?? new MemberPlace();
        return b with { Rotate = ((b.Rotate + angle) % 360 + 360) % 360 };
    }

    /// <summary>
    /// The keys a member's style is looked up by, first found wins: its own (<c>mullion:3</c>); a run of a mullion after a segment taken
    /// out (<c>mullion:3:a1</c>, decision 1175) its line's; every member of its further division (<c>division:b</c>, decision 1253); its role's.
    /// </summary>
    /// <para>A boundary member (forum topic 420, U1): the bottom one's <c>sill</c>, the top one's <c>head</c>, then <c>boundary</c> (the end
    /// mullions, and the bottom and top members of a type without edge rails), before its role's.</para>
    internal static IEnumerable<string> StyleKeys(CurtainSpec spec, CurtainPiece p)
    {
        var parts = p.Key.Split(':');
        yield return p.Key;
        if (p.Role == "mullion" && parts is [_, var l, _]) yield return $"mullion:{l}";
        var onLine = p.Role == "mullion" && parts.Length >= 2 ? parts[1] : p.Role == "transom" && parts.Length >= 3 ? parts[2] : null;
        if (onLine != null && CurtainGrid.DivisionOf(onLine) is { } did) yield return $"division:{did}";
        if (p.Side == "bottom") yield return "sill";
        if (p.Side == "top") yield return "head";
        if (p.Side is "start" or "end" || p.Side is "bottom" or "top" && spec.EdgeRails == null) yield return "boundary";
        yield return p.Role;
    }

    /// <summary>The role keys a curtain wall's members may be styled by, besides their pieces' own: every mullion, transom, boundary member, sill or head.</summary>
    public static readonly string[] RoleKeys = ["mullion", "transom", "boundary", "sill", "head"];

    internal static double Base(IModelView m, Entity w) => Spatial.Base(m, w);

    /// <summary>
    /// The section of a mullion (<paramref name="role"/> <c>mullion</c>, on line <paramref name="label"/> along) or a transom (on level
    /// <paramref name="label"/> up): its further division's member when that division names one (decision 1253, D4: a shop front's
    /// deeper lower transoms), its place the type's; else the type's mullion or transom.
    /// </summary>
    internal static CurtainSection MemberOf(CurtainSpec spec, string role, string label)
    {
        var type = role == "mullion" ? spec.Mullion : spec.Transom;
        if (CurtainGrid.DivisionOf(label) is not { } id) return type;
        var grid = role == "mullion" ? spec.U : spec.V;
        return grid.Further.FirstOrDefault(d => d.Id == id)?.Member is { } m ? m with { Place = m.Place ?? type.Place } : type;
    }

    public static ElementGeometry Geometry(Entity w, IModelView m, IServices? services = null)
    {
        var c = PathCurve.Of(w);
        var height = w.Num("height", Walls.DefaultHeight);
        if (c.Chord < 0.1) return new ElementGeometry([], Diagnostics: ["The curtain wall has no length."]);
        var spec = SpecOf(m, w);
        // Its boundary: its own drawn one and, attached to a roof or a body over it (forum topic 332), their underside, the lower winning.
        var profile = ProfileOf(m, w, services);
        var z = Base(m, w);
        var grid = Layout(spec, c.Length, height, profile, CurtainGridEdits.Of(w));
        var problems = Fit(spec, grid, c.Length) is { } p ? new List<string> { p } : [];
        // The grid edits that cannot stand now (decision 1175): kept, and said.
        foreach (var waiting in grid.Waiting ?? []) problems.Add($"A grid edit waits: {waiting}");
        // What its top is attached to (forum topic 332): gone, or a circle of attachments.
        if ((w.Str("roofTop") == "attach" || w.Attrs[WallTops.GoneKey] != null) && WallTops.Problem(m, w, services) is { } attached) problems.Add(attached);
        // Flipped (decision 1174): out of the building is the axis' left.
        var side = CurtainReference.Side(w);
        // Its doors in their cells (report #133), with the glazing and framing round them.
        var layout = CurtainCells.Built(m, w, spec, grid, c, problems);
        var parts = new List<GeometryPart>();
        var plan = new List<PlanItem>();
        // The materials by name (report #76), each giving its colour; without one, the type's colours.
        string? Mat(string? name) => name != null ? Materials.Find(m, name)?.Id : null;
        var frameMat = Mat(spec.FrameMaterial);
        var infillMat = Mat(spec.PanelKind == "glass" ? spec.GlassMaterial : spec.OpaqueMaterial);
        var frameColor = frameMat != null ? Materials.ColorOf(m, frameMat) : spec.FrameColor;
        var infill = infillMat != null ? Materials.ColorOf(m, infillMat) : spec.PanelKind == "glass" ? spec.GlassColor : spec.OpaqueColor;
        foreach (var piece in layout.Pieces)
        {
            if (!(piece.Z1 - piece.Z0 > 1e-9)) continue;
            var fp = Footprint(c, layout, piece, side: side);
            // A cell's own panel type (report #133): its sheet, or its frame round its infill, or nothing.
            if (piece.Role == "panel" && CurtainCells.PanelOf(m, w, CurtainCells.CellKeyOf(piece.Key)) is ({ } own, { } ownType))
            {
                // A fixed louvre bank (forum topic 420, U2): its blades and carriers, laid by LouvreBanks in the cell between its members' faces.
                if (own.Kind == "louvre")
                {
                    var laid = LouvreLaid(c, layout, piece, own);
                    if (laid.Problem != null) { problems.Add($"{piece.Key}: {laid.Problem}"); continue; }
                    var (la, lb) = (c.PointAt(layout.U[piece.I0]), c.PointAt(layout.U[piece.I1]));
                    var ld = (lb - la).Normalized();
                    var lp = ld.Perp * side;
                    Vec3 At(double x, double y, double up) => (la + ld * x - lp * y).At(z + up);
                    var glassBlade = own.LouvreOf.Blade == "glass";
                    var bladeMat = glassBlade ? Mat(own.Material ?? spec.GlassMaterial) : Mat(own.Material) ?? frameMat;
                    var bladeColor = bladeMat != null ? Materials.ColorOf(m, bladeMat) : glassBlade ? spec.GlassColor : frameColor;
                    foreach (var (role, k, body) in CurtainLouvres.Solids(laid, At))
                        parts.Add(new GeometryPart($"{ownType.Name} {(role == "blade" ? "blade" : "carrier")}", role == "blade" ? bladeColor : frameColor, body, role == "blade" ? bladeMat : frameMat,
                            $"{piece.Key}:{role}:{k}") { Ifc = CurtainLouvres.IfcOf(role) });
                    if (piece.Z0 <= PlanCut && piece.Z1 > PlanCut)
                        foreach (var (pts, closed, min, max) in CurtainLouvres.Plan(laid, PlanCut))
                            plan.Add(new PlanItem(closed ? "cut" : "symbol", closed, pts.Select(q => la + ld * q.X - lp * q.Y).ToList(), min, max));
                    continue;
                }
                var made = Panel(m, spec, own, ownType.Name, c, layout, piece, z, Mat, frameMat, frameColor, side);
                parts.AddRange(made);
                if (made.Count > 0 && piece.Z0 <= PlanCut && piece.Z1 > PlanCut) plan.Add(new PlanItem("symbol", true, Footprint(c, layout, piece, own.Kind == "framed" ? own.FrameDepth : own.Thickness, own.Offset, side)));
                continue;
            }
            // A library profile's real outline (decision 417), butted at the grid as a plain member is; a plain box without one.
            // A boundary member and a panel under a profile: their polygon; a library profile's mullion stays its own shape (cut flat).
            var member = piece.Plain ? null : piece.Outline == null || piece.Role == "mullion" ? Member(spec, w, c, layout, piece, z, side) : null;
            if ((member ?? Outlined(c, layout, piece, z, side: side) ?? Prism.ExtrudeFootprint(fp, z + piece.Z0, piece.Z1 - piece.Z0, piece.Role)) is not { } solid) continue;
            var name = piece.Role switch { "mullion" => "Mullion", "transom" => "Transom", _ => spec.PanelKind == "glass" ? "Glass panel" : "Panel" };
            parts.Add(new GeometryPart(name, piece.Role == "panel" ? infill : frameColor, solid, piece.Role == "panel" ? infillMat : frameMat, piece.Key));
            // In plan: the mullions cut, the panels at the cut height as thin bands.
            if (piece.Role == "mullion") plan.Add(new PlanItem("cut", true, fp));
            else if (piece.Role == "panel" && piece.Z0 <= PlanCut && piece.Z1 > PlanCut) plan.Add(new PlanItem("symbol", true, fp));
        }
        // Pieces renamed by the upgrade to stable bend keys keep the GlobalIds they were exported with (decision 1557).
        if (w.Attrs[IdLabelsKey] is JsonObject idLabels && idLabels.Count > 0)
            for (var i = 0; i < parts.Count; i++)
                if (parts[i].Key is { } key && IdKeyOf(idLabels, key) is var idKey && idKey != key) parts[i] = parts[i] with { IdKey = idKey };
        // The axis, where a click picks it.
        plan.Add(new PlanItem("hit", false, c.Line(0, c.Length, 0)));
        return new ElementGeometry(parts, plan, [c.Start, c.End, c.PointAt(c.Length / 2)], problems.Count > 0 ? problems : null);
    }

    /// <summary>
    /// A louvre panel laid in its cell (forum topic 420, U2): the cell between its members' faces along its bay's chord (x from the bay's
    /// first line), a trimmed cell (#127) by its outline there.
    /// </summary>
    internal static CurtainLouvres.Laid LouvreLaid(PathCurve c, CurtainLayout l, CurtainPiece p, CurtainPanelSpec ps)
    {
        var chord = (c.PointAt(l.U[p.I1]) - c.PointAt(l.U[p.I0])).Length;
        var clear = p.Clear ?? new CurtainClear(p.A0, p.A1, p.Z0, p.Z1);
        var rect = new CellRect(clear.A0, chord - clear.A1, clear.Z0, clear.Z1);
        if (p.Outline is not { Count: >= 3 } o) return CurtainLouvres.Lay(ps, rect);
        var span = Math.Max(l.U[p.I1] - l.U[p.I0], 1e-9);
        var outline = o.Select(q => new Vec2((q.X - l.U[p.I0]) * chord / span, q.Y)).ToList();
        return CurtainLouvres.Lay(ps, new CellRect(outline.Min(q => q.X), outline.Max(q => q.X), outline.Min(q => q.Y), outline.Max(q => q.Y)), outline);
    }

    /// <summary>
    /// The labels along a curtain wall's pieces were exported under before the upgrade to stable bend keys renamed them (decision 1557):
    /// { label now: label then }, so <c>panel:3.1:0</c>, once <c>panel:4:0</c>, keeps its GlobalId. Written once, by
    /// <see cref="CurtainBendKeysUpgrade"/>, only on a wall whose labels it changed.
    /// </summary>
    public const string IdLabelsKey = "idLabels";

    /// <summary>
    /// The key a piece's GlobalId comes from (<see cref="GeometryPart.IdKey"/>): its line's or bay's label as it was before the upgrade
    /// (<see cref="IdLabelsKey"/>); a label that is not renamed but was then another line's (one laid since) is marked apart, so no two
    /// pieces ever share an id.
    /// </summary>
    internal static string IdKeyOf(JsonObject idLabels, string key)
    {
        var parts = key.Split(':');
        if (parts.Length < 2 || parts[0] is not ("mullion" or "transom" or "panel" or "frame")) return key;
        if ((string?)idLabels[parts[1]] is { } then) parts[1] = then;
        else if (idLabels.Any(x => (string?)x.Value == parts[1])) parts[1] += "~";
        else return key;
        return string.Join(':', parts);
    }

    /// <summary>
    /// A panel of a panel type (report #133) in its cell: a sheet its thickness, its centre its offset out of the building; framed, a
    /// frame round the cell (<c>frame:…</c>, a part of its own) and the infill inside it set back from the frame's outer face (under a
    /// boundary, or in a cell too small for the frame, the infill alone where it would be); empty, nothing.
    /// </summary>
    static List<GeometryPart> Panel(IModelView m, CurtainSpec spec, CurtainPanelSpec ps, string name, PathCurve c, CurtainLayout l, CurtainPiece p, double z,
        Func<string?, string?> mat, string? typeFrameMat, string typeFrameColor, double side = 1)
    {
        var o = new List<GeometryPart>();
        if (ps.Sheet is not { } sheet) return o;
        var infillMat = mat(ps.Material ?? (sheet == "glass" ? spec.GlassMaterial : spec.OpaqueMaterial));
        var infillColor = infillMat != null ? Materials.ColorOf(m, infillMat) : sheet == "glass" ? spec.GlassColor : spec.OpaqueColor;
        var (pa, pb) = (c.PointAt(l.U[p.I0]), c.PointAt(l.U[p.I1]));
        var chord = (pb - pa).Length;
        var (x0, x1) = (p.A0, chord - p.A1);
        var fw = ps.FrameWidth;
        // The frame's faces across the wall, out of the building; the infill's, set back from its outer face.
        var (fy0, fy1) = (ps.Offset - ps.FrameDepth / 2, ps.Offset + ps.FrameDepth / 2);
        var (iy0, iy1) = (fy1 - ps.Inset - ps.Thickness, fy1 - ps.Inset);
        var frameMat = ps.FrameMaterial != null ? mat(ps.FrameMaterial) : typeFrameMat;
        var frameColor = frameMat != null ? Materials.ColorOf(m, frameMat) : typeFrameColor;
        var d = (pb - pa).Normalized();
        // Out of the building: the wall's right, its left when it is flipped (decision 1174).
        var perp = d.Perp * side;
        // A cell trimmed by the boundary (#127): the frame along its outline, a frame's width in from each side, the infill inside.
        if (ps.Kind == "framed" && p.Outline is { Count: >= 3 } outline)
        {
            var span = Math.Max(l.U[p.I1] - l.U[p.I0], 1e-9);
            var outer = outline.Select(q => new Vec2((q.X - l.U[p.I0]) * chord / span, q.Y)).ToList();
            if (InsetConvex(outer, fw) is { } inner)
            {
                Vec3 At(Vec2 q, double y) => (pa + d * q.X - perp * y).At(z + q.Y);
                IReadOnlyList<Vec3> Ring(List<Vec2> r, double y) => r.Select(q => At(q, y)).ToList();
                var through = new Vec3(perp.X, perp.Y, 0);
                if (Prism.Extrude(Ring(outer, fy1), [Ring(inner, fy1)], through * ps.FrameDepth, "frame") is { } band)
                    o.Add(new GeometryPart(name + " frame", frameColor, band, frameMat, "frame" + p.Key["panel".Length..]));
                if (Prism.Extrude(Ring(inner, iy1), null, through * ps.Thickness, "panel") is { } sheetSolid)
                    o.Add(new GeometryPart(name, infillColor, sheetSolid, infillMat, p.Key));
                return o;
            }
        }
        var framed = ps.Kind == "framed" && p.Outline == null && x1 - x0 > 2 * fw + 0.02 && p.Z1 - p.Z0 > 2 * fw + 0.02;
        if (!framed)
        {
            var off = ps.Kind == "framed" ? (iy0 + iy1) / 2 : ps.Offset;
            if ((Outlined(c, l, p, z, ps.Thickness, off, side) ?? Prism.ExtrudeFootprint(Footprint(c, l, p, ps.Thickness, off, side), z + p.Z0, p.Z1 - p.Z0, "panel")) is { } solid)
                o.Add(new GeometryPart(name, infillColor, solid, infillMat, p.Key));
            return o;
        }
        // A box along the chord from xa to xb, up from za to zb, out of the building from ya to yb.
        Solid? Box(double xa, double xb, double za, double zb, double ya, double yb, string tag)
        {
            Vec2 P(double x, double y) => pa + d * x - perp * y;
            return Prism.ExtrudeFootprint([P(xa, yb), P(xb, yb), P(xb, ya), P(xa, ya)], z + za, zb - za, tag);
        }
        var ring = new[]
        {
            Box(x0, x0 + fw, p.Z0, p.Z1, fy0, fy1, "frame"), Box(x1 - fw, x1, p.Z0, p.Z1, fy0, fy1, "frame"),
            Box(x0 + fw, x1 - fw, p.Z0, p.Z0 + fw, fy0, fy1, "frame"), Box(x0 + fw, x1 - fw, p.Z1 - fw, p.Z1, fy0, fy1, "frame"),
        }.OfType<Solid>().ToList();
        if (ring.Count > 0) o.Add(new GeometryPart(name + " frame", frameColor, Openings.Combine(ring, "frame"), frameMat, "frame" + p.Key["panel".Length..]));
        if (Box(x0 + fw, x1 - fw, p.Z0 + fw, p.Z1 - fw, iy0, iy1, "panel") is { } infill) o.Add(new GeometryPart(name, infillColor, infill, infillMat, p.Key));
        return o;
    }

    /// <summary>
    /// A convex outline taken <paramref name="by"/> in from every side (each side moved inwards, the corners where the moved sides
    /// meet); null when it closes up (a cell too small or too sharp for the frame), so the panel is its infill alone.
    /// </summary>
    internal static List<Vec2>? InsetConvex(IReadOnlyList<Vec2> poly, double by)
    {
        var p = new List<Vec2>();
        foreach (var q in poly) if (p.Count == 0 || (q - p[^1]).Length > 1e-6) p.Add(q);
        if (p.Count > 2 && (p[0] - p[^1]).Length <= 1e-6) p.RemoveAt(p.Count - 1);
        if (p.Count < 3) return null;
        if (Polygon2.SignedArea(p) < 0) p.Reverse();
        var n = p.Count;
        // Each side moved in (the shared mitred offset, Polygon2.Offset), the corners where the moved sides meet.
        var o = Polygon2.Offset(p, [-by]).ToList();
        // Closed up: the inner outline turned over, or a side of it running backwards.
        if (Polygon2.SignedArea(o) < 1e-4) return null;
        for (var k = 0; k < n; k++)
            if (Vec2.Dot(o[(k + 1) % n] - o[k], p[(k + 1) % n] - p[k]) < -1e-9) return null;
        return o;
    }

    /// <summary>What it cuts a wall it is drawn in with: its band, as deep as a thick wall, up its height.</summary>
    public static Solid? Envelope(Entity w, IModelView m)
    {
        var c = PathCurve.Of(w);
        if (c.Chord < 0.1) return null;
        const double half = 0.35;
        // A curved one set in a wall (both its ends in the wall: forum topic 380, decision 1165): the wall between its ends goes
        // too, as it does under a straight one; its band and the segment between the arc and its chord, past the chord by the band.
        var footprint = c.IsArc && InWall(m, w, c) ? Segment(c, half) : c.Band(_ => 0, _ => c.Length, -half, half);
        // Under a boundary (drawn, or a roof's: decision 1495), straight: the elevation under it, so no hole is left above a sloped top.
        if (!c.IsArc && ProfileOf(m, w) is { } top)
        {
            var dir = (c.End - c.Start).Normalized();
            var z0 = Base(m, w);
            Vec3 At(double u, double v) { var q = c.Start + dir * u - dir.Perp * half; return new Vec3(q.X, q.Y, z0 + v); }
            var ring = new List<Vec3> { At(0, 0), At(c.Length, 0) };
            ring.AddRange(Enumerable.Reverse(top).Select(p => At(p.U, p.V)));
            var clean = new List<Vec3>();
            foreach (var q in ring) if (clean.Count == 0 || (q - clean[^1]).Length > 1e-9) clean.Add(q);
            if (clean.Count > 3 && (clean[0] - clean[^1]).Length < 1e-9) clean.RemoveAt(clean.Count - 1);
            if (Prism.Extrude(clean, null, new Vec3(dir.Perp.X, dir.Perp.Y, 0) * (2 * half), "curtain") is { } under) return under;
        }
        return Prism.ExtrudeFootprint(footprint, Base(m, w), w.Num("height", Walls.DefaultHeight), "curtain");
    }

    /// <summary>An arc's band <paramref name="half"/> out on its bulging side, closed by its chord moved <paramref name="half"/> the other way, its ends square to the arc.</summary>
    internal static List<Vec2> Segment(PathCurve c, double half)
    {
        var bulge = c.PointAt(c.Length / 2) - (c.Start + c.End) * 0.5;
        var dir = bulge.Length > 1e-9 ? bulge.Normalized() : c.TangentAt(c.Length / 2).Perp;
        var outward = Vec2.Dot(dir, c.TangentAt(c.Length / 2).Perp) > 0 ? half : -half;
        // Its ends square to the arc, as its own body ends, so what is left of the wall meets the curtain wall's end.
        var o = c.Line(0, c.Length, outward);
        o.Add(c.End);
        o.Add(c.End - dir * half);
        o.Add(c.Start - dir * half);
        o.Add(c.Start);
        return [.. Polygon2.EnsureCcw(o)];
    }

    /// <summary>Whether both ends of a curtain wall lie in one straight wall of its storey (within a centimetre of its faces).</summary>
    static bool InWall(IModelView m, Entity w, PathCurve c)
    {
        var storey = Spatial.StoreyOf(m, w.Id)?.Id;
        foreach (var wall in m.OfClass(IfcClass.Wall))
        {
            if (PathCurve.Of(wall).IsArc || Spatial.StoreyOf(m, wall.Id)?.Id != storey || Walls.Frame(wall, m) is not { } f) continue;
            var along = f.End - f.Start;
            var length = along.Length;
            if (length < 1e-9) continue;
            var dir = along * (1 / length);
            bool Inside(Vec2 p)
            {
                var (x, y) = (Vec2.Dot(p - f.Start, dir), Vec2.Dot(p - f.Start, dir.Perp));
                return x >= -0.01 && x <= length + 0.01 && y >= f.YMin - 0.01 && y <= f.YMax + 0.01;
            }
            if (Inside(c.Start) && Inside(c.End)) return true;
        }
        return false;
    }

    /// <summary>
    /// What a curtain wall bounds rooms with (forum topic 380, decision 1165): a band along it as deep as its members and panels
    /// stand across its axis, a few millimetres past its ends so it closes on the walls it stands between; not its cutter's band,
    /// 70 cm deep whatever its members, which stepped into a room along its whole width.
    /// </summary>
    sealed class RoomBoundary : IRoomBoundary
    {
        public bool Covers(string ifcClass) => ifcClass == Class;
        public IReadOnlyList<Vec2>? Footprint(Entity element, IModelView model) => RoomFootprint(element, model);
    }

    public static List<Vec2>? RoomFootprint(Entity w, IModelView m)
    {
        var c = PathCurve.Of(w);
        if (c.Chord < 0.1) return null;
        var (_, _, layout) = LayoutOf(m, w);
        double y0 = double.MaxValue, y1 = double.MinValue;
        foreach (var p in layout.Pieces)
            foreach (var q in Footprint(c, layout, p))
            {
                var s = c.Project(q);
                var y = Vec2.Dot(q - c.PointAt(s), c.TangentAt(s).Perp);
                (y0, y1) = (Math.Min(y0, y), Math.Max(y1, y));
            }
        if (!(y1 > y0)) return null;
        const double past = 0.005;
        var left = c.Line(0, c.Length, y1);
        var right = c.Line(0, c.Length, y0);
        var (t0, t1) = (c.TangentAt(0), c.TangentAt(c.Length));
        left[0] -= t0 * past; right[0] -= t0 * past;
        left[^1] += t1 * past; right[^1] += t1 * past;
        right.Reverse();
        return [.. Polygon2.EnsureCcw([.. left, .. right])];
    }

    public static IEnumerable<QuantitySet> Quantities(Entity w, ElementGeometry? g, IModelView m)
    {
        if (g == null || g.Parts.Count == 0) yield break;
        var c = PathCurve.Of(w);
        var height = w.Num("height", Walls.DefaultHeight);
        var spec = SpecOf(m, w);
        var profile = ProfileOf(m, w);
        var layout = CurtainCells.Built(m, w, spec, Layout(spec, c.Length, height, profile, CurtainGridEdits.Of(w)), c, null);
        // Under a boundary: the height of its highest point, the side area under it.
        var gross = c.Length * height;
        if (profile != null)
        {
            height = Math.Max(height, profile.Max(p => p.V));
            gross = Enumerable.Range(0, profile.Count - 1).Sum(i => (profile[i + 1].U - profile[i].U) * (profile[i].V + profile[i + 1].V) / 2);
        }
        yield return new QuantitySet("Qto_CurtainWallQuantities",
        [
            new("Length", c.Length, "LENGTH"),
            new("Height", height, "LENGTH"),
            new("GrossSideArea", gross, "AREA", "Gross side area"),
        ]);
        // An open cell (an empty panel type, report #133) has no panel; a louvre panel (forum topic 420, U2) is counted apart.
        CurtainPanelSpec? Own(CurtainPiece p) => CurtainCells.PanelOf(m, w, CurtainCells.CellKeyOf(p.Key)).Spec;
        var panels = layout.Pieces.Where(p => p.Role == "panel" && Own(p)?.Kind is not ("empty" or "louvre")).ToList();
        var louvres = layout.Pieces.Where(p => p.Role == "panel" && Own(p)?.Kind == "louvre").Select(p => LouvreLaid(c, layout, p, Own(p)!)).Where(x => x.Problem == null).ToList();
        double Chord(CurtainPiece p) => (c.PointAt(layout.U[p.I1]) - c.PointAt(layout.U[p.I0])).Length;
        double Along(CurtainPiece p) => Chord(p) - p.A0 - p.A1;
        // A piece that follows the boundary: its area from its outline (the chord over the arc), its length along the top.
        double AreaOf(CurtainPiece p) => p.Outline is { } o ? Area(o) * Chord(p) / Math.Max(layout.U[p.I1] - layout.U[p.I0], 1e-9) : Along(p) * (p.Z1 - p.Z0);
        double RunOf(CurtainPiece p) => p.Outline is { Count: 4 } o ? (new Vec2((o[1].X - o[0].X) * Chord(p) / Math.Max(layout.U[p.I1] - layout.U[p.I0], 1e-9), o[1].Y - o[0].Y)).Length : Along(p);
        var parts = new List<Quantity>
        {
            new("Mullions", layout.Pieces.Count(p => p.Role == "mullion"), "COUNT"),
            new("MullionLength", layout.Pieces.Where(p => p.Role == "mullion").Sum(p => p.Z1 - p.Z0), "LENGTH", "Mullion length"),
            new("TransomLength", layout.Pieces.Where(p => p.Role == "transom").Sum(RunOf), "LENGTH", "Transom length"),
            new("Panels", panels.Count, "COUNT"),
            new(spec.PanelKind == "glass" ? "GlassArea" : "PanelArea", panels.Sum(AreaOf), "AREA", spec.PanelKind == "glass" ? "Glass area" : "Panel area"),
        };
        // Louvre panels (U2): their blades, length, area and free ventilation area at the angle they stand at.
        if (louvres.Count > 0)
        {
            parts.Add(new("LouvrePanels", louvres.Count, "COUNT", "Louvre panels"));
            parts.Add(new("LouvreBlades", louvres.Sum(x => x.Blades.Count), "COUNT", "Louvre blades"));
            parts.Add(new("LouvreBladeLength", louvres.Sum(x => x.BladeLength), "LENGTH", "Louvre blade length"));
            parts.Add(new("LouvreBladeArea", louvres.Sum(x => x.BladeArea), "AREA", "Louvre blade area"));
            parts.Add(new("LouvreFreeArea", louvres.Sum(x => x.FreeArea), "AREA", "Louvre free area"));
        }
        // The open area ratio (U1), as a curtain system's: once the wall has open cells, louvre panels or a louvre angle of its own, the
        // part of its side area neither a panel nor a member covers seen square to it (a member turned θ covers width × cos θ + depth × sin θ).
        var anyOpen = layout.Pieces.Any(p => p.Role == "panel" && Own(p)?.Kind is "empty" or "louvre");
        if ((anyOpen || Math.Abs(w.NumOrNull(LouvreKey) ?? 0) > 1e-9) && gross > 1e-9)
        {
            double Cover(CurtainPiece p)
            {
                var (section, place) = StyleOf(spec, w, p);
                var turn = (place?.Rotate ?? 0) * Math.PI / 180;
                var face = Math.Abs(section.Width * Math.Cos(turn)) + Math.Abs(section.Depth * Math.Sin(turn));
                return (p.Role == "mullion" ? p.Z1 - p.Z0 : RunOf(p)) * face;
            }
            var covered = panels.Sum(AreaOf) + louvres.Sum(x => (x.Bank.Cell.X1 - x.Bank.Cell.X0) * (x.Bank.Cell.Z1 - x.Bank.Cell.Z0) - x.FreeArea)
                + layout.Pieces.Where(p => p.Role is "mullion" or "transom").Sum(Cover);
            parts.Add(new("OpenAreaRatio", Math.Clamp(1 - covered / gross, 0, 1), "REAL", "Open area ratio"));
        }
        yield return new QuantitySet("Lapin_CurtainWallParts", parts);
    }
}
