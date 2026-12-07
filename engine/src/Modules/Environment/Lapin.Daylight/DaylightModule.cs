using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Coordination;

namespace Lapin.Daylight;

/// <summary>
/// Daylight studies, free and open (docs/plan-visualisation.md §5, decision 309; GitHub issues 11 and 12; decisions 1430–1433):
/// direct sun hours, the daylight factor and the illuminance on grids over rooms' working planes and picked faces, computed by the
/// engine (<see cref="DaylightRun"/>) only when asked, kept on the study (<c>LapinDaylightStudy</c>) with the model's hash so it shows
/// out of date once the model or its settings change. Its results reach the plans (the map on each room's floor, with its legend,
/// so sheets and the PDF print it), a schedule (per room: mean, minimum, maximum, uniformity, the share reaching the target) and
/// CSV. Indicative design figures, never a compliance check; the targets are the user's.
/// <para>
/// Commands (one undo step each): <c>daylight.addStudy</c>, <c>daylight.setStudy</c>, <c>daylight.run</c> (long: stoppable with
/// <c>cancel.long</c>, its progress told), <c>daylight.deleteStudy</c>. Queries: <c>daylight.studies</c>, <c>daylight.results</c>,
/// <c>daylight.csv</c>, <c>daylight.presets</c>.
/// </para>
/// </summary>
public sealed class DaylightModule : ILapinModule
{
    public string Id => "daylight";
    public string Name => "Daylight studies";

    public const string Notice = "Indicative design figures (geometric sky and sun, one outside bounce, BRE split-flux for the inside), not a compliance simulation.";

    public void Register(IModuleRegistry r)
    {
        r.Class(new(DaylightStudies.Class, "Daylight study", [], Kind: "resource"));
        r.Service<IViewAnnotations>(new PlanMaps());
        r.Service<IScheduleSource>(new RoomSchedule());

        r.Query("daylight.presets", (_, _) => new JsonArray(DaylightSettings.Presets.Select(p => (JsonNode)new JsonObject
        {
            ["key"] = p.Key, ["label"] = p.Label, ["settings"] = p.Settings.ToJson(), ["indicative"] = true,
        }).ToArray()));
        r.Query("daylight.studies", (q, _) =>
        {
            var m = q.Model;
            var studies = m.OfClass(DaylightStudies.Class).ToList();
            var hash = studies.Count > 0 ? ClashReports.ModelHash(m) : "";
            return new JsonObject
            {
                ["studies"] = new JsonArray(studies.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).Select(e => (JsonNode)StudyJson(m, e, hash)).ToArray()),
                ["notice"] = Notice,
            };
        });
        r.Query("daylight.results", (q, a) => ResultsJson(q.Model, Study(q.Model, a)));
        r.Query("daylight.csv", (q, a) =>
        {
            var e = Study(q.Model, a);
            return new JsonObject { ["name"] = $"{e.Name}.csv", ["text"] = Csv(q.Model, e) };
        });

        // A new study: {name?, preset?, mode?, …settings}. One undo step.
        r.Command("daylight.addStudy", "Daylight study", (ctx, a) =>
        {
            var s = DaylightSettings.Read(a);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : NextName(ctx.Model, s);
            var e = new Entity(ctx.NewId(), DaylightStudies.Class, name, new JsonObject { ["settings"] = s.ToJson() });
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id };
        });
        // Its settings changed (its last run kept, shown out of date): {id, name?, …settings}. One undo step.
        r.Command("daylight.setStudy", "Daylight study", (ctx, a) =>
        {
            var e = Study(ctx.Model, a);
            var s = DaylightSettings.Read(a, DaylightStudies.SettingsOf(e));
            var attrs = e.CloneAttrs();
            attrs["settings"] = s.ToJson();
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : e.Name;
            ctx.Replace(e.With(name: name, attrs: attrs));
            return null;
        });
        r.Command("daylight.deleteStudy", "Delete daylight study", (ctx, a) =>
        {
            ctx.Remove(Study(ctx.Model, a).Id);
            return null;
        });
        // Run: {id}. Long: its progress told, stopped by cancel.long (nothing written then). One undo step; what it found.
        r.Command("daylight.run", "Run daylight study", (ctx, a) =>
        {
            var e = Study(ctx.Model, a);
            var s = DaylightStudies.SettingsOf(e);
            DaylightRun.Result run;
            try { run = DaylightRun.Run(ctx.Query, s); }
            catch (OperationCanceledException) { throw new CommandException("Cancelled: nothing was written."); }
            catch (AggregateException ex) when (ex.InnerExceptions.All(x => x is OperationCanceledException)) { throw new CommandException("Cancelled: nothing was written."); }
            var result = ResultOf(ctx.Model, s, run);
            var attrs = e.CloneAttrs();
            attrs["result"] = result;
            ctx.Replace(e.With(attrs: attrs));
            var reply = (JsonObject)result.DeepClone();
            reply.Remove("data");
            reply["id"] = e.Id;
            return reply;
        });
    }

    static Entity Study(IModelView m, JsonObject a) =>
        m.Get((string?)a["id"] ?? "") is { Class: DaylightStudies.Class } e ? e : throw new CommandException("There is no such daylight study.");

    static string NextName(IModelView m, DaylightSettings s)
    {
        var stem = s.Mode switch { DaylightSettings.Factor => "Daylight factor", DaylightSettings.Illuminance => "Illuminance", _ => "Sun hours" };
        var names = m.OfClass(DaylightStudies.Class).Select(e => e.Name).ToHashSet();
        for (var i = 1; ; i++) if (!names.Contains(i == 1 ? stem : $"{stem} {i}")) return i == 1 ? stem : $"{stem} {i}";
    }

    static string F(double x, string f = "0.##") => x.ToString(f, CultureInfo.InvariantCulture);

    // ─── The result kept ─────────────────────────────────────────────────

    /// <summary>
    /// A run as kept on its study: the model's hash and the settings it ran with (so it shows out of date), each owner's (room's or
    /// element's) figures, the notes, and the cells packed 24 bytes each (x y z value as float32, the owner as uint16, the normal as
    /// three signed bytes, the illuminance share as a byte), base64.
    /// </summary>
    static JsonObject ResultOf(IModelView m, DaylightSettings s, DaylightRun.Result run)
    {
        var bytes = new byte[run.Cells.Count * 24];
        for (var i = 0; i < run.Cells.Count; i++)
        {
            var c = run.Cells[i];
            var span = bytes.AsSpan(i * 24, 24);
            BinaryPrimitives.WriteSingleLittleEndian(span, (float)c.P.X);
            BinaryPrimitives.WriteSingleLittleEndian(span[4..], (float)c.P.Y);
            BinaryPrimitives.WriteSingleLittleEndian(span[8..], (float)c.P.Z);
            BinaryPrimitives.WriteSingleLittleEndian(span[12..], (float)c.Value);
            BinaryPrimitives.WriteUInt16LittleEndian(span[16..], (ushort)c.Owner);
            span[18] = (byte)(sbyte)Math.Round(c.N.X * 127);
            span[19] = (byte)(sbyte)Math.Round(c.N.Y * 127);
            span[20] = (byte)(sbyte)Math.Round(c.N.Z * 127);
            span[21] = (byte)Math.Round(Math.Clamp(c.Share, 0, 1) * 255);
        }
        var owners = new JsonArray();
        for (var k = 0; k < run.Owners.Count; k++)
        {
            var o = run.Owners[k];
            var mine = run.Cells.Where(c => c.Owner == k).ToList();
            owners.Add((JsonNode)OwnerJson(s, o, mine));
        }
        return new JsonObject
        {
            ["hash"] = ClashReports.ModelHash(m), ["settings"] = s.ToJson().ToJsonString(), ["date"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            ["seconds"] = Math.Round(run.Seconds, 2), ["cells"] = run.Cells.Count, ["samples"] = run.Samples, ["grid"] = s.Grid, ["mode"] = s.Mode, ["unit"] = s.Unit,
            ["owners"] = owners, ["notes"] = new JsonArray(run.Notes.Distinct().Select(n => (JsonNode)n).ToArray()), ["data"] = Convert.ToBase64String(bytes),
        };
    }

    /// <summary>An owner's figures: cells, area, mean, minimum, maximum, uniformity (min / mean), the share of its cells reaching the target and its verdict; a room's split-flux figures.</summary>
    static JsonObject OwnerJson(DaylightSettings s, DaylightRun.Owner o, List<DaylightRun.Cell> cells)
    {
        var j = new JsonObject { ["kind"] = o.Kind, ["id"] = o.Id, ["name"] = o.Name, ["storeyId"] = o.StoreyId, ["cells"] = cells.Count, ["area"] = Math.Round(cells.Count * s.Grid * s.Grid, 3) };
        if (cells.Count > 0)
        {
            var mean = cells.Average(c => c.Value);
            var min = cells.Min(c => c.Value);
            j["mean"] = Math.Round(mean, 3);
            j["min"] = Math.Round(min, 3);
            j["max"] = Math.Round(cells.Max(c => c.Value), 3);
            j["uniformity"] = mean > 1e-9 ? Math.Round(min / mean, 3) : null;
            if (s.Target != null)
            {
                var reach = 100.0 * cells.Count(c => s.Reaches(c.Value, c.Share)) / cells.Count;
                j["reach"] = Math.Round(reach, 1);
                j["pass"] = s.AreaShare <= 0 ? reach > 0 : reach >= s.AreaShare - 1e-9;
            }
        }
        if (o.Light is { } l)
            j["light"] = new JsonObject
            {
                ["floorArea"] = Math.Round(l.FloorArea, 3), ["totalArea"] = Math.Round(l.TotalArea, 3), ["windowArea"] = Math.Round(l.WindowArea, 3), ["vlt"] = Math.Round(l.Vlt, 3),
                ["average"] = Math.Round(l.Average, 4), ["lower"] = Math.Round(l.Lower, 4), ["upper"] = Math.Round(l.Upper, 4), ["irc"] = Math.Round(l.IrcPercent, 4),
            };
        return j;
    }

    /// <summary>A kept run's cells, unpacked.</summary>
    public static List<DaylightRun.Cell> Cells(JsonObject result)
    {
        var bytes = (string?)result["data"] is { } d ? Convert.FromBase64String(d) : [];
        var o = new List<DaylightRun.Cell>(bytes.Length / 24);
        for (var i = 0; i + 24 <= bytes.Length; i += 24)
        {
            var span = bytes.AsSpan(i, 24);
            o.Add(new DaylightRun.Cell
            {
                P = new Vec3(BinaryPrimitives.ReadSingleLittleEndian(span), BinaryPrimitives.ReadSingleLittleEndian(span[4..]), BinaryPrimitives.ReadSingleLittleEndian(span[8..])),
                Value = BinaryPrimitives.ReadSingleLittleEndian(span[12..]),
                Owner = BinaryPrimitives.ReadUInt16LittleEndian(span[16..]),
                N = new Vec3((sbyte)span[18] / 127.0, (sbyte)span[19] / 127.0, (sbyte)span[20] / 127.0),
                Share = span[21] / 255.0,
            });
        }
        return o;
    }

    static JsonObject StudyJson(IModelView m, Entity e, string hash)
    {
        var s = DaylightStudies.SettingsOf(e);
        var o = new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["settings"] = s.ToJson(), ["unit"] = s.Unit, ["legendMax"] = s.LegendMax };
        if (e.Attrs["result"] is JsonObject r)
        {
            var summary = (JsonObject)r.DeepClone();
            summary.Remove("data");
            summary.Remove("hash");
            summary.Remove("settings");
            o["result"] = summary;
            o["stale"] = DaylightStudies.Stale(m, e, hash);
        }
        return o;
    }

    /// <summary>The cells for the 3D view (positions, normals, values, shares, owners as flat arrays), the owners' figures, the legend.</summary>
    static JsonObject ResultsJson(IModelView m, Entity e)
    {
        var s = DaylightStudies.SettingsOf(e);
        var o = new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["settings"] = s.ToJson(), ["unit"] = s.Unit, ["legendMax"] = s.LegendMax, ["notice"] = Notice };
        if (e.Attrs["result"] is not JsonObject r) { o["ran"] = false; return o; }
        var cells = Cells(r);
        o["ran"] = true;
        o["stale"] = DaylightStudies.Stale(m, e);
        o["grid"] = r["grid"]?.DeepClone();
        o["date"] = r["date"]?.DeepClone();
        o["owners"] = r["owners"]?.DeepClone();
        o["notes"] = r["notes"]?.DeepClone();
        var ran = r["settings"] is JsonValue sv && JsonNode.Parse((string)sv!) is JsonObject so ? DaylightSettings.Read(so, new DaylightSettings()) : s;
        o["ranWith"] = ran.ToJson();
        static double R(double x, int d) => Math.Round(x, d);
        o["positions"] = new JsonArray(cells.SelectMany(c => new[] { R(c.P.X, 3), R(c.P.Y, 3), R(c.P.Z, 3) }).Select(x => (JsonNode)x).ToArray());
        o["normals"] = new JsonArray(cells.SelectMany(c => new[] { R(c.N.X, 2), R(c.N.Y, 2), R(c.N.Z, 2) }).Select(x => (JsonNode)x).ToArray());
        o["values"] = new JsonArray(cells.Select(c => (JsonNode)R(c.Value, 3)).ToArray());
        o["owner"] = new JsonArray(cells.Select(c => (JsonNode)c.Owner).ToArray());
        if (ran.Target != null) o["reach"] = new JsonArray(cells.Select(c => (JsonNode)(ran.Reaches(c.Value, c.Share) ? 1 : 0)).ToArray());
        return o;
    }

    /// <summary>The cells as CSV (BimGo's columns): cell, surface, element or room, its name, X Y Z (model), the normal, the value and, with a target, whether it reaches it.</summary>
    static string Csv(IModelView m, Entity e)
    {
        if (e.Attrs["result"] is not JsonObject r) throw new CommandException("Run the study first.");
        var owners = (r["owners"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var ran = r["settings"] is JsonValue sv && JsonNode.Parse((string)sv!) is JsonObject so ? DaylightSettings.Read(so, new DaylightSettings()) : DaylightStudies.SettingsOf(e);
        var sb = new StringBuilder();
        sb.Append($"cell,surface,id,name,x,y,z,nx,ny,nz,value ({ran.Unit})");
        if (ran.Mode == DaylightSettings.Illuminance) sb.Append(",share of times");
        if (ran.Target != null) sb.Append(",pass");
        sb.Append('\n');
        var cells = Cells(r);
        static string Q(string? x) => x == null ? "" : x.Contains(',') || x.Contains('"') ? $"\"{x.Replace("\"", "\"\"")}\"" : x;
        for (var i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            var o = c.Owner < owners.Count ? owners[c.Owner] : null;
            sb.Append(CultureInfo.InvariantCulture, $"{i + 1},{(string?)o?["kind"]},{(string?)o?["id"]},{Q((string?)o?["name"])},{F(c.P.X, "0.###")},{F(c.P.Y, "0.###")},{F(c.P.Z, "0.###")},{F(c.N.X, "0.##")},{F(c.N.Y, "0.##")},{F(c.N.Z, "0.##")},{F(c.Value, "0.###")}");
            if (ran.Mode == DaylightSettings.Illuminance) sb.Append(',').Append(F(c.Share, "0.###"));
            if (ran.Target != null) sb.Append(',').Append(ran.Reaches(c.Value, c.Share) ? "yes" : "no");
            sb.Append('\n');
        }
        return sb.ToString();
    }

    // ─── Plans ───────────────────────────────────────────────────────────

    /// <summary>
    /// The map on each room's floor in the plans of its storey (and the up faces of picked elements there), drawn by the engine under
    /// the model's lines so sheets and the PDF print it, with its legend beside it: the study shown on plans that ran last.
    /// </summary>
    sealed class PlanMaps : IViewAnnotations
    {
        public IEnumerable<ViewMark> Marks(ViewContext c)
        {
            if (c.Kind != "plan") yield break;
            var m = c.Model;
            var storeyId = c.View.Str("storeyId");
            if (storeyId == null) yield break;
            var shown = m.OfClass(DaylightStudies.Class)
                .Where(e => e.Attrs["result"] is JsonObject && DaylightStudies.SettingsOf(e).OnPlans)
                .OrderByDescending(e => (string?)e.Attrs["result"]!["date"], StringComparer.Ordinal);
            foreach (var e in shown)
            {
                var r = (JsonObject)e.Attrs["result"]!;
                var owners = (r["owners"] as JsonArray ?? []).OfType<JsonObject>().ToList();
                var mine = owners.Select(o => (string?)o["storeyId"] == storeyId).ToArray();
                if (!mine.Any(x => x)) continue;
                var ran = r["settings"] is JsonValue sv && JsonNode.Parse((string)sv!) is JsonObject so ? DaylightSettings.Read(so, new DaylightSettings()) : DaylightStudies.SettingsOf(e);
                var g = Json.Number(r["grid"]) ?? ran.Grid;
                var fills = new Dictionary<string, List<IReadOnlyList<Vec2>>>();
                // A room's cells cut to its outline, so the map stops at its walls' faces.
                var outlines = owners.Select((o, k) => mine[k] && (string?)o["kind"] == "room" && m.Get((string?)o["id"] ?? "") is { } room ? Lapin.Architecture.Rooms.Of(room, m, c.Geometry) : null).ToArray();
                Vec2 lo = new(double.MaxValue, double.MaxValue), hi = new(double.MinValue, double.MinValue);
                foreach (var cell in Cells(r))
                {
                    if (cell.Owner >= mine.Length || !mine[cell.Owner] || cell.N.Z < 0.5) continue;
                    var colour = ran.Target != null ? ran.Reaches(cell.Value, cell.Share) ? DaylightMath.Pass : DaylightMath.Fail
                        : DaylightMath.Hex(DaylightMath.Ladybug[DaylightMath.Step(cell.Value, ran.LegendMax)]);
                    var h = g / 2;
                    var p = cell.P;
                    IReadOnlyList<Vec2> square = [new(p.X - h, p.Y - h), new(p.X + h, p.Y - h), new(p.X + h, p.Y + h), new(p.X - h, p.Y + h)];
                    if (outlines[cell.Owner] is { } outline && !square.All(outline.Holds))
                        square = Polygon2.ClipBox(outline.Outer, p.X - h, p.Y - h, p.X + h, p.Y + h);
                    if (square.Count < 3) continue;
                    var loop = square.Select(v => c.Map(new Vec3(v.X, v.Y, p.Z))).ToArray();
                    (fills.TryGetValue(colour, out var l) ? l : fills[colour] = []).Add(loop);
                    foreach (var v in loop) { lo = new(Math.Min(lo.X, v.X), Math.Min(lo.Y, v.Y)); hi = new(Math.Max(hi.X, v.X), Math.Max(hi.Y, v.Y)); }
                }
                if (fills.Count == 0) continue;
                var mark = new ViewMark(null) { Under = true };
                foreach (var (colour, loops) in fills) mark.Fills.Add((loops, colour));
                yield return mark;
                yield return Legend(c, e, ran, owners, mine, new Vec2(lo.X, lo.Y), DaylightStudies.Stale(m, e));
                yield break;
            }
        }

        /// <summary>The legend under the map's left corner: the study's title, its steps (or pass and fail) and the rooms' means.</summary>
        static ViewMark Legend(ViewContext c, Entity e, DaylightSettings s, List<JsonObject> owners, bool[] mine, Vec2 corner, bool stale)
        {
            var mm = c.Mm;
            var text = 2.0;
            var at = corner - new Vec2(0, 8 * mm);
            var mark = new ViewMark(null);
            var unit = s.Unit;
            var kind = s.Mode switch { DaylightSettings.Factor => "Daylight factor", DaylightSettings.Illuminance => "Mean illuminance", _ => "Sun hours" };
            var title = (e.Name ?? "").StartsWith(kind, StringComparison.OrdinalIgnoreCase) ? $"{e.Name} ({unit})" : $"{e.Name}: {kind} ({unit})";
            mark.Text(new PenText(at, title + (stale ? " – out of date" : ""), text, 0, "start", "top", Bold: true), stale ? "#c0392b" : "#000000");
            var y = at.Y - 5 * mm;
            var box = 4 * mm;
            void Swatch(string colour, string label)
            {
                mark.Fills.Add(([new[] { new Vec2(at.X, y - box), new Vec2(at.X + box, y - box), new Vec2(at.X + box, y), new Vec2(at.X, y) }], colour));
                mark.Polyline([new Vec2(at.X, y - box), new Vec2(at.X + box, y - box), new Vec2(at.X + box, y), new Vec2(at.X, y)], true, "DAYLIGHT", 0.13);
                mark.Text(new PenText(new Vec2(at.X + box + 2 * mm, y - box / 2), label, text, 0, "start", "middle"));
                y -= box + 1 * mm;
            }
            if (s.Target is { } t)
            {
                var what = s.Mode == DaylightSettings.Illuminance ? $"≥ {F(t)} {unit} for {F(s.TimeShare)} % of the daylight hours" : $"≥ {F(t)} {unit}";
                Swatch(DaylightMath.Pass, $"Reaches the target ({what})");
                Swatch(DaylightMath.Fail, "Below the target");
            }
            else
            {
                var step = s.LegendMax / DaylightMath.Ladybug.Length;
                for (var k = DaylightMath.Ladybug.Length - 1; k >= 0; k--)
                    Swatch(DaylightMath.Hex(DaylightMath.Ladybug[k]), k == DaylightMath.Ladybug.Length - 1 ? $"≥ {F(k * step)} {unit}" : $"{F(k * step)}–{F((k + 1) * step)} {unit}");
            }
            y -= 2 * mm;
            for (var k = 0; k < owners.Count; k++)
            {
                if (!mine[k] || Json.Number(owners[k]["mean"]) is not { } mean) continue;
                var verdict = owners[k]["pass"] is JsonValue pv && pv.TryGetValue<bool>(out var pass) ? pass ? " – passes" : " – fails" : "";
                mark.Text(new PenText(new Vec2(at.X, y), $"{(string?)owners[k]["name"]}: mean {F(mean, s.Mode == DaylightSettings.Illuminance ? "0" : "0.0")} {unit}{verdict}", text, 0, "start", "top"));
                y -= 4 * mm;
            }
            mark.Text(new PenText(new Vec2(at.X, y), "Indicative, not a compliance check", 1.8, 0, "start", "top", Italic: true), "#555555");
            return mark;
        }
    }

    // ─── Schedule ────────────────────────────────────────────────────────

    /// <summary>The rooms' daylight (on sheets and in the PDF, as other schedules): a schedule naming a study (<c>studyId</c>) shows it, else the one that ran last.</summary>
    sealed class RoomSchedule : IScheduleSource
    {
        public string Kind => "daylightRooms";
        public string Label => "Daylight by room";

        public ScheduleGrid Grid(IQueryContext q) => Grid(q, null, true);

        public ScheduleGrid Grid(IQueryContext q, Entity schedule) => Grid(q, (Entity?)schedule, true);

        ScheduleGrid Grid(IQueryContext q, Entity? schedule, bool _)
        {
            var m = q.Model;
            var e = (schedule?.Str("studyId") is { } id ? m.Get(id) : null) is { Class: DaylightStudies.Class } named ? named
                : m.OfClass(DaylightStudies.Class).Where(x => x.Attrs["result"] is JsonObject).MaxBy(x => (string?)x.Attrs["result"]!["date"], StringComparer.Ordinal);
            string[] columns = ["Room", "Storey", "Study", "Mean", "Minimum", "Maximum", "Uniformity", "Reaching the target (% of area)", "Verdict"];
            if (e?.Attrs["result"] is not JsonObject r) return new ScheduleGrid(Label, columns, [["No daylight study has run.", "", "", "", "", "", "", "", ""]]);
            var ran = r["settings"] is JsonValue sv && JsonNode.Parse((string)sv!) is JsonObject so ? DaylightSettings.Read(so, new DaylightSettings()) : DaylightStudies.SettingsOf(e);
            var unit = ran.Unit;
            string N(JsonNode? n, string f) => Json.Number(n) is { } d ? $"{F(d, f)} {unit}" : "–";
            var format = ran.Mode == DaylightSettings.Illuminance ? "0" : "0.0#";
            var rows = new List<IReadOnlyList<string>>();
            var keys = new List<string?>();
            foreach (var o in (r["owners"] as JsonArray ?? []).OfType<JsonObject>())
            {
                rows.Add([(string?)o["name"] ?? "", (string?)o["storeyId"] is { } st ? m.Get(st)?.Name ?? "" : "", e.Name ?? "", N(o["mean"], format), N(o["min"], format), N(o["max"], format),
                    Json.Number(o["uniformity"]) is { } u ? F(u, "0.00") : "–", Json.Number(o["reach"]) is { } re ? F(re, "0.#") : "–",
                    o["pass"] is JsonValue pv && pv.TryGetValue<bool>(out var pass) ? pass ? "Pass" : "Fail" : "–"]);
                keys.Add((string?)o["id"]);
            }
            var stale = DaylightStudies.Stale(m, e);
            rows.Add([Notice + (stale ? " The study is out of date: the model or its settings changed since it ran." : ""), "", "", "", "", "", "", "", ""]);
            keys.Add(null);
            return new ScheduleGrid(Label, columns, rows, keys);
        }
    }
}
