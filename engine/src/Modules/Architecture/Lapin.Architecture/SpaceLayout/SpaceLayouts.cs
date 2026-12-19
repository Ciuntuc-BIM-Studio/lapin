using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// The space layout in the architecture module (docs/plan-space-layout.md, decisions 3581–3591, stage 1): read a layout's text
/// and say what it makes (<c>architecture.readLayout</c>), write it back (<c>architecture.layoutText</c>), adjust it (<c>architecture.adjustLayout</c>,
/// <see cref="LayoutAdjust"/>, stage 3) and build it (<c>architecture.buildLayout</c>, <see cref="LayoutBuild"/>).
/// </summary>
public static class SpaceLayouts
{
    public static void Register(IModuleRegistry r)
    {
        // A layout's text read and worked out, with the notebook's values ({text, inputs?: {name: number}}): its axes, programme,
        // each storey's spaces (cells, outline, area), boundary pieces with their roles, runs (what becomes a wall), silhouette
        // and comparison with the storey below; its errors and warnings with their lines. Never fails on a bad text: it says so.
        // Its checks (stage 4): each need line, target area, the stair and the indicative minimums a space misses, as
        // checks: [{need, kind, ok, why, spaces, storeys, line, level}]; north?: true north in degrees (else the project's),
        // walls?: {shell: 0.38, structural: 0.25, partition: 0.10} the thicknesses net sizes are counted with.
        r.Query("readLayout", (q, a) =>
        {
            // A layout drawn from a shell (shell: Body, docs/plan-shell-volume.md stage 5): the shell's text with the layout's additions.
            Shell.ShellCompose.Composed? c;
            try { c = Shell.ShellCompose.Expand(q.Model, q.Services, (string?)a["text"] ?? "", a["inputs"]); }
            catch (CommandException ex) { return Failed(ex.Message); }
            var plan = c != null ? LayoutPlan.Of(c.Text, Inputs(c.Inputs)) : LayoutPlan.Of((string?)a["text"] ?? "", Inputs(a["inputs"]));
            var north = Json.Number(a["north"]) ?? Location.Base(q.Model).NorthAngle ?? 0;
            // A layout turned in the project (frame:): its checks see true north in its own grid; the drawing places it.
            var placed = c == null ? LayoutFrames.Resolve(plan.Layout.Frame, q.Model) : LayoutFrames.Placed.Identity;
            var o = ToJson(plan, LayoutChecks.Of(plan, LayoutFrames.NorthInGrid(north, placed), Walls(a["walls"])));
            if (c == null && LayoutFrames.ToJson(plan.Layout.Frame, placed) is { } frame) o["frame"] = frame;
            if (c != null) o["shell"] = new JsonObject { ["id"] = c.Shell.Id, ["name"] = c.Shell.Name, ["storeys"] = c.Storeys.DeepClone(), ["text"] = c.Text };
            return o;
        });

        // The text written back the one way ({text, inputs?, form?: "tree" | "blocks"}): as given (a cut tree), or each storey's
        // cells as blocks, what an editor writes (stage 2). {text, ok, errors}.
        r.Query("layoutText", (q, a) =>
        {
            if (LayoutText.Parse((string?)a["text"] ?? "").Shell != null) return new JsonObject { ["ok"] = true, ["text"] = (string?)a["text"], ["errors"] = new JsonArray() };
            var layout = LayoutText.Parse((string?)a["text"] ?? "");
            var plan = LayoutPlan.Of(layout, Inputs(a["inputs"]));
            var blocks = (string?)a["form"] == "blocks";
            return new JsonObject
            {
                ["ok"] = plan.Ok,
                ["text"] = plan.Ok ? (blocks ? LayoutText.WriteBlocks(layout, plan) : LayoutText.Write(layout)) : null,
                ["errors"] = Diagnostics(plan.Diagnostics.Where(d => d.Error)),
            };
        });

        // Adjust (decision 3588, LayoutAdjust): the layout's lines moved, its topology kept, toward each space's target net area
        // with its widths, proportions and doors ({text, inputs?, rules?, options?, north?}). Not applied: {ok, text, spaces, unmet,
        // moved, score, sameTopology, checks, ms}; applying is writing that text (the layout cell, the plan tool).
        // Its requirements are in the score where moving lines can meet them (door, width, area, ratio, a side shared, a façade
        // side, stacking kept) and said in unmet where they need a different cut; checks: {before, after, fixed, stillFailing,
        // broken} compares the layout's checks before and after (north?: true north, else the project's).
        r.Query("adjustLayout", (q, a) =>
        {
            if (LayoutText.Parse((string?)a["text"] ?? "").Shell is { } shellName)
                return Failed($"A layout drawn from a shell is adjusted on the shell's knives: lapin.shell.get(\"{shellName}\").adjust(), or Adjust in the shell's edit mode.");
            // Adjust moves the grid's lines; a polygon block's corners are the user's (docs/plan-space-layout.md §1.12).
            if (LayoutPlan.Of((string?)a["text"] ?? "", Inputs(a["inputs"])) is { Ok: true } sp && sp.Storeys.FirstOrDefault(x => x.Shape != null) is { } shaped)
                return Failed($"Adjust moves the grid's lines; {shaped.Name} has polygon blocks (poly), whose corners stay where they are written. Adjust a layout without poly blocks, or move their corners in the text.");
            var o = AdjustOptions.From(a["options"] as JsonObject, a["rules"] as JsonObject, q.Model);
            o.North = Json.Number(a["north"]) ?? Json.Number((a["options"] as JsonObject)?["north"]) ?? Location.Base(q.Model).NorthAngle ?? 0;
            o.North = LayoutFrames.NorthInGrid(o.North, LayoutFrames.Resolve(LayoutText.Parse((string?)a["text"] ?? "").Frame, q.Model));
            return LayoutAdjust.Run((string?)a["text"] ?? "", Inputs(a["inputs"]), o).ToJson();
        });

        // A layout built into the model, one undo step ({text, inputs?, rules?, name?}; LayoutBuild): walls on its runs by role,
        // floors on each storey's silhouette with the stair's void, rooms found in their walls, outdoor spaces (IfcSpace EXTERNAL)
        // with their own floor, fall and railing or parapet, room separation lines, curtain walls and railings where the roles say;
        // the rooms' doors and windows by function or by rules.openings through the room configurator, the stair block made a stair,
        // the uncovered roof below built as a terrace (rules.terraces: "build"), the roof on the top storey (rules.roof); built again,
        // what it made before is replaced and keeps its GlobalIds (by the spaces each element lies between), doors moved by hand stay.
        // rules: {types, slab, storeys, heights, openings: {room | storey/room | function: [{kind, type, toward | facade, offset,
        // from, count, glazing, sill, key}]}, openingDefaults, glazing, entrance, doorType, windowType, stair: false | {shape,
        // width, type}, outdoor: {id | kind: {kind, covered, slab, fall, edge, edgeHeight}}, terraces, roof: {kind, pitch,
        // overhang, gableOverhang, type, style}}.
        r.Command("buildLayout", "Build space layout", (ctx, a) =>
        {
            // From a shell: the layout's additions written into the shell, built as the shell is (its elements, its ids).
            if (Shell.ShellCompose.Expand(ctx.Model, ctx.Services, (string?)a["text"] ?? "", a["inputs"]) is { } c)
                return Shell.Shells.ApplyComposed(ctx, c, a["rules"] as JsonObject, (string?)a["conflict"], a);
            return LayoutBuild.Build(ctx, a);
        });

        // A layout kept in the project for the plan view's Space layout tool (stage 2, decision 3589): a resource holding its
        // text, so each gesture of the editor is one undo step ({id?, name?, text}; a new one without an id). The notebook's
        // [layout] cells keep their text in the notebook instead.
        r.Class(new(Class, "Space layout", [new("text", "Text", "text", ReadOnly: true)], "#c9a26b", Kind: "resource", Template: false));
        r.Command("saveLayout", "Edit space layout", (ctx, a) =>
        {
            var text = (string?)a["text"] ?? throw new CommandException("The layout's text is missing.");
            if (text.Length > MaxText) throw new CommandException($"A layout's text is at most {MaxText / 1024} kB.");
            var existing = (string?)a["id"] is { Length: > 0 } id
                ? ctx.Model.Get(id) is { Class: Class } e ? e : throw new CommandException("There is no such space layout.")
                : null;
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : existing?.Name ?? NextName(ctx.Model);
            var attrs = existing?.CloneAttrs() ?? [];
            attrs["text"] = text;
            if (existing == null)
            {
                var made = new Entity(ctx.NewId(), Class, name, attrs);
                ctx.Add(made);
                return new JsonObject { ["id"] = made.Id, ["name"] = name, ["created"] = true };
            }
            if (name != existing.Name || (string?)existing.Attrs["text"] != text) ctx.Replace(existing.With(name: name, attrs: attrs));
            return new JsonObject { ["id"] = existing.Id, ["name"] = name, ["created"] = false };
        });
        // {id}: a project's layout taken away (what it built stays; Undo brings it back).
        r.Command("deleteLayout", "Delete space layout", (ctx, a) =>
        {
            var id = (string?)a["id"];
            if (id == null || ctx.Model.Get(id) is not { Class: Class }) throw new CommandException("There is no such space layout.");
            ctx.Remove(id);
            return null;
        });
        // An outdoor space's settings changed in Properties: its floor and railings or parapet made again (OutdoorSpaces).
        OutdoorSpaces.Register(r);
        // Layout styles (docs/plan-shell-volume.md §2.5, stage 5): named rules, in the project and in code.
        LayoutStyles.Register(r);
    }

    /// <summary>The class of a layout kept in the project (its text in <c>text</c>).</summary>
    public const string Class = "LapinSpaceLayout";
    /// <summary>The longest layout text a project keeps.</summary>
    public const int MaxText = 256 * 1024;

    static string NextName(IModelView m)
    {
        var taken = m.OfClass(Class).Select(e => e.Name).ToHashSet();
        for (var i = 1; ; i++) if (!taken.Contains($"Layout {i}")) return $"Layout {i}";
    }

    /// <summary>The notebook's values a layout may name: {name: number} (SI), or {name: {si, unit}} as the calc cells give them.</summary>
    public static Dictionary<string, double> Inputs(JsonNode? n)
    {
        var o = new Dictionary<string, double>(StringComparer.Ordinal);
        if (n is not JsonObject obj) return o;
        foreach (var (k, v) in obj)
        {
            var x = Json.Number(v) ?? (v is JsonObject vo ? Json.Number(vo["si"]) : null);
            if (x is { } d && double.IsFinite(d)) o[k] = d;
        }
        return o;
    }

    /// <summary>Each role's wall thickness (m): {role: 0.30} or {role: {thickness: 0.30}}, as the build's rules.types give them; null when none.</summary>
    public static Dictionary<string, double>? Walls(JsonNode? n)
    {
        if (n is not JsonObject obj) return null;
        var o = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var (k, v) in obj)
            if ((Json.Number(v) ?? (v is JsonObject vo ? Json.Number(vo["thickness"]) : null)) is { } t && t >= 0 && t < 3) o[k] = t;
        return o;
    }

    static JsonArray P(Pt p) => new(Mm.M(p.X), Mm.M(p.Y));
    static JsonArray Loop(Loop l) => new([.. l.Points.Select(p => (JsonNode)P(p))]);

    /// <summary>What a read answers for a layout that cannot be read at all (its shell missing): one error, nothing drawn.</summary>
    static JsonObject Failed(string message) => new()
    {
        ["ok"] = false, ["errors"] = new JsonArray(new JsonObject { ["line"] = 0, ["col"] = 1, ["message"] = message, ["error"] = true }),
        ["warnings"] = new JsonArray(), ["storeys"] = new JsonArray(), ["checks"] = new JsonArray(), ["programme"] = new JsonArray(),
    };

    public static JsonArray Diagnostics(IEnumerable<LayoutDiagnostic> ds) =>
        new([.. ds.Select(d => (JsonNode)new JsonObject { ["line"] = d.Line, ["col"] = d.Col, ["message"] = d.Message })]);

    static string NameOf(LayoutPlan plan, int owner) => owner < 0 ? LayoutText.Outside : plan.Layout.Programme[owner].Id;

    /// <summary>What <c>architecture.readLayout</c> answers.</summary>
    static JsonArray V(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));

    public static JsonObject ToJson(LayoutPlan plan, IReadOnlyList<LayoutCheck>? checks = null)
    {
        var l = plan.Layout;
        var o = new JsonObject
        {
            ["ok"] = plan.Ok,
            ["errors"] = Diagnostics(plan.Diagnostics.Where(d => d.Error)),
            ["warnings"] = Diagnostics(plan.Diagnostics.Where(d => !d.Error)),
            ["title"] = l.Title,
            ["module"] = Mm.M(l.Module),
            // The spaces locked (`locked` on their programme line): Adjust and the editor's gestures leave them (stage 2).
            ["locked"] = new JsonArray([.. l.Programme.Where(p => p.Locked).Select(p => (JsonNode)p.Id)]),
            ["axes"] = new JsonObject
            {
                ["x"] = new JsonArray([.. plan.AxesX.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["at"] = Mm.M(x.At) })]),
                ["y"] = new JsonArray([.. plan.AxesY.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["at"] = Mm.M(x.At) })]),
            },
            ["programme"] = new JsonArray([.. l.Programme.Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.Id, ["kind"] = p.Kind, ["function"] = p.RoomFunction, ["name"] = p.DisplayName, ["target"] = p.Target, ["declared"] = p.Declared, ["locked"] = p.Locked,
            })]),
        };
        // The brief, summarised (brief … lines): read even when the layout does not, so a prompt's repair keeps it.
        o["brief"] = new JsonObject
        {
            ["storeys"] = new JsonArray([.. l.Brief.Select(b => (JsonNode)new JsonObject
            {
                ["storey"] = b.Storey, ["line"] = b.Line, ["text"] = "brief " + LayoutText.BriefText(b),
                ["items"] = new JsonArray([.. b.Items.Select(i => (JsonNode)new JsonObject { ["word"] = i.Word, ["kind"] = i.Kind, ["function"] = i.Function, ["count"] = i.Count, ["area"] = i.Area })]),
            })]),
            ["roof"] = l.BriefRoof,
        };
        if (!plan.Ok) { o["storeys"] = new JsonArray(); o["checks"] = new JsonArray(); return o; }
        o["text"] = LayoutText.Write(l);
        var storeys = new JsonArray();
        foreach (var s in plan.Storeys)
        {
            var so = new JsonObject
            {
                ["name"] = s.Name,
                ["bounds"] = s.Xs.Length > 1 && s.Ys.Length > 1 ? new JsonArray(Mm.M(s.Xs[0]), Mm.M(s.Ys[0]), Mm.M(s.Xs[^1]), Mm.M(s.Ys[^1])) : null,
                ["roomArea"] = Math.Round(s.RoomArea, 4),
                ["outdoorArea"] = Math.Round(s.OutdoorArea, 4),
                ["spaces"] = new JsonArray([.. s.Spaces.Select(sp => (JsonNode)new JsonObject
                {
                    ["id"] = sp.Space.Id, ["kind"] = sp.Space.Kind, ["function"] = sp.Space.RoomFunction, ["name"] = sp.Space.DisplayName,
                    ["target"] = sp.Space.Target, ["area"] = Math.Round(sp.Area, 4), ["connected"] = sp.Connected,
                    ["rects"] = new JsonArray([.. sp.Rects.Select(r => (JsonNode)new JsonArray(Mm.M(r.X1), Mm.M(r.Y1), Mm.M(r.X2), Mm.M(r.Y2)))]),
                    ["outline"] = new JsonArray([.. sp.Outline.Select(x => (JsonNode)Loop(x))]),
                    ["seed"] = P(sp.Seed),
                })]),
                ["segments"] = new JsonArray([.. s.Pieces.Select(p => (JsonNode)new JsonObject
                {
                    ["a"] = P(p.Vertical ? new Pt(p.C, p.From) : new Pt(p.From, p.C)),
                    ["b"] = P(p.Vertical ? new Pt(p.C, p.To) : new Pt(p.To, p.C)),
                    ["low"] = NameOf(plan, p.Low), ["high"] = NameOf(plan, p.High), ["role"] = p.Role, ["override"] = p.Override,
                })]),
                ["runs"] = new JsonArray([.. s.Runs.Select(x => (JsonNode)new JsonObject
                {
                    ["a"] = P(x.A), ["b"] = P(x.B), ["role"] = x.Role, ["key"] = x.Key, ["length"] = Math.Round(x.Length, 4),
                })]),
                ["silhouette"] = new JsonObject
                {
                    ["loops"] = new JsonArray([.. s.Silhouette.Loops.Select(x => (JsonNode)new JsonObject { ["points"] = Loop(x), ["hole"] = x.Hole, ["area"] = Math.Round(x.Area, 4) })]),
                    ["area"] = Math.Round(s.Silhouette.Area, 4),
                    ["tees"] = new JsonArray([.. s.Silhouette.Tees.Select(t => (JsonNode)P(t))]),
                },
            };
            // A shaped storey (polygon blocks, docs/plan-space-layout.md §1.12): its bounds, boundaries and runs from its polygons,
            // an arc's rise beside its ends (positive: bulging to the left of a → b).
            if (s.Shape is { } shape)
            {
                so["shaped"] = true;
                var all = shape.Regions.Values.SelectMany(r => r).SelectMany(r => r.Points()).ToList();
                if (all.Count > 0) so["bounds"] = new JsonArray(Math.Round(all.Min(p => p.X), 6), Math.Round(all.Min(p => p.Y), 6), Math.Round(all.Max(p => p.X), 6), Math.Round(all.Max(p => p.Y), 6));
                so["segments"] = new JsonArray([.. shape.Edges.Select(e => (JsonNode)new JsonObject
                {
                    ["a"] = V(e.A), ["b"] = V(e.B), ["rise"] = Math.Round(e.Rise, 6),
                    ["low"] = NameOf(plan, e.Right), ["high"] = NameOf(plan, e.Left), ["role"] = e.Role, ["override"] = e.Override,
                })]);
                so["runs"] = new JsonArray([.. shape.Walls.Select(w => (JsonNode)new JsonObject
                {
                    ["a"] = V(w.A), ["b"] = V(w.B), ["rise"] = Math.Round(w.Rise, 6), ["role"] = w.Role, ["key"] = w.Key, ["length"] = Math.Round(w.Length, 4),
                })]);
                // Each space's rings with their arcs, what the plan fills.
                var rings = so["spaces"]!.AsArray();
                for (var i = 0; i < s.Spaces.Count; i++)
                    rings[i]!["rings"] = new JsonArray([.. shape.Regions[s.Spaces[i].Index].Select(r => (JsonNode)new JsonObject
                    {
                        ["points"] = new JsonArray([.. r.Corners.Select(p => (JsonNode)V(p))]),
                        ["rises"] = new JsonArray([.. r.Rises.Select(x => (JsonNode)Math.Round(x, 6))]), ["hole"] = r.Hole,
                    })]);
            }
            if (s.Comparison is { } c)
                so["below"] = new JsonObject
                {
                    ["storey"] = c.Below,
                    ["terraces"] = new JsonArray([.. c.Terraces.Select(t => (JsonNode)new JsonObject
                    {
                        ["points"] = Loop(t.Loop), ["area"] = Math.Round(t.Loop.Area, 4), ["outdoor"] = new JsonArray([.. t.Outdoor.Select(x => (JsonNode)x)]),
                    })]),
                    ["cantilevers"] = new JsonArray([.. c.Cantilevers.Select(t => (JsonNode)new JsonObject { ["points"] = Loop(t), ["area"] = Math.Round(t.Area, 4) })]),
                };
            storeys.Add((JsonNode)so);
        }
        o["storeys"] = storeys;
        o["needs"] = new JsonArray([.. l.Needs.Select(n => (JsonNode)new JsonObject { ["need"] = LayoutText.NeedText(n), ["kind"] = n.Kind, ["line"] = n.Line })]);
        if (checks != null)
            o["checks"] = new JsonArray([.. checks.Select(c => (JsonNode)CheckJson(c))]);
        return o;
    }

    /// <summary>A check as the queries answer it: {need, kind, ok, why, level, line, spaces, storeys}.</summary>
    public static JsonObject CheckJson(LayoutCheck c) => new()
    {
        ["need"] = c.Need, ["kind"] = c.Kind, ["ok"] = c.Ok, ["why"] = c.Why, ["level"] = c.Level, ["line"] = c.Line,
        ["spaces"] = new JsonArray([.. c.Spaces.Select(x => (JsonNode)x)]),
        ["storeys"] = new JsonArray([.. c.Storeys.Select(x => (JsonNode)x)]),
    };
}
