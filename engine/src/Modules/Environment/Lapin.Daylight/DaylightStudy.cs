using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Daylight;

/// <summary>
/// A daylight study's settings, kept on its <c>LapinDaylightStudy</c> (a resource, not part of the model a clash or a daylight run
/// hashes): what it computes, when, on what, its grid and its target. Values out of range are clamped as BimGo's study panel
/// clamps them; what is not given keeps the mode's default. The targets are the user's; the presets are indicative design
/// indicators after Order MS 119/2014 art. 3, SR EN 17037 and BimGo, never a compliance check.
/// </summary>
public sealed record DaylightSettings
{
    public const string SunHours = "sunHours", Factor = "daylightFactor", Illuminance = "illuminance";
    public static readonly string[] Modes = [SunHours, Factor, Illuminance];
    public static readonly double[] Grids = [0.1, 0.25, 0.5, 1];
    public static readonly int[] Steps = [5, 10, 15];
    public static readonly int[] RayCounts = [128, 256, 512];
    /// <summary>At most this many cells in one study (issue #11).</summary>
    public const int MaxCells = 80_000;
    /// <summary>At most this many cell × time values in one illuminance run.</summary>
    public const int MaxLuxValues = 20_000_000;

    public string Mode { get; init; } = SunHours;
    /// <summary>The day (yyyy-MM-dd) and, for sun hours, the last day of a range (each value then the mean of its days) and the days between samples.</summary>
    public DateOnly Date { get; init; } = new(DateTime.UtcNow.Year, 12, 21);
    public DateOnly? DateTo { get; init; }
    public int EveryDays { get; init; } = 7;
    /// <summary>The time range (local hours) and the step between suns (minutes; each sample in the middle of its step).</summary>
    public double From { get; init; }
    public double To { get; init; } = 24;
    public int Step { get; init; } = 10;
    /// <summary>The place's hours from UTC and its summer time (null: <see cref="Sun"/>'s defaults for the project's place).</summary>
    public double? UtcOffset { get; init; }
    public bool? SummerTime { get; init; }
    /// <summary>The grid (m) and the working plane over a room's floor (m).</summary>
    public double Grid { get; init; } = 0.25;
    public double WorkPlane { get; init; } = 0.7;
    /// <summary>Whether glass stops direct sun (sun hours; off: the sun passes through glazing).</summary>
    public bool GlassBlocks { get; init; }
    /// <summary>Daylight modes: rays a cell casts over its hemisphere, direct sun (illuminance), the room's reflectances.</summary>
    public int Rays { get; init; } = 256;
    public bool DirectSun { get; init; } = true;
    public double Ceiling { get; init; } = DaylightMath.CeilingReflectance;
    public double Walls { get; init; } = DaylightMath.WallReflectance;
    public double Floor { get; init; } = DaylightMath.FloorReflectance;
    /// <summary>
    /// The target: a cell reaches it at <see cref="Target"/> (hours, % or lux; an illuminance cell for at least <see cref="TimeShare"/>
    /// of the samples); a room passes when <see cref="AreaShare"/> % of its cells reach it, 0 meaning somewhere in it. Null: none.
    /// </summary>
    public double? Target { get; init; } = 1.5;
    public double AreaShare { get; init; }
    public double TimeShare { get; init; } = 50;
    /// <summary>The preset it came from (a name the interface shows), null for the user's own.</summary>
    public string? Preset { get; init; }
    /// <summary>What it studies: rooms (none: every room of <see cref="StoreyId"/>, or of the project) and picked elements' faces.</summary>
    public IReadOnlyList<string> Rooms { get; init; } = [];
    public string? StoreyId { get; init; }
    public IReadOnlyList<string> Elements { get; init; } = [];
    /// <summary>Whether plans of its rooms' storeys draw it (on sheets and in the PDF too).</summary>
    public bool OnPlans { get; init; } = true;

    public string Unit => Mode switch { Factor => "%", Illuminance => "lx", _ => "h" };
    public double LegendMax => Mode switch { Factor => DaylightMath.FactorLegendMax, Illuminance => DaylightMath.LuxLegendMax, _ => DaylightMath.HoursLegendMax };

    /// <summary>The presets (indicative): a mode, a day, a target and the share of a room that must reach it.</summary>
    public static readonly (string Key, string Label, DaylightSettings Settings)[] Presets =
    [
        ("order119", "Order MS 119/2014 art. 3: 1½ h of sun on the winter solstice", new DaylightSettings { Mode = SunHours, Date = Day(12, 21), Target = 1.5, AreaShare = 0, Preset = "order119" }),
        ("en17037-sun", "SR EN 17037 sunlight exposure (minimum): 1.5 h on a day from 1 February to 21 March", new DaylightSettings { Mode = SunHours, Date = Day(3, 21), Target = 1.5, AreaShare = 0, Preset = "en17037-sun" }),
        ("df2", "Daylight factor of 2 % over half the room", new DaylightSettings { Mode = Factor, Target = 2, AreaShare = 50, Preset = "df2" }),
        ("en17037-lux", "SR EN 17037 illuminance (minimum): 300 lx over half the room for half the daylight hours", new DaylightSettings { Mode = Illuminance, Date = Day(3, 21), Target = 300, AreaShare = 50, TimeShare = 50, Preset = "en17037-lux" }),
    ];

    static DateOnly Day(int month, int day) => new(DateTime.UtcNow.Year, month, day);

    /// <summary>The default target of a mode (BimGo's: 2 h, 2 %, 300 lx) and the share of a room that must reach it.</summary>
    public static (double Target, double AreaShare) DefaultTarget(string mode) => mode switch { Factor => (2, 50), Illuminance => (300, 50), _ => (1.5, 0) };

    /// <summary>Settings read from a study's attributes, or from a command's arguments over <paramref name="old"/>.</summary>
    public static DaylightSettings Read(JsonObject a, DaylightSettings? old = null)
    {
        var s = old ?? new DaylightSettings();
        if ((string?)a["preset"] is { Length: > 0 } preset && old == null)
            s = Presets.FirstOrDefault(p => p.Key == preset).Settings ?? throw new CommandException("There is no such preset.");
        var mode = (string?)a["mode"] ?? s.Mode;
        if (!Modes.Contains(mode)) throw new CommandException("A study is sunHours, daylightFactor or illuminance.");
        if (mode != s.Mode && !a.ContainsKey("target"))
        {
            var (t, share) = DefaultTarget(mode);
            s = s with { Target = s.Target == null ? null : t, AreaShare = share };
        }
        double N(string key, double fallback, double min, double max) =>
            a.ContainsKey(key) ? Json.Number(a[key]) is { } v && double.IsFinite(v) ? Math.Clamp(v, min, max) : throw new CommandException($"{key} is a number.") : fallback;
        bool B(string key, bool fallback) => a[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;
        DateOnly? D(string key) => (string?)a[key] is { Length: > 0 } t
            ? DateOnly.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : throw new CommandException("A date is yyyy-MM-dd.")
            : null;
        List<string> Ids(string key, IReadOnlyList<string> fallback) => a.ContainsKey(key) ? (a[key] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [] : [.. fallback];

        var from = N("from", s.From, 0, 23.75);
        var to = N("to", s.To, 0.25, 24);
        if (to <= from) to = Math.Min(24, from + 0.25);
        var date = D("date") ?? s.Date;
        var dateTo = a.ContainsKey("dateTo") ? D("dateTo") : s.DateTo;
        if (dateTo != null && dateTo <= date) dateTo = null;
        var target = a.ContainsKey("target") ? a["target"] is null ? null : (double?)N("target", 0, 0, 100_000) : s.Target;
        return s with
        {
            Mode = mode, Date = date, DateTo = dateTo, EveryDays = (int)N("everyDays", s.EveryDays, 1, 31),
            From = from, To = to,
            Step = Steps.OrderBy(x => Math.Abs(x - N("step", s.Step, 1, 60))).First(),
            UtcOffset = a.ContainsKey("utcOffset") ? a["utcOffset"] is null ? null : N("utcOffset", 0, -12, 14) : s.UtcOffset,
            SummerTime = a.ContainsKey("summerTime") ? a["summerTime"] is null ? null : B("summerTime", false) : s.SummerTime,
            Grid = Grids.OrderBy(x => Math.Abs(x - N("grid", s.Grid, 0.05, 2))).First(),
            WorkPlane = N("workPlane", s.WorkPlane, 0, 2),
            GlassBlocks = B("glassBlocks", s.GlassBlocks),
            Rays = RayCounts.OrderBy(x => Math.Abs(x - N("rays", s.Rays, 1, 4096))).First(),
            DirectSun = B("directSun", s.DirectSun),
            Ceiling = N("ceiling", s.Ceiling, 0.05, 0.9), Walls = N("walls", s.Walls, 0.05, 0.9), Floor = N("floor", s.Floor, 0.05, 0.9),
            Target = target, AreaShare = N("areaShare", s.AreaShare, 0, 100), TimeShare = N("timeShare", s.TimeShare, 1, 100),
            Preset = a.ContainsKey("preset") ? (string?)a["preset"] : s.Preset,
            Rooms = Ids("rooms", s.Rooms), Elements = Ids("elements", s.Elements),
            StoreyId = a.ContainsKey("storeyId") ? (string?)a["storeyId"] is { Length: > 0 } st ? st : null : s.StoreyId,
            OnPlans = B("onPlans", s.OnPlans),
        };
    }

    public JsonObject ToJson() => new()
    {
        ["mode"] = Mode, ["date"] = Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["dateTo"] = DateTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ["everyDays"] = EveryDays, ["from"] = From, ["to"] = To, ["step"] = Step, ["utcOffset"] = UtcOffset, ["summerTime"] = SummerTime,
        ["grid"] = Grid, ["workPlane"] = WorkPlane, ["glassBlocks"] = GlassBlocks, ["rays"] = Rays, ["directSun"] = DirectSun,
        ["ceiling"] = Ceiling, ["walls"] = Walls, ["floor"] = Floor,
        ["target"] = Target, ["areaShare"] = AreaShare, ["timeShare"] = TimeShare, ["preset"] = Preset,
        ["rooms"] = new JsonArray(Rooms.Select(x => (JsonNode)x).ToArray()), ["storeyId"] = StoreyId,
        ["elements"] = new JsonArray(Elements.Select(x => (JsonNode)x).ToArray()), ["onPlans"] = OnPlans,
    };

    /// <summary>Whether a cell's value reaches the target (with a hair of slack for the samples' rounding); an illuminance cell by its share of the times.</summary>
    public bool Reaches(double value, double timeShare) =>
        Target is { } t && (Mode == Illuminance ? timeShare * 100 >= TimeShare - 1e-6 : value >= t - 1e-4);
}

/// <summary>The study entity: its class, its settings and its last run.</summary>
public static class DaylightStudies
{
    public const string Class = "LapinDaylightStudy";

    public static DaylightSettings SettingsOf(Entity e) => e.Attrs["settings"] is JsonObject s ? DaylightSettings.Read(s, new DaylightSettings()) : new DaylightSettings();

    /// <summary>Whether a study's last run is out of date: the model or its settings changed since (or it never ran).</summary>
    public static bool Stale(IModelView m, Entity e, string? hash = null) =>
        e.Attrs["result"] is not JsonObject r || (string?)r["hash"] != (hash ?? Lapin.Platform.Coordination.ClashReports.ModelHash(m)) || (string?)r["settings"] != SettingsOf(e).ToJson().ToJsonString();
}
