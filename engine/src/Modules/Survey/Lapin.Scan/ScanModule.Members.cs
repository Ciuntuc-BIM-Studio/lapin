using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Scan;

/// <summary>
/// Scan to BIM, stage S4 (docs/plan-scan-to-bim.md): columns, beams, stairs, ramps, pipes and ducts as candidates, their ghosts,
/// and their acceptance through the modules that own them, reached by the catalogue (structure: <c>addColumn</c>, <c>addBeam</c>
/// and their type commands; architecture: <c>addStair</c>, the stair configurator's; mep: <c>createSystem</c>, <c>drawRun</c>).
/// </summary>
public sealed partial class ScanModule
{
    /// <summary>What <c>scan.detect</c> looks for.</summary>
    public static readonly string[] Kinds = ["wall", "slab", "door", "window", "opening", "column", "beam", "stair", "ramp", "pipe", "duct"];

    static readonly string[] AirServices = ["supplyAir", "extractAir"];

    // ---- Detect ----

    static void AddMembers(ScanDetect.Result r, Vec3 origin, HashSet<string> kinds, int run, JsonArray candidates, List<string> links,
        Func<int, double, double, JsonObject> fit, Func<double, string?> storeyAt)
    {
        JsonArray Notes(List<string> n) => new([.. n.Select(x => (JsonNode)x)]);
        var n = 0;
        foreach (var c0 in r.Columns)
        {
            var c = c0 with { X = c0.X + origin.X, Y = c0.Y + origin.Y, Base = c0.Base + origin.Z, Top = c0.Top + origin.Z };
            var id = Held.IdOf(run, "column", ++n);
            var o = new JsonObject
            {
                ["id"] = id, ["kind"] = "column", ["shape"] = c.Round ? "round" : "rectangular", ["at"] = Arr(c.X, c.Y),
                ["width"] = Math.Round(c.Width, 4), ["depth"] = Math.Round(c.Depth, 4), ["diameter"] = c.Round ? Math.Round(c.Width, 4) : null,
                ["rotation"] = Math.Round(c.Rotation * 180 / Math.PI, 3), ["base"] = Math.Round(c.Base, 4), ["top"] = Math.Round(c.Top, 4), ["height"] = Math.Round(c.Height, 4),
                ["faces"] = c.Round ? null : c.Faces, ["arc"] = c.Round ? c.Arc : null,
                ["confidence"] = c.Confidence, ["deviation"] = fit(c.Points, c.Mean, c.P95), ["storey"] = storeyAt(c.Base), ["notes"] = Notes(c.Notes),
            };
            Held.Add(new Candidate { Id = id, Kind = "column", Column = c, Json = o, Links = links });
            candidates.Add((JsonNode)o.DeepClone());
        }
        int nb = 0, nd = 0;
        foreach (var b0 in r.Bars)
        {
            var b = b0 with { A = (b0.A.X + origin.X, b0.A.Y + origin.Y), B = (b0.B.X + origin.X, b0.B.Y + origin.Y), Bottom = b0.Bottom + origin.Z, Top = b0.Top + origin.Z };
            var kind = b.Duct ? "duct" : "beam";
            if (!kinds.Contains(kind)) continue;
            var id = Held.IdOf(run, kind, b.Duct ? ++nd : ++nb);
            var o = new JsonObject
            {
                ["id"] = id, ["kind"] = kind, ["start"] = Arr(b.A.X, b.A.Y), ["end"] = Arr(b.B.X, b.B.Y), ["length"] = Math.Round(b.Length, 4),
                ["width"] = Math.Round(b.Width, 4), [b.Duct ? "height" : "depth"] = Math.Round(b.Depth, 4), ["bottom"] = Math.Round(b.Bottom, 4), ["top"] = Math.Round(b.Top, 4),
                ["sides"] = b.Sides, ["confidence"] = b.Confidence, ["deviation"] = fit(b.Points, b.Mean, b.P95), ["storey"] = storeyAt(b.Bottom), ["notes"] = Notes(b.Notes),
            };
            Held.Add(new Candidate { Id = id, Kind = kind, Bar = b, Json = o, Links = links });
            candidates.Add((JsonNode)o.DeepClone());
        }
        n = 0;
        foreach (var p0 in r.Pipes)
        {
            var p = p0 with { P0 = (p0.P0.X + origin.X, p0.P0.Y + origin.Y, p0.P0.Z + origin.Z), P1 = (p0.P1.X + origin.X, p0.P1.Y + origin.Y, p0.P1.Z + origin.Z) };
            var id = Held.IdOf(run, "pipe", ++n);
            var o = new JsonObject
            {
                ["id"] = id, ["kind"] = "pipe", ["start"] = Arr(p.P0.X, p.P0.Y, p.P0.Z), ["end"] = Arr(p.P1.X, p.P1.Y, p.P1.Z), ["length"] = Math.Round(p.Length, 4),
                ["diameter"] = Math.Round(p.Diameter, 4), ["slope"] = p.PlanLength > 1e-6 ? Math.Round((p.P1.Z - p.P0.Z) / p.PlanLength, 4) : null, ["vertical"] = p.Vertical,
                ["arc"] = p.Arc, ["confidence"] = p.Confidence, ["deviation"] = fit(p.Points, p.Mean, p.P95), ["storey"] = storeyAt(p.P0.Z), ["notes"] = Notes(p.Notes),
            };
            Held.Add(new Candidate { Id = id, Kind = "pipe", Pipe = p, Json = o, Links = links });
            candidates.Add((JsonNode)o.DeepClone());
        }
        int ns = 0, nr = 0;
        foreach (var s0 in r.Stairs)
        {
            var kind = s0.Ramp ? "ramp" : "stair";
            if (!kinds.Contains(kind) && !kinds.Contains("stair")) continue;
            var s = s0 with { Foot = (s0.Foot.X + origin.X, s0.Foot.Y + origin.Y), Base = s0.Base + origin.Z, Top = s0.Top + origin.Z };
            var id = Held.IdOf(run, kind, s.Ramp ? ++nr : ++ns);
            var o = new JsonObject
            {
                ["id"] = id, ["kind"] = kind, ["at"] = Arr(s.Foot.X, s.Foot.Y), ["direction"] = Math.Round(Math.Atan2(s.Direction.Y, s.Direction.X) * 180 / Math.PI, 3),
                ["width"] = Math.Round(s.Width, 4), ["run"] = Math.Round(s.Run, 4), ["base"] = Math.Round(s.Base, 4), ["top"] = Math.Round(s.Top, 4), ["height"] = Math.Round(s.Height, 4),
                ["floorAtFoot"] = s.FloorAtFoot, ["floorAtTop"] = s.FloorAtTop,
                ["confidence"] = s.Confidence, ["deviation"] = fit(s.Points, s.Mean, s.P95), ["storey"] = storeyAt(s.Base), ["notes"] = Notes(s.Notes),
            };
            if (s.Ramp) o["slope"] = Math.Round(s.Slope, 4);
            else
            {
                o["risers"] = s.Risers; o["riserHeight"] = Math.Round(s.RiserHeight, 4); o["going"] = Math.Round(s.Going, 4); o["landingAtTop"] = s.LandingAtTop;
            }
            Held.Add(new Candidate { Id = id, Kind = kind, Stair = s, Json = o, Links = links });
            candidates.Add((JsonNode)o.DeepClone());
        }
    }

    // ---- Preview ----

    static JsonArray Ring(IEnumerable<(double X, double Y)> pts) => new([.. pts.Select(p => (JsonNode)Arr(p.X, p.Y))]);

    /// <summary>A rectangle in plan: its middle line from a to b, <paramref name="width"/> across.</summary>
    static List<(double X, double Y)> Band((double X, double Y) a, (double X, double Y) b, double width)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Max(1e-9, Math.Sqrt(dx * dx + dy * dy)), qx = -dy / l * width / 2, qy = dx / l * width / 2;
        return [(a.X - qx, a.Y - qy), (b.X - qx, b.Y - qy), (b.X + qx, b.Y + qy), (a.X + qx, a.Y + qy)];
    }

    /// <summary>A stage S4 candidate's geometry for the views; false when it is none.</summary>
    static bool PreviewMember(Candidate c, JsonObject o)
    {
        if (c.Column is { } col)
        {
            List<(double X, double Y)> ring;
            if (col.Round) ring = [.. Enumerable.Range(0, 24).Select(k => (col.X + col.Width / 2 * Math.Cos(k * Math.PI / 12), col.Y + col.Width / 2 * Math.Sin(k * Math.PI / 12)))];
            else
            {
                double ux = Math.Cos(col.Rotation), uy = Math.Sin(col.Rotation);
                ring = Band((col.X - ux * col.Width / 2, col.Y - uy * col.Width / 2), (col.X + ux * col.Width / 2, col.Y + uy * col.Width / 2), col.Depth);
            }
            o["outline"] = Ring(ring); o["base"] = Math.Round(col.Base, 4); o["height"] = Math.Round(col.Height, 4);
            return true;
        }
        if (c.Bar is { } bar)
        {
            o["start"] = Arr(bar.A.X, bar.A.Y); o["end"] = Arr(bar.B.X, bar.B.Y); o["thickness"] = Math.Round(bar.Width, 4);
            o["outline"] = Ring(Band(bar.A, bar.B, bar.Width)); o["base"] = Math.Round(bar.Bottom, 4); o["height"] = Math.Round(bar.Depth, 4);
            return true;
        }
        if (c.Pipe is { } p)
        {
            o["axis"] = new JsonArray(Arr(p.P0.X, p.P0.Y, p.P0.Z), Arr(p.P1.X, p.P1.Y, p.P1.Z)); o["radius"] = Math.Round(p.Diameter / 2, 4);
            var ring = p.Vertical
                ? [.. Enumerable.Range(0, 16).Select(k => (p.P0.X + p.Diameter / 2 * Math.Cos(k * Math.PI / 8), p.P0.Y + p.Diameter / 2 * Math.Sin(k * Math.PI / 8)))]
                : Band((p.P0.X, p.P0.Y), (p.P1.X, p.P1.Y), p.Diameter);
            o["outline"] = Ring(ring);
            var z0 = Math.Min(p.P0.Z, p.P1.Z) - p.Diameter / 2;
            o["base"] = Math.Round(z0, 4); o["height"] = Math.Round(Math.Max(p.P0.Z, p.P1.Z) + p.Diameter / 2 - z0, 4);
            return true;
        }
        if (c.Stair is { } s)
        {
            var (ux, uy) = s.Direction;
            var end = (s.Foot.X + ux * s.Run, s.Foot.Y + uy * s.Run);
            o["outline"] = Ring(Band(s.Foot, end, s.Width)); o["base"] = Math.Round(s.Base, 4); o["height"] = Math.Round(s.Height, 4);
            o["start"] = Arr(s.Foot.X, s.Foot.Y); o["end"] = Arr(end.Item1, end.Item2);
            if (!s.Ramp)
            {
                // Each tread at its height: from its riser to the next, the last one's to the top.
                var treads = new JsonArray();
                for (var k = 1; k < s.Risers; k++)
                {
                    var a = (s.Foot.X + ux * s.Going * (k - 1), s.Foot.Y + uy * s.Going * (k - 1));
                    var b = (s.Foot.X + ux * s.Going * k, s.Foot.Y + uy * s.Going * k);
                    treads.Add((JsonNode)new JsonObject { ["outline"] = Ring(Band(a, b, s.Width)), ["z"] = Math.Round(s.Base + s.RiserHeight * k, 4) });
                }
                o["treads"] = treads;
            }
            return true;
        }
        return false;
    }

    // ---- Accept ----

    static (string Kind, double W, double D)? SectionOf(Entity t)
    {
        if (t.Attrs["section"] is not JsonObject so) return null;
        var kind = (string?)so["kind"] ?? "rectangle";
        var w = Json.Number(so["width"]) ?? Json.Number(so["diameter"]) ?? 0;
        var d = kind == "circle" ? w : Json.Number(so["depth"]) ?? 0;
        return w > 0 && d > 0 ? (kind, w, d) : null;
    }

    static string Mm(double m) => LayerSets.Millimetres(Math.Round(m * 200) / 200);

    /// <summary>The columns, beams, stairs, ramps, pipes and ducts of a batch made, in the same undo step as the rest.</summary>
    static void AcceptMembers(ICommandContext ctx, JsonObject a, List<Candidate> cands, Func<string, JsonObject?> over, Func<double, string> storeyAt,
        double tolerance, bool createTypes, List<string> notes, List<(Candidate C, string Id, string? Type)> made)
    {
        var m = ctx.Model;
        var tol = Math.Max(tolerance, 0.005);
        double Elevation(string storey) => m.Get(storey)?.Num("elevation") ?? 0;
        string? Named(string? given, string cls, string what)
        {
            var id = given ?? ((string?)a["type"] is { } t && m.Get(t)?.Class == cls ? t : null);
            if (id != null && m.Get(id)?.Class != cls) throw new CommandException($"{id} is not {what}.");
            return id;
        }
        var columnType = Named((string?)a["columnType"], IfcClass.ColumnType, "a column type");
        var beamType = Named((string?)a["beamType"], IfcClass.BeamType, "a beam type");
        var stairType = Named((string?)a["stairType"], IfcClass.StairType, "a stair type");
        var rampType = Named((string?)a["rampType"], IfcClass.RampType, "a ramp type");
        string? pipeSystem = (string?)a["pipeSystem"], ductSystem = (string?)a["ductSystem"], anySystem = (string?)a["system"];
        string? pipeService = (string?)a["pipeService"], ductService = (string?)a["ductService"], anyService = (string?)a["service"];
        var made0 = new Dictionary<string, string>();

        // A column's or beam's type: the one given, else the project's within the tolerance (either way round), else one made, else the nearest.
        (string? Id, bool Swap) SectionType(string cls, bool round, double w, double d, string? given, string what)
        {
            (double Diff, bool Swap) Diff(Entity t)
            {
                if (SectionOf(t) is not { } sec || (sec.Kind == "circle") != round || (!round && sec.Kind != "rectangle")) return (double.MaxValue, false);
                if (round) return (Math.Abs(sec.W - w), false);
                double straight = Math.Max(Math.Abs(sec.W - w), Math.Abs(sec.D - d)), turned = Math.Max(Math.Abs(sec.W - d), Math.Abs(sec.D - w));
                // A beam's depth is its height: never turned.
                return cls == IfcClass.BeamType || straight <= turned ? (straight, false) : (turned, true);
            }
            if (given != null) return (given, Diff(m.Get(given)!).Swap);
            var near = m.OfClass(cls).Select(t => (t.Id, D: Diff(t))).Where(t => t.D.Diff < double.MaxValue).OrderBy(t => t.D.Diff).ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault();
            if (near.Id != null && near.D.Diff <= tol) return (near.Id, near.D.Swap);
            var label = round ? $"Ø{Mm(w)}" : $"{Mm(w)}×{Mm(d)}";
            if (createTypes)
            {
                var key = $"{cls}:{label}";
                if (made0.TryGetValue(key, out var have)) return (have, false);
                var name = $"Scanned {what} {label}";
                var section = round ? new JsonObject { ["kind"] = "circle", ["diameter"] = Math.Round(w * 200) / 200 }
                    : new JsonObject { ["kind"] = "rectangle", ["width"] = Math.Round(w * 200) / 200, ["depth"] = Math.Round(d * 200) / 200 };
                var id = (string?)CommandOf(ctx, cls == IfcClass.ColumnType ? "structure.createColumnType" : "structure.createBeamType", "New types")(new JsonObject { ["name"] = name, ["section"] = section })?["id"]
                    ?? throw new CommandException($"The type {name} could not be made.");
                made0[key] = id;
                notes.Add($"New type {name}: no {what} type of the project is that size.");
                return (id, false);
            }
            if (near.Id != null)
            {
                notes.Add($"No {what} type of the project is {label}: {m.Get(near.Id)?.Name} was used. Give a type, or let new types be made.");
                return (near.Id, near.D.Swap);
            }
            notes.Add($"The project has no {what} type of that shape: the default one was used. Give a type, or let new types be made.");
            return (null, false);
        }

        var addColumn = cands.Any(c => c.Column != null) ? CommandOf(ctx, "structure.addColumn", "Columns") : null;
        foreach (var c in cands.Where(c => c.Column != null))
        {
            var col = c.Column!;
            var ov = over(c.Id);
            var bas = Json.Number(ov?["base"]) ?? col.Base;
            var top = Json.Number(ov?["top"]) ?? col.Top;
            if (!(top - bas > 0.1)) throw new CommandException($"{c.Id}: its top is not over its base.");
            var (type, swap) = SectionType(IfcClass.ColumnType, col.Round, col.Width, col.Depth, (string?)ov?["type"] ?? columnType, "column");
            var storey = storeyAt(bas);
            var rotation = col.Round ? 0 : col.Rotation * 180 / Math.PI + (swap ? 90 : 0);
            var args = new JsonObject
            {
                ["storeyId"] = storey, ["x"] = Math.Round(col.X, 6), ["y"] = Math.Round(col.Y, 6), ["rotation"] = Math.Round(rotation, 6),
                ["baseOffset"] = Math.Round(bas - Elevation(storey), 6),
            };
            if (type != null) args["typeId"] = type;
            string id;
            try { id = (string?)addColumn!(args)?["id"] ?? throw new CommandException("no id"); }
            catch (CommandException err) { throw new CommandException($"{c.Id}: the column could not be made ({err.Message})."); }
            // As tall as scanned, whatever the storey's height.
            var e = ctx.Model.Get(id)!;
            var attrs = e.CloneAttrs();
            attrs["height"] = Math.Round(top - bas, 6);
            ctx.Replace(e.With(attrs: attrs));
            made.Add((c, id, Types.Of(ctx.Model, id, IfcClass.ColumnType)?.Id));
        }

        var addBeam = cands.Any(c => c.Bar is { Duct: false }) ? CommandOf(ctx, "structure.addBeam", "Beams") : null;
        foreach (var c in cands.Where(c => c.Bar is { Duct: false }))
        {
            var bar = c.Bar!;
            var ov = over(c.Id);
            var bottom = Json.Number(ov?["base"]) ?? bar.Bottom;
            var top = Json.Number(ov?["top"]) ?? bar.Top;
            if (!(top - bottom > 0.05)) throw new CommandException($"{c.Id}: its top is not over its underside.");
            var (type, _) = SectionType(IfcClass.BeamType, false, bar.Width, top - bottom, (string?)ov?["type"] ?? beamType, "beam");
            var storey = storeyAt(bottom);
            var se = m.Get(storey)!;
            var args = new JsonObject
            {
                ["storeyId"] = storey, ["x1"] = Math.Round(bar.A.X, 6), ["y1"] = Math.Round(bar.A.Y, 6), ["x2"] = Math.Round(bar.B.X, 6), ["y2"] = Math.Round(bar.B.Y, 6),
                // Its top where scanned: the structure module puts a beam's top at its storey's top plus this.
                ["topOffset"] = Math.Round(top - (se.Num("elevation") + se.Num("height", 3)), 6),
            };
            if (type != null) args["typeId"] = type;
            string id;
            try { id = (string?)addBeam!(args)?["id"] ?? throw new CommandException("no id"); }
            catch (CommandException err) { throw new CommandException($"{c.Id}: the beam could not be made ({err.Message})."); }
            made.Add((c, id, Types.Of(ctx.Model, id, IfcClass.BeamType)?.Id));
        }

        // Stairs and ramps through the stair configurator's command: the type given, else the project's straight one, else the library's.
        string StairTypeFor(bool ramp, string? given)
        {
            if (given != null) return given;
            var cls = ramp ? IfcClass.RampType : IfcClass.StairType;
            var own = m.OfClass(cls).Where(t => t.Attrs["spec"] is JsonObject sp && Json.Number(sp["rise"]) == null
                && ((string?)sp["shape"] == "straight" || (ramp && (string?)sp["shape"] == "straight-landing"))).OrderBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault();
            if (own != null) return own.Id;
            var key = ramp ? "ramp" : "concrete";
            if (made0.TryGetValue($"library:{key}", out var have)) return have;
            var id = (string?)CommandOf(ctx, "architecture.stairTypeFromLibrary", ramp ? "Ramps" : "Stairs")(new JsonObject { ["key"] = key })?["id"] ?? throw new CommandException("The stair type could not be made.");
            made0[$"library:{key}"] = id;
            notes.Add($"The project has no straight {(ramp ? "ramp" : "stair")} type: Lapin's {m.Get(id)?.Name ?? key} was used. Change it in the stair configurator.");
            return id;
        }
        var addStair = cands.Any(c => c.Stair != null) ? CommandOf(ctx, "architecture.addStair", "Stairs and ramps") : null;
        foreach (var c in cands.Where(c => c.Stair != null))
        {
            var s = c.Stair!;
            var ov = over(c.Id);
            var bas = Json.Number(ov?["base"]) ?? s.Base;
            var top = Json.Number(ov?["top"]) ?? s.Top;
            if (!(top - bas > 0.05)) throw new CommandException($"{c.Id}: its top is not over its base.");
            var typeId = (string?)ov?["type"] ?? (s.Ramp ? rampType : stairType);
            if (typeId != null && m.Get(typeId)?.Class != (s.Ramp ? IfcClass.RampType : IfcClass.StairType)) throw new CommandException($"{typeId} is not a {(s.Ramp ? "ramp" : "stair")} type.");
            var type = StairTypeFor(s.Ramp, typeId);
            var storey = storeyAt(bas);
            var args = new JsonObject
            {
                ["storeyId"] = storey, ["typeId"] = type, ["x"] = Math.Round(s.Foot.X, 6), ["y"] = Math.Round(s.Foot.Y, 6),
                ["x2"] = Math.Round(s.Foot.X + s.Direction.X, 6), ["y2"] = Math.Round(s.Foot.Y + s.Direction.Y, 6),
                ["width"] = Math.Round(Math.Clamp(s.Width, 0.5, 5), 4), ["baseOffset"] = Math.Round(bas - Elevation(storey), 6),
            };
            if (s.Ramp) args["slope"] = Math.Round(Math.Clamp((top - bas) / Math.Max(0.1, s.Run), 0.005, 0.5), 5);
            else
            {
                args["risers"] = Math.Clamp(s.Risers, 1, 60);
                args["tread"] = Math.Round(Math.Clamp(s.Going, 0.2, 0.5), 4);
                if (s.Going is < 0.2 or > 0.5) notes.Add($"{c.Id}: its going ({Mm(s.Going)} mm) is outside what a stair takes (200–500 mm): set to the nearest.");
            }
            // To the storey whose level its top reaches (its opening cut there), else a rise of its own.
            var upper = Bands(m).Select(b => b.Storey).FirstOrDefault(st => st.Id != storey && Math.Abs(st.Num("elevation") - top) <= 0.05);
            if (upper != null) { args["topStoreyId"] = upper.Id; args["topOffset"] = Math.Round(top - upper.Num("elevation"), 6); }
            else args["rise"] = Math.Round(top - bas, 6);
            string id;
            try { id = (string?)addStair!(args)?["id"] ?? throw new CommandException("no id"); }
            catch (CommandException err) { throw new CommandException($"{c.Id}: the {(s.Ramp ? "ramp" : "stair")} could not be made ({err.Message})."); }
            made.Add((c, id, type));
        }

        // Pipes and ducts: runs of the system the person names, or of one made of the service given; never a service guessed.
        var pipes = cands.Where(c => c.Pipe != null || c.Bar is { Duct: true }).ToList();
        if (pipes.Count == 0) return;
        var drawRun = CommandOf(ctx, "mep.drawRun", "Pipes and ducts");
        var systems = new Dictionary<string, string>();
        string SystemFor(Candidate c, bool duct)
        {
            var named = (string?)over(c.Id)?["system"] ?? (duct ? ductSystem : pipeSystem) ?? anySystem;
            if (named != null)
            {
                if (m.Get(named) is not { Class: "IfcDistributionSystem" }) throw new CommandException($"{named} is not a system of the project.");
                return named;
            }
            var service = (duct ? ductService : pipeService) ?? anyService;
            if (service == null)
                throw new CommandException($"{pipes.Count} pipe{(pipes.Count == 1 ? "" : "s")} or duct{(pipes.Count == 1 ? "" : "s")} need a system: give system (one of the project's), or service (a new system is made for them).");
            var key = $"{service}:{duct}";
            if (systems.TryGetValue(key, out var have)) return have;
            var id = (string?)CommandOf(ctx, "mep.createSystem", "Pipes and ducts")(new JsonObject { ["service"] = service, ["name"] = duct ? "Scanned ducts" : "Scanned pipes" })?["id"]
                ?? throw new CommandException("The system could not be made.");
            systems[key] = id;
            notes.Add($"New system {(duct ? "Scanned ducts" : "Scanned pipes")} ({service}).");
            return id;
        }
        foreach (var c in pipes)
        {
            var duct = c.Bar != null;
            var system = SystemFor(c, duct);
            var service = m.Get(system)?.Str("service") ?? "";
            if (duct && !AirServices.Contains(service)) throw new CommandException($"{c.Id}: a rectangular duct goes in an air system (supply or extract air), not {service}.");
            JsonObject args;
            if (duct)
            {
                var bar = c.Bar!;
                var storey = storeyAt(bar.Bottom);
                args = new JsonObject
                {
                    ["systemId"] = system, ["storeyId"] = storey,
                    ["points"] = new JsonArray(new JsonArray(Math.Round(bar.A.X, 6), Math.Round(bar.A.Y, 6)), new JsonArray(Math.Round(bar.B.X, 6), Math.Round(bar.B.Y, 6))),
                    ["elevation"] = Math.Round((bar.Bottom + bar.Top) / 2 - Elevation(storey), 6), ["size"] = Math.Round(bar.Width, 4), ["height"] = Math.Round(bar.Depth, 4),
                };
            }
            else
            {
                var p = c.Pipe!;
                if (p.Vertical) throw new CommandException($"{c.Id}: a vertical pipe (a riser) is not drawn as a run from the scan yet: leave it out, or draw it by hand.");
                var storey = storeyAt(p.P0.Z);
                var el = Elevation(storey);
                args = new JsonObject
                {
                    ["systemId"] = system, ["storeyId"] = storey,
                    ["points"] = new JsonArray(new JsonArray(Math.Round(p.P0.X, 6), Math.Round(p.P0.Y, 6)), new JsonArray(Math.Round(p.P1.X, 6), Math.Round(p.P1.Y, 6))),
                    ["elevation"] = Math.Round(p.P0.Z - el, 6), ["size"] = Math.Round(p.Diameter, 4),
                };
                // A pipe that falls (a drain): each end at its own level.
                if (Math.Abs(p.P1.Z - p.P0.Z) > 0.005) args["levels"] = new JsonArray(Math.Round(p.P0.Z - el, 6), Math.Round(p.P1.Z - el, 6));
            }
            string id;
            try { id = (string?)drawRun(args)?["id"] ?? throw new CommandException("no id"); }
            catch (CommandException err) { throw new CommandException($"{c.Id}: the {(duct ? "duct" : "pipe")} could not be made ({err.Message})."); }
            made.Add((c, id, system));
        }
    }
}
