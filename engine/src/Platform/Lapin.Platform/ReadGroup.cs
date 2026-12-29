namespace Lapin.Platform;

/// <summary>
/// A set of reads many builds share, kept once (forum topic 391, decision 2345). A value worked out once per model revision and
/// read by many elements (a storey's free space, which every room of it reads; a class's cutters, which every wall reads) noted
/// what it read in each of its readers' own sets: a 28-storey tower's 1,558 rooms each held the 20,000 reads of their storey's
/// free space, 32 million strings in all, and the session's index of who reads what as many again, 2.1 GB of the engine's
/// 3.1 GB after opening a 2.8 MB file. A build now keeps the group by reference (<c>TrackingView.Use</c>); the session indexes
/// a group's keys once, and its readers by the group, so an edit that touches one of its keys builds every reader again, as before.
/// Never changed once made.
/// </summary>
public sealed class ReadGroup(HashSet<string> keys)
{
    /// <summary>A group this small is copied into its reader's own reads (the index's entries cost less than the group's).</summary>
    public const int CopyUpTo = 32;

    public IReadOnlyCollection<string> Keys => keys;
    public int Count => keys.Count;
    public bool Contains(string key) => keys.Contains(key);

    sealed record Stamped(long Revision, (ulong A, ulong B)? Stamp);
    Stamped? _stamp;

    /// <summary>
    /// The stamp of its keys at a model revision (<c>Session.StampOf</c>), worked out once per revision however many builds take
    /// the group: stamping each room's copy of its storey's 20,000 reads was a third of opening a tower.
    /// </summary>
    public (ulong A, ulong B)? StampAt(long revision, Func<IEnumerable<string>, (ulong A, ulong B)?> stamp)
    {
        var s = Volatile.Read(ref _stamp);
        if (s != null && s.Revision == revision) return s.Stamp;
        s = new Stamped(revision, stamp(keys));
        Volatile.Write(ref _stamp, s);
        return s.Stamp;
    }
}
