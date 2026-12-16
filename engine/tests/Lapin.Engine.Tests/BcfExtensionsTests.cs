using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Platform;
using Lapin.Platform.Cde.Remarks;

namespace Lapin.Engine.Tests;

/// <summary>
/// The project's remark lists (forum topic 500): the people a remark is assigned to (name, e-mail, role) and the types, statuses,
/// priorities, labels and stages, kept with the project, written to a BCF file's extensions (2.1: extensions.xsd named by
/// project.bcfp; 3.0: extensions.xml, after buildingSMART's schemas) and read back from one, so they travel with the file.
/// </summary>
public sealed class BcfExtensionsTests
{
    static Fixture F() => new(new ArchitectureModule());

    static readonly BcfExtensions Lists = new(["Issue", "Clash", "Fault"], ["Open", "Closed"], ["Low", "High"], ["Architecture", "MEP"],
        ["ana@office.ro", "Dan Pop"], ["Permit", "Tender"]);

    static Dictionary<string, string> Entries(byte[] zip)
    {
        using var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        return z.Entries.ToDictionary(e => e.FullName, e => { using var s = new StreamReader(e.Open()); return s.ReadToEnd(); });
    }

    static byte[] Zip(params (string Name, string Text)[] files)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, text) in files)
            {
                using var s = zip.CreateEntry(name).Open();
                s.Write(Encoding.UTF8.GetBytes(text));
            }
        return ms.ToArray();
    }

    static void AssertSame(BcfExtensions a, BcfExtensions? b)
    {
        Assert.NotNull(b);
        Assert.Equal(a.Types, b!.Types);
        Assert.Equal(a.Statuses, b.Statuses);
        Assert.Equal(a.Priorities, b.Priorities);
        Assert.Equal(a.Labels, b.Labels);
        Assert.Equal(a.Users, b.Users);
        Assert.Equal(a.Stages, b.Stages);
    }

    [Fact]
    public void A_21_file_writes_its_lists_to_extensions_xsd_named_by_project_bcfp_and_reads_them_back()
    {
        var bytes = BcfWriter.Write(new BcfFile(Bcf.Version21, [], Lists));
        var entries = Entries(bytes);
        Assert.Contains("<ExtensionSchema>extensions.xsd</ExtensionSchema>", entries["project.bcfp"]);
        var xsd = entries["extensions.xsd"];
        Assert.Contains("<xs:redefine schemaLocation=\"markup.xsd\">", xsd);
        Assert.Contains("<xs:simpleType name=\"UserIdType\">", xsd);
        Assert.Contains("<xs:enumeration value=\"ana@office.ro\" />", xsd);
        AssertSame(Lists, BcfReader.Read(bytes).Extensions);
    }

    [Fact]
    public void A_30_file_writes_its_lists_to_extensions_xml_in_the_schemas_order_and_reads_them_back()
    {
        var bytes = BcfWriter.Write(new BcfFile(Bcf.Version30, [], Lists));
        var xml = Entries(bytes)["extensions.xml"];
        string[] order = ["<TopicTypes>", "<TopicStatuses>", "<Priorities>", "<TopicLabels>", "<Users>", "<Stages>"];
        var at = order.Select(x => xml.IndexOf(x, StringComparison.Ordinal)).ToList();
        Assert.All(at, i => Assert.True(i >= 0));
        Assert.Equal(at.OrderBy(i => i), at);
        Assert.DoesNotContain("project.bcfp", Entries(bytes).Keys);
        AssertSame(Lists, BcfReader.Read(bytes).Extensions);
    }

    [Fact]
    public void A_file_without_lists_writes_no_extensions()
    {
        var keys = Entries(BcfWriter.Write(new BcfFile(Bcf.Version21, []))).Keys;
        Assert.DoesNotContain("extensions.xsd", keys);
        Assert.DoesNotContain("project.bcfp", keys);
        Assert.Null(BcfReader.Read(BcfWriter.Write(new BcfFile(Bcf.Version21, []))).Extensions);
    }

    [Fact]
    public void Another_tools_21_extensions_read_as_buildingSMART_samples_them()
    {
        // The sample of BCF-XML 2.1's Extension Schemas, as tools write it (the schema named by project.bcfp, in any folder case).
        var bytes = Zip(
            ("bcf.version", """<?xml version="1.0" encoding="utf-8"?><Version VersionId="2.1"><DetailedVersion>2.1</DetailedVersion></Version>"""),
            ("project.bcfp", """<?xml version="1.0" encoding="utf-8"?><ProjectExtension><Project ProjectId="p1"><Name>House</Name></Project><ExtensionSchema>Extensions.xsd</ExtensionSchema></ProjectExtension>"""),
            ("Extensions.xsd", """
                <?xml version="1.0" encoding="UTF-8"?>
                <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
                  <xs:redefine schemaLocation="markup.xsd">
                    <xs:simpleType name="TopicType"><xs:restriction base="TopicType"><xs:enumeration value="Comment"/><xs:enumeration value="Issue"/><xs:enumeration value="Request"/></xs:restriction></xs:simpleType>
                    <xs:simpleType name="TopicStatus"><xs:restriction base="TopicStatus"><xs:enumeration value="Open"/><xs:enumeration value="In Progress"/><xs:enumeration value="ReOpened"/></xs:restriction></xs:simpleType>
                    <xs:simpleType name="Priority"><xs:restriction base="Priority"><xs:enumeration value="1"/><xs:enumeration value="2"/></xs:restriction></xs:simpleType>
                    <xs:simpleType name="UserIdType"><xs:restriction base="UserIdType"><xs:enumeration value="karl@mustermann.de"/></xs:restriction></xs:simpleType>
                  </xs:redefine>
                </xs:schema>
                """));
        var x = BcfReader.Read(bytes).Extensions!;
        Assert.Equal(["Comment", "Issue", "Request"], x.Types);
        Assert.Equal(["Open", "In Progress", "ReOpened"], x.Statuses);
        Assert.Equal(["1", "2"], x.Priorities);
        Assert.Equal(["karl@mustermann.de"], x.Users);
        Assert.Empty(x.Labels);
    }

    [Fact]
    public void The_projects_lists_are_set_in_one_step_and_offered_by_the_list()
    {
        var f = F();
        f.Run("remarks.setLists", new JsonObject
        {
            ["types"] = new JsonArray("Issue", "Fault", " fault ", ""),
            ["labels"] = new JsonArray("MEP"),
            ["people"] = new JsonArray(new JsonObject { ["name"] = "Ana Pérez", ["email"] = "ana@office.ro", ["role"] = "Architect" }, new JsonObject { ["name"] = "Dan Pop" }),
        });
        var list = (JsonObject)f.Session.Query("remarks.list", [])!;
        // Trimmed, each once (ignoring case), nothing empty; the lists not set stay Lapin's.
        Assert.Equal(["Issue", "Fault"], ((JsonArray)list["types"]!).Select(x => (string)x!));
        Assert.Equal(Remarks.Statuses, ((JsonArray)list["statuses"]!).Select(x => (string)x!));
        Assert.Equal(["MEP"], ((JsonArray)list["labels"]!).Select(x => (string)x!));
        var people = (JsonArray)list["people"]!;
        Assert.Equal(2, people.Count);
        Assert.Equal("ana@office.ro", (string?)people[0]!["id"]);
        Assert.Equal("Dan Pop", (string?)people[1]!["id"]);
        // An empty list gives Lapin's back.
        f.Run("remarks.setLists", new JsonObject { ["types"] = new JsonArray() });
        Assert.Equal(Remarks.Types, ((JsonArray)((JsonObject)f.Session.Query("remarks.list", [])!)["types"]!).Select(x => (string)x!));
        // One undo step each.
        f.Session.Undo();
        Assert.Equal(["Issue", "Fault"], Remarks.ListsOf(f.Model).Types);
    }

    [Fact]
    public void An_export_carries_the_lists_with_what_its_remarks_use_and_an_import_adds_the_new_ones()
    {
        var f = F();
        f.Run("remarks.setLists", new JsonObject
        {
            ["priorities"] = new JsonArray("P1", "P2"),
            ["people"] = new JsonArray(new JsonObject { ["name"] = "Ana Pérez", ["email"] = "ana@office.ro" }),
        });
        f.Run("remarks.create", new JsonObject { ["title"] = "Duct through beam", ["priority"] = "P1", ["assignedTo"] = "ana@office.ro", ["labels"] = new JsonArray("MEP"), ["author"] = "ionut" });
        var file = Remarks.Export(f.Model, []);
        var x = file.Extensions!;
        Assert.Equal(["P1", "P2"], x.Priorities);
        Assert.Contains("ana@office.ro", x.Users);
        // What the remark uses is in the lists too, so a 2.1 file is valid against its own schema.
        Assert.Contains("MEP", x.Labels);
        Assert.Contains("ionut", x.Users);
        Assert.Equal(Remarks.Statuses, x.Statuses);

        // Another project reads it: the lists' new values and people come in, in the same undo step as the topics.
        var g = F();
        g.Run("remarks.setLists", new JsonObject { ["people"] = new JsonArray(new JsonObject { ["name"] = "Ana", ["email"] = "ANA@office.ro" }) });
        g.Session.Edit("Import", e => Remarks.Import(e, BcfReader.Read(BcfWriter.Write(file))));
        var lists = Remarks.ListsOf(g.Model);
        Assert.Equal(["Low", "Normal", "High", "Critical", "P1", "P2"], lists.Priorities);
        Assert.Contains("MEP", lists.Labels);
        // Ana is known by her e-mail (any case): kept as she was; ionut is new.
        Assert.Equal(["Ana", "ionut"], lists.People.Select(p => p.Name));
        g.Session.Undo();
        Assert.Empty(Remarks.ListsOf(g.Model).Labels);
        Assert.Empty(Remarks.All(g.Model));
    }
}
