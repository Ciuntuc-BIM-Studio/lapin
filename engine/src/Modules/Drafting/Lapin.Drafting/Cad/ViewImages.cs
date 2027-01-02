using System.Text.Json.Nodes;
using Lapin.Drawing.Svg;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Cde.PdfRemarks;

namespace Lapin.Drafting.Cad;

/// <summary>
/// Pictures and PDFs to trace over (a tester's wish, #89, decision 371). An image (a scan, a photo, a page of a PDF) lies in a
/// view as a <see cref="Class"/>: its bottom-left corner, its width and height in the view's metres, its turn, its
/// see-through; drawn under everything, moved and turned as any drafting, scaled true by two points and the distance between
/// them. A PDF page's lines come in as drafted polylines at the scale its drawing was made to, its pictures as images, the
/// whole as one group named after the file, so it moves as one.
/// </summary>
public static class ViewImages
{
    public const string Class = "LapinViewImage";

    public static IEnumerable<Entity> On(IModelView m, string viewId) => m.OfClass(Class).Where(e => e.Str("viewId") == viewId);

    static Vec2 P(JsonNode? n) => Args.PointOf(n);

    /// <summary>An image's four corners in the view: from its bottom-left corner, along its turn.</summary>
    public static Vec2[] Corners(Entity e)
    {
        var o = new Vec2(e.Num("x"), e.Num("y"));
        var r = e.Num("rotation") * Math.PI / 180;
        var (u, v) = (new Vec2(Math.Cos(r), Math.Sin(r)), new Vec2(-Math.Sin(r), Math.Cos(r)));
        double w = e.Num("width"), h = e.Num("height");
        return [o, o + u * w, o + u * w + v * h, o + v * h];
    }

    /// <summary>A PNG's or a JPEG's size in pixels, from its header; null when neither says.</summary>
    public static (int W, int H)? PixelSize(byte[] b)
    {
        if (b.Length > 24 && b[0] == 0x89 && b[1] == 0x50)
            return ((b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23]);
        if (b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8)
            for (var i = 2; i + 9 < b.Length;)
            {
                if (b[i] != 0xFF) { i++; continue; }
                var marker = b[i + 1];
                var len = (b[i + 2] << 8) | b[i + 3];
                // A start of frame (SOF0–SOF15 but DHT, JPG, DAC): its height then its width.
                if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                    return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
                i += 2 + len;
            }
        return null;
    }

    /// <summary>An image resource made from bytes and a picture of it laid in a view.</summary>
    /// <remarks><paramref name="svg"/>: the SVG the picture was rasterised from (made safe), kept on the image beside it.</remarks>
    public static Entity Place(ICommandContext ctx, string viewId, byte[] bytes, string mime, string name, Vec2 at, double width, double? height, double rotation, double opacity, string? svg = null)
    {
        var attrs = new JsonObject { ["mime"] = mime, ["data"] = Convert.ToBase64String(bytes) };
        if (svg != null) attrs["svg"] = svg;
        var image = new Entity(ctx.NewId(), Images.Class, name, attrs);
        ctx.Add(image);
        var (pw, ph) = PixelSize(bytes) ?? (1, 1);
        var h = height ?? width * ph / Math.Max(1, pw);
        var e = new Entity(ctx.NewId(), Class, name, new JsonObject
        {
            ["viewId"] = viewId, ["image"] = image.Id, ["x"] = at.X, ["y"] = at.Y, ["width"] = width, ["height"] = h,
            ["rotation"] = rotation, ["opacity"] = Math.Clamp(opacity, 0.05, 1),
        });
        ctx.Add(e);
        return e;
    }

    static byte[] Bytes(JsonObject a, out string name)
    {
        if ((string?)a["data"] is { Length: > 0 } data)
        {
            name = (string?)a["name"] ?? "file";
            try { return Convert.FromBase64String(data); }
            catch (FormatException) { throw new CommandException("The file's data is not base64."); }
        }
        var path = HostFiles.Check((string?)a["path"] ?? throw new CommandException("Which file?"));
        if (!File.Exists(path)) throw new CommandException($"There is no file at {path}.");
        name = Path.GetFileName(path);
        return File.ReadAllBytes(path);
    }

    /// <summary>An image grown or shrunk by <paramref name="k"/> about <paramref name="p"/>: its corner carried, its size scaled, its turn kept.</summary>
    public static Entity Scaled(Entity e, Vec2 p, double k)
    {
        var attrs = e.CloneAttrs();
        var moved = p + (new Vec2(e.Num("x"), e.Num("y")) - p) * k;
        attrs["x"] = moved.X; attrs["y"] = moved.Y;
        attrs["width"] = e.Num("width") * k; attrs["height"] = e.Num("height") * k;
        return e.With(attrs: attrs);
    }

    /// <summary>
    /// A group's images and its drafting (an imported PDF's, forum 143), to scale true together; a group holding anything else
    /// (a model's element, which has its own size) is refused, as is one with neither.
    /// </summary>
    static (List<Entity> Images, List<string> Drafted) Members(IModelView m, Entity group)
    {
        var images = new List<Entity>();
        var drafted = new List<string>();
        foreach (var id in Groups.MembersOf(m, group.Id))
        {
            var e = m.Get(id);
            if (e is { Class: Class }) images.Add(e);
            else if (e is { Class: IfcClass.Annotation } && e.Str("viewId") is { Length: > 0 }) drafted.Add(id);
            else throw new CommandException($"„{group.Name}” holds more than drawing and images: only an image or an imported PDF's group scales true.");
        }
        if (images.Count == 0 && drafted.Count == 0) throw new CommandException($"„{group.Name}” has nothing to scale.");
        return (images, drafted);
    }

    /// <summary>What scaling or aligning an image takes: the image itself, or an imported PDF's group's images and drafting.</summary>
    static (List<Entity> Images, List<string> Drafted) Targets(IModelView m, string id, string verb) => m.Get(id) switch
    {
        { Class: Class } x => ([x], []),
        { Class: Groups.Class } g => Members(m, g),
        _ => throw new CommandException($"Pick an image, or an imported PDF's group, to {verb}."),
    };

    static (Vec2, Vec2) Pair(JsonNode? n, string what) =>
        n is JsonArray { Count: 2 } two ? (P(two[0]), P(two[1])) : throw new CommandException($"„{what}” is two points.");

    /// <summary>The similarity taking <paramref name="s"/> to <paramref name="t"/>, scaled by <paramref name="k"/> and turned by <paramref name="turn"/> (radians) about it.</summary>
    public static Placement2D Aligning(Vec2 s, Vec2 t, double k, double turn)
    {
        var (c, sn) = (Math.Cos(turn), Math.Sin(turn));
        return new(p => { var v = (p - s) * k; return new Vec2(t.X + v.X * c - v.Y * sn, t.Y + v.X * sn + v.Y * c); }, turn, false);
    }

    /// <summary>An image carried by a similarity <paramref name="t"/> of scale <paramref name="k"/>: its corner and turn follow, its size scales.</summary>
    public static Entity Aligned(Entity e, Placement2D t, double k)
    {
        var attrs = e.CloneAttrs();
        var c = Corners(e);
        var (o, u) = (t.Point(c[0]), t.Point(c[1]) - t.Point(c[0]));
        attrs["x"] = o.X; attrs["y"] = o.Y;
        attrs["rotation"] = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
        attrs["width"] = e.Num("width") * k; attrs["height"] = e.Num("height") * k;
        return e.With(attrs: attrs);
    }

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Image to trace",
        [
            new("width", "Width", "length", Min: 0.01), new("height", "Height", "length", Min: 0.01), new("rotation", "Rotation", "angle"),
            new("opacity", "Opacity", "number", Min: 0.05, Max: 1),
        ], "#888888", Kind: "annotation"));
        r.Service<IElementPlacement>(new ImagePlacement());

        // A picture into a view: at a point, as wide as asked (its height by its pixels), half see-through. An SVG (forum topic
        // 562, decision 3875) comes as its picture, a PNG the interface rasterised from it (`data`), and its text
        // (`svg`), made safe and kept on the image: sheets show the picture, the PDF and the DXF draw the SVG as vectors.
        r.Command("placeImage", "Import image", (ctx, a) =>
        {
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("An image goes into a view.");
            var bytes = Bytes(a, out var name);
            var svg = (string?)a["svg"] is { Length: > 0 } text ? Images.CheckedSvg(text) : null;
            if (svg == null && SvgSafe.Is(bytes))
                throw new CommandException("An SVG comes in with its picture: a PNG of it as the data and the SVG's text as svg (Lapin's interface makes the picture).");
            var mime = Images.Sniff(bytes) ?? throw new CommandException("An image to trace is a PNG, a JPEG or an SVG (a PDF is imported as a PDF).");
            if (svg != null && mime != "image/png") throw new CommandException("An SVG's picture is a PNG.");
            if (bytes.Length > 40 * 1024 * 1024) throw new CommandException("An image is at most 40 MB.");
            var at = a["at"] is JsonArray ? P(a["at"]) : default;
            var width = Json.Number(a["width"]) ?? 10;
            if (!(width > 0)) throw new CommandException("An image needs a width.");
            var e = Place(ctx, view.Id, bytes, mime, Path.GetFileNameWithoutExtension(name), at, width, null, Json.Number(a["rotation"]) ?? 0, Json.Number(a["opacity"]) ?? 0.5, svg);
            return new JsonObject { ["id"] = e.Id };
        });

        // An image scaled true: two points on it and the distance they really are apart; it grows or shrinks about the first.
        // A PDF's import (a group of drafted lines and images, forum 143) scales whole by the same rule, one undo step.
        r.Command("calibrateImage", "Scale image", (ctx, a) =>
        {
            var (images, drafted) = Targets(ctx.Model, (string?)a["id"] ?? "", "scale");
            var (p, q) = (P(a["a"]), P(a["b"]));
            var length = Json.Number(a["length"]) ?? 0;
            var d = (q - p).Length;
            if (d < 1e-6 || !(length > 0)) throw new CommandException("Two different points and the distance between them, please.");
            var k = length / d;
            Pins.Refuse(images);
            foreach (var e in images) ctx.Replace(Scaled(e, p, k));
            if (drafted.Count > 0)
                DraftCommands.Transform(ctx, new JsonObject
                {
                    ["op"] = "scale", ["center"] = new JsonArray(p.X, p.Y), ["factor"] = k,
                    ["ids"] = new JsonArray([.. drafted.Select(x => (JsonNode)x)]),
                });
            return new JsonObject { ["factor"] = k };
        });

        // An image aligned by two pairs of points (forum topic 676): a point on it and where it goes, then a second and where that
        // goes; it is moved, turned and scaled alike both ways so that both land on their places (no stretch). A PDF's group goes
        // whole by the same rule, one undo step, its ids kept.
        r.Command("alignImage", "Align image", (ctx, a) =>
        {
            var (images, drafted) = Targets(ctx.Model, (string?)a["id"] ?? "", "align");
            var (s1, s2) = Pair(a["from"], "from");
            var (t1, t2) = Pair(a["to"], "to");
            var (ds, dt) = (s2 - s1, t2 - t1);
            if (ds.Length < 1e-6) throw new CommandException("The two points on the image are the same point: pick two points apart.");
            if (dt.Length < 1e-6) throw new CommandException("The two places they go to are the same point: pick two places apart.");
            var k = dt.Length / ds.Length;
            var turn = Math.Atan2(dt.Y, dt.X) - Math.Atan2(ds.Y, ds.X);
            var deg = turn * 180 / Math.PI;
            Pins.Refuse(images);
            var t = Aligning(s1, t1, k, turn);
            foreach (var e in images) ctx.Replace(Aligned(e, t, k));
            if (drafted.Count > 0)
            {
                JsonArray Ids() => new([.. drafted.Select(x => (JsonNode)x)]);
                // Scaled and turned about the first point, then carried to where it goes.
                if (Math.Abs(k - 1) > 1e-12) DraftCommands.Transform(ctx, new JsonObject { ["op"] = "scale", ["center"] = new JsonArray(s1.X, s1.Y), ["factor"] = k, ["ids"] = Ids() });
                if (Math.Abs(turn) > 1e-12) DraftCommands.Transform(ctx, new JsonObject { ["op"] = "rotate", ["center"] = new JsonArray(s1.X, s1.Y), ["angle"] = deg, ["ids"] = Ids() });
                var by = t1 - s1;
                if (by.Length > 1e-12) DraftCommands.Transform(ctx, new JsonObject { ["op"] = "move", ["by"] = new JsonArray(by.X, by.Y), ["ids"] = Ids() });
            }
            return new JsonObject { ["factor"] = k, ["angle"] = deg };
        });

        // An SVG picked to import (forum topic 562, decision 3875): its text made safe and its own size (CSS pixels),
        // for the interface to rasterise; by its bytes or, on the desktop, its path. Nothing else is read back: a file that is
        // not an SVG is refused.
        r.Query("svgSource", (q, a) =>
        {
            var bytes = Bytes(a, out var name);
            var (svg, problem) = SvgSafe.Clean(bytes);
            if (svg == null) throw new CommandException(problem!);
            var (w, h) = SvgSafe.Size(svg);
            return new JsonObject { ["name"] = name, ["svg"] = svg, ["width"] = Math.Round(w, 3), ["height"] = Math.Round(h, 3) };
        });

        // What a PDF holds: its pages and their sizes (mm), to choose from.
        r.Query("pdfInfo", (q, a) =>
        {
            var bytes = Bytes(a, out var name);
            var pages = PdfImport.Pages(bytes);
            return new JsonObject
            {
                ["name"] = name,
                ["pages"] = new JsonArray(pages.Select(p => (JsonNode)new JsonArray(Math.Round(p.W * 25.4 / 72, 1), Math.Round(p.H * 25.4 / 72, 1))).ToArray()),
            };
        });

        // A PDF page into a view: its lines as drafted polylines and its pictures as images, at the scale its drawing was made to
        // (1:N, a paper millimetre N view millimetres), its bottom-left corner at a point; all of it one group named after the file.
        r.Command("importPdf", "Import PDF", (ctx, a) =>
        {
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("A PDF is imported into a view.");
            var bytes = Bytes(a, out var name);
            var index = (int)(Json.Number(a["page"]) ?? 1) - 1;
            var page = PdfImport.Read(bytes, index);
            var scale = Json.Number(a["scale"]) ?? 100;
            if (!(scale > 0)) throw new CommandException("The PDF's scale is 1:N, N above 0.");
            var at = a["at"] is JsonArray ? P(a["at"]) : default;
            var k = 25.4 / 72 / 1000 * scale;
            Vec2 Map(Vec2 p) => at + p * k;
            bool Flag(string key) => a[key] is not JsonValue v || !v.TryGetValue<bool>(out var b) || b;
            var layer = (string?)a["layer"] is { Length: > 0 } l && Drafts.Layers(ctx.Model).Any(x => x.Name == l) ? l : "0";
            var made = new List<string>();
            var title = Path.GetFileNameWithoutExtension(name);
            if (Flag("pictures"))
                foreach (var pic in page.Pictures)
                {
                    var c = pic.Corners.Select(Map).ToArray();
                    var (u, v) = (c[1] - c[0], c[3] - c[0]);
                    if (u.Length < 1e-6 || v.Length < 1e-6) continue;
                    var e = Place(ctx, view.Id, pic.Bytes, pic.Mime, $"{title}, p. {index + 1}", c[0], u.Length, v.Length, Math.Atan2(u.Y, u.X) * 180 / Math.PI, Json.Number(a["opacity"]) ?? 0.6);
                    made.Add(e.Id);
                }
            var lines = 0;
            if (Flag("lines"))
                foreach (var path in page.Paths)
                {
                    var pts = path.Points.Select(Map).ToList();
                    // Points closer than a tenth of a millimetre of paper go.
                    var kept = new List<Vec2> { pts[0] };
                    foreach (var p in pts.Skip(1)) if ((p - kept[^1]).Length > k * 0.28) kept.Add(p);
                    if (kept.Count < 2) continue;
                    var closed = path.Closed && kept.Count > 2;
                    var shape = kept.Count == 2 && !closed ? (Shape)new Line(kept[0], kept[1]) : new Polyline(kept, closed);
                    made.Add(Drafts.Add(ctx, view.Id, layer, shape).Id);
                    lines++;
                }
            if (made.Count == 0) throw new CommandException(page.Warnings.Count > 0 ? page.Warnings[0] : "The page has no lines or pictures to import (only text, perhaps).");
            var group = Groups.Make(ctx, title, made);
            return new JsonObject
            {
                ["groupId"] = group?.Id, ["lines"] = lines, ["pictures"] = made.Count - lines,
                ["warnings"] = new JsonArray(page.Warnings.Select(w => (JsonNode)w).ToArray()),
            };
        });
    }

    /// <summary>The view's images, under all its drawing, with a hairline round each to pick it by.</summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        foreach (var e in On(c.Model, c.View.Id))
        {
            if (e.Str("image") is not { } image) continue;
            var corners = Corners(e);
            var mk = new ViewMark(e.Id);
            // A PenImage's corners run top left, top right, bottom right, bottom left; ours run from the bottom left (decision 428:
            // laid in the other order the picture was drawn upside down, which read as mirrored).
            mk.Images.Add(new PenImage(image, [corners[3], corners[2], corners[1], corners[0]], Math.Clamp(e.NumOrNull("opacity") ?? 0.5, 0.05, 1)));
            mk.Polyline(corners, true, Views.ConstructionLayer, 0.13, "#9a9a9a");
            mk.Snaps.AddRange(corners);
            yield return mk;
        }
    }
}

/// <summary>An image moved, turned or mirrored with its view's drafting: its corner and turn follow (a mirror turns it back the other way).</summary>
sealed class ImagePlacement : IElementPlacement
{
    public bool Handles(Entity e) => e.Class == ViewImages.Class;

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        var attrs = e.CloneAttrs();
        var c = ViewImages.Corners(e).Select(t.Point).ToArray();
        // Mirrored, the picture would read backwards: its corner taken from the mirrored bottom-right instead.
        var (o, u) = t.Mirrored ? (c[1], c[0] - c[1]) : (c[0], c[1] - c[0]);
        attrs["x"] = o.X; attrs["y"] = o.Y;
        attrs["rotation"] = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
        ctx.Replace(e.With(attrs: attrs));
    }
}
