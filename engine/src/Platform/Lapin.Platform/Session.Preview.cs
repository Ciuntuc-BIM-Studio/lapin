using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A command tried before it is made (forum topic 421, decision 1792): Trim, Extend and Fillet show their result in halftone under
/// the cursor before the click. The command runs, by its own handler, on a copy of the model (a store of its own, kept while the
/// model has not changed), in one transaction given back at the end; what it changed is answered as the entities would be after
/// it. Nothing of the session's changes: no undo step, no diff, no journal. The copy's elements read the session's built geometry
/// for whatever the command did not change (a view's lines for a drafted trim), and their own build for what it did.
/// </summary>
public sealed partial class Session
{
    sealed class PreviewCopy
    {
        public long Revision = -1;
        public readonly ModelStore Store = new();
        public History History = null!;
    }

    PreviewCopy? _previewCopy;

    /// <summary>Thrown at the end of a preview's transaction so it is given back.</summary>
    sealed class GiveBack : Exception;

    /// <summary>
    /// <paramref name="command"/> with <paramref name="args"/> as it would leave the model, the model left as it is:
    /// <c>{changed: [{id, type, props, created?}], removed: [ids]}</c>, or <c>{problem}</c> when the command refuses.
    /// </summary>
    public JsonObject Preview(string command, JsonObject args) => OnCopy(command, args, Outcome);

    /// <summary>
    /// <see cref="Preview"/>, and what the change would do to what the model builds (forum topic 404, post 5: a level moved, reviewed
    /// in 3D before it is made): <c>impact: {elements: [{id, type, change, before?, after?, problem?}], counts}</c>. The elements
    /// looked at are those the session's own rebuild would take (whatever read something the command changed,
    /// <see cref="TouchedKeys"/>), built on the copy and set against their builds now; one whose box and problems stay the same is
    /// left out. <c>change</c>: <c>moved</c> (the same size elsewhere: with its level), <c>extended</c>, <c>shortened</c>,
    /// <c>changed</c> (larger one way, smaller another), <c>added</c>, <c>removed</c>, or <c>same</c> with a new <c>problem</c>.
    /// Boxes are <c>[[minX, minY, minZ], [maxX, maxY, maxZ]]</c> in the world. Reads only: no undo step, no diff.
    /// </summary>
    public JsonObject PreviewImpact(string command, JsonObject args) => OnCopy(command, args, edit =>
    {
        var o = Outcome(edit);
        o["impact"] = Impact(edit);
        return o;
    });

    /// <summary>The command run on the copy of the model, <paramref name="answer"/> read from its edit before it is given back.</summary>
    JsonObject OnCopy(string command, JsonObject args, Func<IEdit, JsonObject> answer)
    {
        var entry = _catalog.Command(command) ?? throw new CommandException($"Unknown command „{command}”.");
        var copy = _previewCopy ??= new PreviewCopy();
        if (copy.Revision != _store.Revision)
        {
            copy.History = new History(copy.Store);
            copy.History.Load(_store.Entities, _store.Relations);
            copy.Revision = _store.Revision;
        }
        JsonObject? result = null;
        try
        {
            copy.History.Execute("Preview", edit =>
            {
                var query = new PreviewQuery(this, edit);
                var ctx = new CommandContext(edit, _catalog, query);
                entry.Handler(ctx, (JsonObject)args.DeepClone());
                Driven.After(ctx, edit, command);
                TypeDefaults.Settle(edit);
                result = answer(edit);
                throw new GiveBack();
            });
        }
        catch (GiveBack) { }
        // A refusal (or a module's bug): no preview, and why; the copy was given back by its transaction.
        catch (Exception ex)
        {
            return new JsonObject { ["problem"] = ex.Message };
        }
        // The copy is the model's again (given back), for the next preview.
        return result ?? new JsonObject { ["changed"] = new JsonArray(), ["removed"] = new JsonArray() };
    }

    /// <summary>What moves less than this (m) has not moved; what grows or shrinks less has kept its size.</summary>
    const double ImpactTolerance = 1e-4;

    JsonObject Impact(IEdit edit)
    {
        // What the rebuild after the command would take: the readers of what it touched, and what it changed itself.
        var ids = new List<string>();
        var seen = new HashSet<string>();
        void Take(string id) { if (seen.Add(id)) ids.Add(id); }
        foreach (var key in TouchedKeys(edit.EntityChanges, edit.RelationChanges)) foreach (var id in ReadersOf(key).ToList()) Take(id);
        foreach (var c in edit.EntityChanges) Take(c.Id);
        var elements = new JsonArray();
        var counts = new JsonObject();
        foreach (var k in new[] { "moved", "extended", "shortened", "changed", "added", "removed", "problem" }) counts[k] = 0;
        // The cutters' lists are the model's: let go before and after the copy's builds, so neither reads the other's.
        _catalog.ForgetCutters();
        try
        {
            foreach (var id in ids)
            {
                var now = _store.Get(id);
                var then = edit.Model.Get(id);
                var producerNow = now != null ? ProducerOf(now) : null;
                var producerThen = then != null ? ProducerOf(then) : null;
                if (producerNow == null && producerThen == null) continue;
                var before = producerNow != null ? Geometry(id) : null;
                ElementGeometry? after = null;
                string? failed = null;
                if (then != null && producerThen != null)
                {
                    try
                    {
                        after = producerThen(then, edit.Model, _catalog);
                        if (after != null) foreach (var f in _catalog.All<IGeometryFilter>()) after = f.Apply(then, after, edit.Model, _catalog) ?? after;
                    }
                    catch (Exception ex) { failed = ex.Message; }
                }
                var (b, a) = (BoundsOf(before), BoundsOf(after));
                var change = ChangeOf(b, a);
                var wasSaid = before?.Diagnostics ?? [];
                var problem = failed ?? (after?.Diagnostics ?? []).FirstOrDefault(d => !wasSaid.Contains(d));
                if (change == null && problem == null) continue;
                var o = new JsonObject { ["id"] = id, ["type"] = (then ?? now)!.Class, ["change"] = change ?? "same" };
                if (b is { } bb) o["before"] = Box(bb);
                if (a is { } ab) o["after"] = Box(ab);
                if (problem != null) { o["problem"] = problem; counts["problem"] = (int)counts["problem"]! + 1; }
                if (change != null) counts[change] = (int)counts[change]! + 1;
                elements.Add((JsonNode)o);
            }
        }
        finally { _catalog.ForgetCutters(); }
        return new JsonObject { ["elements"] = elements, ["counts"] = counts, ["considered"] = ids.Count };
    }

    /// <summary>How an element's box changes: null when it does not.</summary>
    internal static string? ChangeOf((Vec3 Min, Vec3 Max)? before, (Vec3 Min, Vec3 Max)? after)
    {
        if (before == null) return after == null ? null : "added";
        if (after is not { } a) return "removed";
        var b = before.Value;
        static bool Near(double x, double y) => Math.Abs(x - y) <= ImpactTolerance;
        if (Near(a.Min.X, b.Min.X) && Near(a.Min.Y, b.Min.Y) && Near(a.Min.Z, b.Min.Z) && Near(a.Max.X, b.Max.X) && Near(a.Max.Y, b.Max.Y) && Near(a.Max.Z, b.Max.Z)) return null;
        var (sb, sa) = (b.Max - b.Min, a.Max - a.Min);
        var grows = sa.X > sb.X + ImpactTolerance || sa.Y > sb.Y + ImpactTolerance || sa.Z > sb.Z + ImpactTolerance;
        var shrinks = sa.X < sb.X - ImpactTolerance || sa.Y < sb.Y - ImpactTolerance || sa.Z < sb.Z - ImpactTolerance;
        return (grows, shrinks) switch { (false, false) => "moved", (true, false) => "extended", (false, true) => "shortened", _ => "changed" };
    }

    static JsonArray Box((Vec3 Min, Vec3 Max) b) =>
        new JsonArray(new JsonArray(R(b.Min.X), R(b.Min.Y), R(b.Min.Z)), new JsonArray(R(b.Max.X), R(b.Max.Y), R(b.Max.Z)));

    static double R(double v) => Math.Round(v, 6);

    static JsonObject Outcome(IEdit edit)
    {
        var changed = new JsonArray();
        var removed = new JsonArray();
        foreach (var c in edit.EntityChanges)
        {
            if (c.After is not { } e) { removed.Add((JsonNode)c.Id); continue; }
            var props = e.CloneAttrs();
            if (e.PredefinedType != null) props["predefinedType"] = e.PredefinedType;
            var o = new JsonObject { ["id"] = e.Id, ["type"] = e.Class, ["props"] = props };
            if (c.Before == null) o["created"] = true;
            changed.Add((JsonNode)o);
        }
        return new JsonObject { ["changed"] = changed, ["removed"] = removed };
    }

    /// <summary>
    /// The queries a previewed command makes: on the copy's model; the geometry of what it has not changed is the session's
    /// (built and kept), of what it has changed built afresh by the class's producer on the copy.
    /// </summary>
    sealed class PreviewQuery(Session s, IEdit edit) : IQueryContext
    {
        public IModelView Model => edit.Model;
        public IServices Services => s._catalog;

        public ElementGeometry? Geometry(string entityId)
        {
            if (!Touched(entityId)) return s.Geometry(entityId);
            if (edit.Model.Get(entityId) is not { } e || s.ProducerOf(e) is not { } producer) return null;
            try
            {
                var g = producer(e, edit.Model, s._catalog);
                if (g != null) foreach (var f in s._catalog.All<IGeometryFilter>()) g = f.Apply(e, g, edit.Model, s._catalog) ?? g;
                return g;
            }
            catch (Exception) { return null; }
        }

        bool Touched(string id)
        {
            foreach (var c in edit.EntityChanges) if (c.Id == id) return true;
            return false;
        }

        public string? Title => new QueryContext(s).Title;
        public string? ProjectPath => s.Path;
        public ClassDescriptor? Describe(string ifcClass) => s._catalog.Class(ifcClass);
        public IReadOnlyList<QuantitySet> Quantities(string id) => Touched(id) ? [] : s.Quantities(id);
        public CancellationToken Cancellation => s.Cancellation;
    }
}
