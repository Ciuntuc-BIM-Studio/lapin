using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Transport;

/// <summary>
/// An escalator's or a moving walkway's own attributes (GitHub issue #4, docs/plan-escalators.md), read with their defaults.
/// Every size is indicative: the maker's data and EN 115-1 decide.
/// </summary>
public sealed class EscalatorSpec
{
    public static readonly string[] Conveyors = ["escalator", "walkway"];
    public static readonly string[] Directions = ["up", "down"];
    public static readonly string[] Balustrades = ["glass", "metal"];

    /// <summary>The depth of a flat step (or pallet) at a landing, the length of a landing plate and of the curve into the incline (indicative).</summary>
    public const double StepDepth = 0.4, LandingPlate = 1.0, Transition = 0.6;
    /// <summary>How thick the step band is under its noses, how high the deck (skirt) stands over them, the balustrade's thickness.</summary>
    public const double StepBand = 0.12, Deck = 0.1;
    /// <summary>The clear height over the steps the floor above must leave open (EN 115-1: 2.30 m).</summary>
    public const double Headroom = 2.3;

    readonly JsonObject a;
    public EscalatorSpec(JsonObject? attrs) => a = attrs ?? [];

    double N(string k, double d) => Json.Number(a[k]) ?? d;
    string S(string k, string[] allowed, string d) => a[k] is JsonValue v && v.TryGetValue<string>(out var s) && allowed.Contains(s) ? s : d;

    public string Conveyor => S("conveyor", Conveyors, "escalator");
    public bool Walkway => Conveyor == "walkway";
    public string Predefined => Walkway ? "MOVINGWALKWAY" : "ESCALATOR";
    public double Inclination => Math.Clamp(N("inclination", Walkway ? 0 : 30), 0, Walkway ? 12 : 35);
    /// <summary>Horizontal: a walkway of under half a degree.</summary>
    public bool Horizontal => Inclination < 0.5;
    /// <summary>The step's (escalator) or pallet's (walkway) width.</summary>
    public double Width => Walkway ? Math.Clamp(N("palletWidth", 1.0), 0.58, 1.65) : Math.Clamp(N("stepWidth", 1.0), 0.58, 1.1);
    public int FlatSteps => (int)Math.Clamp(Math.Round(N("flatSteps", 2)), 1, 6);
    public double Speed => Math.Clamp(N("speed", 0.5), 0.1, 1.0);
    public string Direction => S("direction", Directions, "up");
    public string Balustrade => S("balustrade", Balustrades, "glass");
    public double HandrailHeight => Math.Clamp(N("handrailHeight", 0.9), 0.85, 1.1);
    public double TrussDepth => Math.Clamp(N("trussDepth", Walkway && Horizontal ? 0.45 : 1.1), 0.25, 2.5);
    public double PitDepth => Math.Clamp(N("pitDepth", TrussDepth), 0, 3);
    /// <summary>The rise when no storey above gives it.</summary>
    public double Rise => Math.Clamp(N("rise", Walkway ? 0 : 4.0), 0, 30);
    /// <summary>A horizontal walkway's overall length.</summary>
    public double Length => Math.Clamp(N("length", 30), 2, 300);
    /// <summary>The overall width: the steps with their skirts, decks and balustrades (indicative).</summary>
    public double OuterWidth => Width + 0.6;
    /// <summary>Where the balustrades stand, off the middle.</summary>
    public double BalustradeY => Width / 2 + 0.12;
    public double BalustradeThickness => Balustrade == "glass" ? 0.02 : 0.05;

    /// <summary>
    /// The most persons an hour it carries (EN 115-1 Annex H, Table H.1: 0.60 / 0.80 / 1.00 m at 0.50 / 0.65 / 0.75 m/s),
    /// between the rows and beyond 1.00 m by its width; indicative.
    /// </summary>
    public double Capacity
    {
        get
        {
            double[] speeds = [0.5, 0.65, 0.75];
            double[] at060 = [3600, 4400, 4900];
            static double Lerp(double[] xs, double[] ys, double x)
            {
                if (x <= xs[0]) return ys[0] * x / xs[0];
                for (var i = 1; i < xs.Length; i++) if (x <= xs[i]) return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
                return ys[^1] * x / xs[^1];
            }
            // The table's 0.80 and 1.00 m rows are 4/3 and 5/3 of its 0.60 m row: a third more for every 0.20 m.
            var k = 1 + (Width - 0.6) / 0.6;
            return Math.Round(Lerp(speeds, at060, Speed) * Math.Max(0.5, k) / 100) * 100;
        }
    }

    /// <summary>What does not keep to EN 115-1 as configured (indicative: the maker and the standard decide).</summary>
    public List<string> Checks(double rise)
    {
        var o = new List<string>();
        var inc = Inclination.ToString("0.#", CultureInfo.InvariantCulture);
        if (!Walkway)
        {
            if (Inclination > 30.01 && rise > 6) o.Add($"EN 115-1 allows {inc}° only up to a rise of 6 m: take 30°.");
            if (Inclination > 30.01 && Speed > 0.5) o.Add($"EN 115-1 allows {inc}° only up to 0.5 m/s.");
            if (Inclination < 27) o.Add("An escalator climbs at 27.3°, 30° or 35°.");
            var need = Speed > 0.5 || rise > 6 ? 3 : 2;
            if (FlatSteps < need) o.Add($"EN 115-1 asks for {need} flat steps at each landing at this speed and rise.");
            if (Speed > 0.75) o.Add("An escalator runs at 0.75 m/s at most.");
        }
        else
        {
            if (Speed > 0.75) o.Add("A moving walkway runs at 0.75 m/s at most.");
            if (Inclination > 6 && Speed > 0.5) o.Add("An inclined walkway over 6° runs at 0.5 m/s at most.");
        }
        return o;
    }
}

/// <summary>The catalogue's escalators and moving walkways (indicative values).</summary>
public static class EscalatorStyles
{
    /// <summary>The attributes a style sets.</summary>
    public static readonly string[] Fields =
    [
        "conveyor", "inclination", "stepWidth", "palletWidth", "flatSteps", "speed", "direction", "balustrade", "handrailHeight", "trussDepth", "pitDepth", "length",
    ];

    static ElevatorStyle E(string id, string label, string description, double width, double incl, double truss)
    {
        var v = new JsonObject
        {
            ["conveyor"] = "escalator", ["inclination"] = incl, ["stepWidth"] = width, ["flatSteps"] = 2, ["speed"] = 0.5, ["direction"] = "up",
            ["balustrade"] = "glass", ["handrailHeight"] = 0.9, ["trussDepth"] = truss, ["pitDepth"] = truss,
        };
        return new ElevatorStyle(id, label, "Escalators", description, v);
    }

    static ElevatorStyle M(string id, string label, string description, double width, double incl, double truss, double length)
    {
        var v = new JsonObject
        {
            ["conveyor"] = "walkway", ["inclination"] = incl, ["palletWidth"] = width, ["flatSteps"] = 2, ["speed"] = 0.5, ["direction"] = "up",
            ["balustrade"] = "glass", ["handrailHeight"] = 0.9, ["trussDepth"] = truss, ["pitDepth"] = truss, ["length"] = length,
        };
        return new ElevatorStyle(id, label, "Moving walkways", description, v);
    }

    public static readonly IReadOnlyList<ElevatorStyle> All =
    [
        E("escalator-1000", "Escalator 1000, 30°", "Two persons a step: shops, stations, airports; 0.5 m/s, two flat steps (indicative values).", 1.0, 30, 1.1),
        E("escalator-800", "Escalator 800, 30°", "A person and a bag a step: offices, smaller shops (indicative values).", 0.8, 30, 1.1),
        E("escalator-600", "Escalator 600, 30°", "One person a step, where little room is left (indicative values).", 0.6, 30, 1.1),
        E("escalator-1000-35", "Escalator 1000, 35°", "Steeper and shorter: EN 115-1 allows 35° up to a rise of 6 m at 0.5 m/s (indicative values).", 1.0, 35, 1.1),
        M("walkway-1000", "Moving walkway 1000, horizontal", "Airports and long corridors, in a shallow pit; its length drawn (indicative values).", 1.0, 0, 0.45, 30),
        M("walkway-1000-12", "Inclined walkway 1000, 12°", "Trolleys between two floors (supermarkets), pallets without steps (indicative values).", 1.0, 12, 1.0, 30),
    ];

    public static ElevatorStyle? Find(string? id) => All.FirstOrDefault(s => s.Id == id);
}

/// <summary>
/// An escalator or a moving walkway laid out. Its local frame stands at <c>at</c>, the middle of its lower end on its storey's
/// level, turned by <c>rotation</c>: x the way it climbs, y across. Along x: the lower landing plate, the flat steps and the
/// curve into the incline (<see cref="A"/>), the incline (<see cref="Span"/>, rising <see cref="H"/>), the same at the top.
/// The steps' noses run on a line at the floor (z 0) and at <see cref="H"/>; the truss under it, its lower end in a pit.
/// </summary>
public sealed class EscalatorLayout
{
    public required EscalatorSpec Spec { get; init; }
    public required Vec2 At { get; init; }
    public required double Rotation { get; init; }
    public required Entity Bottom { get; init; }
    public Entity? Top { get; init; }
    public required double Z0 { get; init; }
    public required double H { get; init; }
    public required double A { get; init; }
    public required double Span { get; init; }
    public required double L { get; init; }

    public double Tan => Span > 1e-9 ? H / Span : 0;
    public double W => Spec.OuterWidth;
    public double Lp => EscalatorSpec.LandingPlate;
    /// <summary>The length along the incline.</summary>
    public double InclinedLength => Math.Sqrt(Span * Span + H * H);
    /// <summary>The steps on the incline (an escalator's) and their going and riser.</summary>
    public int Steps => Spec.Walkway || Span < 1e-6 ? 0 : Math.Max(1, (int)Math.Ceiling(Span / EscalatorSpec.StepDepth - 1e-6));
    public double FootprintArea => L * W;

    double Cos => Math.Cos(Rotation * Math.PI / 180);
    double Sin => Math.Sin(Rotation * Math.PI / 180);
    public Vec2 Pw(double x, double y) => new(At.X + Cos * x - Sin * y, At.Y + Sin * x + Cos * y);
    public Vec2[] Rect(double x0, double y0, double x1, double y1) => [Pw(x0, y0), Pw(x1, y0), Pw(x1, y1), Pw(x0, y1)];
    public Vec2[] Outline => Rect(0, -W / 2, L, W / 2);

    /// <summary>The line through the steps' noses, over the lower end's level.</summary>
    public double Step(double x) => x <= A ? 0 : x >= A + Span ? H : (x - A) * Tan;
    /// <summary>The truss's underside, over the lower end's level: in the pit at the lower end, under the incline, under the upper landing.</summary>
    public double Under(double x)
    {
        if (Tan <= 0) return -Spec.PitDepth;
        var incline = (x - A) * Tan - Spec.TrussDepth;
        return Math.Min(H - Spec.TrussDepth, Math.Max(-Spec.PitDepth, incline));
    }

    /// <summary>The x where the steps' noses reach a height over the lower end.</summary>
    public double XAt(double z) => Tan <= 0 ? L : Math.Clamp(A + z / Tan, A, A + Span);

    public static EscalatorLayout? Resolve(IModelView m, Entity e, out string? problem)
    {
        problem = null;
        var spec = new EscalatorSpec(e.Attrs);
        if (Args.TryPoint(e.Attrs["at"]) is not { } at) { problem = "The escalator has no place."; return null; }
        var bottom = Spatial.StoreyOf(m, e.Id);
        if (bottom == null) { problem = "The escalator stands on no storey."; return null; }
        var z0 = bottom.Num("elevation");
        Entity? top = null;
        double h;
        if (spec.Walkway && spec.Horizontal) h = 0;
        else if (e.Str("topStoreyId") is { } tid && m.Get(tid) is { Class: IfcClass.BuildingStorey } ts && ts.Num("elevation") > z0 + 0.01)
        {
            top = ts;
            h = ts.Num("elevation") - z0;
        }
        else h = spec.Rise;
        if (!spec.Horizontal && h < 0.05) { problem = spec.Walkway ? "An inclined walkway needs a storey above or a rise." : "An escalator needs a storey above or a rise."; return null; }
        if (spec.Walkway && spec.Horizontal)
        {
            var len = spec.Length;
            return new EscalatorLayout { Spec = spec, At = at, Rotation = e.Num("rotation"), Bottom = bottom, Z0 = z0, H = 0, A = Math.Min(EscalatorSpec.LandingPlate + EscalatorSpec.StepDepth, len / 2), Span = 0, L = len };
        }
        var span = h / Math.Tan(spec.Inclination * Math.PI / 180);
        var ends = EscalatorSpec.LandingPlate + spec.FlatSteps * EscalatorSpec.StepDepth + EscalatorSpec.Transition;
        return new EscalatorLayout { Spec = spec, At = at, Rotation = e.Num("rotation"), Bottom = bottom, Top = top, Z0 = z0, H = h, A = ends, Span = span, L = 2 * ends + span };
    }

    // ---- Bodies ----

    /// <summary>The x where the nose line bends, between two ends.</summary>
    IEnumerable<double> Bends(double x0, double x1)
    {
        yield return x0;
        if (Span > 1e-9)
        {
            if (A > x0 + 1e-9 && A < x1 - 1e-9) yield return A;
            if (A + Span > x0 + 1e-9 && A + Span < x1 - 1e-9) yield return A + Span;
        }
        yield return x1;
    }

    /// <summary>A profile in the frame's x–z (z over the lower end), swept across from <paramref name="y0"/> to <paramref name="y1"/>.</summary>
    Solid? Sweep(IReadOnlyList<(double X, double Z)> profile, double y0, double y1, string tag)
    {
        if (profile.Count < 3 || y1 - y0 < 1e-6) return null;
        var pts = profile.Select(p => { var q = Pw(p.X, y0); return new Vec3(q.X, q.Y, Z0 + p.Z); }).ToList();
        var d = Pw(0, y1 - y0) - Pw(0, 0);
        return Prism.ExtrudeOriented(pts, new Vec3(d.X, d.Y, 0), tag);
    }

    /// <summary>A band following the nose line from <paramref name="lo"/> to <paramref name="hi"/> over it, between two ends.</summary>
    List<(double X, double Z)> Band(double x0, double x1, double lo, double hi)
    {
        var xs = Bends(x0, x1).ToList();
        return [.. xs.Select(x => (x, Step(x) + hi)), .. xs.AsEnumerable().Reverse().Select(x => (x, Step(x) + lo))];
    }

    /// <summary>The truss: under the band the steps run in, from the pit at the lower end to the upper landing.</summary>
    public List<(double X, double Z)> TrussProfile()
    {
        var s = EscalatorSpec.StepBand;
        var top = Bends(0, L).Select(x => (x, Step(x) - s)).ToList();
        if (Tan <= 0) return [.. top, (L, -Spec.PitDepth), (0, -Spec.PitDepth)];
        var under = new List<(double X, double Z)> { (L, H - Spec.TrussDepth), (A + Span, H - Spec.TrussDepth) };
        var xb = A + (Spec.TrussDepth - Spec.PitDepth) / Tan;
        xb = Math.Clamp(xb, 0, A + Span);
        if (xb > 1e-6) under.Add((xb, -Spec.PitDepth));
        under.Add((0, -Spec.PitDepth));
        // Points where the pit's floor meets the incline's underside, or the underside the landing's, in order and none twice.
        var o = new List<(double X, double Z)>(top);
        foreach (var p in under) if (o.Count == 0 || Math.Abs(o[^1].X - p.X) > 1e-9 || Math.Abs(o[^1].Z - p.Z) > 1e-9) o.Add(p);
        return o;
    }

    /// <summary>The steps (an escalator's, a riser and a tread each on the incline) or the pallets (a walkway's band), comb to comb.</summary>
    public List<(double X, double Z)> StepsProfile()
    {
        var s = EscalatorSpec.StepBand;
        var (x0, x1) = (Lp, L - Lp);
        if (Steps == 0) return Band(x0, x1, -s, 0);
        var g = Span / Steps;
        var r = H / Steps;
        var top = new List<(double X, double Z)> { (x0, 0), (A, 0) };
        for (var i = 0; i < Steps; i++)
        {
            top.Add((A + i * g, (i + 1) * r));
            top.Add((A + (i + 1) * g, (i + 1) * r));
        }
        top.Add((x1, H));
        var bottom = Bends(x0, x1).Reverse().Select(x => (x, Step(x) - s));
        return [.. top, .. bottom];
    }

    public (double X0, double X1) BalustradeSpan => (Lp - 0.35, L - Lp + 0.35);

    /// <summary>Its bodies: the truss, the decks over it beside the steps, the steps or pallets, the landing plates, the balustrades and handrails.</summary>
    public List<(string Key, string Name, List<Solid> Solids, string Role)> Bodies()
    {
        var o = new List<(string, string, List<Solid>, string)>();
        void Put(string key, string name, string role, params Solid?[] solids)
        {
            var list = solids.OfType<Solid>().ToList();
            if (list.Count > 0) o.Add((key, name, list, role));
        }
        var s = EscalatorSpec.StepBand;
        var hw = Spec.Width / 2;
        var w2 = W / 2;
        var by = Spec.BalustradeY;
        var bt = Spec.BalustradeThickness;
        Put("truss", "Truss", "truss", Sweep(TrussProfile(), -w2, w2, "truss"));
        var deck = Band(Lp, L - Lp, -s, EscalatorSpec.Deck);
        Put("decks", "Skirts and decks", "truss", Sweep(deck, -w2, -hw - 0.005, "deck"), Sweep(deck, hw + 0.005, w2, "deck"));
        Put("steps", Spec.Walkway ? "Pallets" : "Steps", "steps", Sweep(StepsProfile(), -hw, hw, "steps"));
        Put("landingPlates", "Landing plates", "plate",
            Prism.ExtrudeFootprint(Rect(0, -w2, Lp, w2), Z0 - s, s, "plate"),
            Prism.ExtrudeFootprint(Rect(L - Lp, -w2, L, w2), Z0 + H - s, s, "plate"));
        var (bx0, bx1) = BalustradeSpan;
        var hh = Spec.HandrailHeight;
        var panel = Band(bx0, bx1, EscalatorSpec.Deck, hh - 0.05);
        Put("balustrades", "Balustrades", Spec.Balustrade == "glass" ? "glass" : "metal",
            Sweep(panel, -by - bt / 2, -by + bt / 2, "balustrade"), Sweep(panel, by - bt / 2, by + bt / 2, "balustrade"));
        var rail = Band(bx0 - 0.04, bx1 + 0.04, hh - 0.05, hh + 0.03);
        Put("handrails", "Handrails", "handrail", Sweep(rail, -by - 0.04, -by + 0.04, "handrail"), Sweep(rail, by - 0.04, by + 0.04, "handrail"));
        return o;
    }

    // ---- Plans ----

    /// <summary>The direction arrow from <paramref name="x0"/> to <paramref name="x1"/> along the middle, its head where it travels to.</summary>
    void Arrow(List<PlanItem> o, double x0, double x1, string kind)
    {
        if (x1 - x0 < 0.3) return;
        var up = Spec.Direction == "up";
        var (tail, head) = up ? (x0, x1) : (x1, x0);
        var d = up ? 1 : -1;
        o.Add(new PlanItem(kind, false, [Pw(tail, 0), Pw(head, 0)]));
        o.Add(new PlanItem(kind, false, [Pw(head - d * 0.3, 0.15), Pw(head, 0), Pw(head - d * 0.3, -0.15)]));
        o.Add(new PlanItem(kind, true, [.. Enumerable.Range(0, 12).Select(i => Pw(tail + 0.06 * Math.Cos(i * Math.PI / 6), 0.06 * Math.Sin(i * Math.PI / 6)))]));
    }

    /// <summary>The noses across the steps between two ends, and the comb at the landing.</summary>
    void StepLines(List<PlanItem> o, double x0, double x1, string kind)
    {
        var hw = Spec.Width / 2;
        var lines = new List<double>();
        // The flat steps (or pallets) from the lower comb, the incline's noses, the upper flat steps to the upper comb.
        for (var x = Lp; x <= A + 1e-6; x += EscalatorSpec.StepDepth) lines.Add(x);
        if (Steps > 0) for (var i = 1; i <= Steps; i++) lines.Add(A + i * Span / Steps);
        else for (var x = A + EscalatorSpec.StepDepth; x < A + Span; x += EscalatorSpec.StepDepth) lines.Add(x);
        for (var x = A + Span + EscalatorSpec.StepDepth; x <= L - Lp + 1e-6; x += EscalatorSpec.StepDepth) lines.Add(x);
        if (Span < 1e-6) { lines.Clear(); for (var x = Lp; x <= L - Lp + 1e-6; x += EscalatorSpec.StepDepth) lines.Add(x); }
        foreach (var x in lines.Where(x => x >= x0 - 1e-6 && x <= x1 + 1e-6)) o.Add(new PlanItem(kind, false, [Pw(x, -hw), Pw(x, hw)]));
    }

    /// <summary>The lengthwise lines between two ends: the outline's sides, the steps' edges, the balustrades.</summary>
    void Sides(List<PlanItem> o, double x0, double x1, string kind)
    {
        if (x1 - x0 < 1e-6) return;
        var (bx0, bx1) = BalustradeSpan;
        foreach (var y in new[] { -W / 2, W / 2, -Spec.Width / 2, Spec.Width / 2 })
            o.Add(new PlanItem(kind, false, [Pw(x0, y), Pw(x1, y)]));
        var (a, b) = (Math.Max(x0, bx0), Math.Min(x1, bx1));
        if (b > a)
            foreach (var y in new[] { -Spec.BalustradeY, Spec.BalustradeY })
                o.Add(new PlanItem(kind, true, Rect(a, y - 0.04, b, y + 0.04)));
    }

    /// <summary>
    /// What a plan of <paramref name="storeyId"/> draws: on its lower storey, the steps up to the plan's cut seen, a break line, the
    /// rest overhead, the arrow; on its upper storey, the steps seen through the floor's opening to the upper landing; a storey
    /// between, its outline overhead. A horizontal walkway: all of it seen, the arrow its length.
    /// </summary>
    public List<PlanItem> PlanOn(string storeyId)
    {
        var o = new List<PlanItem>();
        var lower = storeyId == Bottom.Id;
        var upper = Top?.Id == storeyId || (Top == null && lower && H < 1e-6);
        if (H < 1e-6 || (lower && upper))
        {
            Sides(o, 0, L, "symbol");
            o.Add(new PlanItem("symbol", false, [Pw(0, -W / 2), Pw(0, W / 2)]));
            o.Add(new PlanItem("symbol", false, [Pw(L, -W / 2), Pw(L, W / 2)]));
            StepLines(o, 0, L, "symbol");
            Arrow(o, Lp + 0.2, L - Lp - 0.2, "symbol");
            return o;
        }
        if (lower)
        {
            var xc = Math.Min(L, XAt(Views.DefaultCut));
            o.Add(new PlanItem("symbol", false, [Pw(0, -W / 2), Pw(0, W / 2)]));
            Sides(o, 0, xc, "symbol");
            Sides(o, xc, L, "overhead");
            o.Add(new PlanItem("overhead", false, [Pw(L, -W / 2), Pw(L, W / 2)]));
            StepLines(o, 0, xc, "symbol");
            // The break line, diagonal across where the plan cuts.
            o.Add(new PlanItem("symbol", false, [Pw(xc - 0.25, -W / 2), Pw(xc - 0.05, -0.08), Pw(xc + 0.05, 0.08), Pw(xc + 0.25, W / 2)]));
            Arrow(o, Lp + 0.2, xc - 0.35, "symbol");
            return o;
        }
        if (Top?.Id == storeyId)
        {
            // Seen through the opening: from where the floor above leaves the steps their headroom.
            var xu = Math.Min(L - Lp, XAt(H - EscalatorSpec.Headroom - 0.3));
            o.Add(new PlanItem("symbol", false, [Pw(L, -W / 2), Pw(L, W / 2)]));
            Sides(o, xu, L, "symbol");
            StepLines(o, xu, L, "symbol");
            o.Add(new PlanItem("symbol", false, [Pw(xu - 0.25, -W / 2), Pw(xu - 0.05, -0.08), Pw(xu + 0.05, 0.08), Pw(xu + 0.25, W / 2)]));
            Arrow(o, xu + 0.35, L - Lp - 0.2, "symbol");
            return o;
        }
        o.Add(new PlanItem("overhead", true, Outline));
        return o;
    }

    /// <summary>Whether a plan of the storey draws it: its lower storey, its upper one and those between.</summary>
    public bool Crosses(double elevation) => elevation >= Z0 - 1e-6 && elevation <= Z0 + H + 1e-6;

    /// <summary>
    /// The span along it a floor from <paramref name="zBottom"/> to <paramref name="zTop"/> (world) must open for it: where its truss
    /// or its pit goes into the floor, or the floor would leave the steps less than their headroom. Null: none.
    /// </summary>
    public (double X0, double X1)? OpeningIn(double zBottom, double zTop)
    {
        double? x0 = null, x1 = null;
        var n = Math.Max(40, (int)Math.Ceiling(L / 0.05));
        for (var i = 0; i <= n; i++)
        {
            var x = L * i / n;
            var lo = Z0 + Under(x);
            var hi = Z0 + Step(x) + EscalatorSpec.Headroom;
            if (lo < zTop - 0.005 && hi > zBottom + 0.005) { x0 ??= x; x1 = x; }
        }
        return x0 is { } a && x1 is { } b && b - a > 0.05 ? (a, b) : null;
    }
}

/// <summary>
/// Escalators and moving walkways (GitHub issue #4, docs/plan-escalators.md): the transport module's IfcTransportElement
/// ESCALATOR or MOVINGWALKWAY of an IfcTransportElementType, placed by its lower end and the way it climbs, from its storey
/// to the one above (or a rise of its own; a horizontal walkway its length). The catalogue's six styles, values indicative.
/// </summary>
public static class Escalators
{
    public const string HandrailMaterial = "Handrail rubber";
    public const string OpeningName = "Escalator opening";

    static double R(double v) => Math.Round(v, 5);
    static string Mm(double v) => Lapin.Model.Numbers.Mm(v);
    static string Deg(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    public static bool Is(Entity e) => e.PredefinedType is "ESCALATOR" or "MOVINGWALKWAY";

    static IReadOnlyList<IReadOnlyDictionary<string, string[]>> When(params (string Key, string[] Values)[] all) =>
        [all.ToDictionary(x => x.Key, x => x.Values)];
    static readonly string[] Both = ["escalator", "walkway"];

    /// <summary>Its fields in Properties, shown only on escalators and walkways (an elevator's are not shown on them).</summary>
    public static readonly IReadOnlyList<FieldDescriptor> Fields =
    [
        new("conveyor", "Conveyor", "choice", Choices: EscalatorSpec.Conveyors, ReadOnly: true, ShowIf: When(("conveyor", Both))),
        new("inclination", "Inclination (°)", "angle", Min: 0, Max: 35, ShowIf: When(("conveyor", Both))),
        new("stepWidth", "Step width", "length", Min: 0.58, Max: 1.1, ShowIf: When(("conveyor", ["escalator"]))),
        new("palletWidth", "Pallet width", "length", Min: 0.58, Max: 1.65, ShowIf: When(("conveyor", ["walkway"]))),
        new("flatSteps", "Flat steps at each landing", "number", Min: 1, Max: 6, ShowIf: When(("conveyor", Both))),
        new("direction", "Direction", "choice", Choices: EscalatorSpec.Directions, ShowIf: When(("conveyor", Both))),
        new("balustrade", "Balustrade", "choice", Choices: EscalatorSpec.Balustrades, ShowIf: When(("conveyor", Both))),
        new("handrailHeight", "Handrail height", "length", Min: 0.85, Max: 1.1, ShowIf: When(("conveyor", Both))),
        new("trussDepth", "Truss depth", "length", Min: 0.25, Max: 2.5, ShowIf: When(("conveyor", Both))),
        new("pitDepth", "Pit depth at the lower end", "length", Min: 0, Max: 3, ShowIf: When(("conveyor", Both))),
        new("rise", "Rise without a storey above", "length", Min: 0, Max: 30, ShowIf: When(("conveyor", Both))),
        new("length", "Length (horizontal walkway)", "length", Min: 2, Max: 300, ShowIf: When(("conveyor", ["walkway"]))),
    ];

    /// <summary>The keys of its attributes Properties and the configurator may set besides its fields.</summary>
    static readonly string[] OwnKeys = ["topStoreyId", "at", "rotation", "speed"];

    public static void Register(IModuleRegistry r)
    {
        r.Catalog("escalatorStyles", new JsonArray([.. EscalatorStyles.All.Select(s => (JsonNode)s.ToJson())]));
        r.Service<IScheduleSource>(new EscalatorSchedule());
        EscalatorSchedule.RegisterTemplate(r);

        // An escalator or a walkway by its lower end: {storeyId, x, y, x2?, y2? (the way it climbs; a horizontal walkway's other
        // end), rotation?, style?, topStoreyId?, attrs?} → {id}. An inclined one climbs to the storey above, else its own rise.
        r.Command("placeEscalator", "Escalator", (ctx, a) =>
        {
            var storey = Spatial.Require(ctx.Model, (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id, IfcClass.BuildingStorey);
            var p = Args.Point(a, "x", "y");
            var rotation = Json.Number(a["rotation"]) ?? 0;
            double? drawn = null;
            if (Json.Number(a["x2"]) is { } x2 && Json.Number(a["y2"]) is { } y2 && (new Vec2(x2, y2) - p).Length > 0.05)
            {
                rotation = Math.Atan2(y2 - p.Y, x2 - p.X) * 180 / Math.PI;
                drawn = (new Vec2(x2, y2) - p).Length;
            }
            var attrs = new JsonObject { ["at"] = new JsonArray(R(p.X), R(p.Y)), ["rotation"] = R(rotation) };
            ApplyStyle(attrs, (string?)a["style"] ?? "escalator-1000");
            var spec = new EscalatorSpec(attrs);
            if (spec.Walkway && spec.Horizontal && drawn is { } len && len >= 2) attrs["length"] = R(len);
            var above = Spatial.Storeys(ctx.Model).Where(s => s.Num("elevation") > storey.Num("elevation") + 0.01).OrderBy(s => s.Num("elevation")).FirstOrDefault();
            if ((string?)a["topStoreyId"] is { } tid) attrs["topStoreyId"] = Spatial.Require(ctx.Model, tid, IfcClass.BuildingStorey).Id;
            else if (!(spec.Walkway && spec.Horizontal) && above != null) attrs["topStoreyId"] = above.Id;
            if (a["attrs"] is JsonObject given) Merge(ctx.Model, attrs, given);
            EnsureMaterials(ctx);
            spec = new EscalatorSpec(attrs);
            var e = new Entity(ctx.NewId(), TransportModule.Class, spec.Walkway ? "Moving walkway" : "Escalator", attrs, spec.Predefined);
            ctx.Add(e);
            Spatial.Contain(ctx, storey.Id, e.Id);
            if (EscalatorLayout.Resolve(ctx.Model, e, out var problem) == null) throw new CommandException(problem ?? "The escalator cannot be built so.");
            Retype(ctx, e.Id);
            Sync(ctx, e.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        // Its configurator's Apply: {id, style?, attrs?, bottomStoreyId?}: a style's values, then those set by hand (null: the default). One step.
        r.Command("updateEscalator", "Change escalator", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            var attrs = e.CloneAttrs();
            if ((string?)a["style"] is { } style) ApplyStyle(attrs, style);
            if (a["attrs"] is JsonObject given) Merge(ctx.Model, attrs, given);
            var spec = new EscalatorSpec(attrs);
            var draft = new Entity(e.Id, e.Class, e.Name, attrs, spec.Predefined);
            ctx.Replace(draft);
            if ((string?)a["bottomStoreyId"] is { } bottom && bottom != Spatial.StoreyOf(ctx.Model, e.Id)?.Id)
                Spatial.Contain(ctx, Spatial.Require(ctx.Model, bottom, IfcClass.BuildingStorey).Id, e.Id);
            if (EscalatorLayout.Resolve(ctx.Model, ctx.Model.Get(e.Id)!, out var problem) == null) throw new CommandException(problem ?? "The escalator cannot be built so.");
            EnsureMaterials(ctx);
            Retype(ctx, e.Id);
            Sync(ctx, e.Id);
            return null;
        });

        // What it is as drafted: {id, style?, attrs?} → {attrs, summary, checks, profile, problem?}.
        r.Query("previewEscalator", (q, a) =>
        {
            var e = Require(q.Model, (string?)a["id"]);
            var attrs = e.CloneAttrs();
            if ((string?)a["style"] is { } style) ApplyStyle(attrs, style);
            if (a["attrs"] is JsonObject given) Merge(q.Model, attrs, given);
            var draft = new Entity(e.Id, e.Class, e.Name, attrs, new EscalatorSpec(attrs).Predefined);
            // Resolved as placed: its storey is the placed one's.
            var l = EscalatorLayout.Resolve(q.Model, draft, out var problem);
            if (l == null) return new JsonObject { ["problem"] = problem };
            return Preview(l, attrs);
        });
    }

    static Entity Require(IModelView m, string? id) => m.Get(id ?? "") is { Class: TransportModule.Class } e && Is(e) ? e : throw new CommandException("Pick an escalator or a moving walkway.");

    static void EnsureMaterials(IEdit edit)
    {
        Materials.Ensure(edit, TransportModule.SteelMaterial, "#aab0b6");
        Materials.Ensure(edit, TransportModule.GlassMaterial, "#bcd9e6");
        Materials.Ensure(edit, TransportModule.WeightMaterial, "#5d646c");
        Materials.Ensure(edit, HandrailMaterial, "#1f2124");
    }

    public static void ApplyStyle(JsonObject attrs, string id)
    {
        var s = EscalatorStyles.Find(id) ?? throw new CommandException($"An escalator style is one of {string.Join(", ", EscalatorStyles.All.Select(x => x.Id))}.");
        foreach (var k in EscalatorStyles.Fields) attrs.Remove(k);
        foreach (var (k, v) in s.Values) attrs[k] = v?.DeepClone();
        attrs["style"] = id;
        attrs["kind"] = id;
    }

    static void Merge(IModelView m, JsonObject attrs, JsonObject given)
    {
        foreach (var (k, v) in given)
        {
            if (k == "topStoreyId")
            {
                if (v is null || (string?)v is not { Length: > 0 }) attrs.Remove(k); else attrs[k] = Spatial.Require(m, (string?)v, IfcClass.BuildingStorey).Id;
                continue;
            }
            if (k == "at") { var p = Args.Point(v, "at"); attrs[k] = new JsonArray(R(p.X), R(p.Y)); continue; }
            var f = Fields.FirstOrDefault(x => x.Key == k) ?? TransportModule.Fields.FirstOrDefault(x => x.Key == k && OwnKeys.Contains(k))
                ?? throw new CommandException($"An escalator has no field „{k}”.");
            if (k == "conveyor") { if ((string?)v is { } c && EscalatorSpec.Conveyors.Contains(c)) attrs[k] = c; continue; }
            if (v is null) attrs.Remove(k); else attrs[k] = Lapin.Platform.Fields.Check(f, v);
        }
    }

    /// <summary>Its style's name, else what it is.</summary>
    public static string KindLabel(Entity e) => EscalatorStyles.Find(e.Str("style"))?.Label ?? (new EscalatorSpec(e.Attrs).Walkway ? "Moving walkway" : "Escalator");

    /// <summary>Its type: one per conveyor, width and inclination, shared by those alike; a type none uses that carries nothing of the user's goes.</summary>
    public static void Retype(ICommandContext ctx, string id)
    {
        var e = ctx.Model.Get(id)!;
        var s = new EscalatorSpec(e.Attrs);
        var what = s.Walkway ? "Moving walkway" : "Escalator";
        var key = $"{s.Conveyor}|{Mm(s.Width)}|{Deg(s.Inclination)}";
        var name = $"{what} {Mm(s.Width)}, {Deg(s.Inclination)}°";
        var old = TransportModule.TypeOf(ctx.Model, e);
        if (old?.Str("key") == key) return;
        var type = ctx.Model.OfClass(TransportModule.TypeClass).FirstOrDefault(t => t.Str("key") == key);
        if (type == null)
        {
            type = new Entity(ctx.NewId(), TransportModule.TypeClass, name, new JsonObject { ["key"] = key, ["kind"] = s.Conveyor }, s.Predefined);
            ctx.Add(type);
        }
        ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
        if (old == null || e.Name == old.Name || e.Name is "Escalator" or "Moving walkway") ctx.Replace(ctx.Model.Get(id)!.With(name: type.Name));
        if (old != null && old.Str("key") != null && old.Attrs["articles"] == null && !ctx.Model.RelatedOf(old.Id, IfcClass.RelDefinesByType).Any()) ctx.Remove(old.Id);
    }

    /// <summary>The openings it asks of the floors (its pit in the lower one, the headroom over its steps in the upper one), made, changed or removed as it now is.</summary>
    public static void Sync(ICommandContext ctx, string id)
    {
        var m = ctx.Model;
        var existing = TransportModule.OpeningsOf(m, id).ToList();
        var e = m.Get(id);
        var l = e != null ? EscalatorLayout.Resolve(m, e, out _) : null;
        var want = new Dictionary<string, Vec2[]>();
        if (l != null)
        {
            var outline = l.Outline;
            foreach (var slab in m.OfClass(IfcClass.Slab))
            {
                var contour = Slabs.Contour(slab);
                if (contour.Count < 3 || !Overlaps(outline, contour)) continue;
                var section = Slabs.Section(m, slab);
                if (section.Count == 0) continue;
                var top = Slabs.Top(m, slab);
                var (zb, zt) = (top + section.Min(b => b.From), top + section.Max(b => b.To));
                if (l.OpeningIn(zb, zt) is not var (x0, x1)) continue;
                want[slab.Id] = [.. l.Rect(x0, -l.W / 2, x1, l.W / 2).Select(p => new Vec2(R(p.X), R(p.Y)))];
            }
        }
        foreach (var o in existing)
        {
            var host = m.RelatingOf(o.Id, IfcClass.RelVoidsElement);
            if (host == null || !want.TryGetValue(host.Id, out var pts)) { ctx.Remove(o.Id); continue; }
            want.Remove(host.Id);
            var contour = Slabs.ContourJson(pts);
            if (o.Attrs["contour"]?.ToJsonString() != contour.ToJsonString())
            {
                var attrs = o.CloneAttrs();
                attrs["contour"] = contour;
                ctx.Replace(o.With(attrs: attrs));
            }
        }
        foreach (var (slabId, pts) in want)
        {
            var opening = Slabs.AddOpening(ctx, m.Get(slabId)!, pts);
            var attrs = opening.CloneAttrs();
            attrs[TransportModule.OpeningKey] = id;
            ctx.Replace(opening.With(name: OpeningName, attrs: attrs));
        }
    }

    static bool Overlaps(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        Vec2[] ra = [.. a], rb = [.. b];
        if (a.Any(p => Polygon2.Inside([rb], p)) || b.Any(p => Polygon2.Inside([ra], p))) return true;
        for (var i = 0; i < a.Count; i++)
            for (var j = 0; j < b.Count; j++)
            {
                var (p1, p2, q1, q2) = (a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]);
                double O(Vec2 u, Vec2 v, Vec2 w) => Vec2.Cross(v - u, w - u);
                if (O(q1, q2, p1) * O(q1, q2, p2) < 0 && O(p1, p2, q1) * O(p1, p2, q2) < 0) return true;
            }
        return false;
    }

    // ---- The body ----

    public static ElementGeometry Geometry(Entity e, IModelView m)
    {
        var l = EscalatorLayout.Resolve(m, e, out var problem);
        if (l == null) return new ElementGeometry([], null, null, [problem ?? "The escalator cannot be built."]);
        var parts = new List<GeometryPart>();
        foreach (var (key, name, solids, role) in l.Bodies())
        {
            var (matName, fallback) = role switch
            {
                "glass" => (TransportModule.GlassMaterial, "#bcd9e6"),
                "steps" => (TransportModule.WeightMaterial, "#5d646c"),
                "handrail" => (HandrailMaterial, "#1f2124"),
                _ => (TransportModule.SteelMaterial, "#aab0b6"),
            };
            var matId = Materials.Find(m, matName)?.Id;
            var color = matId != null && m.Get(matId) is { } mat ? mat.Str("color") ?? fallback : fallback;
            parts.Add(new GeometryPart(name, color, Combine(solids), matId, key) { CutInPlan = role is "glass" or "metal" });
        }
        var plan = l.PlanOn(l.Bottom.Id);
        List<Vec2> snaps = [l.At, l.Pw(l.L, 0), .. l.Outline];
        return new ElementGeometry(parts, plan, snaps);
    }

    static Solid Combine(IReadOnlyList<Solid> solids)
    {
        if (solids.Count == 1) return solids[0];
        var vertices = new List<Vec3>();
        var faces = new List<Face>();
        foreach (var s in solids)
        {
            var at = vertices.Count;
            vertices.AddRange(s.Vertices);
            faces.AddRange(s.Faces.Select(f => f with { Outer = f.Outer.Select(i => i + at).ToArray(), Holes = f.Holes.Select(h => h.Select(i => i + at).ToArray()).ToArray() }));
        }
        return new Solid([.. vertices], [.. faces], solids[0].Tag);
    }

    /// <summary>What it measures (Lapin_EscalatorQuantities): one, its rise, its overall and inclined length, its width, its footprint, its steps.</summary>
    public static IEnumerable<QuantitySet> Quantities(Entity e, IModelView m)
    {
        if (EscalatorLayout.Resolve(m, e, out _) is not { } l) yield break;
        var walkway = l.Spec.Walkway;
        yield return new QuantitySet("Lapin_EscalatorQuantities",
        [
            new Quantity("Count", 1, "COUNT", walkway ? "Moving walkways" : "Escalators"),
            new Quantity("Rise", R(l.H), "LENGTH", "Rise"),
            new Quantity("Length", R(l.L), "LENGTH", "Overall length"),
            new Quantity("InclinedLength", R(l.InclinedLength), "LENGTH", "Length along the incline"),
            new Quantity("Width", R(l.W), "LENGTH", "Overall width"),
            new Quantity("FootprintArea", R(l.FootprintArea), "AREA", "Footprint"),
            new Quantity("Steps", l.Steps, "COUNT", "Steps on the incline"),
        ]);
    }

    /// <summary>Its IFC sets with IFC's own names: Pset_TransportElementCommon (no fire exit).</summary>
    public static IEnumerable<IfcStandardSet> Sets(Entity e)
    {
        yield return new IfcStandardSet("Pset_TransportElementCommon", [new("FireExit", "IFCBOOLEAN", false)]);
    }

    // ---- The preview ----

    static JsonArray Pts(IEnumerable<(double X, double Z)> pts) => new([.. pts.SelectMany(p => new[] { (JsonNode)R(p.X), R(p.Z) })]);
    static JsonNode Row(string k, string v) => new JsonArray(k, v);

    /// <summary>Its summary, what EN 115-1 says of it, and its profile along its length (x along, z over the lower end) for the section drawn.</summary>
    public static JsonObject Preview(EscalatorLayout l, JsonObject attrs)
    {
        var s = l.Spec;
        var (bx0, bx1) = l.BalustradeSpan;
        var summary = new JsonArray(
            Row("Rise", Mm(l.H)),
            Row("Overall length", Mm(l.L)),
            Row("Overall width", Mm(l.W)),
            Row("Inclination", Deg(s.Inclination) + "°"),
            Row(s.Walkway ? "Pallet width" : "Step width", Mm(s.Width)),
            Row("Capacity (persons/h, indicative)", s.Capacity.ToString("0", CultureInfo.InvariantCulture)));
        if (l.Steps > 0) summary.Add(Row("Steps on the incline", l.Steps.ToString(CultureInfo.InvariantCulture)));
        return new JsonObject
        {
            ["attrs"] = attrs.DeepClone(),
            ["summary"] = summary,
            ["checks"] = new JsonArray([.. s.Checks(l.H).Select(c => (JsonNode)c)]),
            ["indicative"] = true,
            ["profile"] = new JsonObject
            {
                ["length"] = R(l.L), ["rise"] = R(l.H), ["pit"] = R(s.PitDepth), ["handrail"] = R(s.HandrailHeight),
                ["balustrade"] = Pts([(bx0, l.Step(bx0) + s.HandrailHeight), .. new[] { l.A, l.A + l.Span }.Where(x => x > bx0 && x < bx1).Select(x => (x, l.Step(x) + s.HandrailHeight)), (bx1, l.Step(bx1) + s.HandrailHeight)]),
                ["steps"] = Pts(l.StepsProfile()),
                ["truss"] = Pts(l.TrussProfile()),
            },
        };
    }
}

/// <summary>The Escalator schedule: a row per escalator or walkway, its kind, width, inclination, rise, length, speed, capacity and storeys.</summary>
public sealed class EscalatorSchedule : IScheduleSource
{
    public string Kind => "escalators";
    public string Label => "Escalator schedule";

    static string Mm(double v) => Lapin.Model.Numbers.Mm(v);
    static string N(double v, string f = "0.##") => v.ToString(f, CultureInfo.InvariantCulture);

    static string[] Cells(Entity e, EscalatorLayout l)
    {
        var s = l.Spec;
        return [
            Escalators.KindLabel(e), Mm(s.Width), N(s.Inclination, "0.#"), N(l.H, "0.00"), N(l.L, "0.00"), N(s.Speed), N(s.Capacity, "0"),
            l.Top != null ? $"{l.Bottom.Name} – {l.Top.Name}" : l.Bottom.Name,
        ];
    }

    static readonly (string Key, string Label, string Heading)[] Fields =
    [
        ("escalatorKind", "Kind", "Kind"), ("escalatorWidth", "Step or pallet width (mm)", "Width (mm)"), ("escalatorInclination", "Inclination (°)", "Inclination (°)"),
        ("escalatorRise", "Rise (m)", "Rise (m)"), ("escalatorLength", "Overall length (m)", "Length (m)"), ("escalatorSpeed", "Speed (m/s)", "Speed (m/s)"),
        ("escalatorCapacity", "Capacity (persons/h)", "Capacity (persons/h)"), ("escalatorStoreys", "Storeys", "Storeys"),
    ];

    public static void RegisterTemplate(IModuleRegistry r)
    {
        for (var i = 0; i < Fields.Length; i++)
        {
            var at = i;
            DerivedFields.Add(TransportModule.Class, new(Fields[i].Key, "Escalator: " + Fields[i].Label.ToLowerInvariant(),
                (m, e) => Escalators.Is(e) && EscalatorLayout.Resolve(m, e, out _) is { } l ? Cells(e, l)[at] : null));
        }
        var columns = new JsonArray([
            (JsonNode)new JsonObject { ["field"] = "name", ["heading"] = "Escalator" },
            .. Fields.Select((f, i) => (JsonNode)new JsonObject { ["field"] = f.Key, ["heading"] = f.Heading, ["aggregate"] = i == 0 ? "rows" : "first", ["decimals"] = f.Key is "escalatorRise" or "escalatorLength" ? 2 : null }),
        ]);
        foreach (var c in columns) if (c!["decimals"] is null) c.AsObject().Remove("decimals");
        r.Service(ShippedScheduleTemplate.Of("escalators", "Escalator schedule", "escalators", new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = new JsonArray("IfcTransportElement"), ["conditions"] = new JsonArray(new JsonObject { ["field"] = "escalatorKind", ["op"] = "exists" }) },
            ["sort"] = new JsonArray("name"), ["totals"] = "always", ["columns"] = columns,
        }.ToJsonString()));
    }

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        foreach (var e in m.OfClass(TransportModule.Class).Where(Escalators.Is).OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            if (EscalatorLayout.Resolve(m, e, out _) is not { } l) continue;
            rows.Add([e.Name, .. Cells(e, l)]);
            keys.Add(e.Id);
        }
        if (rows.Count > 0) { rows.Add(["Total", rows.Count.ToString(CultureInfo.InvariantCulture), "", "", "", "", "", "", ""]); keys.Add(null); }
        return new ScheduleGrid(Label, ["Escalator", "Kind", "Width (mm)", "Inclination (°)", "Rise (m)", "Length (m)", "Speed (m/s)", "Capacity (persons/h)", "Storeys"], rows, keys);
    }
}
