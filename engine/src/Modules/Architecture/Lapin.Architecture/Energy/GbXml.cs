using System.Globalization;
using System.Text;
using System.Xml;
using Lapin.Geometry;

namespace Lapin.Architecture.Energy;

/// <summary>
/// The energy model as gbXML (https://www.gbxml.org, the schema's documents declaring version 0.37, what OpenStudio reads):
/// a Campus with its Location and one Building of storeys and spaces, the surfaces (second-level space boundaries) with
/// their openings, then the constructions, layers (one material each), materials and window types. Written after the
/// public schema with the framework's own XML writer, no dependency. Metres, square metres, cubic metres, °C; every
/// polygon counter-clockwise seen from outside its first adjacent space (its outward normal by the right-hand rule pointing
/// away from it); a construction's layers from outside (the other space, or the outdoors) to inside.
/// </summary>
public static class GbXml
{
    public const string Ns = "http://www.gbxml.org/schema";
    public const string Version = "0.37";

    static string N(double v) => Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);

    public static byte[] Write(EnergyModel model)
    {
        var used = model.Surfaces.Select(s => s.ConstructionId)
            .Concat(model.Surfaces.SelectMany(s => s.Openings).Select(o => o.ConstructionId).OfType<string>()).ToHashSet();
        var constructions = model.Constructions.Where(c => used.Contains(c.Id)).ToList();
        var materials = constructions.SelectMany(c => c.Materials).Distinct().Select(model.Material).ToList();
        var windows = model.Surfaces.SelectMany(s => s.Openings).Select(o => o.WindowTypeId).OfType<string>().ToHashSet();

        var ms = new MemoryStream();
        using (var w = XmlWriter.Create(ms, new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) }))
        {
            w.WriteStartDocument();
            w.WriteStartElement("gbXML", Ns);
            w.WriteAttributeString("temperatureUnit", "C");
            w.WriteAttributeString("lengthUnit", "Meters");
            w.WriteAttributeString("areaUnit", "SquareMeters");
            w.WriteAttributeString("volumeUnit", "CubicMeters");
            w.WriteAttributeString("useSIUnitsForResults", "true");
            w.WriteAttributeString("version", Version);

            w.WriteStartElement("Campus", Ns);
            w.WriteAttributeString("id", "campus");
            w.WriteElementString("Name", Ns, model.Name);
            w.WriteStartElement("Location", Ns);
            w.WriteElementString("Name", Ns, model.Name);
            // Required by the schema; Lapin does not keep one.
            w.WriteElementString("ZipcodeOrPostalCode", Ns, "00000");
            if (model.Longitude is { } lon) w.WriteElementString("Longitude", Ns, N(lon));
            if (model.Latitude is { } lat) w.WriteElementString("Latitude", Ns, N(lat));
            Value(w, "Elevation", model.Elevation, "Meters");
            // Degrees clockwise from true north to the model's +Y: the base point's angle.
            w.WriteElementString("CADModelAzimuth", Ns, N(model.NorthAxis));
            w.WriteEndElement();

            w.WriteStartElement("Building", Ns);
            w.WriteAttributeString("id", "building");
            w.WriteAttributeString("buildingType", "Unknown");
            w.WriteElementString("Name", Ns, model.Name);
            Value(w, "Area", model.Spaces.Sum(s => s.Area), null);
            foreach (var st in model.Storeys.Where(st => model.Spaces.Any(s => s.StoreyId == st.Id)))
            {
                w.WriteStartElement("BuildingStorey", Ns);
                w.WriteAttributeString("id", st.Id);
                w.WriteElementString("Name", Ns, st.Name);
                Value(w, "Level", st.Level, null);
                w.WriteEndElement();
            }
            foreach (var s in model.Spaces)
            {
                w.WriteStartElement("Space", Ns);
                w.WriteAttributeString("id", s.Id);
                w.WriteAttributeString("buildingStoreyIdRef", s.StoreyId);
                w.WriteElementString("Name", Ns, s.Name);
                Value(w, "Area", s.Area, null);
                Value(w, "Volume", s.Volume, null);
                w.WriteStartElement("PlanarGeometry", Ns);
                Loop(w, s.Outer.Select(p => p.At(s.Z0)).ToList());
                w.WriteEndElement();
                w.WriteElementString("CADObjectId", Ns, s.RoomId);
                w.WriteEndElement();
            }
            w.WriteEndElement(); // Building

            foreach (var s in model.Surfaces) Surface(w, s);
            w.WriteEndElement(); // Campus

            foreach (var c in constructions)
            {
                w.WriteStartElement("Construction", Ns);
                w.WriteAttributeString("id", c.Id);
                w.WriteElementString("Name", Ns, c.Name);
                if (c.U is { } u) Value(w, "U-value", u, "WPerSquareMeterK");
                foreach (var (mat, i) in c.Materials.Select((x, i) => (x, i)))
                {
                    w.WriteStartElement("LayerId", Ns);
                    w.WriteAttributeString("layerIdRef", $"{c.Id}-l{i + 1}");
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            }
            foreach (var c in constructions)
                foreach (var (mat, i) in c.Materials.Select((x, i) => (x, i)))
                {
                    w.WriteStartElement("Layer", Ns);
                    w.WriteAttributeString("id", $"{c.Id}-l{i + 1}");
                    w.WriteStartElement("MaterialId", Ns);
                    w.WriteAttributeString("materialIdRef", mat);
                    w.WriteEndElement();
                    w.WriteEndElement();
                }
            foreach (var mat in materials)
            {
                w.WriteStartElement("Material", Ns);
                w.WriteAttributeString("id", mat.Id);
                w.WriteElementString("Name", Ns, mat.Name);
                if (mat.Source != "material" || mat.MassIndicative) w.WriteElementString("Description", Ns, Describe(mat));
                if (mat.R is { } r) Value(w, "R-value", r, "SquareMeterKPerW");
                if (mat.Thickness > 0) Value(w, "Thickness", mat.Thickness, "Meters");
                if (mat.Lambda is { } l) Value(w, "Conductivity", l, "WPerMeterK");
                if (mat.Density is { } d) Value(w, "Density", d, "KgPerCubicM");
                if (mat.SpecificHeat is { } cp) Value(w, "SpecificHeat", cp, "JPerKgK");
                w.WriteEndElement();
            }
            foreach (var wt in model.WindowTypes.Where(x => windows.Contains(x.Id)))
            {
                w.WriteStartElement("WindowType", Ns);
                w.WriteAttributeString("id", wt.Id);
                w.WriteElementString("Name", Ns, wt.Name);
                if (wt.Indicative) w.WriteElementString("Description", Ns, "Lapin's indicative glazing where the window's data has none: check it.");
                Value(w, "U-value", wt.U, "WPerSquareMeterK");
                Value(w, "SolarHeatGainCoeff", wt.G, "Fraction");
                w.WriteEndElement();
            }

            w.WriteEndElement(); // gbXML
            w.WriteEndDocument();
        }
        return ms.ToArray();
    }

    static string Describe(EnergyMaterial m) => m.Source switch
    {
        "declared" => $"R declared for the layer in its build-up; the conductivity is thickness ÷ R{(m.MassIndicative ? "; ρ and c indicative (Lapin, by the material's name): check them" : "")}.",
        "indicative" => $"λ indicative (Lapin, as {m.As}){(m.MassIndicative ? "; ρ and c indicative" : "")}: check it.",
        "air" => "Unventilated air layer: R after EN ISO 6946 Table 8 (indicative).",
        "none" => "No thermal conductivity known: give the material its own.",
        _ => m.MassIndicative ? "ρ and c indicative (Lapin, by the material's name): check them." : "",
    };

    static void Surface(XmlWriter w, EnergySurface s)
    {
        w.WriteStartElement("Surface", Ns);
        w.WriteAttributeString("id", s.Id);
        w.WriteAttributeString("surfaceType", s.Type);
        w.WriteAttributeString("constructionIdRef", s.ConstructionId);
        if (s.Boundary != "Outdoors") w.WriteAttributeString("exposedToSun", "false");
        w.WriteElementString("Name", Ns, s.Name);
        for (var i = 0; i < s.Spaces.Count; i++)
        {
            w.WriteStartElement("AdjacentSpaceId", Ns);
            w.WriteAttributeString("spaceIdRef", s.Spaces[i]);
            // Seen from each space: the upper one's floor is the lower one's ceiling.
            if (s.Type == "InteriorFloor") w.WriteAttributeString("surfaceType", i == 0 ? "InteriorFloor" : "Ceiling");
            w.WriteEndElement();
        }
        var n = s.Normal;
        w.WriteStartElement("RectangularGeometry", Ns);
        w.WriteElementString("Azimuth", Ns, N(EnergyGeometry.Azimuth(n)));
        if (Rectangle(s.Points) is { } r)
        {
            Point(w, r.Origin);
            w.WriteElementString("Tilt", Ns, N(EnergyGeometry.Tilt(n)));
            w.WriteElementString("Height", Ns, N(r.Height));
            w.WriteElementString("Width", Ns, N(r.Width));
        }
        else w.WriteElementString("Tilt", Ns, N(EnergyGeometry.Tilt(n)));
        w.WriteEndElement();
        w.WriteStartElement("PlanarGeometry", Ns);
        Loop(w, s.Points);
        w.WriteEndElement();
        var origin = Rectangle(s.Points);
        foreach (var o in s.Openings)
        {
            w.WriteStartElement("Opening", Ns);
            w.WriteAttributeString("id", o.Id);
            w.WriteAttributeString("openingType", o.Type);
            if (o.WindowTypeId != null) w.WriteAttributeString("windowTypeIdRef", o.WindowTypeId);
            if (o.ConstructionId != null) w.WriteAttributeString("constructionIdRef", o.ConstructionId);
            w.WriteElementString("Name", Ns, o.Name);
            if (origin is { } so && Rectangle(o.Points) is { } or)
            {
                // From the surface's bottom-left corner seen from outside: along its width, then up.
                var along = (Vec3Sub(or.Origin, so.Origin) is var v) ? Dot(v, so.Right) : 0;
                var up = Dot(Vec3Sub(or.Origin, so.Origin), so.Up);
                w.WriteStartElement("RectangularGeometry", Ns);
                w.WriteStartElement("CartesianPoint", Ns);
                w.WriteElementString("Coordinate", Ns, N(along));
                w.WriteElementString("Coordinate", Ns, N(up));
                w.WriteEndElement();
                w.WriteElementString("Height", Ns, N(or.Height));
                w.WriteElementString("Width", Ns, N(or.Width));
                w.WriteEndElement();
            }
            w.WriteStartElement("PlanarGeometry", Ns);
            Loop(w, o.Points);
            w.WriteEndElement();
            w.WriteElementString("CADObjectId", Ns, o.ElementId);
            w.WriteEndElement();
        }
        if (s.ElementId != null) w.WriteElementString("CADObjectId", Ns, s.ElementId);
        w.WriteEndElement();
    }

    static Vec3 Vec3Sub(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    /// <summary>A vertical rectangle written upper-left, lower-left, lower-right, upper-right (walls, their openings): its bottom-left corner, its directions, its sizes.</summary>
    static (Vec3 Origin, Vec3 Right, Vec3 Up, double Width, double Height)? Rectangle(IReadOnlyList<Vec3> p)
    {
        if (p.Count != 4) return null;
        var right = Vec3Sub(p[2], p[1]);
        var up = Vec3Sub(p[0], p[1]);
        var (wl, hl) = (right.Length, up.Length);
        if (wl < 1e-9 || hl < 1e-9 || Math.Abs(Dot(right, up)) > 1e-6 * wl * hl || Math.Abs(up.Z - hl) > 1e-9) return null;
        return (p[1], new Vec3(right.X / wl, right.Y / wl, right.Z / wl), new Vec3(up.X / hl, up.Y / hl, up.Z / hl), wl, hl);
    }

    static void Loop(XmlWriter w, IReadOnlyList<Vec3> pts)
    {
        w.WriteStartElement("PolyLoop", Ns);
        foreach (var p in pts) Point(w, p);
        w.WriteEndElement();
    }

    static void Point(XmlWriter w, Vec3 p)
    {
        w.WriteStartElement("CartesianPoint", Ns);
        w.WriteElementString("Coordinate", Ns, N(p.X));
        w.WriteElementString("Coordinate", Ns, N(p.Y));
        w.WriteElementString("Coordinate", Ns, N(p.Z));
        w.WriteEndElement();
    }

    static void Value(XmlWriter w, string name, double v, string? unit)
    {
        w.WriteStartElement(name, Ns);
        if (unit != null) w.WriteAttributeString("unit", unit);
        w.WriteString(N(v));
        w.WriteEndElement();
    }
}
