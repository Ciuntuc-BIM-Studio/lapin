using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Sculptural modelling and CNC-ready operations for the Parts editor (docs/plan-parts-sculptural.md, S1–S8):
/// <list type="bullet">
/// <item>S1: <c>studio.cncCheck</c> (undercuts, tight corners, thin walls, stock bounds), <c>studio.exportCnc</c> (STL, 3MF, 16-bit PNG heightmap)</item>
/// <item>S2: <c>studio.addPartDeform</c> (Bend, Twist, Taper step on any part body)</item>
/// <item>S3: <c>op: "braid"</c> + <c>studio.addPartBraid</c> (multi-strand rope, flat braid, basket weave)</item>
/// <item>S4: <c>op: "carve"</c> + <c>studio.addPartCarve</c> (V-bit, ball-nose, flat, gouge variable-depth carving + dogbones)</item>
/// <item>S5: <c>op: "relief"</c> + <c>studio.addPartRelief</c> (bas-relief from PNG heightmap, planar or cylinder)</item>
/// <item>S6: <c>studio.addPartFlow</c> (Flow Along Curve step)</item>
/// <item>S7: <c>studio.cncTile</c> (bed-sized tiling with alignment pin holes) and <c>studio.cncSlice</c> (2.5D layer slicing to DXF)</item>
/// <item>S8: <c>studio.traceImageToSketch</c> (2D marching-squares contour trace into a part sketch)</item>
/// </list>
/// </summary>
public static class PartSculptural
{
    public const string BraidOp = "braid";
    public const string CarveOp = "carve";
    public const string ReliefOp = "relief";

    public static bool IsSculpturalOp(JsonObject b) => (string?)b["op"] is BraidOp or CarveOp or ReliefOp;

    // ------------------------------------------------------------ Build bodies (S3, S4, S5)

    internal static List<PartBodies.Item> BuildBody(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name, ISolidBooleans? booleans)
    {
        var op = (string?)b["op"];
        var material = (string?)b["material"];
        var own = Parts.Offset(b["offset"], values, name);
        double Num(string key, double fallback) => b[key] == null ? fallback : Parts.Eval(b[key], values, $"{name}'s {key}");

        switch (op)
        {
            case BraidOp:
            {
                var path = ReadPath3D(def, b, values, name, own);
                var opts = new BraidOptions(
                    Pattern: (string?)b["pattern"] ?? "rope",
                    Strands: Math.Clamp((int)Math.Round(Num("strands", 3)), 2, 12),
                    Pitch: Math.Max(0.005, Num("pitch", 0.12)),
                    Amplitude: Math.Max(0.001, Num("amplitude", 0.015)),
                    Profile: (string?)b["profile"] ?? "circle",
                    ProfileWidth: Math.Max(0.001, Num("profileWidth", 0.012)),
                    ProfileHeight: Math.Max(0.001, Num("profileHeight", 0.012)),
                    Hand: (string?)b["hand"] ?? "Z",
                    ClosedPath: Flag(b["closedPath"]));
                var strands = Braids.Build(path, opts);
                if (strands.Count == 0) return [];
                var merge = b["mergeStrands"] == null || Flag(b["mergeStrands"]);
                if (merge && strands.Count > 1 && booleans != null && booleans.Union(strands, name) is { } merged)
                    return [new(name, material, merged, null)];
                return [.. strands.Select((s, idx) => new PartBodies.Item(strands.Count == 1 ? name : $"{name} {idx + 1}", material, s, null))];
            }
            case CarveOp:
            {
                var path = ReadPath3D(def, b, values, name, own);
                var nSurf = ReadVec3(b["surfaceNormal"], values, name) ?? Vec3.UnitZ;
                var opts = new CarveOptions(
                    Cutter: (string?)b["cutter"] ?? "vBit",
                    ToolDiameter: Math.Max(0.001, Num("toolDiameter", 0.012)),
                    VAngleDeg: Math.Clamp(Num("vAngle", 90), 10, 170),
                    StartDepth: Math.Max(0.0002, Num("startDepth", 0.001)),
                    MidDepth: Math.Max(0.0002, Num("midDepth", 0.008)),
                    EndDepth: Math.Max(0.0002, Num("endDepth", 0.001)),
                    RampFraction: Math.Clamp(Num("rampFraction", 0.2), 0.01, 0.5),
                    SurfaceNormal: nSurf);
                var solid = Carve.BuildCutterSolid(path, opts, name);
                return [new(name, material, solid, null)];
            }
            case ReliefOp:
            {
                var heights = ReadReliefGrid(b);
                var opts = new ReliefOptions(
                    Width: Math.Max(0.005, Num("width", 0.3)),
                    Height: Math.Max(0.005, Num("height", 0.3)),
                    BaseThickness: Math.Max(0.001, Num("baseThickness", 0.015)),
                    MaxDepth: Math.Max(0.0, Num("maxDepth", 0.012)),
                    Invert: Flag(b["invert"]),
                    SmoothPasses: Math.Clamp((int)Math.Round(Num("smoothPasses", 0)), 0, 10),
                    BorderFade: Math.Max(0.0, Num("borderFade", 0)),
                    Mode: (string?)b["reliefMode"] ?? "planar",
                    CylinderRadius: Math.Max(0.005, Num("cylinderRadius", 0.15)),
                    MaxSamplesPerAxis: Math.Clamp((int)Math.Round(Num("maxSamples", 128)), 8, 256));
                var solid = Relief.FromHeightGrid(heights, opts, name);
                if (own != Vec3.Zero) solid = SolidBuilder.Translate(solid, own);
                return [new(name, material, solid, null)];
            }
            default:
                return [];
        }
    }

    static double[,] ReadReliefGrid(JsonObject b)
    {
        if ((string?)b["imageBase64"] is { Length: > 0 } b64)
        {
            var comma = b64.IndexOf(',');
            var bytes = Convert.FromBase64String(comma >= 0 ? b64[(comma + 1)..] : b64);
            return Relief.ReadPngHeightmap(bytes).Heights;
        }
        // Fallback procedural rosette dome if no image is supplied yet (so preview & Flex always work)
        const int n = 32;
        var grid = new double[n, n];
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var u = (x - (n - 1) * 0.5) / ((n - 1) * 0.5);
                var v = (y - (n - 1) * 0.5) / ((n - 1) * 0.5);
                var r = Math.Sqrt(u * u + v * v);
                var ang = Math.Atan2(v, u);
                grid[y, x] = r >= 1.0 ? 0 : Math.Clamp((1 - r * r) * (0.7 + 0.3 * Math.Cos(6 * ang)), 0, 1);
            }
        return grid;
    }

    static List<Vec3> ReadPath3D(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name, Vec3 own)
    {
        if (b["path"] is JsonObject)
        {
            var (line, _) = PartPaths.Of(def, b, values, name, own);
            return [.. line];
        }
        if (b["points3d"] is JsonArray arr && arr.Count >= 2)
        {
            var pts = new List<Vec3>(arr.Count);
            foreach (var item in arr.OfType<JsonArray>())
            {
                if (item.Count < 3) continue;
                pts.Add(own + new Vec3(
                    Parts.Eval(item[0], values, $"{name}'s path"),
                    Parts.Eval(item[1], values, $"{name}'s path"),
                    Parts.Eval(item[2], values, $"{name}'s path")));
            }
            if (pts.Count >= 2) return pts;
        }
        // Default 0.3 m guide line along +Z if no path specified
        return [own, own + new Vec3(0, 0, 0.3)];
    }

    static Vec3? ReadVec3(JsonNode? n, IReadOnlyDictionary<string, double> values, string name)
    {
        if (n is JsonArray { Count: 3 } a)
            return new Vec3(Parts.Eval(a[0], values, name), Parts.Eval(a[1], values, name), Parts.Eval(a[2], values, name));
        return null;
    }

    static bool Flag(JsonNode? n) => n is JsonValue v && (v.TryGetValue<bool>(out var b) ? b : Json.Number(v) is { } x && x != 0);

    // ------------------------------------------------------------ Queries & Commands (S1–S8)

    static (Entity Type, JsonObject Def, List<PartBodies.Item> OwnBodies) BuildOwn(IModelView m, IServices? services, string? partId)
    {
        PartBodies.Use(services);
        var (type, def) = PartSketches.PartOf(m, partId);
        var inst = m.Get(partId ?? "");
        var ownVals = inst != null && Parts.IsInstance(inst) ? Parts.OwnOf(def, inst) : null;
        var values = Parts.Values(def, ownVals);
        var built = PartBodies.Build(def, values);
        var own = built.Items.Where(i => !i.IsCutter && !i.IsDriving).ToList();
        return (type, def, own);
    }

    static JsonArray J(Vec3 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6), Math.Round(p.Z, 6));

    static JsonNode? CncCheckQuery(IQueryContext q, JsonObject a)
    {
        var (_, _, own) = BuildOwn(q.Model, q.Services, (string?)a["partId"]);
        var solids = own.Select(i => i.Solid).ToList();
        var opts = new CncCheckOptions(
            ToolDiameterMm: Json.Number(a["toolDiameterMm"]) ?? 6.0,
            DraftAngleDeg: Json.Number(a["draftAngleDeg"]) ?? 0.5,
            MinWallMm: Json.Number(a["minWallMm"]) ?? 2.0,
            StockMarginMm: Json.Number(a["stockMarginMm"]) ?? 5.0,
            Origin: (string?)a["origin"] ?? "corner");
        var res = CncCheck.Analyze(solids, opts);

        var undercutArr = new JsonArray();
        // Cap returned overlay triangles at 15,000 vertices to keep JSON lightweight
        var maxV = Math.Min(res.UndercutTriangles.Count, 15_000);
        for (var i = 0; i < maxV; i++)
        {
            var v = res.UndercutTriangles[i];
            undercutArr.Add((JsonNode)Math.Round(v.X, 5));
            undercutArr.Add((JsonNode)Math.Round(v.Y, 5));
            undercutArr.Add((JsonNode)Math.Round(v.Z, 5));
        }

        var cornersArr = new JsonArray();
        foreach (var c in res.TightCorners.Take(500))
            cornersArr.Add((JsonNode)new JsonObject { ["a"] = J(c.A), ["b"] = J(c.B), ["angleDeg"] = c.AngleDeg });

        return new JsonObject
        {
            ["watertight"] = res.Watertight,
            ["openEdges"] = res.OpenEdgeCount,
            ["triangles"] = res.TriangleCount,
            ["undercutCount"] = res.UndercutTriangleIndices.Count,
            ["undercutPositions"] = undercutArr,
            ["tightCornerCount"] = res.TightCorners.Count,
            ["tightCorners"] = cornersArr,
            ["stockMin"] = J(res.StockMin),
            ["stockMax"] = J(res.StockMax),
            ["originPoint"] = J(res.OriginPoint),
            ["partVolumeMm3"] = res.PartVolumeMm3,
            ["stockVolumeMm3"] = res.StockVolumeMm3,
            ["wastePercent"] = res.WastePercent,
            ["thinFaceCount"] = res.ThinFaceCount,
        };
    }

    static JsonNode? ExportCncQuery(IQueryContext q, JsonObject a)
    {
        var (type, def, own) = BuildOwn(q.Model, q.Services, (string?)a["partId"]);
        if (own.Count == 0) throw new CommandException("The part has no solid body to export.");
        var format = ((string?)a["format"] ?? "stl").Trim().ToLowerInvariant();
        var origin = (string?)a["origin"] ?? "corner";
        var safeName = string.Join("_", type.Name.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Replace(' ', '_');
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "part";

        byte[] bytes;
        string ext;
        if (format == "3mf")
        {
            bytes = ThreeMfWriter.FromSolids(own.Select(i => (i.Name, i.Solid)).ToList(), origin, type.Name);
            ext = "3mf";
        }
        else if (format == "heightmap")
        {
            var reliefBody = (def["bodies"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(b => (string?)b["op"] == ReliefOp);
            var grid = reliefBody != null ? ReadReliefGrid(reliefBody) : SampleTopHeightmap(own.Select(i => i.Solid).ToList(), 128);
            bytes = Relief.WritePng16(grid);
            ext = "png";
        }
        else
        {
            bytes = StlWriter.FromSolids(own.Select(i => i.Solid), origin, $"Lapin CNC STL (mm): {type.Name}");
            ext = "stl";
        }

        var check = CncCheck.Analyze(own.Select(i => i.Solid).ToList());
        return new JsonObject
        {
            ["format"] = format,
            ["fileName"] = $"{safeName}.{ext}",
            ["base64"] = Convert.ToBase64String(bytes),
            ["triangles"] = check.TriangleCount,
            ["watertight"] = check.Watertight,
        };
    }

    static double[,] SampleTopHeightmap(List<Solid> solids, int res)
    {
        var bounds = Measure.Bounds(solids) ?? (Vec3.Zero, new Vec3(0.1, 0.1, 0.1));
        var (min, max) = bounds;
        var spanZ = Math.Max(1e-6, max.Z - min.Z);
        var grid = new double[res, res];
        var tris = solids.SelectMany(s => Measure.Triangles(s).Select(t => (s.Vertices[t.A], s.Vertices[t.B], s.Vertices[t.C]))).ToList();
        for (var j = 0; j < res; j++)
        {
            var y = min.Y + (max.Y - min.Y) * j / (res - 1);
            for (var i = 0; i < res; i++)
            {
                var x = min.X + (max.X - min.X) * i / (res - 1);
                var bestZ = min.Z;
                foreach (var (a, b, c) in tris)
                {
                    if (BaryZ(x, y, a, b, c, out var z) && z > bestZ) bestZ = z;
                }
                grid[j, i] = Math.Clamp((bestZ - min.Z) / spanZ, 0, 1);
            }
        }
        return grid;
    }

    static bool BaryZ(double x, double y, Vec3 a, Vec3 b, Vec3 c, out double z)
    {
        z = 0;
        var det = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
        if (Math.Abs(det) < 1e-12) return false;
        var w1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / det;
        var w2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / det;
        var w3 = 1 - w1 - w2;
        if (w1 < -1e-6 || w2 < -1e-6 || w3 < -1e-6) return false;
        z = w1 * a.Z + w2 * b.Z + w3 * c.Z;
        return true;
    }

    static JsonNode? CncTileQuery(IQueryContext q, JsonObject a)
    {
        var (type, _, own) = BuildOwn(q.Model, q.Services, (string?)a["partId"]);
        var booleans = q.Services.Get<ISolidBooleans>() ?? throw new CommandException("CNC tiling requires the boolean library (manifold).");
        if (own.Count == 0) throw new CommandException("The part has no solid body to tile.");

        var combined = own.Count == 1 ? own[0].Solid : (booleans.Union(own.Select(i => i.Solid).ToList()) ?? own[0].Solid);
        var opts = new CncTileOptions(
            BedX: Json.Number(a["bedX"]) ?? 0.6,
            BedY: Json.Number(a["bedY"]) ?? 0.6,
            BedZ: Json.Number(a["bedZ"]) ?? 0.15,
            PinDiameter: Json.Number(a["pinDiameter"]) ?? 0.008,
            PinDepth: Json.Number(a["pinDepth"]) ?? 0.015,
            PinsPerSeam: (int)Math.Round(Json.Number(a["pinsPerSeam"]) ?? 2));

        var tiles = CncSplit.Tile(combined, opts,
            (s, box) => booleans.Intersection(s, box),
            (s, holes) => booleans.Difference(s, holes));

        var format = ((string?)a["format"] ?? "stl").Trim().ToLowerInvariant();
        var arr = new JsonArray();
        foreach (var t in tiles)
        {
            var bytes = format == "3mf"
                ? ThreeMfWriter.FromSolids([(t.Name, t.Solid)], "corner", $"{type.Name} {t.Name}")
                : StlWriter.FromSolids([t.Solid], "corner", $"Lapin CNC Tile: {t.Name}");
            arr.Add((JsonNode)new JsonObject
            {
                ["name"] = t.Name,
                ["ix"] = t.Ix, ["iy"] = t.Iy, ["iz"] = t.Iz,
                ["pinCount"] = t.PinCentres.Count,
                ["fileName"] = $"{t.Name}.{(format == "3mf" ? "3mf" : "stl")}",
                ["base64"] = Convert.ToBase64String(bytes),
            });
        }
        return new JsonObject { ["tileCount"] = tiles.Count, ["tiles"] = arr };
    }

    static JsonNode? CncSliceQuery(IQueryContext q, JsonObject a)
    {
        var (_, _, own) = BuildOwn(q.Model, q.Services, (string?)a["partId"]);
        if (own.Count == 0) throw new CommandException("The part has no solid body to slice.");
        var booleans = q.Services.Get<ISolidBooleans>();
        var combined = own.Count == 1 ? own[0].Solid : (booleans?.Union(own.Select(i => i.Solid).ToList()) ?? own[0].Solid);

        var thickness = Math.Max(0.001, Json.Number(a["sheetThickness"]) ?? 0.018);
        var pinDia = Math.Max(0, Json.Number(a["pinDiameter"]) ?? 0.006);
        var gapMm = Math.Max(0, Json.Number(a["gapMm"]) ?? 20.0);

        var layers = CncSplit.SliceLayers(combined, thickness, pinDia);
        var dxf = CncSplit.WriteLayersDxf(layers, gapMm, pinDia * 1000.0);

        var arr = new JsonArray();
        foreach (var l in layers)
            arr.Add((JsonNode)new JsonObject
            {
                ["index"] = l.Index,
                ["z"] = Math.Round(l.Z, 5),
                ["loopCount"] = l.Loops.Count,
                ["pinCount"] = l.PinPoints.Count,
            });
        return new JsonObject { ["layerCount"] = layers.Count, ["dxf"] = dxf, ["layers"] = arr };
    }

    static JsonNode? AddBodyCommand(ICommandContext ctx, JsonObject a, string op, string defaultName, string defaultMode = "new")
    {
        PartBodies.Use(ctx.Services);
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var bodies = def["bodies"] as JsonArray ?? (JsonArray)(def["bodies"] = new JsonArray());
        var body = new JsonObject
        {
            ["op"] = op,
            ["mode"] = (string?)a["mode"] ?? defaultMode,
            ["name"] = (string?)a["name"] ?? $"{defaultName} {bodies.Count + 1}",
        };
        foreach (var (k, v) in a)
        {
            if (k is "partId" or "op" or "mode" or "name" || v == null) continue;
            body[k] = v.DeepClone();
        }
        bodies.Add((JsonNode)body);
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["name"] = (string)body["name"]! };
    }

    static JsonNode? AddStepCommand(ICommandContext ctx, JsonObject a, string op)
    {
        PartBodies.Use(ctx.Services);
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var steps = def["features"] as JsonArray ?? (JsonArray)(def["features"] = new JsonArray());
        var step = new JsonObject { ["op"] = op };
        foreach (var (k, v) in a)
        {
            if (k is "partId" or "op" || v == null) continue;
            step[k] = v.DeepClone();
        }
        steps.Add((JsonNode)step);
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["index"] = steps.Count - 1 };
    }

    static JsonNode? TraceImageToSketchCommand(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var b64 = (string?)a["imageBase64"] ?? throw new CommandException("Provide imageBase64 (PNG) to trace.");
        var comma = b64.IndexOf(',');
        var bytes = Convert.FromBase64String(comma >= 0 ? b64[(comma + 1)..] : b64);
        var (heights, _, _) = Relief.ReadPngHeightmap(bytes);

        var width = Math.Max(0.005, Json.Number(a["width"]) ?? 0.3);
        var height = Math.Max(0.005, Json.Number(a["height"]) ?? 0.3);
        var threshold = Math.Clamp(Json.Number(a["threshold"]) ?? 0.5, 0.01, 0.99);
        var simplify = Math.Max(0.0002, Json.Number(a["simplifyTolerance"]) ?? 0.001);
        var invert = Flag(a["invert"]);

        var loops = ImageTrace.TraceContours(heights, width, height, threshold, simplify, invert);
        if (loops.Count == 0) throw new CommandException("No closed contours found at this threshold.");

        var sketches = def["sketches"] as JsonArray ?? (JsonArray)(def["sketches"] = new JsonArray());
        var sketchId = $"trace_{sketches.Count + 1}";
        var shapes = new JsonArray();
        var sIdx = 0;
        foreach (var loop in loops)
        {
            var pts = new JsonArray();
            foreach (var p in loop) pts.Add((JsonNode)new JsonArray(Math.Round(p.X, 5), Math.Round(p.Y, 5)));
            shapes.Add((JsonNode)new JsonObject
            {
                ["id"] = $"s{++sIdx}",
                ["kind"] = "polyline",
                ["points"] = pts,
                ["closed"] = true,
            });
        }
        sketches.Add((JsonNode)new JsonObject
        {
            ["id"] = sketchId,
            ["name"] = (string?)a["name"] ?? $"Traced sketch {sketches.Count + 1}",
            ["plane"] = (string?)a["plane"] ?? "xy",
            ["shapes"] = shapes,
        });
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["sketchId"] = sketchId, ["contourCount"] = loops.Count };
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("cncCheck", CncCheckQuery);
        r.Query("exportCnc", ExportCncQuery);
        r.Query("cncTile", CncTileQuery);
        r.Query("cncSlice", CncSliceQuery);
        r.Command("addPartDeform", "Deform part body", (ctx, a) => AddStepCommand(ctx, a, "deform"));
        r.Command("addPartBraid", "Add braid or weave to part", (ctx, a) => AddBodyCommand(ctx, a, BraidOp, "Braid"));
        r.Command("addPartCarve", "Carve or flute part", (ctx, a) => AddBodyCommand(ctx, a, CarveOp, "Carve", "cut"));
        r.Command("addPartRelief", "Add bas-relief from image", (ctx, a) => AddBodyCommand(ctx, a, ReliefOp, "Relief"));
        r.Command("addPartFlow", "Flow body along curve", (ctx, a) => AddStepCommand(ctx, a, "flow"));
        r.Command("traceImageToSketch", "Trace image into part sketch", TraceImageToSketchCommand);
    }
}
