using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// The Parts editor window's way back into the project (docs/plan-parts-editor-window.md §5, decisions 5301–5302, stage P1): a part
/// edited in a part document of its own is loaded into the project by its file's text. <c>studio.partState</c> says what the project's
/// copy is now (its hash, to tell whether it changed while the window was open); <c>studio.loadPart</c> puts the part in, one undo step
/// of the project, updating the part in place (its placed parts rebuilt, ids and GlobalIds kept) or adding it as a new part.
/// </summary>
public static class PartLoad
{
    /// <summary>The hash a part document keeps of the definition it came from (its <c>base</c>): SHA-256 of the definition's canonical JSON, lowercase hex.</summary>
    public static string Hash(JsonObject? def) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(CanonicalJson.Text(def))));

    /// <summary>{id} → {exists: false} or {exists: true, name, hash, uses}: the project's part as it stands now.</summary>
    static JsonNode State(IQueryContext q, JsonObject a)
    {
        if (q.Model.Get((string?)a["id"] ?? "") is not { Class: Parts.TypeClass } e || Parts.DefOf(e) is not { } def) return new JsonObject { ["exists"] = false };
        return new JsonObject { ["exists"] = true, ["name"] = e.Name, ["hash"] = Hash(def), ["uses"] = Parts.Uses(q.Model, e) };
    }

    /// <summary>
    /// {text, typeId?, asNew?} → {id, name, updated, added, hash}: the part file's part loaded. With <c>typeId</c> naming a part of the
    /// project (and not <c>asNew</c>): that part's definition and name replaced, as a library update in place does (its placed parts
    /// rebuilt, their ids and GlobalIds kept; the name kept when another part has it). Otherwise a new part, named freely („Name (2)”
    /// when the name is taken). No choice between versions is made here: the caller compares hashes first (<c>studio.partState</c>).
    /// </summary>
    static JsonNode? Load(ICommandContext ctx, JsonObject a)
    {
        var text = (string?)a["text"] ?? throw new CommandException("The part's file text is missing.");
        JsonObject file;
        try { file = LibraryFile.Read(text, LibraryFile.Of(Parts.FileFormat), Families.FileFormat).Root; }
        catch (CommandException e) when (!e.Message.Contains("newer", StringComparison.Ordinal)) { throw new CommandException("That is not a part file (.lapinpart or .lapinfamily)."); }
        var name = ((string?)file["name"])?.Trim() is { Length: > 0 } n ? n : "Part";
        var def = Parts.Sketched(Parts.Check(file["def"]));
        var asNew = a["asNew"] is JsonValue nv && nv.TryGetValue<bool>(out var b) && b;
        var taken = ctx.Model.OfClass(Parts.TypeClass).ToList();
        if (!asNew && ctx.Model.Get((string?)a["typeId"] ?? "") is { Class: Parts.TypeClass } mine && Parts.DefOf(mine) != null)
        {
            var free = !taken.Any(e => e.Id != mine.Id && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
            Parts.Update(ctx, new JsonObject { ["def"] = def, ["name"] = free ? name : null }, mine);
            var now = ctx.Model.Get(mine.Id)!;
            return new JsonObject { ["id"] = mine.Id, ["name"] = now.Name, ["updated"] = Parts.Uses(ctx.Model, now), ["added"] = false, ["hash"] = Hash(Parts.DefOf(now)) };
        }
        var names = taken.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = new Entity(ctx.NewId(), Parts.TypeClass, names.Contains(name) ? LibraryMerge.FreeName(names.Contains, name) : name, new JsonObject { ["def"] = def });
        ctx.Add(added);
        return new JsonObject { ["id"] = added.Id, ["name"] = added.Name, ["updated"] = 0, ["added"] = true, ["hash"] = Hash(def) };
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("partState", State);
        r.Command("loadPart", "Load part into project", Load);
    }
}
