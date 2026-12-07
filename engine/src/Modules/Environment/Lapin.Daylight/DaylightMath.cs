using Lapin.Geometry;

namespace Lapin.Daylight;

/// <summary>
/// The daylight studies' maths (docs/plan-visualisation.md §5), after BimGo's <c>Scene/Daylight.cs</c> and <c>Scene/SunHours.cs</c>
/// (MIT-0), their constants kept:
/// <list type="bullet">
/// <item>a fixed sky of 192 patches (8 altitude bands of 11.25° × 24 azimuth bins of 15°, Z up): a cell's rays are binned into
/// patches once, then any sky (overcast, or the clear sky at each time) is a 192-term sum;</item>
/// <item>the CIE overcast sky, L ∝ (1 + 2 sin α) / 3, and the CIE clear sky scaled to the IES clear-sky diffuse horizontal
/// illuminance (800 + 15 500 √sin α), the sun's direct normal illuminance 127 500 · e^(−0.21 / sin α);</item>
/// <item>cosine-weighted Hammersley directions (with N of them the illuminance from a luminance field is π/N · Σ L);</item>
/// <item>the BRE split-flux internally reflected component, IRC = τ W / (A (1 − R)) · (C Rfw + 5 Rcw), C = 39, τ = 0.85 in
/// BRE's formula (Lapin passes the windows' own visible transmittance);</item>
/// <item>Ladybug's 10-colour legend.</item>
/// </list>
/// Early design indicators (a geometric sky and sun component, one external bounce, an average internal reflection per room), not a
/// validated simulation such as Radiance.
/// </summary>
public static class DaylightMath
{
    public const int AltBands = 8, AzBins = 24, Patches = AltBands * AzBins;
    /// <summary>The visible transmittance of glass that says nothing of its own (BimGo's one value for all glass).</summary>
    public const double GlassVlt = 0.7;
    /// <summary>The ground's reflectance outside, and the external obstructions' (other buildings, the model's own outer faces).</summary>
    public const double GroundReflectance = 0.2, ObstructionReflectance = 0.2;
    /// <summary>The standard reflectances of a room's ceiling, walls and floor, and of its glazing seen from inside.</summary>
    public const double CeilingReflectance = 0.7, WallReflectance = 0.5, FloorReflectance = 0.2, GlazingReflectance = 0.1;
    /// <summary>BRE's C for an unobstructed view (the split-flux formula's obstruction term), and its glass factor.</summary>
    public const double SplitFluxC = 39, SplitFluxTransmittance = 0.85;
    /// <summary>The legends' tops: sun hours (h), daylight factor (%), illuminance (lux).</summary>
    public const double HoursLegendMax = 7, FactorLegendMax = 5, LuxLegendMax = 2000;
    /// <summary>A sun this close to grazing a face (cos ≤ 0.02) lights nothing.</summary>
    public const double Grazing = 0.02;

    const double Band = Math.PI / 2 / AltBands;
    const double Bin = 2 * Math.PI / AzBins;

    // ─── Sky patches ─────────────────────────────────────────────────────

    /// <summary>The patch a direction above the horizon falls in; −1 at or below it.</summary>
    public static int PatchOf(Vec3 d)
    {
        if (d.Z <= 0) return -1;
        var altitude = Math.Asin(Math.Clamp(d.Z, 0, 1));
        var band = Math.Min(AltBands - 1, (int)(altitude / Band));
        var azimuth = Math.Atan2(d.Y, d.X);
        if (azimuth < 0) azimuth += 2 * Math.PI;
        var bin = Math.Min(AzBins - 1, (int)(azimuth / Bin));
        return band * AzBins + bin;
    }

    /// <summary>The unit direction through a patch's centre.</summary>
    public static Vec3 PatchCentre(int patch)
    {
        var altitude = (patch / AzBins + 0.5) * Band;
        var azimuth = (patch % AzBins + 0.5) * Bin;
        var c = Math.Cos(altitude);
        return new Vec3(c * Math.Cos(azimuth), c * Math.Sin(azimuth), Math.Sin(altitude));
    }

    /// <summary>A patch's solid angle (sr).</summary>
    public static double PatchSolidAngle(int patch)
    {
        var band = patch / AzBins;
        return Bin * (Math.Sin((band + 1) * Band) - Math.Sin(band * Band));
    }

    /// <summary>The illuminance a set of patch luminances gives an unobstructed horizontal plane: Σ L · sin α · Ω.</summary>
    public static double HorizontalIlluminance(double[] luminance)
    {
        var sum = 0.0;
        for (var p = 0; p < Patches; p++) sum += luminance[p] * PatchCentre(p).Z * PatchSolidAngle(p);
        return sum;
    }

    // ─── Skies ───────────────────────────────────────────────────────────

    /// <summary>The CIE overcast sky's luminance relative to the zenith: (1 + 2 sin α) / 3.</summary>
    public static double OvercastLuminance(Vec3 d) => (1 + 2 * Math.Max(0, d.Z)) / 3;

    /// <summary>The overcast sky's patch luminances, scaled so an unobstructed horizontal plane gets 1 (a daylight factor is then the illuminance).</summary>
    public static double[] OvercastPatches()
    {
        var l = new double[Patches];
        for (var p = 0; p < Patches; p++) l[p] = OvercastLuminance(PatchCentre(p));
        Scale(l, 1 / HorizontalIlluminance(l));
        return l;
    }

    /// <summary>
    /// The CIE clear sky's luminance relative to the zenith for a sky direction and the sun's (both unit, Z up):
    /// f(χ) φ(Z) / (f(Zs) φ(0)), f(χ) = 0.91 + 10 e^(−3χ) + 0.45 cos² χ, φ(Z) = 1 − e^(−0.32 / cos Z).
    /// </summary>
    public static double ClearLuminance(Vec3 d, Vec3 sun)
    {
        var cosZ = Math.Max(0.01, d.Z);
        var chi = Math.Acos(Math.Clamp(Vec3.Dot(d, sun), -1, 1));
        var zs = Math.Acos(Math.Clamp(sun.Z, -1, 1));
        var f = 0.91 + 10 * Math.Exp(-3 * chi) + 0.45 * Math.Cos(chi) * Math.Cos(chi);
        var fs = 0.91 + 10 * Math.Exp(-3 * zs) + 0.45 * Math.Cos(zs) * Math.Cos(zs);
        var phi = 1 - Math.Exp(-0.32 / cosZ);
        var phi0 = 1 - Math.Exp(-0.32);
        return f * phi / (fs * phi0);
    }

    /// <summary>The clear sky's patch luminances (cd/m²) for a sun, scaled to the clear-sky diffuse horizontal illuminance, which it returns (lux; 0 with the sun down).</summary>
    public static double ClearPatches(Vec3 sun, double[] luminance)
    {
        var diffuse = DiffuseHorizontalClear(sun.Z);
        if (diffuse <= 0) { Array.Clear(luminance); return 0; }
        for (var p = 0; p < Patches; p++) luminance[p] = ClearLuminance(PatchCentre(p), sun);
        Scale(luminance, diffuse / HorizontalIlluminance(luminance));
        return diffuse;
    }

    /// <summary>The clear sky's diffuse horizontal illuminance (lux, IES): 800 + 15 500 √(sin α); 0 with the sun down.</summary>
    public static double DiffuseHorizontalClear(double sinAltitude) => sinAltitude <= 0 ? 0 : 800 + 15500 * Math.Sqrt(sinAltitude);

    /// <summary>The sun's clear-sky direct normal illuminance (lux, IES): 127 500 · e^(−0.21 / sin α); 0 below 1°.</summary>
    public static double DirectNormalClear(double sinAltitude) => sinAltitude <= 0.0175 ? 0 : 127500 * Math.Exp(-0.21 / sinAltitude);

    static void Scale(double[] values, double factor)
    {
        for (var i = 0; i < values.Length; i++) values[i] *= factor;
    }

    // ─── Rays ────────────────────────────────────────────────────────────

    /// <summary>
    /// <paramref name="count"/> cosine-weighted directions over the hemisphere round +Z (Hammersley points: the same every run,
    /// evenly spread). With them the illuminance from a luminance field is π/N · Σ L(d).
    /// </summary>
    public static Vec3[] CosineDirections(int count)
    {
        var d = new Vec3[Math.Max(1, count)];
        for (var i = 0; i < d.Length; i++)
        {
            var u1 = (i + 0.5) / d.Length;
            var u2 = RadicalInverse((uint)i);
            double r = Math.Sqrt(u1), angle = 2 * Math.PI * u2;
            d[i] = new Vec3(r * Math.Cos(angle), r * Math.Sin(angle), Math.Sqrt(Math.Max(0, 1 - u1)));
        }
        return d;
    }

    static double RadicalInverse(uint bits)
    {
        bits = (bits << 16) | (bits >> 16);
        bits = ((bits & 0x55555555u) << 1) | ((bits & 0xAAAAAAAAu) >> 1);
        bits = ((bits & 0x33333333u) << 2) | ((bits & 0xCCCCCCCCu) >> 2);
        bits = ((bits & 0x0F0F0F0Fu) << 4) | ((bits & 0xF0F0F0F0u) >> 4);
        bits = ((bits & 0x00FF00FFu) << 8) | ((bits & 0xFF00FF00u) >> 8);
        return bits * 2.3283064365386963e-10;
    }

    // ─── Rooms ───────────────────────────────────────────────────────────

    /// <summary>
    /// The BRE split-flux internally reflected component (% of the outdoor horizontal illuminance):
    /// IRC = τ W / (A (1 − R)) · (C Rfw + 5 Rcw).
    /// </summary>
    /// <param name="windowArea">The glazed area W (m²).</param>
    /// <param name="totalArea">All the room's surfaces A, windows included (m²).</param>
    /// <param name="average">The area-weighted reflectance R of all of them.</param>
    /// <param name="lower">Rfw: the floor and the walls below the window's mid-height.</param>
    /// <param name="upper">Rcw: the ceiling and the walls above it.</param>
    /// <param name="transmittance">τ: BRE's 0.85 for clear glass, else the glazing's visible transmittance.</param>
    /// <param name="c">The obstruction term (39 unobstructed).</param>
    public static double InternalReflectedPercent(double windowArea, double totalArea, double average, double lower, double upper, double transmittance = SplitFluxTransmittance, double c = SplitFluxC)
    {
        if (windowArea <= 0 || totalArea <= 0) return 0;
        var r = Math.Clamp(average, 0, 0.95);
        return transmittance * windowArea / (totalArea * (1 - r)) * (c * Math.Clamp(lower, 0, 1) + 5 * Math.Clamp(upper, 0, 1));
    }

    /// <summary>The illuminance (lux) of light entering a room and landing on its floor first, spread by the split-flux rule: F · Rfw / (A (1 − R)).</summary>
    public static double FloorBounceLux(double flux, double totalArea, double average, double lower)
    {
        if (flux <= 0 || totalArea <= 0) return 0;
        return flux * Math.Clamp(lower, 0, 1) / (totalArea * (1 - Math.Clamp(average, 0, 0.95)));
    }

    /// <summary>A surface's reflectance from its colour: the relative luminance of the linear sRGB colour, kept within 0.05–0.9.</summary>
    public static double ReflectanceOf(byte r, byte g, byte b)
    {
        var y = 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
        return Math.Clamp(y, 0.05, 0.9);
        static double Linear(byte value)
        {
            var c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }

    // ─── Legend ──────────────────────────────────────────────────────────

    /// <summary>Ladybug's default legend colours, low to high.</summary>
    public static readonly (byte R, byte G, byte B)[] Ladybug =
    [
        (75, 107, 169), (115, 147, 202), (170, 200, 247), (193, 213, 208), (245, 239, 103),
        (252, 230, 74), (239, 156, 21), (234, 123, 0), (234, 74, 0), (234, 38, 0),
    ];

    /// <summary>The pass and fail colours of a study with a target.</summary>
    public const string Pass = "#33b85c", Fail = "#db3833";

    /// <summary>A value's legend colour (0 blue, <paramref name="max"/> and over red), between Ladybug's colours; RGB 0–255.</summary>
    public static (byte R, byte G, byte B) LegendColour(double value, double max)
    {
        var t = double.IsFinite(value) && max > 0 ? Math.Clamp(value / max, 0, 1) : 0;
        var position = t * (Ladybug.Length - 1);
        var i = Math.Min((int)position, Ladybug.Length - 2);
        var f = position - i;
        var (a, b) = (Ladybug[i], Ladybug[i + 1]);
        static byte L(byte x, byte y, double f) => (byte)Math.Round(x + (y - x) * f);
        return (L(a.R, b.R, f), L(a.G, b.G, f), L(a.B, b.B, f));
    }

    /// <summary>A value's colour in 10 steps (each step the Ladybug colour at its middle): how plans fill cells, a step a fill.</summary>
    public static int Step(double value, double max) =>
        double.IsFinite(value) && max > 0 ? Math.Clamp((int)(value / max * Ladybug.Length), 0, Ladybug.Length - 1) : 0;

    public static string Hex((byte R, byte G, byte B) c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";
}
