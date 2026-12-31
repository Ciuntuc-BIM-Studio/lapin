using System.Globalization;

namespace Lapin.Platform.Lighting;

/// <summary>
/// A EULUMDAT photometric file (.ldt), parsed after its public description (the format of 1990, as lighting programs and
/// makers' catalogues write it; forum topic 660, decision 5067); no library. One value per line:
/// <list type="number">
/// <item>Lines 1–26: the maker, the type (Ityp), the symmetry (Isym), the number of C planes (Mc) and their step (Dc), the
/// number of intensities per plane (Ng) and their step (Dg), the report, the luminaire's name, number and file, the date, its
/// sizes and its luminous area's (mm), the downward flux fraction and light output ratio (%), the intensities' conversion factor,
/// the tilt while measured, and the number of lamp sets (n).</item>
/// <item>Then per lamp set six lines: the number of lamps (negative for absolute photometry), their type, their total flux (lm),
/// their colour or colour temperature, their colour rendering and their watts.</item>
/// <item>Then the ten direct ratios, the Mc C angles, the Ng gamma angles (0° straight down, as IES type C), and the intensities in
/// cd per 1000 lm of the lamps, plane by plane for the planes the symmetry needs: Isym 0 all of them, 1 one plane (the same all
/// round), 2 C 0–180 (mirrored about the C 0–180 plane), 3 C 270–90 through C 0 (mirrored about the C 90–270 plane), 4 C 0–90
/// (mirrored about both).</item>
/// </list>
/// The intensities in candela are those values × the lamp sets' flux / 1000 (the conversion factor applied), so the luminaire's
/// output is its light output ratio of the lamps' flux, as the makers state it.
/// </summary>
public sealed class LdtData
{
    public const int MaxChars = 1024 * 1024;
    public string Company { get; private set; } = "";
    public string Luminaire { get; private set; } = "";
    public int Type { get; private set; }
    public int Symmetry { get; private set; }
    public double[] CAngles { get; private set; } = [];
    public double[] GammaAngles { get; private set; } = [];
    /// <summary>The planes given (C angle, then cd at each gamma angle), the conversion factor and the lamps' flux applied.</summary>
    public List<(double C, double[] Cd)> Planes { get; } = [];
    /// <summary>The lamp sets' flux together (lm).</summary>
    public double LampLumens { get; private set; }
    public double LightOutputRatio { get; private set; }
    /// <summary>The first lamp set's colour temperature when it says one (3000K, 4000 K, an 830's 3000), else null.</summary>
    public double? Kelvin { get; private set; }
    public double Watts { get; private set; }

    /// <summary>Whether a text looks like a EULUMDAT file rather than an IES one: no TILT line, and its counts where the format has them.</summary>
    public static bool Looks(string? text) =>
        text != null && !text.Contains("TILT", StringComparison.OrdinalIgnoreCase) && Parse(text, out _) != null;

    static bool Num(string s, out double v) =>
        double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && double.IsFinite(v);

    public static LdtData? Parse(string? text, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(text)) { error = "The file is empty."; return null; }
        if (text.Length > MaxChars) { error = "The file is too big for an .ldt file."; return null; }
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var i = 0;
        string Line() => i < lines.Length ? lines[i++] : "";
        bool Number(out double v) => Num(Line(), out v);
        var d = new LdtData { Company = Line().Trim() };
        if (!Number(out var ityp) || !Number(out var isym) || !Number(out var mc) || !Number(out var dc) || !Number(out var ng) || !Number(out var dg))
        {
            error = "Not a EULUMDAT file (its type, symmetry and angle counts are not on lines 2–7).";
            return null;
        }
        if (isym is < 0 or > 4 || mc is < 1 or > 721 || ng is < 2 or > 721 || mc != Math.Floor(mc) || ng != Math.Floor(ng))
        {
            error = "Damaged EULUMDAT header (symmetry or angle counts).";
            return null;
        }
        d.Type = (int)ityp;
        d.Symmetry = (int)isym;
        Line(); // measurement report
        d.Luminaire = Line().Trim();
        Line(); Line(); Line(); // luminaire number, file name, date
        for (var k = 0; k < 9; k++) Line(); // the luminaire's and its luminous area's sizes (mm)
        if (!Number(out _) || !Number(out var lor) || !Number(out var factor) || !Number(out _))
        {
            error = "Damaged EULUMDAT header (flux fraction, light output ratio, conversion factor, tilt).";
            return null;
        }
        d.LightOutputRatio = lor;
        if (!Number(out var sets) || sets is < 1 or > 20 || sets != Math.Floor(sets)) { error = "Damaged EULUMDAT lamp data (the number of lamp sets)."; return null; }
        double flux = 0;
        for (var k = 0; k < (int)sets; k++)
        {
            if (!Number(out _)) { error = "Damaged EULUMDAT lamp data (the number of lamps)."; return null; }
            Line(); // lamp type
            if (!Number(out var f) || f < 0) { error = "Damaged EULUMDAT lamp data (the lamps' flux)."; return null; }
            flux += f;
            var colour = Line();
            if (k == 0) d.Kelvin = KelvinOf(colour);
            Line(); // colour rendering
            if (Number(out var w) && k == 0) d.Watts = w;
        }
        d.LampLumens = flux;
        for (var k = 0; k < 10; k++) Line(); // direct ratios
        // The rest are numbers, one a line (some files put several on one: read by tokens).
        var numbers = new List<double>();
        for (; i < lines.Length; i++)
            foreach (var token in lines[i].Split([' ', '\t', ';'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Num(token, out var v)) { error = $"Unreadable number „{(token.Length > 20 ? token[..20] + "…" : token)}” in the photometric data."; return null; }
                numbers.Add(v);
            }
        int nc = (int)mc, nGamma = (int)ng;
        var (first, count) = PlanesOf(d.Symmetry, nc);
        if (numbers.Count < nc + nGamma + count * nGamma) { error = "The file ends before all its intensities."; return null; }
        d.CAngles = [.. numbers.Take(nc)];
        d.GammaAngles = [.. numbers.Skip(nc).Take(nGamma)];
        static bool Increasing(double[] a) { for (var k = 1; k < a.Length; k++) if (!(a[k] > a[k - 1])) return false; return true; }
        if (!Increasing(d.GammaAngles) || d.GammaAngles[0] < -0.01 || d.GammaAngles[^1] > 180.01 || (nc > 1 && !Increasing(d.CAngles)) || d.CAngles[0] < -0.01 || d.CAngles[^1] > 360.01)
        {
            error = "The angles are out of order or out of range.";
            return null;
        }
        var scale = (factor > 0 ? factor : 1) * flux / 1000;
        var at = nc + nGamma;
        for (var k = 0; k < count; k++)
        {
            var cd = new double[nGamma];
            for (var g = 0; g < nGamma; g++) cd[g] = Math.Max(0, numbers[at++]) * scale;
            d.Planes.Add((d.CAngles[(first + k) % nc], cd));
        }
        return d;
    }

    /// <summary>The planes a symmetry gives (the index of the first in the C angles, how many), by EULUMDAT's Mc1 and Mc2.</summary>
    static (int First, int Count) PlanesOf(int isym, int mc) => isym switch
    {
        1 => (0, 1),
        2 => (0, mc / 2 + 1),
        3 => (3 * mc / 4, mc / 2 + 1),
        4 => (0, mc / 4 + 1),
        _ => (0, mc),
    };

    /// <summary>A colour temperature in a lamp's colour field: a number of kelvins (2700K, 4000 K), or an 830's or 940's last two digits × 100.</summary>
    static double? KelvinOf(string s)
    {
        var m = System.Text.RegularExpressions.Regex.Match(s, @"(\d{4,5})\s*K", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (m.Success && double.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var k) && k is >= 1000 and <= 12000) return k;
        var code = System.Text.RegularExpressions.Regex.Match(s.Trim(), @"^[789](\d\d)$");
        if (code.Success && int.TryParse(code.Groups[1].Value, CultureInfo.InvariantCulture, out var cc) && cc is >= 10 and <= 99) return cc * 100;
        return null;
    }

    /// <summary>Candela at an angle (gamma from straight down, C round it), the symmetry expanded, linear between the file's angles; 0 past its gamma range.</summary>
    public double Candela(double gamma, double c)
    {
        if (gamma < GammaAngles[0] - 1e-3 || gamma > GammaAngles[^1] + 1e-3) return 0;
        c %= 360;
        if (c < 0) c += 360;
        if (Planes.Count == 1) return Along(Planes[0].Cd, gamma);
        switch (Symmetry)
        {
            case 2: if (c > 180) c = 360 - c; break;                                   // mirrored about the C 0–180 plane
            case 3: if (c > 90 && c < 270) c = c <= 180 ? 180 - c : 540 - c; break;     // about the C 90–270 plane: C 270–90 through 0
            case 4: c %= 180; if (c > 90) c = 180 - c; break;                           // about both
        }
        // The planes in order round from the first given, wrapping (Isym 3 runs 270 → 360 → 90).
        var list = Planes.Select(p => (C: Symmetry == 3 && p.C >= 270 - 1e-6 ? p.C - 360 : p.C, p.Cd)).OrderBy(p => p.C).ToList();
        var cc = Symmetry == 3 && c >= 270 - 1e-6 ? c - 360 : c;
        if (cc <= list[0].C) return Symmetry == 0 ? Wrap(list, cc + 360, gamma) : Along(list[0].Cd, gamma);
        if (cc >= list[^1].C) return Symmetry == 0 ? Wrap(list, cc, gamma) : Along(list[^1].Cd, gamma);
        var j = 0;
        while (j < list.Count - 2 && list[j + 1].C < cc) j++;
        var t = Math.Clamp((cc - list[j].C) / (list[j + 1].C - list[j].C), 0, 1);
        return Lerp(Along(list[j].Cd, gamma), Along(list[j + 1].Cd, gamma), t);
    }

    /// <summary>Between the last plane and the first one round again (a full file without its 360°).</summary>
    double Wrap(List<(double C, double[] Cd)> list, double c, double gamma)
    {
        var span = list[0].C + 360 - list[^1].C;
        if (span < 1e-6) return Along(list[^1].Cd, gamma);
        return Lerp(Along(list[^1].Cd, gamma), Along(list[0].Cd, gamma), Math.Clamp((c - list[^1].C) / span, 0, 1));
    }

    double Along(double[] cd, double g)
    {
        var a = GammaAngles;
        if (g <= a[0]) return cd[0];
        if (g >= a[^1]) return cd[^1];
        var i = 0;
        while (i < a.Length - 2 && a[i + 1] < g) i++;
        return Lerp(cd[i], cd[i + 1], Math.Clamp((g - a[i]) / (a[i + 1] - a[i]), 0, 1));
    }

    static double Lerp(double a, double b, double t) => a + (b - a) * t;

    /// <summary>The luminaire's output (lm): its candela integrated over the sphere.</summary>
    public double TotalLumens()
    {
        const int G = 360, C = 72;
        double sum = 0, dG = Math.PI / G, dC = 2 * Math.PI / C;
        for (var i = 0; i < G; i++)
        {
            var gamma = (i + 0.5) * dG;
            var band = Math.Sin(gamma) * dG * dC;
            for (var j = 0; j < C; j++) sum += Candela(gamma * 180 / Math.PI, (j + 0.5) * 360.0 / C) * band;
        }
        return sum;
    }
}
