using System.Text.Json.Nodes;
using Lapin.Drawing.Import;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>The Site tab's imports in real coordinates (docs/plan-urban.md, stage 1): survey points from DXF, GeoJSON, CityJSON, an orthophoto.</summary>
public static class GeoImportCommands
{
    static string Storey(ICommandContext ctx, JsonObject a) =>
        (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");

    static string Text(JsonObject a, string what)
    {
        if ((string?)a["text"] is { Length: > 0 } t) return t;
        if ((string?)a["data"] is { Length: > 0 } d) return DxfReader.Decode(Convert.FromBase64String(d));
        throw new CommandException($"Which {what} file?");
    }

    /// <summary>An RW5 job's text (text, or data in base64), refused when it holds no stored point.</summary>
    static string Rw5Text(JsonObject a)
    {
        var t = (string?)a["text"] is { Length: > 0 } x ? x : (string?)a["data"] is { Length: > 0 } d ? Base64Text(d) : throw new CommandException("Which RW5 file?");
        if (!Rw5.Is(t)) throw new CommandException("The file is not an RW5 job with stored points (GS or SP records).");
        return t;
    }

    /// <summary>Data in base64 as UTF-8 text; data that is not base64 is refused with a plain message.</summary>
    static string Base64Text(string d)
    {
        try { return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(d)); }
        catch (FormatException) { throw new CommandException("The file is not an RW5 job with stored points (GS or SP records)."); }
    }

    /// <summary>
    /// What each point of a job is (issue #293, step 2): in the surface (Taken), drawn beside it (Features), or left out by its code
    /// (ByCode: how many) or by its precision (BySigma: their names; maxSigmaZ, m, the surface's alone). A code's use is the import's
    /// own (codes: those of the surface, the rest left out; or uses: {code: ground | feature | ignore}), else the project's table's
    /// (<see cref="SurveyCodes"/>), else ground: the codes nobody has said anything of are in Unlisted. The points of lines go by
    /// their lines (<see cref="LineImport"/>), those of the ones that hold the surface after the ground's own.
    /// </summary>
    sealed record Rw5Split(List<Rw5.Point> Taken, List<Rw5.Point> Features, int ByCode, JsonArray BySigma, List<string> Unlisted, LineImport Lines);

    /// <summary>The precision limit (maxSigmaZ): a length above 0 (m); none: every shot. A value that does not read is refused, not ignored.</summary>
    static double? MaxSigmaZ(JsonObject a) => a["maxSigmaZ"] is null ? null
        : Json.Number(a["maxSigmaZ"]) is { } ms && ms > 0 ? ms : throw new CommandException("The precision limit (maxSigmaZ) is a length above 0 m.");

    /// <summary>
    /// The geoid's height over the ellipsoid where the job is (undulation, m), taken off every height: an ellipsoidal one becomes
    /// orthometric. It is typed by the user, never guessed, and the coordinates stay as they are. Null: the heights as surveyed.
    /// </summary>
    static double? UndulationOf(Rw5.Job job, JsonObject a)
    {
        if (a["undulation"] is null) return null;
        // The geoid lies between 107 m under the ellipsoid and 86 m over it.
        if (Json.Number(a["undulation"]) is not { } n || Math.Abs(n) > 120) throw new CommandException("The undulation is the geoid's height over the ellipsoid, between -120 and 120 m.");
        if (job.Geoid == true) throw new CommandException("The job's heights come from a geoid model already: no undulation is taken off them.");
        return n;
    }

    static Rw5Split Rw5Points(IModelView m, Rw5.Job job, JsonObject a)
    {
        // codes: a list of the codes to take (text; "" for points without one); anything else is refused, never read as "all".
        HashSet<string>? codes = a["codes"] switch
        {
            null => null,
            JsonArray arr => arr.Select(x => x is JsonValue v && v.TryGetValue<string>(out var c) ? c : throw new CommandException("The codes to take are a list of texts.")).ToHashSet(StringComparer.Ordinal),
            _ => throw new CommandException("The codes to take are a list of texts."),
        };
        var uses = Rw5Uses(a);
        if (codes != null && uses != null) throw new CommandException("Give the codes to take, or each code's use, not both.");
        var maxSigmaZ = MaxSigmaZ(a);
        var lines = LineImport.Of(m, job, a, maxSigmaZ);
        var table = SurveyCodes.Of(m);
        var own = uses?.ToDictionary(x => x.Code, x => x.Use, SurveyCodes.Same);
        var byCode = lines.LeftOut;
        var o = new Rw5Split([], [], 0, [.. lines.BySigma.Select(x => (JsonNode)x)], [], lines);
        foreach (var p in lines.Points)
        {
            if (lines.Taken.Contains(p.Name)) continue;
            var code = p.Code.Trim();
            string use;
            if (codes != null) use = codes.Contains(p.Code) ? SurveyCodes.Ground : SurveyCodes.Ignore;
            else if (own != null && own.TryGetValue(code, out var said)) use = said;
            else if (SurveyCodes.UseOf(table, code) is { } kept) use = kept;
            else
            {
                use = SurveyCodes.Ground;
                if (!o.Unlisted.Contains(code, SurveyCodes.Same)) o.Unlisted.Add(code);
            }
            if (use == SurveyCodes.Feature) { o.Features.Add(p); continue; }
            if (use == SurveyCodes.Ignore) { byCode++; continue; }
            if (maxSigmaZ is { } lim && p.SigmaZ is { } sz && sz > lim) { o.BySigma.Add((JsonNode)p.Name); continue; }
            o.Taken.Add(p);
        }
        o.Features.AddRange(lines.Singles);
        var by = lines.Points.ToDictionary(p => p.Name, StringComparer.Ordinal);
        o.Taken.AddRange(lines.Lines.Where(l => l.Surface).SelectMany(l => l.Line.Shots).Select(s => by[s.Point]));
        return o with { ByCode = byCode };
    }

    /// <summary>An import's own use of each code (uses: {code: ground | feature | ignore}); null when it gives none.</summary>
    static List<(string Code, string Use)>? Rw5Uses(JsonObject a) => a["uses"] switch
    {
        null => null,
        JsonObject o => SurveyCodes.Read(new JsonArray([.. o.Select(x => (JsonNode)new JsonObject { ["code"] = x.Key, ["use"] = x.Value?.DeepClone() })])),
        _ => throw new CommandException("Each code's use is {code: ground, feature or ignore}."),
    };

    /// <summary>
    /// Where a job's points are: its grid's system when known (Grid), the one they are placed in (Crs; null: local coordinates),
    /// whether that is from their raw GPS positions, and their coordinates in it.
    /// </summary>
    static (string? Grid, string? Crs, bool FromGps, List<(double X, double Y)> Where) Rw5Where(Rw5.Job job, List<Rw5.Point> taken, JsonObject a)
    {
        // Georeferenced or in local coordinates ("map" / "local"): asked when the job can be both, else as the job is. What
        // instrument measured it does not say: only what the file holds does. A system is never guessed from the numbers.
        var placement = (string?)a["placement"];
        if (placement is not (null or "map" or "local")) throw new CommandException("The placement is map or local.");
        var asked = (string?)a["crs"] is { Length: > 0 } c0 ? c0 : null;
        if (asked != null && GeoRef.Get(asked) == null) throw new CommandException($"The coordinate system {asked} is not one Lapin knows.");
        var grid = asked ?? (GeoRef.Get(job.Crs) != null ? job.Crs : null);
        var crs = placement == "local" ? null : grid;
        // A job on a local grid whose points all have their raw GPS position: placed from those, the heights the file's own.
        var fromGps = placement == "map" && grid == null;
        if (fromGps && (job.MapCrs == null || GeoRef.Get(job.MapCrs) == null))
            throw new CommandException("The job names no known coordinate system and its points have no GPS positions: it can only be in local coordinates.");
        if (fromGps) crs = job.MapCrs;
        var where = taken.Select(p => { if (!fromGps) return (X: p.E, Y: p.N); var g = p.Gps!.Value; return GeoRef.FromWgs84(crs!, g.Lon, g.Lat); }).ToList();
        return (grid, crs, fromGps, where);
    }

    /// <summary>
    /// The check of the other georeferenced imports (<see cref="GeoChecks.Assess"/>) for a job's points. One placed in a system goes
    /// through it as it is. One in local coordinates is never given a system guessed from its numbers: map-sized ones are read as the
    /// project's own when it is on the map, so there it says how far they land, and "unknown" when nobody has said they are local.
    /// </summary>
    static GeoCheck Rw5Check(IModelView m, string? crs, List<(double X, double Y)> where, bool saidLocal)
    {
        if (crs != null) return GeoImport.Assess(m, crs, where);
        var project = Location.Crs(m);
        if (where.Count == 0 || !GeoRef.LooksLikeMap(where) || !GeoRef.Georeferenced(m) || Location.Survey(m) is not { } sv)
            return new("local", null, null, project, GeoRef.Georeferenced(m), null);
        var km = (GeoRef.ToPlan(m, where.Average(p => p.X), where.Average(p => p.Y)) - sv.At).Length / 1000;
        return new(km > GeoImport.FarKm ? "inconsistent" : project != null && !saidLocal ? "unknown" : "ok", null, project, project, true, km);
    }

    /// <summary>The surveyed elevation of ±0.00: the one given, else the first terrain's, else the lowest height rounded down to the metre.</summary>
    static double Datum(ICommandContext ctx, JsonObject a, IEnumerable<double> zs) =>
        Json.Number(a["datum"]) ?? ctx.Model.OfClass(IfcClass.GeographicElement).FirstOrDefault(Terrains.IsTerrain)?.NumOrNull("datum")
        ?? (zs.Any() ? Math.Floor(zs.Min()) : 0);

    /// <summary>The elevation grid an importDem call gives: a GeoTIFF (data), an Esri ASCII grid (asc, with its prj), or a height grid.</summary>
    static ElevationGrid DemGrid(JsonObject a)
    {
        ElevationGrid grid;
        if ((string?)a["asc"] is { Length: > 0 } asc)
        {
            try { return AscGrid.Read(asc, AscGrid.CrsOfPrj((string?)a["prj"])); }
            catch (FormatException e) { throw new CommandException(e.Message); }
        }

        if ((string?)a["data"] is { Length: > 0 } b64)
        {
            var bytes = Convert.FromBase64String(b64);
            var wf = (string?)a["worldFile"] is { Length: > 0 } wft ? Orthophotos.WorldFile(wft) : null;
            grid = GeoTiff.ReadDem(bytes, wf);
        }
        else
        {
            var w = (int)(Json.Number(a["width"]) ?? 0);
            var h = (int)(Json.Number(a["height"]) ?? 0);
            if (w < 2 || h < 2) throw new CommandException("Give a GeoTIFF file or an elevation grid (width × height ≥ 2×2).");
            var heights = ReadHeights(a, w * h);
            double[] transform;
            if (a["corners"] is JsonArray cs && cs.Count == 4)
            {
                var corners = cs.Select(x => x is JsonArray p && p.Count >= 2 ? (Json.Number(p[0]) ?? 0, Json.Number(p[1]) ?? 0) : (0.0, 0.0)).ToArray();
                transform = ElevationGrid.TransformFromCorners(corners, w, h);
            }
            else if ((string?)a["worldFile"] is { Length: > 0 } wft && Orthophotos.WorldFile(wft) is { } wf)
                transform = wf;
            else
                throw new CommandException("Give the grid's four corners or a world file.");
            grid = new ElevationGrid(w, h, heights, transform, (string?)a["crs"]);
        }
        return grid;
    }

    /// <summary>
    /// A file's coordinates and the system it names, as the import of that kind reads them (for <c>civil.geoCheck</c>, forum
    /// topic 645): dxfPoints (data or text, layers), geoJson and cityJson (text), orthophoto (data and worldFile, or corners),
    /// dem (data, asc or a height grid).
    /// </summary>
    static (string? Crs, List<(double X, double Y)> Sample) GeoSample(IModelView m, JsonObject a)
    {
        switch ((string?)a["kind"])
        {
            case "dxfPoints":
            {
                var layers = (a["layers"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet();
                var raw = GeoImport.DxfSurvey(DxfReader.Read(Text(a, "DXF")), layers, a["contours"] is not JsonValue cv || !cv.TryGetValue<bool>(out var c) || c);
                return (null, raw.Select(p => (p.X, p.Y)).Take(1000).ToList());
            }
            case "geoJson":
            {
                var (features, fileCrs) = GeoImport.GeoJson(Text(a, "GeoJSON"));
                return (fileCrs, features.SelectMany(f => f.Rings.SelectMany(rg => rg)).Select(p => (p.X, p.Y)).Take(1000).ToList());
            }
            case "cityJson":
            {
                var (buildings, fileCrs) = GeoImport.CityJson(Text(a, "CityJSON"));
                return (fileCrs, buildings.SelectMany(b => b.Surfaces.SelectMany(s => s.Outer)).Select(p => (p.X, p.Y)).Take(1000).ToList());
            }
            case "orthophoto":
            {
                if (a["corners"] is JsonArray cs && cs.Count == 4)
                    return (null, cs.Select(x => x is JsonArray p && p.Count >= 2 ? (Json.Number(p[0]) ?? 0, Json.Number(p[1]) ?? 0) : (0.0, 0.0)).ToList());
                var bytes = Convert.FromBase64String((string?)a["data"] ?? "");
                var wf = (string?)a["worldFile"] is { Length: > 0 } wft ? Orthophotos.WorldFile(wft) : null;
                if (GeoTiff.IsTiff(bytes)) { var rgb = GeoTiff.ReadOrthophoto(bytes, wf); return (rgb.Crs, rgb.MapCorners.ToList()); }
                if (wf == null) throw new CommandException("Give the image's world file (.jgw, .pgw, .wld) or its four corners.");
                var size = Orthophotos.PixelSize(bytes) ?? throw new CommandException("The image's size cannot be read.");
                return (null, Orthophotos.MapCorners(wf, size.W, size.H).ToList());
            }
            case "dem":
            {
                var grid = DemGrid(a);
                return (grid.Crs, grid.SampleMapCoords());
            }
            default: throw new CommandException("Which kind of file: dxfPoints, geoJson, cityJson, orthophoto, dem or rw5?");
        }
    }

    public static void Register(IModuleRegistry r)
    {
        // What a georeferenced file's coordinates would be read in before it is imported (forum topic 645): the system it or
        // the caller names, else the project's, else what the numbers suggest; whether they land near the project. The
        // interface asks the user to confirm or choose the system when it is unknown or does not fit (GeoImport.Assess).
        r.Query("geoCheck", (q, a) =>
        {
            // A GNSS job says where its points are by itself (kind rw5, with the import's codes, maxSigmaZ, placement and crs).
            if ((string?)a["kind"] == "rw5")
            {
                var job = Rw5.Read(Rw5Text(a));
                var taken = Rw5Points(q.Model, job, a).Taken;
                var (_, crs, _, where) = Rw5Where(job, taken, a);
                var rw = Rw5Check(q.Model, crs, where, (string?)a["placement"] == "local").ToJson();
                rw["points"] = taken.Count;
                return rw;
            }
            var (fileCrs, sample) = GeoSample(q.Model, a);
            var o = GeoImport.Assess(q.Model, (string?)a["crs"] ?? fileCrs, sample).ToJson();
            o["points"] = sample.Count;
            return o;
        });

        SurveyCodes.Register(r);
        SurveyPoints.Register(r);

        r.Class(new(SiteFeatures.Class, "Site feature",
        [
            new("kind", "Kind", "choice", Choices: SiteFeatures.Kinds), new("source", "From", "text", ReadOnly: true),
        ], "#6b4e2e"));
        r.Geometry(SiteFeatures.Class, SiteFeatures.Geometry);
        r.Quantities(SiteFeatures.Class, SiteFeatures.Quantities);
        r.Service<IElementPlacement>(new SiteFeatures.Placement());
        Generator.SymbolicInPlan.Add(SiteFeatures.Class);

        r.Class(new(Orthophotos.Class, "Orthophoto", [new("opacity", "Opacity", "number", Min: 0.05, Max: 1)], "#888888"));
        r.Geometry(Orthophotos.Class, Orthophotos.Geometry);

        // Survey points from a DXF drawing (POINTs, blocks at a height, heights written beside points, contours): a terrain, or more points on one.
        r.Command("importDxfPoints", "Terrain from DXF", (ctx, a) =>
        {
            var doc = DxfReader.Read(Text(a, "DXF"));
            var layers = (a["layers"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet();
            var raw = GeoImport.DxfSurvey(doc, layers, a["contours"] is not JsonValue cv || !cv.TryGetValue<bool>(out var c) || c);
            if (raw.Count < 3) throw new CommandException($"The drawing has {raw.Count} surveyed point(s) with a height: a terrain needs three.");
            var sample = raw.Select(p => (p.X, p.Y)).ToList();
            // Map-sized numbers in a system Lapin does not know (a DXF names none): kept as they are, and said.
            var unknown = GeoRef.Get((string?)a["crs"]) == null && GeoRef.LooksLikeMap(sample) && GeoImport.Guess(sample) == null && Location.Crs(ctx.Model) == null;
            var place = GeoImport.Placer(ctx, (string?)a["crs"], sample, GeoImport.Confirmed(a));
            var pts = raw.Select(p => { var q = place(p.X, p.Y); return new Vec3(q.X, q.Y, p.Z); }).ToList();
            var result = Terrain(ctx, a, pts, (string?)a["name"] ?? "Terrain from DXF");
            if (Location.Crs(ctx.Model) is { } system) result["crs"] = system;
            if (unknown) result["unknownSystem"] = true;
            return result;
        });

        // The layers of a DXF drawing with how many surveyed points each holds (to choose from before importing).
        r.Query("dxfPointLayers", (q, a) =>
        {
            var doc = DxfReader.Read(Text(a, "DXF"));
            return new JsonArray([.. GeoImport.DxfSurveyLayers(doc).Select(x => (JsonNode)new JsonObject { ["layer"] = x.Layer, ["points"] = x.Points })]);
        });

        // A GNSS controller's job in RW5 (issue #293): its stored points in the system its header names, the codes chosen
        // (codes, or uses and the project's table of survey codes) and the shots precise enough (maxSigmaZ, m) in the surface; a
        // feature's points are drawn beside it, the others counted, not taken.
        r.Command("importRw5", "Terrain from GNSS job", (ctx, a) =>
        {
            var job = Rw5.Read(Rw5Text(a));
            var undulation = UndulationOf(job, a);
            if (undulation is { } geoid) job = job with { Points = [.. job.Points.Select(p => p with { Z = p.Z - geoid })] };
            var split = Rw5Points(ctx.Model, job, a);
            var taken = split.Taken;
            if (taken.Count < 3) throw new CommandException($"{taken.Count} point(s) of the job are left for the surface: a terrain needs three.");
            // The shots the precision limit leaves out are kept in the survey's table, turned off; one of a line with its line, and only
            // when that line holds the surface (a top only drawn, or a line in doubt, is no ground).
            var poor = split.BySigma.Select(x => (string)x!).ToHashSet(StringComparer.Ordinal);
            var holding = split.Lines.Lines.Where(l => l.Surface).Select(l => l.Line.Label).ToHashSet(StringComparer.Ordinal);
            var lineOf = split.Lines.All.SelectMany(l => l.Shots.Select(s => (s.Point, l.Label))).GroupBy(x => x.Point, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Label, StringComparer.Ordinal);
            var ofLines = split.Lines.BySigma.ToHashSet(StringComparer.Ordinal);
            var off = split.Lines.Points.Where(p => poor.Contains(p.Name) && (!ofLines.Contains(p.Name) || holding.Contains(lineOf[p.Name]))).ToList();
            // The surface's points first: the first of them anchors a project with no place, and they alone are checked against it.
            var (grid, crs, fromGps, all) = Rw5Where(job, [.. taken, .. split.Features, .. split.Lines.Drawn, .. off], a);
            var where = all.Take(taken.Count).ToList();
            // Map-sized local numbers in a georeferenced project are read as that project's own coordinates: said.
            var asProject = crs == null && GeoRef.LooksLikeMap(where) && GeoRef.Georeferenced(ctx.Model);
            // Such numbers in a project with no place on the map give it one: its survey point, on the first point. Said too.
            var anchors = crs == null && GeoRef.LooksLikeMap(where) && !GeoRef.Georeferenced(ctx.Model);
            // A surface that keeps its file's triangles does not cover points added to it: the survey is a terrain of its own there.
            if ((string?)a["terrainId"] is { } onto && ctx.Model.Get(onto) is { } t1 && Terrains.IsTerrain(t1) && Terrains.FacesOf(t1).Count > 0)
                throw new CommandException(KeepsTriangles);
            // Far from the project's survey point: refused until the user has checked it, as the other imports are (forum topic 645).
            var check = Rw5Check(ctx.Model, crs, where, (string?)a["placement"] == "local");
            // A project whose survey point has no system (a local job set it): its numbers are this system's when they lie where the job
            // does, and it is given the system; elsewhere they are another grid's, and no confirmation puts the two together.
            if (crs != null && Location.Crs(ctx.Model) == null && GeoRef.Georeferenced(ctx.Model))
            {
                if (check.Status == "inconsistent") throw new CommandException(OwnGrid);
                var (e0, n0) = GeoRef.ToMap(ctx.Model, new Vec2(0, 0));
                Location.Georeference(ctx, crs, e0, n0);
            }
            else if (check.Status == "inconsistent" && !GeoImport.Confirmed(a)) throw GeoChecks.Refusal(check);
            var place = crs != null ? GeoImport.Placer(ctx, crs, where, confirm: true) : GeoImport.PlacerAsIs(ctx, where);
            var before = (string?)a["terrainId"] is { } onto2 && ctx.Model.Get(onto2) is { } t3 && Terrains.IsTerrain(t3) && Terrains.Points(t3).Count > 0 ? t3 : null;
            // The lines, placed. A breakline the terrain has already holds its ground: one that meets it is drawn only, its points out too.
            var next = taken.Count + split.Features.Count;
            var placed = split.Lines.Lines.Select(l => (l.Line, l.Surface, l.Held, At: l.Line.Shots.Select(s => { var (x, y) = all[next++]; var q = place(x, y); return new Vec3(q.X, q.Y, s.At.Z); }).ToList())).ToList();
            var there = (string?)a["terrainId"] is { } old && ctx.Model.Get(old) is { } t2 && Terrains.IsTerrain(t2) ? Terrains.Breaklines(t2).Select(b => LineCodes.Of(b)).ToList() : [];
            var barred = placed.Where(l => l.Surface && there.Any(b => LineCodes.Meet(LineCodes.Of(l.At), b))).Select(l => l.Line.Label).ToHashSet();
            var outside = placed.Where(l => barred.Contains(l.Line.Label)).SelectMany(l => l.Line.Shots).Select(s => s.Point).ToHashSet();
            if (taken.Count(p => !outside.Contains(p.Name)) is < 3 and var left) throw new CommandException($"{left} point(s) of the job are left for the surface: a terrain needs three.");
            var pts = taken.Select((p, i) => { var q = place(where[i].X, where[i].Y); return (p.Name, At: new Vec3(q.X, q.Y, p.Z)); }).Where(p => !outside.Contains(p.Name)).Select(p => p.At).ToList();
            var result = Terrain(ctx, a, pts, (string?)a["name"] is { Length: > 0 } nm ? nm : job.Name is { Length: > 0 } jn ? jn : "Terrain from GNSS");
            // The survey's table on the terrain: what went in, and what the limit left out.
            holding.ExceptWith(barred);
            SurveyPoints.Row RowOf(Rw5.Point p, (double X, double Y) at)
            {
                var q = place(at.X, at.Y);
                return new(p.Name, new Vec3(q.X, q.Y, p.Z), p.Code, p.SigmaH, p.SigmaZ, p.Float, lineOf.GetValueOrDefault(p.Name) is { } label && holding.Contains(label) ? label : null);
            }
            {
                var t = ctx.Model.Get((string)result["id"]!)!;
                var attrs = t.CloneAttrs();
                SurveyPoints.Write(attrs, [.. SurveyPoints.Of(t), .. taken.Select((p, i) => (P: p, At: all[i])).Where(x => !outside.Contains(x.P.Name)).Select(x => RowOf(x.P, x.At)),
                    .. off.Select((p, i) => (P: p, At: all[all.Count - off.Count + i])).Where(x => !ofLines.Contains(x.P.Name) || holding.Contains(lineOf[x.P.Name])).Select(x => RowOf(x.P, x.At))]);
                // Said on the terrain only while it is one for every point of it: of one that had points already, when it was theirs too.
                if ((before == null || before.NumOrNull(SurveyPoints.Undulation) == undulation ? undulation : null) is { } u) attrs[SurveyPoints.Undulation] = u;
                else attrs.Remove(SurveyPoints.Undulation);
                ctx.Replace(t.With(attrs: attrs));
            }
            result["leftByCode"] = split.ByCode;
            result["leftBySigma"] = split.BySigma;
            // The features: points of the site, named as surveyed; their code, height and precision are a property set (Survey), so the
            // Properties panel, a tag and an export read them as they do any other.
            if (split.Features.Count > 0)
            {
                var storey = Storey(ctx, a);
                var made = new JsonArray();
                for (var i = 0; i < split.Features.Count; i++)
                {
                    var p = split.Features[i];
                    var q = place(all[taken.Count + i].X, all[taken.Count + i].Y);
                    var of = new JsonObject { ["Code"] = p.Code, ["Elevation"] = Math.Round(p.Z, 4) };
                    if (p.SigmaH is { } sh) of["SigmaH"] = sh;
                    if (p.SigmaZ is { } sv) of["SigmaZ"] = sv;
                    if (split.Lines.FieldCodes.TryGetValue(p.Name, out var typed)) of["FieldCode"] = typed;
                    made.Add((JsonNode)SiteFeatures.Add(ctx, storey, "point", p.Name, [new Vec3(q.X, q.Y, p.Z)], true, "RW5", new JsonObject { ["Survey"] = of }).Id);
                }
                result["features"] = made;
            }
            // The lines: each drawn on the site at its heights, and those that hold the surface its breaklines too.
            if (split.Lines.Lines.Count > 0)
            {
                var storey = Storey(ctx, a);
                var made = new JsonArray();
                foreach (var (line, _, _, at) in placed)
                {
                    var of = new JsonObject { ["Code"] = line.Label, ["Points"] = string.Join(", ", line.Shots.Select(s => s.Point)) };
                    var typed = line.Shots.Where(s => split.Lines.FieldCodes.ContainsKey(s.Point)).Select(s => $"{s.Point}: {split.Lines.FieldCodes[s.Point]}").ToList();
                    if (typed.Count > 0) of["FieldCode"] = string.Join(", ", typed);
                    made.Add((JsonNode)SiteFeatures.Add(ctx, storey, "line", line.Label, at, true, "RW5", new JsonObject { ["Survey"] = of }).Id);
                }
                // Lines that cross at one height share a point there, so that the triangles hold both.
                var breaks = FeatureLines.Split([.. placed.Where(l => l.Surface && !barred.Contains(l.Line.Label)).Select(l => l.At)], out int _).Select(l => (JsonNode)Terrains.PointsJson(l)).ToList();
                var held = placed.Where(l => l.Held || barred.Contains(l.Line.Label)).Select(l => l.Line.Label).ToList();
                if (breaks.Count > 0)
                {
                    var t = ctx.Model.Get((string)result["id"]!)!;
                    var attrs = t.CloneAttrs();
                    attrs["breaklines"] = new JsonArray([.. ((t.Attrs["breaklines"] as JsonArray)?.Select(x => x!.DeepClone()) ?? []).Concat(breaks)]);
                    ctx.Replace(t.With(attrs: attrs));
                }
                result["lines"] = made;
                result["breaklines"] = breaks.Count;
                if (held.Count > 0) result["heldLines"] = new JsonArray([.. held.Select(l => (JsonNode)l)]);
            }
            // remember: the uses given go into the project's table, in the same undo step.
            if (a["remember"] is JsonValue rm && rm.TryGetValue<bool>(out var keep) && keep)
            {
                if (Rw5Uses(a) is { } uses) SurveyCodes.Write(ctx, SurveyCodes.Learn(SurveyCodes.Of(ctx.Model), uses));
                if (split.Lines.Learn(SurveyLines.Of(ctx.Model), a) is { } names) SurveyLines.Write(ctx, names);
            }
            if (split.Unlisted.Count > 0 && SurveyCodes.Of(ctx.Model).Count > 0) result["unlistedCodes"] = new JsonArray([.. split.Unlisted.Select(x => (JsonNode)x)]);
            if (Location.Crs(ctx.Model) is { } system) result["crs"] = system;
            if (job.Crs != null) result["fileCrs"] = job.Crs;
            result["placement"] = crs != null ? "map" : "local";
            if (fromGps) result["fromGps"] = true;
            if (grid == null) result["unknownSystem"] = true;
            if (grid == null && job.SystemName != null) result["fileSystem"] = job.SystemName;
            if (asProject) result["asProject"] = true;
            if (anchors) result["surveyPointSet"] = true;
            if (job.Unreduced > 0) result["unreduced"] = job.Unreduced;
            if (undulation is { } taken0) result["undulation"] = taken0;
            else if (job.Geoid == false) result["ellipsoidal"] = true;
            if (job.Localized) result["localized"] = true;
            return result;
        });

        // An RW5 job before importing it: its codes with how many points each, its system, and whether its heights are ellipsoidal.
        r.Query("rw5Codes", (q, a) =>
        {
            var job = Rw5.Read(Rw5Text(a));
            // What the project's table says of each (none: not in it).
            var table = SurveyCodes.Of(q.Model);
            var codes = new JsonArray([.. job.Points.GroupBy(p => p.Code, StringComparer.Ordinal).Select(g => (JsonNode)new JsonObject
            {
                ["code"] = g.Key,
                ["points"] = g.Count(),
                ["use"] = SurveyCodes.UseOf(table, g.Key),
                ["worstSigmaZ"] = g.Max(p => p.SigmaZ) is { } w ? Math.Round(w, 4) : null,
            })]);
            var o = new JsonObject { ["name"] = job.Name, ["points"] = job.Points.Count, ["codes"] = codes, ["unit"] = job.Unit };
            if (job.Crs != null) o["crs"] = job.Crs;
            // It can be georeferenced as well as local: the dialog asks which.
            if (GeoRef.Get(job.MapCrs) != null) o["mapCrs"] = job.MapCrs;
            if (job.Geoid == false) o["ellipsoidal"] = true;
            if (job.Localized) o["localized"] = true;
            return o;
        });

        // The job's lines, before they are made: the letters read with, each name with its lines, points and use (none: nobody has said),
        // the codes that are lines', and what looks like a coding mistake. The import's own arguments: lineUses, letters, recode, maxSigmaZ.
        r.Query("rw5Lines", (q, a) =>
        {
            var lines = LineImport.Of(q.Model, Rw5.Read(Rw5Text(a)), a, MaxSigmaZ(a));
            var codes = lines.Points.ToDictionary(p => p.Name, p => p.Code, StringComparer.Ordinal);
            var own = a["lineUses"] == null ? [] : SurveyLines.ReadUses(a["lineUses"]);
            var table = SurveyLines.Of(q.Model);
            return new JsonObject
            {
                ["top"] = lines.Top, ["foot"] = lines.Foot, ["known"] = table != null,
                ["names"] = new JsonArray([.. lines.All.GroupBy(l => l.Code.Name, SurveyCodes.Same).Select(g => (JsonNode)new JsonObject
                {
                    ["name"] = g.Key, ["lines"] = g.Count(), ["points"] = g.Sum(l => l.Shots.Count),
                    ["use"] = own.Where(x => SurveyCodes.Same.Equals(x.Name, g.Key)).Select(x => x.Use).FirstOrDefault() ?? table?.UseOf(g.Key),
                })]),
                ["codes"] = new JsonArray([.. lines.All.SelectMany(l => l.Shots).Select(s => s.Code).Distinct(StringComparer.Ordinal).Select(c => (JsonNode)c)]),
                ["held"] = new JsonArray([.. lines.Lines.Where(l => l.Held).Select(l => (JsonNode)l.Line.Label)]),
                ["doubts"] = new JsonArray([.. lines.Doubts.Select(d => (JsonNode)new JsonObject
                {
                    ["kind"] = d.Kind, ["line"] = d.Line, ["point"] = d.Point, ["code"] = codes[d.Point], ["other"] = d.Other,
                    ["top"] = d.Line.Length > 0 && lines.All.First(l => l.Label == d.Line).Code.Top,
                })]),
            };
        });

        // GeoJSON: areas (one alone: the parcel), lines, points; a parcel also outlines the terrain's parcel when it has none.
        r.Command("importGeoJson", "Import GeoJSON", (ctx, a) =>
        {
            var (features, fileCrs) = GeoImport.GeoJson(Text(a, "GeoJSON"));
            if (features.Count == 0) throw new CommandException("The file has no feature with coordinates.");
            var crs = (string?)a["crs"] ?? fileCrs;
            var place = GeoImport.Placer(ctx, crs, features.SelectMany(f => f.Rings.SelectMany(rg => rg)).Select(p => (p.X, p.Y)).Take(1000).ToList(), GeoImport.Confirmed(a));
            var storey = Storey(ctx, a);
            var areas = features.Count(f => f.Kind == "area");
            var parcelAll = a["parcels"] is JsonValue pv && pv.TryGetValue<bool>(out var pa) && pa;
            var ids = new JsonArray();
            Entity? parcel = null;
            foreach (var f in features)
            {
                var kind = f.Kind == "area" && (parcelAll || areas == 1) ? "parcel" : f.Kind;
                var pts = f.Rings[0].Select(p => { var q = place(p.X, p.Y); return new Vec3(q.X, q.Y, p.Z); }).ToList();
                var e = SiteFeatures.Add(ctx, storey, kind, f.Name, pts, f.HasZ, "GeoJSON", f.Properties);
                parcel ??= kind == "parcel" ? e : null;
                ids.Add((JsonNode)e.Id);
            }
            // The terrain takes the parcel as its own when it has none (its area and outline on the site plan).
            if (parcel != null && ctx.Model.OfClass(IfcClass.GeographicElement).FirstOrDefault(t => Terrains.IsTerrain(t) && t.Attrs["parcel"] == null) is { } terrain)
            {
                var attrs = terrain.CloneAttrs();
                attrs["parcel"] = Terrains.ContourJson(SiteFeatures.Points(parcel).Select(p => p.Xy).ToList());
                ctx.Replace(terrain.With(attrs: attrs));
            }
            return new JsonObject { ["ids"] = ids, ["crs"] = Location.Crs(ctx.Model), ["parcel"] = parcel?.Id };
        });

        // CityJSON: the neighbouring buildings with their surfaces, read-only, at their place and height.
        r.Command("importCityJson", "Import CityJSON", (ctx, a) =>
        {
            var (buildings, fileCrs) = GeoImport.CityJson(Text(a, "CityJSON"));
            if (buildings.Count == 0) throw new CommandException("The file has no building with surfaces.");
            var all = buildings.SelectMany(b => b.Surfaces.SelectMany(s => s.Outer)).ToList();
            var place = GeoImport.Placer(ctx, (string?)a["crs"] ?? fileCrs, all.Select(p => (p.X, p.Y)).Take(1000).ToList(), GeoImport.Confirmed(a));
            var datum = Datum(ctx, a, all.Select(p => p.Z));
            var storey = Storey(ctx, a);
            var ids = new JsonArray();
            foreach (var b in buildings)
            {
                if (GeoImport.Body(b, place, datum) is not { } body) continue;
                // Its footprint: the hull of its lowest points, for the plan and the area.
                var low = b.Surfaces.SelectMany(s => s.Outer).Select(p => place(p.X, p.Y)).ToList();
                var hull = Polygon2.ConvexHull(low).Select(p => new Vec3(p.X, p.Y, 0)).ToList();
                var e = SiteFeatures.Add(ctx, storey, "building", b.Name, hull, false, "CityJSON", b.Attributes, body);
                ids.Add((JsonNode)e.Id);
            }
            return new JsonObject { ["ids"] = ids, ["datum"] = datum };
        });

        // An orthophoto: an image (imageId, or data + mime, or a GeoTIFF RGB/RGBA) laid by its world file's text, GeoTIFF tags, or its four map corners.
        r.Command("addOrthophoto", "Orthophoto", (ctx, a) =>
        {
            string imageId;
            (double X, double Y)[]? tiffCorners = null;
            string? tiffCrs = null;
            if ((string?)a["imageId"] is { } given) imageId = ctx.Model.Get(given) is { Class: Images.Class } ? given : throw new CommandException("There is no such image.");
            else
            {
                var bytes = Convert.FromBase64String((string?)a["data"] ?? "");
                if (bytes.Length == 0) throw new CommandException("The orthophoto file is empty.");
                string mime;
                if (GeoTiff.IsTiff(bytes))
                {
                    var wf = (string?)a["worldFile"] is { Length: > 0 } wft ? Orthophotos.WorldFile(wft) : null;
                    var rgb = GeoTiff.ReadOrthophoto(bytes, wf);
                    bytes = rgb.PngBytes;
                    mime = "image/png";
                    tiffCorners = rgb.MapCorners;
                    tiffCrs = rgb.Crs;
                }
                else
                {
                    mime = (string?)a["mime"] ?? "";
                    if (!Images.Mimes.Contains(mime)) throw new CommandException("An orthophoto is a PNG, JPEG (with its world file) or a GeoTIFF.");
                }
                if (bytes.Length > Images.MaxBytes) throw new CommandException($"An orthophoto is at most {Images.MaxBytes / 1024 / 1024} MB.");
                var image = new Entity(ctx.NewId(), Images.Class, ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : "Orthophoto", new JsonObject { ["mime"] = mime, ["data"] = Convert.ToBase64String(bytes) });
                ctx.Add(image);
                imageId = image.Id;
            }
            var img = ctx.Model.Get(imageId)!;
            (double X, double Y)[] map;
            if (a["corners"] is JsonArray cs && cs.Count == 4)
                map = cs.Select(x => x is JsonArray p && p.Count >= 2 ? (Json.Number(p[0]) ?? 0, Json.Number(p[1]) ?? 0) : (0.0, 0.0)).ToArray();
            else if (tiffCorners != null)
                map = tiffCorners;
            else
            {
                var wf = Orthophotos.WorldFile((string?)a["worldFile"] ?? "") ?? throw new CommandException("Give the image's world file (.jgw, .pgw, .wld) or its four corners.");
                var size = Orthophotos.PixelSize(Images.Bytes(img)) ?? throw new CommandException("The image's size cannot be read.");
                map = Orthophotos.MapCorners(wf, size.W, size.H);
            }
            var place = GeoImport.Placer(ctx, (string?)a["crs"] ?? tiffCrs, map.ToList(), GeoImport.Confirmed(a));
            var corners = map.Select(p => place(p.X, p.Y)).ToList();
            var e = new Entity(ctx.NewId(), Orthophotos.Class, img.Name, new JsonObject
            {
                ["image"] = imageId, ["corners"] = new JsonArray(corners.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 4), Math.Round(p.Y, 4))).ToArray()), ["opacity"] = 1,
            });
            ctx.Add(e);
            Spatial.Contain(ctx, Storey(ctx, a), e.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        // A terrain from a DEM raster: a GeoTIFF file (data: base64), an Esri ASCII grid (asc: its text, prj: the .prj beside it;
        // forum topic 645) or a height grid (width, height, heights / heightsF32, corners or worldFile).
        r.Command("importDem", "Terrain from DEM", (ctx, a) =>
        {
            var grid = DemGrid(a);
            var maxError = Json.Number(a["maxError"]) ?? 0.25;
            var maxPoints = (int)(Json.Number(a["maxPoints"]) ?? 3000);
            var sample = grid.SampleMapCoords();
            if (sample.Count == 0) throw new CommandException("The elevation grid has no valid height values.");
            var crs = (string?)a["crs"] ?? grid.Crs;
            var place = GeoImport.Placer(ctx, crs, sample, GeoImport.Confirmed(a));
            var pts = grid.Simplify(place, maxError, maxPoints);
            if (pts.Count < 3) throw new CommandException("The elevation grid yielded fewer than three valid points.");
            var result = Terrain(ctx, a, pts, (string?)a["name"] ?? "Terrain from DEM");
            if (Location.Crs(ctx.Model) is { } system) result["crs"] = system;
            result["gridWidth"] = grid.Width;
            result["gridHeight"] = grid.Height;
            return result;
        });

        // Info about a linked point cloud before building a terrain from it (point count, ground class count, CRS).
        r.Query("pointCloudTerrainInfo", (q, a) =>
        {
            var id = (string?)a["linkId"] ?? throw new CommandException("Which point cloud?");
            var link = q.Model.Get(id);
            if (link == null || !PointCloudLinks.Is(link)) throw new CommandException("There is no such point cloud.");
            return PointCloudTerrain.Info(q.Model, link);
        });

        // A terrain from a linked LiDAR / point cloud: ground-classified points binned onto a grid and adaptively simplified.
        r.Command("terrainFromPointCloud", "Terrain from point cloud", (ctx, a) =>
        {
            var id = (string?)a["linkId"] ?? throw new CommandException("Which point cloud?");
            var link = ctx.Model.Get(id);
            if (link == null || !PointCloudLinks.Is(link)) throw new CommandException("There is no such point cloud.");
            var groundOnly = a["groundOnly"] is not JsonValue gv || !gv.TryGetValue<bool>(out var g) || g;
            HashSet<byte>? classes = null;
            if (a["classes"] is JsonArray ca && ca.Count > 0)
                classes = ca.Select(x => (int)(Json.Number(x) ?? -1)).Where(v => v is >= 0 and <= 255).Select(v => (byte)v).ToHashSet();
            var gridStep = Json.Number(a["gridStep"]) ?? 1.0;
            var maxError = Json.Number(a["maxError"]) ?? 0.15;
            var maxPoints = (int)(Json.Number(a["maxPoints"]) ?? 4000);
            var built = PointCloudTerrain.Build(ctx.Model, link, groundOnly, classes, gridStep, maxError, maxPoints);
            var result = Terrain(ctx, a, built.Points, (string?)a["name"] ?? $"Terrain from {link.Name}");
            result["sourcePoints"] = built.SourcePoints;
            result["usedGroundClass"] = built.UsedGroundClass;
            result["gridStep"] = built.GridStep;
            return result;
        });

        // Volumetric context buildings from map footprints (e.g. OpenStreetMap Overpass): grounded onto the project's terrain and extruded.
        r.Command("importContextBuildings", "Import context buildings", (ctx, a) =>
        {
            var items = (a["buildings"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            if (items.Count == 0) throw new CommandException("No buildings to import.");
            var sample = new List<(double X, double Y)>();
            foreach (var b in items)
                if (b["footprint"] is JsonArray fp)
                    foreach (var pt in fp.OfType<JsonArray>())
                        if (pt.Count >= 2 && Json.Number(pt[0]) is { } px && Json.Number(pt[1]) is { } py)
                        {
                            sample.Add((px, py));
                            if (sample.Count >= 500) break;
                        }
            var place = GeoImport.Placer(ctx, (string?)a["crs"], sample, GeoImport.Confirmed(a));
            var terrains = ContextBuildings.AllTerrains(ctx.Model);
            var storey = Storey(ctx, a);
            var source = (string?)a["source"] ?? "OpenStreetMap";
            var defaultHeight = Math.Max(2.0, Json.Number(a["defaultHeight"]) ?? 7.5);
            var ids = new JsonArray();

            foreach (var b in items)
            {
                if (b["footprint"] is not JsonArray fp) continue;
                var ring = new List<Vec2>();
                foreach (var pt in fp.OfType<JsonArray>())
                    if (pt.Count >= 2 && Json.Number(pt[0]) is { } px && Json.Number(pt[1]) is { } py)
                        ring.Add(place(px, py));
                if (ring.Count < 3) continue;

                var height = Json.Number(b["height"]);
                if (height is not > 0.5 && Json.Number(b["levels"]) is { } lvls and > 0)
                    height = lvls * 3.2;
                var h = Math.Clamp(height ?? defaultHeight, 1.5, 400.0);

                // Embed base slightly below the lowest corner on a slope so the mass never floats; top measured from the highest corner.
                var lowG = ContextBuildings.GroundUnder(terrains, ring, 0);
                var highG = ContextBuildings.HighestGroundUnder(terrains, ring, lowG);
                var baseZ = Json.Number(b["baseZ"]) ?? (terrains.Count > 0 ? lowG - 0.5 : 0);
                var topZ = (terrains.Count > 0 ? highG : baseZ) + h;
                var name = ((string?)b["name"])?.Trim() is { Length: > 0 } nm ? nm : $"Building {ids.Count + 1}";
                var body = ContextBuildings.Extrude(ring, baseZ, topZ, name);
                if (body == null) continue;
                var props = b["properties"] is JsonObject po ? (JsonObject)po.DeepClone() : new JsonObject();
                props["height"] = Math.Round(h, 2);
                var e = SiteFeatures.Add(ctx, storey, "building", name, ring.Select(p => new Vec3(p.X, p.Y, 0)).ToList(), false, source, props, body);
                ids.Add((JsonNode)e.Id);
            }
            return new JsonObject { ["ids"] = ids, ["count"] = ids.Count };
        });

        // Volumetric context buildings extracted from a linked classified LiDAR point cloud (ASPRS class 6).
        r.Command("buildingsFromPointCloud", "Buildings from point cloud", (ctx, a) =>
        {
            var id = (string?)a["linkId"] ?? throw new CommandException("Which point cloud?");
            var link = ctx.Model.Get(id);
            if (link == null || !PointCloudLinks.Is(link)) throw new CommandException("There is no such point cloud.");
            var gridStep = Json.Number(a["gridStep"]) ?? 1.0;
            var minArea = Json.Number(a["minArea"]) ?? 12.0;
            var minHeight = Json.Number(a["minHeight"]) ?? 2.0;
            var extracted = PointCloudBuildings.Extract(ctx.Model, link, gridStep, minArea, minHeight);
            var storey = Storey(ctx, a);
            var ids = new JsonArray();
            foreach (var b in extracted.Buildings)
            {
                var body = ContextBuildings.Extrude(b.Footprint, b.BaseZ, b.TopZ, b.Name);
                if (body == null) continue;
                var props = new JsonObject { ["height"] = Math.Round(b.TopZ - b.BaseZ, 2), ["area"] = Math.Round(b.Area, 1) };
                var e = SiteFeatures.Add(ctx, storey, "building", b.Name, b.Footprint.Select(p => new Vec3(p.X, p.Y, 0)).ToList(), false, "PointCloud", props, body);
                ids.Add((JsonNode)e.Id);
            }
            return new JsonObject { ["ids"] = ids, ["count"] = ids.Count, ["sourcePoints"] = extracted.SourcePoints, ["gridStep"] = extracted.GridStep };
        });
    }

    static double[] ReadHeights(JsonObject a, int count)
    {
        var nodata = Json.Number(a["nodata"]);
        var heights = new double[count];
        if ((string?)a["heightsF32"] is { Length: > 0 } b64)
        {
            var bytes = Convert.FromBase64String(b64);
            if (bytes.Length < count * 4) throw new CommandException("The elevation buffer is shorter than width × height.");
            for (var i = 0; i < count; i++)
            {
                double v = System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * 4, 4));
                heights[i] = !double.IsFinite(v) || (nodata is { } nd && Math.Abs(v - nd) <= 1e-5) ? double.NaN : v;
            }
            return heights;
        }
        if (a["heights"] is JsonArray arr && arr.Count >= count)
        {
            for (var i = 0; i < count; i++)
            {
                var v = Json.Number(arr[i]) ?? double.NaN;
                heights[i] = !double.IsFinite(v) || (nodata is { } nd && Math.Abs(v - nd) <= 1e-5) ? double.NaN : v;
            }
            return heights;
        }
        throw new CommandException("Give elevations as heights (number[]) or heightsF32 (base64 float32).");
    }

    const string OwnGrid = "The project is on a local grid of its own: set its coordinate system in Manage → Location, or import the job in local coordinates.";

    const string KeepsTriangles = "This terrain keeps the triangles of the file it came from: its points cannot be replaced. Import the survey as a new terrain.";

    static JsonObject Terrain(ICommandContext ctx, JsonObject a, List<Vec3> pts, string name)
    {
        if (!Tin.Spans(pts)) throw new CommandException("The points lie in a line: no terrain.");
        // More points on a terrain that is there, or a new one (optionally replacing points inside the new patch's footprint).
        if ((string?)a["terrainId"] is { } tid && ctx.Model.Get(tid) is { } t0 && Terrains.IsTerrain(t0))
        {
            var attrs = t0.CloneAttrs();
            var existing = Terrains.Points(t0);
            var replaceInside = a["replaceInside"] is JsonValue rv && rv.TryGetValue<bool>(out var ri) && ri;
            if (replaceInside && pts.Count >= 3)
            {
                var hull = Polygon2.ConvexHull(pts.Select(p => p.Xy).ToList()).ToList();
                // One where a new point stands goes too, on the patch's edge as well: the new height counts. Others on the edge stay.
                static (long, long) At(Vec3 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));
                var taken = pts.Select(At).ToHashSet();
                var kept = hull.Count >= 3 ? existing.Where(p => !Polygon2.Contains(hull, p.Xy) && !taken.Contains(At(p))).ToList() : existing;
                // A surface that keeps its file's triangles names its points by index: taking some out would leave the triangles on
                // other points, or holes. The survey goes in as a terrain of its own there (#293, step 4).
                if (kept.Count < existing.Count && Terrains.FacesOf(t0).Count > 0)
                    throw new CommandException(KeepsTriangles);
                existing = kept;
            }
            var all = existing.Concat(pts).ToList();
            attrs["points"] = Terrains.PointsJson(all);
            // The heights of these never had it taken off: it is not every point's any more (a job that had says it again).
            if (pts.Count > 0) attrs.Remove(SurveyPoints.Undulation);
            Cage.Prune(attrs, all);
            ctx.Replace(t0.With(attrs: attrs));
            return new JsonObject { ["id"] = t0.Id, ["points"] = pts.Count, ["totalPoints"] = all.Count };
        }
        var datum = Datum(ctx, a, pts.Select(p => p.Z));
        var e = new Entity(ctx.NewId(), IfcClass.GeographicElement, name, Terrains.NewAttrs(ctx, pts, datum), Terrains.Predefined);
        ctx.Add(e);
        Spatial.Contain(ctx, Storey(ctx, a), e.Id);
        var made = new JsonObject { ["id"] = e.Id, ["points"] = pts.Count, ["datum"] = datum };
        if (Terrains.AdoptAltitude(ctx, datum) is { } note) made["note"] = note;
        // A survey over an older terrain (#293, step 4): it wins inside its outline, the older one stays whole under it.
        if ((string?)a["over"] is { Length: > 0 } older)
        {
            // One that lies elsewhere is a terrain of its own, and the result says so: the import's questions are not asked again for it.
            if (SurveyMerge.Lies(e, Terrains.Require(ctx.Model, older)))
            {
                SurveyMerge.Put(ctx, e, [older], Json.Number(a["band"]));
                made["over"] = older;
            }
            else made["apart"] = older;
        }
        return made;
    }
}
