using System.Globalization;
using System.Numerics;
using System.Text;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>
/// An ISO 10303-21 (STEP) file being written: entities numbered as they are
/// added, each with its attributes already in STEP form — see the helpers:
/// <see cref="S"/> a string, <see cref="R"/> a real, <see cref="E"/> an
/// enumeration, <see cref="L{T}"/> a list, <see cref="Ref"/> a reference.
/// </summary>
public sealed class Step
{
    /// <summary>The application named in the header (the product: Lapin, or an edition under its own name).</summary>
    public string Application { get; set; } = "Lapin";

    /// <summary>FILE_NAME's author and organization (ISO 10303-21, 8.2.2): who wrote it and for whom; empty when not known.</summary>
    public string? Author { get; set; }
    public string? Organization { get; set; }

    /// <summary>
    /// The data section as UTF-8, in chunks of a megabyte or more, each holding whole lines (report #156): a 33-bay steel hall
    /// is 150 MB of IFC, which as text (two bytes a character) in one growing builder took twice that and more, where the
    /// browser's engine has 2 GB for everything.
    /// </summary>
    readonly List<(byte[] Bytes, int Used)> _chunks = [];
    byte[] _chunk = [];
    int _used;
    const int ChunkSize = 1 << 20;
    int _next = 1;

    /// <summary>The data section's bytes so far.</summary>
    public long DataLength => _chunks.Sum(c => (long)c.Used) + _used;

    /// <summary>
    /// The IfcOwnerHistory (#n) every rooted entity (IfcRoot: objects, types, relationships, property sets) added from now on
    /// refers to in its OwnerHistory attribute, the second, where it was left empty; null (the default): left empty ($), as IFC4
    /// allows. A rooted entity is told by its GlobalId (a first attribute of 22 characters of IFC's base 64) and its class, as
    /// against the resources whose first attribute is a name (properties, quantities, materials, styles…).
    /// </summary>
    public string? OwnerHistory { get; set; }

    /// <summary>
    /// Told of every entity added (its reference, its name, its attributes in STEP form), for what is written after it that points
    /// back at it (an element's layer, decision 1400: its representations, gathered as its product is written); null: no one listens.
    /// </summary>
    public Action<string, string, string[]>? Observer { get; set; }

    /// <summary>Adds an entity; returns its reference (#12).</summary>
    public string Add(string entity, params string[] attributes)
    {
        if (OwnerHistory != null && attributes.Length > 1 && attributes[1] == Null && IsGlobalId(attributes[0]) && !Resource(entity))
        {
            attributes = (string[])attributes.Clone();
            attributes[1] = OwnerHistory;
        }
        var id = $"#{_next++}";
        Append(string.Concat(id, "=", entity, "(", string.Join(',', attributes), ");\n"));
        Observer?.Invoke(id, entity, attributes);
        return id;
    }

    /// <summary>
    /// Adds a complex entity instance (ISO 10303-21 §11.2.5.3, the external mapping): its partial records, each an entity name and its own
    /// attributes, given in alphabetical order as the standard asks (<c>#7=(A()B(1.)C('x'));</c>). Returns its reference.
    /// </summary>
    public string AddComplex(params (string Entity, string[] Args)[] parts)
    {
        var id = $"#{_next++}";
        Append(string.Concat(id, "=(", string.Concat(parts.Select(p => string.Concat(p.Entity, "(", string.Join(',', p.Args), ")"))), ");\n"));
        return id;
    }

    void Append(string line)
    {
        var n = Encoding.UTF8.GetByteCount(line);
        if (_used + n > _chunk.Length)
        {
            if (_used > 0) _chunks.Add((_chunk, _used));
            _chunk = new byte[Math.Max(ChunkSize, n)];
            _used = 0;
        }
        _used += Encoding.UTF8.GetBytes(line, _chunk.AsSpan(_used));
    }

    IEnumerable<ReadOnlyMemory<byte>> Data()
    {
        foreach (var (bytes, used) in _chunks) yield return bytes.AsMemory(0, used);
        if (_used > 0) yield return _chunk.AsMemory(0, _used);
    }

    public const string Null = "$";
    public const string Derived = "*";
    public const string True = ".T.";
    public const string False = ".F.";

    /// <summary>A string: quotes doubled, backslashes doubled, anything beyond ASCII as \X2\…\X0\ (beyond the BMP as \X4\…\X0\).</summary>
    public static string S(string? s)
    {
        if (s == null) return Null;
        var b = new StringBuilder("'");
        foreach (var r in s.EnumerateRunes())
        {
            if (r.Value == '\'') b.Append("''");
            else if (r.Value == '\\') b.Append("\\\\");
            else if (r.Value >= 32 && r.Value < 127) b.Append((char)r.Value);
            else if (r.IsBmp) b.Append("\\X2\\").Append(r.Value.ToString("X4", CultureInfo.InvariantCulture)).Append("\\X0\\");
            else b.Append("\\X4\\").Append(r.Value.ToString("X8", CultureInfo.InvariantCulture)).Append("\\X0\\");
        }
        return b.Append('\'').ToString();
    }

    /// <summary>A real: always with its decimal point (1. not 1).</summary>
    public static string R(double v)
    {
        if (!double.IsFinite(v)) v = 0;
        var t = Math.Round(v, 9).ToString("0.#########", CultureInfo.InvariantCulture);
        return t.Contains('.') ? t : t + ".";
    }

    public static string I(int v) => v.ToString(CultureInfo.InvariantCulture);
    public static string E(string v) => $".{v}.";
    public static string Ref(string id) => id;
    public static string L<T>(IEnumerable<T> items) => $"({string.Join(',', items)})";
    public static string Typed(string type, string value) => $"{type}({value})";

    const string Chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";

    /// <summary>Whether an attribute in STEP form is a GlobalId: a string of 22 characters of IFC's base 64.</summary>
    public static bool IsGlobalId(string a) => a.Length == 24 && a[0] == '\'' && a[23] == '\'' && a.AsSpan(1, 22).IndexOfAnyExcept(Chars) < 0;

    /// <summary>
    /// The classes (IFC4, IFC4X3) that are not IfcRoot though their first attribute may be a name: properties and quantities,
    /// materials and profiles' properties, styles and textures, classifications, documents and libraries, light sources, actors,
    /// times, structural loads and boundary conditions, alignments' parameter segments, representations and their contexts.
    /// </summary>
    public static bool Resource(string e) =>
        (e.StartsWith("IFCPROPERTY", StringComparison.Ordinal) && e != "IFCPROPERTYSET" && !e.EndsWith("TEMPLATE", StringComparison.Ordinal))
        || e.StartsWith("IFCQUANTITY", StringComparison.Ordinal) || e.StartsWith("IFCPHYSICAL", StringComparison.Ordinal)
        || e.StartsWith("IFCCOMPLEXPROPERTY", StringComparison.Ordinal) && !e.EndsWith("TEMPLATE", StringComparison.Ordinal)
        || e.StartsWith("IFCMATERIAL", StringComparison.Ordinal) || e.EndsWith("PROFILEPROPERTIES", StringComparison.Ordinal) || e == "IFCEXTENDEDPROPERTIES"
        || (e.Contains("STYLE", StringComparison.Ordinal) && e is not ("IFCDOORSTYLE" or "IFCWINDOWSTYLE"))
        || e.Contains("TEXTURE", StringComparison.Ordinal) || e.StartsWith("IFCCOLOUR", StringComparison.Ordinal) || e.StartsWith("IFCTEXTLITERAL", StringComparison.Ordinal)
        || e.StartsWith("IFCCLASSIFICATION", StringComparison.Ordinal) || e.StartsWith("IFCDOCUMENT", StringComparison.Ordinal) || e.StartsWith("IFCLIBRARY", StringComparison.Ordinal)
        || e.StartsWith("IFCEXTERNAL", StringComparison.Ordinal) && e != "IFCEXTERNALSPATIALELEMENT"
        || e.StartsWith("IFCLIGHTSOURCE", StringComparison.Ordinal) || e.StartsWith("IFCLIGHTINTENSITY", StringComparison.Ordinal)
        || (e.StartsWith("IFCSTRUCTURALLOAD", StringComparison.Ordinal) && e is not ("IFCSTRUCTURALLOADGROUP" or "IFCSTRUCTURALLOADCASE"))
        || e.StartsWith("IFCBOUNDARY", StringComparison.Ordinal)
        || (e.StartsWith("IFCALIGNMENT", StringComparison.Ordinal) && e.EndsWith("SEGMENT", StringComparison.Ordinal) && e != "IFCALIGNMENTSEGMENT")
        || e.Contains("REPRESENTATION", StringComparison.Ordinal) || e.StartsWith("IFCPRESENTATION", StringComparison.Ordinal)
        || e.EndsWith("TIME", StringComparison.Ordinal) || e.EndsWith("TIMESERIES", StringComparison.Ordinal)
        || e is "IFCGRIDAXIS" or "IFCPROJECTEDCRS" or "IFCGEOGRAPHICCRS" or "IFCCOSTVALUE" or "IFCAPPLIEDVALUE" or "IFCPERSON" or "IFCORGANIZATION"
            or "IFCPERSONANDORGANIZATION" or "IFCACTORROLE" or "IFCPOSTALADDRESS" or "IFCTELECOMADDRESS" or "IFCAPPLICATION" or "IFCOWNERHISTORY"
            or "IFCMONETARYUNIT" or "IFCAPPROVAL" or "IFCMETRIC" or "IFCOBJECTIVE" or "IFCTABLE" or "IFCTABLEROW" or "IFCTABLECOLUMN"
            or "IFCREFERENCE" or "IFCRECURRENCEPATTERN" or "IFCTIMEPERIOD" or "IFCSHAPEASPECT" or "IFCCONTEXTDEPENDENTUNIT" or "IFCCONVERSIONBASEDUNIT"
            or "IFCCONVERSIONBASEDUNITWITHOFFSET" or "IFCDERIVEDUNIT" or "IFCSIUNIT" or "IFCMAPCONVERSION" or "IFCRESOURCEAPPROVALRELATIONSHIP";

    /// <summary>
    /// An IFC GlobalId (22 characters of IFC's base 64) the same for the same
    /// seed and key: a project exported again keeps its ids, so what changed
    /// between two exports can be told.
    /// </summary>
    public static string Guid(string seed, string key)
    {
        var bytes = Md5.HashData(Encoding.UTF8.GetBytes(seed + "\n" + key));
        var n = new BigInteger(bytes, isUnsigned: true, isBigEndian: true);
        var c = new char[22];
        for (var i = 21; i >= 0; i--) { c[i] = Chars[(int)(n % 64)]; n /= 64; }
        return new string(c);
    }

    /// <param name="schema">IFC4, or IFC4X3_ADD2 (IFC 4.3: alignments, infrastructure).</param>
    public void Write(string path, string name, string description, string schema = "IFC4") =>
        Lapin.Platform.AtomicFile.Write(path, file => Write(file, name, description, schema));

    /// <summary>The file into a stream.</summary>
    public void Write(Stream output, string name, string description, string schema = "IFC4")
    {
        output.Write(Header(name, description, schema));
        // In its chunks: a big model's data is more than one string or array can hold.
        foreach (var chunk in Data()) output.Write(chunk.Span);
        output.Write(Footer);
    }

    /// <summary>The whole file as one array, of its exact size: no stream growing by doubling, no copy of it (report #156).</summary>
    public byte[] ToArray(string name, string description, string schema = "IFC4")
    {
        var header = Header(name, description, schema);
        var length = header.Length + DataLength + Footer.Length;
        if (length > Array.MaxLength) throw new InvalidOperationException($"The IFC file would be {length / 1e9:0.0} GB: more than one file can be made of in memory.");
        var o = new byte[length];
        header.CopyTo(o, 0);
        var at = header.Length;
        foreach (var chunk in Data()) { chunk.Span.CopyTo(o.AsSpan(at)); at += chunk.Length; }
        Footer.CopyTo(o.AsSpan(at));
        return o;
    }

    static ReadOnlySpan<byte> Footer => "ENDSEC;\nEND-ISO-10303-21;\n"u8;

    byte[] Header(string name, string description, string schema)
    {
        var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        return Encoding.UTF8.GetBytes(
            "ISO-10303-21;\nHEADER;\n" +
            $"FILE_DESCRIPTION(({S(description)}),'2;1');\n" +
            $"FILE_NAME({S(name)},'{now}',({S(Author ?? "")}),({S(Organization ?? "")}),{S(Application)},{S(Application)},'');\n" +
            $"FILE_SCHEMA(('{schema}'));\nENDSEC;\nDATA;\n");
    }
}
