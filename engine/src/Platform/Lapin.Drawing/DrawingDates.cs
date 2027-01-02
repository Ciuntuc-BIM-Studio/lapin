using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Lapin.Drawing;

/// <summary>
/// A date as drawings write it (audit 22.11.2026 §4: "dd.MM.yyyy" was written in nine places, only documents followed their
/// language): the project's date format (<see cref="StyleBook.DateFormat"/>), else dd.MM.yyyy, as every title block, sheet
/// and symbol wrote it before. Documents use the same format when the project sets one, else their language's.
/// <para>
/// Besides the four presets a project may write its own pattern (forum topic 662): <c>dd-MMM-yyyy</c> → 30-Dec-2026, in capitals
/// with <see cref="StyleBook.DateUpper"/> → 30-DEC-2026, the month's and day's names in the drawings' language
/// (<see cref="StyleBook.DrawingLang"/>; a document's own). A pattern is read token by token from a short list (<see cref="Check"/>),
/// never handed to .NET's own formatting: d dd ddd dddd, M MM MMM MMMM, yy yyyy, text in single quotes, and any character that
/// is not a letter. A single field may write its own (<c>{sheet.date:yyMMdd}</c>, <see cref="Scope{T}"/>).
/// </para>
/// </summary>
public static class DrawingDates
{
    /// <summary>What drawings wrote before and still write by default (Romanian, and most of Europe).</summary>
    public const string Default = "dd.MM.yyyy";

    /// <summary>The presets a project may choose: day.month.year, ISO 8601, day/month/year, month/day/year.</summary>
    public static readonly string[] Formats = [Default, "yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy"];

    /// <summary>The longest pattern kept.</summary>
    public const int MaxPattern = 40;

    /// <summary>A stored format read: a preset or a pattern <see cref="Check"/> accepts, else null.</summary>
    public static string? Of(JsonNode? v) => v is JsonValue j && j.TryGetValue<string>(out var f) && (Formats.Contains(f) || Check(f) == null) ? f : null;

    /// <summary>Whether a stored capitals flag is on.</summary>
    public static bool UpperOf(JsonNode? v) => v is JsonValue j && j.TryGetValue<bool>(out var b) && b;

    /// <summary>
    /// What is wrong with a pattern, or null when it reads: tokens d, dd, ddd, dddd, M, MM, MMM, MMMM, yy, yyyy; text in single
    /// quotes; spaces and any other character that is not a letter, a brace or a backslash. At least one token, at most
    /// <see cref="MaxPattern"/> characters.
    /// </summary>
    public static string? Check(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return "A date pattern is empty.";
        if (pattern.Length > MaxPattern) return $"A date pattern is at most {MaxPattern} characters.";
        return Parse(pattern, out _);
    }

    /// <summary>The message a bad format is refused with.</summary>
    public const string Rule = "A date is written dd.MM.yyyy, yyyy-MM-dd, dd/MM/yyyy, MM/dd/yyyy or by a pattern of d, dd, ddd, dddd, M, MM, MMM, MMMM, yy, yyyy, separators and 'quoted text' (dd-MMM-yyyy, yyMMdd).";

    // ------------------------------------------------------------ writing

    /// <summary>A date in the project's format (a field's own while one is asked, <see cref="Scope{T}"/>).</summary>
    public static string Format(StyleBook? book, DateTime d) => Format(book, DateOnly.FromDateTime(d));

    /// <inheritdoc cref="Format(StyleBook?, DateTime)"/>
    public static string Format(StyleBook? book, DateOnly d)
    {
        if (current is { } s)
        {
            s.Used = true;
            return Write(d, s.Pattern ?? book?.DateFormat ?? Default, s.Upper || (s.Pattern == null && book?.DateUpper == true), book?.DrawingLang);
        }
        return Write(d, book?.DateFormat ?? Default, book?.DateUpper == true, book?.DrawingLang);
    }

    /// <summary>
    /// A date in a pattern (a preset, or one <see cref="Check"/> accepts; any other writes the default), in capitals or not, the
    /// month's and day's names in <paramref name="lang"/> (a drawing language, or a document's: ro, ro-RO; none or unknown:
    /// English). The presets write exactly as .NET's invariant culture wrote them before.
    /// </summary>
    public static string Write(DateOnly d, string pattern, bool upper = false, string? lang = null)
    {
        string text;
        if (Formats.Contains(pattern)) text = d.ToString(pattern, CultureInfo.InvariantCulture);
        else if (Parse(pattern, out var parts) != null) text = d.ToString(Default, CultureInfo.InvariantCulture);
        else
        {
            var names = Names.Of(lang);
            var hasDay = parts.Any(p => p.Token is "d" or "dd");
            var sb = new StringBuilder();
            foreach (var (token, literal) in parts)
                sb.Append(token switch
                {
                    null => literal,
                    "d" => d.Day.ToString(CultureInfo.InvariantCulture),
                    "dd" => d.Day.ToString("00", CultureInfo.InvariantCulture),
                    "ddd" => names.DaysShort[(int)d.DayOfWeek],
                    "dddd" => names.Days[(int)d.DayOfWeek],
                    "M" => d.Month.ToString(CultureInfo.InvariantCulture),
                    "MM" => d.Month.ToString("00", CultureInfo.InvariantCulture),
                    "MMM" => names.MonthsShort[d.Month - 1],
                    "MMMM" => (hasDay && names.MonthsOfDay is { } of ? of : names.Months)[d.Month - 1],
                    "yy" => (d.Year % 100).ToString("00", CultureInfo.InvariantCulture),
                    _ => d.Year.ToString("0000", CultureInfo.InvariantCulture),
                });
            text = sb.ToString();
        }
        return upper ? text.ToUpperInvariant() : text;
    }

    /// <inheritdoc cref="Write(DateOnly, string, bool, string?)"/>
    public static string Write(DateTime d, string pattern, bool upper = false, string? lang = null) => Write(DateOnly.FromDateTime(d), pattern, upper, lang);

    /// <summary>
    /// A date typed as text (a sheet's own date): as typed, unless a field asks for its own pattern (<see cref="Scope{T}"/>);
    /// then read (the project's format, a preset, ISO 8601) and written in it, as typed when it does not read as a date.
    /// </summary>
    public static string Typed(StyleBook? book, string typed)
    {
        if (current is not { } s) return typed;
        s.Used = true;
        return Read(book, typed) is { } d ? Format(book, d) : typed;
    }

    /// <summary>A date typed as text read back: in the project's format, a preset or ISO 8601; null when none reads it.</summary>
    public static DateOnly? Read(StyleBook? book, string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed)) return null;
        var t = typed.Trim();
        foreach (var f in new[] { book?.DateFormat ?? Default }.Concat(Formats).Distinct())
            if (Formats.Contains(f) && DateOnly.TryParseExact(t, f, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
        if (book?.DateFormat is { } own && !Formats.Contains(own) && ReadPattern(own, t, book.DrawingLang) is { } read) return read;
        return DateOnly.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso) ? iso : null;
    }

    /// <summary>
    /// A date read back in a custom pattern, token by token (audit P12: it was found by writing every day from three years back to
    /// two ahead, ~1,826 writes a read, and missed older dates): numbers of one or two digits where the pattern writes d or M, names
    /// in the drawings' language (a month's after a day too), any case, a two-digit year in the century round today. A pattern
    /// without a day, a month or a year number is not read; a day's name that does not fit the date is not read either.
    /// </summary>
    public static DateOnly? ReadPattern(string pattern, string typed, string? lang = null)
    {
        if (Parse(pattern, out var parts) != null) return null;
        if (!parts.Any(p => p.Token is "d" or "dd") || !parts.Any(p => p.Token?.StartsWith('M') == true) || !parts.Any(p => p.Token?.StartsWith('y') == true)) return null;
        var names = Names.Of(lang);
        var text = typed.Trim();
        var thisYear = DateTime.Today.Year;
        DateOnly? found = null;
        bool Match(int i, int pos, int day, int month, int year, int dow)
        {
            if (i == parts.Count)
            {
                if (pos != text.Length || day < 1 || month < 1 || year < 1 || day > DateTime.DaysInMonth(year, month)) return false;
                var d = new DateOnly(year, month, day);
                if (dow >= 0 && (int)d.DayOfWeek != dow) return false;
                found = d;
                return true;
            }
            var (token, literal) = parts[i];
            if (token == null)
                return pos + literal.Length <= text.Length && string.Compare(text, pos, literal, 0, literal.Length, StringComparison.OrdinalIgnoreCase) == 0
                    && Match(i + 1, pos + literal.Length, day, month, year, dow);
            bool Set(ref int slot, int v) { if (slot >= 0 && slot != v) return false; slot = v; return true; }
            switch (token)
            {
                case "d" or "dd" or "M" or "MM" or "yy" or "yyyy":
                    var (least, most) = token switch { "d" or "M" => (1, 2), "yyyy" => (4, 4), _ => (2, 2) };
                    for (var n = most; n >= least; n--)
                    {
                        if (pos + n > text.Length || !text.AsSpan(pos, n).ToString().All(char.IsAsciiDigit)) continue;
                        var v = int.Parse(text.AsSpan(pos, n), CultureInfo.InvariantCulture);
                        int dd = day, mm = month, yy = year;
                        if (token[0] == 'd' ? !Set(ref dd, v) : token[0] == 'M' ? v is < 1 or > 12 || !Set(ref mm, v)
                            : !Set(ref yy, token == "yy" ? Century(v, thisYear) : v)) continue;
                        if (Match(i + 1, pos + n, dd, mm, yy, dow)) return true;
                    }
                    return false;
                default:
                    var lists = token switch
                    {
                        "MMM" => new[] { names.MonthsShort },
                        "MMMM" => names.MonthsOfDay is { } of ? new[] { names.Months, of } : new[] { names.Months },
                        "ddd" => new[] { names.DaysShort },
                        _ => new[] { names.Days },
                    };
                    foreach (var list in lists)
                        foreach (var (name, k) in list.Select((x, k) => (x, k)).OrderByDescending(x => x.x.Length))
                        {
                            if (pos + name.Length > text.Length || string.Compare(text, pos, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) != 0) continue;
                            int mm = month, w = dow;
                            if (token[0] == 'M' ? !Set(ref mm, k + 1) : !Set(ref w, k)) continue;
                            if (Match(i + 1, pos + name.Length, day, mm, year, w)) return true;
                        }
                    return false;
            }
        }
        return Match(0, 0, -1, -1, -1, -1) ? found : null;
    }

    /// <summary>A two-digit year in the hundred years round this one (from 50 back to 49 ahead).</summary>
    static int Century(int yy, int thisYear)
    {
        var y = thisYear - thisYear % 100 + yy;
        return y > thisYear + 49 ? y - 100 : y < thisYear - 50 ? y + 100 : y;
    }

    // ------------------------------------------------------------ a field's own pattern

    sealed class State(string? pattern, bool upper)
    {
        public string? Pattern { get; } = pattern;
        public bool Upper { get; } = upper;
        public bool Used { get; set; }
    }

    [ThreadStatic] static State? current;

    /// <summary>
    /// What a field's suffix asks (<c>{sheet.date:yyMMdd}</c>, <c>{sheet.date:dd-MMM-yyyy:upper}</c>, <c>{sheet.date:upper}</c>): the
    /// pattern (null: the project's) and whether in capitals; an error when the pattern does not read.
    /// </summary>
    public static (string? Pattern, bool Upper, string? Error) Suffix(string suffix)
    {
        var s = suffix.Trim();
        if (s == "upper") return (null, true, null);
        var upper = false;
        if (s.EndsWith(":upper", StringComparison.Ordinal)) { upper = true; s = s[..^":upper".Length].TrimEnd(); }
        return Check(s) is { } error ? (null, upper, error) : (s, upper, null);
    }

    /// <summary>
    /// Runs <paramref name="resolve"/> with dates written in <paramref name="pattern"/> (null: the project's), in capitals or not,
    /// and says whether it wrote a date (a field that is no date asked for a pattern is then unknown).
    /// </summary>
    public static (T Result, bool Dated) Scope<T>(string? pattern, bool upper, Func<T> resolve)
    {
        var outer = current;
        var s = new State(pattern, upper);
        current = s;
        try { var r = resolve(); return (r, s.Used); }
        finally { current = outer; }
    }

    /// <summary>Runs <paramref name="resolve"/> with no field's own pattern in force (a value worked out inside a field that is not that field's date).</summary>
    public static T Plain<T>(Func<T> resolve)
    {
        var outer = current;
        current = null;
        try { return resolve(); }
        finally { current = outer; }
    }

    // ------------------------------------------------------------ the pattern read

    static string? Parse(string pattern, out List<(string? Token, string Literal)> parts)
    {
        parts = [];
        var literal = new StringBuilder();
        var list = parts;
        void Flush() { if (literal.Length > 0) { list.Add((null, literal.ToString())); literal.Clear(); } }
        var tokens = 0;
        for (var i = 0; i < pattern.Length;)
        {
            var c = pattern[i];
            if (c == '\'')
            {
                // Quoted text, '' a quote in it ('it''s'), or alone ('').
                var j = i + 1;
                var closed = false;
                while (j < pattern.Length)
                {
                    if (pattern[j] == '\'')
                    {
                        if (j + 1 < pattern.Length && pattern[j + 1] == '\'') { literal.Append('\''); j += 2; continue; }
                        closed = true;
                        break;
                    }
                    literal.Append(pattern[j++]);
                }
                if (!closed) return "A quoted text in a date pattern is not closed.";
                i = j + 1;
                continue;
            }
            if (c is 'd' or 'M' or 'y')
            {
                var n = 1;
                while (i + n < pattern.Length && pattern[i + n] == c) n++;
                var token = new string(c, n);
                if (c == 'y' ? n is not (2 or 4) : n > 4) return $"„{token}” is not a date token (d, dd, ddd, dddd, M, MM, MMM, MMMM, yy, yyyy).";
                Flush();
                parts.Add((token, ""));
                tokens++;
                i += n;
                continue;
            }
            if (char.IsLetter(c)) return $"„{c}” is not a date token: write text in single quotes ('T').";
            if (c is '{' or '}' or '\\' || char.IsControl(c)) return $"„{c}” cannot be in a date pattern.";
            literal.Append(c);
            i++;
        }
        Flush();
        return tokens == 0 ? "A date pattern holds at least one of d, M or y." : null;
    }

    // ------------------------------------------------------------ names

    /// <summary>The month's and day's names in one language (Sunday first); <see cref="MonthsOfDay"/>, a month's name after a day where the language declines it.</summary>
    sealed record Names(string[] Months, string[] MonthsShort, string[] Days, string[] DaysShort, string[]? MonthsOfDay = null)
    {
        static string[] S(string list) => list.Split(',');

        static readonly Names En = new(S("January,February,March,April,May,June,July,August,September,October,November,December"), S("Jan,Feb,Mar,Apr,May,Jun,Jul,Aug,Sep,Oct,Nov,Dec"),
            S("Sunday,Monday,Tuesday,Wednesday,Thursday,Friday,Saturday"), S("Sun,Mon,Tue,Wed,Thu,Fri,Sat"));

        static readonly Dictionary<string, Names> All = new()
        {
            ["en"] = En,
            ["ro"] = new(S("ianuarie,februarie,martie,aprilie,mai,iunie,iulie,august,septembrie,octombrie,noiembrie,decembrie"), S("ian,feb,mar,apr,mai,iun,iul,aug,sep,oct,noi,dec"),
                S("duminică,luni,marți,miercuri,joi,vineri,sâmbătă"), S("dum,lun,mar,mie,joi,vin,sâm")),
            ["es"] = new(S("enero,febrero,marzo,abril,mayo,junio,julio,agosto,septiembre,octubre,noviembre,diciembre"), S("ene,feb,mar,abr,may,jun,jul,ago,sep,oct,nov,dic"),
                S("domingo,lunes,martes,miércoles,jueves,viernes,sábado"), S("dom,lun,mar,mié,jue,vie,sáb")),
            ["de"] = new(S("Januar,Februar,März,April,Mai,Juni,Juli,August,September,Oktober,November,Dezember"), S("Jan,Feb,Mär,Apr,Mai,Jun,Jul,Aug,Sep,Okt,Nov,Dez"),
                S("Sonntag,Montag,Dienstag,Mittwoch,Donnerstag,Freitag,Samstag"), S("So,Mo,Di,Mi,Do,Fr,Sa")),
            ["fr"] = new(S("janvier,février,mars,avril,mai,juin,juillet,août,septembre,octobre,novembre,décembre"), S("janv,févr,mars,avr,mai,juin,juil,août,sept,oct,nov,déc"),
                S("dimanche,lundi,mardi,mercredi,jeudi,vendredi,samedi"), S("dim,lun,mar,mer,jeu,ven,sam")),
            ["da"] = new(S("januar,februar,marts,april,maj,juni,juli,august,september,oktober,november,december"), S("jan,feb,mar,apr,maj,jun,jul,aug,sep,okt,nov,dec"),
                S("søndag,mandag,tirsdag,onsdag,torsdag,fredag,lørdag"), S("søn,man,tir,ons,tor,fre,lør")),
            ["it"] = new(S("gennaio,febbraio,marzo,aprile,maggio,giugno,luglio,agosto,settembre,ottobre,novembre,dicembre"), S("gen,feb,mar,apr,mag,giu,lug,ago,set,ott,nov,dic"),
                S("domenica,lunedì,martedì,mercoledì,giovedì,venerdì,sabato"), S("dom,lun,mar,mer,gio,ven,sab")),
            ["pl"] = new(S("styczeń,luty,marzec,kwiecień,maj,czerwiec,lipiec,sierpień,wrzesień,październik,listopad,grudzień"), S("sty,lut,mar,kwi,maj,cze,lip,sie,wrz,paź,lis,gru"),
                S("niedziela,poniedziałek,wtorek,środa,czwartek,piątek,sobota"), S("niedz,pon,wt,śr,czw,pt,sob"),
                S("stycznia,lutego,marca,kwietnia,maja,czerwca,lipca,sierpnia,września,października,listopada,grudnia")),
            ["pt"] = new(S("janeiro,fevereiro,março,abril,maio,junho,julho,agosto,setembro,outubro,novembro,dezembro"), S("jan,fev,mar,abr,mai,jun,jul,ago,set,out,nov,dez"),
                S("domingo,segunda-feira,terça-feira,quarta-feira,quinta-feira,sexta-feira,sábado"), S("dom,seg,ter,qua,qui,sex,sáb")),
            ["lo"] = new(S("ມັງກອນ,ກຸມພາ,ມີນາ,ເມສາ,ພຶດສະພາ,ມິຖຸນາ,ກໍລະກົດ,ສິງຫາ,ກັນຍາ,ຕຸລາ,ພະຈິກ,ທັນວາ"), S("ມ.ກ.,ກ.ພ.,ມ.ນ.,ມ.ສ.,ພ.ພ.,ມິ.ຖ.,ກ.ລ.,ສ.ຫ.,ກ.ຍ.,ຕ.ລ.,ພ.ຈ.,ທ.ວ."),
                S("ວັນອາທິດ,ວັນຈັນ,ວັນອັງຄານ,ວັນພຸດ,ວັນພະຫັດ,ວັນສຸກ,ວັນເສົາ"), S("ອາທິດ,ຈັນ,ອັງຄານ,ພຸດ,ພະຫັດ,ສຸກ,ເສົາ")),
            ["zh"] = new(S("一月,二月,三月,四月,五月,六月,七月,八月,九月,十月,十一月,十二月"), S("1月,2月,3月,4月,5月,6月,7月,8月,9月,10月,11月,12月"),
                S("星期日,星期一,星期二,星期三,星期四,星期五,星期六"), S("周日,周一,周二,周三,周四,周五,周六")),
        };

        public static Names Of(string? lang) =>
            lang is { Length: >= 2 } && All.TryGetValue(lang[..2].ToLowerInvariant(), out var n) ? n : En;
    }
}
