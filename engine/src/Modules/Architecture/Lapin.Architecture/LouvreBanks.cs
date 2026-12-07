using System.Globalization;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.ProfileLibraries;

namespace Lapin.Architecture;

/// <summary>
/// A louvre bank's settings (forum topic 408, decisions 1566 and 1569), one for every bank of a window type (a panel whose operation is
/// <c>louvre</c> or <c>louvre-fixed</c>): the <see cref="Blade"/> ("glass", "aluminium", "timber"), its <see cref="Width"/> across and its
/// <see cref="Thickness"/> (null: the blade's, 6 mm glass, 12 mm aluminium, 18 mm timber), the <see cref="Overlap"/> of two blades when
/// closed (the pitch follows: width less overlap) or a given <see cref="Count"/> of blades spread over the bank (the overlap then follows),
/// the <see cref="Angle"/> the type shows its blades at (degrees from closed, up to <see cref="MaxAngle"/>), the <see cref="Operator"/>
/// ("left" or "right": a lever on that carrier seen from inside; "crank": a winder at the bottom; "none"), the carriers (the side clips that
/// hold and turn the blades) <see cref="CarrierWidth"/> wide and <see cref="CarrierDepth"/> deep. Sizes are indicative, as makers'
/// catalogues give them; the user's own product sets them.
/// </summary>
public sealed record JoineryLouvre(string Blade = "glass", double Width = 0.152, double? Thickness = null, double Overlap = 0.012, int? Count = null,
    double Angle = 0, double MaxAngle = 85, string Operator = "left", double CarrierWidth = 0.025, double CarrierDepth = 0.04)
{
    /// <summary>The blade's thickness: its own, else the blade's (glass 6 mm, aluminium 12 mm, timber 18 mm).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double ThicknessOf => Thickness ?? Blade switch { "aluminium" => 0.012, "timber" => 0.018, _ => 0.006 };

    /// <summary>The mirror image's (a type flipped on one axis): the operator on the other side.</summary>
    public JoineryLouvre Mirrored() => this with { Operator = Operator switch { "left" => "right", "right" => "left", _ => Operator } };
}

/// <summary>
/// Louvred (jalousie) windows (forum topic 408, decisions 1566 and 1569): a panel of a window's grid filled by a bank of horizontal blades
/// that turn together about their long axes between two carriers, closed (overlapping as shingles, the upper blade's lower edge outside the
/// lower one's upper edge, so rain runs off outside) or open up to the type's largest angle. The grid, the frame, mullions, transoms, sills
/// and reveals stay the joinery's. Built here once for the body (3D, the configurator's preview, the IFC body), the drawings (plan, elevation,
/// section) and the quantities (blade count, length and area, the free ventilation area). The type frame is the joinery's: X along the
/// wall, Y across (+Y the exterior), Z up.
/// </summary>
public static class LouvreBanks
{
    public static readonly string[] Operations = ["louvre", "louvre-fixed"];
    public static readonly string[] Blades = ["glass", "aluminium", "timber"];
    public static readonly string[] Operators = ["left", "right", "crank", "none"];

    /// <summary>The blade widths makers offer (indicative): 102, 127 and 152 mm.</summary>
    public static readonly double[] Widths = [0.102, 0.127, 0.152];

    /// <summary>Over this long a blade gets a warning (glass 1.0 m, aluminium and timber 1.5 m; indicative): a mullion is advised, never required.</summary>
    public static double LongBlade(string blade) => blade == "glass" ? 1.0 : 1.5;

    public static bool Is(string operation) => Operations.Contains(operation);

    /// <summary>Whether the type has a louvre bank.</summary>
    public static bool Of(JoinerySpec s) => s.Panels.Any(p => Is(p.Operation));

    static JoineryLouvre L(JoinerySpec s) => s.Louvre ?? new JoineryLouvre();

    /// <summary>
    /// One bank as it is laid out: the blades' ends (<see cref="X0"/>, <see cref="X1"/>, between the carriers), how many, their pitch and
    /// overlap, the first (lowest) blade's pivot height, the tilt from upright they stand at (radians), the pivots' plane across the wall.
    /// </summary>
    public sealed record Bank(CellRect Cell, double X0, double X1, int Count, double Pitch, double Overlap, double First, double Tilt, double Width, double Thickness, double Y)
    {
        public double Length => X1 - X0;

        /// <summary>Each blade's pivot height, the lowest first.</summary>
        public IEnumerable<double> Pivots => Enumerable.Range(0, Count).Select(i => First + i * Pitch);

        /// <summary>Half the blade's extent up (Z) and across (Y) at its tilt.</summary>
        public (double Up, double Across) Half => (Width / 2 * Math.Cos(Tilt) + Thickness / 2 * Math.Sin(Tilt), Width / 2 * Math.Sin(Tilt) + Thickness / 2 * Math.Cos(Tilt));

        /// <summary>
        /// A blade's section about its pivot as (z, y) offsets, anticlockwise: its width running up and in (the upper edge to the interior,
        /// −Y, the lower edge out), its thickness across.
        /// </summary>
        public List<Vec2> Section()
        {
            var (c, s) = (Math.Cos(Tilt), Math.Sin(Tilt));
            Vec2 P(double u, double v) => new(u * c + v * s, -u * s + v * c);
            var (hw, ht) = (Width / 2, Thickness / 2);
            return [P(-hw, -ht), P(hw, -ht), P(hw, ht), P(-hw, ht)];
        }

        /// <summary>The free gap between two blades, square to them (their planes' spacing less a blade's thickness), never under 0.</summary>
        public double Gap => Math.Max(0, Pitch * Math.Sin(Tilt) - Thickness);
    }

    /// <summary>
    /// The tilt from upright (radians) a blade stands at when the bank is turned <paramref name="angleDeg"/> from closed: the angle itself,
    /// but never under the least tilt at which blades <paramref name="pitch"/> apart and <paramref name="thickness"/> thick lap without
    /// meeting (closed, they rest on each other at that tilt).
    /// </summary>
    public static double TiltOf(double angleDeg, double pitch, double thickness)
    {
        var least = pitch > 1e-9 ? Math.Asin(Math.Min(1, thickness / pitch)) : 0;
        return Math.Max(Math.Clamp(angleDeg, 0, 90) * Math.PI / 180, least);
    }

    /// <summary>The bank filling a panel, its blades at the type's angle (or <paramref name="angleDeg"/>).</summary>
    public static Bank Layout(JoinerySpec s, JoineryPanel p, double? angleDeg = null) => Layout(s, Joinery.PanelRect(s, p), angleDeg);

    public static Bank Layout(JoinerySpec s, CellRect r, double? angleDeg = null)
    {
        var l = L(s);
        var (w, t) = (l.Width, l.ThicknessOf);
        var h = r.Z1 - r.Z0;
        int n;
        double pitch;
        if (l.Count is { } given && given >= 1)
        {
            // A count of its own: the blades spread over the bank, the overlap what is left.
            n = given;
            pitch = n == 1 ? w : Math.Max(0, (h - w) / (n - 1));
        }
        else
        {
            // As many blades as fit at the pitch (the width less the overlap), the rest shared by the head and sill clips.
            pitch = Math.Max(1e-3, w - l.Overlap);
            n = Math.Max(1, (int)Math.Floor((h - w) / pitch + 1e-9) + 1);
        }
        var span = (n - 1) * pitch + w;
        var first = r.Z0 + (h - span) / 2 + w / 2;
        var tilt = TiltOf(angleDeg ?? l.Angle, pitch, t);
        return new Bank(r, r.X0 + l.CarrierWidth, r.X1 - l.CarrierWidth, n, pitch, w - pitch, first, tilt, w, t, s.Frame.Offset);
    }

    /// <summary>Why the type's louvre banks cannot be built, or null.</summary>
    public static string? Problem(JoinerySpec s)
    {
        var l = L(s);
        static bool In(double v, double a, double b) => double.IsFinite(v) && v >= a && v <= b;
        if (s.Frameless != null || JoineryShapes.Ringed(s)) return "A louvre bank stands in a framed window's rectangular pane.";
        if (!Blades.Contains(l.Blade)) return $"„{l.Blade}” is not a louvre blade ({string.Join(", ", Blades)}).";
        if (!Operators.Contains(l.Operator)) return $"„{l.Operator}” is not a louvre operator ({string.Join(", ", Operators)}).";
        if (!In(l.Width, 0.03, 0.4)) return "A louvre blade is 30 to 400 mm wide.";
        if (l.Thickness is { } th && !In(th, 0.002, 0.06)) return "A louvre blade is 2 to 60 mm thick.";
        if (!In(l.Overlap, 0, l.Width / 2)) return "Louvre blades overlap by 0 up to half their width.";
        if (l.Count is { } c && c is < 1 or > 80) return "A louvre bank has 1 to 80 blades.";
        if (!In(l.MaxAngle, 0, 90)) return "A louvre's largest angle is 0 to 90°.";
        if (!In(l.Angle, 0, l.MaxAngle)) return "The louvre's angle is between closed (0°) and its largest angle.";
        if (!In(l.CarrierWidth, 0.005, 0.1) || !In(l.CarrierDepth, 0.01, 0.2)) return "A louvre carrier is 5 to 100 mm wide and 10 to 200 mm deep.";
        foreach (var p in Joinery.Normalised(s).Where(p => Is(p.Operation)))
        {
            var r = Joinery.PanelRect(s, p);
            if (JoineryShapes.PaneOutline(s, r, 0) != null) return "A louvre bank is a rectangle: put a transom under the arched head.";
            if (r.X1 - r.X0 < 2 * l.CarrierWidth + 0.1) return "A louvre bank is too narrow for its carriers: widen the pane or slim the carriers.";
            if (r.Z1 - r.Z0 < l.Width) return "A louvre bank is lower than one blade: raise the pane or narrow the blades.";
            if (l.Count is > 1 && Layout(s, r).Pitch < l.ThicknessOf) return "Too many blades for the bank: they would stand closer than their thickness.";
        }
        return null;
    }

    /// <summary>A warning the configurator shows, never a refusal: a blade longer than its material is usually made (indicative).</summary>
    public static string? Warning(JoinerySpec s)
    {
        var l = L(s);
        var longest = Joinery.Normalised(s).Where(p => Is(p.Operation)).Select(p => Layout(s, p).Length).DefaultIfEmpty(0).Max();
        return longest > LongBlade(l.Blade) + 1e-9
            ? $"Blades {Numbers.Mm(longest)} mm long: {l.Blade} blades are usually up to {Numbers.Mm(LongBlade(l.Blade))} mm (indicative); a mullion shortens them."
            : null;
    }

    // ─── Body ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A bank's parts in the type frame: the two carriers (role "carrier") standing in the pane's jambs, each blade (role "blade") its true
    /// section at its tilt along X between them, and an operable bank's operator (a lever or a winder, roles "hardware" and "handle").
    /// </summary>
    public static IEnumerable<JoineryBox> Boxes(JoinerySpec s, JoineryPanel p, CellRect r)
    {
        var l = L(s);
        var b = Layout(s, r);
        var (cy0, cy1) = (b.Y - l.CarrierDepth / 2, b.Y + l.CarrierDepth / 2);
        yield return new("carrier", new(r.X0, cy0, r.Z0), new(b.X0, cy1, r.Z1));
        yield return new("carrier", new(b.X1, cy0, r.Z0), new(r.X1, cy1, r.Z1));
        var (up, across) = b.Half;
        var outline = new MemberOutline(b.Section(), []);
        foreach (var z in b.Pivots)
            yield return new JoineryBox("blade", new(b.X0, b.Y - across, z - up), new(b.X1, b.Y + across, z + up)) { Member = new JoineryMember(outline, false, 1) };
        if (p.Operation != "louvre" || l.Operator == "none") yield break;
        // The operator on the room face of a carrier: a lever at mid-height, or a winder at the bottom with its crank.
        var left = l.Operator != "right";
        var (x0, x1) = left ? (b.X1, r.X1) : (r.X0, b.X0);
        var xm = (x0 + x1) / 2;
        if (l.Operator == "crank")
        {
            yield return new("hardware", new(x0, cy0 - 0.03, r.Z0 + 0.02), new(x1, cy0, r.Z0 + 0.1));
            yield return new("handle", new(xm - 0.006, cy0 - 0.05, r.Z0 + 0.05), new(xm + 0.006, cy0 - 0.03, r.Z0 + 0.15));
            yield break;
        }
        var zm = (r.Z0 + r.Z1) / 2;
        yield return new("hardware", new(x0, cy0 - 0.012, zm - 0.04), new(x1, cy0, zm + 0.04));
        yield return new("handle", new(xm - 0.008, cy0 - 0.03, zm - 0.15), new(xm + 0.008, cy0 - 0.012, zm + 0.01));
    }

    // ─── Drawings ─────────────────────────────────────────────────────────

    /// <summary>Where the plane at <paramref name="z"/> cuts a blade with its pivot at <paramref name="pivot"/>: its extent across (Y), or null.</summary>
    public static (double Y0, double Y1)? Cut(Bank b, double pivot, double z)
    {
        var sec = b.Section();
        var ys = new List<double>();
        for (var i = 0; i < sec.Count; i++)
        {
            var (p, q) = (sec[i], sec[(i + 1) % sec.Count]);
            var (z0, z1) = (pivot + p.X, pivot + q.X);
            if ((z0 <= z && z1 > z) || (z1 <= z && z0 > z)) ys.Add(b.Y + p.Y + (q.Y - p.Y) * (z - z0) / (z1 - z0));
        }
        return ys.Count >= 2 ? (ys.Min(), ys.Max()) : null;
    }

    /// <summary>
    /// A bank in plan at the cut <paramref name="z"/>: fine (LOD 300), the blade the cut crosses cut with its true section (glass thin);
    /// medium and coarse, two thin lines, the front and back of the blades' sweep.
    /// </summary>
    public static IEnumerable<JStroke> Plan(JoinerySpec s, JoineryPanel p, double z, int level)
    {
        var b = Layout(s, p);
        if (z < b.Cell.Z0 || z > b.Cell.Z1) yield break;
        var glass = L(s).Blade == "glass";
        if (level >= PlanDetail.Fine)
        {
            foreach (var pivot in b.Pivots)
                if (Cut(b, pivot, z) is var (y0, y1) && y1 - y0 > 1e-9)
                    yield return new([new(b.X0, y0), new(b.X1, y0), new(b.X1, y1), new(b.X0, y1)], glass ? "thin" : "cut", true);
            yield break;
        }
        var across = b.Half.Across;
        foreach (var y in new[] { b.Y - across, b.Y + across }) yield return new([new(b.X0, y), new(b.X1, y)], "thin");
    }

    /// <summary>
    /// A bank in elevation (seen from inside, in the type frame): the carriers, and the jalousie's symbol, a line at each blade's lower
    /// edge and one at the top blade's upper edge (closer together as the blades turn open); its operator with the hardware.
    /// </summary>
    public static IEnumerable<JStroke> Elevation(JoinerySpec s, JoineryPanel p, bool hardware)
    {
        var b = Layout(s, p);
        var r = b.Cell;
        yield return new([new(b.X0, r.Z0), new(b.X0, r.Z1)], "thin");
        yield return new([new(b.X1, r.Z0), new(b.X1, r.Z1)], "thin");
        var up = b.Half.Up;
        foreach (var z in b.Pivots) yield return new([new(b.X0, z - up), new(b.X1, z - up)], "thin");
        var top = b.First + (b.Count - 1) * b.Pitch + up;
        yield return new([new(b.X0, top), new(b.X1, top)], "thin");
        if (!hardware || p.Operation != "louvre") yield break;
        foreach (var h in Boxes(s, p, r).Where(x => x.Role is "handle" or "hardware"))
            yield return new([new(h.Min.X, h.Min.Z), new(h.Max.X, h.Min.Z), new(h.Max.X, h.Max.Z), new(h.Min.X, h.Max.Z)], "outline", true);
    }

    // ─── Schedules, quantities, IFC ───────────────────────────────────────

    /// <summary>The IFC term Lapin writes for a bank in its Lapin_Joinery PanelOperations, and reads back: LOUVRE, LOUVREFIXED.</summary>
    public static string Term(string op) => op == "louvre-fixed" ? "LOUVREFIXED" : "LOUVRE";

    /// <summary>A bank's operation from its term (any case, - or _ between words); null for any other.</summary>
    public static string? FromTerm(string? term) => (term ?? "").Trim().ToUpperInvariant().Replace("_", "").Replace("-", "").Replace(" ", "") switch
    {
        "LOUVRE" or "LOUVER" or "JALOUSIE" => "louvre",
        "LOUVREFIXED" or "LOUVERFIXED" or "FIXEDLOUVRE" or "FIXEDLOUVER" => "louvre-fixed",
        _ => null,
    };

    static string Mm(double m) => Numbers.Mm(m);
    static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>The schedule's Opening words for a bank.</summary>
    public static string Label(string op, string? lang = null) => Schedules.ScheduleWords.Of(op == "louvre-fixed" ? "fixed louvre" : "louvre", lang);

    /// <summary>The schedule's Hanging row for a louvred window: its blades (how many, the material, the width), the largest angle.</summary>
    public static string Describe(JoinerySpec s, string? lang = null)
    {
        var l = L(s);
        var n = Joinery.Normalised(s).Where(p => Is(p.Operation)).Sum(p => Layout(s, p).Count);
        return Schedules.ScheduleWords.Format("{0} blades, {1}, {2} mm", lang, n.ToString(CultureInfo.InvariantCulture), Schedules.ScheduleWords.Of(l.Blade, lang), Mm(l.Width))
            + ", " + Schedules.ScheduleWords.Format("up to {0}°", lang, N(l.MaxAngle));
    }

    /// <summary>
    /// The banks' own measures (quantities, Lapin_Louvre): the blades (how many, their total length and area, to order glass cut to length),
    /// the free ventilation area at the largest angle (each bank's blade length × the gaps square to the blades between its blades, at most
    /// the bank's own area) and at the angle shown.
    /// </summary>
    public static IEnumerable<(string Name, double Value, string Unit)> Quantities(JoinerySpec s)
    {
        var l = L(s);
        var banks = Joinery.Normalised(s).Where(p => Is(p.Operation)).Select(p => (Shown: Layout(s, p), Open: Layout(s, p, l.MaxAngle))).ToList();
        if (banks.Count == 0) yield break;
        double Free(Bank b) => Math.Min(b.Length * (b.Cell.Z1 - b.Cell.Z0), b.Length * (b.Count - 1) * b.Gap);
        yield return ("BladeCount", banks.Sum(x => x.Shown.Count), "COUNT");
        yield return ("BladeLength", banks.Max(x => x.Shown.Length), "LENGTH");
        yield return ("BladeLengthTotal", banks.Sum(x => x.Shown.Count * x.Shown.Length), "LENGTH");
        yield return ("BladeArea", banks.Sum(x => x.Shown.Count * x.Shown.Length * x.Shown.Width), "AREA");
        yield return ("FreeArea", banks.Sum(x => Free(x.Open)), "AREA");
        yield return ("FreeAreaShown", banks.Sum(x => Free(x.Shown)), "AREA");
    }

    /// <summary>What IFC's terms cannot say of the banks, for the type's Lapin_Joinery set (decision 1569); read back by <see cref="FromProperties"/>.</summary>
    public static IEnumerable<(string Name, string Value)> Properties(JoinerySpec s)
    {
        var l = L(s);
        var first = Joinery.Normalised(s).Where(p => Is(p.Operation)).Select(p => Layout(s, p)).First();
        yield return ("LouvreBlade", l.Blade);
        yield return ("LouvreBladeWidth", N(l.Width));
        yield return ("LouvreBladeThickness", N(l.ThicknessOf));
        yield return ("LouvreOverlap", N(l.Overlap));
        if (l.Count is { } c) yield return ("LouvreBladeCount", c.ToString(CultureInfo.InvariantCulture));
        yield return ("LouvrePitch", N(first.Pitch));
        yield return ("LouvreAngle", N(l.Angle));
        yield return ("LouvreMaxAngle", N(l.MaxAngle));
        yield return ("LouvreOperator", l.Operator);
    }

    /// <summary>A bank's settings from what a file's Lapin_Joinery set says (<paramref name="get"/> a property by name); null without its blade.</summary>
    public static JoineryLouvre? FromProperties(Func<string, string?> get)
    {
        if (get("LouvreBlade") is not { Length: > 0 } blade || !Blades.Contains(blade)) return null;
        double? D(string name) => double.TryParse(get(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        var d = new JoineryLouvre();
        return new JoineryLouvre(blade, D("LouvreBladeWidth") ?? d.Width, D("LouvreBladeThickness"), D("LouvreOverlap") ?? d.Overlap,
            D("LouvreBladeCount") is { } n ? (int)Math.Round(n) : null, D("LouvreAngle") ?? d.Angle, D("LouvreMaxAngle") ?? d.MaxAngle,
            get("LouvreOperator") is { } op && Operators.Contains(op) ? op : d.Operator);
    }
}
