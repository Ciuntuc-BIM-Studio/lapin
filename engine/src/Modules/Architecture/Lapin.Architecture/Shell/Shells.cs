using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// The shell in the architecture module (docs/plan-shell-volume.md, decisions 3668–3669, 3676; stages 1 and 2): kept as a
/// <c>LapinShell</c> resource (<see cref="ShellModel"/>), read by queries, changed by commands of one undo step each, and built
/// through the space layout's build (<see cref="LayoutBuild"/>), so its walls, floors and rooms are what that build makes and keep
/// their GlobalIds when built again.
/// <para>Until the knives and rooms (stages 3–4) each storey's footprint builds as one room: the layout's text the shell writes
/// (<see cref="LayoutText(ShellRead)"/>) gives each storey one space of blocks covering its footprint, so the footprint's sides are
/// shell walls, the storey gets its floor and the room inside them.</para>
/// </summary>
public static class Shells
{
    /// <summary>The layout name a shell's elements are built under (their <c>spaceLayout.layout</c>): its id, so a renamed shell keeps them.</summary>
    public static string LayoutName(string shellId) => "shell:" + shellId;

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(ShellModel.Class, "Shell", [], "#b98a5c", Kind: "resource", Template: false));

        // The project's shells: [{id, name}].
        r.Query("shells", (q, _) => new JsonObject
        {
            ["shells"] = new JsonArray([.. q.Model.OfClass(ShellModel.Class).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .Select(e => (JsonNode)new JsonObject { ["id"] = e.Id, ["name"] = e.Name })]),
        });

        // A shell read ({id} its own spec, or {id?, spec} a draft not applied): its storeys' footprints (rings, segments with their
        // facing and axis, as below or own, edits, terraces and cantilevers), the source's parameters, what its last build made of
        // each storey and side, and whether that build is up to date. Never fails on a bad spec: it says so in problems.
        r.Query("readShell", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"] ?? (string?)a["name"], required: a["spec"] == null);
            var spec = a["spec"] is JsonObject s ? s : null;
            return ToJson(ShellModel.Read(q.Model, q.Services, shell, spec), q.Model);
        });

        // The source solid before it is cut ({id} its own spec, or {id?, spec} a draft; decision 3785): built by the part's own code,
        // as triangles and edges, {ok, key, volume, bodies: [{positions, indices, edges, volume}], message?}. Edit mode's 3D view asks
        // for it only when readShell's bodyKey changes; scripts read its volume (Shell.body()).
        r.Query("shellBody", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"] ?? (string?)a["name"], required: a["spec"] == null);
            var spec = a["spec"] as JsonObject ?? ShellModel.SpecOf(shell!);
            try { return ShellBody.Json(ShellModel.Source(spec, q.Model, q.Services).Bodies); }
            catch (CommandException ex) { var o = ShellBody.Json([]); o["message"] = ex.Message; return o; }
        });

        // An edit made to a draft ({spec, id?, op}; ShellModel.Apply's ops): {spec, read}. Nothing in the model changes: edit mode
        // keeps its draft and applies it on leaving (architecture.applyShell).
        r.Query("shellOp", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"], required: false);
            var spec = a["spec"] as JsonObject ?? (shell != null ? ShellModel.SpecOf(shell) : throw new CommandException("Which shell?"));
            var op = a["op"] as JsonObject ?? throw new CommandException("Which edit? {op: push | outline | reset | values | source | rules, …}.");
            // {op: "follow"}: the walls moved by hand on free and offset knives taken into the draft (decision 3756).
            // {op: "follow", exact?}: exact keeps free knives where their walls were put (decision 3770).
            var next = (string?)op["op"] == "follow" && shell != null
                ? Follow(q.Model, q.Services, shell, spec, new JsonObject { ["exact"] = op["exact"]?.DeepClone() }).Spec
                : ShellModel.Apply(spec, op, ShellModel.Read(q.Model, q.Services, shell, spec), q.Model);
            return new JsonObject { ["spec"] = next, ["read"] = ToJson(ShellModel.Read(q.Model, q.Services, shell, next), q.Model) };
        });

        // A line's temporary dimensions ({id | spec, storeyId, knife | side}; decision 3848): to the nearest axis, knife or side on
        // each side of it, its own reference among them: {dims: [{to, kind, name, side, at, value, parent, locked}]}.
        r.Query("shellDims", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"] ?? (string?)a["name"], required: a["spec"] == null);
            var read = ShellModel.Read(q.Model, q.Services, shell, a["spec"] as JsonObject);
            var storeyId = (string?)a["storeyId"] ?? throw new CommandException("On which storey? storeyId.");
            return new JsonObject { ["dims"] = ShellDims.ToJson(ShellDims.Of(read, storeyId, (string?)a["knife"], (string?)a["side"])) };
        });

        // The space layout's text a shell makes ({id | spec}; stage 3, layout_from_shell): its axes, programme and each storey's
        // cells as a cut tree whose positions are the knives' references, the storeys it maps to the project's, the notebook's
        // values it names. {ok, text, storeys, inputs, message?}.
        r.Query("shellLayout", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"] ?? (string?)a["name"], required: a["spec"] == null);
            var read = ShellModel.Read(q.Model, q.Services, shell, a["spec"] as JsonObject);
            try
            {
                var t = ShellLayout.Text(read);
                return new JsonObject { ["ok"] = true, ["text"] = t.Text, ["storeys"] = t.Storeys, ["inputs"] = t.Inputs };
            }
            catch (CommandException ex) { return new JsonObject { ["ok"] = false, ["message"] = ex.Message }; }
        });

        // Adjust on a shell ({id, spec?, options?, north?}; ShellAdjust): the proposal, not applied: {ok, spec, adjust, knives}.
        // Only free knives and knives at an offset move; edit mode shows it and keeps it as its draft when accepted.
        r.Query("adjustShell", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"], required: a["spec"] == null);
            var spec = a["spec"] as JsonObject ?? ShellModel.SpecOf(shell!);
            var north = Json.Number(a["north"]) ?? Location.Base(q.Model).NorthAngle ?? 0;
            var r2 = ShellAdjust.Run(q.Model, q.Services, shell, spec, a["options"] as JsonObject, north);
            if (r2["spec"] is JsonObject next) r2["read"] = ToJson(ShellModel.Read(q.Model, q.Services, shell, next), q.Model);
            return r2;
        });

        // What of its shell an element was built for ({id}): {shell, name, storeyId, cell?, knife?, segment?}, or {} when none.
        // catalogue description: What of its shell an element was built for: {id} → {shell, name, storeyId, cell?, knife?, segment?}, or {} when none. Nothing changes.
        r.Query("shellElement", (q, a) => ElementOf(q.Model, q.Services, (string?)a["id"] ?? "") ?? new JsonObject());

        // A new shell ({name?, spec? | footprint?: [[x, y], …] | rectangle?: [x1, y1, x2, y2]}): from a spec, a footprint drawn in plan
        // (a part with one extrusion to the top storey), a rectangle (W × D parameters), else the project's grid's extent, else
        // 12 × 9 m. {id, name}.
        r.Command("createShell", "New shell", (ctx, a) =>
        {
            JsonObject spec;
            var top = ShellModel.TopOf(ctx.Model, 0);
            if (a["spec"] is JsonObject given) spec = ShellModel.Check(given, ctx.Model);
            else if (FootprintLoops(a["footprint"]) is { Count: > 0 } loops)
                spec = ShellModel.Check(new JsonObject { ["source"] = new JsonObject { ["def"] = ShellModel.DefFromOutline(loops, top) } }, ctx.Model);
            else
            {
                var (x1, y1, x2, y2) = a["rectangle"] is JsonArray { Count: 4 } rc
                    ? (Json.Number(rc[0]) ?? 0, Json.Number(rc[1]) ?? 0, Json.Number(rc[2]) ?? 12, Json.Number(rc[3]) ?? 9)
                    : GridExtent(ctx.Model) ?? (0, 0, 12, 9);
                if (!(x2 - x1 > 0.5) || !(y2 - y1 > 0.5)) throw new CommandException("A shell's rectangle is half a metre a side at least.");
                spec = ShellModel.Check(new JsonObject
                {
                    ["source"] = new JsonObject { ["def"] = ShellModel.DefRectangle(x2 - x1, y2 - y1, top), ["at"] = new JsonArray(x1, y1) },
                }, ctx.Model);
            }
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : NextName(ctx.Model);
            if (ctx.Model.OfClass(ShellModel.Class).Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"There is a shell called „{name}” already.");
            var e = new Entity(ctx.NewId(), ShellModel.Class, name, spec);
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id, ["name"] = name };
        });

        // One edit made to a shell, one undo step ({id, op}: ShellModel.Apply's ops); what scripts and the notebook use. {spec}.
        r.Command("editShell", "Edit shell", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            var op = a["op"] as JsonObject ?? throw new CommandException("Which edit?");
            var spec = ShellModel.SpecOf(shell);
            var next = ShellModel.Apply(spec, op, ShellModel.Read(ctx.Model, ctx.Services, shell, spec), ctx.Model);
            Write(ctx, shell, next, null);
            return new JsonObject { ["spec"] = next.DeepClone() };
        });

        // Edit mode left (decision 3676): the draft written and built, one undo step ({id, spec?, name?, build?: true}). Built through
        // the space layout's build with the same GlobalIds; nothing is rebuilt when what it builds from (the footprints, the storeys'
        // levels and heights, the rules) has not changed since the last build. {changed, built, counts, keptIds, warnings}.
        r.Command("applyShell", "Apply shell", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            // Elements the last build made and someone changed since (§2.6a): a wall only moved off its knife goes back into the
            // shell (decision 3756); one on an axis asks (axes: {tag: move | keep}); the rest asked first, as a notebook's cells ask
            // (Replace / Keep mine / Stop): conflict "ask" answers {conflict: [...], axes: [...]} and changes nothing.
            var conflict = (string?)a["conflict"] ?? "replace";
            // auto (edit mode's preview and Done, decision 3842): nothing asked; an older build's hand edits read once so it builds the same.
            if (conflict == "auto") (conflict, a) = Auto(shell, a);
            var given = a["spec"] is JsonObject s ? ShellModel.Check(s, ctx.Model) : ShellModel.SpecOf(shell);
            var willBuild = !(a["build"] is JsonValue wb && wb.TryGetValue<bool>(out var wbv) && !wbv);
            var plan = Follow(ctx.Model, ctx.Services, shell, given, a);
            if (conflict == "ask" && (plan.Edited.Count > 0 || plan.Unanswered.Count > 0 || plan.OffModule) && willBuild && (plan.Unanswered.Count > 0 || plan.OffModule || WouldBuild(ctx.Model, ctx.Services, shell, plan.Spec)))
                return new JsonObject { ["conflict"] = plan.Edited, ["axes"] = Moves(plan.Unanswered), ["follows"] = Moves(plan.Taken), ["offModule"] = plan.OffModule, ["changed"] = false, ["built"] = false };
            var spec = plan.Spec;
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n && n != shell.Name ? n : null;
            if (name != null && ctx.Model.OfClass(ShellModel.Class).Any(x => x.Id != shell.Id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"There is a shell called „{name}” already.");
            foreach (var mv in plan.AxisMoves) ShellFollow.MoveAxis(ctx, mv.Axis!, mv.Dir, mv.By);
            var changed = !JsonNode.DeepEquals(spec, ShellModel.SpecOf(shell)) || name != null || plan.AxisMoves.Count > 0;
            if (!JsonNode.DeepEquals(spec, ShellModel.SpecOf(shell)) || name != null) shell = Write(ctx, shell, spec, name);
            var o = new JsonObject { ["changed"] = changed, ["built"] = false, ["followed"] = Moves(plan.Taken), ["axesMoved"] = Moves(plan.AxisMoves) };
            if (!willBuild) return o;
            var built = Build(ctx, shell, force: false, keep: [.. (conflict == "keep" ? plan.Edited.Select(x => (string)x!["id"]!) : []), .. plan.Keep]);
            foreach (var (k, v) in built) if (k != "changed") o[k] = v?.DeepClone();
            return o;
        });

        // The shell built again whether or not it changed ({id, conflict?, axes?}): what Build in edit mode does.
        // catalogue description: A shell's elements built again from it, changed or not (the interface's Build goes through applyShell {build}): {id, conflict?: replace | keep | ask | auto}.
        r.Command("buildShell", "Build shell", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            var conflict = (string?)a["conflict"] ?? "replace";
            if (conflict == "auto") (conflict, a) = Auto(shell, a);
            var plan = Follow(ctx.Model, ctx.Services, shell, ShellModel.SpecOf(shell), a);
            if (conflict == "ask" && (plan.Edited.Count > 0 || plan.Unanswered.Count > 0 || plan.OffModule))
                return new JsonObject { ["conflict"] = plan.Edited, ["axes"] = Moves(plan.Unanswered), ["follows"] = Moves(plan.Taken), ["offModule"] = plan.OffModule, ["built"] = false };
            foreach (var mv in plan.AxisMoves) ShellFollow.MoveAxis(ctx, mv.Axis!, mv.Dir, mv.By);
            if (!JsonNode.DeepEquals(plan.Spec, ShellModel.SpecOf(shell))) shell = Write(ctx, shell, plan.Spec, null);
            var o = Build(ctx, shell, force: true, keep: [.. (conflict == "keep" ? plan.Edited.Select(x => (string)x!["id"]!) : []), .. plan.Keep]);
            o["followed"] = Moves(plan.Taken);
            o["axesMoved"] = Moves(plan.AxisMoves);
            return o;
        });

        // What the shell's last build made that was changed by hand since ({id}): [{id, class, name}] (the conflict question).
        // With what goes back into the shell by itself (follows: a free or offset knife's wall moved) and what asks (axes: a wall on an axis moved).
        r.Query("shellEdited", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"], required: true)!;
            var plan = Follow(q.Model, q.Services, shell, a["spec"] as JsonObject ?? ShellModel.SpecOf(shell), new JsonObject());
            return new JsonObject { ["edited"] = plan.Edited, ["follows"] = Moves(plan.Taken), ["axes"] = Moves(plan.Unanswered), ["offModule"] = plan.OffModule };
        });

        // The shell's body opened in the Parts editor (decision 3752): a source kept inside the shell becomes a project part, so the
        // editor's sketch, constraints and steps edit it as any part; the shell reads it live from then on. One undo step
        // ({id, spec?, name?}: spec, edit mode's draft, written with it). A source already a project part stays. {partId, made}.
        r.Command("shellSourceToPart", "Shell body to a part", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            var spec = a["spec"] is JsonObject s ? ShellModel.Check(s, ctx.Model) : ShellModel.SpecOf(shell);
            var source = spec["source"] as JsonObject ?? throw new CommandException("The shell has no source.");
            if ((string?)source["partId"] is { Length: > 0 } had)
            {
                if (!JsonNode.DeepEquals(spec, ShellModel.SpecOf(shell))) Write(ctx, shell, spec, null);
                return new JsonObject { ["partId"] = had, ["made"] = false };
            }
            var def = source["def"] as JsonObject ?? throw new CommandException("The shell's source is no part.");
            var create = (ctx.Services as ModuleCatalog)?.Command("studio.createPart") ?? throw new CommandException("The Parts editor is Studio's, not in this product.");
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"{shell.Name} body";
            var made = create.Handler(ctx, new JsonObject { ["name"] = name, ["def"] = def.DeepClone(), ["constrain"] = true });
            var partId = (string?)made?["id"] ?? throw new CommandException("The part was not made.");
            var next = (JsonObject)spec.DeepClone();
            var src = (JsonObject)source.DeepClone();
            src.Remove("def");
            src["partId"] = partId;
            next["source"] = src;
            Write(ctx, shell, ShellModel.Check(next, ctx.Model), null);
            return new JsonObject { ["partId"] = partId, ["made"] = true };
        });

        // Add storey above (decision 3885, ShellAddStorey): a storey made on top of the shell's highest (at its top, as high as it,
        // named `name`, else after the storey below's convention (StoreyNames: First floor over Ground floor, Etaj 2 over Etaj 1),
        // else as storey.create names one; a project storey already at that level is taken instead) and that storey's plan copied
        // up ({id, spec?, height?, name?, carry?: true}). With spec (edit mode's draft) the shell is not written: the draft comes back,
        // applied on Done with the rest (the storey is made inside the preview's held step, so Cancel takes it back). Without, the
        // shell is written (scripts). {storeyId, name, made, from, spec, read}.
        r.Command("shellAddStorey", "Add storey above", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            var draft = a["spec"] is JsonObject s ? ShellModel.Check(s, ctx.Model) : null;
            var spec = draft ?? ShellModel.SpecOf(shell);
            var read = ShellModel.Read(ctx.Model, ctx.Services, shell, spec);
            var top = read.Storeys.LastOrDefault()?.Storey ?? throw new CommandException("The shell reaches no storey: it has none to copy.");
            var height = Json.Number(a["height"]) is { } h ? h : top.Num("height", 3);
            var level = top.Num("elevation") + top.Num("height", 3);
            var there = Spatial.Storeys(ctx.Model).FirstOrDefault(x => x.Id != top.Id && Math.Abs(x.Num("elevation") - level) < 0.01);
            string storeyId;
            if (there != null) storeyId = there.Id;
            else
            {
                var create = (ctx.Services as ModuleCatalog)?.Command("storey.create") ?? throw new CommandException("Storeys cannot be made in this product.");
                // Named as given, else after the storey below's name (Ground floor → First floor, Etaj 1 → Etaj 2), else Level N.
                var name = ((string?)a["name"])?.Trim() is { Length: > 0 } given ? given : StoreyNames.Above(top.Name, Spatial.Storeys(ctx.Model).Select(x => x.Name));
                var args = new JsonObject { ["elevation"] = Math.Round(level, 6), ["height"] = height };
                if (name != null) args["name"] = name;
                storeyId = (string?)create.Handler(ctx, args)?["id"] ?? throw new CommandException("The storey was not made.");
            }
            // A body whose height the shell's own values set (not the project's top): raised to reach the new storey.
            if (!ShellModel.Read(ctx.Model, ctx.Services, shell, spec).Storeys.Any(x => x.Storey.Id == storeyId)
                && spec["source"]?["values"]?[ShellModel.TopParam] is JsonValue)
            {
                var z = Json.Number(spec["source"]!["z"]) ?? 0;
                var st = ctx.Model.Get(storeyId)!;
                spec = ShellModel.Apply(spec, new JsonObject { ["op"] = "values", ["values"] = new JsonObject { [ShellModel.TopParam] = Math.Round(st.Num("elevation") + st.Num("height", 3) - z, 6) } }, read, ctx.Model);
            }
            var carry = !(a["carry"] is JsonValue cv && cv.TryGetValue<bool>(out var cb) && !cb);
            var next = carry ? ShellAddStorey.Carry(spec, ctx.Model, ctx.Services, top.Id, storeyId) : spec;
            var after = ShellModel.Read(ctx.Model, ctx.Services, shell, next);
            if (after.Storeys.All(x => x.Storey.Id != storeyId)) throw new CommandException("The shell's body does not reach the new storey: make it taller (Edit body…).");
            if (draft == null) Write(ctx, shell, next, null);
            return new JsonObject
            {
                ["storeyId"] = storeyId, ["name"] = ctx.Model.Get(storeyId)!.Name, ["made"] = there == null, ["from"] = top.Id,
                ["spec"] = next.DeepClone(), ["read"] = ToJson(after, ctx.Model),
            };
        });

        // {id}: a shell taken away; what it built stays, plain elements out of its group (as Explode leaves them, decision 3811). Undo brings it back.
        r.Command("deleteShell", "Delete shell", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            ShellGroups.Explode(ctx, shell.Id);
            ctx.Remove(shell.Id);
            return null;
        });
    }

    /// <summary>
    /// <c>conflict: "auto"</c> (docs/plan-shell-simple.md §2.3, decision 3842): what edit mode's live preview and Done send, never a
    /// question. A shell built under the guard has nothing moved by hand to take back (its elements cannot be edited): nothing is
    /// followed, and what changed by cascade is built again. An older build (no guard) has its hand edits read once so that it
    /// builds the same: knives exactly where their walls were put, sides pushed, walls moved off an axis and anything else changed
    /// by hand kept as they are. The answers the caller gave itself (axes, exact, follow) win.
    /// </summary>
    static (string Conflict, JsonObject Args) Auto(Entity shell, JsonObject a)
    {
        var args = (JsonObject)a.DeepClone();
        args["conflict"] = null;
        if (shell.Attrs["built"] == null || ShellGroups.Guarded(shell))
        {
            if (args["follow"] == null) args["follow"] = false;
            return ("replace", args);
        }
        if (args["exact"] == null) args["exact"] = true;
        if (args["axes"] == null) args["axes"] = "keep";
        return ("keep", args);
    }

    /// <summary>A footprint given as one ring ([[x, y], …]) or several ([[[x, y], …], …]).</summary>
    static List<IReadOnlyList<Vec2>> FootprintLoops(JsonNode? n) =>
        n is JsonArray arr && arr.FirstOrDefault() is JsonArray first
            ? first.FirstOrDefault() is JsonArray ? ShellModel.Loops(arr) : ShellModel.Loops(new JsonArray(arr.DeepClone()))
            : [];

    static Entity? Find(IModelView m, string? idOrName, bool required)
    {
        if (idOrName is { Length: > 0 })
        {
            if (m.Get(idOrName) is { Class: ShellModel.Class } e) return e;
            if (m.OfClass(ShellModel.Class).FirstOrDefault(x => string.Equals(x.Name, idOrName, StringComparison.OrdinalIgnoreCase)) is { } named) return named;
            throw new CommandException("There is no such shell.");
        }
        return required ? throw new CommandException("Which shell?") : null;
    }

    static string NextName(IModelView m)
    {
        var taken = m.OfClass(ShellModel.Class).Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++) if (!taken.Contains($"Shell {i}")) return $"Shell {i}";
    }

    /// <summary>The extent of the project's grid's axes (first and last along x and along y), when it has both.</summary>
    static (double, double, double, double)? GridExtent(IModelView m)
    {
        var (xs, ys) = ShellModel.Axes(m);
        return xs.Count >= 2 && ys.Count >= 2 && xs[^1].At - xs[0].At > 0.5 && ys[^1].At - ys[0].At > 0.5 ? (xs[0].At, ys[0].At, xs[^1].At, ys[^1].At) : null;
    }

    static Entity Write(ICommandContext ctx, Entity shell, JsonObject spec, string? name)
    {
        var attrs = shell.CloneAttrs();
        foreach (var k in ShellModel.Keys) attrs.Remove(k);
        foreach (var (k, v) in spec) attrs[k] = v?.DeepClone();
        var next = shell.With(name: name, attrs: attrs);
        ctx.Replace(next);
        return ctx.Model.Get(shell.Id)!;
    }

    // ─── Build ───────────────────────────────────────────────────────────

    /// <summary>
    /// The space layout's text a shell builds from (<see cref="ShellLayout.Text"/>): its axes, programme and each storey's cells
    /// as a cut tree whose positions are the knives' references; the storeys mapped to the project's by id (<c>rules.storeys</c>).
    /// Throws when a footprint is not orthogonal.
    /// </summary>
    public static (string Text, JsonObject Storeys) LayoutText(ShellRead read)
    {
        var r = ShellLayout.Text(read);
        return (r.Text, r.Storeys);
    }

    /// <summary>
    /// The rules the build gets: the shell's own, its storeys mapped; no stair and no doors or windows by default while no cell
    /// is given to a room of the programme (the footprint's one room per storey, or a room per cell, has none to place).
    /// </summary>
    static JsonObject Rules(ShellRead read, ShellLayout.Result text)
    {
        var rules = read.Spec["rules"]?.DeepClone() as JsonObject ?? new JsonObject();
        rules["storeys"] = text.Storeys.DeepClone();
        if (text.Raw.Count > 0) rules["raw"] = text.Raw.DeepClone();
        if (text.Voids.Count > 0) rules["voids"] = text.Voids.DeepClone();
        if (text.Below.Count > 0) rules["below"] = text.Below.DeepClone();
        if (text.Attic.Count > 0) rules[ClearHeights.Key] = text.Attic.DeepClone();
        if (!rules.ContainsKey("style") && (string?)read.Spec["style"] is { Length: > 0 } style) rules["style"] = style;
        if (!rules.ContainsKey("openingDefaults") && !text.AnyAssigned) rules["openingDefaults"] = false;
        if (!rules.ContainsKey("stair") && !text.HasStair) rules["stair"] = false;
        return rules;
    }

    /// <summary>What a build depends on, hashed: the text, the rules, and the storeys' levels and heights (the walls' heights).</summary>
    static string Hash(ShellLayout.Result text, JsonObject rules, IModelView m, ShellRead read)
    {
        var sb = new StringBuilder(text.Text).Append('\n').Append(rules.ToJsonString()).Append('\n').Append(text.Inputs.ToJsonString());
        // A style changed in the project changes what is built: the styles' rules count too.
        foreach (var st in m.OfClass(LayoutStyles.Class).OrderBy(e => e.Id, StringComparer.Ordinal)) sb.Append('\n').Append(st.Name).Append(st.Attrs["rules"]?.ToJsonString());
        // A built-in one it names too (a release that changes it builds again); a shell with none hashes as before.
        if ((string?)rules["style"] is { Length: > 0 } named && LayoutStyles.Find(m, named) == null && LayoutStyles.RulesOf(m, named) is { } builtIn)
            sb.Append('\n').Append(named).Append(builtIn.ToJsonString());
        foreach (var s in read.Storeys) sb.Append('\n').Append(s.Storey.Id).Append(' ').Append(s.Storey.Num("elevation").ToString("R", CultureInfo.InvariantCulture)).Append(' ').Append(s.Storey.Num("height", 3).ToString("R", CultureInfo.InvariantCulture));
        return Convert.ToHexString(Md5.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>What the shell's last build made that is still in the model.</summary>
    public static List<Entity> BuiltBy(IModelView m, string shellId)
    {
        var layout = LayoutName(shellId);
        return [.. m.Entities.Where(e => e.Attrs[LayoutBuild.Key] is JsonObject o && (string?)o["layout"] == layout)];
    }

    /// <summary>Whether the shell's last build is what it would build now (and its elements are there).</summary>
    public static bool UpToDate(IModelView m, ShellRead read, Entity shell)
    {
        if ((string?)shell.Attrs["built"]?["hash"] is not { } hash || BuiltBy(m, shell.Id).Count == 0) return false;
        try
        {
            var text = ShellLayout.Text(read);
            return Hash(text, Rules(read, text), m, read) == hash;
        }
        catch (CommandException) { return false; }
    }

    /// <summary>
    /// A notebook's <c>shell:</c> layout built (stage 5): its additions written into the shell (rules given replace the shell's),
    /// then the shell built as Apply builds it, one undo step with the command that calls it.
    /// </summary>
    public static JsonObject ApplyComposed(ICommandContext ctx, ShellCompose.Composed c, JsonObject? rules, string? conflict, JsonObject? args = null)
    {
        var shell = c.Shell;
        var spec = (JsonObject)c.Spec.DeepClone();
        if (rules is { Count: > 0 }) spec["rules"] = rules.DeepClone();
        // Walls moved by hand go back into the shell as Apply takes them (decision 3770): a free or offset knife's, a footprint
        // side's; one on an axis is still asked ({axes}), as is anything else changed by hand.
        var plan = Follow(ctx.Model, ctx.Services, shell, spec, args ?? new JsonObject());
        if (conflict == "ask" && (plan.Edited.Count > 0 || plan.Unanswered.Count > 0) && (plan.Unanswered.Count > 0 || WouldBuild(ctx.Model, ctx.Services, shell, plan.Spec)))
            return new JsonObject { ["conflict"] = plan.Edited, ["axes"] = Moves(plan.Unanswered), ["follows"] = Moves(plan.Taken), ["built"] = false };
        spec = plan.Spec;
        foreach (var mv in plan.AxisMoves) ShellFollow.MoveAxis(ctx, mv.Axis!, mv.Dir, mv.By);
        if (!JsonNode.DeepEquals(spec, ShellModel.SpecOf(shell))) shell = Write(ctx, shell, spec, null);
        var o = Build(ctx, shell, force: false, keep: [.. (conflict == "keep" ? plan.Edited.Select(x => (string)x!["id"]!) : []), .. plan.Keep]);
        o["shell"] = shell.Id;
        o["followed"] = Moves(plan.Taken);
        o["axesMoved"] = Moves(plan.AxisMoves);
        return o;
    }

    /// <summary>Whether applying <paramref name="spec"/> would build again (what it builds from is not what was last built).</summary>
    static bool WouldBuild(IModelView m, IServices? services, Entity shell, JsonObject spec)
    {
        try
        {
            var read = ShellModel.Read(m, services, shell, spec);
            var text = ShellLayout.Text(read);
            return (string?)shell.Attrs["built"]?["hash"] != Hash(text, Rules(read, text), m, read) || BuiltBy(m, shell.Id).Count == 0;
        }
        catch (CommandException) { return false; }
    }

    static JsonArray Moves(IEnumerable<ShellFollow.Move> ms) => new([.. ms.Select(x => (JsonNode)ShellFollow.ToJson(x))]);

    /// <summary>What an apply does with the walls moved by hand (decision 3756).</summary>
    sealed record FollowPlan(JsonObject Spec, List<ShellFollow.Move> Taken, List<ShellFollow.Move> AxisMoves, List<ShellFollow.Move> Unanswered, List<string> Keep, JsonArray Edited)
    {
        /// <summary>A free knife would be taken off the 10 cm module and <c>exact</c> was not answered (decision 3770).</summary>
        public bool OffModule { get; init; }
    }

    /// <summary>
    /// The walls the last build made that were only moved since: those on a free or offset knife (or a diagonal one) taken into
    /// <paramref name="spec"/>, those on an axis moved with it or kept as the answer says (<c>axes: {tag: move | keep}</c>), the
    /// walls only stretched beside them built again with them; what is left changed by hand is the conflict question's.
    /// <c>follow: false</c> takes nothing back.
    /// </summary>
    static FollowPlan Follow(IModelView m, IServices? services, Entity shell, JsonObject spec, JsonObject a)
    {
        var edited = Edited(m, shell);
        if (a["follow"] is JsonValue fv && fv.TryGetValue<bool>(out var follow) && !follow) return new(spec, [], [], [], [], edited);
        List<ShellFollow.Move> moves;
        List<string> stretched;
        try { moves = ShellFollow.Moves(m, shell, ShellModel.Read(m, services, shell), out stretched); }
        catch (CommandException) { return new(spec, [], [], [], [], edited); }
        // exact (decision 3770): true keeps free knives where their walls were put, false rounds them to the module; unanswered, rounded.
        var exactGiven = a["exact"] is JsonValue xv && xv.TryGetValue<bool>(out var xb) ? xb : (bool?)null;
        var stored = ShellModel.SpecOf(shell);
        var (next, taken) = ShellFollow.Take(spec, moves, stored, exactGiven == true);
        JsonNode? KnifeIn(JsonObject sp, string id) => (sp["knives"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == id);
        var offModule = exactGiven == null && ShellFollow.OffModule(spec, taken.Where(x => JsonNode.DeepEquals(KnifeIn(spec, x.Knife), KnifeIn(stored, x.Knife))));
        // The footprint's sides moved by hand pushed (decision 3770).
        var (pushed, sides) = ShellFollow.TakeSides(m, services, shell, next, moves);
        next = pushed;
        taken.AddRange(sides);
        var answers = a["axes"] as JsonObject;
        // axes: "keep" | "move" answers every axis at once (decision 3842: edit mode's auto keeps an older build's walls where they were put).
        var all = a["axes"] is JsonValue av && av.TryGetValue<string>(out var aw) ? aw : null;
        var onAxis = moves.Where(x => x.Kind == "axis" && x.Axis != null).ToList();
        var axisMoves = new List<ShellFollow.Move>();
        var unanswered = new List<ShellFollow.Move>();
        var keep = new List<string>();
        // An axis moved once, however many of its walls were moved (by the first of them); its walls built again on it.
        foreach (var g in onAxis.GroupBy(x => x.Axis!))
            switch ((string?)answers?[g.Key] ?? all)
            {
                case "move": axisMoves.Add(g.First()); break;
                case "keep": keep.AddRange(g.Select(x => x.Wall)); break;
                default: unanswered.AddRange(g); break;
            }
        var handled = taken.Select(x => x.Wall).Concat(axisMoves.SelectMany(x => onAxis.Where(y => y.Axis == x.Axis).Select(y => y.Wall))).Concat(keep).Concat(unanswered.Select(x => x.Wall)).ToHashSet();
        if (taken.Count > 0 || axisMoves.Count > 0) handled.UnionWith(stretched);
        var rest = new JsonArray([.. edited.Where(x => !handled.Contains((string?)x?["id"] ?? "")).Select(x => x!.DeepClone())]);
        return new(next, taken, axisMoves, unanswered, keep, rest) { OffModule = offModule };
    }

    /// <summary>What the last build made, changed since by another step (its hash then is not its hash now), less what was kept before.</summary>
    public static JsonArray Edited(IModelView m, Entity shell)
    {
        var list = new JsonArray();
        if (shell.Attrs["built"]?["hashes"] is not JsonObject hashes) return list;
        var kept = (shell.Attrs["built"]?["kept"] as JsonArray ?? []).Select(x => (string?)x).ToHashSet();
        foreach (var (id, h) in hashes)
            if (!kept.Contains(id) && m.Get(id) is { } now && ScriptOutputs.Hash(now) != (string?)h)
                list.Add((JsonNode)new JsonObject { ["id"] = now.Id, ["class"] = now.Class, ["name"] = now.Name });
        return list;
    }

    static JsonObject Build(ICommandContext ctx, Entity shell, bool force, IReadOnlyCollection<string>? keep = null)
    {
        var read = ShellModel.Read(ctx.Model, ctx.Services, shell);
        var text = ShellLayout.Text(read);
        var rules = Rules(read, text);
        var hash = Hash(text, rules, ctx.Model, read);
        // Up to date, nothing is built again; its group still settled (named as the shell, an older build's made: decision 3811).
        if (!force && (string?)shell.Attrs["built"]?["hash"] == hash && BuiltBy(ctx.Model, shell.Id).Count > 0)
            return new JsonObject { ["built"] = false, ["upToDate"] = true, ["group"] = ShellGroups.Settle(ctx, shell) };
        // Kept: those kept before and still there, and those the answer keeps now.
        var kept = (shell.Attrs["built"]?["kept"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>().Concat(keep ?? []).Where(id => ctx.Model.Get(id) != null).Distinct().ToList();
        var buildRules = (JsonObject)rules.DeepClone();
        if (kept.Count > 0) buildRules["keep"] = new JsonArray([.. kept.Select(x => (JsonNode)x)]);
        var r = LayoutBuild.Build(ctx, new JsonObject { ["text"] = text.Text, ["name"] = LayoutName(shell.Id), ["rules"] = buildRules, ["inputs"] = text.Inputs.DeepClone() });
        var now = ctx.Model.Get(shell.Id)!;
        var attrs = now.CloneAttrs();
        var hashes = new JsonObject();
        foreach (var e in BuiltBy(ctx.Model, shell.Id)) if (!kept.Contains(e.Id)) hashes[e.Id] = ScriptOutputs.Hash(e);
        attrs["built"] = new JsonObject
        {
            ["hash"] = hash, ["layout"] = LayoutName(shell.Id), ["hashes"] = hashes, ["kept"] = new JsonArray([.. kept.Select(x => (JsonNode)x)]),
            // Built under the guard (decision 3841): its elements are changed through the shell only.
            ["guard"] = true,
            // What each wall was built for, and its ends (decision 3756): a wall moved by hand goes back into its knife.
            ["walls"] = ShellFollow.Record(ctx.Model, read, [.. BuiltBy(ctx.Model, shell.Id).Where(e => !kept.Contains(e.Id))]),
        };
        // The attic storeys' tops by storey (decision 3770): a room drawn by hand under the body is measured under them too.
        if (rules[ClearHeights.Key] is JsonObject tops && tops.Count > 0)
        {
            var byStorey = new JsonObject();
            foreach (var (label, top) in tops) if ((string?)text.Storeys[label] is { } sid && top != null) byStorey[sid] = top.DeepClone();
            if (byStorey.Count > 0) ((JsonObject)attrs["built"]!)[ClearHeights.Key] = byStorey;
        }
        ctx.Replace(now.With(attrs: attrs));
        // What it built is one group, the same at every build (decision 3811).
        var group = ShellGroups.Settle(ctx, ctx.Model.Get(shell.Id)!);
        return new JsonObject
        {
            ["built"] = true, ["upToDate"] = true, ["group"] = group, ["counts"] = r["counts"]?.DeepClone(), ["keptIds"] = r["keptIds"]?.DeepClone(),
            ["replaced"] = r["replaced"]?.DeepClone(), ["warnings"] = r["warnings"]?.DeepClone(), ["text"] = text.Text,
            // The stairs made (fitted or not) and the terraces proposed or built, as the layout's build says them.
            ["stairs"] = r["stairs"]?.DeepClone(), ["terraces"] = r["terraces"]?.DeepClone(),
        };
    }

    // ─── What a read answers ─────────────────────────────────────────────

    static JsonArray P(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));
    static JsonArray Ring(FootRing r) => new([.. r.Points.Select(p => (JsonNode)P(p))]);
    static JsonArray Rings(IEnumerable<FootRing> rs) => new([.. rs.Select(r => (JsonNode)new JsonObject { ["points"] = Ring(r), ["hole"] = r.Hole, ["area"] = Math.Round(r.Area, 4) })]);

    static string? AxisOn(Vec2 a, Vec2 b, ShellRead read)
    {
        if (Math.Abs(a.X - b.X) < 1e-6) return read.AxesX.FirstOrDefault(x => Math.Abs(x.At - a.X) < 1e-4).Name;
        if (Math.Abs(a.Y - b.Y) < 1e-6) return read.AxesY.FirstOrDefault(y => Math.Abs(y.At - a.Y) < 1e-4).Name;
        return null;
    }

    /// <summary>
    /// What <c>architecture.readShell</c> answers. Ids (decision 3676): a storey's footprint <c>shellId/storeyId</c>, a side
    /// <c>l{ring}s{side}</c> on its storey (rings from the lowest, sides from each ring's lowest corner, counter-clockwise round an
    /// outline); <c>built</c> maps them to the elements the last build made (the storey's room and floor, each side's walls).
    /// </summary>
    public static JsonObject ToJson(ShellRead read, IModelView m)
    {
        var shell = read.Id != null ? m.Get(read.Id) : null;
        var made = read.Id != null ? BuiltBy(m, read.Id) : [];
        var text = TextOf(read);
        var plan = PlanOf(read, text);
        var programme = ShellRooms.Programme(read.Spec);
        var storeys = new JsonArray();
        foreach (var s in read.Storeys)
        {
            var segments = new JsonArray();
            for (var ri = 0; ri < s.Rings.Count; ri++)
            {
                var r = s.Rings[ri];
                for (var k = 0; k < r.Points.Count; k++)
                {
                    var (a, b) = (r.Points[k], r.Points[(k + 1) % r.Points.Count]);
                    segments.Add((JsonNode)new JsonObject
                    {
                        ["id"] = ShellModel.SegmentId(ri, k), ["a"] = P(a), ["b"] = P(b), ["length"] = Math.Round((b - a).Length, 4),
                        ["facing"] = ShellFootprints.Facing(ShellFootprints.Outward(a, b)), ["hole"] = r.Hole, ["axis"] = AxisOn(a, b, read),
                    });
                }
            }
            var so = new JsonObject
            {
                ["id"] = read.Id != null ? $"{read.Id}/{s.Storey.Id}" : s.Storey.Id,
                ["storeyId"] = s.Storey.Id, ["name"] = s.Storey.Name,
                ["elevation"] = s.Storey.Num("elevation"), ["height"] = s.Storey.Num("height", 3), ["cut"] = Math.Round(s.Cut, 6),
                ["own"] = s.Own, ["from"] = s.From, ["edits"] = s.Edits.DeepClone(),
                ["orthogonal"] = s.Orthogonal,
                ["base"] = Rings(s.Base), ["rings"] = Rings(s.Rings), ["area"] = Math.Round(ShellFootprints.Area(s.Rings), 4),
                ["segments"] = segments,
                ["terraces"] = Rings(s.Terraces.Where(t => !t.Hole)), ["cantilevers"] = Rings(s.Cantilevers.Where(t => !t.Hole)),
                ["problems"] = new JsonArray([.. s.Problems.Select(p => (JsonNode)p)]),
                ["knives"] = new JsonArray([.. s.Knives.Select(k => (JsonNode)KnifeJson(k, s))]),
                ["cells"] = new JsonArray([.. s.Cells.Select(c => (JsonNode)new JsonObject
                {
                    ["id"] = c.Id, ["area"] = Math.Round(c.Area, 4), ["seed"] = P(c.Seed), ["space"] = c.Space,
                    ["rects"] = new JsonArray([.. c.Rects.Select(r => (JsonNode)new JsonArray(Math.Round(r.X1, 6), Math.Round(r.Y1, 6), Math.Round(r.X2, 6), Math.Round(r.Y2, 6)))]),
                    ["rings"] = c.Rings is { } rs ? new JsonArray([.. rs.Select(r => (JsonNode)new JsonArray([.. r.Select(q => (JsonNode)P(q))]))]) : null,
                    ["height"] = s.Heights.TryGetValue(c.Id, out var h) ? new JsonObject { ["min"] = h.Min, ["max"] = h.Max, ["full"] = h.Full, ["reduced"] = h.Reduced, ["low"] = h.Low } : null,
                    ["void"] = (read.Spec["voids"]?[s.Storey.Id] as JsonArray)?.Any(x => (string?)x == c.Id) == true,
                })]),
                ["attic"] = s.Heights.Count == 0 ? null : AtticJson(s, read.Spec),
                ["roles"] = s.Grid == null
                    ? (text != null && text.CellSpaces.TryGetValue(s.Storey.Id, out var cellSpaces) ? ShellRaw.Roles(read, read.Storeys.IndexOf(s), ShellLayout.Label(read.Storeys.IndexOf(s)), cellSpaces, programme) : null)
                    : RolesJson(plan, ShellLayout.Label(read.Storeys.IndexOf(s))),
            };
            if (made.Count > 0) so["built"] = BuiltOn(m, s, made, read.Storeys.IndexOf(s));
            storeys.Add((JsonNode)so);
        }
        return new JsonObject
        {
            ["id"] = read.Id, ["name"] = read.Name, ["ok"] = read.Problems.Count == 0 && read.Storeys.Count > 0,
            // The group holding what it built (decision 3811), when it is built.
            ["group"] = read.Id != null ? ShellGroups.GroupOf(m, read.Id)?.Id : null,
            ["problems"] = new JsonArray([.. read.Problems.Select(p => (JsonNode)p)]),
            ["spec"] = read.Spec.DeepClone(),
            ["params"] = read.Params.DeepClone(),
            ["axes"] = new JsonObject
            {
                ["x"] = new JsonArray([.. read.AxesX.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["at"] = x.At })]),
                ["y"] = new JsonArray([.. read.AxesY.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["at"] = x.At })]),
            },
            ["storeys"] = storeys,
            ["layout"] = read.Id != null ? LayoutName(read.Id) : null,
            ["programme"] = ProgrammeJson(read),
            ["roof"] = read.Roof?.DeepClone(),
            // The source solid's key (decision 3785): the window asks for its mesh (architecture.shellBody) only when it changes.
            ["bodyKey"] = ShellBody.Key(read.Bodies),
            ["atticLimits"] = new JsonObject
            {
                ["low"] = ShellTops.Limits(read.Spec).Low, ["high"] = ShellTops.Limits(read.Spec).High, ["own"] = read.Spec["attic"] != null,
                ["count"] = new JsonObject { ["low"] = ShellTops.Counts(read.Spec).Low, ["reduced"] = ShellTops.Counts(read.Spec).Reduced, ["own"] = read.Spec["attic"]?["count"] != null },
            },
            ["checks"] = ChecksJson(read, m),
            ["builtCount"] = made.Count,
            ["upToDate"] = shell != null && read.Problems.Count == 0 && UpToDate(m, read, shell),
        };
    }

    /// <summary>The space layout's plan of the shell's text, or null when it does not read (a shell with no footprint, an error).</summary>
    static LayoutPlan? PlanOf(ShellRead read, ShellLayout.Result? text)
    {
        try
        {
            if (text == null || read.Storeys.All(s => s.Grid == null)) return null;
            var plan = LayoutPlan.Of(text.Text, SpaceLayouts.Inputs(text.Inputs));
            return plan.Ok ? plan : null;
        }
        catch (CommandException) { return null; }
    }

    /// <summary>The space layout's text of the shell, or null when it does not read (a shell with no footprint, an error).</summary>
    static ShellLayout.Result? TextOf(ShellRead read)
    {
        try { return read.Storeys.Count == 0 ? null : ShellLayout.Text(read); }
        catch (CommandException) { return null; }
    }

    /// <summary>
    /// A grid storey's boundaries with their roles (the segment brush's, decision 3757): each piece of a line between two spaces
    /// (or a space and outside, <c>outside</c>), its role (from code, or the shell's own edge when <c>override</c>). A cut storey's
    /// are the shell's own (<see cref="ShellRaw.Roles"/>: the same pieces, with <c>dir</c>, leaning ones too).
    /// </summary>
    static JsonArray? RolesJson(LayoutPlan? plan, string label)
    {
        var s = plan?.Storeys.FirstOrDefault(x => x.Name == label);
        if (plan == null || s == null) return null;
        string Name(int owner) => owner < 0 ? Lapin.Architecture.SpaceLayout.LayoutText.Outside : plan.Layout.Programme[owner].Id;
        return new JsonArray([.. s.Pieces.Where(p => p.Role != "none").Select(p => (JsonNode)new JsonObject
        {
            ["a"] = p.Vertical ? new JsonArray(Mm.M(p.C), Mm.M(p.From)) : new JsonArray(Mm.M(p.From), Mm.M(p.C)),
            ["b"] = p.Vertical ? new JsonArray(Mm.M(p.C), Mm.M(p.To)) : new JsonArray(Mm.M(p.To), Mm.M(p.C)),
            ["dir"] = p.Vertical ? "x" : "y", ["low"] = Name(p.Low), ["high"] = Name(p.High), ["role"] = p.Role, ["override"] = p.Override,
        })]);
    }

    /// <summary>A storey's areas by clear height (stage 7): full height, between the limits, under the lower one, and the rest at full height.</summary>
    static JsonObject AtticJson(ShellStorey s, JsonObject spec)
    {
        var (full, reduced, low) = (s.Heights.Values.Sum(h => h.Full), s.Heights.Values.Sum(h => h.Reduced), s.Heights.Values.Sum(h => h.Low));
        full += s.Cells.Where(c => !s.Heights.ContainsKey(c.Id)).Sum(c => c.Area);
        var (cl, cr) = ShellTops.Counts(spec);
        return new JsonObject
        {
            ["full"] = Math.Round(full, 3), ["reduced"] = Math.Round(reduced, 3), ["low"] = Math.Round(low, 3),
            ["counted"] = Math.Round(full + reduced * cr + low * cl, 3),
        };
    }

    /// <summary>The programme with the cells' area each entry has on each storey (gross, on the knives' lines).</summary>
    static JsonArray ProgrammeJson(ShellRead read) => new([.. ShellRooms.Programme(read.Spec).Select(p =>
    {
        var per = new JsonObject();
        var bands = new JsonObject();
        var total = 0.0;
        var counted = 0.0;
        var (cl, cr) = ShellTops.Counts(read.Spec);
        foreach (var s in read.Storeys)
        {
            var a = s.Cells.Where(c => c.Space == p.Id).Sum(c => c.Area);
            if (a > 0) { per[s.Storey.Id] = Math.Round(a, 4); total += a; }
            // Under a sloped top (decision 3755): the area its rooms' net area counts, by the bands' shares.
            foreach (var c in s.Cells.Where(c => c.Space == p.Id))
                counted -= s.Heights.TryGetValue(c.Id, out var h) ? h.Low * (1 - cl) + h.Reduced * (1 - cr) : 0;
            // Its cells' areas by band on an attic storey (decision 3772): what the Rooms step shows under the entry.
            if (a > 0 && s.Heights.Count > 0)
            {
                var mine = s.Cells.Where(c => c.Space == p.Id).ToList();
                double Sum(Func<CellHeight, double> f) => mine.Sum(c => s.Heights.TryGetValue(c.Id, out var h) ? f(h) : 0);
                var (full, reduced, low) = (Sum(h => h.Full) + mine.Where(c => !s.Heights.ContainsKey(c.Id)).Sum(c => c.Area), Sum(h => h.Reduced), Sum(h => h.Low));
                bands[s.Storey.Id] = new JsonObject
                {
                    ["full"] = Math.Round(full, 3), ["reduced"] = Math.Round(reduced, 3), ["low"] = Math.Round(low, 3),
                    ["counted"] = Math.Round(full + reduced * cr + low * cl, 3),
                };
            }
        }
        return (JsonNode)new JsonObject
        {
            ["id"] = p.Id, ["kind"] = p.Kind, ["function"] = p.Function, ["name"] = p.DisplayName, ["target"] = p.Target,
            ["area"] = Math.Round(total, 4), ["counted"] = Math.Round(total + counted, 4), ["storeys"] = per, ["bands"] = bands, ["style"] = (string?)(read.Spec["programme"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == p.Id)?["style"],
        };
    })]);

    /// <summary>
    /// The checks the space layout makes of the shell's text (its needs, the targets, the stair, the indicative minimums), net
    /// sizes with the rules' wall thicknesses, after the shell's own: the cells no room is given (stage 4).
    /// </summary>
    static JsonArray ChecksJson(ShellRead read, IModelView m)
    {
        var list = new List<LayoutCheck>(ShellRooms.Unassigned(read));
        // Lines a reference puts off the 10 cm module (decision 3848): exact, listed as information only.
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            var off = s.Knives.Where(k => k.Kind == "ref" && Math.Abs(ShellKnives.Snap(k.At, false) - k.At) > 1e-6).ToList();
            if (off.Count > 0)
                list.Add(new LayoutCheck($"off the module on {s.Storey.Name}", "offModule", true,
                    $"On {s.Storey.Name}: {string.Join(", ", off.Select(k => $"{k.Id} ({k.Label}) at {k.At.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}"))} off the 10 cm module, where their references put them (exact, as asked).",
                    [], [ShellLayout.Label(i)], 0, "shell"));
        }
        // An attic's areas by clear height (stage 7): said, with the limits counted (Lapin's indicative ones unless the user's).
        var (lo, hi) = ShellTops.Limits(read.Spec);
        string M(double v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        string M2(double v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            if (s.Heights.Count == 0) continue;
            var a = AtticJson(s, read.Spec);
            list.Add(new LayoutCheck($"clear height on {s.Storey.Name}", "height", (double)a["low"]! < 1e-6 && (double)a["reduced"]! < 1e-6,
                $"On {s.Storey.Name}: {M((double)a["full"]!)} m² at {M2(hi)} m or more, {M((double)a["reduced"]!)} m² between {M2(lo)} and {M2(hi)} m, {M((double)a["low"]!)} m² under {M2(lo)} m ({(read.Spec["attic"] != null ? "your limits" : "Lapin's indicative limits")}); the rooms' net areas count {M((double)a["counted"]!)} m² ({(read.Spec["attic"]?["count"] != null ? "your rule" : "Lapin's indicative rule: the band under the lower limit left out")}).",
                [.. s.Heights.Keys], [ShellLayout.Label(i)], 0, "shell"));
        }
        if (ShellRooms.Programme(read.Spec).Count > 0)
            try
            {
                var text = ShellLayout.Text(read);
                var plan = LayoutPlan.Of(text.Text, SpaceLayouts.Inputs(text.Inputs));
                if (plan.Ok)
                {
                    var walls = AdjustOptions.From(null, read.Spec["rules"] as JsonObject, m).Thickness;
                    // The unassigned cells' rooms have no target: their indicative minimums would only repeat the shell's own check.
                    list.AddRange(LayoutChecks.Of(plan, Location.Base(m).NorthAngle ?? 0, walls)
                        .Where(c => !(c.Indicative && c.Spaces.All(x => x.StartsWith('u') && x.Contains('_') || x.StartsWith("body", StringComparison.Ordinal)))));
                }
            }
            catch (CommandException) { }
        return new JsonArray([.. list.Select(c => (JsonNode)SpaceLayouts.CheckJson(c))]);
    }

    /// <summary>A knife as a read answers it: where it is, its reference, how far it runs, its storeys.</summary>
    static JsonObject KnifeJson(ShellKnife k, ShellStorey s)
    {
        var pts = s.Rings.SelectMany(r => r.Points).ToList();
        if (k.Dir == 'd')
        {
            // A diagonal: drawn across the footprint's extent, within its own stretch.
            var l = ShellPolygons.Lines([k])[0];
            // Drawn where the line crosses the footprint (its first and last crossing), within its own stretch.
            var ts = new List<double>();
            foreach (var r in s.Rings)
                for (var i = 0; i < r.Points.Count; i++)
                {
                    var (a, b) = (r.Points[i], r.Points[(i + 1) % r.Points.Count]);
                    var e = b - a;
                    var den = Vec2.Cross(l.D, e);
                    if (Math.Abs(den) < 1e-12) continue;
                    var sv = Vec2.Cross(a - l.P, l.D) / den;
                    if (sv >= -1e-9 && sv <= 1 + 1e-9) ts.Add(Vec2.Cross(a - l.P, e) / den);
                }
            if (ts.Count == 0) ts.AddRange(pts.Select(p => Vec2.Dot(p - l.P, l.D)));
            var (t0, t1) = (Math.Max(k.From, ts.Min()), Math.Min(k.To, ts.Max()));
            return new JsonObject
            {
                ["id"] = k.Id, ["dir"] = "d", ["at"] = 0, ["kind"] = k.Kind, ["axis"] = null, ["offset"] = null, ["value"] = null, ["ref"] = k.Ref, ["label"] = k.Label,
                ["auto"] = false, ["every"] = k.Every, ["from"] = Math.Round(t0, 6), ["to"] = Math.Round(t1, 6), ["fromKnife"] = k.FromKnife, ["toKnife"] = k.ToKnife,
                ["a"] = P(l.P + l.D * t0), ["b"] = P(l.P + l.D * t1), ["pa"] = P(k.A), ["pb"] = P(k.B),
            };
        }
        var (lo, hi) = k.Dir == 'x' ? (pts.Min(p => p.Y), pts.Max(p => p.Y)) : (pts.Min(p => p.X), pts.Max(p => p.X));
        var (from, to) = (Math.Max(k.From, lo), Math.Min(k.To, hi));
        return new JsonObject
        {
            ["id"] = k.Id, ["dir"] = k.Dir.ToString(), ["at"] = Math.Round(k.At, 6), ["kind"] = k.Kind, ["axis"] = k.Axis,
            ["offset"] = k.Kind is "offset" or "value" or "ref" ? Math.Round(k.Offset, 6) : null, ["value"] = k.Value, ["ref"] = k.Ref, ["label"] = k.Label,
            ["auto"] = k.Auto, ["every"] = k.Every, ["from"] = Math.Round(from, 6), ["to"] = Math.Round(to, 6), ["fromKnife"] = k.FromKnife, ["toKnife"] = k.ToKnife,
            ["a"] = k.Dir == 'x' ? P(new Vec2(k.At, from)) : P(new Vec2(from, k.At)),
            ["b"] = k.Dir == 'x' ? P(new Vec2(k.At, to)) : P(new Vec2(to, k.At)),
            // What it is placed from and where that lies here (decision 3848), and whether the padlock keeps it.
            ["parent"] = k.Auto ? null : k.Parent, ["parentAt"] = k.Auto || k.ParentAt is not { } pa ? null : Math.Round(pa, 6), ["locked"] = !k.Auto && (k.Locked || k.Kind == "ref"),
        };
    }

    /// <summary>The walls of <paramref name="walls"/> on the line from a to b that overlap it.</summary>
    static JsonNode[] WallsOn(List<Entity> walls, Vec2 a, Vec2 b)
    {
        var d = (b - a).Normalized();
        var len = (b - a).Length;
        return [.. walls.Where(w =>
        {
            var (p, q) = (Walls.Start(w), Walls.End(w));
            if (Math.Abs(Vec2.Cross(d, p - a)) > 1e-3 || Math.Abs(Vec2.Cross(d, q - a)) > 1e-3) return false;
            var (t0, t1) = (Vec2.Dot(p - a, d), Vec2.Dot(q - a, d));
            return Math.Min(Math.Max(t0, t1), len) - Math.Max(Math.Min(t0, t1), 0) > 1e-3;
        }).Select(w => (JsonNode)w.Id)];
    }

    /// <summary>
    /// What the last build made on a storey (decision 3676: the abstract ids mapped to the elements): its rooms and floors, each
    /// side's walls, each knife's walls (on its line, within the footprint), each cell's room (the room built for the space it is in).
    /// </summary>
    static JsonObject BuiltOn(IModelView m, ShellStorey s, List<Entity> made, int index)
    {
        var here = made.Where(e => Spatial.StoreyOf(m, e.Id)?.Id == s.Storey.Id).ToList();
        var walls = here.Where(e => e.Class == IfcClass.Wall).ToList();
        var sides = new JsonObject();
        for (var ri = 0; ri < s.Rings.Count; ri++)
        {
            var r = s.Rings[ri];
            for (var k = 0; k < r.Points.Count; k++)
            {
                var on = WallsOn(walls, r.Points[k], r.Points[(k + 1) % r.Points.Count]);
                if (on.Length > 0) sides[ShellModel.SegmentId(ri, k)] = new JsonArray(on);
            }
        }
        var knives = new JsonObject();
        var pts = s.Rings.SelectMany(r => r.Points).ToList();
        foreach (var k in s.Knives)
        {
            if (k.Dir == 'd')
            {
                var l = ShellPolygons.Lines([k])[0];
                var ts = pts.Select(p => Vec2.Dot(p - l.P, l.D)).ToList();
                var onD = WallsOn(walls, l.P + l.D * Math.Max(k.From, ts.Min()), l.P + l.D * Math.Min(k.To, ts.Max()));
                if (onD.Length > 0) knives[k.Id] = new JsonArray(onD);
                continue;
            }
            var (lo, hi) = k.Dir == 'x' ? (Math.Max(k.From, pts.Min(p => p.Y)), Math.Min(k.To, pts.Max(p => p.Y))) : (Math.Max(k.From, pts.Min(p => p.X)), Math.Min(k.To, pts.Max(p => p.X)));
            var on = k.Dir == 'x' ? WallsOn(walls, new Vec2(k.At, lo), new Vec2(k.At, hi)) : WallsOn(walls, new Vec2(lo, k.At), new Vec2(hi, k.At));
            if (on.Length > 0) knives[k.Id] = new JsonArray(on);
        }
        var label = ShellLayout.Label(index);
        var roomOf = here.Where(e => e.Class == IfcClass.Space && e.Attrs[LayoutBuild.Key] is JsonObject o && ((string?)o["key"])?.StartsWith(label + "|space|", StringComparison.Ordinal) == true)
            .ToDictionary(e => ((string)e.Attrs[LayoutBuild.Key]!["key"]!)[(label.Length + 7)..], e => e.Id, StringComparer.Ordinal);
        var cells = new JsonObject();
        var only = s.Cells.Count == 1 && s.Cells[0].Space == null;
        foreach (var c in s.Cells)
            if (roomOf.TryGetValue(c.Space ?? ShellLayout.UnassignedId(index, c.Id, only), out var room)) cells[c.Id] = room;
        return new JsonObject
        {
            ["rooms"] = new JsonArray([.. here.Where(e => e.Class == IfcClass.Space).Select(e => (JsonNode)e.Id)]),
            ["floors"] = new JsonArray([.. here.Where(e => e.Class == IfcClass.Slab).Select(e => (JsonNode)e.Id)]),
            ["walls"] = sides,
            ["knives"] = knives,
            ["cells"] = cells,
        };
    }

    /// <summary>
    /// The other way (decision 3676): what of its shell an element was built for: <c>{shell, name, storeyId, cell?, knife?,
    /// segment?}</c>, or null when no shell built it.
    /// </summary>
    public static JsonObject? ElementOf(IModelView m, IServices? services, string id)
    {
        if (m.Get(id) is not { } e || e.Attrs[LayoutBuild.Key] is not JsonObject mark || (string?)mark["layout"] is not { } layout || !layout.StartsWith("shell:", StringComparison.Ordinal)) return null;
        if (m.Get(layout[6..]) is not { Class: ShellModel.Class } shell) return null;
        var read = ShellModel.Read(m, services, shell);
        var json = ToJson(read, m);
        var o = new JsonObject { ["shell"] = shell.Id, ["name"] = shell.Name };
        foreach (var st in json["storeys"]!.AsArray().OfType<JsonObject>())
        {
            if (st["built"] is not JsonObject built) continue;
            foreach (var (key, what) in new[] { ("cells", "cell"), ("knives", "knife"), ("walls", "segment") })
                foreach (var (k, v) in built[key] as JsonObject ?? [])
                    if (v is JsonArray arr ? arr.Any(x => (string?)x == id) : (string?)v == id)
                    {
                        o["storeyId"] = (string?)st["storeyId"];
                        o[what] ??= k;
                    }
        }
        return o;
    }
}
