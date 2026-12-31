using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Model;

namespace Lapin.Platform;

public static partial class TitleBlocks
{
    static Entity Require(IModelView m, string? id) =>
        m.Get(id ?? "") is { Class: Class } e ? e
        : BuiltinTitleBlocks.Is(id) ? throw new CommandException("Lapin's own title blocks stay as they are: duplicate one to change it.")
        : throw new CommandException("There is no such title block.");

    /// <summary>A name no other title block of the project has: the one asked, else with " 2", " 3"….</summary>
    static string FreeName(IModelView m, string name, string? except = null)
    {
        var taken = m.OfClass(Class).Where(e => e.Id != except).Select(e => e.Name).Concat(BuiltinTitleBlocks.All.Select(b => b.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Lapin.Model.Names.Free(taken.Contains, name);
    }

    /// <summary>
    /// A template's images brought in: an image item with its file (<c>data</c>, <c>mime</c>: an exported template's) made a
    /// LapinImage of the project and named by its id; one naming an image the project has kept as it is.
    /// </summary>
    static TitleBlockTemplate WithImages(ICommandContext ctx, TitleBlockTemplate t)
    {
        foreach (var item in t.Items.OfType<JsonObject>().Where(i => (string?)i["type"] == "image"))
        {
            if ((string?)item["data"] is not { Length: > 0 } data) continue;
            var mime = (string?)item["mime"] ?? "";
            byte[] bytes;
            try { bytes = Convert.FromBase64String(data); } catch (FormatException) { throw new CommandException("An image of the title block is not base64."); }
            if (bytes.Length == 0 || bytes.Length > Images.MaxBytes || Images.Sniff(bytes) is not { } sniffed || (mime.Length > 0 && sniffed != mime))
                throw new CommandException("An image of the title block is not a PNG or a JPEG of at most 8 MB.");
            var attrs = new JsonObject { ["mime"] = sniffed, ["data"] = Convert.ToBase64String(bytes) };
            // A vector logo's SVG (decision 3875) travels beside its picture, made safe again as it comes in.
            if ((string?)item["svg"] is { Length: > 0 } svg) attrs["svg"] = Images.CheckedSvg(svg);
            var image = new Entity(ctx.NewId(), Images.Class, (string?)item["name"] is { Length: > 0 } n ? n : "Logo", attrs);
            ctx.Add(image);
            item["imageId"] = image.Id;
            item.Remove("data");
            item.Remove("mime");
            item.Remove("name");
            item.Remove("svg");
        }
        return t;
    }

    /// <summary>A template whole, to save as a file: its name and template, its images' files inside (so another computer has them), a vector logo's SVG with its picture.</summary>
    public static JsonObject Export(IModelView m, string id)
    {
        var t = TemplateById(m, id) ?? throw new CommandException("There is no such title block.");
        var json = t.ToJson();
        foreach (var item in (json["items"] as JsonArray ?? []).OfType<JsonObject>().Where(i => (string?)i["type"] == "image"))
            if ((string?)item["imageId"] is { } iid && m.Get(iid) is { Class: Images.Class } image)
            {
                item["data"] = image.Str("data");
                item["mime"] = image.Str("mime");
                item["name"] = image.Name;
                if (Images.SvgOf(image) is { } svg) item["svg"] = svg;
                item.Remove("imageId");
            }
        return LibraryFile.Write(Spec, new JsonObject { ["name"] = NameOf(m, id), ["template"] = json }, LibraryFile.SourceOf(m));
    }

    public static LibraryFile.Spec Spec => LibraryFile.Of("lapin.titleBlock");

    /// <summary>A title block file (Export's JSON, as text or as the object): one written before it named its format (the interface's own store) read as one.</summary>
    static JsonObject ReadFile(JsonNode? given)
    {
        if (given is JsonValue v && v.TryGetValue<string>(out var text))
            try { given = JsonNode.Parse(text.TrimStart('\uFEFF')); } catch (System.Text.Json.JsonException) { throw new CommandException("That is not a title block file: it is not JSON."); }
        if (given is JsonObject o && o["format"] is null && o["template"] is JsonObject) { o = (JsonObject)o.DeepClone(); o["format"] = Spec.Format; given = o; }
        var root = LibraryFile.Read(given, Spec).Root;
        if (root["template"] is not JsonObject) throw new CommandException("That is not a title block file.");
        return root;
    }

    static string NameIn(JsonObject file, string? asked = null) => (asked ?? (string?)file["name"])?.Trim() is { Length: > 0 } n ? n : "Title block";

    /// <summary>A file's title block as the import preview shows it: new, the same as the project's of its name, or of the same name (keep both by default).</summary>
    static LibraryMerge.Row Row(IModelView m, JsonObject file, string? asked = null)
    {
        var name = NameIn(file, asked);
        var mine = m.OfClass(Class).FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        var match = mine is null ? LibraryMerge.Match.New
            : JsonNode.DeepEquals(Export(m, mine.Id)["template"], TitleBlockTemplate.Parse((JsonObject)file["template"]!).ToJson()) ? LibraryMerge.Match.Same : LibraryMerge.Match.Name;
        return new LibraryMerge.Row(name, "titleBlock", name, match, match == LibraryMerge.Match.Name ? ["template"] : null);
    }

    /// <summary>
    /// A file's title block brought in, its images made the project's: without <paramref name="merge"/> always made (beside one of
    /// its name as „Name (2)”), as the command always did; with it, as its row's choice says (<see cref="LibraryMerge"/>).
    /// </summary>
    static JsonObject Import(ICommandContext ctx, JsonObject file, string? asked, JsonObject? choices, string? all, bool merge)
    {
        var row = Row(ctx.Model, file, asked);
        var mine = ctx.Model.OfClass(Class).FirstOrDefault(e => string.Equals(e.Name, row.Name, StringComparison.OrdinalIgnoreCase));
        var tally = new LibraryMerge.Tally();
        var taken = ctx.Model.OfClass(Class).Select(e => e.Name).Concat(BuiltinTitleBlocks.All.Select(b => b.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var choice = !merge ? (taken.Contains(row.Name) ? LibraryMerge.Both : LibraryMerge.Add) : LibraryMerge.Decide(row, choices, all);
        string id;
        switch (choice)
        {
            case LibraryMerge.Same: tally.Kept++; id = mine!.Id; break;
            case LibraryMerge.Skip: tally.Skipped++; id = mine!.Id; break;
            case LibraryMerge.Update:
            {
                var attrs = mine!.CloneAttrs();
                attrs["template"] = WithImages(ctx, TitleBlockTemplate.Parse((JsonObject)file["template"]!.DeepClone())).ToJson();
                ctx.Replace(mine.With(attrs: attrs));
                tally.Updated++;
                id = mine.Id;
                break;
            }
            default:
            {
                var t = WithImages(ctx, TitleBlockTemplate.Parse((JsonObject)file["template"]!.DeepClone()));
                var name = taken.Contains(row.Name) ? LibraryMerge.FreeName(taken.Contains, row.Name) : row.Name;
                var e = new Entity(ctx.NewId(), Class, name, new JsonObject { ["template"] = t.ToJson() });
                ctx.Add(e);
                tally.Added++;
                if (name != row.Name) tally.Renamed.Add(name);
                id = e.Id;
                break;
            }
        }
        var o = tally.ToJson();
        o["id"] = id;
        o["name"] = ctx.Model.Get(id)!.Name;
        return o;
    }

    static JsonObject Summary(IModelView m, string id, string name, bool builtin, string? description = null)
    {
        var o = new JsonObject
        {
            ["id"] = id, ["name"] = name, ["builtin"] = builtin, ["default"] = DefaultId(m) == id,
            ["uses"] = m.OfClass(Sheets.Class).Count(s => AssignedId(m, s) == id),
        };
        if (description != null) o["description"] = description;
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Title block", [], "#555555", Kind: "resource"));

        // The title blocks: Lapin's, then the project's; which is the default, how many sheets use each.
        r.Query("titleBlock.list", (q, _) =>
        {
            var m = q.Model;
            var list = new JsonArray();
            foreach (var b in BuiltinTitleBlocks.All) list.Add((JsonNode)Summary(m, b.Id, b.Name, true, b.Description));
            foreach (var e in m.OfClass(Class).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)) list.Add((JsonNode)Summary(m, e.Id, e.Name, false));
            return new JsonObject { ["items"] = list, ["default"] = DefaultId(m) };
        });

        r.Query("titleBlock.get", (q, a) =>
        {
            var id = (string?)a["id"] ?? "";
            var t = TemplateById(q.Model, id) ?? throw new CommandException("There is no such title block.");
            return new JsonObject { ["id"] = id, ["name"] = NameOf(q.Model, id), ["builtin"] = BuiltinTitleBlocks.Is(id), ["template"] = t.ToJson() };
        });

        r.Query("titleBlock.export", (q, a) => Export(q.Model, (string?)a["id"] ?? ""));

        // The tokens to insert with their values on a sheet (the first one when none is named), and the project's text styles.
        r.Query("titleBlock.fields", (q, a) =>
        {
            var sheet = q.Model.Get((string?)a["sheetId"] ?? "") is { Class: Sheets.Class } s ? s : q.Model.OfClass(Sheets.Class).FirstOrDefault();
            var book = Lapin.Drawing.Standards.Read(Spatial.Project(q.Model)?.Attrs["drafting"]);
            return new JsonObject
            {
                ["sheetId"] = sheet?.Id,
                ["fields"] = new JsonArray(FieldList(q, sheet).Select(f => (JsonNode)new JsonObject { ["key"] = f.Key, ["label"] = f.Label, ["group"] = f.Group, ["value"] = f.Value }).ToArray()),
                ["textStyles"] = new JsonArray(book.TextStyles.Select(t => (JsonNode)new JsonObject { ["id"] = t.Id, ["name"] = t.Name, ["height"] = t.Height, ["bold"] = t.Bold, ["italic"] = t.Italic, ["font"] = t.Font }).ToArray()),
                ["patterns"] = new JsonArray(Lapin.Drawing.Hatch.HatchLibrary.BuiltInPatterns.Concat(DraftingResources.Patterns(q.Model)).Select(p => p.Name).Distinct().Select(n => (JsonNode)n).ToArray()),
            };
        });

        // A date as the project's format or a pattern being typed writes it (forum topic 662), for the settings' preview: the engine's own
        // writing, in the drawings' language; {pattern?, upper?, date? (yyyy-MM-dd; today)} → {text, error}.
        r.Query("standards.datePreview", (q, a) =>
        {
            var book = DraftingResources.Book(q.Model);
            var pattern = (string?)a["pattern"] is { Length: > 0 } given ? given : book.DateFormat ?? DrawingDates.Default;
            var upper = a.ContainsKey("upper") ? DrawingDates.UpperOf(a["upper"]) : book.DateUpper;
            var date = DateOnly.TryParseExact((string?)a["date"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateOnly.FromDateTime(DateTime.Now);
            var error = DrawingDates.Formats.Contains(pattern) ? null : DrawingDates.Check(pattern);
            return new JsonObject { ["text"] = error == null ? DrawingDates.Write(date, pattern, upper, book.DrawingLang) : null, ["error"] = error, ["pattern"] = pattern, ["upper"] = upper };
        });

        // What a sheet types for its title block (forum 90): the usual fields and its template's own {sheet.*} ones, each with its
        // value and what prints when it is left empty.
        r.Query("sheet.titleBlockFields", (q, a) =>
        {
            var sheet = q.Model.Get((string?)a["id"] ?? "") is { Class: Sheets.Class } s ? s : throw new CommandException("Which sheet?");
            return new JsonObject
            {
                ["fields"] = new JsonArray(SheetFields(q, sheet).Select(f => (JsonNode)new JsonObject { ["key"] = f.Key, ["label"] = f.Label, ["value"] = f.Own, ["otherwise"] = f.Otherwise }).ToArray()),
            };
        });

        // A block alone, drawn as a sheet would (a template given, or one by id), for the list and the designer.
        r.Query("titleBlock.preview", (q, a) =>
        {
            var t = a["template"] is JsonObject tj ? TitleBlockTemplate.Parse(tj) : TemplateById(q.Model, (string?)a["id"] ?? "") ?? throw new CommandException("There is no such title block.");
            var sheet = q.Model.Get((string?)a["sheetId"] ?? "") is { Class: Sheets.Class } s ? s : q.Model.OfClass(Sheets.Class).FirstOrDefault();
            var (w, h, pens) = Preview(q, t, sheet);
            return new JsonObject { ["w"] = w, ["h"] = h, ["pens"] = new JsonArray(pens.Select(p => (JsonNode)p.ToJson()).ToArray()) };
        });

        // A new title block: an empty box, a copy of another (a built-in or the project's), or a template given (a file's).
        r.Command("titleBlock.create", "New title block", (ctx, a) =>
        {
            TitleBlockTemplate t;
            string name;
            if ((string?)a["from"] is { Length: > 0 } from)
            {
                if (from == BuiltinTitleBlocks.None) throw new CommandException("A blank sheet has no title block to copy: start a new one.");
                t = TemplateById(ctx.Model, from) ?? throw new CommandException("There is no such title block to copy.");
                name = (string?)a["name"] is { Length: > 0 } n0 ? n0 : NameOf(ctx.Model, from) + " copy";
            }
            else
            {
                t = a["template"] is JsonObject tj ? TitleBlockTemplate.Parse(tj) : new TitleBlockTemplate(180, 50, "bottomRight", new TitleBlockFrame(), "above", [TitleBlockTemplate.Rect(0, 0, 180, 50, 0.5)]);
                name = (string?)a["name"] is { Length: > 0 } n1 ? n1 : "Title block";
            }
            t = WithImages(ctx, t);
            var e = new Entity(ctx.NewId(), Class, FreeName(ctx.Model, name.Trim()), new JsonObject { ["template"] = t.ToJson() });
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id, ["name"] = e.Name };
        });

        // A title block file read in (Export's JSON, `json`, or its `text`): its name and template, its images made the project's;
        // one of its name there: beside it as „Name (2)”. With `choices` ({name: both | update | skip}) or `all`, as every library
        // import (LibraryMerge): one the same kept, one of the same name kept both, updated in place (its sheets follow) or skipped.
        r.Command("titleBlock.import", "Import title block", (ctx, a) =>
        {
            var file = ReadFile(a["json"] ?? a["text"] ?? throw new CommandException("Which title block?"));
            return Import(ctx, file, (string?)a["name"], a["choices"] as JsonObject, (string?)a["all"], a["choices"] is JsonObject || a["all"] is not null);
        });

        r.Service<ILibraryFormat>(new LibraryFormat(Spec, (q, text) => [Row(q.Model, ReadFile(JsonValue.Create(text)))], (ctx, text, choices, all) => Import(ctx, ReadFile(JsonValue.Create(text)), null, choices, all, merge: true)));

        // A title block's name or template changed, one undo step.
        r.Command("titleBlock.update", "Edit title block", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            var attrs = e.CloneAttrs();
            if (a["template"] is JsonObject tj) attrs["template"] = WithImages(ctx, TitleBlockTemplate.Parse(tj)).ToJson();
            var name = (string?)a["name"] is { } n ? n.Trim() is { Length: > 0 } nn ? FreeName(ctx.Model, nn, e.Id) : throw new CommandException("A title block needs a name.") : null;
            ctx.Replace(e.With(name: name, attrs: attrs));
            return null;
        });

        // A title block deleted: its sheets go back to the project's default, the project's default back to Lapin standard.
        r.Command("titleBlock.delete", "Delete title block", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            foreach (var s in ctx.Model.OfClass(Sheets.Class).Where(s => s.Str(SheetKey) == e.Id).ToList())
            {
                var attrs = s.CloneAttrs();
                attrs.Remove(SheetKey);
                ctx.Replace(s.With(attrs: attrs));
            }
            if (Spatial.Project(ctx.Model) is { } p && p.Str(DefaultKey) == e.Id)
            {
                var attrs = p.CloneAttrs();
                attrs.Remove(DefaultKey);
                ctx.Replace(p.With(attrs: attrs));
            }
            ctx.Remove(e.Id);
            return null;
        });

        // The project's default title block (Lapin standard: none set).
        r.Command("titleBlock.setDefault", "Default title block", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? BuiltinTitleBlocks.Standard;
            if (TemplateById(ctx.Model, id) == null) throw new CommandException("There is no such title block.");
            var p = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = p.CloneAttrs();
            if (id == BuiltinTitleBlocks.Standard) attrs.Remove(DefaultKey); else attrs[DefaultKey] = id;
            ctx.Replace(p.With(attrs: attrs));
            return null;
        });

        // A sheet's own title block; none (null or empty): the project's default; builtin:none: no title block at all, a blank sheet (decision 993).
        r.Command("sheet.setTitleBlock", "Sheet title block", (ctx, a) =>
        {
            var ids = a["ids"] is JsonArray arr ? arr.Select(x => (string?)x).OfType<string>().ToList() : [(string?)a["id"] ?? ""];
            var tb = (string?)a["titleBlockId"] is { Length: > 0 } t ? t : null;
            if (tb != null && TemplateById(ctx.Model, tb) == null) throw new CommandException("There is no such title block.");
            foreach (var id in ids)
            {
                var sheet = ctx.Model.Get(id) is { Class: Sheets.Class } s ? s : throw new CommandException("There is no such sheet.");
                var attrs = sheet.CloneAttrs();
                if (tb == null) attrs.Remove(SheetKey); else attrs[SheetKey] = tb;
                ctx.Replace(sheet.With(attrs: attrs));
            }
            return null;
        });
    }
}
