using System.Globalization;
using System.Text;
using Lapin.Geometry;

namespace Lapin.Architecture.Energy;

/// <summary>
/// The energy model as an EnergyPlus input file (IDF, written after the EnergyPlus Input Output Reference for version
/// <see cref="Version"/>): geometry and constructions only, to be completed with schedules, loads, HVAC and a weather file in
/// EnergyPlus or OpenStudio. Building (its north axis), GlobalGeometryRules (UpperLeftCorner, Counterclockwise, World), the
/// site when the project's place is known, a Zone per room, the materials (Material, Material:NoMass, Material:AirGap,
/// WindowMaterial:SimpleGlazingSystem), constructions from outside to inside (and their reverses for the far side of an
/// interior surface), BuildingSurface:Detailed and FenestrationSurface:Detailed. A surface between two rooms is written twice,
/// once per zone, each naming the other (Outside Boundary Condition Surface), the second's vertices and layers reversed.
/// </summary>
public static class EnergyIdf
{
    public const string Version = "24.1";

    static string N(double v) => Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>A name as an IDF field takes it: no commas, semicolons or exclamation marks, at most 100 characters.</summary>
    static string Clean(string s)
    {
        var t = new string(s.Select(c => c is ',' or ';' or '!' || char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return t.Length > 100 ? t[..100] : t.Length == 0 ? "Unnamed" : t;
    }

    sealed class Names
    {
        readonly HashSet<string> used = new(StringComparer.OrdinalIgnoreCase);
        public string Take(string wanted)
        {
            var b = Clean(wanted);
            var n = b;
            for (var i = 2; !used.Add(n); i++) n = Clean($"{(b.Length > 94 ? b[..94] : b)} {i}");
            return n;
        }
    }

    public static byte[] Write(EnergyModel model)
    {
        var o = new StringBuilder();
        void Obj(string cls, params (string Value, string Comment)[] fields)
        {
            o.Append(cls).Append(",\n");
            for (var i = 0; i < fields.Length; i++)
            {
                var line = $"    {fields[i].Value}{(i == fields.Length - 1 ? ";" : ",")}";
                o.Append(line.PadRight(40)).Append(" !- ").Append(fields[i].Comment).Append('\n');
            }
            o.Append('\n');
        }

        o.Append("! Energy model written by Lapin from its rooms: geometry and constructions (gbXML-equivalent).\n");
        o.Append("! Add schedules, internal loads, HVAC, simulation control and a weather file in EnergyPlus or OpenStudio.\n");
        o.Append("! Values marked indicative are Lapin's typical ones (EN ISO 10456, EN ISO 6946); not normative: check them.\n");
        var missing = model.Surfaces.Where(s => s.ConstructionId == EnergyModel.MissingConstruction).Select(s => s.Name).ToList();
        if (missing.Count > 0) o.Append($"! {missing.Count} surface(s) have no build-up and name the construction \"Missing build-up\", which is not defined: give their elements layers.\n");
        var noLambda = model.Materials.Where(m => m.Missing).Select(m => m.Name).Distinct().ToList();
        if (noLambda.Count > 0) o.Append($"! No thermal conductivity for: {string.Join(", ", noLambda.Select(Clean))}; their Conductivity fields are left blank.\n");
        o.Append('\n');

        Obj("Version", (Version, "Version Identifier"));
        Obj("Building", (Clean(model.Name), "Name"), (N(model.NorthAxis), "North Axis {deg}"), ("Suburbs", "Terrain"), ("0.04", "Loads Convergence Tolerance Value {W}"),
            ("0.4", "Temperature Convergence Tolerance Value {deltaC}"), ("FullExterior", "Solar Distribution"), ("25", "Maximum Number of Warmup Days"), ("6", "Minimum Number of Warmup Days"));
        Obj("GlobalGeometryRules", ("UpperLeftCorner", "Starting Vertex Position"), ("Counterclockwise", "Vertex Entry Direction"), ("World", "Coordinate System"));
        if (model.Latitude is { } lat && model.Longitude is { } lon)
        {
            o.Append("! Time zone worked out from the longitude (indicative): check it.\n");
            Obj("Site:Location", (Clean(model.Name), "Name"), (N(lat), "Latitude {deg}"), (N(lon), "Longitude {deg}"), (N(Math.Round(lon / 15)), "Time Zone {hr}"), (N(model.Elevation), "Elevation {m}"));
        }

        // Zones
        var names = new Names();
        var zone = new Dictionary<string, string>();
        foreach (var s in model.Spaces)
        {
            zone[s.Id] = names.Take(s.Name);
            Obj("Zone", (zone[s.Id], "Name"), ("0", "Direction of Relative North {deg}"), ("0", "X Origin {m}"), ("0", "Y Origin {m}"), ("0", "Z Origin {m}"), ("1", "Type"), ("1", "Multiplier"),
                ("autocalculate", "Ceiling Height {m}"), ("autocalculate", "Volume {m3}"));
        }

        // Materials
        var matName = new Dictionary<string, string>();
        var usedMaterials = model.Constructions.Where(c => c.Id != EnergyModel.AirBoundary).SelectMany(c => c.Materials).Distinct().Select(model.Material).ToList();
        foreach (var m in usedMaterials)
        {
            var name = names.Take(m.Thickness > 0 ? $"{m.Name} {Math.Round(m.Thickness * 1000, 1).ToString(CultureInfo.InvariantCulture)}mm" : m.Name);
            matName[m.Id] = name;
            if (m.Source != "material" || m.MassIndicative) o.Append($"! {Clean(m.Name)}: {(m.Source switch { "declared" => "R declared for the layer, conductivity = thickness ÷ R", "indicative" => $"λ indicative (as {m.As})", "air" => "unventilated air layer, R indicative (EN ISO 6946 Table 8)", "none" => "no λ known", _ => "own λ" })}{(m.MassIndicative ? ", ρ and c indicative" : "")}.\n");
            if (m.Air) Obj("Material:AirGap", (name, "Name"), (N(m.R ?? 0.18), "Thermal Resistance {m2-K/W}"));
            else if (m.Thickness <= 0 || m.NoMass)
                Obj("Material:NoMass", (name, "Name"), ("MediumRough", "Roughness"), (m.R is { } r ? N(Math.Max(r, 0.001)) : "", "Thermal Resistance {m2-K/W}"), ("0.9", "Thermal Absorptance"), ("0.7", "Solar Absorptance"), ("0.7", "Visible Absorptance"));
            else
                Obj("Material", (name, "Name"), ("MediumRough", "Roughness"), (N(m.Thickness), "Thickness {m}"), (m.Lambda is { } l ? N(l) : "", "Conductivity {W/m-K}"),
                    (m.Density is { } d ? N(d) : "", "Density {kg/m3}"), (m.SpecificHeat is { } c ? N(c) : "", "Specific Heat {J/kg-K}"), ("0.9", "Thermal Absorptance"), ("0.7", "Solar Absorptance"), ("0.7", "Visible Absorptance"));
        }
        var glazing = new Dictionary<string, string>();
        var usedWindows = model.Surfaces.SelectMany(s => s.Openings).Select(x => x.WindowTypeId).OfType<string>().ToHashSet();
        foreach (var wt in model.WindowTypes.Where(x => usedWindows.Contains(x.Id)))
        {
            var mname = names.Take($"{wt.Name} glazing");
            if (wt.Indicative) o.Append($"! {Clean(wt.Name)}: Lapin's indicative glazing where the window's data has none.\n");
            Obj("WindowMaterial:SimpleGlazingSystem", (mname, "Name"), (N(wt.U), "U-Factor {W/m2-K}"), (N(wt.G), "Solar Heat Gain Coefficient"));
            glazing[wt.Id] = names.Take(wt.Name);
            Obj("Construction", (glazing[wt.Id], "Name"), (mname, "Outside Layer"));
        }

        // Constructions, and their reverses where a surface is seen from its other side.
        var conName = new Dictionary<string, string>();
        var reversed = new Dictionary<string, string>();
        foreach (var c in model.Constructions.Where(c => c.Id != EnergyModel.MissingConstruction))
        {
            conName[c.Id] = names.Take(c.Name);
            if (c.Id == EnergyModel.AirBoundary) { Obj("Construction:AirBoundary", (conName[c.Id], "Name"), ("None", "Air Exchange Method")); continue; }
            if (c.Materials.Count == 0) continue;
            if (c.U is { } u) o.Append($"! {Clean(c.Name)}: U = {N(Math.Round(u, 4))} W/m2-K with Rsi {N(c.Rsi)} and Rse {N(c.Rse)}{(c.Indicative ? " (indicative values in it)" : "")}.\n");
            Obj("Construction", [(conName[c.Id], "Name"), .. c.Materials.Select((x, i) => (matName[x], i == 0 ? "Outside Layer" : $"Layer {i + 1}"))]);
        }
        string Reverse(string id)
        {
            if (id is EnergyModel.MissingConstruction or EnergyModel.AirBoundary) return Con(id);
            if (reversed.TryGetValue(id, out var r)) return r;
            var c = model.Construction(id);
            if (c.Materials.Count <= 1) return reversed[id] = conName[id];
            reversed[id] = names.Take($"{c.Name} reversed");
            Obj("Construction", [(reversed[id], "Name"), .. c.Materials.Reverse().Select((x, i) => (matName[x], i == 0 ? "Outside Layer" : $"Layer {i + 1}"))]);
            return reversed[id];
        }
        string Con(string id) => id == EnergyModel.MissingConstruction ? "Missing build-up" : conName[id];

        // Surfaces
        var surfaceName = new Dictionary<EnergySurface, (string Front, string? Back)>();
        foreach (var s in model.Surfaces) surfaceName[s] = (names.Take(s.Name), s.Spaces.Count > 1 ? names.Take($"{s.Name} reversed") : null);
        foreach (var s in model.Surfaces)
        {
            var (front, back) = surfaceName[s];
            var (bc, obj, sun, wind) = s.Boundary switch
            {
                "Ground" => ("Ground", "", "NoSun", "NoWind"),
                "Surface" => ("Surface", back!, "NoSun", "NoWind"),
                _ => ("Outdoors", "", "SunExposed", "WindExposed"),
            };
            Surface(front, s.Points, Con(s.ConstructionId), zone[s.Spaces[0]], bc, obj, sun, wind);
            if (back != null) Surface(back, s.Points.Reverse().ToList(), Reverse(s.ConstructionId), zone[s.Spaces[1]], "Surface", front, "NoSun", "NoWind");
            var openingNames = s.Openings.Select(x => (Front: names.Take(x.Name), Back: back != null ? names.Take($"{x.Name} reversed") : null)).ToList();
            for (var i = 0; i < s.Openings.Count; i++)
            {
                var op = s.Openings[i];
                if (op.Type == "Air") continue;
                var kind = op.Glazed ? (op.Type.Contains("Door") ? "GlassDoor" : "Window") : "Door";
                var con = op.WindowTypeId != null ? glazing[op.WindowTypeId] : conName[op.ConstructionId!];
                Fenestration(openingNames[i].Front, kind, con, front, openingNames[i].Back ?? "", op.Points);
                if (openingNames[i].Back is { } ob)
                    Fenestration(ob, kind, op.Glazed ? con : Reverse(op.ConstructionId!), back!, openingNames[i].Front, op.Points.Reverse().ToList());
            }
        }

        void Surface(string name, IReadOnlyList<Vec3> pts, string construction, string zoneName, string bc, string obj, string sun, string wind)
        {
            var n = EnergyGeometry.Normal(pts);
            var tilt = EnergyGeometry.Tilt(n);
            var type = tilt < 60 ? (bc == "Surface" ? "Ceiling" : "Roof") : tilt > 120 ? "Floor" : "Wall";
            var fields = new List<(string, string)>
            {
                (name, "Name"), (type, "Surface Type"), (construction, "Construction Name"), (zoneName, "Zone Name"), ("", "Space Name"),
                (bc, "Outside Boundary Condition"), (obj, "Outside Boundary Condition Object"), (sun, "Sun Exposure"), (wind, "Wind Exposure"),
                ("autocalculate", "View Factor to Ground"), (pts.Count.ToString(CultureInfo.InvariantCulture), "Number of Vertices"),
            };
            fields.AddRange(Vertices(pts));
            Obj("BuildingSurface:Detailed", [.. fields]);
        }

        void Fenestration(string name, string kind, string construction, string host, string pair, IReadOnlyList<Vec3> pts)
        {
            var fields = new List<(string, string)>
            {
                (name, "Name"), (kind, "Surface Type"), (construction, "Construction Name"), (host, "Building Surface Name"), (pair, "Outside Boundary Condition Object"),
                ("autocalculate", "View Factor to Ground"), ("", "Frame and Divider Name"), ("1", "Multiplier"), (pts.Count.ToString(CultureInfo.InvariantCulture), "Number of Vertices"),
            };
            fields.AddRange(Vertices(pts));
            Obj("FenestrationSurface:Detailed", [.. fields]);
        }

        return new UTF8Encoding(false).GetBytes(o.ToString());
    }

    static IEnumerable<(string, string)> Vertices(IReadOnlyList<Vec3> pts)
    {
        for (var i = 0; i < pts.Count; i++)
        {
            yield return (N(pts[i].X), $"Vertex {i + 1} X-coordinate {{m}}");
            yield return (N(pts[i].Y), $"Vertex {i + 1} Y-coordinate {{m}}");
            yield return (N(pts[i].Z), $"Vertex {i + 1} Z-coordinate {{m}}");
        }
    }
}
