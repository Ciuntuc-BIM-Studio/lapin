using Lapin.Package;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Unsaved work list streams each journal and reads only what it shows (memory probe, 19.12.2026: two journals of
/// 170 and 38 MB read whole into JSON trees held the engine at ~2 GB for a 29 KB project). Decision PLACEHOLDER-RECLIST.
/// </summary>
public class RecoveryListTests
{
    /// <summary>Journals in memory that refuse to be read whole: the list must stream them.</summary>
    sealed class StreamOnlyStore : IJournalStore
    {
        public readonly Dictionary<string, List<string>> Files = [];
        public int Streamed;
        sealed class Writer(StreamOnlyStore s, string name) : IJournalWriter
        {
            public void WriteLine(string line) => s.Files[name].Add(line);
            public void Dispose() { }
        }
        public (string Name, IJournalWriter Writer) Create(string fileName) { Files[fileName] = []; return (fileName, new Writer(this, fileName)); }
        public IJournalWriter Append(string name) => new Writer(this, name);
        public IEnumerable<string> Journals() => [.. Files.Keys];
        public bool InUse(string name) => false;
        public bool Holds(string name) => Files.ContainsKey(name);
        public IReadOnlyList<string> ReadLines(string name) => throw new InvalidOperationException("read whole");
        public IEnumerable<string> StreamLines(string name) { Streamed++; return Files[name]; }
        public DateTime LastWrite(string name) => new(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);
        public void Delete(string name) => Files.Remove(name);
        public string? ProjectHash(string path) => null;
        public PackageContent ReadProject(string path) => throw new InvalidOperationException("No project files here.");
    }

    [Fact]
    public void The_list_streams_each_journal_and_reads_only_its_path_time_count_and_last_label()
    {
        var store = new StreamOnlyStore();
        var big = string.Join(",", Enumerable.Range(0, 2000).Select(i => $"{{\"id\":\"e{i}\",\"before\":null,\"after\":{{\"class\":\"IfcWall\",\"attrs\":{{\"label\":\"not this one\",\"op\":\"tx\",\"n\":[{i},[1,[2,[3]]]]}}}},\"order\":{i}}}"));
        store.Files["a.jsonl"] =
        [
            """{"op":"start","at":"2026-12-18T09:30:00+02:00","product":"lapin","path":"/p/house.lapin","sha256":"x"}""",
            """{"op":"tx","label":"Move","entities":[""" + big + """],"relations":[]}""",
            "",
            """{"op":"undo","label":"ignored, not a tx","entities":[]}""",
            """{"label":"Rotate","op":"tx","entities":[]}""",
            "42",
        ];
        store.Files["b.jsonl"] =
        [
            """{"op":"start","at":"2026-12-17T08:00:00Z","path":null,"base":{"entities":[""" + big + """],"relations":[]}}""",
            """{"op":"import","label":"Import","source":{"import":"/x.ifc"}}""",
            """{"op":"tx","label":"Wall","entit""",
        ];
        store.Files["c.jsonl"] = ["""{"op":"start","at":"2026-12-16T08:00:00Z","path":"/p/empty.lapin"}"""];

        var recovery = new Recovery(store, new Fixture().Session);
        var list = recovery.List();

        var a = Assert.Single(list, w => w.File == "a.jsonl");
        Assert.Equal("/p/house.lapin", a.Path);
        Assert.Equal(DateTimeOffset.Parse("2026-12-18T09:30:00+02:00"), a.At);
        Assert.Equal(3, a.Edits);
        Assert.Equal("Rotate", a.LastEdit);

        // Cut off mid-line by a crash: still listed, as before, with what can't be read left out.
        var b = Assert.Single(list, w => w.File == "b.jsonl");
        Assert.Null(b.Path);
        Assert.Equal(0, b.Edits);

        // A journal with no edit is not offered (and is kept within its grace time).
        Assert.DoesNotContain(list, w => w.File == "c.jsonl");
        Assert.True(store.Streamed >= 3);
    }
}
