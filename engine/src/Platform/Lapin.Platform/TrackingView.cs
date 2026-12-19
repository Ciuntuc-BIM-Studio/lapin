using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The model as a geometry producer sees it, noting everything it reads: the
/// entities it asked for (their attributes), the entities whose relationships
/// it walked (<see cref="RelationsKey"/>: a different thing — a storey's
/// elevation is not its list of walls) and the classes it listed. An
/// element's geometry is rebuilt exactly when an edit touches one of these,
/// so modules never declare their dependencies.
/// </summary>
sealed class TrackingView(IModelView inner) : IModelView
{
    public HashSet<string> Read { get; } = [];

    /// <summary>
    /// The shared sets of reads it took whole (<see cref="ReadGroup"/>: a storey's free space, a class's cutters at a revision),
    /// by reference rather than copied into <see cref="Read"/>; null: none.
    /// </summary>
    public HashSet<ReadGroup>? Groups { get; private set; }

    /// <summary>A shared set of reads taken whole: a small one copied, a large one kept by reference (decision 2345).</summary>
    public void Use(ReadGroup group)
    {
        if (group.Count <= ReadGroup.CopyUpTo) Read.UnionWith(group.Keys);
        else (Groups ??= new HashSet<ReadGroup>(ReferenceEqualityComparer.Instance)).Add(group);
    }

    /// <summary>What it read, as one shared set: its own reads and its groups' (for a cache's value that many builds read).</summary>
    public ReadGroup ToGroup()
    {
        if (Groups == null) return new ReadGroup(Read);
        var all = new HashSet<string>(Read);
        foreach (var g in Groups) all.UnionWith(g.Keys);
        return new ReadGroup(all);
    }

    /// <summary>The model it reads (a view nested in it, as <see cref="RevisionCache{T}"/> records with, reads this, so its reads are its own).</summary>
    public IModelView Inner => inner;

    public static string ClassKey(string ifcClass) => "class:" + ifcClass;
    public static string RelationsKey(string id) => "rel:" + id;

    public Entity? Get(string id) { Read.Add(id); return inner.Get(id); }
    public Relation? GetRelation(string id) { Read.Add(id); return inner.GetRelation(id); }
    public IEnumerable<Entity> Entities { get { Read.Add("class:*"); return inner.Entities; } }
    public IEnumerable<Relation> Relations { get { Read.Add("class:*"); return inner.Relations; } }
    public IEnumerable<Entity> OfClass(string @class) { Read.Add(ClassKey(@class)); return inner.OfClass(@class); }
    /// <summary>A class's entities under a narrower key than the class's: what reads them says itself what it depends on.</summary>
    public IEnumerable<Entity> OfClassUnder(string @class, string key) { Read.Add(key); return inner.OfClass(@class); }
    /// <summary>The key touched when an element of a class gets, changes or loses its own cut priority.</summary>
    public static string CutKey(string ifcClass) => "cut:" + ifcClass;
    public IEnumerable<Relation> RelationsOf(string id, string? relationClass = null) { Read.Add(RelationsKey(id)); return inner.RelationsOf(id, relationClass); }
    public IEnumerable<Relation> RelatedBy(string id, string? relationClass = null) { Read.Add(RelationsKey(id)); return inner.RelatedBy(id, relationClass); }
    public int Order(string id) => inner.Order(id);
    public long Revision => inner.Revision;
}

/// <summary>What a module's build notes it read, beyond the entities it asks for (a key of its own).</summary>
public static class BuildReads
{
    /// <summary>
    /// A key no stamp tells (it has a ':' the store does not know): a build that read it is never taken again later, by the
    /// session's earlier builds nor by the cutters kept from one revision to the next (docs/plan-boolean-cache.md).
    /// </summary>
    public static void Untold(IModelView m, string key) { if (m is TrackingView tv) tv.Read.Add(key); }
}
