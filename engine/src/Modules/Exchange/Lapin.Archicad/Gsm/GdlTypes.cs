using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Archicad.Gsm;

/// <summary>
/// Stage AC4 (docs/plan-bim-bridge.md §8, decision 1061), the twin of the Revit import's B7: Archicad library parts (<c>.gsm</c>, read
/// without Archicad by <see cref="GsmReader"/>) as Lapin types. A door or window part becomes a joinery type of Lapin's configurator,
/// sized and opened as the name map reads its parameters (<see cref="GdlNameMap"/>); a column or beam part a column or beam type of its
/// section (a catalogue profile it names, else its A × B, a beam's B × ZZYZX). Its parameters become the type's (GDL's names; lengths,
/// angles, numbers, yes or no, texts, a text with a value list a choice), with the formulas its master and parameter scripts work out
/// translated into Lapin's language (<see cref="GdlFormulas"/>). Hidden parameters, Archicad's attribute indices (materials, pens,
/// fills, line types), arrays and dictionaries stay out, counted, unless a carried formula reads them. An object part (furniture,
/// equipment) is listed with why: Lapin does not run GDL's 3D script, so it would have no body; its elements come in with Archicad's
/// own bodies when received from Archicad (decision 975) or by IFC.
/// </summary>
public static class GdlTypes
{
    /// <summary>A library part read: its file, the part, or why it was not read.</summary>
    public sealed record Source(string File, GdlPart? Part, string? Problem);

    /// <summary>What one part becomes: its Lapin kind, the command that makes it and its arguments, or why not.</summary>
    public sealed record TypePlan(Source Source, string Kind, string? Subtype, string? Command, JsonObject? Args, string? Why, string? Size,
        JsonArray Params, List<GdlFormula> Formulas, JsonObject LeftOut, List<string> Notes);

    /// <summary>Archicad's attribute indices: meaningful only inside the Archicad project they come from.</summary>
    static readonly HashSet<string> Attributes = ["Material", "PenColor", "FillPattern", "LineType", "BuildingMaterial", "Profile"];

    /// <summary>The library parts given (<c>[{name, path} | {name, data}]</c>, a path only on the host), each read or its problem said.</summary>
    public static List<Source> ReadSources(JsonNode? given)
    {
        if (given is not JsonArray list || list.Count == 0) throw new CommandException("Give one or more library parts (.gsm).");
        if (list.Count > 200) throw new CommandException("At most 200 library parts at once.");
        var o = new List<Source>();
        foreach (var n in list.OfType<JsonObject>())
        {
            var file = (string?)n["name"] ?? Path.GetFileName((string?)n["path"] ?? "") ?? "?";
            try
            {
                byte[] bytes;
                if ((string?)n["data"] is { Length: > 0 } data) bytes = Convert.FromBase64String(data);
                else if ((string?)n["path"] is { Length: > 0 } path) bytes = File.ReadAllBytes(HostFiles.Check(path));
                else throw new CommandException("A library part needs its path or its data.");
                var name = Path.GetFileNameWithoutExtension(file);
                o.Add(new Source(file, GsmReader.Read(bytes, name), null));
            }
            catch (GsmException e) { o.Add(new Source(file, null, e.Message)); }
            catch (FormatException) { o.Add(new Source(file, null, "Its data is not base64.")); }
            catch (IOException e) { o.Add(new Source(file, null, $"It could not be read ({e.Message}).")); }
            catch (UnauthorizedAccessException) { o.Add(new Source(file, null, "It could not be read (no access).")); }
        }
        return o;
    }

    static string Mm(double v) => Math.Round(v * 1000).ToString(CultureInfo.InvariantCulture);

    /// <summary>Each part's plan; <paramref name="spec"/> gives the configurator's default door or window (null: this edition has none).</summary>
    public static List<TypePlan> Plan(IEnumerable<Source> sources, GdlNameMap map, Func<string, string, JsonObject?> spec, Func<string, bool> has)
        => [.. sources.Select(s => One(s, map, spec, has))];

    static TypePlan One(Source src, GdlNameMap map, Func<string, string, JsonObject?> defaultSpec, Func<string, bool> has)
    {
        var notes = new List<string>();
        if (src.Part is not { } part) return new(src, "unread", null, null, null, src.Problem, null, [], [], [], notes);
        var kind = GdlSubtypes.Kind(part);
        var subtype = GdlSubtypes.Name(part);
        var (formulas, values) = GdlFormulas.Read(part);
        var (lapinParams, leftOut) = Params(part, formulas, values);
        TypePlan Not(string why, string? size = null) => new(src, kind, subtype, null, null, why, size, lapinParams, formulas, leftOut, notes);
        double? L(string group, string field) => map.Number(part, group, field);
        switch (kind)
        {
            case "door" or "window":
            {
                var (w, h) = (L("joinery", "width"), L("joinery", "height"));
                if (w is not > 0 || h is not > 0) return Not("its width or height is not among its parameters (the name map)");
                if (!has("architecture.createJoineryType") || defaultSpec(kind, part.Name) is not { } spec) return Not("this edition has no doors and windows");
                var door = kind == "door";
                spec["width"] = Math.Round(w.Value, 6);
                spec["height"] = Math.Round(h.Value, 6);
                if (spec["frame"] is JsonObject frame)
                {
                    if (L("joinery", "frameWidth") is > 0 and var fw) frame["width"] = Math.Round(fw, 6);
                    if (L("joinery", "frameDepth") is > 0 and var fd) frame["depth"] = Math.Round(fd, 6);
                }
                if (spec["sash"] is JsonObject sash)
                {
                    if (L("joinery", "sashWidth") is > 0 and var sw) sash["width"] = Math.Round(sw, 6);
                    if (L("joinery", "sashDepth") is > 0 and var sd) sash["depth"] = Math.Round(sd, 6);
                    if (L("joinery", "leafThickness") is > 0 and var lt) sash["leafThickness"] = Math.Round(lt, 6);
                    if (L("joinery", "glassThickness") is > 0 and var gt && gt < 0.08) sash["glassThickness"] = Math.Round(gt, 6);
                }
                // How it opens: the user's rules first, then Graphisoft's opening types as the live receive reads them (decision 973).
                var operation = map.Operation(part, door)?.Operation;
                var gdl = new JsonObject();
                void Put(string key, string field) { if (map.Read(part, "joinery", field)?.Value is { } v) gdl[key] = v.DeepClone(); }
                Put(door ? "gs_leaf_optype" : "gs_optype_01", door ? "doorOperation" : "windowOperation");
                Put("ac_OpeningSide", "hand");
                Put(door ? "gs_handle_type" : "gs_window_handle", door ? "doorHandle" : "windowHandle");
                operation ??= ArchicadGdl.Operation(gdl, door);
                if (operation == null) notes.Add(door ? "Its leaf's opening is not said by its parameters: Lapin's side-hung leaf." : "Its sash's opening is not said by its parameters: Lapin's tilt-and-turn sash.");
                operation ??= door ? "swing-left" : "tilt-turn-left";
                spec["columns"] = new JsonArray(1.0);
                spec["rows"] = new JsonArray(1.0);
                spec["panels"] = new JsonArray(new JsonObject { ["col"] = 0, ["row"] = 0, ["operation"] = operation });
                spec.Remove("mullions");
                spec.Remove("transoms");
                if (ArchicadGdl.Handle(gdl, door) == false) spec["hardware"] = new JsonObject { ["handle"] = "none" };
                return new(src, kind, subtype, "architecture.createJoineryType", new JsonObject { ["spec"] = spec }, null, $"{Mm(w.Value)} × {Mm(h.Value)}", lapinParams, formulas, leftOut, notes);
            }
            case "column" or "beam":
            {
                var command = kind == "column" ? "structure.createColumnType" : "structure.createBeamType";
                if (!has(command)) return Not("this edition has no columns and beams");
                JsonNode section;
                string size;
                if (map.Text(part, kind, "profile") is { } profile)
                {
                    section = profile;
                    size = profile;
                }
                else if (kind == "column" && L("column", "diameter") is > 0 and var d) { section = new JsonObject { ["kind"] = "circle", ["diameter"] = Math.Round(d, 6) }; size = $"Ø {Mm(d)}"; }
                else if ((kind == "column" ? L("column", "width") : L("beam", "width")) is > 0 and var sw2 && (kind == "column" ? L("column", "depth") : L("beam", "depth")) is > 0 and var sd2)
                {
                    section = new JsonObject { ["kind"] = "rectangle", ["width"] = Math.Round(sw2, 6), ["depth"] = Math.Round(sd2, 6) };
                    size = $"{Mm(sw2)} × {Mm(sd2)}";
                }
                else return Not("its section is not among its parameters (the name map: a profile, or width and depth)");
                var args = new JsonObject { ["name"] = part.Name, ["section"] = section, ["params"] = lapinParams.DeepClone() };
                if (kind == "column" && L("column", "height") is > 0 and var ch) args["height"] = Math.Round(ch, 6);
                return new(src, kind, subtype, command, args, null, size, lapinParams, formulas, leftOut, notes);
            }
            case "object":
            {
                var (ow, od, oh) = (L("object", "width"), L("object", "depth"), L("object", "height"));
                var size = ow is > 0 && od is > 0 ? $"{Mm(ow.Value)} × {Mm(od.Value)}" + (oh is > 0 ? $" × {Mm(oh.Value)}" : "") : null;
                return Not("an object's body is made by its GDL 3D script, which Lapin does not run: its elements come in with Archicad's bodies when received from Archicad or by IFC", size);
            }
            case "macro": return Not("a macro, called by other library parts, not placed itself");
            case "annotation": return Not("a 2D annotation (a label, a marker, a symbol), not a model element's type");
            case "skylight": return Not("Lapin has no skylight type yet");
            case "component": return Not($"a part of another element ({subtype}): it comes with its element");
            default: return Not($"a subtype Lapin makes no type of ({subtype ?? "unknown"})");
        }
    }

    /// <summary>
    /// The part's parameters as a Lapin type's: the visible ones of kinds Lapin holds, and every one a carried formula reads; each checked
    /// as Lapin checks a type's parameters (one refused is left out). What stays out is counted by why.
    /// </summary>
    public static (JsonArray Params, JsonObject LeftOut) Params(GdlPart part, List<GdlFormula> formulas, Dictionary<string, List<string>> values)
    {
        var byName = formulas.Where(f => f.Lapin != null).ToDictionary(f => f.Parameter, f => f.Lapin!, StringComparer.OrdinalIgnoreCase);
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int hidden = 0, attributes = 0, arrays = 0, dictionaries = 0, refused = 0;
        foreach (var p in part.Parameters)
        {
            if (p.Type is "Title" or "Separator") continue;
            if (p.Type == "Dictionary") { dictionaries++; continue; }
            if (p.IsArray) { arrays++; continue; }
            if (Attributes.Contains(p.Type)) { attributes++; continue; }
            if (p.Hidden) { hidden++; continue; }
            wanted.Add(p.Name);
        }
        // What a carried formula reads comes too, hidden or not (its value read from the type).
        var more = true;
        while (more)
        {
            more = false;
            foreach (var n in wanted.ToList())
                if (byName.TryGetValue(n, out var f))
                    foreach (var p in part.Parameters)
                        if (!p.IsArray && p.Type is not ("Title" or "Separator" or "Dictionary") && !wanted.Contains(p.Name) && Reads(f, p.Name))
                        {
                            wanted.Add(p.Name);
                            if (p.Hidden) hidden--; else if (Attributes.Contains(p.Type)) attributes--;
                            more = true;
                        }
        }
        var o = new JsonArray();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in part.Parameters)
        {
            if (!wanted.Contains(p.Name) || !seen.Add(p.Name)) continue;
            JsonObject entry;
            var v = p.Value as JsonValue;
            switch (p.Type)
            {
                case "Boolean": entry = new() { ["kind"] = "bool", ["value"] = v != null && v.TryGetValue<bool>(out var b) && b }; break;
                case "String":
                {
                    var text = v != null && v.TryGetValue<string>(out var s) ? s : "";
                    if (values.TryGetValue(p.Name, out var options) && (options.Contains(text) || text.Length == 0))
                        entry = new() { ["kind"] = "choice", ["value"] = text.Length == 0 ? options[0] : text, ["options"] = new JsonArray([.. options.Select(x => (JsonNode)x)]) };
                    else entry = new() { ["kind"] = "text", ["value"] = text };
                    break;
                }
                case "Length":
                {
                    var n = Number(v);
                    entry = new() { ["kind"] = n >= 0 ? "length" : "number", ["value"] = n };
                    break;
                }
                case "Angle": entry = new() { ["kind"] = "angle", ["value"] = Number(v) }; break;
                default: entry = new() { ["kind"] = "number", ["value"] = Number(v) }; break;
            }
            entry["name"] = p.Name;
            if (byName.TryGetValue(p.Name, out var formula))
            {
                entry[ParamFormulas.Key] = formula;
                entry.Remove("value");
            }
            try { Lapin.Platform.Params.ParseList(new JsonArray(entry.DeepClone()), "IfcBuildingElementProxyType"); }
            catch (CommandException)
            {
                // A formula Lapin does not take: the value instead (kept in the note's place: the report says the formula's why).
                if (entry.ContainsKey(ParamFormulas.Key))
                {
                    entry.Remove(ParamFormulas.Key);
                    entry["value"] = p.Type switch { "Boolean" => v != null && v.TryGetValue<bool>(out var bb) && bb, "String" => (JsonNode?)(v?.ToString() ?? ""), _ => Number(v) };
                    try { Lapin.Platform.Params.ParseList(new JsonArray(entry.DeepClone()), "IfcBuildingElementProxyType"); }
                    catch (CommandException) { refused++; continue; }
                }
                else { refused++; continue; }
            }
            o.Add((JsonNode)entry);
        }
        var left = new JsonObject { ["hidden"] = Math.Max(0, hidden), ["attributes"] = Math.Max(0, attributes), ["arrays"] = arrays, ["dictionaries"] = dictionaries, ["refused"] = refused };
        return (o, left);
    }

    static double Number(JsonValue? v) => v == null ? 0 : v.TryGetValue<double>(out var d) && double.IsFinite(d) ? d : v.TryGetValue<int>(out var i) ? i : 0;

    /// <summary>Whether a Lapin formula reads a name (a whole word).</summary>
    static bool Reads(string formula, string name)
    {
        var i = 0;
        while ((i = formula.IndexOf(name, i, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var before = i == 0 || !(char.IsLetterOrDigit(formula[i - 1]) || formula[i - 1] is '_' or '.' or '"');
            var j = i + name.Length;
            var after = j >= formula.Length || !(char.IsLetterOrDigit(formula[j]) || formula[j] is '_' or '.' or '"');
            if (before && after) return true;
            i = j;
        }
        return false;
    }

    /// <summary>The report of the parts read: per part what it is, what it becomes (or why not), its parameters and formulas.</summary>
    public static JsonObject Report(List<TypePlan> plans)
    {
        var parts = new JsonArray();
        foreach (var p in plans)
        {
            var part = p.Source.Part;
            var o = new JsonObject
            {
                ["file"] = p.Source.File, ["name"] = part?.Name ?? Path.GetFileNameWithoutExtension(p.Source.File), ["kind"] = p.Kind, ["subtype"] = p.Subtype,
                ["makes"] = p.Command != null, ["why"] = p.Why, ["size"] = p.Size,
            };
            if (part != null)
            {
                o["guid"] = part.MainGuid.ToString().ToUpperInvariant();
                o["version"] = part.Version;
                o["placeable"] = part.Placeable;
                o["parameters"] = part.Parameters.Count(x => x.Type is not ("Title" or "Separator"));
                o["carried"] = p.Params.Count;
                o["leftOut"] = p.LeftOut.DeepClone();
                o["formulas"] = new JsonArray([.. p.Formulas.Select(f => (JsonNode)new JsonObject
                {
                    ["parameter"] = f.Parameter, ["gdl"] = f.Gdl.Length > 400 ? f.Gdl[..400] + "…" : f.Gdl, ["lapin"] = f.Lapin, ["why"] = f.Why, ["script"] = f.Script,
                })]);
                o["translated"] = p.Formulas.Count(f => f.Lapin != null && p.Params.OfType<JsonObject>().Any(x => (string?)x["name"] == f.Parameter && x[ParamFormulas.Key] != null));
                o["scripts"] = new JsonObject([.. part.Scripts.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value.Split('\n').Length))]);
                o["params"] = new JsonArray([.. p.Params.OfType<JsonObject>().Take(400).Select(x =>
                {
                    var gp = part.Parameter((string)x["name"]!);
                    return (JsonNode)new JsonObject
                    {
                        ["name"] = (string?)x["name"], ["description"] = gp?.Description, ["type"] = gp?.Type, ["kind"] = (string?)x["kind"],
                        ["value"] = x["value"]?.DeepClone(), ["formula"] = (string?)x[ParamFormulas.Key],
                    };
                })]);
                if (part.Author != null) o["author"] = part.Author;
                if (part.License != null) o["license"] = part.License + (part.LicenseVersion is { } lv ? " " + lv : "");
                if (part.Comment != null) o["comment"] = part.Comment.Length > 300 ? part.Comment[..300] + "…" : part.Comment;
                if (part.Preview is { Length: > 0 and < 256 * 1024 } png && part.PreviewMime is { Length: > 0 } mime && mime.StartsWith("image/", StringComparison.Ordinal))
                    o["preview"] = $"data:{mime};base64,{Convert.ToBase64String(png)}";
            }
            if (p.Notes.Count > 0) o["notes"] = new JsonArray([.. p.Notes.Select(n => (JsonNode)n)]);
            parts.Add((JsonNode)o);
        }
        return new JsonObject { ["parts"] = parts, ["files"] = plans.Count, ["makes"] = plans.Count(p => p.Command != null) };
    }

    /// <summary>
    /// The parts' types made in the project (<paramref name="only"/>: by part name; null, every one Lapin can make), each by its module's
    /// own command in this one step, with its parameters and formulas and the part it came from (<c>archicadPart</c>: name, GUIDs, subtype,
    /// the formulas left as GDL): the types made (name, kind, id) and the parts skipped with why (a profile Lapin's catalogue lacks).
    /// </summary>
    public static (JsonArray Made, JsonArray Skipped) Load(ICommandContext ctx, List<TypePlan> plans, IReadOnlyCollection<string>? only)
    {
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Types cannot be made here.");
        var made = new JsonArray();
        var skipped = new JsonArray();
        foreach (var p in plans.Where(p => p.Command != null && (only == null || only.Contains(p.Source.Part!.Name))))
        {
            var part = p.Source.Part!;
            var command = catalog.Command(p.Command!) ?? throw new CommandException(p.Kind is "door" or "window" ? "This edition has no doors and windows." : "This edition has no columns and beams.");
            JsonObject? result;
            try { result = command.Handler(ctx, (JsonObject)p.Args!.DeepClone()) as JsonObject; }
            catch (CommandException) when (p.Kind is "column" or "beam" && p.Args!["section"] is JsonValue)
            {
                // A profile Lapin's catalogue does not have (read before anything is made): said, the others made.
                skipped.Add((JsonNode)new JsonObject { ["name"] = part.Name, ["why"] = $"its profile „{(string?)p.Args!["section"]}” is not in Lapin's section catalogue" });
                continue;
            }
            if ((string?)result?["id"] is not { } id || ctx.Model.Get(id) is not { } type) continue;
            if (p.Kind is "door" or "window" && p.Params.Count > 0)
                NewTypeArgs.Apply(ctx, type, (null, Lapin.Platform.Params.ParseList(p.Params.DeepClone(), type.Class)));
            var now = ctx.Model.Get(id)!;
            var attrs = now.CloneAttrs();
            attrs["archicadPart"] = new JsonObject
            {
                ["name"] = part.Name, ["guid"] = part.MainGuid.ToString().ToUpperInvariant(), ["revision"] = part.RevisionGuid.ToString().ToUpperInvariant(), ["subtype"] = p.Subtype,
                ["gdl"] = new JsonArray([.. p.Formulas.Where(f => f.Lapin == null).Select(f => (JsonNode)new JsonObject { ["parameter"] = f.Parameter, ["gdl"] = f.Gdl, ["why"] = f.Why })]),
            };
            ctx.Replace(now.With(attrs: attrs));
            made.Add((JsonNode)new JsonObject { ["name"] = part.Name, ["kind"] = p.Kind, ["id"] = id });
        }
        if (made.Count == 0)
            throw new CommandException(skipped.Count > 0 ? $"Nothing was made: {string.Join("; ", skipped.OfType<JsonObject>().Select(x => $"{(string?)x["name"]}: {(string?)x["why"]}"))}." : "Nothing among these library parts can be made a Lapin type.");
        return (made, skipped);
    }
}
