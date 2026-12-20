using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// What a plan's drafted linework becomes in structure (docs/plan-user-extensibility.md §7.4): a beam or a strip foundation on each
/// straight piece or arc; a column or a pad footing where each circle, closed outline or short mark stands (turned with the
/// outline's longest side). Each on the plan's storey, one undo step for all.
/// </summary>
public static class LineworkConverters
{
    static readonly string[] Plan = ["plan"];

    static IReadOnlyList<TableStep> Along(IQueryContext q, Entity view, LineworkShape s, JsonObject o, string command, string what)
    {
        var storey = LineworkConversion.PlanStorey(q.Model, view);
        if (s.Kind == "circle") throw new CommandException("A circle has no straight pieces: it marks where a column goes.");
        var steps = new List<TableStep>();
        foreach (var (a, b) in s.Pieces())
        {
            if ((b - a).Length < 1e-3) continue;
            var args = new JsonObject { ["storeyId"] = storey.Id, ["x1"] = a.X, ["y1"] = a.Y, ["x2"] = b.X, ["y2"] = b.Y };
            // An arc: through its middle point.
            if (s.Kind == "arc" && s.Mid is { } mid) { args["x3"] = mid.X; args["y3"] = mid.Y; }
            if ((string?)o["typeId"] is { Length: > 0 } t) args["typeId"] = t;
            if (LineworkConversion.Num(o, "topOffset") is { } top) args["topOffset"] = top;
            steps.Add(new(command, args, $"{what} {Math.Round((b - a).Length, 3)} m on {storey.Name}"));
        }
        if (steps.Count == 0) throw new CommandException("It has no length.");
        return steps;
    }

    /// <summary>Where a shape stands and how it turns: its middle, and its longest side's angle (°, 0 to 180; 0 for a circle).</summary>
    public static (Vec2 At, double Rotation) Spot(LineworkShape s)
    {
        if (s.Kind is "circle" || s.Points.Count < 2) return (s.Middle, 0);
        var (a, b) = s.Pieces().OrderByDescending(p => (p.B - p.A).Length).First();
        var angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
        angle = ((angle % 180) + 180) % 180;
        return (s.Closed ? s.Middle : (s.Points[0] + s.Points[^1]) * 0.5, Math.Round(angle, 6));
    }

    static IReadOnlyList<TableStep> At(IQueryContext q, Entity view, LineworkShape s, JsonObject o, string command, string what)
    {
        var storey = LineworkConversion.PlanStorey(q.Model, view);
        var (at, rotation) = Spot(s);
        var args = new JsonObject { ["storeyId"] = storey.Id, ["x"] = at.X, ["y"] = at.Y };
        if (o["followShape"] is not JsonValue fv || !fv.TryGetValue<bool>(out var follow) || follow) args["rotation"] = rotation;
        if ((string?)o["typeId"] is { Length: > 0 } t) args["typeId"] = t;
        return [new(command, args, $"{what} at ({Math.Round(at.X, 3)}, {Math.Round(at.Y, 3)}) on {storey.Name}")];
    }

    /// <summary>
    /// A section's, an elevation's or a reference plane's linework as beams (decision 3783, S2): each straight piece a beam whose
    /// reference line runs between its two ends in the model (sloped when they differ in height), on the storey holding its lower
    /// end; a piece standing upright (steeper than the option allows) is left as drawn, said why.
    /// </summary>
    static IReadOnlyList<TableStep> AlongInView(IQueryContext q, Entity view, LineworkShape s, JsonObject o)
    {
        if (s.Kind == "circle" || s.Curved) throw new CommandException("A beam drawn in a section or an elevation is straight: the curve is not converted (draw it in plan).");
        var steps = new List<TableStep>();
        var steepest = LineworkConversion.Num(o, "steepest") ?? 60;
        foreach (var (a, b) in s.Pieces())
        {
            if ((b - a).Length < 1e-3) continue;
            var plane = Views.PlaneNow(q, view, (a.X + b.X) / 2) ?? throw new CommandException("The view lies on no plane.");
            var (p, r) = (plane.World(a), plane.World(b));
            var run = (r.Xy - p.Xy).Length;
            if (run < 1e-3 || Math.Atan2(Math.Abs(r.Z - p.Z), run) * 180 / Math.PI > steepest + 1e-9)
                throw new CommandException($"A piece steeper than {steepest}° is not a beam (Convert to… Columns makes it a leaning column): it is left as drawn.");
            var storey = BeamPlacing.StoreyFor(q.Model, p.Z, r.Z, null);
            var args = new JsonObject { ["storeyId"] = storey.Id, ["x1"] = p.X, ["y1"] = p.Y, ["x2"] = r.X, ["y2"] = r.Y, ["z1"] = Math.Round(p.Z, 9), ["z2"] = Math.Round(r.Z, 9) };
            if ((string?)o["typeId"] is { Length: > 0 } t) args["typeId"] = t;
            if ((string?)o["insertion"] is { Length: > 0 } ins && ins != "top") args["insertion"] = ins;
            steps.Add(new("structure.addBeam", args, $"A beam {Math.Round(run, 3)} m in plan, {Math.Round(p.Z, 3)} → {Math.Round(r.Z, 3)} m, on {storey.Name}"));
        }
        if (steps.Count == 0) throw new CommandException("It has no length.");
        return steps;
    }

    /// <summary>
    /// A section's, an elevation's or a reference plane's linework as columns (decision 3779, S3; docs/plan-slanted-members.md §4.3):
    /// each straight piece steeper than 45° a column standing on its lower end, as tall as its vertical rise, leaning towards its upper
    /// end (within <c>plumbWithin</c>, 1° by default, it stands plumb), on the storey holding its base; a flatter piece is left as
    /// drawn, said why.
    /// </summary>
    static IReadOnlyList<TableStep> ColumnsInView(IQueryContext q, Entity view, LineworkShape s, JsonObject o)
    {
        if (s.Kind == "circle" || s.Curved) throw new CommandException("A column drawn in a section or an elevation is a straight piece: the curve is not converted.");
        var steps = new List<TableStep>();
        var within = LineworkConversion.Num(o, "plumbWithin") ?? 1;
        foreach (var (a, b) in s.Pieces())
        {
            if ((b - a).Length < 1e-3) continue;
            var plane = Views.PlaneNow(q, view, (a.X + b.X) / 2) ?? throw new CommandException("The view lies on no plane.");
            var (p, r) = (plane.World(a), plane.World(b));
            if (r.Z < p.Z) (p, r) = (r, p);
            var rise = r.Z - p.Z;
            var run = (r.Xy - p.Xy).Length;
            var lean = Math.Atan2(run, rise) * 180 / Math.PI;
            if (rise < 1e-3 || lean > 45 + 1e-9)
                throw new CommandException("A piece flatter than 45° is not a column (Convert to… Beams makes it a sloped beam): it is left as drawn.");
            if (lean > ColumnLean.Max) throw new CommandException($"A column leans at most {ColumnLean.Max}°.");
            var storeys = Spatial.Storeys(q.Model).OrderBy(x => x.Num("elevation")).ToList();
            var storey = storeys.LastOrDefault(x => x.Num("elevation") <= p.Z + 1e-6) ?? storeys.FirstOrDefault() ?? throw new CommandException("The project has no storey to put the column on.");
            var args = new JsonObject { ["storeyId"] = storey.Id, ["x"] = p.X, ["y"] = p.Y, ["height"] = Math.Round(rise, 9) };
            if (Math.Abs(p.Z - storey.Num("elevation")) > 1e-9) args["baseOffset"] = Math.Round(p.Z - storey.Num("elevation"), 9);
            if (lean > within + 1e-9) { args["topX"] = r.X; args["topY"] = r.Y; }
            if ((string?)o["typeId"] is { Length: > 0 } t) args["typeId"] = t;
            steps.Add(new("structure.addColumn", args, $"A column {Math.Round(rise, 3)} m high{(lean > within + 1e-9 ? $", leaning {Math.Round(lean, 1)}°" : "")}, on {storey.Name}"));
        }
        if (steps.Count == 0) throw new CommandException("It has no length.");
        return steps;
    }

    public static readonly LineworkConverter Beams = new("beams", "Beams", "structure", "any", ["plan", "section", "elevation", "plane"],
        [new("typeId", "Beam type", "type", TypeClass: IfcClass.BeamType), new("topOffset", "Top below the level above", "length", JsonValue.Create(0.0)),
         new("insertion", "Line drawn (section, elevation)", "choice", JsonValue.Create("top"), Lapin.Structure.Beams.Insertions, ChoiceLabels: ["Top", "Centre", "Bottom"]),
         new("steepest", "Steepest piece made a beam (°)", "number", JsonValue.Create(60.0))],
        (q, v, s, o) => v.Str("kind") is "section" or "elevation" or "plane" ? AlongInView(q, v, s, o) : Along(q, v, s, o, "structure.addBeam", "A beam"),
        "A beam on each straight piece or arc; in a section or an elevation, sloped between the piece's two ends.");

    public static readonly LineworkConverter Strips = new("stripFootings", "Strip foundations", "structure", "any", Plan,
        [new("typeId", "Strip foundation type", "type", TypeClass: IfcClass.FootingType)],
        (q, v, s, o) => Along(q, v, s, o, "structure.addStripFooting", "A strip foundation"), "A strip foundation on each straight piece or arc.");

    public static readonly LineworkConverter Columns = new("columns", "Columns", "structure", "any", ["plan", "section", "elevation", "plane"],
        [new("typeId", "Column type", "type", TypeClass: IfcClass.ColumnType), new("followShape", "Turned with the shape", "bool", JsonValue.Create(true)),
         new("plumbWithin", "Plumb pieces within (°, section, elevation)", "number", JsonValue.Create(1.0))],
        (q, v, s, o) => v.Str("kind") is "section" or "elevation" or "plane" ? ColumnsInView(q, v, s, o) : At(q, v, s, o, "structure.addColumn", "A column"),
        "A column where each circle, outline or mark stands; in a section or an elevation, each steep piece a column standing on its lower end, leaning with it.");

    public static readonly LineworkConverter Pads = new("padFootings", "Pad footings", "structure", "any", Plan,
        [new("typeId", "Pad footing type", "type", TypeClass: IfcClass.FootingType), new("followShape", "Turned with the shape", "bool", JsonValue.Create(true))],
        (q, v, s, o) => At(q, v, s, o, "structure.addPadFooting", "A pad footing"), "A pad footing where each circle, outline or mark stands.");

    public static void Register(IModuleRegistry r)
    {
        foreach (var c in new[] { Beams, Strips, Columns, Pads }) r.Service<LineworkConverter>(c);
    }
}
