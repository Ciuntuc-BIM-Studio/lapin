using System.Text.Json.Nodes;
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
    public JsonObject Preview(string command, JsonObject args)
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
                result = Outcome(edit);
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
