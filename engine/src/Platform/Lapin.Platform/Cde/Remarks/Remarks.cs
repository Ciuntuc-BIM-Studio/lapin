using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform.Cde.Remarks;

/// <summary>
/// Remarks on the model (docs/plan-cde.md, stage 2): BCF topics kept in the
/// project as <c>LapinRemark</c> entities (resources, never exported to IFC),
/// each with its comments and viewpoints. A remark's entity id is its topic
/// GUID in IFC's 22-character form, so the same topic read again from a BCF
/// file (BIMcollab, Solibri, Revit) finds its remark and updates it, and a
/// remark written out carries the GUID it was born with. The snapshots stay
/// on the entity but out of the interface's node (<see cref="Strip"/>): the
/// list asks for one when it shows it.
/// </summary>
public static class Remarks
{
    public const string Class = "LapinRemark";

    /// <summary>The statuses, types and priorities Lapin proposes (BCF leaves them free; a file's own are kept as they come).</summary>
    public static readonly string[] Statuses = ["Open", "In progress", "Resolved", "Closed"];
    public static readonly string[] Types = ["Issue", "Clash", "Request", "Remark", "Question"];
    public static readonly string[] Priorities = ["Low", "Normal", "High", "Critical"];

    /// <summary>A person a remark can be assigned to (forum topic 500): a name, an e-mail address, a role; BCF knows them by their id, the address when there is one.</summary>
    public sealed record Person(string Name, string? Email = null, string? Role = null)
    {
        public string Id => Email is { Length: > 0 } e ? e : Name;
        public JsonObject ToJson() => new() { ["name"] = Name, ["email"] = Email, ["role"] = Role, ["id"] = Id };

        public static Person? From(JsonNode? n)
        {
            if (n is not JsonObject o) return null;
            string? T(string k) => ((string?)o[k])?.Trim() is { Length: > 0 } v ? v : null;
            var email = T("email");
            return (T("name") ?? email) is { } name ? new(name, email, T("role")) : null;
        }

        public bool Is(string who) => string.Equals(Id, who, StringComparison.OrdinalIgnoreCase) || string.Equals(Name, who, StringComparison.OrdinalIgnoreCase)
            || (Email != null && string.Equals(Email, who, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The project's remark lists (forum topic 500): the types, statuses and priorities offered (Lapin's when the project has none of
    /// its own), the labels and stages, and the people remarks are assigned to. Kept on the project as <see cref="ListsKey"/>; a project
    /// without them offers what it always did, so none needs an upgrade.
    /// </summary>
    public sealed record Lists(IReadOnlyList<string> Types, IReadOnlyList<string> Statuses, IReadOnlyList<string> Priorities, IReadOnlyList<string> Labels,
        IReadOnlyList<string> Stages, IReadOnlyList<Person> People)
    {
        public JsonObject ToJson()
        {
            static JsonArray A(IEnumerable<string> v) => new([.. v.Select(x => (JsonNode)x)]);
            return new() { ["types"] = A(Types), ["statuses"] = A(Statuses), ["priorities"] = A(Priorities), ["labels"] = A(Labels), ["stages"] = A(Stages),
                ["people"] = new JsonArray([.. People.Select(p => (JsonNode)p.ToJson())]) };
        }
    }

    public const string ListsKey = "remarkLists";

    /// <summary>Text values trimmed, each once (ignoring case), none empty, in their order.</summary>
    static List<string> Clean(IEnumerable<string?> values) => [.. values.Select(v => v?.Trim()).OfType<string>().Where(v => v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];

    public static Lists ListsOf(IModelView m)
    {
        var o = Spatial.Project(m)?.Attrs[ListsKey] as JsonObject;
        List<string> L(string key, IReadOnlyList<string> fallback) => Clean(Bcf.Strings(o?[key])) is { Count: > 0 } own ? own : [.. fallback];
        var people = new List<Person>();
        foreach (var p in (o?["people"] as JsonArray ?? []).Select(Person.From).OfType<Person>())
            if (!people.Any(x => x.Is(p.Id))) people.Add(p);
        return new(L("types", Types), L("statuses", Statuses), L("priorities", Priorities), L("labels", []), L("stages", []), people);
    }

    static void WriteLists(IEdit edit, Lists lists)
    {
        var project = Spatial.Project(edit.Model) ?? throw new CommandException("The model has no project.");
        var attrs = project.CloneAttrs();
        var o = lists.ToJson();
        foreach (var p in (JsonArray)o["people"]!) ((JsonObject)p!).Remove("id");
        attrs[ListsKey] = o;
        edit.Replace(project.With(attrs: attrs));
    }

    /// <summary>The lists a BCF file carries (forum topic 500): the project's, with what the topics use (so a 2.1 file is valid against its own schema).</summary>
    public static BcfExtensions ExtensionsOf(Lists lists, IReadOnlyList<BcfTopic> topics) => new(
        Clean([.. lists.Types, .. topics.Select(t => t.Type)]), Clean([.. lists.Statuses, .. topics.Select(t => t.Status)]),
        Clean([.. lists.Priorities, .. topics.Select(t => t.Priority)]), Clean([.. lists.Labels, .. topics.SelectMany(t => t.Labels)]),
        Clean([.. lists.People.Select(p => p.Id), .. topics.SelectMany(t => new[] { t.AssignedTo, t.CreationAuthor, t.ModifiedAuthor }.Concat(t.Comments.SelectMany(c => new[] { c.Author, c.ModifiedAuthor })))]),
        Clean([.. lists.Stages, .. topics.Select(t => t.Stage)]));

    /// <summary>
    /// The project's lists with a file's added (forum topic 500): its new values after the project's, its users not known by their id,
    /// name or e-mail as new people (an address as their e-mail too). Null when nothing is new.
    /// </summary>
    public static Lists? Merged(Lists lists, BcfExtensions x)
    {
        var changed = false;
        List<string> M(IReadOnlyList<string> mine, IReadOnlyList<string> theirs)
        {
            var o = mine.ToList();
            foreach (var v in Clean(theirs)) if (!o.Contains(v, StringComparer.OrdinalIgnoreCase)) { o.Add(v); changed = true; }
            return o;
        }
        var people = lists.People.ToList();
        foreach (var u in Clean(x.Users))
            if (!people.Any(p => p.Is(u))) { people.Add(new Person(u, u.Contains('@') ? u : null)); changed = true; }
        var merged = new Lists(M(lists.Types, x.Types), M(lists.Statuses, x.Statuses), M(lists.Priorities, x.Priorities), M(lists.Labels, x.Labels), M(lists.Stages, x.Stages), people);
        return changed ? merged : null;
    }

    /// <summary>A remark is open unless closed (a resolved one still waits for whoever raised it).</summary>
    public static bool IsOpen(string? status) => !string.Equals(status, "Closed", StringComparison.OrdinalIgnoreCase);

    /// <summary>The entity id of a topic: its GUID as an IFC GlobalId (22 characters), both ways.</summary>
    public static string IdOf(Guid guid) => GlobalId.FromGuid(guid);
    public static Guid GuidOf(Entity e) => Bcf.ParseGuid(e.Str("guid")) ?? (GlobalId.IsValid(e.Id) ? GlobalId.ToGuid(e.Id) : Guid.NewGuid());

    public static BcfTopic Read(Entity e) => BcfTopic.From(GuidOf(e), e.Name, e.Attrs);

    public static Entity ToEntity(BcfTopic t) => new(IdOf(t.Guid), Class, t.Title, t.ToJson());

    public static List<BcfTopic> All(IModelView m) => m.OfClass(Class).Select(Read).ToList();

    /// <summary>What the interface's node keeps of a remark: everything but the snapshots (a PNG each; asked for by remarks.snapshot).</summary>
    public static void Strip(Entity e, JsonObject props)
    {
        if (e.Class != Class || props["viewpoints"] is not JsonArray vps) return;
        foreach (var vp in vps.OfType<JsonObject>()) vp.Remove("snapshot");
    }

    static Entity Require(IModelView m, string? id) => m.Get(id ?? "") is { Class: Class } e ? e : throw new CommandException("There is no such remark.");

    static string Author(JsonObject a) => ((string?)a["author"])?.Trim() is { Length: > 0 } s ? s : "Lapin";

    /// <summary>The topic's fields a command may set, applied over <paramref name="t"/>; null leaves a field, an empty string clears it.</summary>
    static BcfTopic Apply(BcfTopic t, JsonObject a)
    {
        string? Field(string key, string? current) => a.ContainsKey(key) ? ((string?)a[key])?.Trim() is { Length: > 0 } s ? s : null : current;
        return t with
        {
            Title = ((string?)a["title"])?.Trim() is { Length: > 0 } title ? title : t.Title,
            Description = Field("description", t.Description),
            Type = Field("type", t.Type),
            Status = Field("status", t.Status),
            Priority = Field("priority", t.Priority),
            AssignedTo = Field("assignedTo", t.AssignedTo),
            DueDate = Field("dueDate", t.DueDate),
            Stage = Field("stage", t.Stage),
            Labels = a.ContainsKey("labels") ? Bcf.Strings(a["labels"]) : t.Labels,
            // All the links (referenceLinks), or only the documents the remark is tied to (documents: its lapin-document: links, the others kept).
            ReferenceLinks = a.ContainsKey("documents")
                ? Bcf.WithDocuments(a.ContainsKey("referenceLinks") ? Bcf.Strings(a["referenceLinks"]) : t.Links, Bcf.Strings(a["documents"]))
                : a.ContainsKey("referenceLinks") ? Bcf.Strings(a["referenceLinks"]) : t.ReferenceLinks,
        };
    }

    /// <summary>One document a remark can be tied to: a sheet, a written document or the model, with its container name (what an issue submits).</summary>
    public sealed record DocumentChoice(string Kind, string Id, string Label, string Document)
    {
        public JsonObject ToJson() => new() { ["kind"] = Kind, ["id"] = Id, ["label"] = Label, ["document"] = Document };
    }

    /// <summary>
    /// The project's documents as an issue names them (<see cref="Cde.Names"/>: through the edition's naming hook): each sheet, each
    /// written document, and the model. The name is what <c>remote.submitIssue</c> sends in <c>documents</c>, so a remark tied to it
    /// stops the submission of a revision of that document while it is open.
    /// </summary>
    public static List<DocumentChoice> DocumentChoices(IModelView m)
    {
        var naming = Cde.Naming(m);
        var o = new List<DocumentChoice>();
        foreach (var sheet in m.OfClass(Sheets.Class))
            o.Add(new("sheet", sheet.Id, $"{sheet.Str("number")} {sheet.Name}".Trim(), naming.For(m, sheet)));
        foreach (var doc in Documents.Documents.All(m))
            o.Add(new("document", doc.Id, doc.Name, Cde.DocumentName(m, naming, doc)));
        o.Add(new("model", "model", "The model (IFC)", naming.ForModel()));
        return o;
    }

    /// <summary>
    /// The documents a remark made on a sheet or a view is tied to: the sheet's; a view's, the sheets it is placed on (none when it is on
    /// no sheet). A document or the model by its id too.
    /// </summary>
    public static List<string> DocumentsAt(IModelView m, string? sheetId, string? viewId)
    {
        var o = new List<string>();
        var naming = Cde.Naming(m);
        if (sheetId is { Length: > 0 })
        {
            if (m.Get(sheetId) is { Class: Sheets.Class } sheet) o.Add(naming.For(m, sheet));
            else if (m.Get(sheetId) is { Class: Documents.Documents.Class } doc) o.Add(Cde.DocumentName(m, naming, doc));
        }
        if (viewId is { Length: > 0 })
            foreach (var sheet in m.OfClass(Sheets.Class))
                if (Sheets.Viewports(sheet).Any(v => v.ViewId == viewId)) o.Add(naming.For(m, sheet));
        return [.. o.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Remark", [], "#888888", Kind: "resource", Template: false));

        // A new remark: its fields, who makes it, and the viewpoint of the 3D view it was made from (camera, selection, planes, snapshot).
        r.Command("remarks.create", "New remark", (ctx, a) =>
        {
            var title = ((string?)a["title"])?.Trim();
            if (string.IsNullOrEmpty(title)) throw new CommandException("A remark has a title.");
            var now = Bcf.Now();
            var guid = Bcf.ParseGuid((string?)a["guid"]) ?? Guid.NewGuid();
            if (ctx.Model.Get(IdOf(guid)) != null) throw new CommandException("There is a remark with this GUID already.");
            var viewpoints = BcfViewpoint.From(a["viewpoint"]) is { } vp ? new List<BcfViewpoint> { vp } : [];
            var topic = Apply(new BcfTopic(guid, title, null, "Issue", "Open", "Normal", null, now, Author(a), null, null, null, null, null, [], [], viewpoints), a);
            // Made on a sheet (or on a view placed on sheets): tied to their documents, beside any the caller names.
            if (DocumentsAt(ctx.Model, (string?)a["sheetId"], (string?)a["viewId"]) is { Count: > 0 } at)
                topic = topic with { ReferenceLinks = Bcf.WithDocuments(topic.Links, [.. topic.Documents, .. at]) };
            ctx.Add(ToEntity(topic));
            return new JsonObject { ["id"] = IdOf(guid), ["guid"] = guid.ToString("D") };
        });

        // The fields changed (status, priority, who, when, labels, title, description): the remark says when and by whom.
        r.Command("remarks.update", "Edit remark", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            var t = Apply(Read(e), a) with { ModifiedDate = Bcf.Now(), ModifiedAuthor = Author(a) };
            ctx.Replace(ToEntity(t));
            return t.ToJson(withSnapshots: false);
        });

        // A comment on the remark; with a viewpoint of its own (the 3D view as it is), or pointing at one the remark has.
        r.Command("remarks.comment", "Comment", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            var text = ((string?)a["text"])?.Trim();
            if (string.IsNullOrEmpty(text)) throw new CommandException("A comment has a text.");
            var t = Read(e);
            var viewpoints = t.Viewpoints.ToList();
            Guid? vpGuid = Bcf.ParseGuid((string?)a["viewpointGuid"]);
            if (BcfViewpoint.From(a["viewpoint"]) is { } vp) { viewpoints.Add(vp); vpGuid = vp.Guid; }
            if (vpGuid is { } g && viewpoints.All(v => v.Guid != g)) vpGuid = null;
            var comment = new BcfComment(Guid.NewGuid(), Bcf.Now(), Author(a), text, vpGuid);
            ctx.Replace(ToEntity(t with { Comments = [.. t.Comments, comment], Viewpoints = viewpoints, ModifiedDate = comment.Date, ModifiedAuthor = comment.Author }));
            return comment.ToJson();
        });

        // A viewpoint added to the remark (the 3D view as it is now); `replace` puts it in the first one's place.
        r.Command("remarks.addViewpoint", "Remark viewpoint", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"]);
            var vp = BcfViewpoint.From(a["viewpoint"]) ?? throw new CommandException("The viewpoint is missing.");
            var t = Read(e);
            var viewpoints = t.Viewpoints.ToList();
            if (a["replace"] is JsonValue rv && rv.TryGetValue<bool>(out var replace) && replace && viewpoints.Count > 0)
            {
                // The comments that pointed at the old one follow it.
                var old = viewpoints[0].Guid;
                viewpoints[0] = vp;
                t = t with { Comments = t.Comments.Select(c => c.Viewpoint == old ? c with { Viewpoint = vp.Guid } : c).ToList() };
            }
            else viewpoints.Add(vp);
            ctx.Replace(ToEntity(t with { Viewpoints = viewpoints, ModifiedDate = Bcf.Now(), ModifiedAuthor = Author(a) }));
            return new JsonObject { ["guid"] = vp.Guid.ToString("D") };
        });

        r.Command("remarks.delete", "Delete remark", (ctx, a) =>
        {
            foreach (var id in (a["ids"] as JsonArray ?? new JsonArray((JsonNode?)(string?)a["id"])).Select(x => (string?)x).OfType<string>())
                ctx.Remove(Require(ctx.Model, id).Id);
            return null;
        });

        // The project's lists (forum topic 500), each given replaced: types, statuses, priorities (empty: Lapin's again), labels, stages, people ({name, email?, role?}).
        r.Command("remarks.setLists", "Remark lists", (ctx, a) =>
        {
            var was = ListsOf(ctx.Model);
            List<string> L(string key, IReadOnlyList<string> current) => a.ContainsKey(key) ? Clean(Bcf.Strings(a[key])) : [.. current];
            var people = was.People.ToList();
            if (a.ContainsKey("people"))
            {
                people = [];
                foreach (var p in (a["people"] as JsonArray ?? []).Select(Person.From).OfType<Person>())
                    if (!people.Any(x => x.Is(p.Id))) people.Add(p);
            }
            var lists = new Lists(L("types", was.Types), L("statuses", was.Statuses), L("priorities", was.Priorities), L("labels", was.Labels), L("stages", was.Stages), people);
            // Lapin's own lists are not stored: an empty one, or one equal to them, keeps the project as one without lists of its own would be.
            static List<string> Own(IReadOnlyList<string> v, string[] lapin) => v.SequenceEqual(lapin) ? [] : [.. v];
            WriteLists(ctx, lists with { Types = Own(lists.Types, Types), Statuses = Own(lists.Statuses, Statuses), Priorities = Own(lists.Priorities, Priorities) });
            return ListsOf(ctx.Model).ToJson();
        });

        // The remarks, each with its comments and viewpoints (without the snapshots), and the choices the interface offers (the project's lists).
        r.Query("remarks.list", (q, _) =>
        {
            var lists = ListsOf(q.Model);
            return new JsonObject
            {
                ["remarks"] = new JsonArray(All(q.Model).Select(t =>
                {
                    var o = t.ToJson(withSnapshots: false);
                    o["id"] = IdOf(t.Guid); o["title"] = t.Title; o["open"] = IsOpen(t.Status);
                    o["referenceLinks"] = new JsonArray([.. t.Links.Select(x => (JsonNode)x)]);
                    o["documents"] = new JsonArray([.. t.Documents.Select(x => (JsonNode)x)]);
                    return (JsonNode)o;
                }).ToArray()),
                ["statuses"] = new JsonArray(lists.Statuses.Select(s => (JsonNode)s).ToArray()),
                ["types"] = new JsonArray(lists.Types.Select(s => (JsonNode)s).ToArray()),
                ["priorities"] = new JsonArray(lists.Priorities.Select(s => (JsonNode)s).ToArray()),
                ["labels"] = new JsonArray(lists.Labels.Select(s => (JsonNode)s).ToArray()),
                ["stages"] = new JsonArray(lists.Stages.Select(s => (JsonNode)s).ToArray()),
                ["people"] = new JsonArray([.. lists.People.Select(p => (JsonNode)p.ToJson())]),
            };
        });

        // The documents a remark can be tied to (the project's sheets, written documents and the model, by the names an issue gives them),
        // and those a sheet or view in front would give a new remark.
        r.Query("remarks.documents", (q, a) => new JsonObject
        {
            ["documents"] = new JsonArray([.. DocumentChoices(q.Model).Select(d => (JsonNode)d.ToJson())]),
            ["at"] = new JsonArray([.. DocumentsAt(q.Model, (string?)a["sheetId"], (string?)a["viewId"]).Select(d => (JsonNode)d)]),
        });

        // One viewpoint's snapshot, as base64 PNG (null when it has none).
        r.Query("remarks.snapshot", (q, a) =>
        {
            var t = Read(Require(q.Model, (string?)a["id"]));
            var g = Bcf.ParseGuid((string?)a["guid"]);
            var vp = g is { } gg ? t.Viewpoints.FirstOrDefault(v => v.Guid == gg) : t.Viewpoints.FirstOrDefault();
            return new JsonObject { ["data"] = vp?.Snapshot is { Length: > 0 } png ? Convert.ToBase64String(png) : null };
        });
    }

    // ------------------------------------------------------------ BCF in and out

    /// <summary>What an import did: topics read, remarks added and updated, comments and viewpoints brought in.</summary>
    public sealed record ImportResult(int Topics, int Added, int Updated, int Comments, int Viewpoints, string Version)
    {
        public JsonObject ToJson() => new() { ["topics"] = Topics, ["added"] = Added, ["updated"] = Updated, ["comments"] = Comments, ["viewpoints"] = Viewpoints, ["version"] = Version };
    }

    /// <summary>
    /// The file's topics into the project: a topic whose GUID the project has
    /// updates that remark (the file's fields win; comments and viewpoints are
    /// merged by GUID, so what was answered here and not yet sent stays), the
    /// others are added. One undo step for the caller's edit.
    /// </summary>
    public static ImportResult Import(IEdit edit, BcfFile file)
    {
        int added = 0, updated = 0, comments = 0, viewpoints = 0;
        foreach (var t in file.Topics)
        {
            var existing = edit.Model.Get(IdOf(t.Guid));
            if (existing is { Class: Class })
            {
                var mine = Read(existing);
                var mergedComments = t.Comments.ToList();
                foreach (var c in mine.Comments) if (mergedComments.All(x => x.Guid != c.Guid)) mergedComments.Add(c);
                var mergedViewpoints = t.Viewpoints.ToList();
                foreach (var v in mine.Viewpoints) if (mergedViewpoints.All(x => x.Guid != v.Guid)) mergedViewpoints.Add(v);
                // A viewpoint the file sends without its snapshot keeps the one we had.
                for (var i = 0; i < mergedViewpoints.Count; i++)
                    if (mergedViewpoints[i].Snapshot == null && mine.Viewpoints.FirstOrDefault(v => v.Guid == mergedViewpoints[i].Guid)?.Snapshot is { } png) mergedViewpoints[i] = mergedViewpoints[i] with { Snapshot = png };
                edit.Replace(ToEntity(t with { Comments = mergedComments, Viewpoints = mergedViewpoints }));
                updated++;
            }
            else if (existing != null) continue;   // an element with this GUID, not a remark: left as it is
            else { edit.Add(ToEntity(t)); added++; }
            comments += t.Comments.Count;
            viewpoints += t.Viewpoints.Count;
        }
        // The file's lists (forum topic 500): their new values and people into the project's, in the same step.
        if (file.Extensions is { } x && Merged(ListsOf(edit.Model), x) is { } merged) WriteLists(edit, merged);
        return new ImportResult(file.Topics.Count, added, updated, comments, viewpoints, file.Version);
    }

    /// <summary>The remarks asked for (ids; else the open ones, else all) as a BCF file of the version asked (2.1 unless "3.0").</summary>
    public static BcfFile Export(IModelView m, JsonObject a)
    {
        var all = All(m);
        IEnumerable<BcfTopic> chosen = all;
        if (a["ids"] is JsonArray ids)
        {
            var wanted = ids.Select(x => (string?)x).OfType<string>().ToHashSet();
            chosen = all.Where(t => wanted.Contains(IdOf(t.Guid)));
        }
        else if (a["open"] is JsonValue ov && ov.TryGetValue<bool>(out var open) && open) chosen = all.Where(t => IsOpen(t.Status));
        var version = (string?)a["version"] == Bcf.Version30 ? Bcf.Version30 : Bcf.Version21;
        var topics = chosen.Select((t, i) => t.Index is null ? t with { Index = i } : t).ToList();
        // The project's lists travel with the file (forum topic 500): with none chosen, a file of the lists alone (the team for another project).
        return new BcfFile(version, topics, ExtensionsOf(ListsOf(m), topics));
    }
}
