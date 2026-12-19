using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Structure;

/// <summary>
/// The structure's members in the analytical model (docs/jg-structures.md): each column from its foot up its height on its
/// point, its section's depth along its rotation; each beam on its whole axis (column centre to column centre), its centroid
/// half its depth under its top, a curved one as chords; pad footings as supports under their footprint, strip footings
/// along their axis, fixed (a footing cast with what stands on it); piles (decision 1027) as axial springs under the footing they
/// carry, or a support of their own under none.
/// </summary>
public sealed class StructureAnalytical : IAnalyticalElements
{
    public void Contribute(IModelView m, AnalyticalContribution into)
    {
        foreach (var c in m.OfClass(IfcClass.Column))
        {
            // The column as built (its attached ends, docs/plan-attach-to.md A2): the analysis sees the length it stands at.
            var built = Columns.Built(m, c, into.Services);
            var (section, material, height) = (built.Section, built.Material, built.Height);
            if (!(height > 0)) { into.LeftOut.Add(new(c.Id, c.Name, c.Class, "no height")); continue; }
            // A tapered steel column (decision 968): one bar of its section halfway up, on its axis.
            var taper = section.IsProfile ? Taper.On(c, section) : null;
            if (taper != null) section = taper.Mid(section);
            var at = Place.Point(c);
            var z = built.Base;
            var r = c.Num("rotation") * Math.PI / 180;
            // The section's depth (its outline's y) turned by the column's rotation.
            var depth = new Vec3(-Math.Sin(r), Math.Cos(r), 0);
            // A leaning column (S3): its base and top on its tilted axis (its depth vector projected square to it by the solver).
            var tilt = ColumnLean.Of(m, c);
            List<Vec3> ends = tilt != null ? [tilt.AxisAt(z), tilt.AxisAt(z + height)] : [at.At(z), at.At(z + height)];
            into.Frames.Add(new AnalyticalFrame(c.Id, c.Name, c.Class, "column", AnalyticalKinds.Columns, ends, depth,
                SectionOf(m, c, section, "Column", taper), material, Spatial.StoreyOf(m, c.Id)?.Id, section.Depth, section.Width,
                Note: taper != null ? TaperNote(section) : null));
        }
        foreach (var b in m.OfClass(IfcClass.Beam))
        {
            var (section, material) = Beams.Spec(m, b);
            var curve = PathCurve.Of(b);
            if (curve.Length < 1e-3) { into.LeftOut.Add(new(b.Id, b.Name, b.Class, "no length")); continue; }
            var taper = section.IsProfile && !curve.IsArc ? Taper.On(b, section) : null;
            var full = section;
            if (taper != null) section = taper.Mid(section);
            var z = Beams.Top(m, b) - full.Depth / 2;
            var pts = (curve.IsArc ? curve.Stations(0, curve.Length).Select(curve.PointAt) : [curve.Start, curve.End]).Select(p => p.At(z)).ToList();
            // A sloped beam (decision 3781): its two ends each at its centre line there, half its vertical depth under its top.
            if (Beams.SlopeOf(m, b) is { } slope) pts = [curve.Start.At(slope.TopAt(curve.Start) - slope.VerticalDepth / 2), curve.End.At(slope.TopAt(curve.End) - slope.VerticalDepth / 2)];
            into.Frames.Add(new AnalyticalFrame(b.Id, b.Name, b.Class, "beam", AnalyticalKinds.Beams, pts, Vec3.UnitZ, SectionOf(m, b, section, "Beam", taper), material,
                Spatial.StoreyOf(m, b.Id)?.Id, section.Depth, section.Width, Mirrored: b.Bool("flipped"),
                Note: curve.IsArc ? $"curved: {pts.Count - 1} chords, at most 1 mm off the arc" : taper != null ? TaperNote(section) : null));
        }
        // The piles (decision 1027): each its axial stiffness, gathered under the footing it carries; one under none holds the model itself.
        var piles = new Dictionary<string, List<PileSpring>>();
        // The caps a pile stands under whose axial spring cannot be worked out: left out as a pile, yet the cap is on piles all the same, never the ground's.
        var unsprung = new HashSet<string>();
        foreach (var p in m.OfClass(IfcClass.Pile))
        {
            if (PileSpringOf(m, p) is not { } spring)
            {
                into.LeftOut.Add(new(p.Id, p.Name, p.Class, "no material stiffness (E) for its axial spring"));
                if (Piles.Level(p, m).Cap is { } bare) unsprung.Add(bare.Id);
                continue;
            }
            var level = Piles.Level(p, m);
            if (level.Cap is { } cap) { (piles.TryGetValue(cap.Id, out var l) ? l : piles[cap.Id] = []).Add(spring); continue; }
            var connection = Piles.ConnectionOf(Place.TypeOf(m, p.Id));
            var (section, _, _, _) = Piles.Spec(m, p);
            var spec = connection == "fixed" ? SupportSpec.Fixed($"pile „{p.Name}”: its head fixed, on its axial spring") : SupportSpec.Pinned($"pile „{p.Name}”: its head pinned, on its axial spring");
            var region = Place.Placed(section.Outline(), Place.Point(p), p.Num("rotation"));
            into.Supports.Add(new AnalyticalSupport(p.Id, p.Name, spec, Region: region, Bottom: level.Top - 0.05, Top: level.Top) { Piles = [spring] });
        }
        foreach (var f in m.OfClass(IfcClass.Footing))
        {
            var pad = f.PredefinedType == "PAD_FOOTING" || Place.TypeOf(m, f.Id) is { } t && PadFootings.IsPad(t);
            var solid = pad ? PadFootings.Envelope(f, m) : StripFootings.Envelope(f, m);
            if (solid == null || Measure.Bounds(solid) is not { } box) { into.LeftOut.Add(new(f.Id, f.Name, f.Class, "no body")); continue; }
            var spec = SupportSpec.Fixed($"footing „{f.Name}” ({(pad ? "pad" : "strip")}): fixed, cast with what stands on it");
            var mine = piles.GetValueOrDefault(f.Id);
            if (pad)
                into.Supports.Add(new AnalyticalSupport(f.Id, f.Name, spec, Region: [box.Min.Xy, new Vec2(box.Max.X, box.Min.Y), box.Max.Xy, new Vec2(box.Min.X, box.Max.Y)],
                    Bottom: box.Min.Z, Top: box.Max.Z) { Piles = mine, PilesWithoutSpring = unsprung.Contains(f.Id), Footing = PadBase(f, m, out var padWhy), FootingLeftOut = padWhy });
            else if (StripFootings.Frame(f, m) is { } frame)
                into.Supports.Add(new AnalyticalSupport(f.Id, f.Name, spec, LineA: frame.Start, LineB: frame.End, Width: frame.YMax - frame.YMin, Bottom: box.Min.Z, Top: box.Max.Z)
                    { Piles = mine, PilesWithoutSpring = unsprung.Contains(f.Id), Footing = StripBase(f, m, frame.End - frame.Start, out var stripWhy), FootingLeftOut = stripWhy });
        }
    }

    /// <summary>
    /// A pad's base for the footing checks (EN 1992-1-1 9.8.2): its lowest step, which spreads the load (the upper steps' depth is
    /// not counted, on the safe side), and the column it stands under, measured along the pad's own axes (none: 0, the load taken at the
    /// pad's centre). A pad without a step reads as none, with <paramref name="why"/> saying so.
    /// </summary>
    static AnalyticalFooting? PadBase(Entity pad, IModelView m, out string? why)
    {
        why = null;
        if (Place.TypeOf(m, pad.Id) is not { } type || PadFootings.Steps(type).FirstOrDefault() is not { } step || !(step.Length > 0 && step.Width > 0 && step.Height > 0))
        {
            why = "no base of a step";
            return null;
        }
        var angle = pad.Num("rotation") * Math.PI / 180;
        var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
        var (a, b) = (0.0, 0.0);
        if (PadFootings.ColumnAt(m, Place.Point(pad)) is { } column)
        {
            var outline = PadFootings.ColumnFootprint(m, column);
            var along = outline.Select(p => p.X * cos + p.Y * sin).ToList();
            var across = outline.Select(p => -p.X * sin + p.Y * cos).ToList();
            (a, b) = (along.Max() - along.Min(), across.Max() - across.Min());
        }
        var volume = PadFootings.Steps(type).Sum(x => x.Length * x.Width * x.Height);
        return new AnalyticalFooting("pad", step.Length, step.Width, step.Height, a, b, angle, type.Str("concrete"), volume);
    }

    /// <summary>A strip's base for the footing checks: one metre of its run, its footing's width and height and the thickness of the stem's core on it (the stem's weight counts, its layers other than the core do not); none for a profile footing or a curved one, with <paramref name="why"/> saying so.</summary>
    static AnalyticalFooting? StripBase(Entity strip, IModelView m, Vec2 axis, out string? why)
    {
        why = null;
        if (StripFootings.Base(strip, m) is not { } b || !(b.Width > 0 && b.Height > 0))
        {
            why = "a profile footing: its base is not a rectangle";
            return null;
        }
        // The support keeps the chord's endpoints, so the loads per metre and the moment across it would be read along the chord, not the arc.
        if (PathCurve.Of(strip).IsArc)
        {
            why = "a curved strip footing";
            return null;
        }
        return new AnalyticalFooting("strip", 1.0, b.Width, b.Height, 1.0, b.Core, Math.Atan2(axis.Y, axis.X), Place.TypeOf(m, strip.Id)?.Str("concrete"), b.Width * b.Height + b.Core * b.Stem);
    }

    /// <summary>
    /// A pile's axial spring (decision 1027; the soil, decision 1034: the study's soil stiffness in series, or a load test's Q/s): k = E·A/L, its body shortening elastically under its load as a bar fixed at its toe
    /// (an end-bearing pile; the stiffest it can be, the soil taken as rigid), E its material's (EN 1992-1-1 Table 3.1 by its class,
    /// or the project's own), A its section's (with a bell, the shaft's), L its length; kN/m. The soil's give (EN 1997-1 7.6.4,
    /// NP 123's settlement) is the geotechnical engineer's: springs given on the footing (analysisSupport) take its place.
    /// </summary>
    public static PileSpring? PileSpringOf(IModelView m, Entity pile)
    {
        var (section, materialId, length, _) = Piles.Spec(m, pile);
        if (materialId == null || m.Get(materialId) is not { } material || StructuralMaterials.Of(m, material).ForBars().E is not { } e || !(length > 0)) return null;
        var body = e.Value * section.Area / length / 1000;
        var bodyText = $"E·A/L = {e.Value / 1e9:0.#} GPa × {section.Area:0.####} m² / {length:0.##} m = {body:0} kN/m";
        // The study's (decision 1034): a load test's head stiffness as it is, the soil's in series with the body; else the body alone.
        return Piles.SoilOf(m, pile) switch
        {
            { Kind: "test" } t => new PileSpring(pile.Id, Place.Point(pile), t.Head(body), $"pile „{pile.Name}”: load test Q/s = {t.Load:0.#} kN / {t.Settlement * 1000:0.#} mm = {t.Head(body):0} kN/m", "test"),
            { } s2 => new PileSpring(pile.Id, Place.Point(pile), s2.Head(body), $"pile „{pile.Name}”: soil {s2.K:0} kN/m in series with {bodyText} = {s2.Head(body):0} kN/m", "soil"),
            _ => new PileSpring(pile.Id, Place.Point(pile), body, $"pile „{pile.Name}”: {bodyText}"),
        };
    }

    /// <summary>A member's section, keyed by its type (one section a type), its catalogue name kept when its dimensions are the catalogue's.</summary>
    internal static FrameSection SectionOf(IModelView m, Entity e, Section s, string what, Taper? taper = null)
    {
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        // A tapered one's section is its own: its depth halfway along.
        if (taper != null) return new FrameSection($"{type?.Id ?? e.Id}@{Math.Round(s.Depth * 1000)}", s.Label, Shape(s), $"{what} „{e.Name}”, tapered, section {s.Label} halfway along");
        return new FrameSection(type?.Id ?? $"{s.Kind}-{e.Id}", type?.Name ?? s.Label, Shape(s), type != null ? $"{what} type „{type.Name}”, section {s.Label}" : $"{what} „{e.Name}”, section {s.Label}");
    }

    /// <summary>What the analytical model says of a tapered bar (decision 968).</summary>
    static string TaperNote(Section mid) => $"tapered: one bar of its section halfway along ({mid.Depth * 1000:0} mm deep)";

    /// <summary>The section as the analytical model reads it; a catalogue designation only when the dimensions are exactly the catalogue's.</summary>
    public static SectionShape Shape(Section s)
    {
        var designation = s.Name != null && Section.Named(s.Name) is { } c
            && Math.Abs(c.Width - s.Width) < 1e-9 && Math.Abs(c.Depth - s.Depth) < 1e-9 && Math.Abs(c.Web - s.Web) < 1e-9 && Math.Abs(c.Flange - s.Flange) < 1e-9 && c.Kind == s.Kind
            ? c.Name : null;
        // A profile library's (docs/plan-profile-libraries.md): its name, standard and radii as the library says them.
        if (designation == null && s.Name != null && (s.ProfileId != null || s.Standard != null)) designation = s.Name;
        return new SectionShape(s.Kind, s.Width, s.Depth, s.Web, s.Flange, s.Lip, designation)
        {
            Root = s.Root > 0 ? s.Root : null, Toe = s.Toe > 0 ? s.Toe : null, Slope = s.Slope, Sides = s.Sides, Rings = s.Rings, Standard = s.Standard, Family = s.Family,
        };
    }
}
