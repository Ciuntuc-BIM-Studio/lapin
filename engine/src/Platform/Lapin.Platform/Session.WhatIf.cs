using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A what-if (docs/plan-fem-optimization.md O2): a command run by its own handler on a copy of the model, as a previewed command is
/// (<see cref="Preview"/>), and a reader handed the copy's queries before the copy is given back: the optimisation loop's proposals
/// rechecked on the structural problem with the sections changed, by the same code as Apply, the model untouched. The copy is its own
/// (not the previews'), kept while the model has not changed; one what-if at a time.
/// </summary>
public sealed partial class Session
{
    PreviewCopy? _whatIfCopy;
    readonly Lock _whatIfLock = new();
    [ThreadStatic] static bool _inWhatIf;

    /// <summary>
    /// <paramref name="command"/> with <paramref name="args"/> run on the copy, then <paramref name="read"/> given its queries. A refusal of
    /// the command (or a throw of the reader) is thrown, the copy given back all the same. Null inside a what-if already.
    /// </summary>
    public T? WhatIf<T>(string command, JsonObject args, Func<IQueryContext, T> read) where T : class
    {
        if (_inWhatIf) return null;
        var entry = _catalog.Command(command) ?? throw new CommandException($"Unknown command „{command}”.");
        lock (_whatIfLock)
        {
            var copy = _whatIfCopy ??= new PreviewCopy();
            if (copy.Revision != _store.Revision)
            {
                copy.History = new History(copy.Store);
                copy.History.Load(_store.Entities, _store.Relations);
                copy.Revision = _store.Revision;
            }
            T? result = null;
            _inWhatIf = true;
            try
            {
                copy.History.Execute("What if", edit =>
                {
                    var ctx = new CommandContext(edit, _catalog, new PreviewQuery(this, edit));
                    entry.Handler(ctx, (JsonObject)args.DeepClone());
                    Driven.After(ctx, edit, command);
                    TypeDefaults.Settle(edit);
                    result = read(new WhatIfQuery(this, edit));
                    throw new GiveBack();
                });
            }
            catch (GiveBack) { }
            finally { _inWhatIf = false; }
            return result;
        }
    }

    /// <summary>
    /// The queries on a what-if's copy: its model; the geometry and the measures of what the command changed, and of every element whose
    /// build read something it changed (a beam whose type it changed), built afresh on the copy and kept for the what-if; the rest the session's.
    /// </summary>
    sealed class WhatIfQuery : IQueryContext
    {
        readonly Session _s;
        readonly IEdit _edit;
        readonly HashSet<string> _touched = [];
        readonly Dictionary<string, ElementGeometry?> _built = [];

        public WhatIfQuery(Session s, IEdit edit)
        {
            (_s, _edit) = (s, edit);
            foreach (var c in edit.EntityChanges) _touched.Add(c.Id);
            foreach (var key in TouchedKeys(edit.EntityChanges, edit.RelationChanges)) foreach (var id in s.ReadersOf(key)) _touched.Add(id);
        }

        public IModelView Model => _edit.Model;
        public IServices Services => _s._catalog;

        public ElementGeometry? Geometry(string entityId)
        {
            if (!_touched.Contains(entityId)) return _s.Geometry(entityId);
            if (_built.TryGetValue(entityId, out var had)) return had;
            ElementGeometry? g = null;
            if (_edit.Model.Get(entityId) is { } e && _s.ProducerOf(e) is { } producer)
            {
                try
                {
                    g = producer(e, _edit.Model, _s._catalog);
                    if (g != null) foreach (var f in _s._catalog.All<IGeometryFilter>()) g = f.Apply(e, g, _edit.Model, _s._catalog) ?? g;
                }
                catch (Exception) { g = null; }
            }
            return _built[entityId] = g;
        }

        public string? Title => new QueryContext(_s).Title;
        public string? ProjectPath => _s.Path;
        public ClassDescriptor? Describe(string ifcClass) => _s._catalog.Class(ifcClass);
        public IReadOnlyList<QuantitySet> Quantities(string id) => _touched.Contains(id) ? _s.QuantitiesIn(_edit.Model, id, Geometry) : _s.Quantities(id);
        public CancellationToken Cancellation => _s.Cancellation;
    }
}
