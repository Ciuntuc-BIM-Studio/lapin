using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Something other than a view a sheet can show (a schedule): its pages laid
/// out in paper millimetres (y down from the top-left), at most as wide as asked.
/// </summary>
public interface ISheetContent
{
    bool Handles(Entity e);
    /// <summary>Its pages, each with its size and pens; <paramref name="maxWidth"/> and <paramref name="maxHeight"/> (paper mm) wrap and page it.</summary>
    IReadOnlyList<(double W, double H, List<Pen> Pens)> Pages(IQueryContext q, Entity e, double maxWidth, double? maxHeight);
}

/// <summary>
/// A view on a sheet: where its centre sits on the paper (mm, from the top-left), its box (0 × 0: fits the drawing), the drawing
/// point at its centre (null: the drawing's centre); or bound to a named <see cref="Boundary"/> of its view (decision 236), which
/// gives the box and the middle. A <see cref="Pinned"/> one stays where it is: not moved, nudged or cropped on the sheet.
/// </summary>
public sealed record SheetViewport(string Id, string ViewId, double X, double Y, double Width = 0, double Height = 0, Vec2? Center = null, int Page = 1, string? Boundary = null, bool Pinned = false)
{
    /// <summary>
    /// A shape of its own (GitHub issue 90, decision 1311): the polygon it is cropped to, its nodes in paper mm from its centre
    /// (X, Y), so it moves with it; its box is the box round it. Null: its box.
    /// </summary>
    public IReadOnlyList<Vec2>? Shape { get; init; }

    /// <summary>Its title on the sheet (in-app report 244): shown or not, moved off its place, turned; <see cref="ViewportTitle.Default"/>: as always.</summary>
    public ViewportTitle Title { get; init; } = ViewportTitle.Default;

    /// <summary>Its own print colours (forum topic 611, decision 4363): a coloured 3D view kept in colour on a grey sheet; null: the sheet's.</summary>
    public PrintColour? Colour { get; init; }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["id"] = Id, ["viewId"] = ViewId, ["x"] = X, ["y"] = Y, ["width"] = Width, ["height"] = Height };
        if (Center is { } c) o["center"] = new JsonArray(c.X, c.Y);
        if (Page > 1) o["page"] = Page;
        if (Boundary != null) o["boundary"] = Boundary;
        if (Pinned) o["pinned"] = true;
        if (Shape is { Count: >= 3 } sh) o["shape"] = new JsonArray([.. sh.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 4), Math.Round(p.Y, 4)))]);
        if (Title.ToJson() is { } t) o["title"] = t;
        if (Colour is { } mode) o[Sheets.ColourKey] = PrintColours.NameOf(mode);
        return o;
    }

    public static SheetViewport? From(JsonNode? n) => n is JsonObject o && (string?)o["id"] is { } id && (string?)o["viewId"] is { } v
        ? new SheetViewport(id, v, Json.Number(o["x"]) ?? 0, Json.Number(o["y"]) ?? 0, Json.Number(o["width"]) ?? 0, Json.Number(o["height"]) ?? 0,
            Args.TryPoint(o["center"]),
            (int)(Json.Number(o["page"]) ?? 1), (string?)o["boundary"], o["pinned"] is JsonValue pv && pv.TryGetValue<bool>(out var pinned) && pinned)
        { Shape = o["shape"] is JsonArray sa && sa.Select(Args.TryPoint).OfType<Vec2>().ToList() is { Count: >= 3 } sh ? sh : null, Title = ViewportTitle.From(o["title"]), Colour = PrintColours.Parse((string?)o[Sheets.ColourKey]) }
        : null;
}

/// <summary>
/// A viewport's title on its sheet (in-app report 244, decision 1571): shown or hidden, moved by (Dx, Dy) paper mm from its
/// place (under the box's lower-left corner) and turned by Angle degrees anticlockwise on the paper about its insertion
/// point; kept on the viewport, so the screen, the PDF and the DXF print it the same. Stored as
/// <c>title: {hidden: true, offset: [dx, dy], angle}</c>, each only when set.
/// </summary>
public sealed record ViewportTitle(bool Shown = true, double Dx = 0, double Dy = 0, double Angle = 0)
{
    public static readonly ViewportTitle Default = new();

    public JsonObject? ToJson()
    {
        if (this == Default) return null;
        var o = new JsonObject();
        if (!Shown) o["hidden"] = true;
        if (Dx != 0 || Dy != 0) o["offset"] = new JsonArray(Math.Round(Dx, 3), Math.Round(Dy, 3));
        if (Angle != 0) o["angle"] = Math.Round(Angle, 3);
        return o;
    }

    public static ViewportTitle From(JsonNode? n)
    {
        if (n is not JsonObject o) return Default;
        var off = Args.TryPoint(o["offset"]) ?? new Vec2(0, 0);
        return new ViewportTitle(!(o["hidden"] is JsonValue h && h.TryGetValue<bool>(out var hidden) && hidden), off.X, off.Y, Norm(Json.Number(o["angle"]) ?? 0));
    }

    /// <summary>A turn kept between −180 and 180 degrees.</summary>
    public static double Norm(double deg)
    {
        if (!double.IsFinite(deg)) return 0;
        var t = ((deg % 360) + 540) % 360 - 180;
        return t == -180 ? 180 : t;
    }

    /// <summary>A paper point (mm, y down) turned about <paramref name="c"/> by the angle (anticlockwise on the paper).</summary>
    public static Vec2 Turn(Vec2 p, Vec2 c, double deg)
    {
        var a = deg * Math.PI / 180;
        var (cos, sin) = (Math.Cos(a), Math.Sin(a));
        var d = p - c;
        return new Vec2(c.X + d.X * cos + d.Y * sin, c.Y - d.X * sin + d.Y * cos);
    }

    /// <summary>
    /// Pens turned about <paramref name="c"/>: their lines, fills, texts and pictures. The exact curves and hatches DXF reads
    /// beside the strokes are dropped (the chords stay, turned), as they no longer lie where they were laid.
    /// </summary>
    public static void TurnPens(IEnumerable<Pen> pens, Vec2 c, double deg)
    {
        if (Math.Abs(deg) < 1e-9) return;
        foreach (var p in pens)
        {
            for (var i = 0; i < p.Segments.Count; i++) p.Segments[i] = (Turn(p.Segments[i].A, c, deg), Turn(p.Segments[i].B, c, deg));
            for (var i = 0; i < p.Loops.Count; i++) p.Loops[i] = [.. p.Loops[i].Select(q => Turn(q, c, deg))];
            for (var i = 0; i < p.Texts.Count; i++) p.Texts[i] = p.Texts[i] with { At = Turn(p.Texts[i].At, c, deg), Angle = p.Texts[i].Angle + deg };
            for (var i = 0; i < p.Images.Count; i++) p.Images[i] = p.Images[i] with { Corners = [.. p.Images[i].Corners.Select(q => Turn(q, c, deg))] };
            p.Curves.Clear();
            p.Paths.Clear();
            p.Hatches.Clear();
            p.Dimensions.Clear();
            p.Clip = null;
        }
    }
}

/// <summary>
/// Sheets (the old Lapin's, part of core): paper A0–A4 in either orientation,
/// a frame 10 mm in, a 180 × 50 mm title block, and views placed on them at
/// their own scale. A sheet is a <c>LapinSheet</c> entity (not exported to
/// IFC). Paper millimetres from the top-left corner; a viewport maps the
/// view's metres to paper by its scale (1:N: 1 m is 1000 / N mm).
/// </summary>
public static class Sheets
{
    public const string Class = "LapinSheet";
    public static readonly Dictionary<string, (double W, double H)> Papers = new()
    {
        ["A0"] = (1189, 841), ["A1"] = (841, 594), ["A2"] = (594, 420), ["A3"] = (420, 297), ["A4"] = (297, 210),
        // ISO 216's long sheets (an A size several times its short side: a plan along a road, a facade) and the North American ones.
        ["A0x2"] = (1682, 1189), ["A1x3"] = (1783, 841), ["A2x3"] = (1261, 594), ["A3x3"] = (891, 420), ["A3x4"] = (1189, 420), ["A4x3"] = (630, 297),
        ["Letter"] = (279.4, 215.9), ["Tabloid"] = (431.8, 279.4), ["ARCH D"] = (914.4, 609.6), ["ARCH E"] = (1219.2, 914.4),
    };

    /// <summary>A paper of the user's own size (a tester's wish, #89): <c>paperWidth</c> × <c>paperHeight</c> mm, as typed.</summary>
    public const string Custom = "custom";
    public static readonly string[] PaperChoices = [.. Papers.Keys, Custom];
    const double MinPaper = 100, MaxPaper = 5000;

    static string CheckPaper(string paper) => paper == Custom || Papers.ContainsKey(paper) ? paper
        : throw new CommandException($"A sheet's paper is one of {string.Join(", ", PaperChoices)}.");

    /// <summary>A custom paper's size from a command's arguments, kept on the sheet (mm, 100 to 5000).</summary>
    static void CustomSize(JsonObject attrs, JsonObject a)
    {
        double Size(string k, double d) => Math.Clamp(Json.Number(a[k]) ?? d, MinPaper, MaxPaper);
        attrs["paperWidth"] = Size("paperWidth", 1000);
        attrs["paperHeight"] = Size("paperHeight", 700);
    }
    public static readonly int[] Scales = [1, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000];
    public const double Margin = 10;
    public static readonly (double W, double H) TitleBlock = (180, 50);
    /// <summary>Paper pens: the frame and title block rules (mm).</summary>
    const double FramePen = 0.5, RulePen = 0.25;

    public static (double W, double H) PaperOf(Entity sheet)
    {
        // A custom paper is as wide and tall as typed; the orientation turns only the standard ones.
        if (sheet.Str("paper") == Custom)
            return (Math.Clamp(sheet.NumOrNull("paperWidth") ?? 1000, MinPaper, MaxPaper), Math.Clamp(sheet.NumOrNull("paperHeight") ?? 700, MinPaper, MaxPaper));
        var (w, h) = Papers.GetValueOrDefault(sheet.Str("paper") ?? "A1", Papers["A1"]);
        return sheet.Str("orientation") == "portrait" ? (h, w) : (w, h);
    }

    public static List<SheetViewport> Viewports(Entity sheet) =>
        sheet.Attrs["viewports"] is JsonArray a ? a.Select(SheetViewport.From).OfType<SheetViewport>().ToList() : [];

    /// <summary>A viewport box that fits a drawing's extent at its scale, plus a 10 mm margin (paper mm).</summary>
    public static (double W, double H) Fit((Vec2 Min, Vec2 Max) bounds, double scale)
    {
        var k = 1000 / scale;
        return (Math.Max(40, (bounds.Max.X - bounds.Min.X) * k + 20), Math.Max(30, (bounds.Max.Y - bounds.Min.Y) * k + 20));
    }

    /// <summary>A sheet's viewport as placed: its box on the paper and the transform from the view's metres.</summary>
    public sealed record Placement(SheetViewport Viewport, Entity View, Views.Rendered Drawing, double X0, double Y0, double X1, double Y1, Func<Vec2, Vec2> ToPaper, bool Content = false, int Pages = 1)
    {
        /// <summary>The drawing point at the box's middle, and the named boundary it shows (decision 236), if any.</summary>
        public Vec2 Middle { get; init; }
        public Entity? Boundary { get; init; }
        /// <summary>Paper mm per drawing metre.</summary>
        public double K => 1000 / Drawing.Scale;
        /// <summary>The turn (radians, anticlockwise) the view's drawing takes on the paper: a plan's orientation (decision 526); 0: as drawn.</summary>
        public double Turn { get; init; }
        /// <summary>The polygon it is cropped to (paper mm; GitHub issue 90, decision 1311), or null: its box.</summary>
        public IReadOnlyList<Vec2>? Shape => Content || Boundary != null || Viewport.Shape is not { Count: >= 3 } sh ? null : [.. sh.Select(p => new Vec2(Viewport.X + p.X, Viewport.Y + p.Y))];
        /// <summary>A move on the paper (mm, y down) as the move in the view's drawing (m) that shows as it.</summary>
        public Vec2 FromPaper(double dx, double dy) => Turning.Turn(new Vec2(dx / K, -dy / K), -Turn);
    }

    /// <summary>A viewport's boundary when it names one of its view's.</summary>
    static Entity? BoundaryOf(IModelView m, SheetViewport vp) =>
        vp.Boundary is { } bid && m.Get(bid) is { Class: ViewBoundaries.Class } b && b.Str("viewId") == vp.ViewId ? b : null;

    /// <summary>The frame's inner width and height on a sheet, less the title block's height (what a schedule pages into).</summary>
    public static (double W, double H) FrameSize(Entity sheet)
    {
        var (w, h) = PaperOf(sheet);
        return (w - 2 * Margin - 4, h - 2 * Margin - TitleBlock.H - 4);
    }

    /// <summary>As <see cref="FrameSize(Entity)"/> with the sheet's own title block (decision 340): its frame's margins and its block's height.</summary>
    public static (double W, double H) FrameSize(IModelView m, Entity sheet)
    {
        if (TitleBlocks.TemplateOf(m, sheet) == null) return FrameSize(sheet);
        var l = TitleBlocks.Layout(m, sheet);
        return (l.Frame.X1 - l.Frame.X0 - 4, l.Frame.Y1 - l.Frame.Y0 - (l.Taken.Y1 - l.Taken.Y0) - 4);
    }

    public static List<Placement> Place(IQueryContext q, Entity sheet)
    {
        var o = new List<Placement>();
        foreach (var vp in Viewports(sheet))
        {
            // A schedule (or any module's sheet content): its page, laid out in paper mm, centred on the viewport.
            if (q.Model.Get(vp.ViewId) is { } other && q.Services.All<ISheetContent>().FirstOrDefault(c => c.Handles(other)) is { } content)
            {
                var (fw, fh) = FrameSize(q.Model, sheet);
                var wrap = vp.Width > 0 ? Math.Max(60, Math.Min(vp.Width, fw)) : fw;
                var pages = content.Pages(q, other, wrap, fh);
                var (pw, ph, pp) = vp.Page - 1 < pages.Count ? pages[vp.Page - 1] : (40, 10, new List<Pen>());
                var bw = Math.Max(pw, vp.Width > 0 ? vp.Width : 0);
                var (x0, y0) = (vp.X - bw / 2, vp.Y - ph / 2);
                Vec2 Shift(Vec2 p) => new(p.X + x0, p.Y + y0);
                o.Add(new Placement(vp, other, new Views.Rendered(pp, [], null, 1000, "content", null, []), x0, y0, x0 + bw, y0 + ph, Shift, true, pages.Count));
                continue;
            }
            if (Views.Find(q.Model, vp.ViewId) is not { } view) continue;
            var r = Views.Render(q, view, print: true);
            var k = 1000 / r.Scale;
            // A turned plan (decision 526) lies on the paper as it shows on screen: its drawing turned about the middle the
            // viewport shows (kept in the view's own coordinates, so turning the view keeps that middle in the box), its box fitting it turned.
            var turn = Views.Turn(q.Model, view);
            Vec2 T(Vec2 p) => Turning.Turn(p, turn);
            var shown = turn == 0 ? r.Bounds : Turning.Bounds(r.Pens, turn);
            var (w, h) = vp.Width > 0 && vp.Height > 0 ? (vp.Width, vp.Height) : shown is { } b ? Fit(b, r.Scale) : (120, 80);
            var c = vp.Center ?? (shown is { } bb ? Turning.Turn((bb.Min + bb.Max) * 0.5, -turn) : new Vec2(0, 0));
            // A cropped view (forum topic 68): its box is its crop region as it shows (its annotation crop when that is on; else
            // the annotations it draws outside the region too, but not the grid axes, levels and other views' marks running
            // through it, which the box cuts: forum topic 619, a detail's viewport a metre wide for a section line far off),
            // with no margin round it.
            if (!(vp.Width > 0 && vp.Height > 0) && ViewCrops.ActiveOf(q.Model, view, r.Scale) is { } crop)
            {
                var (lo, hi) = crop.Annotations ?? crop.Model;
                if (crop.Annotations == null && AnnotationBounds(q.Model, r, turn) is { } drawn)
                    (lo, hi) = (new Vec2(Math.Min(lo.X, drawn.Min.X), Math.Min(lo.Y, drawn.Min.Y)), new Vec2(Math.Max(hi.X, drawn.Max.X), Math.Max(hi.Y, drawn.Max.Y)));
                (w, h) = ((hi.X - lo.X) * k, (hi.Y - lo.Y) * k);
                c = vp.Center ?? crop.World((lo + hi) * 0.5);
            }
            // Bound to a named boundary of its view: its box and middle are the boundary's (turned: the box round the boundary as it shows).
            var boundary = BoundaryOf(q.Model, vp);
            if (boundary != null)
            {
                var (bmin, bmax) = ViewBoundaries.Box(boundary);
                var corners = new[] { bmin, new Vec2(bmax.X, bmin.Y), bmax, new Vec2(bmin.X, bmax.Y) }.Select(T).ToList();
                (w, h, c) = ((corners.Max(p => p.X) - corners.Min(p => p.X)) * k, (corners.Max(p => p.Y) - corners.Min(p => p.Y)) * k, (bmin + bmax) * 0.5);
            }
            var tc = T(c);
            Vec2 ToPaper(Vec2 p) { var d = T(p) - tc; return new(vp.X + d.X * k, vp.Y - d.Y * k); }
            o.Add(new Placement(vp, view, r, vp.X - w / 2, vp.Y - h / 2, vp.X + w / 2, vp.Y + h / 2, ToPaper) { Middle = c, Boundary = boundary, Turn = turn });
        }
        return o;
    }

    /// <summary>
    /// What a cropped view draws outside its region that its viewport's box takes in (turned as the view shows): its annotations
    /// (dimensions, texts, tags, symbols), not its model's marks (inside the region) nor the datums every view of its level or
    /// line draws (grid axes, levels, sections', elevations' and callouts' marks), which reach far past a detail.
    /// </summary>
    static (Vec2 Min, Vec2 Max)? AnnotationBounds(IModelView m, Views.Rendered r, double turn)
    {
        var pts = new List<Vec2>();
        foreach (var mk in r.Marks)
        {
            if (ViewCrops.Active.OfModel(mk) || Datum(m, mk.Owner)) continue;
            foreach (var l in mk.Lines) pts.AddRange([l.A, l.B]);
            foreach (var (t, _) in mk.Texts) pts.AddRange([t.At, t.At + new Vec2(0, t.Height * r.Scale / 1000)]);
        }
        if (pts.Count == 0) return null;
        var turned = pts.Select(p => turn == 0 ? p : Turning.Turn(p, turn)).ToList();
        return (new Vec2(turned.Min(p => p.X), turned.Min(p => p.Y)), new Vec2(turned.Max(p => p.X), turned.Max(p => p.Y)));
    }

    /// <summary>Whether a mark's owner is a datum drawn by every view of its level or line: a grid's axis, a level, a view's marker, a callout.</summary>
    static bool Datum(IModelView m, string? owner)
    {
        if (owner == null) return false;
        var hash = owner.IndexOf('#');
        var e = m.Get(hash > 0 ? owner[..hash] : owner);
        return e != null && e.Class is Views.Class or Callouts.Class or IfcClass.Grid or IfcClass.BuildingStorey;
    }

    // ------------------------------------------------------------ clipping to a viewport's box

    internal static bool ClipSegment(ref Vec2 a, ref Vec2 b, double x0, double y0, double x1, double y1)
    {
        double t0 = 0, t1 = 1, dx = b.X - a.X, dy = b.Y - a.Y;
        foreach (var (p, q) in new[] { (-dx, a.X - x0), (dx, x1 - a.X), (-dy, a.Y - y0), (dy, y1 - a.Y) })
        {
            if (Math.Abs(p) < 1e-15) { if (q < 0) return false; continue; }
            var t = q / p;
            if (p < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
        }
        var a0 = a;
        a = new Vec2(a0.X + dx * t0, a0.Y + dy * t0);
        b = new Vec2(a0.X + dx * t1, a0.Y + dy * t1);
        return true;
    }

    internal static List<Vec2> ClipLoop(IReadOnlyList<Vec2> loop, double x0, double y0, double x1, double y1) => Polygon2.ClipBox(loop, x0, y0, x1, y1);

    /// <summary>
    /// A view's pen on paper, cut to a box as a viewport shows it (segments and fills clipped, texts kept when their point is
    /// inside, pictures clipped where printed); null when nothing of it is inside. A document's picture cropped to a boundary uses it too.
    /// </summary>
    /// <param name="turnDeg">The turn <paramref name="toPaper"/> gives the drawing (a turned plan, decision 526): its texts turn with it, kept readable (<see cref="Turning.Upright"/>).</param>
    /// <param name="unitsPerMm">Drawing units per paper mm (the view's scale / 1000), for a text turned over on its footprint.</param>
    public static Pen? ClipToBox(Pen pen, Func<Vec2, Vec2> toPaper, double x0, double y0, double x1, double y1, string? viewport = null, double turnDeg = 0, double unitsPerMm = 0)
    {
        var o = new Pen(pen.Layer, pen.Stroke, pen.Width, pen.Fill, pen.Dash) { Viewport = viewport, Source = pen.Source?.Map(toPaper) };
        foreach (var (a, b) in pen.Segments)
        {
            var (pa, pb) = (toPaper(a), toPaper(b));
            if (ClipSegment(ref pa, ref pb, x0, y0, x1, y1)) o.Segments.Add((pa, pb));
        }
        // The exact curves go along: DXF writes only the chords the box kept as them, a cut one's piece as a line.
        if (o.Segments.Count > 0) o.Curves.AddRange(pen.Curves.Select(c => c.Map(toPaper)));
        if (o.Segments.Count > 0) o.Paths.AddRange(pen.Paths.Select(x => x.Map(toPaper)).OfType<PenPath>());
        // Its hatches too: DXF writes one as a HATCH only when the box kept all its strokes or loops as they were.
        o.Hatches.AddRange(pen.Hatches.Select(x => x.Map(toPaper)).OfType<PenHatch>());
        o.Dimensions.AddRange(pen.Dimensions.Select(x => x.Map(toPaper)));
        foreach (var loop in pen.Loops)
            if (ClipLoop(loop.Select(toPaper).ToList(), x0, y0, x1, y1) is { Count: >= 3 } c) o.Loops.Add(c);
        foreach (var t0 in pen.Texts)
        {
            var t = Turning.Upright(t0, turnDeg, unitsPerMm);
            var at = toPaper(t.At);
            if (at.X >= x0 && at.X <= x1 && at.Y >= y0 && at.Y <= y1) o.Texts.Add(t with { At = at });
        }
        // A picture keeps its corners and is clipped to the box where it is printed.
        foreach (var img in pen.Images) o.Images.Add(img with { Corners = [.. img.Corners.Select(toPaper)] });
        if (o.Images.Count > 0) o.Clip = (x0, y0, x1, y1);
        return o.Segments.Count + o.Loops.Count + o.Texts.Count + o.Images.Count > 0 ? o : null;
    }

    // ------------------------------------------------------------ the sheet on paper

    /// <summary>An issue being made (docs/plan-cde.md): its revision, status, name and date, printed on the sheet's title block and revision table as issued.</summary>
    public sealed record Issuing(string Revision, string Status, string Name, string At);

    /// <summary>
    /// A sheet as paper pens: the views clipped to their boxes with their titles, the frame and the title block (its views placed here unless
    /// given); with <paramref name="issuing"/>, as that issue prints it (its revision and status in the title block, its row in the table);
    /// what is drawn on the sheet's paper over all of it (decision 620), unless <paramref name="annotations"/> is false (the paper's own screen, under them).
    /// </summary>
    /// <param name="colour">The print colours the page is made in, over the sheet's and its views' own (an export's choice,
    /// forum topic 611); null: as the sheet and each view on it say.</param>
    public static PaperPage Compose(IQueryContext q, Entity sheet, List<Placement>? placed = null, Issuing? issuing = null, bool annotations = true, PrintColour? colour = null)
    {
        var placements = placed ?? Place(q, sheet);
        var page = Drawn(q, sheet, placements, issuing, annotations);
        if (colour is { } all) return PrintColours.Apply(page, all, ImageOf(q));
        var own = ColourOf(q.Model, sheet);
        var views = new Dictionary<string, PrintColour>();
        foreach (var p in placements) if (p.Viewport.Colour is { } m) views.TryAdd(p.Viewport.Id, m);
        return PrintColours.Apply(page, pen => pen.Viewport is { } vp && views.TryGetValue(vp, out var m) ? m : own, ImageOf(q));
    }

    // ------------------------------------------------------------ print colours (forum topic 611)

    /// <summary>The attribute a sheet, a view placed on it and an export keep their print colours in (<see cref="PrintColours.Names"/>).</summary>
    public const string ColourKey = "colorMode";

    /// <summary>The project's attribute for the print colours of the sheets that choose none (decision 4362): a new sheet's too.</summary>
    public const string ProjectColourKey = "sheetColorMode";

    /// <summary>The project's print colours for its sheets (Colour when it sets none).</summary>
    public static PrintColour ProjectColourOf(IModelView m) => PrintColours.Parse(Spatial.Project(m)?.Str(ProjectColourKey)) ?? PrintColour.Colour;

    /// <summary>A sheet's print colours: its own, else the project's, else Colour.</summary>
    public static PrintColour ColourOf(IModelView m, Entity sheet) => PrintColours.Parse(sheet.Str(ColourKey)) ?? ProjectColourOf(m);

    /// <summary>A mode a command or an export gives: null when not given or "" (as the sheet says), else checked.</summary>
    public static PrintColour? ColourArg(JsonNode? n) =>
        n is null || (string?)n is "" or "sheet" ? null
        : PrintColours.Parse((string?)n) ?? throw new CommandException($"Print colours are one of {string.Join(", ", PrintColours.Names)}.");

    static PaperPage Drawn(IQueryContext q, Entity sheet, List<Placement> placements, Issuing? issuing, bool annotations)
    {
        // The built-in title block, the revision table and the views' titles in the Standard text style's font (forum topic 209:
        // a font chosen there for its letters printed the annotations in it, the title block still in Lapin Sans).
        var font = Standards.TextOf(DraftingResources.Book(q.Model), Standards.Standard).Font;
        if (issuing != null)
        {
            var sa = sheet.CloneAttrs();
            var tbIssued = (sa["titleBlock"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            tbIssued["revision"] = issuing.Revision;
            tbIssued["status"] = issuing.Status;
            // Its date, for a revision written from it ({revision.date:yyMMdd}); on this drawing only, never stored.
            tbIssued["revisionAt"] = issuing.At;
            sa["titleBlock"] = tbIssued;
            sheet = sheet.With(attrs: sa);
        }
        var (W, H) = PaperOf(sheet);
        var pens = new List<Pen>();
        foreach (var pl in placements)
        {
            // Cropped to a shape of its own (decision 1311): to its box, then to the polygon.
            var shape = pl.Shape;
            var pieces = shape != null ? ViewportShapes.ConvexPieces(shape) : null;
            foreach (var pen in pl.Drawing.Pens)
                if (ClipToBox(pen, pl.ToPaper, pl.X0, pl.Y0, pl.X1, pl.Y1, pl.Viewport.Id, pl.Turn * 180 / Math.PI, pl.Drawing.Scale / 1000) is { } o
                    && (shape == null ? o : ViewportShapes.Clip(o, shape, pieces!)) is { } kept) pens.Add(kept);
        }

        var frame = new Pen("FRAME", "#000000", FramePen, null, null);
        var rules = new Pen("TITLE", "#000000", RulePen, null, null);
        var text = new Pen("TEXT", "#000000", 0, null, null);
        void Rect(Pen p, double x0, double y0, double x1, double y1) =>
            p.Segments.AddRange([(new(x0, y0), new(x1, y0)), (new(x1, y0), new(x1, y1)), (new(x1, y1), new(x0, y1)), (new(x0, y1), new(x0, y0))]);
        // A title block of the user's (decision 340): its own frame and block; none, Lapin standard's as it always was.
        var template = TitleBlocks.TemplateOf(q.Model, sheet);
        if (template == null) Rect(frame, Margin, Margin, W - Margin, H - Margin);

        // View titles: the view's name over a rule, its scale beside, under the box's lower-left corner; the view's own pens, so they move with it.
        // Each viewport's title shown or hidden, moved and turned as it says (in-app report 244, decision 1571).
        foreach (var pl in placements.Where(p => !p.Content && p.Viewport.Title.Shown))
        {
            var tt = pl.Viewport.Title;
            var at = TitleAt(pl);
            // A symbol of the user's for the title (the view's own, else the project's): its insertion point at the box's lower-left corner.
            if (SymbolSlots.SymbolFor(q.Model, "viewTitle", pl.View) is { } titleSymbol)
            {
                var titled = pl;
                var own = SymbolSlots.SheetPens(q, titleSymbol, at, titled.View, SymbolSlots.MarkTokens(q.Model, pl.View, key => key switch
                {
                    "view.name" or "mark.name" => (true, titled.Boundary != null ? $"{titled.View.Name} · {titled.Boundary.Name}" : titled.View.Name),
                    "view.scale" or "mark.scale" => (true, Standards.ScaleText(DraftingResources.Book(q.Model), titled.Drawing.Scale)),
                    _ => (false, null),
                }));
                foreach (var p in own) p.Viewport = pl.Viewport.Id;
                ViewportTitle.TurnPens(own, at, tt.Angle);
                pens.AddRange(own);
                continue;
            }
            var y = at.Y + 7;
            var x0 = at.X;
            var title = new Pen("TEXT", "#000000", 0, null, null) { Viewport = pl.Viewport.Id };
            var rule = new Pen("TITLE", "#000000", RulePen, null, null) { Viewport = pl.Viewport.Id };
            var name = pl.Boundary != null ? $"{pl.View.Name} · {pl.Boundary.Name}" : pl.View.Name;
            title.Texts.Add(new PenText(new Vec2(x0, y), name, 3.5, Anchor: "start", Font: font, Bold: true));
            var nameWidth = TextMeasure.Width(name, 3.5, font, bold: true);
            rule.Segments.Add((new(x0, y + 1.5), new(x0 + Math.Max(nameWidth, 30) + 4, y + 1.5)));
            title.Texts.Add(new PenText(new Vec2(x0 + nameWidth + 4, y), Standards.ScaleText(DraftingResources.Book(q.Model), pl.Drawing.Scale), 2.5, Anchor: "start", Font: font));
            ViewportTitle.TurnPens([rule, title], at, tt.Angle);
            pens.AddRange([rule, title]);
        }

        // The sheet's own symbols (a north arrow, a stamp, a key): over the views, under the title block.
        pens.AddRange(Symbols.SheetPens(q, sheet, placements));

        if (template != null)
        {
            TitleBlocks.Draw(q, sheet, template, TitleBlocks.Layout((W, H), template), placements, issuing, pens);
            if (annotations) pens.AddRange(PaperViews.PrintPens(q, sheet, placements));
            return new PaperPage(W, H, pens, sheet.Name, DraftingResources.Book(q.Model).LineCap);
        }
        // The title block: project; sheet with its revision and status; then number, scale, date, drawn by and checked by.
        var (bw, bh) = TitleBlock;
        double bx0 = W - Margin - bw, by0 = H - Margin - bh, bx1 = W - Margin, by1 = H - Margin;
        Rect(frame, bx0, by0, bx1, by1);
        rules.Segments.Add((new(bx0, by0 + 20), new(bx1, by0 + 20)));
        rules.Segments.Add((new(bx0, by0 + 35), new(bx1, by0 + 35)));
        const int cellCount = 5;
        for (var i = 1; i < cellCount; i++) rules.Segments.Add((new(bx0 + i * bw / cellCount, by0 + 35), new(bx0 + i * bw / cellCount, by1)));
        var tb = sheet.Attrs["titleBlock"] as JsonObject;
        string Field(string k, string fallback = "") => (string?)tb?[k] is { Length: > 0 } v ? v : fallback;
        var projectName = Field("project", ProjectName(q));
        // A value shrunk to its cell (3 mm in, 1.5 mm from its right) when it would run over it (decision 3450, forum topic 499);
        // one that fits draws as it always did.
        double Fit(string s, double h, bool bold, double width) => TextMeasure.Width(s, h, font, bold: bold) is var w && w > width ? h * width / w : h;
        text.Texts.Add(new PenText(new Vec2(bx0 + 3, by0 + 4.5), "PROJECT", 1.8, Anchor: "start", Font: font));
        text.Texts.Add(new PenText(new Vec2(bx0 + 3, by0 + 15), projectName, Fit(projectName, 5, true, bw - 4.5), Anchor: "start", Font: font, Bold: true));
        text.Texts.Add(new PenText(new Vec2(bx0 + 3, by0 + 24.5), "SHEET", 1.8, Anchor: "start", Font: font));
        text.Texts.Add(new PenText(new Vec2(bx0 + 3, by0 + 32), sheet.Name, Fit(sheet.Name, 4, true, bw - 54 - 4.5), Anchor: "start", Font: font, Bold: true));
        // The revision and the status (ISO 19650: P01…, S2…) at the right of the sheet's row, as the last issue set them.
        double rx = bx0 + bw - 54, sx = bx0 + bw - 27;
        rules.Segments.Add((new(rx, by0 + 20), new(rx, by0 + 35)));
        rules.Segments.Add((new(sx, by0 + 20), new(sx, by0 + 35)));
        text.Texts.Add(new PenText(new Vec2(rx + 3, by0 + 24.5), "REV", 1.8, Anchor: "start", Font: font));
        var revision = TitleBlocks.CurrentRevision(q.Model, sheet) ?? "—";
        var status = Field("status", "—");
        text.Texts.Add(new PenText(new Vec2(rx + 3, by0 + 32), revision, Fit(revision, 4, true, 27 - 4.5), Anchor: "start", Font: font, Bold: true));
        text.Texts.Add(new PenText(new Vec2(sx + 3, by0 + 24.5), "STATUS", 1.8, Anchor: "start", Font: font));
        text.Texts.Add(new PenText(new Vec2(sx + 3, by0 + 32), status, Fit(status, 4, true, 27 - 4.5), Anchor: "start", Font: font, Bold: true));
        var scales = placements.Where(p => !p.Content).Select(p => p.Drawing.Scale).Distinct().OrderBy(x => x).Select(s => Standards.ScaleText(DraftingResources.Book(q.Model), s)).ToList();
        var cells = new[]
        {
            ("NUMBER", sheet.Str("number") ?? ""),
            ("SCALE", scales.Count == 0 ? "—" : string.Join(", ", scales)),
            ("DATE", Field("date", DrawingDates.Format(DraftingResources.Book(q.Model), DateTime.Now))),
            // Who drew and checked it: the sheet's own, else the project's information (Manage → Project information…).
            ("DRAWN BY", Field("drawnBy", Documents.ProjectInfo.Get(q.Model, "author") ?? "")),
            ("CHECKED BY", Field("checkedBy", Documents.ProjectInfo.Get(q.Model, "checkedBy") ?? "")),
        };
        for (var i = 0; i < cellCount; i++)
        {
            var x = bx0 + i * bw / cellCount + 3;
            text.Texts.Add(new PenText(new Vec2(x, by0 + 39.5), cells[i].Item1, 1.8, Anchor: "start", Font: font));
            text.Texts.Add(new PenText(new Vec2(x, by0 + 46.5), cells[i].Item2, Fit(cells[i].Item2, i == 0 ? 4 : 3, i == 0, bw / cellCount - 4.5), Anchor: "start", Font: font, Bold: i == 0));
        }
        RevisionTable(RevisionRows(q.Model, sheet, issuing), frame, rules, text, bx0, by0, bw, font);
        pens.AddRange([frame, rules, text]);
        // What is drawn on the sheet itself (decision 620): over everything, as on the screen; none on a sheet from before.
        if (annotations) pens.AddRange(PaperViews.PrintPens(q, sheet, placements));
        return new PaperPage(W, H, pens, sheet.Name, DraftingResources.Book(q.Model).LineCap);
    }

    /// <summary>The issues a sheet went out in, oldest first, with the one being made: revision, date (the project's format, DrawingDates), status, the issue's name.</summary>
    public static List<(string Revision, string Date, string Status, string Name)> RevisionRows(IModelView m, Entity sheet, Issuing? issuing)
    {
        var issues = Cde.CdeIssues.OfSheet(m, sheet.Id).Select(i => (i.Revision, i.At, i.Status, i.Name)).ToList();
        if (issuing != null) issues.Add((issuing.Revision, issuing.At, issuing.Status, issuing.Name));
        return [.. issues.Select(it =>
        {
            var dated = DateTime.TryParse(it.At, CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal, out var d);
            // A revision written from its date (forum topic 662: {revision.date:yyMMdd}): from this issue's.
            var revision = dated ? TitleBlocks.RevisionText(m, it.Revision, DateOnly.FromDateTime(d)) : it.Revision;
            return (revision, dated ? DrawingDates.Format(DraftingResources.Book(m), d) : it.At, it.Status, it.Name);
        })];
    }

    /// <summary>
    /// The sheet's revision table (ISO 19650: the issues the sheet went out
    /// in), over the title block, newest last: revision, date, status, the
    /// issue's name. Nothing when the sheet was never issued.
    /// </summary>
    internal static void RevisionTable(IReadOnlyList<(string Revision, string Date, string Status, string Name)> issues, Pen frame, Pen rules, Pen text, double bx0, double by0, double bw, string font = "sans")
    {
        if (issues.Count == 0) return;
        const double row = 5;
        var top = by0 - (issues.Count + 1) * row;
        frame.Segments.AddRange([(new(bx0, top), new(bx0 + bw, top)), (new(bx0, top), new(bx0, by0)), (new(bx0 + bw, top), new(bx0 + bw, by0))]);
        double[] cols = [bx0 + 3, bx0 + 18, bx0 + 42, bx0 + 60];
        void Row(double y, string rev, string date, string status, string name, bool head)
        {
            text.Texts.Add(new PenText(new Vec2(cols[0], y), rev, head ? 1.8 : 2.5, Anchor: "start", Font: font, Bold: !head));
            text.Texts.Add(new PenText(new Vec2(cols[1], y), date, head ? 1.8 : 2.5, Anchor: "start", Font: font));
            text.Texts.Add(new PenText(new Vec2(cols[2], y), status, head ? 1.8 : 2.5, Anchor: "start", Font: font));
            text.Texts.Add(new PenText(new Vec2(cols[3], y), name, head ? 1.8 : 2.5, Anchor: "start", Font: font));
        }
        Row(top + row - 1.3, "REV", "DATE", "STATUS", "DESCRIPTION", true);
        rules.Segments.Add((new(bx0, top + row), new(bx0 + bw, top + row)));
        for (var i = 0; i < issues.Count; i++)
        {
            var it = issues[i];
            Row(top + (i + 2) * row - 1.3, it.Revision, it.Date, it.Status, it.Name, false);
        }
    }

    /// <summary>What a placed view breaks on the paper: "outside" (past the frame), "titleBlock" (over it); empty when it sits well (a little slack).</summary>
    public static List<string> Problems(Entity sheet, Placement p) => Problems(TitleBlocks.Layout(PaperOf(sheet), null), p);

    /// <summary>As <see cref="Problems(Entity, Placement)"/> with the sheet's own title block's frame and box (decision 340).</summary>
    public static List<string> Problems(IModelView m, Entity sheet, Placement p) => Problems(TitleBlocks.Layout(m, sheet), p);

    static List<string> Problems(TitleBlocks.SheetLayout l, Placement p)
    {
        var (fx0, fy0, fx1, fy1) = l.Frame;
        var (bx0, by0, bx1, by1) = l.Block;
        var o = new List<string>();
        if (p.X0 < fx0 - 0.5 || p.Y0 < fy0 - 0.5 || p.X1 > fx1 + 0.5 || p.Y1 > fy1 + 0.5) o.Add("outside");
        // A blank sheet's block has no area (decision 993): nothing to sit over.
        // A block over the whole frame is the sheet's border (forum topic 582: an A3 block on an A3 sheet): views go inside it.
        if (!l.Border && bx1 > bx0 && by1 > by0 && p.X1 > bx0 + 0.5 && p.X0 < bx1 - 0.5 && p.Y1 > by0 + 0.5 && p.Y0 < by1 - 0.5) o.Add("titleBlock");
        return o;
    }

    /// <summary>
    /// The project's name as a title block shows it when its project field is left empty: the IfcProject's name when the user gave one,
    /// else the project file's name ("House" for House.lapin), what the interface calls the project; "Project" before either exists.
    /// </summary>
    public static string ProjectName(IQueryContext q)
    {
        var own = Spatial.Project(q.Model)?.Name;
        if (own is { Length: > 0 } && own.Trim() != "Project") return own.Trim();
        return q.Title is { Length: > 0 } title ? title : own is { Length: > 0 } ? own : "Project";
    }

    /// <summary>
    /// A hash of what the sheet's views draw on the paper (their pens as
    /// placed, with their titles): the same while the drawing is the same,
    /// whatever the date or the title block say. An issue keeps it, so a later
    /// check tells a sheet changed since it went out (docs/plan-cde.md). What is
    /// drawn on the sheet's paper and its own symbols count too (audit §16
    /// leftovers), by what they are (their attributes, a symbol's definition
    /// with it), not by their live texts, so a date filled in changes nothing;
    /// a sheet with none hashes as it always did.
    /// </summary>
    public static string DrawingHash(IQueryContext q, Entity sheet)
    {
        var sb = new System.Text.StringBuilder();
        // What is drawn, not how it prints: a sheet set to print grey is not changed since its issue (decision 4366).
        foreach (var pen in Compose(q, sheet, colour: PrintColour.Colour).Pens.Where(p => p.Viewport != null)) sb.Append(pen.ToJson().ToJsonString()).Append('\n');
        foreach (var e in PaperViews.Owned(q.Model, sheet.Id).OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            sb.Append("paper ").Append(e.Class).Append(' ').Append(e.PredefinedType).Append(' ').Append(e.Id).Append(' ').Append(e.Attrs.ToJsonString()).Append('\n');
            if (e.PredefinedType == Symbols.Predefined && q.Model.Get(e.Str("symbolId") ?? "") is { } def) sb.Append("symbol ").Append(def.Attrs.ToJsonString()).Append('\n');
        }
        return Cde.CdeTransmittal.Sha256(sb.ToString());
    }

    /// <summary>Where a viewport's title is inserted on the paper: under its box's lower-left corner, moved by its own offset.</summary>
    public static Vec2 TitleAt(Placement pl) => new(pl.X0 + pl.Viewport.Title.Dx, pl.Y1 + pl.Viewport.Title.Dy);

    internal static JsonObject PageJson(IModelView m, PaperPage page, Entity sheet, List<Placement> placements)
    {
        var (W, H) = (page.W, page.H);
        var l = TitleBlocks.Layout(m, sheet);
        return new JsonObject
        {
            ["w"] = W, ["h"] = H,
            ["frame"] = new JsonArray(l.Frame.X0, l.Frame.Y0, l.Frame.X1, l.Frame.Y1),
            ["titleBlock"] = new JsonArray(l.Block.X0, l.Block.Y0, l.Block.X1, l.Block.Y1),
            ["titleBlockId"] = TitleBlocks.AssignedId(m, sheet), ["titleBlockName"] = TitleBlocks.NameOf(m, TitleBlocks.AssignedId(m, sheet)),
            ["pens"] = new JsonArray(page.Pens.Select(p => (JsonNode)p.ToJson()).ToArray()),
            ["viewports"] = new JsonArray(placements.Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.Viewport.Id, ["viewId"] = p.Viewport.ViewId, ["x0"] = p.X0, ["y0"] = p.Y0, ["x1"] = p.X1, ["y1"] = p.Y1, ["scale"] = p.Drawing.Scale,
                ["content"] = p.Content, ["page"] = p.Viewport.Page, ["pages"] = p.Pages, ["width"] = p.Viewport.Width,
                ["pinned"] = p.Viewport.Pinned, ["boundary"] = p.Boundary?.Id, ["boundaryName"] = p.Boundary?.Name, ["name"] = p.View.Name,
                ["cx"] = p.Middle.X, ["cy"] = p.Middle.Y,
                // Its title (decision 1571): where it is inserted, its turn, whether it is shown, so the interface puts its grips there.
                ["title"] = p.Content ? null : new JsonObject
                {
                    ["x"] = Math.Round(TitleAt(p).X, 4), ["y"] = Math.Round(TitleAt(p).Y, 4), ["angle"] = p.Viewport.Title.Angle,
                    ["shown"] = p.Viewport.Title.Shown, ["moved"] = p.Viewport.Title != ViewportTitle.Default,
                },
                ["shape"] = p.Shape is { } sh ? new JsonArray([.. sh.Select(q => (JsonNode)new JsonArray(Math.Round(q.X, 4), Math.Round(q.Y, 4)))]) : null,
                ["warnings"] = new JsonArray(Problems(m, sheet, p).Select(w => (JsonNode)w).ToArray()),
                // Its own print colours (forum topic 611); null: the sheet's.
                [ColourKey] = p.Viewport.Colour is { } vc ? PrintColours.NameOf(vc) : null,
            }).ToArray()),
        };
    }

    /// <param name="colour">The print colours over every sheet's own (forum topic 611); null: as each sheet says.</param>
    public static byte[] Pdf(IQueryContext q, IEnumerable<Entity> sheets, Issuing? issuing = null, PrintColour? colour = null) =>
        PdfWriter.Write(sheets.Select(s => Compose(q, s, null, issuing, colour: colour)).ToList(), ImageOf(q), svg: SvgOf(q));

    /// <summary>A picture's file by its id, as the PDF writer asks for it (the project's images).</summary>
    public static Func<string, byte[]?> ImageOf(IQueryContext q) => id => q.Model.Get(id) is { Class: Images.Class } image ? Images.Bytes(image) : null;

    /// <summary>A picture's SVG by its image id, for the PDF and the DXF to draw as vectors (decision 3875); null for a raster.</summary>
    public static Func<string, string?> SvgOf(IQueryContext q) => id => q.Model.Get(id) is { Class: Images.Class } image ? Images.SvgOf(image) : null;

    /// <param name="profile">A DXF export profile's id (forum topic 361, decision 1512); null: the classic DXF.</param>
    /// <param name="colour">The print colours over the sheet's own (forum topic 611, decision 4365): its lines' and fills' colours
    /// (ACI and true colour) written converted; null: as the sheet says, so a sheet in colour writes its colours as always.</param>
    public static byte[] Dxf(IQueryContext q, Entity sheet, Issuing? issuing = null, string? profile = null, PrintColour? colour = null)
    {
        var chosen = DxfExports.Find(q.Model, profile);
        PaperPage page;
        using (DxfExports.Scope(chosen?.Profile)) page = Compose(q, sheet, null, issuing, colour: colour);
        // A vector logo (decision 3875) as polylines and solid hatches: DXF holds no pictures.
        page = Lapin.Drawing.Svg.SvgPens.Expand(page, SvgOf(q)).Page;
        var comment = $"Lapin · {sheet.Str("number")} {sheet.Name}" + (chosen is { } c ? DxfExports.Comment(c.Profile, c.Map) : "");
        return DxfWriter.Page(page, comment, options: chosen is { } o ? DxfExports.Options(q.Model, o.Profile, o.Map, q.Services) : null);
    }

    // ------------------------------------------------------------ commands

    static Entity Require(IModelView m, string? id) => m.Get(id ?? "") is { Class: Class } s ? s : throw new CommandException("There is no such sheet.");

    /// <summary>A sheet's viewport as placed now (refused when pinned or a schedule).</summary>
    static (List<SheetViewport> Vps, int I, Placement Pl) Placed(ICommandContext ctx, Entity sheet, string? viewportId)
    {
        var vps = Viewports(sheet);
        var i = vps.FindIndex(v => v.Id == viewportId);
        if (i < 0) throw new CommandException("The sheet has no such view.");
        if (vps[i].Pinned) throw new CommandException("The view is pinned to the sheet: unpin it first.");
        var pl = Place(ctx.Query, sheet).FirstOrDefault(p => p.Viewport.Id == viewportId) ?? throw new CommandException("The view does not draw.");
        if (pl.Content) throw new CommandException("A schedule is set by its width.");
        return (vps, i, pl);
    }

    /// <summary>
    /// A view placed again at another scale (the forum's topic #31, decision 547), as a detail of it is drawn beside it: the
    /// view duplicated with its annotations, at the scale asked, showing the part of the viewport given (a rectangle on the
    /// paper, kept inside its box; none: the box as it is), on the same sheet beside it (to its right, else its left, below,
    /// above, as the frame has room), all in one undo step. The original stays as it is, a pinned one too.
    /// </summary>
    public static JsonObject PlaceAtScale(ICommandContext ctx, JsonObject a)
    {
        var scale = Json.Number(a["scale"]) ?? throw new CommandException("Give the scale.");
        if (!(scale >= 1 && scale <= 10000)) throw new CommandException("A scale is 1:1 to 1:10000.");
        Entity sheet;
        string vpId;
        if ((string?)a["viewportId"] is { } given) (sheet, vpId) = (Require(ctx.Model, (string?)a["id"]), given);
        else
        {
            var viewId = (string?)a["viewId"] ?? throw new CommandException("Which view?");
            var on = ctx.Model.OfClass(Class).SelectMany(s => Viewports(s).Where(v => v.ViewId == viewId).Select(v => (Sheet: s, Vp: v))).FirstOrDefault();
            if (on.Sheet == null) throw new CommandException("The view is on no sheet: place it on one first.");
            (sheet, vpId) = (on.Sheet, on.Vp.Id);
        }
        var pl = Place(ctx.Query, sheet).FirstOrDefault(p => p.Viewport.Id == vpId) ?? throw new CommandException("The sheet has no such view.");
        if (pl.Content) throw new CommandException("A schedule has no scale.");
        var (x0, y0, x1, y1) = (Json.Number(a["x0"]) ?? pl.X0, Json.Number(a["y0"]) ?? pl.Y0, Json.Number(a["x1"]) ?? pl.X1, Json.Number(a["y1"]) ?? pl.Y1);
        if (x1 < x0) (x0, x1) = (x1, x0);
        if (y1 < y0) (y0, y1) = (y1, y0);
        (x0, y0, x1, y1) = (Math.Max(x0, pl.X0), Math.Max(y0, pl.Y0), Math.Min(x1, pl.X1), Math.Min(y1, pl.Y1));
        if (x1 - x0 < 1 || y1 - y0 < 1) throw new CommandException("Draw the part to show on the view.");
        // The part's middle in the view's drawing, and its box at the new scale (paper mm grow as the scale's number falls).
        var middle = pl.Middle + pl.FromPaper((x0 + x1) / 2 - pl.Viewport.X, (y0 + y1) / 2 - pl.Viewport.Y);
        var f = pl.Drawing.Scale / scale;
        var (w, h) = ((x1 - x0) * f, (y1 - y0) * f);
        if (w < 10 || h < 10) throw new CommandException(FormattableString.Invariant($"At 1:{scale:0.##} the part would be under 10 mm across on the paper: draw a larger part, or a larger scale."));
        var src = Views.Find(ctx.Model, pl.Viewport.ViewId)!;
        // Named after it and its scale ("Ground floor 1:25"), a copy's name when that is taken.
        var stem = FormattableString.Invariant($"{src.Name} 1:{scale:0.##}");
        var name = (string?)a["name"] is { Length: > 0 } nm ? nm
            : ctx.Model.OfClass(Views.Class).Any(v => v.Name == stem) ? Views.CopyName(ctx.Model, stem, Views.Class) : stem;
        var (copy, _) = Views.Duplicate(ctx, pl.Viewport.ViewId, name, null, withDetailing: true);
        var attrs = copy.CloneAttrs();
        attrs["scale"] = scale;
        ctx.Replace(copy.With(attrs: attrs));
        var (x, y) = (Json.Number(a["x"]), Json.Number(a["y"]));
        if (x == null || y == null)
        {
            var layout = TitleBlocks.Layout(ctx.Model, sheet);
            var frame = layout.Frame;
            const double gap = 10;
            // Inside the frame, off the title block and the views already there.
            var taken = Place(ctx.Query, sheet).Select(p => (p.X0, p.Y0, p.X1, p.Y1)).Append(layout.Taken).ToList();
            bool Fits(double cx, double cy) => cx - w / 2 >= frame.X0 && cx + w / 2 <= frame.X1 && cy - h / 2 >= frame.Y0 && cy + h / 2 <= frame.Y1
                && !taken.Any(t => cx - w / 2 < t.X1 && cx + w / 2 > t.X0 && cy - h / 2 < t.Y1 && cy + h / 2 > t.Y0);
            double Along(double c, double half, double lo, double hi) => Math.Clamp(c, lo + half, Math.Max(lo + half, hi - half));
            var cy = Along(pl.Viewport.Y, h / 2, frame.Y0, frame.Y1);
            var cx = Along(pl.Viewport.X, w / 2, frame.X0, frame.X1);
            var spots = new (double X, double Y)[]
            {
                (pl.X1 + gap + w / 2, cy), (pl.X0 - gap - w / 2, cy), (cx, pl.Y1 + gap + h / 2), (cx, pl.Y0 - gap - h / 2),
            };
            var spot = spots.FirstOrDefault(s => Fits(s.X, s.Y), spots[0]);
            (x, y) = (x ?? spot.X, y ?? spot.Y);
        }
        var vps = Viewports(sheet);
        var vp = new SheetViewport(ctx.NewId(), copy.Id, x.Value, y.Value, w, h, middle);
        vps.Add(vp);
        Write(ctx, sheet, vps);
        return new JsonObject { ["viewId"] = copy.Id, ["viewportId"] = vp.Id, ["sheetId"] = sheet.Id };
    }

    static void SetBoundary(ICommandContext ctx, Entity b, Vec2 min, Vec2 max)
    {
        var attrs = b.CloneAttrs();
        attrs["min"] = new JsonArray(Math.Round(min.X, 6), Math.Round(min.Y, 6));
        attrs["max"] = new JsonArray(Math.Round(max.X, 6), Math.Round(max.Y, 6));
        ctx.Replace(b.With(attrs: attrs));
    }

    static void Write(ICommandContext ctx, Entity sheet, List<SheetViewport> vps)
    {
        var attrs = sheet.CloneAttrs();
        attrs["viewports"] = new JsonArray(vps.Select(v => (JsonNode)v.ToJson()).ToArray());
        ctx.Replace(sheet.With(attrs: attrs));
    }

    /// <summary>
    /// A new sheet (the next number) with the views or contents given, each by its id, centre (paper mm) and page: what a
    /// module's command lays out in one step (the Gantt on a sheet, a stages sheet).
    /// </summary>
    public static Entity AddSheet(ICommandContext ctx, string name, string paper, bool portrait, IEnumerable<(string ViewId, double X, double Y, int Page)> views, string? discipline = null)
    {
        CheckPaper(paper);
        var id = ctx.NewId();
        var placed = views.ToList();
        var vps = placed.Select(v => (JsonNode)new SheetViewport(ctx.NewId(), v.ViewId, v.X, v.Y, Page: v.Page).ToJson()).ToArray();
        var sheet = new Entity(id, Class, name, new JsonObject
        {
            ["paper"] = paper, ["orientation"] = portrait ? "portrait" : "landscape",
            ["titleBlock"] = new JsonObject(), ["viewports"] = new JsonArray(vps),
        });
        SheetNumbering.Number(ctx.Model, sheet.Attrs, null, discipline, null, placed.Count > 0 ? placed[0].ViewId : null);
        if (discipline != null) sheet.Attrs["discipline"] = discipline;
        ctx.Add(sheet);
        return sheet;
    }

    /// <summary>
    /// A view (or a sheet content: a schedule) placed on a sheet: <c>{viewId, page?, boundaryId?, region?, x?, y?}</c> (no point: the middle
    /// of the paper left of the title block, a schedule's top-left in the frame's). A view goes on one sheet, once per page and
    /// named boundary (decision 236); one on a sheet already is refused, naming the sheet, unless <c>copy</c> asks for a copy of it.
    /// </summary>
    public static SheetViewport AddViewport(ICommandContext ctx, JsonObject a, Entity sheet)
    {
        var viewId = (string?)a["viewId"] ?? throw new CommandException("Which view?");
        var page = (int)(Json.Number(a["page"]) ?? 1);
        var isContent = ctx.Model.Get(viewId) is { } ent && ctx.Services.All<ISheetContent>().Any(c => c.Handles(ent));
        if (Views.Find(ctx.Model, viewId) == null && !isContent) throw new CommandException("There is no such view.");
        if (PaperViews.SheetIdOf(viewId) != null) throw new CommandException("A sheet's paper is not a view to place.");
        // The part of the view shown on the screen (forum chat, Akani 06.12.2026; decision 1305): {region: {a, b}}, two corners in the
        // view's coordinates, made a named boundary of the view and placed as it, in the same step; the view itself may be on a sheet already.
        if (a["region"] is JsonObject region && !isContent && a["boundaryId"] is null)
        {
            var b = ViewBoundaries.Add(ctx, viewId, Args.Point(region["a"], "a corner"), Args.Point(region["b"], "the opposite corner"), (string?)region["name"]);
            var o = (JsonObject)a.DeepClone();
            o.Remove("region");
            o["boundaryId"] = b.Id;
            return AddViewport(ctx, o, sheet);
        }
        // A named boundary of the view (decision 236): the view may go on as many sheets as it has boundaries, once each.
        var boundary = (string?)a["boundaryId"] is { Length: > 0 } bid
            ? ctx.Model.Get(bid) is { Class: ViewBoundaries.Class } be && be.Str("viewId") == viewId ? bid : throw new CommandException("The view has no such boundary.")
            : null;
        if (ctx.Model.OfClass(Class).FirstOrDefault(s => Viewports(s).Any(v => v.ViewId == viewId && v.Page == page && v.Boundary == boundary)) is { } on)
        {
            var name = Views.Find(ctx.Model, viewId)?.Name ?? ctx.Model.Get(viewId)?.Name ?? viewId;
            // A copy asked for (forum chat, Akani 06.12.2026; decision 1231): the view duplicated with its annotations, the copy placed, one step.
            if (a["copy"] is JsonValue cv && cv.TryGetValue<bool>(out var copy) && copy && boundary == null && !isContent)
            {
                var o = (JsonObject)a.DeepClone();
                o["viewId"] = Views.Duplicate(ctx, viewId, null, null, withDetailing: true).Copy.Id;
                o.Remove("copy");
                return AddViewport(ctx, o, sheet);
            }
            throw new CommandException(boundary != null ? $"That boundary of „{name}” is on sheet {Label(on)} already."
                : isContent ? $"„{name}” is on sheet {Label(on)} already."
                : $"„{name}” is on sheet {Label(on)} already: a view goes on one sheet. To have it twice, place a copy of it (drop it on the sheet: Place a copy here), "
                  + "place it again at another scale (right-click it: Place again at…), or draw a View boundary round each part to place.");
        }
        var (W, H) = PaperOf(sheet);
        var vps = Viewports(sheet);
        var block = TitleBlocks.Layout(ctx.Model, sheet).Taken;
        var (x, y) = (Json.Number(a["x"]) ?? (W - (block.X1 - block.X0)) / 2, Json.Number(a["y"]) ?? H / 2);
        // A schedule placed with no point (decision 287): its top-left corner in the frame's, where a table is read from, not
        // its middle in the paper's (a wide table ran past the frame on the left).
        if (isContent && a["x"] is null && a["y"] is null && ctx.Services.All<ISheetContent>().First(c => c.Handles(ctx.Model.Get(viewId)!)) is var content
            && content.Pages(ctx.Query, ctx.Model.Get(viewId)!, FrameSize(ctx.Model, sheet).W, FrameSize(ctx.Model, sheet).H) is { } pages && page - 1 < pages.Count)
            (x, y) = (TitleBlocks.Layout(ctx.Model, sheet).Frame.X0 + 4 + pages[page - 1].W / 2, TitleBlocks.Layout(ctx.Model, sheet).Frame.Y0 + 4 + pages[page - 1].H / 2);
        var vp = new SheetViewport(ctx.NewId(), viewId, x, y, Page: page, Boundary: boundary);
        vps.Add(vp);
        Write(ctx, sheet, vps);
        return vp;
    }

    /// <summary>A sheet as a message names it: its number and name (A-101 · Plans).</summary>
    public static string Label(Entity sheet) => sheet.Str("number") is { Length: > 0 } n ? $"{n} · {sheet.Name}" : sheet.Name;

    /// <summary>
    /// The sheets each view or schedule is placed on (its id, or a level's default plan's <c>plan:&lt;storey&gt;</c>), in the
    /// sheets' order; <paramref name="except"/>: sheets left out (those going in the same deletion).
    /// </summary>
    public static Dictionary<string, List<Entity>> PlacedOn(IModelView m, IReadOnlySet<string>? except = null)
    {
        var on = new Dictionary<string, List<Entity>>();
        foreach (var s in m.OfClass(Class))
        {
            if (except?.Contains(s.Id) == true) continue;
            foreach (var v in Viewports(s).Select(v => v.ViewId).Distinct())
                (on.TryGetValue(v, out var l) ? l : on[v] = []).Add(s);
        }
        return on;
    }

    /// <summary>
    /// A view placed on a sheet is not deleted (forum topic 207, as Revit): it comes off the sheet first, so no sheet is left with
    /// a hole where a drawing was. The whole deletion is refused, naming the views and their sheets, when any of
    /// <paramref name="deleting"/> is one (a level whose default plan is on a sheet too); a sheet deleted with its views takes them
    /// along. Deleting the sheet, or removing the view from it (sheet.removeViewport), stays allowed.
    /// </summary>
    public static void RefuseDeletingPlaced(IModelView m, IReadOnlySet<string> deleting)
    {
        var on = PlacedOn(m, deleting);
        if (on.Count == 0) return;
        var hit = new List<(string Name, List<Entity> Sheets)>();
        foreach (var id in deleting)
        {
            if (m.Get(id) is not { } e) continue;
            if (on.TryGetValue(id, out var sheets) || (e.Class == IfcClass.BuildingStorey && on.TryGetValue("plan:" + id, out sheets)))
                hit.Add((e.Name, sheets));
        }
        if (hit.Count == 0) return;
        if (hit.Count == 1)
        {
            var (name, sheets) = hit[0];
            throw new CommandException(sheets.Count == 1
                ? $"„{name}” is on sheet {Label(sheets[0])}: remove it from the sheet first, then delete it."
                : $"„{name}” is on sheets {string.Join(", ", sheets.Select(Label))}: remove it from the sheets first, then delete it.");
        }
        var numbers = hit.SelectMany(h => h.Sheets).DistinctBy(s => s.Id).Select(s => s.Str("number") is { Length: > 0 } n ? n : s.Name);
        throw new CommandException($"{hit.Count} views are on sheets ({string.Join(", ", numbers)}): remove them from the sheets first, then delete them. Nothing was deleted.");
    }

    /// <summary>
    /// The number a new sheet takes: in the series of the sheet made last (its prefix, „A-” of „A-102”), one past the highest number
    /// any sheet of that series has, never one already taken; „A-101” for the first sheet.
    /// </summary>
    public static string NextNumber(IModelView m)
    {
        var numbers = m.OfClass(Class).Select(s => s.Str("number")).OfType<string>().ToList();
        if (numbers.Count == 0) return "A-101";
        var taken = numbers.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var last = numbers[^1];
        static (string Prefix, string Digits)? Split(string n) =>
            System.Text.RegularExpressions.Regex.Match(n, @"^(.*?)(\d+)$") is { Success: true } x ? (x.Groups[1].Value, x.Groups[2].Value) : null;
        if (Split(last) is var (prefix, digits))
        {
            long? high = null;
            foreach (var n in numbers)
                if (Split(n) is var (p, d) && p == prefix && long.TryParse(d, out var k) && (high == null || k > high)) high = k;
            if (high is { } h && h < long.MaxValue)
                for (var k = h + 1; k < long.MaxValue; k++)
                    if (prefix + k.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(digits.Length, '0') is var next && !taken.Contains(next)) return next;
        }
        for (var k = 2; ; k++)
            if (!taken.Contains($"{last}-{k}")) return $"{last}-{k}";
    }

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Sheet",
        [
            new("number", "Number", "text"),
            new("paper", "Paper", "choice", Choices: PaperChoices),
            new("paperWidth", "Paper width (mm)", "number", Min: MinPaper, Max: MaxPaper, ShowIf: FieldDescriptor.When("paper", Custom)),
            new("paperHeight", "Paper height (mm)", "number", Min: MinPaper, Max: MaxPaper, ShowIf: FieldDescriptor.When("paper", Custom)),
            new("orientation", "Orientation", "choice", Choices: ["landscape", "portrait"], ShowIf: FieldDescriptor.When("paper", "!" + Custom)),
            new("discipline", "Discipline", "text"),
        ], "#555555", Kind: "view"));

        r.Command("sheet.create", "New sheet", (ctx, a) =>
        {
            // No paper said: the project's for new sheets ("★ Use for new", audit P13), else A1 as before; its orientation the same way.
            var paper = CheckPaper((string?)a["paper"] ?? ToolDefaults.Get(ctx.Model, "sheetPaper") ?? "A1");
            var orientation = (string?)a["orientation"] ?? (a["paper"] is null ? ToolDefaults.Get(ctx.Model, "sheetOrientation") : null);
            var sheet = new Entity(ctx.NewId(), Class, (string?)a["name"] ?? "Sheet", new JsonObject
            {
                ["paper"] = paper, ["orientation"] = orientation == "portrait" ? "portrait" : "landscape",
                ["titleBlock"] = new JsonObject(), ["viewports"] = new JsonArray(),
            });
            if ((string?)a["discipline"] is { Length: > 0 } discipline) sheet.Attrs["discipline"] = discipline;
            // The number typed, else the next of the sheet's series when the project numbers by discipline and kind (in-app report
            // #289: {drawingType}, or the kind of the view it is made with), else the next after the last sheet's, as before.
            SheetNumbering.Number(ctx.Model, sheet.Attrs, ((string?)a["number"])?.Trim(), (string?)a["discipline"], (string?)a["drawingType"], (string?)a["viewId"]);
            if (paper == Custom) CustomSize(sheet.Attrs, a);
            // With {titleBlockId}: its own title block from the start, builtin:none a blank sheet (decision 993); none: the project's default.
            if ((string?)a["titleBlockId"] is { Length: > 0 } tbId)
                sheet.Attrs[TitleBlocks.SheetKey] = TitleBlocks.TemplateById(ctx.Model, tbId) != null ? tbId : throw new CommandException("There is no such title block.");
            ctx.Add(sheet);
            // With {viewId}: the view placed on the new sheet in the same step (Place on sheet… → New sheet, forum topic 207), one undo.
            if ((string?)a["viewId"] is { Length: > 0 })
                return new JsonObject { ["id"] = sheet.Id, ["viewportId"] = Sheets.AddViewport(ctx, a, ctx.Model.Get(sheet.Id)!).Id };
            return new JsonObject { ["id"] = sheet.Id };
        });

        // A copy of a sheet: its paper, title block and discipline, the next number, no views (a view sits on one sheet); what is
        // drawn on its paper and its symbols copied onto the copy's (decision 620).
        r.Command("sheet.duplicate", "Duplicate sheet", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var attrs = sheet.CloneAttrs();
            // The next number of its discipline and kind (in-app report #289), its kind its own or its views'.
            var numbering = SheetNumbering.Of(ctx.Model);
            SheetNumbering.Number(ctx.Model, attrs, null, sheet.Str("discipline"), numbering.On ? SheetNumbering.TypeOf(ctx.Model, sheet, numbering) : sheet.Str(SheetNumbering.TypeKey), null);
            if (numbering.On && sheet.Str(SheetNumbering.TypeKey) == null) attrs.Remove(SheetNumbering.TypeKey);
            attrs["viewports"] = new JsonArray();
            var copy = new Entity(ctx.NewId(), Class, (string?)a["name"] is { Length: > 0 } nm ? nm : Views.CopyName(ctx.Model, sheet.Name, Class), attrs);
            ctx.Add(copy);
            PaperViews.Copy(ctx, sheet.Id, copy.Id);
            return new JsonObject { ["id"] = copy.Id };
        });

        // A title block field (project, drawnBy, date, revision…); empty clears it.
        r.Command("sheet.titleBlock", "Title block", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var attrs = sheet.CloneAttrs();
            var tb = attrs["titleBlock"] as JsonObject ?? new JsonObject();
            foreach (var (k, v) in a["fields"] as JsonObject ?? [])
                if (Args.Str(v, $"The title block's {k}") is { Length: > 0 } s) tb[k] = s; else tb.Remove(k);
            attrs["titleBlock"] = tb;
            ctx.Replace(sheet.With(attrs: attrs));
            return null;
        });

        // Place a view: where asked, else in the middle of the paper's free area. A view sits on one sheet, as in Revit.
        r.Command("sheet.addViewport", "Place view", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var vp = Sheets.AddViewport(ctx, a, sheet);
            // A sheet the scheme numbered goes into its first view's series (in-app report #289); a typed number stays.
            SheetNumbering.FollowFirstView(ctx, sheet.Id, vp.ViewId);
            return new JsonObject { ["viewportId"] = vp.Id, ["viewId"] = vp.ViewId };
        });

        r.Command("sheet.updateViewport", "Move view", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var vps = Viewports(sheet);
            var i = vps.FindIndex(v => v.Id == (string?)a["viewportId"]);
            if (i < 0) throw new CommandException("The sheet has no such view.");
            var v = vps[i];
            var moves = a.ContainsKey("x") || a.ContainsKey("y") || a.ContainsKey("width") || a.ContainsKey("height") || a.ContainsKey("center");
            if (v.Pinned && moves && !(a["pinned"] is JsonValue up && up.TryGetValue<bool>(out var unpin) && !unpin)) throw new CommandException("The view is pinned to the sheet: unpin it to move it.");
            var next = v with
            {
                X = Json.Number(a["x"]) ?? v.X, Y = Json.Number(a["y"]) ?? v.Y,
                Width = Json.Number(a["width"]) ?? v.Width, Height = Json.Number(a["height"]) ?? v.Height,
                Center = a.ContainsKey("center") ? Args.TryPoint(a["center"]) : v.Center,
                Pinned = a["pinned"] is JsonValue pv && pv.TryGetValue<bool>(out var pin) ? pin : v.Pinned,
                // Its box given a new size, or bound to a boundary: a shape of its own goes (decision 1311); moved, it goes along.
                Shape = a.ContainsKey("width") || a.ContainsKey("height") || a.ContainsKey("boundary") ? null : v.Shape,
            };
            // Bound to a boundary, or set free of it (keeping the box it had, so nothing moves on the paper).
            if (a.ContainsKey("boundary"))
            {
                if ((string?)a["boundary"] is { Length: > 0 } bid)
                {
                    if (ctx.Model.Get(bid) is not { Class: ViewBoundaries.Class } be || be.Str("viewId") != v.ViewId) throw new CommandException("The view has no such boundary.");
                    if (ctx.Model.OfClass(Class).Any(s => Viewports(s).Any(o => o.Id != v.Id && o.ViewId == v.ViewId && o.Page == v.Page && o.Boundary == bid)))
                        throw new CommandException("That boundary of the view is on a sheet already.");
                    next = next with { Boundary = bid };
                }
                else if (Place(ctx.Query, sheet).FirstOrDefault(p => p.Viewport.Id == v.Id) is { } pl)
                    next = next with { Boundary = null, Width = pl.X1 - pl.X0, Height = pl.Y1 - pl.Y0, Center = pl.Middle };
            }
            vps[i] = next;
            Write(ctx, sheet, vps);
            return null;
        });

        // A view's title on the sheet (in-app report 244, decision 1571): {id, viewportId, shown?, offset?: [dx, dy] | null, angle?: deg | null,
        // reset?: true}; offset in paper mm from its place under the box's lower-left corner, angle anticlockwise on the paper. A pinned
        // view's title moves too: the pin keeps the view's box. One undo step.
        r.Command("sheet.viewportTitle", "View title", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var vps = Viewports(sheet);
            var i = vps.FindIndex(v => v.Id == (string?)a["viewportId"]);
            if (i < 0) throw new CommandException("The sheet has no such view.");
            var t = vps[i].Title;
            if (a["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var reset) && reset) t = ViewportTitle.Default with { Shown = t.Shown };
            if (a["shown"] is JsonValue sv) t = t with { Shown = sv.TryGetValue<bool>(out var shown) ? shown : throw new CommandException("Shown, or not?") };
            if (a.ContainsKey("offset"))
            {
                var off = a["offset"] == null ? new Vec2(0, 0) : Args.TryPoint(a["offset"]) ?? throw new CommandException("The title's offset is [dx, dy] in paper mm.");
                if (!double.IsFinite(off.X) || !double.IsFinite(off.Y) || Math.Abs(off.X) > 5000 || Math.Abs(off.Y) > 5000) throw new CommandException("The title's offset is off the paper.");
                t = t with { Dx = off.X, Dy = off.Y };
            }
            if (a.ContainsKey("angle")) t = t with { Angle = a["angle"] == null ? 0 : ViewportTitle.Norm(Json.Number(a["angle"]) ?? throw new CommandException("The title's angle is a number of degrees.")) };
            vps[i] = vps[i] with { Title = t };
            Write(ctx, sheet, vps);
            return null;
        });

        // A view's box set on the sheet (paper mm, x0 y0 x1 y1): what it shows stays where it is on the paper, the box takes more or less
        // of it; a view bound to a boundary resizes the boundary in its view (decision 236).
        r.Command("sheet.cropViewport", "Crop view", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var (vps, i, pl) = Placed(ctx, sheet, (string?)a["viewportId"]);
            var (x0, y0, x1, y1) = (Json.Number(a["x0"]) ?? pl.X0, Json.Number(a["y0"]) ?? pl.Y0, Json.Number(a["x1"]) ?? pl.X1, Json.Number(a["y1"]) ?? pl.Y1);
            if (x1 < x0) (x0, x1) = (x1, x0);
            if (y1 < y0) (y0, y1) = (y1, y0);
            if (x1 - x0 < 10 || y1 - y0 < 10) throw new CommandException("A view on a sheet is 10 mm across at least.");
            var (cx, cy) = ((x0 + x1) / 2, (y0 + y1) / 2);
            var k = pl.K;
            var middle = pl.Middle + pl.FromPaper(cx - pl.Viewport.X, cy - pl.Viewport.Y);
            if (pl.Boundary is { } b)
            {
                // A boundary is square to the view's axes: a plan turned by a quarter turn crops it with its sides swapped; by another angle, in its view (decision 526).
                var quarters = Math.Round(pl.Turn / (Math.PI / 2));
                if (Math.Abs(pl.Turn - quarters * Math.PI / 2) > 1e-9) throw new CommandException("The plan is turned: crop its boundary in the view (View boundaries), not on the sheet.");
                var half = new Vec2((x1 - x0) / 2 / k, (y1 - y0) / 2 / k);
                if (Math.Abs(quarters) % 2 == 1) half = new Vec2(half.Y, half.X);
                SetBoundary(ctx, b, middle - half, middle + half);
                vps[i] = vps[i] with { X = cx, Y = cy };
            }
            else vps[i] = vps[i] with { X = cx, Y = cy, Width = x1 - x0, Height = y1 - y0, Center = middle };
            // Cropped to a box again: a shape of its own goes (decision 1311).
            vps[i] = vps[i] with { Shape = null };
            Write(ctx, sheet, vps);
            return null;
        });

        // A view on a sheet cropped to a polygon (GitHub issue 90, in-app report #160, decision 1311): {id, viewportId, pts: [[x, y]…]} its
        // nodes in paper mm (three at least, not crossing); what it shows stays where it is on the paper, its box becomes the box
        // round the polygon. {pts: null}: its box again (the box round the shape it had). One undo step.
        r.Command("sheet.shapeViewport", "Crop view to a shape", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var (vps, i, pl) = Placed(ctx, sheet, (string?)a["viewportId"]);
            if (pl.Viewport.Pinned) throw new CommandException("The view is pinned to the sheet: unpin it to crop it.");
            if (pl.Content) throw new CommandException("A schedule on a sheet keeps its box.");
            if (pl.Boundary != null) throw new CommandException("The view shows a named boundary of its view: set it to Free crop to give it a shape of its own.");
            if (a["pts"] is not JsonArray ja)
            {
                vps[i] = vps[i] with { Shape = null };
                Write(ctx, sheet, vps);
                return null;
            }
            var pts = ViewportShapes.Clean([.. ja.Select(Args.TryPoint).OfType<Vec2>()]);
            if (ViewportShapes.Problem(pts) is { } why) throw new CommandException(why);
            var (x0, y0, x1, y1) = (pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
            var (cx, cy) = ((x0 + x1) / 2, (y0 + y1) / 2);
            var middle = pl.Middle + pl.FromPaper(cx - pl.Viewport.X, cy - pl.Viewport.Y);
            vps[i] = vps[i] with { X = cx, Y = cy, Width = x1 - x0, Height = y1 - y0, Center = middle, Shape = [.. pts.Select(p => new Vec2(p.X - cx, p.Y - cy))] };
            Write(ctx, sheet, vps);
            return null;
        });

        // What a view shows slid inside its box by dx, dy paper mm (the box stays); a bound one moves its boundary in its view.
        r.Command("sheet.panViewport", "Pan view", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var (vps, i, pl) = Placed(ctx, sheet, (string?)a["viewportId"]);
            var shift = -pl.FromPaper(Json.Number(a["dx"]) ?? 0, Json.Number(a["dy"]) ?? 0);
            if (pl.Boundary is { } b)
            {
                var (min, max) = ViewBoundaries.Box(b);
                SetBoundary(ctx, b, min + shift, max + shift);
            }
            else
            {
                vps[i] = vps[i] with { Width = pl.X1 - pl.X0, Height = pl.Y1 - pl.Y0, Center = pl.Middle + shift };
                Write(ctx, sheet, vps);
            }
            return null;
        });

        // The same view again at another scale beside itself (the forum's topic #31, decision 547): {id, viewportId} (or {viewId}: the
        // sheet it is on), {scale}, the part to show as a rectangle on the viewport {x0, y0, x1, y1} (paper mm; none: its box as it
        // is), {x, y} where it goes (none: beside it), {name}. Returns {viewId, viewportId, sheetId}.
        r.Command("sheet.placeAtScale", "Place again at another scale", (ctx, a) => Sheets.PlaceAtScale(ctx, a));

        r.Command("sheet.removeViewport", "Remove view from sheet", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var vps = Viewports(sheet);
            if (vps.RemoveAll(v => v.Id == (string?)a["viewportId"]) == 0) throw new CommandException("The sheet has no such view.");
            Write(ctx, sheet, vps);
            return null;
        });

        r.Query("sheet.drawing", (q, a) =>
        {
            var sheet = Require(q.Model, (string?)a["id"]);
            // Every view rendered once, for the page and its viewports both; in the sheet's print colours (forum topic 611), as it prints,
            // or in those asked for ({colorMode}).
            var placements = Place(q, sheet);
            var page = PageJson(q.Model, Compose(q, sheet, placements, colour: ColourArg(a["colorMode"])), sheet, placements);
            page[ColourKey] = PrintColours.NameOf(ColourOf(q.Model, sheet));
            return page;
        });

        // A sheet's print colours (forum topic 611, decisions 4360–4363), as Revit's print setting: {id, colorMode: colour |
        // greyscale | blackLines | null (the project's)}; with {viewportId}, a view placed on it (null: the sheet's); with
        // {project: true} and no id, the project's for every sheet that chooses none. One undo step; one already so changes nothing.
        r.Command("sheet.colorMode", "Print colours", (ctx, a) =>
        {
            var mode = ColourArg(a["colorMode"]);
            if (a["project"] is JsonValue pv && pv.TryGetValue<bool>(out var project) && project)
            {
                var p = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
                // Colour is the project's when it says none: kept so, as a project made before.
                var want = mode is { } pm && pm != PrintColour.Colour ? PrintColours.NameOf(pm) : null;
                if (p.Str(ProjectColourKey) == want) return null;
                var pa = p.CloneAttrs();
                if (want != null) pa[ProjectColourKey] = want; else pa.Remove(ProjectColourKey);
                ctx.Replace(p.With(attrs: pa));
                return null;
            }
            var sheet = Require(ctx.Model, (string?)a["id"]);
            if ((string?)a["viewportId"] is { } vpId)
            {
                var vps = Viewports(sheet);
                var i = vps.FindIndex(v => v.Id == vpId);
                if (i < 0) throw new CommandException("The sheet has no such view.");
                if (vps[i].Colour == mode) return null;
                vps[i] = vps[i] with { Colour = mode };
                Write(ctx, sheet, vps);
                return null;
            }
            if (PrintColours.Parse(sheet.Str(ColourKey)) == mode) return null;
            var sa = sheet.CloneAttrs();
            if (mode is { } sm) sa[ColourKey] = PrintColours.NameOf(sm); else sa.Remove(ColourKey);
            ctx.Replace(sheet.With(attrs: sa));
            return null;
        });

        // Sheet layout presets (forum topic 211): save and apply viewport positions/sizes & paper settings across sheets.
        r.Command("sheet.saveLayoutPreset", "Save sheet layout preset", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var name = ((string?)a["name"])?.Trim();
            if (string.IsNullOrEmpty(name)) throw new CommandException("sheet.saveLayoutPreset needs a preset name.");
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var vps = Viewports(sheet);
            var slots = new JsonArray();
            foreach (var vp in vps)
            {
                var slot = new JsonObject
                {
                    ["x"] = Math.Round(vp.X, 3),
                    ["y"] = Math.Round(vp.Y, 3),
                };
                if (vp.Width is { } w) slot["width"] = Math.Round(w, 3);
                if (vp.Height is { } h) slot["height"] = Math.Round(h, 3);
                slots.Add((JsonNode)slot);
            }
            var preset = new JsonObject
            {
                ["paper"] = sheet.Str("paper") ?? "A1",
                ["orientation"] = sheet.Str("orientation") ?? "landscape",
                ["slots"] = slots,
            };
            var pa = project.CloneAttrs();
            var presets = pa["sheetLayoutPresets"] as JsonObject ?? new JsonObject();
            presets[name] = preset;
            pa["sheetLayoutPresets"] = presets;
            ctx.Replace(project.With(attrs: pa));
            return new JsonObject { ["name"] = name, ["slots"] = slots.Count };
        });

        r.Command("sheet.applyLayoutPreset", "Apply sheet layout preset", (ctx, a) =>
        {
            var sheet = Require(ctx.Model, (string?)a["id"]);
            var name = ((string?)a["name"])?.Trim();
            if (string.IsNullOrEmpty(name)) throw new CommandException("sheet.applyLayoutPreset needs a preset name.");
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            if (project.Attrs["sheetLayoutPresets"] is not JsonObject presets || presets[name] is not JsonObject preset)
                throw new CommandException($"There is no sheet layout preset named „{name}”.");

            var sa = sheet.CloneAttrs();
            if ((string?)preset["paper"] is { Length: > 0 } paper) sa["paper"] = paper;
            if ((string?)preset["orientation"] is { Length: > 0 } orient) sa["orientation"] = orient;
            var updatedSheet = sheet.With(attrs: sa);
            ctx.Replace(updatedSheet);

            var vps = Viewports(updatedSheet);
            var slots = preset["slots"] as JsonArray ?? [];
            var applied = 0;
            for (var i = 0; i < Math.Min(vps.Count, slots.Count); i++)
            {
                if (slots[i] is not JsonObject sl) continue;
                vps[i] = vps[i] with
                {
                    X = Json.Number(sl["x"]) ?? vps[i].X,
                    Y = Json.Number(sl["y"]) ?? vps[i].Y,
                    Width = Json.Number(sl["width"]) ?? vps[i].Width,
                    Height = Json.Number(sl["height"]) ?? vps[i].Height,
                };
                applied++;
            }
            Write(ctx, updatedSheet, vps);
            return new JsonObject { ["id"] = sheet.Id, ["applied"] = applied };
        });

        r.Query("sheet.listLayoutPresets", (q, _) =>
        {
            var project = Spatial.Project(q.Model);
            var arr = new JsonArray();
            if (project?.Attrs["sheetLayoutPresets"] is JsonObject presets)
            {
                foreach (var (k, v) in presets)
                {
                    if (v is not JsonObject po) continue;
                    arr.Add((JsonNode)new JsonObject
                    {
                        ["name"] = k,
                        ["paper"] = (string?)po["paper"] ?? "A1",
                        ["orientation"] = (string?)po["orientation"] ?? "landscape",
                        ["slots"] = (po["slots"] as JsonArray)?.Count ?? 0,
                    });
                }
            }
            return new JsonObject { ["presets"] = arr };
        });
    }
}
