using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// A pile's enlarged base (a bored pile's bell, round piles only): from the toe up, a cylinder <see cref="Foot"/> tall of the
/// bell's <see cref="Diameter"/>, then a cone <see cref="Height"/> tall narrowing to the shaft.
/// </summary>
public sealed record PileBell(double Diameter, double Height, double Foot)
{
    public double Total => Height + Foot;

    public JsonObject ToJson() => new() { ["diameter"] = Diameter, ["height"] = Height, ["foot"] = Foot };

    public static PileBell? From(JsonNode? n) =>
        n is JsonObject o && Json.Number(o["diameter"]) is { } d && d > 0 && Json.Number(o["height"]) is { } h && h >= 0
            ? new PileBell(d, h, Math.Max(0, Json.Number(o["foot"]) ?? 0)) : null;
}

/// <summary>
/// Piles (decision 1018): an IfcPile stands at a point, its section (round, square or rectangular, or a steel profile) and
/// length from its IfcPileType, with an optional bell at its toe. Its top is under the footing or pile cap it carries (that
/// footing's bottom, plus how far its head goes into it, <see cref="EmbedOf"/>: NP 123 9.4.4 by its connection, decision 1026), worked out on every ask; a pile under no
/// footing hangs from its storey's elevation plus its <c>topOffset</c>. Its kind is IFC's PredefinedType (BORED, DRIVEN…),
/// how it is made IFC4's ConstructionType (CAST_IN_PLACE…), both on its type.
/// </summary>
public static class Piles
{
    /// <summary>IFC4's and IFC 4.3's IfcPileTypeEnum (USERDEFINED and NOTDEFINED aside).</summary>
    public static readonly string[] Kinds = ["BORED", "DRIVEN", "JETGROUTING", "COHESION", "FRICTION", "SUPPORT"];
    /// <summary>IFC4's IfcPileConstructionEnum (USERDEFINED and NOTDEFINED aside).</summary>
    public static readonly string[] Constructions = ["CAST_IN_PLACE", "COMPOSITE", "PRECAST_CONCRETE", "PREFAB_STEEL"];

    public const string BellKey = "bell";
    public const string ConstructionKey = "construction";
    /// <summary>The footing (a pile cap, a pad or a strip) the pile carries: its top follows that footing's bottom.</summary>
    public const string CapKey = "cap";
    /// <summary>How far the pile's intact concrete head goes up into its footing (m): the pile's own, else its type's, else <see cref="DefaultEmbed"/> by its head's connection.</summary>
    public const string EmbedKey = "embed";
    /// <summary>How the pile's head is held in its footing (a pile type's): <c>pinned</c> (articulated, the default) or <c>fixed</c> (încastrat).</summary>
    public const string ConnectionKey = "connection";
    public static readonly string[] Connections = ["pinned", "fixed"];

    /// <summary>
    /// The intact concrete head's length inside the footing, by the head's connection (decision 1026), indicative (the user's to
    /// change on the type or the pile): NP 123 (Normativ privind proiectarea geotehnică a fundațiilor pe piloți) 9.4.4.1, piles
    /// held as articulated in the cap (compression, small horizontal forces): 5 cm; 9.4.4.2, piles held as fixed (uplift, large
    /// horizontal forces): 15 cm. The longitudinal bars go further into the cap (9.4.4: at least 25 cm articulated; fixed, by
    /// calculation, EN 1992-1-1 8.4, but at least 40 Ø plain or 20 Ø ribbed bars): <see cref="BarAnchorage"/>.
    /// </summary>
    public static double DefaultEmbed(string connection) => connection == "fixed" ? 0.15 : 0.05;

    /// <summary>
    /// The least anchorage of the pile's longitudinal bars into its footing, NP 123 9.4.4.1–2 (indicative): articulated, 0.25 m;
    /// fixed, by calculation (EN 1992-1-1 8.4.3–8.4.4, lbd) but not under 20 bar diameters (ribbed bars) or 40 (plain bars).
    /// </summary>
    public static (double? Metres, int? Diameters, string Rule) BarAnchorage(string connection, bool ribbed = true) =>
        connection == "fixed" ? (null, ribbed ? 20 : 40, $"by calculation (EN 1992-1-1 8.4.4, lbd), at least {(ribbed ? 20 : 40)} Ø ({(ribbed ? "ribbed" : "plain")} bars), NP 123 9.4.4.2")
            : (0.25, null, "at least 25 cm, NP 123 9.4.4.1");

    /// <summary>A pile type's head connection: as it says, else pinned.</summary>
    public static string ConnectionOf(Entity? type) => (string?)type?.Attrs[ConnectionKey] == "fixed" ? "fixed" : "pinned";

    /// <summary>How far a pile's head goes into its footing: its own, its type's, else its connection's default (NP 123 9.4.4).</summary>
    public static double EmbedOf(IModelView m, Entity pile)
    {
        if (pile.NumOrNull(EmbedKey) is { } own) return own;
        var type = Place.TypeOf(m, pile.Id);
        return type?.NumOrNull(EmbedKey) ?? DefaultEmbed(ConnectionOf(type));
    }

    /// <summary>
    /// How far a pile's axis stands in from its footing's sides by default: NP 123 9.4.3, the pile's outer face at least one
    /// pile width (d) from the cap's edge, and not less than 25 cm: d/2 + max(d, 0.25) (indicative).
    /// </summary>
    public static double DefaultEdge(Section s) { var d = Math.Max(s.Width, s.Depth); return d / 2 + Math.Max(d, 0.25); }

    /// <summary>
    /// The least distance between piles' axes by default, NP 123 9.3.1 (indicative): 3d for driven piles (de îndesare), 2d + D/100
    /// for bored ones (de dislocuire), D the pile's length; d the diameter or the section's smaller side.
    /// </summary>
    public static double DefaultSpacing(Section s, double length, string kind)
    {
        var d = Math.Min(s.Width, s.Depth);
        return kind == "DRIVEN" ? 3 * d : 2 * d + length / 100;
    }

    public static Entity CreateType(IEdit edit, string? name, Section section, double length, string? kind, string? construction, PileBell? bell, string material,
        string? connection = null, double? embed = null)
    {
        if (!(length > 0)) throw new CommandException("A pile's length must be positive.");
        var pre = Kind(kind);
        var attrs = new JsonObject { ["section"] = section.ToJson(), ["length"] = length, ["material"] = Materials.Ensure(edit, material).Id };
        if (Connection(connection) is { } cn) attrs[ConnectionKey] = cn;
        if (embed is { } em) attrs[EmbedKey] = em >= 0 ? em : throw new CommandException("A pile's head goes into its footing, not out of it.");
        if (Construction(construction) is { } c) attrs[ConstructionKey] = c;
        if (Checked(bell, section, length) is { } b) attrs[BellKey] = b.ToJson();
        var type = new Entity(edit.NewId(), IfcClass.PileType, string.IsNullOrWhiteSpace(name) ? AutoName(section, length, SizeNames.Unit(edit.Model)) : name.Trim(), attrs, pre);
        edit.Add(type);
        return type;
    }

    public static Entity DefaultType(IEdit edit) => CreateType(edit, null, Section.Circle(0.6), 12, "BORED", "CAST_IN_PLACE", null, "Reinforced concrete");

    public static string AutoName(Section section, double length, string unit) => $"Pile {SizeNames.Of(section, unit)} L{length:0.##}";

    /// <summary>The kind as IFC writes it (upper case), BORED when none is given; refused when IFC has no such kind.</summary>
    public static string Kind(string? kind)
    {
        var k = string.IsNullOrWhiteSpace(kind) ? "BORED" : kind.Trim().ToUpperInvariant();
        return Kinds.Contains(k) || k is "USERDEFINED" or "NOTDEFINED" ? k : throw new CommandException($"A pile is {string.Join(", ", Kinds)}.");
    }

    /// <summary>How it is made, as IFC writes it; null when not said.</summary>
    public static string? Construction(string? construction)
    {
        if (string.IsNullOrWhiteSpace(construction)) return null;
        var c = construction.Trim().ToUpperInvariant();
        return Constructions.Contains(c) || c is "USERDEFINED" or "NOTDEFINED" ? c : throw new CommandException($"A pile is made {string.Join(", ", Constructions)}.");
    }

    /// <summary>The head's connection, as given (pinned or fixed); null when not said.</summary>
    public static string? Connection(string? connection)
    {
        if (string.IsNullOrWhiteSpace(connection)) return null;
        var c = connection.Trim().ToLowerInvariant();
        return Connections.Contains(c) ? c : throw new CommandException("A pile's head is pinned or fixed in its footing.");
    }

    /// <summary>The soil's stiffness under a pile (decision 1034): the pile's own, else its type's; null when the study gives none.</summary>
    public const string SoilKey = "soil";

    /// <summary>The soil's stiffness a pile has (its own <see cref="SoilKey"/>, else its type's), or null.</summary>
    public static PileSoil? SoilOf(IModelView m, Entity pile) => PileSoil.From(pile.Attrs[SoilKey]) ?? PileSoil.From(Place.TypeOf(m, pile.Id)?.Attrs[SoilKey]);

    /// <summary>A bell checked against its pile: round piles only, wider than the shaft, shorter than the pile.</summary>
    public static PileBell? Checked(PileBell? bell, Section section, double length)
    {
        if (bell == null) return null;
        if (section.Kind != "circle") throw new CommandException("Only a round pile has a bell.");
        if (!(bell.Diameter > section.Width)) throw new CommandException("A pile's bell is wider than its shaft.");
        if (!(bell.Total < length)) throw new CommandException("A pile's bell is shorter than the pile.");
        return bell;
    }

    public static (Section Section, string? Material, double Length, PileBell? Bell) Spec(IModelView m, Entity pile)
    {
        var type = Place.TypeOf(m, pile.Id);
        var section = Section.From(type?.Attrs["section"]) ?? Section.Circle(0.6);
        var length = pile.NumOrNull("length") ?? type?.NumOrNull("length") ?? 12;
        var bell = section.Kind == "circle" ? PileBell.From(type?.Attrs[BellKey]) : null;
        if (bell != null && !(bell.Diameter > section.Width && bell.Total < length)) bell = null;
        return (section, type?.Str("material"), length, bell);
    }

    /// <summary>Where a pile's top and toe are (absolute, m), by which rule ("cap": under its footing; "storey"), and its footing.</summary>
    public sealed record PileLevel(double Top, double Bottom, string Rule, Entity? Cap);

    /// <summary>A pile's level, worked out on every ask: under its footing when it has one still there, else from its storey.</summary>
    public static PileLevel Level(Entity pile, IModelView m)
    {
        var length = Spec(m, pile).Length;
        if (pile.Str(CapKey) is { Length: > 0 } capId && m.Get(capId) is { Class: IfcClass.Footing } cap && FootingBottom(m, cap) is { } bottom)
        {
            var top = bottom + EmbedOf(m, pile);
            return new(top, top - length, "cap", cap);
        }
        var t = (Spatial.StoreyOf(m, pile.Id)?.Num("elevation") ?? 0) + pile.Num("topOffset");
        return new(t, t - length, "storey", null);
    }

    /// <summary>A footing's underside (absolute, m): a pad's as its level says, a strip's its type's bottom under its level.</summary>
    public static double? FootingBottom(IModelView m, Entity footing)
    {
        if (PadFootings.Level(footing, m) is { } pad) return pad.Bottom;
        if (Place.TypeOf(m, footing.Id) is { } t && StripFootings.IsStrip(t)) return Place.Elevation(m, footing) + t.Num("bottom", -1.8);
        return null;
    }

    /// <summary>The footing a point stands under: of the pads whose lowest step and the strips whose footing holds it, the lowest; null when none.</summary>
    public static Entity? FootingOver(IModelView m, Vec2 p)
    {
        Entity? best = null;
        var low = double.PositiveInfinity;
        foreach (var f in m.OfClass(IfcClass.Footing))
        {
            if (Place.TypeOf(m, f.Id) is not { } t) continue;
            bool holds;
            if (PadFootings.IsPad(t))
            {
                var s = PadFootings.Steps(t)[0];
                holds = Polygon2.Inside([Place.Placed(Section.Rectangle(s.Length + 2e-3, s.Width + 2e-3).Outline(), Place.Point(f), f.Num("rotation"))], p);
            }
            else if (StripFootings.IsStrip(t) && f.Attrs["start"] != null)
            {
                var width = t.Num("footingWidth", 0.6);
                if (StripFootings.ProfileOf(m, t) is { } pr) { var (u0, u1, _, _) = pr.Bounds; width = u1 - u0; }
                var c = PathCurve.Of(f);
                holds = c.Distance(p) <= width / 2 + 1e-3 && (c.IsArc || InSpan(c.Start, c.End, p));
            }
            else continue;
            if (!holds || FootingBottom(m, f) is not { } b || b >= low) continue;
            (best, low) = (f, b);
        }
        return best;
    }

    static bool InSpan(Vec2 a, Vec2 b, Vec2 p)
    {
        var ab = b - a;
        var t = Vec2.Dot(p - a, ab) / Math.Max(1e-12, Vec2.Dot(ab, ab));
        return t >= -1e-6 && t <= 1 + 1e-6;
    }

    /// <summary>A ring of <paramref name="n"/> corners round a circle (the first on +x), as the chord rule makes one.</summary>
    static List<Vec2> Ring(Vec2 at, double r, int n) =>
        [.. Enumerable.Range(0, n).Select(k => new Vec2(at.X + r * Math.Cos(2 * Math.PI * k / n), at.Y + r * Math.Sin(2 * Math.PI * k / n)))];

    /// <summary>The pile's body: its section extruded from its toe to its top, or, with a bell, one solid lofted through its rings (each as many corners as the chord rule gives the bell).</summary>
    public static Solid? Body(IModelView m, Entity pile)
    {
        var (section, _, length, bell) = Spec(m, pile);
        var level = Level(pile, m);
        var at = Place.Point(pile);
        if (bell == null)
        {
            var holes = section.Holes();
            var outline = Place.Placed(section.Outline(), at, pile.Num("rotation"));
            if (holes.Count == 0) return Prism.ExtrudeFootprint(outline, level.Bottom, length, "pile");
            IReadOnlyList<Vec3> Up(IEnumerable<Vec2> ring) => Place.Placed(ring, at, pile.Num("rotation")).Select(p => p.At(level.Bottom)).ToList();
            return Prism.Extrude(Up(section.Outline()), holes.Select(Up).ToList(), new Vec3(0, 0, length), "pile");
        }
        var n = Chords.Circle(bell.Diameter / 2);
        var (rb, rs) = (bell.Diameter / 2, section.Width / 2);
        var z = level.Bottom;
        var rings = new List<IReadOnlyList<Vec3>> { Ring(at, rb, n).Select(p => p.At(z)).ToList() };
        if (bell.Foot > 1e-9) rings.Add(Ring(at, rb, n).Select(p => p.At(z + bell.Foot)).ToList());
        rings.Add(Ring(at, rs, n).Select(p => p.At(z + bell.Total)).ToList());
        rings.Add(Ring(at, rs, n).Select(p => p.At(level.Top)).ToList());
        return Lofts.Rings(rings, "pile");
    }

    /// <summary>What a pile cuts others with (its footing round its head): its body.</summary>
    public static Solid? Envelope(Entity pile, IModelView m) => Body(m, pile);

    public static ElementGeometry? Geometry(Entity pile, IModelView m, IServices? services)
    {
        var (section, material, _, bell) = Spec(m, pile);
        if (Body(m, pile) is not { } solid) return new ElementGeometry([], Diagnostics: ["The pile has no body."]);
        var problems = new List<string>();
        var parts = CutPriorities.Apply(pile, m, services, [new GeometryPart(pile.Name, Materials.ColorOf(m, material), solid, material, "body")], problems);
        var at = Place.Point(pile);
        var rotation = pile.Num("rotation");
        var footprint = Place.Placed(section.Outline(), at, rotation);
        var plan = new List<PlanItem> { new("outline", true, footprint) };
        // A pile's symbol in plan: its outline crossed corner to corner (a round one across its box).
        var (w, d) = (section.Width / 2, section.Depth / 2);
        var box = Place.Placed([new Vec2(-w, -d), new Vec2(w, -d), new Vec2(w, d), new Vec2(-w, d)], at, rotation);
        if (section.Kind == "circle")
        {
            var k = Math.Sqrt(0.5);
            box = Place.Placed([new Vec2(-w * k, -w * k), new Vec2(w * k, -w * k), new Vec2(w * k, w * k), new Vec2(-w * k, w * k)], at, rotation);
        }
        plan.Add(new PlanItem("symbol", false, [box[0], box[2]]));
        plan.Add(new PlanItem("symbol", false, [box[1], box[3]]));
        if (bell != null) plan.Add(new PlanItem("dashed", true, Chords.Ring(at, bell.Diameter / 2)));
        return new ElementGeometry(parts, plan, [at], problems.Count > 0 ? problems : null);
    }

    /// <summary>The bell's volume and its side's area, worked out from its sizes (the true cone and cylinder, not their chords).</summary>
    static (double Volume, double Side) BellOf(PileBell b, double shaft)
    {
        var (R, r) = (b.Diameter / 2, shaft / 2);
        var volume = Math.PI * b.Height / 3 * (R * R + R * r + r * r) + Math.PI * R * R * b.Foot;
        var slant = Math.Sqrt(b.Height * b.Height + (R - r) * (R - r));
        return (volume, Math.PI * (R + r) * slant + 2 * Math.PI * R * b.Foot);
    }

    public static IEnumerable<QuantitySet> Quantities(Entity pile, ElementGeometry? g, IModelView m)
    {
        if (g == null || g.Parts.Count == 0) yield break;
        var (section, _, length, bell) = Spec(m, pile);
        var shaft = length - (bell?.Total ?? 0);
        var perimeter = section.Kind == "circle" ? Math.PI * section.Width : Perimeter(section.Outline());
        var (bellVolume, bellSide) = bell != null ? BellOf(bell, section.Width) : (0, 0);
        var gross = section.Area * shaft + bellVolume;
        var net = g.Parts.Sum(p => Measure.Volume(p.Solid)) * section.RealRatio;
        var toe = bell != null ? Math.PI * bell.Diameter * bell.Diameter / 4 : section.Area;
        yield return new QuantitySet("Qto_PileBaseQuantities",
        [
            new("Length", length, "LENGTH"),
            new("CrossSectionArea", section.Area, "AREA", "Cross section"),
            new("OuterSurfaceArea", perimeter * shaft + bellSide, "AREA", "Outer surface"),
            new("GrossSurfaceArea", perimeter * shaft + bellSide + toe, "AREA", "Gross surface"),
            new("GrossVolume", gross, "VOLUME", "Gross volume"),
            new("NetVolume", net, "VOLUME", "Net volume"),
        ]);
    }

    static double Perimeter(IReadOnlyList<Vec2> ring)
    {
        var p = 0.0;
        for (var i = 0; i < ring.Count; i++) p += (ring[(i + 1) % ring.Count] - ring[i]).Length;
        return p;
    }

    /// <summary>A pile's body in IFC: its section (a circle as IfcCircleProfileDef) extruded from its toe; null with a bell (its faces).</summary>
    public static IfcSweptBody? IfcBody(IModelView m, Entity pile)
    {
        if (pile.Class != IfcClass.Pile || StoredBodies.Has(pile)) return null;
        var (section, _, length, bell) = Spec(m, pile);
        if (bell != null) return null;
        var r = pile.Num("rotation") * Math.PI / 180;
        var level = Level(pile, m);
        return new IfcSweptBody(section.Sweep(m, Place.Point(pile).At(level.Bottom), new Vec3(Math.Cos(r), Math.Sin(r), 0), Vec3.UnitZ, length, false), [], []);
    }

    /// <summary>
    /// The points of a pattern of <paramref name="columns"/> × <paramref name="rows"/> piles, along and across a footing turned
    /// <paramref name="rotation"/>° at <paramref name="at"/>, <paramref name="along"/> and <paramref name="across"/> apart.
    /// </summary>
    public static List<Vec2> Pattern(Vec2 at, double rotation, int columns, int rows, double along, double across)
    {
        var local = new List<Vec2>();
        for (var j = 0; j < rows; j++)
            for (var i = 0; i < columns; i++)
                local.Add(new Vec2((i - (columns - 1) / 2.0) * along, (j - (rows - 1) / 2.0) * across));
        return [.. Place.Placed(local, at, rotation)];
    }

    /// <summary>A pile of the type at the point, on the storey, under the footing given (or the one over the point), as one entity.</summary>
    public static Entity Add(IEdit edit, Entity storey, Entity type, Vec2 at, double rotation, Entity? cap, double? topOffset, double? embed)
    {
        var attrs = new JsonObject { ["at"] = Place.Json2(at), ["rotation"] = rotation };
        if (cap != null) attrs[CapKey] = cap.Id;
        if (topOffset is { } to && to != 0) attrs["topOffset"] = to;
        if (embed is { } em) attrs[EmbedKey] = em >= 0 ? em : throw new CommandException("A pile's head goes into its footing, not out of it.");
        var pile = new Entity(edit.NewId(), IfcClass.Pile, type.Name, attrs, type.PredefinedType ?? "BORED");
        edit.Add(pile);
        Spatial.Contain(edit, storey.Id, pile.Id);
        edit.Relate(IfcClass.RelDefinesByType, type.Id, pile.Id);
        return pile;
    }

    /// <summary>The piles that carry a footing.</summary>
    public static IEnumerable<Entity> Under(IModelView m, string footingId) => m.OfClass(IfcClass.Pile).Where(p => p.Str(CapKey) == footingId);
}

/// <summary>Piles without a bell written to IFC as their section extruded (an IfcCircleProfileDef for a round one).</summary>
sealed class PileIfcBodies : IIfcSweptBodies
{
    public IfcSweptBody? BodyOf(IModelView model, Entity element) => Piles.IfcBody(model, element);
}

/// <summary>
/// Piles go with the footing they carry (decision 1026, the user's answer of 03.12.2026): after any command that moved, turned or
/// mirrored a footing (a pad or pile cap by its point and rotation, a strip by its axis), each pile under it the command did not
/// move itself is carried the same way, in the same undo step; its GlobalId stays. A pile keeps its place in the pad's frame, and
/// along a strip its share of the axis and its distance across it.
/// </summary>
sealed class PilesFollowFootings : ICommandFollowUp
{
    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        var changes = edit.EntityChanges;
        if (changes.Count == 0) return result;
        var moved = changes.Where(c => c.Before is { Class: IfcClass.Footing } && c.After is { Class: IfcClass.Footing }).ToList();
        if (moved.Count == 0) return result;
        var touched = changes.Select(c => c.Id).ToHashSet();
        foreach (var c in moved)
        {
            var (was, now) = (c.Before!, c.After!);
            Func<Vec2, Vec2>? carry = null;
            var turn = 0.0;
            if (now.Attrs["at"] != null && was.Attrs["at"] != null)
            {
                var (a0, a1) = (Place.Point(was), Place.Point(now));
                turn = now.Num("rotation") - was.Num("rotation");
                if ((a1 - a0).Length < 1e-9 && Math.Abs(turn) < 1e-9) continue;
                var (cs, sn) = (Math.Cos(turn * Math.PI / 180), Math.Sin(turn * Math.PI / 180));
                carry = p => { var d = p - a0; return a1 + new Vec2(d.X * cs - d.Y * sn, d.X * sn + d.Y * cs); };
            }
            else if (now.Attrs["start"] != null && was.Attrs["start"] != null)
            {
                var (s0, e0, s1, e1) = (Joins.Start(was), Joins.End(was), Joins.Start(now), Joins.End(now));
                if ((s1 - s0).Length < 1e-9 && (e1 - e0).Length < 1e-9) continue;
                var (l0, l1) = ((e0 - s0).Length, (e1 - s1).Length);
                if (l0 < 1e-9 || l1 < 1e-9) continue;
                var (d0, d1) = ((e0 - s0) * (1 / l0), (e1 - s1) * (1 / l1));
                turn = (Math.Atan2(d1.Y, d1.X) - Math.Atan2(d0.Y, d0.X)) * 180 / Math.PI;
                carry = p => { var q = p - s0; return s1 + d1 * (Vec2.Dot(q, d0) / l0 * l1) + d1.Perp * Vec2.Dot(q, d0.Perp); };
            }
            if (carry == null) continue;
            foreach (var pile in Piles.Under(ctx.Model, c.Id).Where(p => !touched.Contains(p.Id)).ToList())
            {
                var attrs = pile.CloneAttrs();
                attrs["at"] = Place.Json2(carry(Place.Point(pile)));
                if (Math.Abs(turn) > 1e-9) attrs["rotation"] = Math.Round(((pile.Num("rotation") + turn) % 360 + 360) % 360, 9);
                ctx.Replace(pile.With(attrs: attrs));
            }
        }
        return result;
    }
}

/// <summary>
/// What the geotechnical study says of a pile's give (decision 1034, the user's answer of 03.12.2026), kN and m: <c>soil</c>, the soil's
/// axial stiffness k (kN/m: the shaft's friction and the base together, the study's), taken in series with the pile's body
/// (1/k = 1/(E·A/L) + 1/k_soil); or <c>test</c>, a static load test's load Q (kN) and the settlement s (m) of the pile's head under it
/// (SR EN 1997-1 7.5 and 7.6.4, NP 123 ch. 7: load tests and settlement), whose secant Q/s is the head's stiffness, the body's
/// shortening already in it. Either is the user's (their study's), never Lapin's.
/// </summary>
public sealed record PileSoil(string Kind, double? K, double? Load, double? Settlement)
{
    public static PileSoil? From(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        if ((string?)o["kind"] == "test")
            return Json.Number(o["load"]) is { } q && q > 0 && Json.Number(o["settlement"]) is { } s && s > 0 ? new PileSoil("test", null, q, s) : null;
        return Json.Number(o["k"]) is { } k && k > 0 && double.IsFinite(k) ? new PileSoil("soil", k, null, null) : null;
    }

    /// <summary>A command's value checked: {kind: soil, k} or {kind: test, load, settlement}; null clears it.</summary>
    public static JsonObject? Parse(JsonNode? n)
    {
        if (n is null) return null;
        if (From(n) is not { } p) throw new CommandException("The soil's stiffness is {kind: \"soil\", k (kN/m) > 0} or a load test's {kind: \"test\", load (kN) > 0, settlement (m) > 0}.");
        return p.ToJson();
    }

    public JsonObject ToJson() => Kind == "test" ? new() { ["kind"] = "test", ["load"] = Load, ["settlement"] = Settlement } : new() { ["kind"] = "soil", ["k"] = K };

    /// <summary>The head's stiffness with a body of <paramref name="body"/> (kN/m): a test's Q/s as it is, the soil's in series with the body.</summary>
    public double Head(double body) => Kind == "test" ? Load!.Value / Settlement!.Value : 1 / (1 / body + 1 / K!.Value);
}

/// <summary>
/// Piles with their footing through element.transform (decision 1034): a footing moved, turned or mirrored carries the piles under it
/// exactly as it goes (a mirror mirrors them: their places across the line, their rotation reflected); a footing copied takes copies of
/// its piles, under the copy. Piles selected themselves go as the command takes them. What other commands move (a grip, Properties)
/// is <see cref="PilesFollowFootings"/>'s.
/// </summary>
sealed class PilesWithFootings : ITransformFollowers
{
    public object? Before(ICommandContext ctx, IReadOnlySet<string> moving, IReadOnlySet<string> selected)
    {
        var m = ctx.Model;
        var carried = new List<(string Footing, string Pile)>();
        foreach (var p in m.OfClass(IfcClass.Pile))
            if (p.Str(Piles.CapKey) is { } cap && moving.Contains(cap) && !moving.Contains(p.Id) && !selected.Contains(p.Id)) carried.Add((cap, p.Id));
        return carried.Count > 0 ? carried : null;
    }

    public void After(ICommandContext ctx, object? state, Placement2D t, Placement2D plan, IReadOnlySet<string> moving, IReadOnlySet<string> selected, IReadOnlyDictionary<string, string> copies)
    {
        if (state is not List<(string Footing, string Pile)> carried) return;
        var m = ctx.Model;
        JsonObject Carried(Entity pile)
        {
            var attrs = pile.CloneAttrs();
            attrs["at"] = Place.Json2(plan.Point(Place.Point(pile)));
            var turned = plan.Angle(pile.Num("rotation") * Math.PI / 180) * 180 / Math.PI;
            attrs["rotation"] = Math.Round((turned % 360 + 360) % 360, 9);
            return attrs;
        }
        foreach (var (footing, id) in carried)
        {
            if (m.Get(id) is not { } pile) continue;
            if (copies.Count > 0)
            {
                // A copy: the footing's copy takes copies of its piles, where the copy stands; the piles themselves stay.
                if (!copies.TryGetValue(footing, out var copyId)) continue;
                var attrs = Carried(pile);
                attrs[Piles.CapKey] = copyId;
                var twin = new Entity(ctx.NewId(), IfcClass.Pile, pile.Name, attrs, pile.PredefinedType);
                ctx.Add(twin);
                if (Spatial.StoreyOf(m, pile.Id) is { } storey) Spatial.Contain(ctx, storey.Id, twin.Id);
                if (m.RelatingOf(pile.Id, IfcClass.RelDefinesByType) is { } type) ctx.Relate(IfcClass.RelDefinesByType, type.Id, twin.Id);
                continue;
            }
            ctx.Replace(pile.With(attrs: Carried(pile)));
        }
    }
}
