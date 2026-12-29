using Lapin.Geometry;

namespace Lapin.Architecture.Stairs;

/// <summary>One rule checked: the value, its bounds, and whether it holds.</summary>
public sealed record StairCheck(string Key, string Label, double Value, double? Min, double? Max, bool Ok);

/// <summary>A flight: its risers, where its first riser stands (the centre of its line), which way it climbs, the finished floor level it starts from.</summary>
public sealed record Flight(int Risers, Vec2 Start, Vec2 Dir, double Z0, double? Width = null)
{
    public Vec2 Left => Dir.Perp;
}

/// <summary>
/// A spiral's or curved stair's run (decision 190): its steps fan round <see cref="Centre"/> between
/// the inner and outer radii, the first riser at <see cref="A0"/>, each step <see cref="Step"/> further
/// round (radians, signed: positive anticlockwise), <see cref="Steps"/> treads in all; the walking line on the centre radius.
/// </summary>
public sealed record ArcRun(Vec2 Centre, double Inner, double Outer, double A0, double Step, int Steps)
{
    public double Walk => (Inner + Outer) / 2;
    public double Angle(int k) => A0 + Step * k;
    public Vec2 At(double angle, double radius) => Centre + new Vec2(Math.Cos(angle), Math.Sin(angle)) * radius;
    /// <summary>The way one climbs at an angle: along the walking line.</summary>
    public Vec2 Tangent(double angle) => new Vec2(-Math.Sin(angle), Math.Cos(angle)) * Math.Sign(Step);
}

/// <summary>A landing: its outline in plan and its finished top.</summary>
public sealed record Landing(Vec2[] Outline, double Z);

/// <summary>A winder: one turning step, its outline and its finished top; it is riser <see cref="Riser"/> of the stair.</summary>
public sealed record Winder(Vec2[] Outline, double Z, int Riser);

/// <summary>
/// What the instance's inputs fix (the width, the risers, the riser, the
/// tread, the landing), each null for "as the type and the rules say".
/// </summary>
/// <para>A U or L turned by winders (report #109) may change its corners on the instance too: <see cref="Winders"/> at the first
/// corner, <see cref="WindersEnd"/> at a U's second, <see cref="Between"/> straight treads between a U's corners; a four-flight
/// stair's (a user's question, 24.12.2026) <see cref="Winders"/>, <see cref="WindersMid"/> and <see cref="WindersEnd"/> at its three.</para>
public sealed record StairInputs(double? Width = null, int? Risers = null, double? RiserHeight = null, double? Tread = null, double? Landing = null, double? Sweep = null,
    int? Winders = null, int? WindersEnd = null, int? Between = null, double? LandingWidth = null, int? LandingRiser = null, int? WindersMid = null);

/// <summary>
/// A stair worked out: the risers n, the riser h and the tread b, the flights,
/// landings and winders laid out in the stair's own frame (the foot of the
/// first riser at the origin, the first flight along +X, the turn to +Y when
/// it turns left), and the checks against the rules.
/// </summary>
public sealed record Resolved(
    StairSpec Spec, double Height, int Risers, double RiserHeight, double Tread, double Width, double LandingLength,
    IReadOnlyList<Flight> Flights, IReadOnlyList<Landing> Landings, IReadOnlyList<Winder> Winders, IReadOnlyList<StairCheck> Checks, ArcRun? Arc = null,
    IReadOnlyList<int>? Corners = null, int Between = 0, SketchRun? Sketch = null)
{
    // Sketch: a stair drawn by sketch (its sides and risers; StairSketch), its treads as winders and landings.
    // Corners: a turn by winders (report #109), the winders asked at each corner (an L's one, a U's two); Between: the straight treads between a U's.
    public double Step => 2 * RiserHeight + Tread;
    public bool Ok => Checks.All(c => c.Ok);
    /// <summary>The top of the stair: where the last riser lands (the centre of its line) and the direction of the last flight.</summary>
    public (Vec2 At, Vec2 Dir) Top
    {
        get
        {
            if (Arc is { } a) { var end = a.Angle(a.Steps); return (a.At(end, a.Walk), a.Tangent(end)); }
            if (Sketch is { } sk) return sk.Across(sk.Walk.Length - 1);
            var f = Flights[^1];
            return (f.Start + f.Dir * RunOf(f), f.Dir);
        }
    }
    /// <summary>
    /// Whether the stair ends with a tread of its own at the upper floor (<see cref="StairFinish.TopTread"/>, in-app report #220):
    /// a stair of flights (not round, not by sketch, not clad as Archicad's, which has its own), never a ramp.
    /// </summary>
    public bool TopTread => Spec.Finish.TopTread && !Spec.IsRamp && Arc == null && Sketch == null && Spec.Finish.Clad == null && Flights.Count > 0;
    /// <summary>Whether <paramref name="f"/> is a flight that reaches the top and ends with the top tread: one more tread past its last riser, flush with the floor above.</summary>
    public bool EndsWithTread(Flight f) => TopTread && f.Risers >= 2 && f.Z0 + f.Risers * RiserHeight >= Risers * RiserHeight - 1e-6;
    /// <summary>A flight's run in plan, from its first riser to the back of its last tread: its last riser's line, or a tread past it with the top tread.</summary>
    public double RunOf(Flight f) => (f.Risers - 1 + (EndsWithTread(f) ? 1 : 0)) * Tread;
    /// <summary>The foot: the middle of the first riser and the way one sets off.</summary>
    public (Vec2 At, Vec2 Dir, Vec2 Left, double Width) Foot =>
        Sketch is { } sk ? (sk.Across(0).At, sk.Across(0).Dir, sk.Across(0).Dir.Perp, (sk.Risers[0][^1] - sk.Risers[0][0]).Length) :
        Arc is { } a ? (a.At(a.A0, a.Walk), a.Tangent(a.A0), a.Tangent(a.A0).Perp, Width) : (Flights[0].Start, Flights[0].Dir, Flights[0].Left, WidthOf(Flights[0]));
    public double WidthOf(Flight f) => f.Width ?? Width;
    /// <summary>The outline of a flight in plan.</summary>
    public Vec2[] FlightOutline(Flight f)
    {
        var run = RunOf(f);
        var l = f.Left * (WidthOf(f) / 2);
        return [f.Start - l, f.Start + f.Dir * run - l, f.Start + f.Dir * run + l, f.Start + l];
    }
    /// <summary>Everything the stair covers in plan, as the outlines of its parts.</summary>
    public IEnumerable<Vec2[]> Footprint() => Flights.Select(FlightOutline).Concat(Landings.Select(l => l.Outline)).Concat(Winders.Select(w => w.Outline));
}

/// <summary>
/// The stair's arithmetic: from the height to climb, the type's rules and
/// what the user fixed, the number of risers, their height and the tread,
/// then the flights laid out for the shape.
/// </summary>
public static class StairSolver
{
    /// <summary>The most risers a stair is made of (a tester's report, #73).</summary>
    public const int MaxRisers = 400;

    public static Resolved Resolve(StairSpec spec, double height, StairInputs? inputs = null, bool turnLeft = true)
    {
        inputs ??= new StairInputs();
        var r = spec.Rules;
        var width = inputs.Width ?? spec.Width;
        var landing = inputs.Landing ?? (spec.LandingLength > 0 ? spec.LandingLength : width);
        // A step outside a door may be a single riser of a few centimetres; a stair between storeys has many.
        height = Math.Max(height, 0.05);
        var least = Math.Clamp(r.MinRisers, 1, 2);

        // The risers: as fixed, else as many as the target riser gives, pushed into the bounds.
        int n;
        if (inputs.Risers is { } fixedN) n = Math.Max(1, fixedN);
        else if (inputs.RiserHeight is { } fixedH && fixedH > 0.01) n = Math.Max(1, (int)Math.Round(height / fixedH));
        else
        {
            n = Math.Max(least, (int)Math.Round(height / r.RiserTarget));
            if (height / n > r.RiserMax + 1e-9) n = (int)Math.Ceiling(height / r.RiserMax);
            if (height / n < r.RiserMin - 1e-9) n = Math.Max(least, (int)Math.Floor(height / r.RiserMin));
        }
        // Never more risers than a stair of the highest climb has (a typed count too): each is a solid of its own.
        n = Math.Min(n, MaxRisers);
        var h = height / n;
        // The tread: as fixed, else the target or the step rule's middle (StairRules.TreadFor), to the half centimetre, within the bounds.
        var b = inputs.Tread is { } fixedB && fixedB > 0.05 ? fixedB
            : Math.Clamp(Math.Round(r.TreadFor(h) / 0.005) * 0.005, r.TreadMin, r.TreadMax);

        if (spec.Round) return ResolveRound(spec, height, n, h, b, width, inputs.Sweep ?? spec.Sweep, turnLeft);
        if (spec.Shape == "square") return ResolveSquare(spec, height, n, h, b, width, inputs, turnLeft);

        // The flights: the risers split by the shape; winders take theirs from the middle.
        var winding = spec.Turns_ && spec.Turn == "winders";
        var w1 = Math.Clamp(inputs.Winders ?? spec.Winders, 1, 6);
        var w2 = spec.Shape == "u" ? Math.Clamp(inputs.WindersEnd ?? spec.WindersEnd ?? w1, 1, 6) : 0;
        // A U whose corners turn each on its own (report #109): winders at the first corner, straight treads along the short
        // side, winders at the second; as many treads between as the risers leave room for (each flight keeps one).
        var between = winding && spec.Shape == "u" ? Math.Clamp(inputs.Between ?? spec.Between, 0, 12) : 0;
        if (between > 0) between = Math.Max(0, Math.Min(between, n - w1 - w2 - 1));
        var corners = winding && spec.Shape == "u" && (between > 0 || w1 != w2) && n - w1 - w2 - between + 1 >= 2;
        var winders = !winding ? 0 : corners ? w1 + w2 : Math.Min(w1 + w2, Math.Max(0, n - 2));
        // The first flight's last riser lands on the first winder and the second flight leaves from the last: the winders add one
        // riser fewer than their count; turning at two corners, the straight treads between them add their own and one more.
        var inFlights = winders == 0 ? n : corners ? n - w1 - w2 - between + 1 : n - winders + 1;
        int[] split;
        if (spec.Shape == "straight") split = [inFlights];
        else if ((inputs.LandingRiser ?? spec.LandingRiser) is { } lr && inFlights > 1)
        {
            var first = Math.Clamp(lr, 1, inFlights - 1);
            split = [first, inFlights - first];
        }
        else split = [(int)Math.Ceiling(inFlights / 2.0), (int)Math.Floor(inFlights / 2.0)];
        if (spec.Shape == "split" && split.Length == 2 && split[1] > 0) return ResolveSplit(spec, height, n, h, b, width, landing, split, turnLeft);
        if (split.Length == 2 && split[1] == 0) split = [inFlights];

        var flights = new List<Flight>();
        var landings = new List<Landing>();
        var winderSteps = new List<Winder>();
        var side = turnLeft ? 1.0 : -1.0;
        var dir = new Vec2(1, 0);
        var left = dir.Perp * side;
        var pos = new Vec2(0, 0);
        var z = 0.0;
        var w = width;

        flights.Add(new Flight(split[0], pos, dir, z));
        z += split[0] * h;
        pos += dir * ((split[0] - 1) * b);
        if (split.Length == 2)
        {
            Vec2 start2, dir2;
            switch (spec.Shape)
            {
                case "straight-landing":
                    landings.Add(new Landing([pos - left * (w / 2), pos + dir * landing - left * (w / 2), pos + dir * landing + left * (w / 2), pos + left * (w / 2)], z));
                    start2 = pos + dir * landing; dir2 = dir;
                    break;
                case "l":
                {
                    var lWid = inputs.LandingWidth ?? (spec.LandingWidth > 0 ? spec.LandingWidth : w);
                    if (winders > 0)
                    {
                        var pivot = pos + left * (w / 2);
                        Vec2[] outer = [pos - left * (w / 2), pos + dir * w - left * (w / 2), pos + dir * w + left * (w / 2)];
                        winderSteps.AddRange(Fan(pivot, outer, winders, z, h, split[0]));
                        z += (winders - 1) * h;
                        start2 = pos + dir * (w / 2) + left * (w / 2);
                    }
                    else
                    {
                        landings.Add(new Landing([pos - left * (w / 2), pos + dir * landing - left * (w / 2), pos + dir * landing + left * (lWid - w / 2), pos + left * (lWid - w / 2)], z));
                        start2 = pos + dir * (landing - w / 2) + left * (lWid - w / 2);
                    }
                    dir2 = left;
                    break;
                }
                default: // u
                {
                    var across = 2 * w + spec.Gap;
                    if (corners)
                    {
                        // The first corner as an L's, a flight of the straight treads along the short side (its last riser landing
                        // on the second corner's first winder), the second corner the same way round; the well as wide as the treads.
                        Vec2[] outer1 = [pos - left * (w / 2), pos + dir * w - left * (w / 2), pos + dir * w + left * (w / 2)];
                        winderSteps.AddRange(Fan(pos + left * (w / 2), outer1, w1, z, h, split[0]));
                        z += (w1 - 1) * h;
                        var mid = new Flight(between + 1, pos + dir * (w / 2) + left * (w / 2), left, z);
                        flights.Add(mid);
                        z += (between + 1) * h;
                        var pivot2 = pos + left * (w / 2 + between * b);
                        Vec2[] outer2 = [pivot2 + dir * w, pivot2 + dir * w + left * w, pivot2 + left * w];
                        winderSteps.AddRange(Fan(pivot2, outer2, w2, z, h, split[0] + w1 + between));
                        z += (w2 - 1) * h;
                        start2 = pos + left * (w + between * b); dir2 = -dir;
                        break;
                    }
                    if (winders > 0)
                    {
                        var pivot = pos + left * (w / 2 + spec.Gap / 2);
                        Vec2[] outer = [pos - left * (w / 2), pos + dir * w - left * (w / 2), pos + dir * w + left * (across - w / 2), pos + left * (across - w / 2)];
                        winderSteps.AddRange(Fan(pivot, outer, winders, z, h, split[0]));
                        z += (winders - 1) * h;
                    }
                    else landings.Add(new Landing([pos - left * (w / 2), pos + dir * landing - left * (w / 2), pos + dir * landing + left * (across - w / 2), pos + left * (across - w / 2)], z));
                    start2 = pos + left * (w + spec.Gap); dir2 = -dir;
                    break;
                }
            }
            flights.Add(new Flight(split[1], start2, dir2, z));
            z += split[1] * h;
        }

        // The straight treads between a U's two winding corners belong to the turn: the risers' bounds are the main flights'.
        IEnumerable<Flight> Runs() => corners ? [flights[0], flights[^1]] : flights;
        var checks = new List<StairCheck>
        {
            new("riser", "Riser", h, r.RiserMin, r.RiserMax, h >= r.RiserMin - 1e-6 && h <= r.RiserMax + 1e-6),
            new("tread", "Tread", b, r.TreadMin, r.TreadMax, b >= r.TreadMin - 1e-6 && b <= r.TreadMax + 1e-6),
            new("step", "2h + b", 2 * h + b, r.StepMin, r.StepMax, 2 * h + b >= r.StepMin - 1e-6 && 2 * h + b <= r.StepMax + 1e-6),
            new("width", "Width", width, r.MinWidth, null, width >= r.MinWidth - 1e-6),
            new("flight", "Risers in a flight", Runs().Max(f => f.Risers), r.MinRisers, r.MaxRisers, Runs().All(f => f.Risers >= r.MinRisers && f.Risers <= r.MaxRisers)),
        };
        if (landings.Count > 0) checks.Add(new("landing", "Landing", landing, width, null, landing >= width - 1e-6));
        return new Resolved(spec, height, n, h, b, width, landing, flights, landings, winderSteps, checks, null,
            winders > 0 ? (spec.Shape == "u" ? [w1, w2] : [w1]) : null, corners ? between : 0);
    }

    static List<StairCheck> Checks(StairRules r, double h, double b, double width, IEnumerable<int> flights)
    {
        var fs = flights.ToList();
        return
        [
            new("riser", "Riser", h, r.RiserMin, r.RiserMax, h >= r.RiserMin - 1e-6 && h <= r.RiserMax + 1e-6),
            new("tread", "Tread", b, r.TreadMin, r.TreadMax, b >= r.TreadMin - 1e-6 && b <= r.TreadMax + 1e-6),
            new("step", "2h + b", 2 * h + b, r.StepMin, r.StepMax, 2 * h + b >= r.StepMin - 1e-6 && 2 * h + b <= r.StepMax + 1e-6),
            new("width", "Width", width, r.MinWidth, null, width >= r.MinWidth - 1e-6),
            new("flight", "Risers in a flight", fs.Max(), r.MinRisers, r.MaxRisers, fs.All(f => f >= r.MinRisers && f <= r.MaxRisers)),
        ];
    }

    /// <summary>
    /// A spiral or curved stair (decision 190): the tread is measured on the walking line (the centre
    /// radius), so each step turns tread ÷ radius; asked to turn a given sweep, the tread follows from it.
    /// The first riser lies across the walking line at the foot (the origin), climbing along +X, the
    /// centre to the side it turns. A spiral is checked for headroom where it passes over itself.
    /// </summary>
    static Resolved ResolveRound(StairSpec spec, double height, int n, double h, double b, double width, double? sweepDeg, bool turnLeft)
    {
        var r = spec.Rules;
        // Sized by its inner radius, its outer one or both (in-app report #323), the width the instance asks taken as the type says.
        (var inner, width) = spec.RoundSize(width);
        var walk = inner + width / 2;
        var steps = Math.Max(1, n - 1);
        if (sweepDeg is { } sw && sw > 0) b = walk * (sw * Math.PI / 180) / steps;
        var side = turnLeft ? 1.0 : -1.0;
        var centre = new Vec2(0, side * walk);
        var a0 = Math.Atan2(-centre.Y, -centre.X);
        var arc = new ArcRun(centre, inner, inner + width, a0, side * b / walk, steps);
        var treads = new List<Winder>();
        for (var k = 0; k < steps; k++)
        {
            // Each tread: the wedge between two risers, its arcs in the pieces Chords makes the outer one of (both alike, so the risers stay straight).
            var (t0, t1) = (arc.Angle(k), arc.Angle(k + 1));
            var m = Chords.Count(arc.Outer, t1 - t0, 2);
            var outer = Enumerable.Range(0, m + 1).Select(i => arc.At(t0 + (t1 - t0) * i / m, arc.Outer));
            var innerPts = Enumerable.Range(0, m + 1).Select(i => arc.At(t1 - (t1 - t0) * i / m, arc.Inner));
            treads.Add(new Winder([.. outer, .. innerPts], (k + 1) * h, k + 1));
        }
        var checks = Checks(r, h, b, width, [n]);
        // The least tread on the inner side (in-app report #323), where regulations measure it: at the inner edge or some way in from it.
        if (r.InnerTreadMin > 0)
        {
            var narrow = Math.Abs(arc.Step) * (inner + Math.Clamp(r.InnerTreadAt, 0, width));
            checks.Add(new("innerTread", "Tread at the inner side", narrow, r.InnerTreadMin, null, narrow >= r.InnerTreadMin - 1e-6));
        }
        if (spec.Shape == "spiral")
        {
            // Headroom where it comes round over itself: the risers in a full turn, less the tread's thickness.
            var perTurn = 2 * Math.PI / Math.Abs(arc.Step);
            if (steps + 1 > perTurn)
            {
                var clear = perTurn * h - spec.Construction.Waist - spec.Finish.TreadThickness - (spec.Finish.TreadThickness > 0 ? spec.Finish.Bed : 0);
                checks.Add(new("headroom", "Headroom", clear, r.Headroom, null, clear >= r.Headroom - 1e-6));
            }
        }
        return new Resolved(spec, height, n, h, b, width, 0, [], [], treads, checks, arc);
    }

    /// <summary>
    /// A split stair (decision 190): the main flight up the middle to a landing as wide as all three,
    /// then two return flights back on either side of it, each with the risers left.
    /// </summary>
    static Resolved ResolveSplit(StairSpec spec, double height, int n, double h, double b, double width, double landing, int[] split, bool turnLeft)
    {
        var r = spec.Rules;
        var side = Math.Max(r.MinWidth, spec.SideWidth ?? Math.Round(width * 0.6 / 0.05) * 0.05);
        var gap = Math.Max(0, spec.Gap);
        var dir = new Vec2(1, 0);
        var left = dir.Perp;
        var first = new Flight(split[0], new Vec2(0, 0), dir, 0);
        var z = split[0] * h;
        var pos = dir * ((split[0] - 1) * b);
        var across = width / 2 + gap + side;
        var deck = new Landing([pos - left * across, pos + dir * landing - left * across, pos + dir * landing + left * across, pos + left * across], z);
        var offset = width / 2 + gap + side / 2;
        // Back down the way it came, beside the main flight; each starts at the landing's near edge.
        var a = new Flight(split[1], pos + left * offset, -dir, z, side);
        var c = new Flight(split[1], pos - left * offset, -dir, z, side);
        var checks = Checks(r, h, b, Math.Min(width, side), split);
        checks.Add(new("landing", "Landing", landing, side, null, landing >= side - 1e-6));
        return new Resolved(spec, height, n, h, b, width, landing, [first, a, c], [deck], [], checks);
    }

    /// <summary>
    /// A four-flight stair round a square well (a user's question, 24.12.2026: "the library stops at three"): four straight
    /// flights, each a quarter turn from the last, round a well on four sides; its three corners each a square as wide as the
    /// flights, a landing (<see cref="StairSpec.Turn"/> "landing") or winders (<c>"winders"</c>: <see cref="StairSpec.Winders"/>,
    /// <see cref="StairSpec.WindersMid"/> and <see cref="StairSpec.WindersEnd"/> at the first, second and third, each fanning from
    /// the well's corner as an L's do). The risers in the flights are split evenly, the first flights taking what does not divide,
    /// or the first flight's as <see cref="StairSpec.LandingRiser"/> says and the rest evenly. The well is as long on each side as
    /// the flights along it, and at least <see cref="StairSpec.Gap"/>: a flight shorter than its side starts that much past its
    /// corner, the corner's landing longer by it (or, after winders, a landing of its own between them and the flight), so the
    /// well is a rectangle and the last flight arrives on the line of the first one's inner side, beside its foot.
    /// </summary>
    static Resolved ResolveSquare(StairSpec spec, double height, int n, double h, double b, double w, StairInputs inputs, bool turnLeft)
    {
        var r = spec.Rules;
        var winding = spec.Turn == "winders";
        var w1 = Math.Clamp(inputs.Winders ?? spec.Winders, 1, 6);
        int[] cs = winding ? [w1, Math.Clamp(inputs.WindersMid ?? spec.WindersMid ?? w1, 1, 6), Math.Clamp(inputs.WindersEnd ?? spec.WindersEnd ?? w1, 1, 6)] : [1, 1, 1];
        // Each corner's winders add one riser fewer than their count; the flights keep one riser each at least, the winders giving way.
        var inFlights = n - cs.Sum(c => c - 1);
        while (inFlights < 4 && cs.Any(c => c > 1))
        {
            var most = Array.IndexOf(cs, cs.Max());
            cs[most]--;
            inFlights++;
        }
        // Too few risers for four flights: a straight flight.
        if (inFlights < 4) return Resolve(spec with { Shape = "straight" }, height, inputs with { Risers = n, RiserHeight = null, Tread = b }, turnLeft);
        var split = new int[4];
        var rest = 0;
        if ((inputs.LandingRiser ?? spec.LandingRiser) is { } lr)
        {
            split[0] = Math.Clamp(lr, 1, inFlights - 3);
            rest = 1;
        }
        var left4 = inFlights - split.Take(rest).Sum();
        for (var k = rest; k < 4; k++) split[k] = left4 / (4 - rest) + (k - rest < left4 % (4 - rest) ? 1 : 0);

        var side = turnLeft ? 1.0 : -1.0;
        var d0 = new Vec2(1, 0);
        var l0 = d0.Perp * side;
        Vec2[] dirs = [d0, l0, d0 * -1, l0 * -1];
        var runs = split.Select(s => (s - 1) * b).ToArray();
        // The well's sides: along the first and third flights, along the second and fourth.
        var wellX = Math.Max(spec.Gap, Math.Max(runs[0], runs[2]));
        var wellY = Math.Max(spec.Gap, Math.Max(runs[1], runs[3]));
        double[] sides = [wellX, wellY, wellX, wellY];

        var flights = new List<Flight>();
        var landings = new List<Landing>();
        var winderSteps = new List<Winder>();
        var pos = new Vec2(0, 0);
        var z = 0.0;
        var riser = 0;
        for (var k = 0; k < 4; k++)
        {
            flights.Add(new Flight(split[k], pos, dirs[k], z));
            z += split[k] * h;
            riser += split[k];
            pos += dirs[k] * runs[k];
            if (k == 3) break;
            var (d, nx) = (dirs[k], dirs[k + 1]);
            var ext = Math.Max(0, sides[k + 1] - runs[k + 1]);
            if (winding)
            {
                // As an L's: from the well's corner round the square's outer corner; then, when the next flight is short of its side, level to it.
                Vec2[] outer = [pos - nx * (w / 2), pos + d * w - nx * (w / 2), pos + d * w + nx * (w / 2)];
                winderSteps.AddRange(Fan(pos + nx * (w / 2), outer, cs[k], z, h, riser));
                z += (cs[k] - 1) * h;
                riser += cs[k] - 1;
                if (ext > 1e-9) landings.Add(new Landing([pos + nx * (w / 2), pos + d * w + nx * (w / 2), pos + d * w + nx * (w / 2 + ext), pos + nx * (w / 2 + ext)], z));
            }
            else landings.Add(new Landing([pos - nx * (w / 2), pos + d * w - nx * (w / 2), pos + d * w + nx * (w / 2 + ext), pos + nx * (w / 2 + ext)], z));
            pos += d * (w / 2) + nx * (w / 2 + ext);
        }
        var checks = Checks(r, h, b, w, split);
        return new Resolved(spec, height, n, h, b, w, w, flights, landings, winderSteps, checks, null, winding ? cs : null);
    }

    /// <summary>Winders fanning from a pivot: the outer path split into equal parts, each step the wedge from the pivot to its part (with the corner it passes).</summary>
    static IEnumerable<Winder> Fan(Vec2 pivot, Vec2[] outer, int count, double z, double h, int firstRiser)
    {
        var lengths = new List<double>();
        for (var i = 0; i + 1 < outer.Length; i++) lengths.Add((outer[i + 1] - outer[i]).Length);
        var total = lengths.Sum();
        Vec2 At(double t)
        {
            var d = t * total;
            for (var i = 0; i < lengths.Count; i++)
            {
                if (d <= lengths[i] + 1e-12 || i == lengths.Count - 1) return outer[i] + (outer[i + 1] - outer[i]) * (lengths[i] < 1e-12 ? 0 : Math.Min(1, d / lengths[i]));
                d -= lengths[i];
            }
            return outer[^1];
        }
        List<Vec2> Between(double t0, double t1)
        {
            var pts = new List<Vec2> { At(t0) };
            var acc = 0.0;
            for (var i = 0; i + 1 < outer.Length; i++)
            {
                acc += lengths[i];
                var t = acc / total;
                if (t > t0 + 1e-9 && t < t1 - 1e-9) pts.Add(outer[i + 1]);
            }
            pts.Add(At(t1));
            return pts;
        }
        for (var i = 0; i < count; i++)
        {
            var ring = new List<Vec2> { pivot };
            ring.AddRange(Between((double)i / count, (double)(i + 1) / count));
            // The first winder is what the flight's last riser climbs to; each next one a riser up.
            yield return new Winder([.. ring], z + i * h, firstRiser + i);
        }
    }
}
