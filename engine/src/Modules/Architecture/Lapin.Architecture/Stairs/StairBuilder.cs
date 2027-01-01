using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Stairs;

/// <summary>Where a stair stands: the foot of its first riser, the way the first flight climbs, which way it turns, and the finished floor it starts from.</summary>
public sealed record StairPlacement(Vec2 At, Vec2 Dir, bool TurnLeft, double Z0)
{
    public Vec2 World(Vec2 local) => At + Dir * local.X + Dir.Perp * local.Y;
    public Vec3 World(Vec2 local, double z) { var p = World(local); return new Vec3(p.X, p.Y, Z0 + z); }
}

/// <summary>
/// The stair's parts, plan symbol, quantities and the opening it asks of the
/// floor above, from the type's spec and the instance's attributes: <c>at</c>,
/// <c>rotation</c> (degrees), <c>turn</c>, <c>width</c>, <c>baseOffset</c>,
/// <c>topOffset</c>, <c>topStoreyId</c>, <c>height</c> (when no storey is
/// above), and what it fixes: <c>risers</c>, <c>riserHeight</c>, <c>tread</c>,
/// <c>landing</c>. Monolithic concrete: each flight a waist slab with its
/// steps, the landings slabs, winders stepped prisms; the finish on the
/// treads; the railing as posts and a bar.
/// </summary>
public static class StairBuilder
{
    public static StairSpec SpecOf(IModelView m, Entity stair)
    {
        var spec = (m.RelatingOf(stair.Id, IfcClass.RelDefinesByType) is { } type ? StairSpec.From(type.Attrs["spec"]) : null) ?? StairSpec.Default();
        // A stair's own rules over its type's (in-app report #281).
        return OwnRules(spec.Rules, stair.Attrs["rules"]) is { } own ? spec with { Rules = own } : spec;
    }

    /// <summary>
    /// A stair's own rules (in-app report #281, its <c>rules</c>): the fields it gives over its type's <paramref name="type"/>, the
    /// others, the inner tread's among them, the type's. Null when it has none, or when they no longer read over the type's (the
    /// type's rules changed since, a least value now above its most): the stair then keeps the type's, and can still be changed.
    /// </summary>
    public static StairRules? OwnRules(StairRules type, JsonNode? own)
    {
        if (own is not JsonObject o || o.Count == 0) return null;
        try { return ReadOwnRules(type, o); }
        catch (CommandException) { return null; }
    }

    /// <summary>
    /// What the inspector shows of a stair's own rules: its type's rules (the placeholders), and whether the stair has an override
    /// that was set aside because it no longer reads over them (see <see cref="OwnRules"/>).
    /// </summary>
    public static (StairRules Type, bool SetAside) RulesOf(IModelView m, Entity stair)
    {
        var type = (m.RelatingOf(stair.Id, IfcClass.RelDefinesByType) is { } t ? StairSpec.From(t.Attrs["spec"]) : null) ?? StairSpec.Default();
        var given = stair.Attrs["rules"] is JsonObject { Count: > 0 };
        return (type.Rules, given && OwnRules(type.Rules, stair.Attrs["rules"]) is null);
    }

    /// <summary>A stair's own rules read over its type's, checked (<see cref="StairRuleSection.Read"/>); the inner tread's stay the type's.</summary>
    public static StairRules ReadOwnRules(StairRules type, JsonObject own) =>
        StairRuleSection.Read(type.Set, own, type) with { InnerTreadMin = type.InnerTreadMin, InnerTreadAt = type.InnerTreadAt };

    public static StairInputs InputsOf(Entity e)
    {
        static int? Whole(double? v) => v is { } x ? (int)Math.Round(x) : null;
        // A winding turn's corners (report #109): the winders at each and the straight treads between a U's.
        return new(e.NumOrNull("width"), Whole(e.NumOrNull("risers")), e.NumOrNull("riserHeight"), e.NumOrNull("tread"), e.NumOrNull("landing"), e.NumOrNull("sweep"),
            Whole(e.NumOrNull("winders")), Whole(e.NumOrNull("windersEnd")), Whole(e.NumOrNull("treadsBetween")), e.NumOrNull("landingWidth"), Whole(e.NumOrNull("landingRiser")),
            Whole(e.NumOrNull("windersMid")));
    }

    /// <summary>The railing's sides for an instance: its own (<c>railingSides</c>), else the type's.</summary>
    public static StairRailing RailingOf(Entity stair, StairSpec spec) =>
        stair.Str("railingSides") is { } sides && StairSpec.Sides.Contains(sides) ? spec.Railing with { Sides = sides } : spec.Railing;

    /// <summary>What a stair's railing on one side is: a balustrade (posts, balusters, glass… as its design says) or a handrail fixed to a wall.</summary>
    public static readonly string[] RailingKinds = ["balustrade", "handrail"];

    /// <summary>
    /// A stair's railing on one side (forum topic 102: "sometimes we need both sides of the railings, and sometimes not; would be
    /// good to select them one by one"), selected on its own as <c>stairId#railing:left</c> or <c>…#railing:right</c>: the type's
    /// railing with what the stair says of that side in <c>railings.left</c> / <c>railings.right</c> (its kind, height, design,
    /// handrail); null when the stair has no railing on that side.
    /// </summary>
    public static (StairRailing Rail, string Kind)? RailingOn(Entity stair, StairSpec spec, string side)
    {
        var rail = RailingOf(stair, spec);
        if (rail.Sides != side && rail.Sides != "both") return null;
        var own = (stair.Attrs["railings"] as JsonObject)?[side] as JsonObject;
        var kind = (string?)own?["kind"] == "handrail" ? "handrail" : "balustrade";
        if (Json.Number(own?["height"]) is { } height) rail = rail with { Height = Math.Clamp(height, 0.3, 2.5) };
        if ((string?)own?["style"] is { } style && StairSpec.RailingStyles.Contains(style)) rail = rail with { Style = style };
        if ((string?)own?["profile"] is "round" or "square") rail = rail with { Profile = (string)own!["profile"]! };
        return (rail, kind);
    }

    /// <summary>A stair's railing's selection id (<c>stairId#railing:side</c>) read back: the stair and the side; null when it is not one.</summary>
    public static (string Stair, string Side)? ParseRailingId(string id) =>
        id.IndexOf('#') is var i and > 0 && id[(i + 1)..] is "railing:left" or "railing:right" ? (id[..i], id[(i + 9)..]) : null;

    public static string RailingId(string stairId, string side) => $"{stairId}#railing:{side}";

    /// <summary>
    /// The rise of its own the stair climbs, whatever the storeys: the
    /// instance's <c>rise</c>, else its type's (entrance steps); null when it
    /// climbs to a storey.
    /// </summary>
    public static double? OwnRise(IModelView m, Entity stair) =>
        stair.NumOrNull("rise") is { } r && r > 0 ? Math.Max(r, 0.05) : SpecOf(m, stair).Rise;

    /// <summary>Where a stair's base sits by default: a rise of its own from below ends at the storey's level (−rise), one from the level starts at it (0).</summary>
    public static double DefaultBase(double? rise, string riseFrom) => rise is { } r && riseFrom != "level" ? -r : 0.0;

    /// <summary>The storey the stair climbs to: the one named, else the first above its own; null when none, or when it has a rise of its own.</summary>
    public static Entity? TopStorey(IModelView m, Entity stair, Entity storey) =>
        OwnRise(m, stair) != null ? null
        : stair.Str("topStoreyId") is { } id && m.Get(id) is { Class: IfcClass.BuildingStorey } named ? named
        : Spatial.Storeys(m).FirstOrDefault(s => s.Num("elevation") > storey.Num("elevation") + 1e-6);

    /// <summary>
    /// The height to climb: its own rise when it has one (from its base, the
    /// storey's level and the base offset, up); else finished floor to
    /// finished floor with the offsets; without a storey above, the stair's
    /// own height, else the storey's.
    /// </summary>
    public static double Height(IModelView m, Entity stair, Entity storey) => Math.Min(Climb(m, stair, storey), MaxClimb);

    /// <summary>
    /// The most a stair or ramp climbs (m): a storey's level typed in the wrong unit (a tester's report, #73: 3000 m
    /// for 3000 mm) asked thousands of risers of the stair under it and froze the program. Past it, the stair stops
    /// there and says so (<see cref="TooHigh"/>).
    /// </summary>
    public const double MaxClimb = 50;

    /// <summary>The height asked of the stair, before <see cref="MaxClimb"/>.</summary>
    public static double Climb(IModelView m, Entity stair, Entity storey)
    {
        if (OwnRise(m, stair) is { } rise) return rise;
        var top = TopStorey(m, stair, storey)?.Num("elevation") ?? storey.Num("elevation") + (stair.NumOrNull("height") ?? WallTop.StoreyHeight(storey));
        return top + stair.Num("topOffset") - (storey.Num("elevation") + stair.Num("baseOffset"));
    }

    /// <summary>The diagnostic of a stair or ramp asked to climb more than <see cref="MaxClimb"/>; null when it is not.</summary>
    public static string? TooHigh(IModelView m, Entity stair) =>
        Spatial.StoreyOf(m, stair.Id) is { } storey && Climb(m, stair, storey) is var c && c > MaxClimb
            ? $"It would climb {c:0.##} m to the level above; drawn to {MaxClimb:0} m. Check the storeys' levels."
            : null;

    public static StairPlacement PlacementOf(Entity stair, Entity storey)
    {
        var at = Args.Point(stair.Attrs["at"], "the stair's foot");
        var a = stair.Num("rotation") * Math.PI / 180;
        return new StairPlacement(at, new Vec2(Math.Cos(a), Math.Sin(a)), stair.Str("turn") != "right", storey.Num("elevation") + stair.Num("baseOffset"));
    }

    public static (Resolved Resolved, StairPlacement Place, StairSpec Spec)? Resolve(IModelView m, Entity stair)
    {
        if (Spatial.StoreyOf(m, stair.Id) is not { } storey) return null;
        var spec = SpecOf(m, stair);
        var place = PlacementOf(stair, storey);
        if (StairSketchData.From(stair.Attrs[StairSketchData.Key]) is { } sketch)
        {
            // A stair by sketch (its sides and risers): a sketch that makes none (checked when it was written) builds nothing.
            try { return (StairSketch.Resolve(spec, Height(m, stair, storey), InputsOf(stair), sketch), place, spec); }
            catch (CommandException) { return null; }
        }
        return (StairSolver.Resolve(spec, Height(m, stair, storey), InputsOf(stair), place.TurnLeft), place, spec);
    }

    /// <summary>What is wrong with a stair's sketch (null when it has none, or it makes a stair).</summary>
    public static string? SketchProblem(IModelView m, Entity stair)
    {
        if (StairSketchData.From(stair.Attrs[StairSketchData.Key]) is not { } sketch || Spatial.StoreyOf(m, stair.Id) is not { } storey) return null;
        try { StairSketch.Resolve(SpecOf(m, stair), Height(m, stair, storey), InputsOf(stair), sketch); return null; }
        catch (CommandException e) { return e.Message; }
    }

    // ─── Geometry ───────────────────────────────────────────────────────────

    public static ElementGeometry? Geometry(Entity stair, IModelView m, IServices? services = null)
    {
        if (SketchProblem(m, stair) is { } wrong) return new ElementGeometry([], Diagnostics: [$"The stair's sketch makes no stair: {wrong}"]);
        if (Resolve(m, stair) is not var (r, place, spec)) return new ElementGeometry([], Diagnostics: ["The stair stands on no storey."]);
        // The concrete stands under the finish and its bed (report #213): f is how far under the finished treads its top is.
        var fin = FinishOf(r, spec);
        var f = fin.Depth;
        var (t, bed, nose, e) = (fin.Tread, fin.Bed, fin.Nosing, fin.SetBack);
        var waist = spec.Construction.Waist;
        var concrete = Materials.Find(m, spec.Construction.Concrete)?.Id;
        var finishMat = Materials.Find(m, spec.Finish.TreadMaterial)?.Id;
        var concreteColor = concrete != null ? Materials.ColorOf(m, concrete) : "#a8a8a8";
        var finishColor = finishMat != null ? Materials.ColorOf(m, finishMat) : "#d9d2c5";
        var parts = new List<GeometryPart>();
        var problems = new List<string>();
        var finish = new List<Solid>();
        var beds = new List<Solid>();
        var riserFinish = new List<Solid>();
        var w = r.Width;
        var solidKind = spec.Construction.Kind == "solid";
        // Open treads (floating from a wall, or on stringers): each step a plate of the waist's thickness, no slab under them.
        var plates = spec.Construction.Kind is "treads" or "stringers";

        // A straight flight clad as Archicad's (decision 981): its slab, its tread boards and its riser boards, as a part each.
        var cladded = false;
        if (spec.Finish.Clad is { } clad && r.Flights.Count == 1 && r.Landings.Count == 0 && r.Winders.Count == 0 && r.Arc == null && spec.Construction.Kind == "rc"
            && r.Flights[0].Risers >= 2)
        {
            var (slab, treadBoards, riserBoards) = Clad(r, r.Flights[0], place, spec, clad);
            if (slab != null) parts.Add(new GeometryPart("Flight 1", concreteColor, slab, concrete, "flight:0"));
            else problems.Add("Flight 1 could not be built.");
            if (treadBoards.Count > 0) parts.Add(new GeometryPart("Tread finish", finishColor, Openings.Combine(treadBoards, "finish"), finishMat, "finish"));
            if (riserBoards.Count > 0) parts.Add(new GeometryPart("Riser finish", finishColor, Openings.Combine(riserBoards, "risers"), finishMat, "risers"));
            cladded = true;
        }
        for (var i = 0; !cladded && i < r.Flights.Count; i++)
        {
            var fl = r.Flights[i];
            var fw = r.WidthOf(fl);
            // A flight of one riser has no tread: its step is the edge of what it climbs to (a porch, a landing).
            if (fl.Risers < 2) { if (r.Flights.Count == 1) problems.Add("One riser: the step is the edge of the floor it climbs to. Give it two risers or more for treads in front."); continue; }
            if (plates)
            {
                var treadSolids = new List<Solid>();
                // With the top tread (report #220), one more plate past the last riser, level with the floor above.
                for (var j = 1; j < fl.Risers + (r.EndsWithTread(fl) ? 1 : 0); j++)
                {
                    var l = fl.Left * (fw / 2);
                    Vec2[] tp = [place.World(fl.Start + fl.Dir * ((j - 1) * r.Tread - spec.Finish.Nosing) - l), place.World(fl.Start + fl.Dir * (j * r.Tread) - l), place.World(fl.Start + fl.Dir * (j * r.Tread) + l), place.World(fl.Start + fl.Dir * ((j - 1) * r.Tread - spec.Finish.Nosing) + l)];
                    if (Prism.ExtrudeFootprint(tp, place.Z0 + fl.Z0 + j * r.RiserHeight - f - waist, waist, "tread") is { } plate) treadSolids.Add(plate);
                }
                if (spec.Construction.Kind == "stringers")
                    foreach (var sgn in new[] { -1.0, 1.0 })
                        if (Stringer(r, fl, place, sgn, f) is { } st) treadSolids.Add(st);
                if (treadSolids.Count > 0) parts.Add(new GeometryPart($"Flight {i + 1}", concreteColor, Openings.Combine(treadSolids, "flight"), concrete, $"flight:{i}"));
            }
            else if (FlightSolid(r, fl, place, f, waist, solidKind, LandingAbove(r, fl, spec), LandingBelow(r, fl, spec), r.EndsWithTread(fl), e) is { } solid) parts.Add(new GeometryPart($"Flight {i + 1}", concreteColor, solid, concrete, $"flight:{i}"));
            else problems.Add($"Flight {i + 1} could not be built.");
            var (k, h, b) = (fl.Risers, r.RiserHeight, r.Tread);
            var half = fl.Left * (fw / 2);
            Solid? Board(double u0, double u1, double z0, double z1, string tag)
            {
                if (!(u1 - u0 > 1e-9 && z1 - z0 > 1e-9)) return null;
                Vec2[] fp = [place.World(fl.Start + fl.Dir * u0 - half), place.World(fl.Start + fl.Dir * u1 - half), place.World(fl.Start + fl.Dir * u1 + half), place.World(fl.Start + fl.Dir * u0 + half)];
                return Prism.ExtrudeFootprint(fp, place.Z0 + fl.Z0 + z0, z1 - z0, tag);
            }
            // Each tread's finish from its nose (the nosing over the riser line, when modelled) back under the next riser's finish to
            // that finish's back face (in-app report #280: not on to the concrete); its bed under it, on the concrete, to the concrete
            // riser; the top tread (report #220) to where the floor above starts.
            for (var j = 1; j < k + (r.EndsWithTread(fl) ? 1 : 0); j++)
            {
                var back = j < k ? j * b + e : k * b;
                if (t > 0 && Board((j - 1) * b - nose, j < k ? j * b + fin.TreadBack : back, j * h - t, j * h, "finish") is { } s) finish.Add(s);
                var bedFront = plates ? (j - 1) * b - spec.Finish.Nosing : (j - 1) * b + e;
                if (bed > 0 && Board(bedFront, back, j * h - t - bed, j * h - t, "bed") is { } bs) beds.Add(bs);
            }
            // Each riser's finish on the finished step below (the floor, a landing or the tread before), up under its tread's finish,
            // its face on the riser line; its bed behind it, against the concrete riser set back by both, down through the tread
            // finish below (which stops at the riser finish's back, report #280) to that tread's bed, or a landing's; on the floor, from it.
            if (fin.Riser > 0 && !plates)
            {
                var fromLanding = r.Landings.Any(ld => Math.Abs(ld.Z - fl.Z0) < 1e-6 && Polygon2.Contains(ld.Outline, fl.Start - fl.Dir * 0.01));
                for (var j = 1; j <= k; j++)
                {
                    if (Board((j - 1) * b, (j - 1) * b + fin.Riser, (j - 1) * h, j * h - t, "riser") is { } rs) riserFinish.Add(rs);
                    var bedFoot = j > 1 || fromLanding ? (j - 1) * h - t : (j - 1) * h;
                    if (fin.RiserBed > 0 && Board((j - 1) * b + fin.Riser, (j - 1) * b + e, bedFoot, j * h - t, "bed") is { } rb) beds.Add(rb);
                }
            }
        }
        // The first flight's foot on a footing of its own: a strip across the flight under its first tread, flush with the first riser.
        if (!cladded && spec.Construction.FootingDepth is { } fd && fd > 0 && r.Flights.Count > 0 && r.Flights[0].Risers >= 2 && !solidKind)
        {
            var fl = r.Flights[0];
            var l = fl.Left * (r.WidthOf(fl) / 2);
            var fw = Math.Clamp(spec.Construction.FootingWidth, 0.1, Math.Max(0.1, (fl.Risers - 1) * r.Tread));
            var s0 = fl.Start + fl.Dir * e;
            Vec2[] pad = [place.World(s0 - l), place.World(s0 + fl.Dir * fw - l), place.World(s0 + fl.Dir * fw + l), place.World(s0 + l)];
            if (Prism.ExtrudeFootprint(pad, place.Z0 + fl.Z0 - f - fd, fd, "footing") is { } footing) parts.Add(new GeometryPart("Footing", concreteColor, footing, concrete, "footing"));
        }
        var winders = new List<Solid>();
        foreach (var wd in r.Winders)
        {
            var outline = wd.Outline.Select(p => place.World(p)).ToArray();
            var top = place.Z0 + wd.Z - f;
            // A sketched stair of concrete with a waist slab (report 201): each tread's soffit slopes with the walk, a waist under the
            // steps' inner corners as a flight's (FlightProfile), so together they make the inclined slab, not a stair of blocks.
            if (!plates && !solidKind && r.Sketch is { } sk && SketchTread(r, sk, wd, place, top, waist) is { } sloped) { winders.Add(sloped); }
            // A spiral's or curved stair's waist slab smooth underneath (in-app report #323): each tread's soffit part of one helix.
            else if (!plates && !solidKind && spec.Construction.SmoothSoffit && r.Arc is { } ha && HelicalTread(r, ha, wd, place, top, waist, place.Z0 - f - waist) is { } helical) { winders.Add(helical); }
            else
            {
                var bottom = plates ? top - waist : top - r.RiserHeight - waist;
                if (Prism.ExtrudeFootprint(outline, bottom, top - bottom, "winder") is { } s) winders.Add(s);
            }
            if (t > 0 && Prism.ExtrudeFootprint(outline, top + bed, t, "finish") is { } fs) finish.Add(fs);
            if (bed > 0 && Prism.ExtrudeFootprint(outline, top, bed, "bed") is { } bs) beds.Add(bs);
        }
        if (winders.Count > 0) parts.Add(new GeometryPart(r.Arc != null ? "Treads" : "Winders", concreteColor, Openings.Combine(winders, "winders"), concrete, "winders"));
        // A spiral turns round a pole from the floor to the handrail's height over its top, unless it has none (in-app report #323).
        if (spec.HasPole && r.Arc is { } arc)
        {
            var c = place.World(arc.Centre);
            var radius = StairSpec.PoleRadius(arc.Inner);
            if (Prism.Cylinder(c, place.Z0, radius, r.Height + spec.Railing.Height, 16, "pole") is { } pole)
                parts.Add(new GeometryPart("Pole", "#5a5a5a", pole, null, "pole"));
        }
        for (var i = 0; i < r.Landings.Count; i++)
        {
            var ld = r.Landings[i];
            // Report #213: the slab set back where a flight arrives, for its last riser's finish and bed; the bed run back under
            // the first riser's finish of a flight leaving it; the finish over the arriving riser by the nosing.
            Vec2[] World(Vec2[] o) => o.Select(p => place.World(p)).ToArray();
            var outline = World(LandingOutline(r, ld, e, 0));
            var lt = spec.Construction.LandingThickness;
            if (Prism.ExtrudeFootprint(outline, place.Z0 + ld.Z - f - lt, lt, "landing") is { } s) parts.Add(new GeometryPart($"Landing {i + 1}", concreteColor, s, concrete, $"landing:{i}"));
            if (bed > 0 && Prism.ExtrudeFootprint(World(LandingOutline(r, ld, e, e)), place.Z0 + ld.Z - f, bed, "bed") is { } bs) beds.Add(bs);
            if (t > 0 && Prism.ExtrudeFootprint(World(LandingOutline(r, ld, -nose, fin.TreadBack)), place.Z0 + ld.Z - t, t, "finish") is { } fs) finish.Add(fs);
        }
        if (finish.Count > 0) parts.Add(new GeometryPart("Tread finish", finishColor, Openings.Combine(finish, "finish"), finishMat, "finish"));
        if (riserFinish.Count > 0)
        {
            var riserMat = Materials.Find(m, spec.Finish.RiserMaterialName)?.Id;
            parts.Add(new GeometryPart("Riser finish", riserMat != null ? Materials.ColorOf(m, riserMat) : finishColor, Openings.Combine(riserFinish, "risers"), riserMat, "risers"));
        }
        if (beds.Count > 0)
        {
            var bedMat = Materials.Find(m, spec.Finish.BedMaterialName)?.Id;
            parts.Add(new GeometryPart("Bedding", bedMat != null ? Materials.ColorOf(m, bedMat) : "#d6cfc2", Openings.Combine(beds, "bed"), bedMat, "bed"));
        }
        var treads = r.Flights.Sum(x => x.Risers - 1) + r.Winders.Count;
        foreach (var side in new[] { "left", "right" })
            if (treads > 0 && RailingOn(stair, spec, side) is var (rail, kind))
            {
                var (solids, glass) = RailingSolids(r, place, rail, side == "left", kind == "handrail");
                // Its side, kind and height go with it to IFC (an IfcRailing in the stair, BALUSTRADE or HANDRAIL).
                List<(string, string)> props = [("Side", side), ("Kind", kind), ("Height", rail.Height.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))];
                if (solids.Count > 0) parts.Add(new GeometryPart($"Railing ({side})", rail.Color ?? "#4a4a4a", Openings.Combine(solids, "railing"), null, $"railing:{side}") { Properties = props, PropertySet = "Lapin_StairRailing" });
                if (glass.Count > 0) parts.Add(new GeometryPart($"Railing glass ({side})", "#9cc8e8", Openings.Combine(glass, "glass"), null, $"railing-glass:{side}"));
            }

        var plan = Plan(r, place);
        var foot = r.Foot;
        Vec2[] snaps = [place.World(foot.At - foot.Left * (foot.Width / 2)), place.World(foot.At + foot.Left * (foot.Width / 2)), place.World(r.Top.At)];
        foreach (var c in r.Checks.Where(c => !c.Ok)) problems.Add($"{c.Label} {Fmt(c.Value)} is outside {Fmt(c.Min)} … {Fmt(c.Max)}.");
        if (TooHigh(m, stair) is { } high) problems.Add(high);
        parts = YieldToStructure(stair, m, services, parts, problems);
        return new ElementGeometry(parts, plan, snaps, problems.Count > 0 ? problems : null);
    }

    /// <summary>A stair's and a ramp's rank in the cut order (in-app report #227, decision 1125): under walls (50), over Studio solids (40).</summary>
    public const int CutPriority = 45;

    /// <summary>
    /// The stair's (or ramp's) body cut back by the elements ranked over it that it runs into (in-app report #227, decision 1125): a
    /// waist slab into the beam that carries it, a landing into the floor, a flight into a wall. The beam stays whole, the stair stops
    /// at its face: a section draws the two on one line, left out when they are of one material, and the concrete is measured once.
    /// Its concrete, finish and bedding only: the railings and a spiral's pole keep their own shape. A part cut away whole goes. The floor
    /// above cuts it as it is built, with the stair's own opening (a floor's envelope has none): only where the stair runs into its edge.
    /// </summary>
    internal static List<GeometryPart> YieldToStructure(Entity e, IModelView m, IServices? services, List<GeometryPart> parts, List<string> problems)
    {
        static bool Body(GeometryPart p) => p.Key is not { } k || !(k.StartsWith("railing", StringComparison.Ordinal) || k == "pole");
        if (services == null) return parts;
        // Each part as the boolean library takes it: a flight's closed copy (Oriented) in place of its own.
        var body = parts.Where(Body).Select(p => _closed.TryGetValue(p.Solid, out var c) ? p with { Solid = c } : p).ToList();
        if (body.Count == 0) return parts;
        // The floor above keeps the opening it has for this stair: its envelope (its body without openings) less that opening, so the
        // stair arriving through it is not cut by the floor it passes, only by its edge (and by the beam under it).
        Func<Entity, Solid, Solid?>? shape = null;
        if (OpeningOf(m, e.Id) is { } opening && m.RelatingOf(opening.Id, IfcClass.RelVoidsElement) is { Class: IfcClass.Slab } host
            && Slabs.OpeningSolid(m, host, opening) is { } hole && services.Get<ISolidBooleans>() is { } booleans)
            shape = (by, envelope) =>
            {
                if (by.Id != host.Id) return envelope;
                try { return booleans.Difference(envelope, [hole], envelope.Tag) is { Faces.Length: > 0 } kept ? kept : null; }
                catch (InvalidOperationException) { return envelope; }
            };
        var cut = CutPriorities.Apply(e, m, services, body, problems, shape);
        if (cut.Count != body.Count) return parts;
        var o = new List<GeometryPart>(parts.Count);
        var j = 0;
        foreach (var p in parts)
        {
            if (!Body(p)) { o.Add(p); continue; }
            var (given, got) = (body[j], cut[j]);
            j++;
            // Nothing reached it: the part as it was built (its fin kept). Cut away whole: gone.
            if (ReferenceEquals(got.Solid, given.Solid)) o.Add(p);
            else if (got.Solid.Faces.Length > 0) o.Add(got);
        }
        return o;
    }

    /// <summary>
    /// A straight flight clad as Archicad's (decision 981, <see cref="StairCladding"/>): along it from its first riser's line (u), up from
    /// its floor (z). The concrete risers stand every tread from u = 0 (the first set back), each step's top a tread board and its bed
    /// under the finished step; the slab's soffit a waist (square to the slope) under the steps' inner corners, its foot cut under the
    /// floor; past the last riser the slab runs on under the top tread. Each tread board runs from its nose (a riser board, its bed
    /// and the nosing in front of the concrete riser) back to the next riser board's back; each riser board from the step below to
    /// under its tread board. Returns the slab, the tread boards and the riser boards.
    /// </summary>
    static (Solid? Slab, List<Solid> Treads, List<Solid> Risers) Clad(Resolved r, Flight fl, StairPlacement place, StairSpec spec, StairCladding c)
    {
        var (k, h, b) = (fl.Risers, r.RiserHeight, r.Tread);
        var t = spec.Finish.TreadThickness;
        var fb = t + c.Bed;
        var q = c.RiserBed + c.RiserThickness + c.Nosing;
        var wv = spec.Construction.Waist * Math.Sqrt(h * h + b * b) / b;
        double Soffit(double u) => u * h / b - wv - fb;
        var uTop = c.TopTread ? (k - 1) * b - q + b : (k - 1) * b;
        var s1 = c.FirstRiserSetBack;
        var profile = new List<(double U, double Z)> { (s1, -c.Foot), (s1, h - fb) };
        for (var i = 1; i < k; i++) { profile.Add((i * b, i * h - fb)); profile.Add((i * b, (i + 1) * h - fb)); }
        profile.Add((uTop, k * h - fb));
        profile.Add((uTop, Soffit(uTop)));
        var uFoot = (-c.Foot + wv + fb) * b / h;
        profile.Add((Math.Max(uFoot, s1 + 1e-3), -c.Foot));
        var w = r.WidthOf(fl);
        var right = fl.Start - fl.Left * (w / 2);
        var ring = profile.Select(p => place.World(right + fl.Dir * p.U, fl.Z0 + p.Z)).ToList();
        var across = place.World(fl.Left * w, 0) - place.World(new Vec2(0, 0), 0);
        var slab = Oriented(ring, across, "flight");
        var l = fl.Left * (w / 2);
        Solid? Board(double u0, double u1, double z0, double z1, string tag)
        {
            if (!(u1 - u0 > 1e-6 && z1 - z0 > 1e-6)) return null;
            Vec2[] fp = [place.World(fl.Start + fl.Dir * u0 - l), place.World(fl.Start + fl.Dir * u1 - l), place.World(fl.Start + fl.Dir * u1 + l), place.World(fl.Start + fl.Dir * u0 + l)];
            return Prism.ExtrudeFootprint(fp, place.Z0 + fl.Z0 + z0, z1 - z0, tag);
        }
        var treads = new List<Solid>();
        var risers = new List<Solid>();
        for (var j = 1; j <= k; j++)
        {
            var face = (j - 1) * b;
            if (j < k || c.TopTread)
            {
                var back = j < k ? j * b - c.RiserBed : face - q + b;
                if (t > 0 && Board(face - q, back, j * h - t, j * h, "finish") is { } tb) treads.Add(tb);
            }
            if (c.RiserThickness > 0 && Board(face - c.RiserBed - c.RiserThickness, face - c.RiserBed, (j - 1) * h, j * h - t, "riser") is { } rb) risers.Add(rb);
        }
        return (slab, treads, risers);
    }

    /// <summary>
    /// A sketched stair's tread (winder <paramref name="wd"/>, between risers k and k + 1) on a waist slab: its top flat at
    /// <paramref name="top"/>, its soffit a plane rising along the walk at the riser over the tread's going, a waist (square to the
    /// slope) under the line of the steps' inner corners, so the tread at its back is as deep as the waist alone and the next one
    /// carries the soffit on. Null when the tread has no walk to slope along (the plain block is built instead).
    /// </summary>
    static Solid? SketchTread(Resolved r, SketchRun sk, Winder wd, StairPlacement place, double top, double waist)
    {
        var k = wd.Riser - 1;
        if (k < 0 || k + 1 >= sk.Walk.Length) return null;
        var along = sk.Walk[k + 1] - sk.Walk[k];
        var b = along.Length;
        if (b < 1e-6) return null;
        var dir = along * (1 / b);
        var h = r.RiserHeight;
        var wv = waist * Math.Sqrt(h * h + b * b) / b;
        var ring = Polygon2.SignedArea(wd.Outline) < 0 ? wd.Outline.Reverse().ToArray() : wd.Outline;
        // Under the inner corner of the tread (where riser k + 1 stands) the soffit is a waist down; it falls by h over the going towards the front.
        double Lo(Vec2 p) => top - wv + Vec2.Dot(p - sk.Walk[k + 1], dir) * (h / b);
        if (ring.Any(p => top - Lo(p) < 1e-4)) return null;
        var verts = new List<Vec3>();
        var los = ring.Select(p => { verts.Add(place.World(p).At(Lo(p))); return verts.Count - 1; }).ToArray();
        var his = ring.Select(p => { verts.Add(place.World(p).At(top)); return verts.Count - 1; }).ToArray();
        // place.World turns and moves without mirroring, so the ring stays counter-clockwise.
        var world = ring.Select(p => place.World(p)).ToArray();
        var faces = new List<FaceInput>
        {
            new(los.Reverse().ToArray(), null, -Vec3.UnitZ, "bottom"),
            new(his, null, Vec3.UnitZ, "top"),
        };
        for (var i = 0; i < ring.Length; i++)
        {
            var j = (i + 1) % ring.Length;
            faces.Add(new FaceInput([los[i], los[j], his[j], his[i]], null, new Vec3(world[j].Y - world[i].Y, world[i].X - world[j].X, 0), "side"));
        }
        return SolidBuilder.Make(verts, faces, "winder");
    }

    /// <summary>
    /// A round stair's tread on a smooth waist slab (in-app report #323): its top level, its soffit a helix a waist (measured square
    /// to the walking line's slope) under the line through the steps' inner corners, never lower than <paramref name="floor"/> (where
    /// the stepped first tread's foot is). Each riser's line climbs a riser, so the soffits of the treads meet into one surface.
    /// </summary>
    static Solid? HelicalTread(Resolved r, ArcRun arc, Winder wd, StairPlacement place, double top, double waist, double floor)
    {
        var k = wd.Riser - 1;
        var (h, b) = (r.RiserHeight, r.Tread);
        if (k < 0 || b < 1e-6 || wd.Outline.Length < 4 || wd.Outline.Length % 2 != 0) return null;
        var wv = waist * Math.Sqrt(h * h + b * b) / b;
        var a0 = arc.Angle(k);
        // How far round from this tread's front riser (0) to its back one (1) a point of its outline is.
        double U(Vec2 p)
        {
            var d = Math.Atan2(p.Y - arc.Centre.Y, p.X - arc.Centre.X) - a0;
            d = Math.IEEERemainder(d, 2 * Math.PI);
            return Math.Clamp(d / arc.Step, 0, 1);
        }
        double Lo(Vec2 p) => Math.Max(floor, top - wv - (1 - U(p)) * h);
        var ring = wd.Outline;
        if (ring.Any(p => top - Lo(p) < 1e-4)) return null;
        var verts = new List<Vec3>();
        var los = ring.Select(p => { verts.Add(place.World(p).At(Lo(p))); return verts.Count - 1; }).ToArray();
        var his = ring.Select(p => { verts.Add(place.World(p).At(top)); return verts.Count - 1; }).ToArray();
        var faces = new List<FaceInput> { new(his, null, Vec3.UnitZ, "top") };
        // The soffit, not flat: in triangles between the outer arc's points (0..m) and the inner one's (back from 2m + 1).
        var m = ring.Length / 2 - 1;
        for (var i = 0; i < m; i++)
        {
            var (o0, o1, i1, i0) = (i, i + 1, 2 * m - i, 2 * m + 1 - i);
            faces.Add(new FaceInput([los[o0], los[o1], los[i1]], null, -Vec3.UnitZ, "bottom"));
            faces.Add(new FaceInput([los[o0], los[i1], los[i0]], null, -Vec3.UnitZ, "bottom"));
        }
        // The sides, each square to the plan and facing out of the tread (its outline taken counter-clockwise).
        var ccw = Polygon2.SignedArea(ring) >= 0;
        var world = ring.Select(p => place.World(p)).ToArray();
        for (var n = 0; n < ring.Length; n++)
        {
            var (i, j) = ccw ? (n, (n + 1) % ring.Length) : ((n + 1) % ring.Length, n);
            faces.Add(new FaceInput([los[i], los[j], his[j], his[i]], null, new Vec3(world[j].Y - world[i].Y, world[i].X - world[j].X, 0), "side"));
        }
        return SolidBuilder.Make(verts, faces, "winder");
    }

    static string Fmt(double? v) => v is { } x ? (x >= 1 ? x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : (x * 1000).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " mm") : "—";

    /// <summary>
    /// A flight as one solid: the stepped top, the vertical cut where it meets
    /// the landing (or the floor above), the soffit a waist under the step
    /// corners, the bearing on the floor; the concrete a finish below the
    /// finished surfaces. Solid, the steps are filled down to the flight's
    /// base instead (steps cast on the ground). The profile in the flight's
    /// plane, extruded across.
    /// <para>
    /// A flight that runs into a landing or leaves one (<paramref name="above"/>, <paramref name="below"/>: that landing's slab
    /// thickness and how far it reaches past the flight's end) is one slab with it (forum topic 104, a dog-leg stair: "the slab
    /// must be continuous"): its soffit runs on until it meets the landing's, so the two undersides join in one line, with no
    /// notch, no step and no overlap. Into a landing, the flight takes the wedge under the landing's slab from the landing's edge
    /// to that line; out of one, the strip under its first steps down to the landing's soffit, against the landing's edge.
    /// </para>
    /// </summary>
    public static Solid? FlightSolid(Resolved r, Flight fl, StairPlacement place, double finish, double waist, bool solid = false,
        (double Thickness, double Reach)? above = null, double? below = null, bool topTread = false, double setBack = 0)
    {
        if (FlightProfile(r, fl, finish, waist, solid, above, below, topTread, setBack) is not { } profile) return null;
        var right = fl.Start - fl.Left * (r.WidthOf(fl) / 2);
        var ring = profile.Select(p => place.World(right + fl.Dir * p.U, fl.Z0 + p.Z)).ToList();
        var across = place.World(fl.Left * r.WidthOf(fl), 0) - place.World(new Vec2(0, 0), 0);
        return Oriented(ring, across, "flight");
    }

    /// <summary>
    /// A flight's profile in its own plane: u along it from its first riser, z up from the floor it starts from (finished);
    /// see <see cref="FlightSolid"/>. With <paramref name="topTread"/> (report #220) the top runs on level a tread past the last riser,
    /// under the top tread flush with the floor above, and the flight ends there.
    /// <para><paramref name="setBack"/> (report #213): the concrete risers stand that far behind the riser lines (the finished faces), for
    /// the riser finish and its bed; the treads keep their going, the soffit stays a waist under the concrete's inner corners, and
    /// where the flight leaves a landing the concrete under the landing's finish runs on to the landing's edge.</para>
    /// </summary>
    public static List<(double U, double Z)>? FlightProfile(Resolved r, Flight fl, double finish, double waist, bool solid = false,
        (double Thickness, double Reach)? above = null, double? below = null, bool topTread = false, double setBack = 0)
    {
        var (k, h, b) = (fl.Risers, r.RiserHeight, r.Tread);
        if (k < 2) return null;
        var e = Math.Clamp(setBack, 0, b / 2);
        // The waist measured upright, and the soffit: a waist under the steps' inner corners (z = (u − e)·h/b).
        var wv = waist * Math.Sqrt(h * h + b * b) / b;
        double Soffit(double u) => (u - e) * h / b - wv - finish;
        double SoffitAt(double z) => (z + wv + finish) * b / h + e;
        var profile = new List<(double U, double Z)>();
        if (e > 0 && below is { } lb && lb > 0) profile.Add((0, -finish));
        profile.Add((e, -finish));
        for (var i = 1; i <= k; i++)
        {
            profile.Add(((i - 1) * b + e, i * h - finish));
            if (i < k) profile.Add((i * b + e, i * h - finish));
        }
        var uEnd = (k - 1) * b + e;
        if (topTread) { uEnd = k * b; profile.Add((uEnd, k * h - finish)); above = null; }
        if (solid) { profile.Add((uEnd, -finish)); return profile; }
        // The top: down the landing's edge to its soffit, then under it to where the flight's soffit meets it.
        if (above is var (t, reach) && t > 0)
        {
            var under = k * h - finish - t;
            var meet = Math.Clamp(SoffitAt(under), Math.Max(wv * b / h, 0) + e + 0.01, (k - 1) * b + Math.Max(reach, 0));
            profile.Add((uEnd, under));
            if (Math.Abs(meet - uEnd) > 1e-9) profile.Add((meet, under));
            // A landing too short for the soffit to reach its underside: the flight ends square under its far edge.
            if (Soffit(meet) < under - 1e-9) profile.Add((meet, Soffit(meet)));
        }
        else profile.Add((uEnd, Soffit(uEnd)));
        // The foot: on the floor; out of a landing, down to the landing's soffit against its edge.
        if (below is { } t0 && t0 > 0 && SoffitAt(-finish - t0) is var from && from > 1e-9)
        {
            profile.Add((Math.Min(from, uEnd - 0.01), -finish - t0));
            profile.Add((0, -finish - t0));
        }
        else if (below is { } t1 && t1 > 0) profile.Add((0, Soffit(0)));
        else profile.Add((Math.Min(wv * b / h + e, Math.Max(uEnd - 0.01, 0)), -finish));
        return profile;
    }

    /// <summary>
    /// What a stair's finish asks of its concrete (in-app report #213, decision 1087): the tread finish's thickness and the bed under
    /// it (<see cref="Depth"/>: how far under the finished treads the concrete's top is), the nosing modelled on the tread finish, the
    /// riser finish and the bed behind it (<see cref="SetBack"/>: how far behind the riser lines the concrete risers stand). The riser
    /// finish and its set-back are for flights and landings of concrete (a waist slab or solid; not open treads, winders, a spiral, a
    /// curved stair or one by sketch); the nosing for flights; the bed under every tread finish. With none asked for, the finish as
    /// before: <see cref="Depth"/> the tread finish's thickness, nothing set back.
    /// </summary>
    public readonly record struct FinishLayers(double Tread, double Bed, double Nosing, double Riser, double RiserBed)
    {
        public double Depth => Tread + Bed;
        public double SetBack => Riser > 0 ? Riser + RiserBed : 0;
        /// <summary>How far a tread's finish runs back past the next riser line: to the riser finish's back face, the bed behind it
        /// filling down to the concrete (in-app report #280, decision 2841).</summary>
        public double TreadBack => Riser > 0 ? Riser : 0;
    }

    public static FinishLayers FinishOf(Resolved r, StairSpec spec)
    {
        var fin = spec.Finish;
        var t = Math.Max(0, fin.TreadThickness);
        if (spec.IsRamp) return new(t, 0, 0, 0, 0);
        var bed = t > 0 ? Math.Max(0, fin.Bed) : 0;
        var flights = r.Arc == null && r.Sketch == null;
        var nose = fin.NosingOnFinish && flights && t > 0 ? Math.Max(0, fin.Nosing) : 0;
        var concrete = flights && r.Winders.Count == 0 && spec.Construction.Kind is "rc" or "solid";
        var riser = concrete ? Math.Max(0, fin.RiserThickness) : 0;
        return new(t, bed, nose, riser, riser > 0 ? Math.Max(0, fin.Bed) : 0);
    }

    /// <summary>
    /// A landing's outline with the edges where flights meet it moved along each flight (report #213), over the flight's width
    /// only: where a flight arrives (its last riser's line) by <paramref name="arrive"/>, where one leaves (its first riser's line)
    /// by <paramref name="depart"/>; positive up the flight. The outline itself when both are 0.
    /// </summary>
    public static Vec2[] LandingOutline(Resolved r, Landing ld, double arrive, double depart)
    {
        var o = ld.Outline;
        if (Math.Abs(arrive) < 1e-12 && Math.Abs(depart) < 1e-12) return o;
        foreach (var fl in r.Flights)
        {
            if (fl.Risers < 2) continue;
            var half = r.WidthOf(fl) / 2;
            var end = fl.Start + fl.Dir * ((fl.Risers - 1) * r.Tread);
            if (Math.Abs(arrive) > 1e-12 && Math.Abs(ld.Z - (fl.Z0 + fl.Risers * r.RiserHeight)) < 1e-6 && Polygon2.Contains(ld.Outline, end + fl.Dir * 0.01))
                o = Push(o, end, fl.Dir, fl.Left, half, arrive);
            if (Math.Abs(depart) > 1e-12 && Math.Abs(ld.Z - fl.Z0) < 1e-6 && Polygon2.Contains(ld.Outline, fl.Start - fl.Dir * 0.01))
                o = Push(o, fl.Start, fl.Dir, fl.Left, half, depart);
        }
        return o;
    }

    /// <summary>
    /// An outline with the part of its edges on the line through <paramref name="origin"/> square to <paramref name="dir"/>, within
    /// <paramref name="half"/> of it along <paramref name="left"/>, moved <paramref name="by"/> along <paramref name="dir"/>: points
    /// are put in where the stretch ends inside an edge, so the rest of that edge stays and the outline steps there.
    /// </summary>
    public static Vec2[] Push(Vec2[] outline, Vec2 origin, Vec2 dir, Vec2 left, double half, double by)
    {
        const double eps = 1e-6;
        bool On(Vec2 p) => Math.Abs(Vec2.Dot(p - origin, dir)) < eps;
        double Lat(Vec2 p) => Vec2.Dot(p - origin, left);
        var pts = new List<(Vec2 P, bool In)>();
        for (var i = 0; i < outline.Length; i++)
        {
            var (a, c) = (outline[i], outline[(i + 1) % outline.Length]);
            pts.Add((a, On(a) && Math.Abs(Lat(a)) <= half + eps));
            if (!On(a) || !On(c)) continue;
            var (la, lc) = (Lat(a), Lat(c));
            var sgn = Math.Sign(lc - la);
            if (sgn == 0) continue;
            foreach (var bound in sgn > 0 ? new[] { -half, half } : [half, -half])
                if ((bound - la) * sgn > eps && (lc - bound) * sgn > eps)
                {
                    var p = a + (c - a) * ((bound - la) / (lc - la));
                    pts.Add((p, Math.Abs(bound - sgn * 1e-4) <= half));
                    pts.Add((p, Math.Abs(bound + sgn * 1e-4) <= half));
                }
        }
        return pts.Select(x => x.In ? x.P + dir * by : x.P).ToArray();
    }

    /// <summary>
    /// The landing a flight runs into (its slab's thickness, and how far it reaches on past the flight's last riser), or null:
    /// a landing at the flight's top, under the point just past its last riser.
    /// </summary>
    public static (double Thickness, double Reach)? LandingAbove(Resolved r, Flight fl, StairSpec spec)
    {
        var t = spec.Construction.LandingThickness;
        if (t <= 0) return null;
        var end = fl.Start + fl.Dir * ((fl.Risers - 1) * r.Tread);
        var z = fl.Z0 + fl.Risers * r.RiserHeight;
        foreach (var ld in r.Landings)
            if (Math.Abs(ld.Z - z) < 1e-6 && Polygon2.Contains(ld.Outline, end + fl.Dir * 0.01))
                return (t, ld.Outline.Max(p => Vec2.Dot(p - end, fl.Dir)));
        return null;
    }

    /// <summary>The thickness of the landing a flight leaves from (one at its foot's level, under the point just behind its first riser), or null.</summary>
    public static double? LandingBelow(Resolved r, Flight fl, StairSpec spec)
    {
        var t = spec.Construction.LandingThickness;
        if (t <= 0) return null;
        foreach (var ld in r.Landings)
            if (Math.Abs(ld.Z - fl.Z0) < 1e-6 && Polygon2.Contains(ld.Outline, fl.Start - fl.Dir * 0.01)) return t;
        return null;
    }

    /// <summary>A stringer along one side of a flight (<paramref name="sign"/> −1 right, +1 left): a plate 40 mm thick, 250 mm deep, under the treads' nosing line.</summary>
    static Solid? Stringer(Resolved r, Flight fl, StairPlacement place, double sign, double finish)
    {
        const double t = 0.04, depth = 0.25;
        var (k, h, b) = (fl.Risers, r.RiserHeight, r.Tread);
        var drop = depth * Math.Sqrt(h * h + b * b) / b;
        var side = fl.Start + fl.Left * (sign * (r.WidthOf(fl) / 2 + (sign > 0 ? 0 : t)));
        var run = (k - 1) * b;
        // From the floor at the foot to the top tread, its top along the treads' fronts, its bottom a depth under.
        List<(double U, double Z)> profile = [(-b * 0.5, 0), (-b * 0.5, h * 0.5), (run, k * h - finish), (run, k * h - finish - drop), (drop * b / h - b * 0.5, 0)];
        var ring = profile.Select(p => place.World(side + fl.Dir * p.U, fl.Z0 + p.Z)).ToList();
        var across = place.World(fl.Left * -t, 0) - place.World(new Vec2(0, 0), 0);
        return Oriented(ring, across, "stringer");
    }

    /// <summary>A profile extruded so the solid comes out with positive volume, whichever way the ring runs.</summary>
    /// <para>A profile that doubles back on itself (a flight with no tread past its last riser: the riser a fin of no thickness, its
    /// face standing on the flight's end) makes a solid whose faces are right for the drawings but not closed for the boolean library.
    /// Its closed copy, the fin left out, is kept beside it for the cut order (<see cref="YieldToStructure"/>, decision 1125).</para>
    internal static Solid? Oriented(List<Vec3> ring, Vec3 across, string tag)
    {
        var solid = Prism.ExtrudeOriented(ring, across, tag);
        if (solid != null && Spikeless(ring) is { } closed && Prism.ExtrudeOriented(closed, across, tag) is { } c) _closed.AddOrUpdate(solid, c);
        return solid;
    }

    /// <summary>The closed copies of profiles that double back (<see cref="Oriented"/>), by the solid they stand for.</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Solid, Solid> _closed = [];

    /// <summary>The ring without the corners where it turns straight back on itself (and without repeated points); null when it has none.</summary>
    internal static List<Vec3>? Spikeless(List<Vec3> ring)
    {
        var o = new List<Vec3>(ring);
        var changed = false;
        for (var again = true; again && o.Count > 3;)
        {
            again = false;
            for (var i = 0; i < o.Count && o.Count > 3; i++)
            {
                var (p, v, n) = (o[(i + o.Count - 1) % o.Count], o[i], o[(i + 1) % o.Count]);
                var (a, b) = (v - p, n - v);
                if (a.Length < 1e-7 || b.Length < 1e-7 || Vec3.Cross(a, b).Length <= 1e-6 * a.Length * b.Length && Vec3.Dot(a, b) < 0)
                {
                    o.RemoveAt(i);
                    changed = again = true;
                    break;
                }
            }
        }
        return changed && o.Count >= 3 ? o : null;
    }

    /// <summary>
    /// The railing's paths on one side: points along the nosing line with the surface under them, the
    /// bar over the flights, level over a landing, climbing over winders; around the outer edge of a turn,
    /// straight across the inner one; a spiral's or curved stair's along its arc, step by step; a split
    /// stair's on each flight's own side.
    /// </summary>
    static List<List<(Vec2 P, double Surface)>> RailingPaths(Resolved r, StairPlacement place, StairRailing rail, bool left)
    {
        var inset = Math.Clamp(rail.Inset, 0, 0.3);
        var sign = left ? 1 : -1;
        if (r.Arc is { } arc)
        {
            // Left as one climbs is the centre's side when it turns left.
            var inward = left == (arc.Step > 0);
            var radius = inward ? arc.Inner + inset : arc.Outer - inset;
            var p = new List<(Vec2, double)>();
            for (var k = 0; k <= arc.Steps; k++)
            {
                var a = arc.Angle(k);
                p.Add((arc.At(a, radius), (k + 1) * r.RiserHeight));
                if (k < arc.Steps) p.Add((arc.At((arc.Angle(k) + arc.Angle(k + 1)) / 2, radius), (k + 1) * r.RiserHeight));
            }
            return [p];
        }
        if (r.Sketch is { } sk) return [SketchRailing(r, sk, rail, left, inset)];
        if (r.Spec.Shape == "split")
            return r.Flights.Select(fl =>
            {
                var side = fl.Left * (sign * (r.WidthOf(fl) / 2 - inset));
                var run = (fl.Risers - 1) * r.Tread;
                return new List<(Vec2, double)> { (fl.Start + side, fl.Z0 + r.RiserHeight), (fl.Start + fl.Dir * run + side, fl.Z0 + fl.Risers * r.RiserHeight) };
            }).Where(x => (x[1].Item1 - x[0].Item1).Length > 1e-6).ToList();
        var w = r.Width;
        var (b, h) = (r.Tread, r.RiserHeight);
        var path = new List<(Vec2 P, double Surface)>();
        // A point on the path, once (a U's corners with no tread between them meet on one riser line); an upright step (same
        // point, another height) only where asked, at a landing.
        void Add(Vec2 p, double surface, bool upright = false)
        {
            if (path.Count == 0 || (path[^1].P - p).Length > 1e-6) path.Add((p, surface));
            else if (upright && Math.Abs(path[^1].Surface - surface) > 1e-9) path.Add((p, surface));
        }
        // A U turning at two corners of its own (report #109) turns twice as an L does, the short side's treads between.
        // A four-flight stair (a user's question, 24.12.2026) turns three times as an L does.
        var quarter = r.Spec.Shape is "l" or "square" || (r.Spec.Shape == "u" && r.Flights.Count == 3);
        // Forum topic 104 (a dog-leg stair): the handrail runs parallel to the pitch line, the railing's height over the nosings;
        // it starts half a tread before the first nosing (still on the pitch) and drops there to its post on the floor, and ends
        // half a tread past the last nosing, level at its height over the floor above. At a landing it runs level at its height
        // over the landing from the first flight's last nosing to half a tread before the next flight's first, and steps up there
        // onto the next flight's pitch line: never under its height, with no gap.
        var half = b / 2;
        for (var i = 0; i < r.Flights.Count; i++)
        {
            var fl = r.Flights[i];
            var side = fl.Left * (sign * (w / 2 - inset));
            var run = (fl.Risers - 1) * b;
            var zTop = fl.Z0 + fl.Risers * h;
            if (i == 0 && fl.Risers >= 2) Add(fl.Start + side - fl.Dir * half, fl.Z0 + h / 2);
            Add(fl.Start + side, fl.Z0 + h);
            var end = fl.Start + fl.Dir * run + side;
            Add(end, zTop);
            if (i + 1 < r.Flights.Count)
            {
                var next = r.Flights[i + 1];
                var start2 = next.Start + next.Left * (sign * (w / 2 - inset));
                var zTurn = next.Z0;
                var outer = r.Spec.Turns_ && left != place.TurnLeft;
                if (Math.Abs(zTurn - zTop) < 1e-9 && r.Landings.Any(l => Math.Abs(l.Z - zTop) < 1e-6 && Polygon2.Contains(l.Outline, fl.Start + fl.Dir * (run + 0.01))))
                {
                    LandingTurn(fl, next, end, start2, zTop, outer);
                    continue;
                }
                // The turn's depth along the first flight: a landing's length, or the width when it turns in a square (winders too).
                var depth = !quarter && (r.Spec.Shape == "straight-landing" || (r.Spec.Shape == "u" && r.Winders.Count == 0)) ? r.LandingLength : w;
                if (quarter && outer) Add(end + fl.Dir * (depth - inset), (zTop + zTurn) / 2);
                else if (r.Spec.Shape == "u" && outer)
                {
                    Add(end + fl.Dir * (depth - inset), zTop + (zTurn - zTop) / 3);
                    Add(start2 + fl.Dir * (depth - inset), zTop + (zTurn - zTop) * 2 / 3);
                }
                Add(start2, zTurn + h);
            }
            else if (fl.Risers >= 2) Add(end + fl.Dir * half, zTop);
        }

        // Round a landing from the end of one flight (e, its last nosing) to the start of the next (s, its first): level over the
        // landing (z), along its edge round the outside of a turn, straight across the well inside a U, to the point half a tread
        // (at most) before the next flight's first nosing; up there to that flight's pitch line, and on up it.
        void LandingTurn(Flight fl, Flight next, Vec2 e, Vec2 s, double z, bool outer)
        {
            var d = half;
            var along = Vec2.Dot(fl.Dir, next.Dir);
            if (along > 0.5) d = Math.Clamp(Vec2.Dot(s - e, fl.Dir), 0, d);   // straight on
            else if (along < -0.5)                                             // a half turn (a U, a dog-leg)
            {
                if (outer)
                {
                    var reach = Math.Max(0, r.LandingLength - inset);
                    Add(e + fl.Dir * reach, z);
                    Add(s + fl.Dir * reach, z);
                    d = Math.Min(d, reach);
                }
                else Add(e + fl.Dir * d, z);
            }
            else                                                               // a quarter turn (an L)
            {
                // Where the two sides' lines cross: the landing's outer corner, or its inner one by the turn.
                var x = e + fl.Dir * Vec2.Dot(s - e, fl.Dir);
                Add(x, z);
                d = Math.Min(d, (s - x).Length);
            }
            var j = s - next.Dir * d;
            Add(j, z);
            Add(j, z + h - d * h / b, true);
            Add(s, z + h);
        }
        // The handrail runs on level past the first and the last step when asked: from the foot's post down to its height over
        // the floor, then on.
        if (rail.Extension > 0 && path.Count >= 2)
        {
            var d0 = (path[0].P - path[1].P).Normalized();
            var d1 = (path[^1].P - path[^2].P).Normalized();
            var floor = r.Flights.Count > 0 ? r.Flights[0].Z0 : 0;
            if (path[0].Surface > floor + 1e-9) path.Insert(0, (path[0].P, floor));
            path.Insert(0, (path[0].P + d0 * rail.Extension, floor));
            path.Add((path[^1].P + d1 * rail.Extension, path[^1].Surface));
        }
        return [path];
    }

    /// <summary>
    /// A sketched stair's railing on one side (<see cref="StairSketch"/>): along that side, a little in, at each riser's end the
    /// nosing's height (riser k: k risers up), between them parallel to the pitch over a step and level over a landing, up at its far
    /// end half a tread (at most) before the next riser; half a tread on past the first nosing and the last, as every stair's.
    /// </summary>
    static List<(Vec2 P, double Surface)> SketchRailing(Resolved r, SketchRun sk, StairRailing rail, bool left, double inset)
    {
        var side = left ? sk.Left : sk.Right;
        var at = left ? sk.LeftAt : sk.RightAt;
        var h = r.RiserHeight;
        // In from the side, square to it, towards the stair.
        Vec2 In(int i)
        {
            var d = (side[Math.Min(i + 1, side.Length - 1)] - side[Math.Max(i - 1, 0)]).Normalized().Perp;
            if (!left) d = d * -1;
            return side[i] - d * inset;
        }
        var path = new List<(Vec2 P, double Surface)>();
        void Add(Vec2 p, double z) { if (path.Count == 0 || (path[^1].P - p).Length > 1e-6 || Math.Abs(path[^1].Surface - z) > 1e-9) path.Add((p, z)); }
        var footDir = sk.Across(0).Dir;
        Add(In(at[0]) - footDir * (Math.Min(r.Tread, sk.Walk.Length > 1 ? (sk.Walk[1] - sk.Walk[0]).Length : r.Tread) / 2), h / 2);
        for (var k = 0; k + 1 < at.Length; k++)
        {
            var z0 = (k + 1) * h;
            Add(In(at[k]), z0);
            var length = 0.0;
            for (var i = at[k]; i < at[k + 1]; i++) length += (side[i + 1] - side[i]).Length;
            if (sk.Landing[k])
            {
                // Level over the landing, then up onto the next flight's pitch half a tread before its first nosing.
                var to = Math.Max(0, length - r.Tread / 2);
                var run = 0.0;
                for (var i = at[k] + 1; i < at[k + 1]; i++)
                {
                    run += (side[i] - side[i - 1]).Length;
                    if (run < to) Add(In(i), z0);
                }
                var j = In(at[k + 1]) + (In(at[k + 1] - 1) - In(at[k + 1])).Normalized() * Math.Min(r.Tread / 2, length);
                Add(j, z0);
                Add(j, z0 + h / 2);
                continue;
            }
            var walked = 0.0;
            for (var i = at[k] + 1; i < at[k + 1]; i++)
            {
                walked += (side[i] - side[i - 1]).Length;
                Add(In(i), z0 + h * (length > 1e-9 ? walked / length : 0));
            }
        }
        var topDir = sk.Across(at.Length - 1).Dir;
        Add(In(at[^1]), at.Length * h);
        Add(In(at[^1]) + topDir * (r.Tread / 2), at.Length * h);
        return path;
    }

    /// <summary>
    /// The top of the stair under a post (world <paramref name="at"/>, <paramref name="half"/> its half size; null where there is
    /// none): the highest of the tread, landing or winder under its centre and its corners, so a post over a nosing stands on the
    /// upper tread. Only what lies below the post's top (<paramref name="ceiling"/>, world) counts: a spiral that turns more than once
    /// passes over itself, and its treads a turn up (or the floor above, over its foot) are over the post, not under it (forum
    /// topic 86: the first turn's balusters were cut to stubs under the second turn's treads, the handrail left floating).
    /// </summary>
    static double? GroundUnder(Resolved r, StairPlacement place, Vec3 at, double half, double ceiling)
    {
        var below = ceiling - place.Z0;
        double? best = null;
        var c = new Vec2(at.X, at.Y);
        var k = half * 0.9;
        foreach (var w in (Vec2[])[c, c + new Vec2(-k, -k), c + new Vec2(k, -k), c + new Vec2(k, k), c + new Vec2(-k, k)])
        {
            var d = w - place.At;
            var p = new Vec2(Vec2.Dot(d, place.Dir), Vec2.Dot(d, place.Dir.Perp));
            if (SurfaceAt(r, p, below) is { } z && (best is not { } b || z > b)) best = z;
        }
        return best is { } top ? place.Z0 + top : null;
    }

    /// <summary>
    /// The finished surface of the stair at a point of its own frame (above its foot), or null outside it: the highest there no
    /// higher than <paramref name="below"/> (over the foot) when given.
    /// </summary>
    static double? SurfaceAt(Resolved r, Vec2 p, double below = double.PositiveInfinity)
    {
        const double eps = 1e-6;
        double? best = null;
        void Take(double z) { if (z <= below + eps && (best is not { } b || z > b)) best = z; }
        // Behind the first riser the floor; just past the last the floor above (a little way only: a spiral's top may stand over its foot).
        var foot = r.Foot;
        if (Vec2.Dot(p - foot.At, foot.Dir) < eps && Math.Abs(Vec2.Dot(p - foot.At, foot.Left)) <= foot.Width / 2 + eps) Take(0);
        var (topAt, topDir) = r.Top;
        var past = Vec2.Dot(p - topAt, topDir);
        if (past > -eps && past < 0.3 && Math.Abs(Vec2.Dot(p - topAt, topDir.Perp)) <= r.Width / 2 + eps) Take(r.Height);
        foreach (var fl in r.Flights)
        {
            var d = p - fl.Start;
            var (u, v) = (Vec2.Dot(d, fl.Dir), Vec2.Dot(d, fl.Left));
            if (Math.Abs(v) > r.WidthOf(fl) / 2 + eps) continue;
            if (u < -eps || u > r.RunOf(fl) + eps) continue;
            // Tread s + 1 lies between nosings s and s + 1; the last nosing is the floor above (or the landing).
            var s = Math.Clamp((int)Math.Floor(u / r.Tread + eps), 0, fl.Risers - 1);
            Take(fl.Z0 + (s + 1) * r.RiserHeight);
        }
        foreach (var ld in r.Landings) if (Polygon2.Contains(ld.Outline, p)) Take(ld.Z);
        foreach (var wd in r.Winders) if (Polygon2.Contains(wd.Outline, p)) Take(wd.Z);
        return best;
    }

    /// <summary>
    /// A round bar from a to b, <paramref name="d"/> across: its section a ring of the sides Chords gives a thin bar (as IFC's round
    /// bars are, at most 45° a side, at least 8; audit 22.11.2026), swept along.
    /// </summary>
    public static Solid? RoundBar(Vec3 a, Vec3 b, double d, string tag)
    {
        var axis = b - a;
        if (axis.Length < 1e-6) return null;
        var u = axis * (1 / axis.Length);
        var x = Math.Abs(u.Z) < 0.9 ? Vec3.Cross(u, new Vec3(0, 0, 1)) : Vec3.Cross(u, new Vec3(1, 0, 0));
        x = x * (1 / x.Length);
        var y = Vec3.Cross(u, x);
        var n = Chords.Count(d / 2, 2 * Math.PI, 8, Math.PI / 4);
        var ring = Enumerable.Range(0, n).Select(i => { var t = 2 * Math.PI * (i + 0.5) / n; return a + x * (Math.Cos(t) * d / 2) + y * (Math.Sin(t) * d / 2); }).ToList();
        return Prism.Extrude(ring, null, axis, tag);
    }

    /// <summary>
    /// A railing's solids on one side, in its style: the handrail (square or round) along each path, then
    /// posts at their spacing (the bar style, glass and cables between them), balusters at most their
    /// spacing apart, or a solid panel; glass apart, to be drawn as glass.
    /// </summary>
    static (List<Solid> Metal, List<Solid> Glass) RailingSolids(Resolved r, StairPlacement place, StairRailing rail, bool left, bool wallHandrail = false)
    {
        var metal = new List<Solid>();
        var glass = new List<Solid>();
        // Each path along its surface, built as any railing is (Railings, shared with the balconies').
        foreach (var path in RailingPaths(r, place, rail, left))
        {
            var world = path.Select(p => place.World(p.P, p.Surface)).ToList();
            // A handrail on the wall: the bar on brackets out to the stair's side (left as one climbs, or right).
            if (wallHandrail) { metal.AddRange(Railings.WallHandrail(world, rail, left ? 1 : -1)); continue; }
            // A round stair's outer side (decision 4797): its half-step pieces one line, posts at the type's spacing along the arc,
            // as a drawn railing's, not one at every half step. The inner (pole) side and balusters keep what decision 4774 gave them.
            var outerArc = r.Arc is { } arc && left != (arc.Step > 0) && rail.Style != "balusters" && world.Count > 2;
            var (m, g) = Railings.Solids(world, rail, (at, half) => GroundUnder(r, place, at, half, at.Z + Math.Max(0.3, rail.Height)),
                outerArc ? new int[world.Count - 1] : null, minGap: PostGap(r));
            metal.AddRange(m);
            glass.AddRange(g);
        }
        return (metal, glass);
    }

    /// <summary>
    /// How close a railing's posts may stand on a stair that turns: a post closer in plan than half a tread to the one before is left
    /// out (balusters, than half their spacing), the closest any stair's are (at its foot and top). Round a corner the short pieces of
    /// the line (a flight's last nosing, the corner a little in, the next flight's first) would stand three posts a few centimetres apart:
    /// a four-flight stair's three corners (decision 4772), an L's and a U's landings and winders, an arc's inner side, a sketch's turns
    /// (decision 4774). A straight stair's stand where they always have (0, none left out).
    /// </summary>
    static double PostGap(Resolved r) =>
        r.Sketch == null && r.Spec.Shape is ("straight" or "straight-landing") ? 0 : Math.Max(0, r.Tread / 2 - 0.001);

    /// <summary>A railing's line on one side in plan (world) with the height of the surface under it (the nosing line, world), one list per run; empty when the stair has none there.</summary>
    public static List<List<(Vec2 P, double Z)>> RailingLines(IModelView m, Entity stair, string side)
    {
        if (Resolve(m, stair) is not var (r, place, spec) || RailingOn(stair, spec, side) is not var (rail, _)) return [];
        if (r.Flights.Sum(x => x.Risers - 1) + r.Winders.Count == 0) return [];
        return RailingPaths(r, place, rail, side == "left").Select(path => path.Select(p => (place.World(p.P), place.Z0 + p.Surface)).ToList()).ToList();
    }

    // ─── Plan ───────────────────────────────────────────────────────────────

    /// <summary>
    /// The stair's plan lines, whole from the foot to the top (<see cref="StairPlan"/> with no cut): what a plan picks and
    /// snaps to, and what the interface draws while no drawing is asked for. A plan's drawing draws the stair from its
    /// marks instead (<see cref="StairMarks"/>), cut at the view's own cut plane (report #143), so these are of a kind
    /// the drawing leaves alone (<c>outline</c>).
    /// </summary>
    static List<PlanItem> Plan(Resolved r, StairPlacement place)
    {
        var symbol = StairPlan.Of(r, null);
        return symbol.Lines.Concat(symbol.Walk).Select(l => new PlanItem("outline", l.Closed, l.Points.Select(p => place.World(p)).ToArray())).ToList();
    }

    // ─── Quantities ─────────────────────────────────────────────────────────

    public static IEnumerable<QuantitySet> Quantities(Entity stair, ElementGeometry? g, IModelView m)
    {
        if (g == null || Resolve(m, stair) is not var (r, _, spec)) yield break;
        double Vol(string key) => g.Parts.Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid));
        // A part's material as the geometry has it (an id, what material rules and the estimate read; audit M2).
        string? MaterialOf(string key) => g.Parts.FirstOrDefault(p => p.Key == key)?.Material ?? Materials.Find(m, spec.Construction.Concrete)?.Id;
        var w = r.Width;
        var fin = FinishOf(r, spec);
        // The tread finish's board as made (report #213): the going, the nosing in front, and back under the next riser's finish.
        var boardDepth = r.Tread + fin.Nosing + fin.TreadBack;
        var run = 0.0; var soffit = 0.0; var treads = 0.0; var riserFaces = 0.0;
        var flights = new List<QuantitySet>();
        for (var i = 0; i < r.Flights.Count; i++)
        {
            var fl = r.Flights[i];
            // With the top tread (report #220), one more tread at the top: the run a tread longer, the risers the same.
            var length = r.RunOf(fl);
            var flightTreads = fl.Risers - 1 + (r.EndsWithTread(fl) ? 1 : 0);
            run += length;
            // Solid on the ground, a flight has no soffit to form: its two sides instead.
            var fw = r.WidthOf(fl);
            soffit += spec.Construction.Kind == "solid" ? 2 * length * fl.Risers * r.RiserHeight / 2 : fw * length * Math.Sqrt(1 + r.RiserHeight * r.RiserHeight / (r.Tread * r.Tread));
            treads += (fl.Risers - 1) * boardDepth * fw + (r.EndsWithTread(fl) ? (r.Tread + fin.Nosing) * fw : 0);
            if (fl.Risers >= 2) riserFaces += fl.Risers * fw;
            flights.Add(new QuantitySet("Qto_StairFlightBaseQuantities",
            [
                new("Length", length, "LENGTH"), new("NumberOfRiser", fl.Risers, "COUNT"), new("NumberOfTreads", flightTreads, "COUNT"),
                new("RiserHeight", r.RiserHeight, "LENGTH"), new("TreadLength", r.Tread, "LENGTH"),
                new("GrossVolume", Vol($"flight:{i}"), "VOLUME"), new("NetVolume", Vol($"flight:{i}"), "VOLUME"),
            ], $"flight:{i}", $"Flight {i + 1}", MaterialOf($"flight:{i}")));
        }
        // The landings and the winders, parts of the concrete as the flights are.
        foreach (var part in g.Parts.Where(p => p.Key != null && (p.Key == "winders" || p.Key.StartsWith("landing:", StringComparison.Ordinal))).GroupBy(p => p.Key!))
        {
            var v = part.Sum(p => Measure.Volume(p.Solid));
            flights.Add(new QuantitySet(part.Key == "winders" ? "Lapin_StairWinderQuantities" : "Lapin_StairLandingQuantities",
                [new("GrossVolume", v, "VOLUME"), new("NetVolume", v, "VOLUME")], part.Key, part.First().Name, MaterialOf(part.Key)));
        }
        var landingArea = r.Landings.Sum(l => Math.Abs(Polygon2.SignedArea(l.Outline)));
        var winderArea = r.Winders.Sum(x => Math.Abs(Polygon2.SignedArea(x.Outline)));
        var concrete = g.Parts.Where(p => p.Key != null && (p.Key.StartsWith("flight:", StringComparison.Ordinal) || p.Key == "winders" || p.Key == "footing" || p.Key.StartsWith("landing:", StringComparison.Ordinal))).Sum(p => Measure.Volume(p.Solid));
        if (r.Arc is { } arc) run += arc.Steps * r.Tread;
        if (r.Sketch is { } sk)
            for (var k = 0; k + 1 < sk.Walk.Length; k++) run += (sk.Walk[k + 1] - sk.Walk[k]).Length;
        // The railings as built (audit 22.11.2026): each side's lines in 3D, over the landings, round the turns and out past the ends.
        var railing = 0.0;
        foreach (var side in new[] { "left", "right" })
            foreach (var line in RailingLines(m, stair, side))
                for (var k = 0; k + 1 < line.Count; k++)
                {
                    var (d, dz) = ((line[k + 1].P - line[k].P).Length, line[k + 1].Z - line[k].Z);
                    railing += Math.Sqrt(d * d + dz * dz);
                }
        // The whole stair first (what a takeoff and the estimate read for the element), its concrete as its volume too.
        yield return new QuantitySet("Lapin_StairQuantities",
        [
            new("NumberOfRiser", r.Risers, "COUNT", "Risers"), new("RiserHeight", r.RiserHeight, "LENGTH", "Riser"), new("TreadLength", r.Tread, "LENGTH", "Tread"),
            new("Width", w, "LENGTH"), new("Height", r.Height, "LENGTH"), new("Length", run, "LENGTH", "Run in plan"),
            new("ConcreteVolume", concrete, "VOLUME", "Concrete"), new("GrossVolume", concrete, "VOLUME"), new("NetVolume", concrete, "VOLUME"),
            new("FormworkArea", soffit + r.Risers * r.RiserHeight * w + landingArea + winderArea, "AREA", "Formwork"),
            new("FinishArea", treads + landingArea + winderArea, "AREA", "Tread finish"),
            new("RailingLength", railing, "LENGTH", "Railing"),
            .. Layers(),
        ]);
        // What the finish adds when it is built so (report #213): the board sizes to make, the riser finish's area, the bedding.
        IEnumerable<Quantity> Layers()
        {
            if (fin.Nosing > 0 || fin.SetBack > 0) yield return new("TreadFinishDepth", boardDepth, "LENGTH", "Tread finish depth");
            if (fin.Nosing > 0) yield return new("NosingLength", fin.Nosing, "LENGTH", "Nosing");
            if (fin.Riser > 0)
            {
                yield return new("RiserFinishHeight", r.RiserHeight - fin.Tread, "LENGTH", "Riser finish height");
                yield return new("RiserFinishArea", riserFaces * (r.RiserHeight - fin.Tread), "AREA", "Riser finish");
            }
            if (Vol("bed") is var bedVolume && bedVolume > 0) yield return new("BeddingVolume", bedVolume, "VOLUME", "Bedding");
        }
        foreach (var x in flights) yield return x;
    }

    // ─── The opening in the floor above ─────────────────────────────────────

    /// <summary>What the stair (or ramp) asks of the floor above: the box, in plan, of everything that comes within the headroom of that floor's underside, less the floor its top flight arrives on when that lies inside the box (<see cref="WithoutArrival"/>).</summary>
    public static IReadOnlyList<Vec2>? OpeningContour(IModelView m, Entity stair)
    {
        if (TopPoint(m, stair) is not { } topAt || Spatial.StoreyOf(m, stair.Id) is not { } storey || TopStorey(m, stair, storey) is not { } top) return null;
        var slab = SlabUnder(m, top, topAt);
        var thickness = slab != null ? Slabs.Section(m, slab).Sum(s => s.To - s.From) : 0.2;
        if (stair.Class == IfcClass.Ramp) return RampBuilder.OpeningContour(m, stair, thickness);
        if (Resolve(m, stair) is not var (r, place, spec)) return null;
        var limit = r.Height - thickness - spec.Rules.Headroom;
        var pts = new List<Vec2>();
        foreach (var fl in r.Flights)
            for (var i = 1; i <= fl.Risers; i++)
                if (fl.Z0 + i * r.RiserHeight > limit)
                {
                    var l = fl.Left * (r.WidthOf(fl) / 2);
                    var u0 = (i - 1) * r.Tread; var u1 = Math.Min(i * r.Tread, r.RunOf(fl));
                    pts.AddRange([fl.Start + fl.Dir * u0 - l, fl.Start + fl.Dir * u0 + l, fl.Start + fl.Dir * u1 - l, fl.Start + fl.Dir * u1 + l]);
                }
        foreach (var ld in r.Landings) if (ld.Z > limit) pts.AddRange(ld.Outline);
        foreach (var wd in r.Winders) if (wd.Z > limit) pts.AddRange(wd.Outline);
        if (pts.Count < 3) return null;
        double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
        var local = WithoutArrival(r, x0, x1, y0, y1) ?? [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)];
        return [.. local.Select(p => place.World(p))];
    }

    /// <summary>
    /// The box round the stair's high parts without the floor one steps off onto (decision 4796): a stair whose top flight arrives
    /// inside that box (a four-flight stair, beside its own foot) keeps the floor in front of its last riser, as wide as the flight,
    /// out to the box's far side, so the opening is an L (or a U when it is notched mid-side); a split stair's two returns each keep
    /// theirs (audit 28.12.2026). Null when the arrival lies outside the box, as a straight, L, U or split stair's does by default
    /// (their openings unchanged), or the stair is not of straight flights square to its frame.
    /// </summary>
    static List<Vec2>? WithoutArrival(Resolved r, double x0, double x1, double y0, double y1)
    {
        const double eps = 1e-6;
        if (r.Arc != null || r.Sketch != null || r.Flights.Count < 2) return null;
        // What is left of the box: for each flight that reaches the top (a split stair's two returns; the last flight of any other),
        // the strips round its arrival, joined into one outline (a ring would leave a floor island: kept a box).
        var left = new List<(double X0, double Y0, double X1, double Y1)> { (x0, y0, x1, y1) };
        var any = false;
        foreach (var fl in r.Flights)
        {
            if (fl != r.Flights[^1] && Math.Abs(fl.Z0 + fl.Risers * r.RiserHeight - r.Height) > eps) continue;
            var (at, dir) = (fl.Start + fl.Dir * r.RunOf(fl), fl.Dir);
            if (Math.Abs(dir.X) > eps && Math.Abs(dir.Y) > eps) return null;
            var across = dir.Perp * (r.WidthOf(fl) / 2);
            var far = at + dir * (Math.Max(x1 - x0, y1 - y0) * 2 + 1);
            Vec2[] ends = [at - across, at + across, far - across, far + across];
            double a0 = Math.Max(x0, ends.Min(p => p.X)), a1 = Math.Min(x1, ends.Max(p => p.X));
            double b0 = Math.Max(y0, ends.Min(p => p.Y)), b1 = Math.Min(y1, ends.Max(p => p.Y));
            if (a1 - a0 < 1e-3 || b1 - b0 < 1e-3) continue;
            any = true;
            var next = new List<(double X0, double Y0, double X1, double Y1)>();
            foreach (var (u0, v0, u1, v1) in left)
            {
                double c0 = Math.Max(u0, a0), c1 = Math.Min(u1, a1), d0 = Math.Max(v0, b0), d1 = Math.Min(v1, b1);
                if (c1 - c0 < 1e-3 || d1 - d0 < 1e-3) { next.Add((u0, v0, u1, v1)); continue; }
                next.Add((u0, v0, c0, v1));
                next.Add((c1, v0, u1, v1));
                next.Add((c0, v0, c1, d0));
                next.Add((c0, d1, c1, v1));
            }
            left = next;
        }
        if (!any) return null;
        var strips = left.Where(s => s.X1 - s.X0 > 1e-3 && s.Y1 - s.Y0 > 1e-3)
            .Select(s => new OutlineUnion.Loop([new(s.X0, s.Y0), new(s.X1, s.Y0), new(s.X1, s.Y1), new(s.X0, s.Y1)], null)).ToList();
        return strips.Count > 0 && OutlineUnion.Of(strips)?.Single is { } loop && loop.Corners.Count > 4 ? loop.Corners : null;
    }

    /// <summary>Where a stair or a ramp arrives, in plan.</summary>
    static Vec2? TopPoint(IModelView m, Entity e) =>
        e.Class == IfcClass.Ramp
            ? RampBuilder.Resolve(m, e) is var (rr, rp, _) ? rp.World(rr.Top.At) : null
            : Resolve(m, e) is var (r, place, _) ? place.World(r.Top.At) : null;

    static Entity? SlabUnder(IModelView m, Entity storey, Vec2 at) =>
        m.OfClass(IfcClass.Slab).Where(s => Spatial.StoreyOf(m, s.Id)?.Id == storey.Id)
            .FirstOrDefault(s => Slabs.Contour(s) is { Count: >= 3 } c && Polygon2.Contains(c, at));

    /// <summary>The opening linked to the stair, if any: an IfcOpeningElement with <c>stairId</c>; its outline follows the stair.</summary>
    public static Entity? OpeningOf(IModelView m, string stairId) =>
        m.OfClass(IfcClass.OpeningElement).FirstOrDefault(o => o.Str("stairId") == stairId);

    /// <summary>The opening the floor above gets (or loses): made in the slab under the stair's top, unless the stair says <c>noOpening</c>; moved when the stair now ends under another slab.</summary>
    public static void EnsureOpening(ICommandContext ctx, Entity stair)
    {
        var m = ctx.Model;
        var existing = OpeningOf(m, stair.Id);
        Entity? slab = null;
        if (!stair.Bool("noOpening") && TopPoint(m, stair) is { } at && Spatial.StoreyOf(m, stair.Id) is { } storey && TopStorey(m, stair, storey) is { } top)
            slab = SlabUnder(m, top, at);
        if (slab == null || OpeningContour(m, stair) == null)
        {
            if (existing != null) ctx.Remove(existing.Id);
            return;
        }
        if (existing != null)
        {
            if (m.RelatingOf(existing.Id, IfcClass.RelVoidsElement)?.Id == slab.Id) return;
            // Now under another slab: the same opening, its GlobalId kept, voids that one instead (audit 24.12.2026, E23).
            if (m.RelationsOf(existing.Id, IfcClass.RelVoidsElement).FirstOrDefault(r => r.Related.Contains(existing.Id)) is { } voids)
            {
                if (voids.Related.Count == 1) { ctx.ReplaceRelation(voids with { Relating = slab.Id }); return; }
                ctx.Unrelate(IfcClass.RelVoidsElement, existing.Id);
            }
            ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelVoidsElement, slab.Id, [existing.Id]));
            return;
        }
        // Made again (noOpening set and cleared, the stair back under a slab): the id derived from the stair's, the same each time.
        var id = GlobalId.Derive(stair.Id, "stairOpening");
        if (m.Get(id) != null) id = ctx.NewId();
        var opening = new Entity(id, IfcClass.OpeningElement, stair.Class == IfcClass.Ramp ? "Ramp opening" : "Stair opening", new JsonObject { ["stairId"] = stair.Id }, "OPENING");
        ctx.Add(opening);
        ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelVoidsElement, slab.Id, [opening.Id]));
    }
}

/// <summary>
/// How a plan draws its storey's stairs: the symbol cut at the view's own cut plane (report #143, <see cref="StairPlan"/>),
/// in the stairs' line styles (seen under the cut, overhead over it), and what it writes on them, as the type asks
/// (<see cref="StairPlanSymbols"/>; report #46, decision 190): each step's number in a circle beside the walking line, from
/// the first riser up (the last one on what it climbs to; only those under the cut when the type says so, report #219), "UP" at
/// the foot of the arrow (in the drawing language, or the type's own word: forum topic 501), and a label by the foot with the risers, the riser and tread, and the width (a stair tag's default
/// template writes the same, its fields the stair's own: <see cref="StairFields"/>, report #218). Drawn by the engine as marks, so the plan on screen, a sheet and its PDF are one.
/// </summary>
public static class StairMarks
{
    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        if (c.Kind != "plan") yield break;
        var m = c.Model;
        var storeyId = c.View.Str("storeyId");
        var hidden = (c.View.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var graphics = VisibilityGraphics.Of(m, c.View);
        var style = Standards.TextOf(c.Book, Standards.DefaultRoomTag.TextStyle);
        // A site plan draws the stairs by their bodies, seen from above: no symbol, no cut.
        var site = SitePlans.Of(c.View) != null;
        double? cutAll = site ? null : Views.Range(m, c.View).Cut;
        var filters = c.Services?.All<IViewElementFilter>() ?? [];
        var storeyZ = (storeyId != null ? m.Get(storeyId) : null)?.Num("elevation");
        var stairs = m.OfClass(IfcClass.Stair).Where(s => !hidden.Contains(s.Id) && !graphics.Hides(s) && (
            Spatial.StoreyOf(m, s.Id)?.Id == storeyId
            || (!site && storeyZ is { } sz && StairBuilder.Resolve(m, s) is var (sr, sp, _) && sp.Z0 < sz - 1e-3 && sp.Z0 + sr.Height >= sz - 1e-3))).ToList();
        if (stairs.Count == 0) yield break;
        var pens = new StairPens(c, graphics, stairs);
        foreach (var stair in stairs)
        {
            // A view's filter (a phase) may hide it, or draw it in its colour.
            var filtered = filters.Select(f => f.For(m, c.View, stair)).FirstOrDefault(x => x != null);
            if (filtered is { Hide: true }) continue;
            if (StairBuilder.Resolve(m, stair) is not var (r, place, spec)) continue;
            bool upper = !site && storeyZ is { } uz && place.Z0 < uz - 1e-3;
            var symbols = spec.Symbols ?? new StairPlanSymbols();
            var mark = new ViewMark(stair.Id);
            Vec2 V(Vec2 local) => c.Map(place.World(local), place.Z0);
            // Within a plan region, broken at the region's own cut (decision 4123), taken where the stair starts.
            double? cut = cutAll != null ? Views.Range(m, PlanRegions.At(m, c.View, V(new Vec2(0, 0)))).Cut : null;
            var hc = cut - place.Z0;
            // A plan of a storey above (forum topic 501): the stair broken where its own storey's plan cuts it (as high over
            // its storey as this plan's cut is over this one), the flight from below that break dashed or in halftone as the
            // type says; continuous (a type saved before), the stair whole as it always was.
            var lowerStyle = spec.LowerFlightStyle;
            double? lowerCut = upper && lowerStyle != "continuous" && cut is { } cz0 && storeyZ is { } sz0 && Spatial.StoreyOf(m, stair.Id) is { } own
                ? own.Num("elevation") + (cz0 - sz0) : null;
            var plan = lowerCut is { } lc ? StairPlan.Of(r, lc - place.Z0, "dashed", symbols.Break, 3 * c.Mm) : StairPlan.Of(r, hc, symbols.AboveCut, symbols.Break, 3 * c.Mm);
            // A plan of a storey above (forum topic 594): the floor this stair climbs to hides what lies under it, so only the
            // part seen through its opening is drawn (the opening holds only what comes within the headroom, shorter than the stair).
            var covers = upper && cut is { } cc ? Covers(m, place.Z0, place.Z0 + r.Height, cc, hidden, graphics) : [];
            void Draw(IEnumerable<Vec2> local, bool closed, string layer, double w, string ink, double[]? dash)
            {
                foreach (var (pts, shut) in Uncovered([.. local.Select(p => place.World(p))], closed, covers))
                    mark.Polyline(pts.Select(p => c.Map(p, place.Z0)).ToList(), shut, layer, w, ink, dash);
            }
            if (!site)
            {
                var seen = pens.Of(stair, LineRole.Projection, filtered?.Color);
                var over = pens.Of(stair, LineRole.Overhead, filtered?.Color);
                var below = LowerFlightPen(lowerStyle, seen, over, graphics);
                foreach (var line in plan.Lines.Concat(plan.Walk))
                {
                    if (lowerCut != null)
                    {
                        // Over the lower plan's cut: this storey's part, seen; under it: the flight from below.
                        var (lw, lInk, lDash) = line.Above ? seen : below;
                        Draw(line.Points, line.Closed, line.Above ? "STAIR" : "STAIR-BELOW", lw, lInk, lDash);
                        continue;
                    }
                    var (w, ink, dash) = line.Above ? over : seen;
                    Draw(line.Points, line.Closed, line.Above ? "STAIR-OVERHEAD" : "STAIR", w, ink, dash);
                }
                foreach (var br in plan.Breaks) Draw(br, false, "STAIR", seen.Width, seen.Color, null);
            }
            var color = style.Color ?? "#000000";
            var h = Math.Max(1.8, style.Height * 0.8);
            if (symbols.Numbers)
            {
                var (radius, gap) = NumberSize(r, h * c.Mm * 0.9, c.Mm);
                var nh = radius / (c.Mm * 0.9);
                foreach (var (at, n) in NumberSpots(r, radius, gap, plan.Paths))
                {
                    // Over the cut and not drawn: no number either; drawn, numbered unless the type numbers only the steps under the cut (report #219).
                    if (!site && hc is { } top && n * r.RiserHeight > top + 1e-9
                        && (symbols.AboveCut == "hidden" || (!symbols.NumbersAboveCut && symbols.AboveCut != "whole"))) continue;
                    if (Covered(place.World(at), covers)) continue;
                    var p = V(at);
                    mark.Polyline(ViewMark.Circle(p, radius, 20), true, "STAIR-NUMBERS", Pens.Default.Hatch, color);
                    mark.Text(new PenText(p, n.ToString(System.Globalization.CultureInfo.InvariantCulture), nh, 0, "middle", "middle", false, style.Font), color);
                }
            }
            var foot = r.Foot;
            // The arrow's words (forum topic 501, post #5): the type's own, else the project's drawing language's.
            string Word(string? own, string english) => string.IsNullOrWhiteSpace(own) ? DrawingWords.Of(english, c.Book.DrawingLang) : own.Trim();
            if (symbols.Up)
            {
                if (upper && r.Flights.Count > 0)
                {
                    var topFl = r.Flights[^1];
                    var topAt = topFl.Start + topFl.Dir * (r.RunOf(topFl) + r.Tread * 0.8);
                    mark.Text(new PenText(V(topAt), Word(symbols.DownText, "DN"), h, 0, "middle", "middle", true, style.Font), color);
                }
                else if (!upper)
                    mark.Text(new PenText(V(foot.At - foot.Dir * (r.Tread * 0.8)), Word(symbols.UpText, "UP"), h, 0, "middle", "middle", true, style.Font), color);
            }
            if (symbols.Label && !upper)
            {
                // The project's stair tag type's template (report #218), by default the label it always was: risers × riser, tread, width.
                var lines = StairFields.LabelLines(m, c.Book, stair);
                var at = V(foot.At - foot.Left * (foot.Width / 2 + 0.25) - foot.Dir * 0.2);
                for (var i = 0; i < lines.Count; i++)
                    mark.Text(new PenText(at + new Vec2(0, -h * c.Mm * 1.5 * i), lines[i], h, 0, "end", "middle", i == 0, style.Font), color);
            }
            // Each railing a mark of its own (forum topic 102): its handrail's line in plan, which a click selects on its own
            // (stairId#railing:side); seen up to the cut, over it as the stair's lines are. Before the stair's own lines, so a
            // click on the railing takes the railing.
            foreach (var side in site ? [] : new[] { "left", "right" })
            {
                var rail = new ViewMark(StairBuilder.RailingId(stair.Id, side));
                var seen = pens.Of(stair, LineRole.Projection, filtered?.Color);
                var over = pens.Of(stair, LineRole.Overhead, filtered?.Color);
                foreach (var line in StairBuilder.RailingLines(m, stair, side))
                    for (var i = 0; i + 1 < line.Count; i++)
                    {
                        var (a, b) = (line[i], line[i + 1]);
                        if ((b.P - a.P).Length < 1e-6) continue;
                        // Split where the nosing line under it passes the cut.
                        var pieces = new List<(Vec2 A, Vec2 B, bool Above)>();
                        if (cut is { } cz && (a.Z - cz) * (b.Z - cz) < 0)
                        {
                            var t = (cz - a.Z) / (b.Z - a.Z);
                            var x = a.P + (b.P - a.P) * t;
                            pieces.Add((a.P, x, a.Z > cz));
                            pieces.Add((x, b.P, b.Z > cz));
                        }
                        else pieces.Add((a.P, b.P, cut is { } cz2 && Math.Max(a.Z, b.Z) > cz2 + 1e-9));
                        // A plan of a storey above: the railing under the lower plan's cut drawn as the flight from below (forum topic 501).
                        if (lowerCut is { } lcz)
                        {
                            var bel = LowerFlightPen(lowerStyle, seen, over, graphics);
                            foreach (var (pa, pb) in SplitAt(a, b, lcz))
                            {
                                var under = Math.Max(Lerp(a, b, pa), Lerp(a, b, pb)) <= lcz + 1e-9;
                                var (w, ink, dash) = under ? bel : seen;
                                foreach (var (qa, qb) in UncoveredSpans(pa, pb, covers))
                                    rail.Line(c.Map(qa, place.Z0), c.Map(qb, place.Z0), under ? "STAIR-BELOW" : "STAIR", w, ink, dash);
                            }
                            continue;
                        }
                        foreach (var (pa, pb, above) in pieces)
                        {
                            if (above && symbols.AboveCut == "hidden") continue;
                            var overhead = above && symbols.AboveCut != "whole";
                            var (w, ink, dash) = overhead ? over : seen;
                            foreach (var (qa, qb) in UncoveredSpans(pa, pb, covers))
                                rail.Line(c.Map(qa, place.Z0), c.Map(qb, place.Z0), overhead ? "STAIR-OVERHEAD" : "STAIR", w, ink, dash);
                        }
                    }
                if (rail.Lines.Count > 0) yield return rail;
            }
            if (mark.Texts.Count > 0 || mark.Lines.Count > 0) yield return mark;
        }
    }

    /// <summary>
    /// What a plan of a storey a stair climbs to from a lower one draws of it by <see cref="Marks"/> (forum topic 404): its plan
    /// lines, whole from the foot to the top, less what the floor it climbs to hides, in the model's plan coordinates; null when
    /// the plan draws none of it (a site plan, its own storey's plan, a storey it does not reach, hidden). The same stairs and the
    /// same covers as the marks, so a dimension's point snapped to a line seen there holds on the stair, as in its own plan.
    /// </summary>
    public static List<(Vec2 A, Vec2 B)>? SeenFrom(IModelView m, Entity view, Entity stair)
    {
        if (view.Str("kind") is not ("plan" or null) || SitePlans.Of(view) != null) return null;
        if (m.Get(view.Str("storeyId") ?? "") is not { Class: IfcClass.BuildingStorey } storey || Spatial.StoreyOf(m, stair.Id)?.Id == storey.Id) return null;
        var hidden = (view.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var graphics = VisibilityGraphics.Of(m, view);
        if (hidden.Contains(stair.Id) || graphics.Hides(stair)) return null;
        var sz = storey.Num("elevation");
        if (StairBuilder.Resolve(m, stair) is not var (r, place, _) || !(place.Z0 < sz - 1e-3 && place.Z0 + r.Height >= sz - 1e-3)) return null;
        var covers = Covers(m, place.Z0, place.Z0 + r.Height, Views.Range(m, view).Cut, hidden, graphics);
        var o = new List<(Vec2, Vec2)>();
        var symbol = StairPlan.Of(r, null);
        foreach (var line in symbol.Lines.Concat(symbol.Walk))
        {
            var pts = line.Points.Select(p => place.World(p)).ToList();
            for (var i = 0; i + 1 < pts.Count + (line.Closed ? 1 : 0); i++)
                o.AddRange(UncoveredSpans(pts[i], pts[(i + 1) % pts.Count], covers));
        }
        return o;
    }

    /// <summary>
    /// The floors that hide a stair from a plan above (forum topic 594): those shown whose top is over the stair's foot and no
    /// higher than the plan's cut, and that the stair climbs to (their top no lower than a quarter metre under the stair's top: a
    /// stair through two storeys stays whole on the one between). Each one's outline and its holes, even-odd, in plan.
    /// </summary>
    static List<Vec2[][]> Covers(IModelView m, double foot, double top, double cut, IReadOnlySet<string> hidden, VisibilityGraphics graphics)
    {
        var o = new List<Vec2[][]>();
        foreach (var slab in m.OfClass(IfcClass.Slab))
        {
            if (hidden.Contains(slab.Id) || graphics.Hides(slab)) continue;
            var z = Slabs.Top(m, slab);
            if (z <= foot + 0.05 || z > cut + 1e-6 || z < top - 0.25) continue;
            var outline = Slabs.Contour(slab);
            if (outline.Count < 3) continue;
            o.Add([[.. outline], .. Slabs.Holes(m, slab.Id).Select(h => h.Contour.ToArray())]);
        }
        return o;
    }

    static bool Covered(Vec2 p, List<Vec2[][]> covers) => covers.Any(rings => Polygon2.Inside(rings, p));

    /// <summary>The parts of segment a→b that no floor of <paramref name="covers"/> hides.</summary>
    static IEnumerable<(Vec2 A, Vec2 B)> UncoveredSpans(Vec2 a, Vec2 b, List<Vec2[][]> covers)
    {
        if (covers.Count == 0) { yield return (a, b); yield break; }
        var spans = new List<(double, double)>();
        foreach (var rings in covers) Polygon2.InsideIntervals(rings, a, b, 0, 1, spans);
        var d = b - a;
        foreach (var (t0, t1) in Polygon2.Outside(spans))
            if ((t1 - t0) * d.Length > 1e-6) yield return (a + d * t0, a + d * t1);
    }

    /// <summary>A polyline (in plan) less what the floors of <paramref name="covers"/> hide: itself when nothing does, else its seen pieces, open.</summary>
    static List<(List<Vec2> Points, bool Closed)> Uncovered(List<Vec2> pts, bool closed, List<Vec2[][]> covers)
    {
        if (covers.Count == 0 || pts.Count < 2) return [(pts, closed)];
        var o = new List<(List<Vec2>, bool)>();
        List<Vec2>? piece = null;
        var whole = true;
        var n = closed ? pts.Count : pts.Count - 1;
        for (var i = 0; i < n; i++)
        {
            Vec2 a = pts[i], b = pts[(i + 1) % pts.Count];
            var seen = UncoveredSpans(a, b, covers).ToList();
            if (seen.Count != 1 || (seen[0].A - a).Length > 1e-9 || (seen[0].B - b).Length > 1e-9) whole = false;
            foreach (var (sa, sb) in seen)
            {
                if (piece != null && (piece[^1] - sa).Length < 1e-9) piece.Add(sb);
                else { piece = [sa, sb]; o.Add((piece, false)); }
            }
            if (seen.Count == 0 || (seen[^1].B - b).Length > 1e-9) piece = null;
        }
        return whole ? [(pts, closed)] : o;
    }

    /// <summary>
    /// The pen of the flight from the lower storey in a plan above (forum topic 501): the seen pen dashed (the overhead pen's
    /// dash), or the seen pen in the project's halftone grey.
    /// </summary>
    static (double Width, string Color, double[]? Dash) LowerFlightPen(string style,
        (double Width, string Color, double[]? Dash) seen, (double Width, string Color, double[]? Dash) over, VisibilityGraphics graphics) => style switch
    {
        "dashed" => (seen.Width, seen.Color, over.Dash ?? [2, 1]),
        "halftone" => (seen.Width, graphics.HalftoneColor, seen.Dash),
        _ => seen,
    };

    /// <summary>A railing's segment split where its height passes <paramref name="z"/>, in plan.</summary>
    static IEnumerable<(Vec2 A, Vec2 B)> SplitAt((Vec2 P, double Z) a, (Vec2 P, double Z) b, double z)
    {
        if ((a.Z - z) * (b.Z - z) < 0)
        {
            var x = a.P + (b.P - a.P) * ((z - a.Z) / (b.Z - a.Z));
            yield return (a.P, x);
            yield return (x, b.P);
        }
        else yield return (a.P, b.P);
    }

    /// <summary>The height at a point of a railing's segment in plan (between its ends).</summary>
    static double Lerp((Vec2 P, double Z) a, (Vec2 P, double Z) b, Vec2 p)
    {
        var d = b.P - a.P;
        var t = d.Length < 1e-12 ? 0 : Math.Clamp(Vec2.Dot(p - a.P, d) / Vec2.Dot(d, d), 0, 1);
        return a.Z + (b.Z - a.Z) * t;
    }

    /// <summary>
    /// A step number's circle (m), at most <paramref name="wanted"/>, and its gap from the walking line: small enough to
    /// fit in a tread (four tenths of it) and, beside the walking line, in half the narrowest flight.
    /// </summary>
    public static (double Radius, double Gap) NumberSize(Resolved r, double wanted, double gap)
    {
        var narrowest = r.Flights.Count > 0 ? Math.Min(r.Width, r.Flights.Min(r.WidthOf)) : r.Width;
        gap = Math.Min(gap, narrowest / 10);
        var radius = Math.Min(wanted, Math.Min(0.4 * r.Tread, (narrowest / 2 - gap) / 2.1));
        return (Math.Max(radius, 0.01), gap);
    }

    /// <summary>
    /// Where each step's number goes in the stair's frame (report #143): beside the walking line, not on it, its circle a
    /// <paramref name="gap"/> clear of it: a flight's on the outer side of the turn (a straight stair's on the right going
    /// up, <see cref="StairPlan.NumbersOnLeft"/>), a spiral's or curved stair's outwards, a winder's pushed off the line on its own side.
    /// </summary>
    public static List<(Vec2 At, int Number)> NumberSpots(Resolved r, double radius, double gap, IReadOnlyList<Vec2[]> paths)
    {
        var off = radius + gap;
        var onLeft = StairPlan.NumbersOnLeft(r);
        var o = new List<(Vec2, int)>();
        foreach (var (at, n) in StepCentres(r))
        {
            Vec2 p;
            if (r.Arc is { } arc)
            {
                var radial = (at - arc.Centre).Normalized();
                p = arc.Centre + radial * (arc.Walk + off);
            }
            else if (FlightOf(r, at) is { } fl)
            {
                // A split stair's return flights: each away from the middle.
                var side = r.Spec.Shape == "split" ? (Vec2.Dot(fl.Start - r.Flights[0].Start, fl.Left) is var d && Math.Abs(d) > 1e-6 ? (d > 0 ? fl.Left : fl.Left * -1) : fl.Left * -1)
                    : onLeft ? fl.Left : fl.Left * -1;
                p = at + side * off;
            }
            else p = at;
            // Whatever it stands on, never on the walking line: pushed off it, square to it.
            foreach (var path in paths)
                for (var i = 0; i + 1 < path.Length; i++)
                {
                    var (a, b) = (path[i], path[i + 1]);
                    var ab = b - a;
                    if (ab.Length < 1e-9) continue;
                    var t = Math.Clamp(Vec2.Dot(p - a, ab) / Vec2.Dot(ab, ab), 0, 1);
                    var q = a + ab * t;
                    var away = p - q;
                    if (away.Length >= off - 1e-9) continue;
                    var dir = away.Length > 1e-9 ? away.Normalized() : ab.Normalized().Perp * -1;
                    p = q + dir * off;
                }
            o.Add((p, n));
        }
        return o;
    }

    /// <summary>The flight a point on its centre line belongs to (a tread's middle, or the last number half a tread past the top); null on winders.</summary>
    static Flight? FlightOf(Resolved r, Vec2 at)
    {
        foreach (var fl in r.Flights)
        {
            var d = at - fl.Start;
            var (u, v) = (Vec2.Dot(d, fl.Dir), Vec2.Dot(d, fl.Left));
            if (Math.Abs(v) < 1e-6 && u > -1e-9 && u <= (fl.Risers - 0.5) * r.Tread + 1e-6) return fl;
        }
        return null;
    }

    /// <summary>Where each step's number goes, in the stair's frame: the middle of its tread (a winder's or a spiral's wedge too), numbered by its height; the last riser's on what it climbs to, half a tread on (a split stair's two return flights have the same numbers).</summary>
    public static List<(Vec2 At, int Number)> StepCentres(Resolved r)
    {
        var o = new List<(Vec2, int)>();
        int N(double z) => (int)Math.Round(z / r.RiserHeight);
        if (r.Arc is { } arc)
        {
            for (var k = 0; k < arc.Steps; k++) o.Add((arc.At((arc.Angle(k) + arc.Angle(k + 1)) / 2, arc.Walk), k + 1));
            o.Add((arc.At(arc.Angle(arc.Steps) + arc.Step / 2, arc.Walk), arc.Steps + 1));
            return o;
        }
        for (var f = 0; f < r.Flights.Count; f++)
        {
            var fl = r.Flights[f];
            // Before winders the flight's last riser lands on the first winder: its number is the winder's (a U's short side too, report #109).
            var last = r.Winders.Count > 0 && f < r.Flights.Count - 1 ? fl.Risers - 1 : fl.Risers;
            for (var i = 1; i <= last; i++) o.Add((fl.Start + fl.Dir * ((i - 0.5) * r.Tread), N(fl.Z0) + i));
        }
        foreach (var wd in r.Winders) o.Add((Centroid(wd.Outline), N(wd.Z)));
        // A sketched stair's last riser's number on what it climbs to, half a tread on.
        if (r.Sketch is { } sk) { var (top, dir) = sk.Across(sk.Walk.Length - 1); o.Add((top + dir * (r.Tread / 2), r.Risers)); }
        return o;
    }

    static Vec2 Centroid(IReadOnlyList<Vec2> pts) => new(pts.Average(p => p.X), pts.Average(p => p.Y));
}

/// <summary>
/// The pens a plan draws its stairs' symbols with, as the drawing styles any element's lines (Pens): the view's element
/// and category overrides, then the project's object styles for stairs, the view's category colour and weight, a filter's
/// colour or halftone; else a seen line (0.25 mm, black) under the cut and an overhead one (dashed, grey) over it.
/// </summary>
sealed class StairPens
{
    readonly LineStyles.Resolver? styles;
    readonly CategoryGraphics? category;
    readonly VisibilityGraphics vg;

    public StairPens(ViewContext c, VisibilityGraphics vg, IEnumerable<Entity> stairs)
    {
        this.vg = vg;
        var project = Spatial.Project(c.Model);
        var graphics = GraphicsSets.Of(c.Model, c.View);
        var elements = graphics?["elements"]?.DeepClone() as JsonObject;
        foreach (var s in stairs)
            if (vg.LinesOf(s) is { } lines && !(elements?.ContainsKey(s.Id) ?? false)) (elements ??= [])[s.Id] = lines;
        styles = LineStyles.For(project?.Attrs["objectStyles"] as JsonObject, graphics?["categories"] as JsonObject, elements, LineStyles.ReadTable(project?.Attrs["penTable"]), c.Scale);
        category = CategoryGraphics.From(graphics?["categories"]?["stairs"]);
    }

    public (double Width, string Color, double[]? Dash) Of(Entity stair, string role, string? filterColor)
    {
        var styled = styles?.Invoke(role, stair.Class, stair.Id);
        var color = filterColor ?? vg.ColorOf(stair) ?? styled?.Color ?? category?.LineColor;
        if (role == LineRole.Overhead)
            return (styled?.WidthMm ?? Pens.Default.Seen * 0.7, color ?? "#888888", styled?.Dash is { Length: > 0 } od ? od : [2, 1]);
        var w = styled?.WidthMm ?? (Pens.WeightMm(category?.LineWeight) is { } mm ? Pens.SeenWeight(mm) : Pens.Default.Seen);
        return (w, color ?? "#000000", styled?.Dash is { Length: > 0 } sd ? sd : null);
    }
}
