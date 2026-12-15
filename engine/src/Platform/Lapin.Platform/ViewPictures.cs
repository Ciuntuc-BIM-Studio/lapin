using System.Text.Json.Nodes;
using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A view drawn by the engine as a picture on paper: the same page an HTML export shows for it (Lapin.Protocol's
/// <c>HtmlExport.ViewOnPaper</c> lays it out with <see cref="Page"/>), written as SVG by <see cref="SvgWriter"/>, so a
/// notebook's result (<c>lapin.out.view</c>, docs/plan-python-notebook-2.md §1.4) shows what the sheets print.
/// </summary>
public static class ViewPictures
{
    /// <summary>The paper round what a view shows (mm).</summary>
    public const double Margin = 10;

    /// <summary>The largest picture a result keeps (its SVG, in characters).</summary>
    public const int MaxSvg = 4 << 20;

    /// <summary>
    /// A rendered view as a page of its own at its scale (paper mm, y down) with a margin round what it shows; how a point
    /// of the view goes onto it (<paramref name="toPaper"/>).
    /// </summary>
    /// <param name="turn">A turned plan's turn (radians, decision 526): the page shows it as the view does, its texts readable.</param>
    public static PaperPage Page(Views.Rendered r, out Func<Vec2, Vec2> toPaper, string title = "", string lineCap = "round", double turn = 0)
    {
        var k = 1000 / r.Scale;
        var (min, max) = (turn == 0 ? r.Bounds : Turning.Bounds(r.Pens, turn)) ?? (new Vec2(0, 0), new Vec2(1, 1));
        var w = Math.Max(20, (max.X - min.X) * k + 2 * Margin);
        var h = Math.Max(20, (max.Y - min.Y) * k + 2 * Margin);
        Vec2 ToPaper(Vec2 p) { p = Turning.Turn(p, turn); return new(Margin + (p.X - min.X) * k, Margin + (max.Y - p.Y) * k); }
        toPaper = ToPaper;
        var pens = r.Pens.Select(p => Sheets.ClipToBox(p, ToPaper, 0, 0, w, h, null, turn * 180 / Math.PI, r.Scale / 1000)).OfType<Pen>().ToList();
        return new PaperPage(w, h, pens, title, lineCap);
    }

    /// <summary>A view by its id (a level's plan <c>plan:&lt;storey&gt;</c> too) or its name, whatever its case; null when there is none.</summary>
    public static Entity? Find(IModelView m, string idOrName)
    {
        if (Views.Find(m, idOrName) is { } v) return v;
        var named = m.OfClass(Views.Class).FirstOrDefault(x => string.Equals(x.Name, idOrName, StringComparison.CurrentCultureIgnoreCase));
        if (named != null) return named;
        // A level's default plan by the level's name.
        return Spatial.Storeys(m).FirstOrDefault(s => string.Equals(s.Name, idOrName, StringComparison.CurrentCultureIgnoreCase)) is { } storey
            ? Views.Find(m, "plan:" + storey.Id) : null;
    }

    /// <summary>
    /// <c>{view, name, scale, svg, w, h}</c>: the view <paramref name="idOrName"/> drawn as it prints (its Visibility / Graphics,
    /// its line ends), at its own scale or <paramref name="scale"/> (1:scale). Refused for a 3D view, a view that draws nothing,
    /// or a picture over <see cref="MaxSvg"/>.
    /// </summary>
    public static JsonObject Svg(IQueryContext q, string idOrName, double? scale = null)
    {
        var m = q.Model;
        var view = Find(m, idOrName) ?? throw new CommandException($"The project has no view „{idOrName}”.");
        if (view.Str("kind") is "3d") throw new CommandException($"„{view.Name}” is a 3D view: a result shows a plan, a section or an elevation.");
        var r = Views.Render(q, view, print: true);
        if (r.Problem != null) throw new CommandException(r.Problem);
        if (r.Bounds == null || r.Pens.Count == 0) throw new CommandException($"„{view.Name}” draws nothing.");
        if (scale is { } s)
        {
            if (!(s >= 1 && s <= 100000)) throw new CommandException("A picture's scale is 1:1 to 1:100000.");
            r = r with { Scale = s };
        }
        var page = Page(r, out _, view.Name, DraftingResources.Book(m).LineCap, Views.Turn(m, view));
        byte[]? Image(string img) => m.Get(img) is { Class: Images.Class } image ? Images.Bytes(image) : null;
        var svg = SvgWriter.Write(page, null, Image);
        if (svg.Length > MaxSvg) throw new CommandException($"The picture of „{view.Name}” is too large for a result ({svg.Length / 1024 / 1024} MB): crop the view or take a larger scale.");
        return new JsonObject
        {
            ["view"] = view.Id, ["name"] = view.Name, ["scale"] = r.Scale, ["svg"] = svg,
            ["w"] = Math.Round(page.W, 2), ["h"] = Math.Round(page.H, 2),
        };
    }
}
