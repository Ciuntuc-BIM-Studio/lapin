using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Documents;
using Lapin.Scripting;

namespace Lapin.Engine.Tests;

/// <summary>
/// A notebook as a calculation note (docs/plan-python-notebook-2.md stage 6, decision 3513): <c>document.fromNotebook</c> makes a
/// document of a project's notebook (its Markdown as headings, paragraphs and lists, its result cells as result blocks), and made
/// again keeps the document's id, the blocks the user added after the cell they followed, and a cell's hand-edited blocks.
/// </summary>
public sealed class NotebookNoteTests
{
    static Fixture New()
    {
        var f = new Fixture(new ArchitectureModule(), new ScriptingModule());
        f.Run("storey.create", []);
        return f;
    }

    static JsonObject Cell(string kind, string id, string source = "") => new() { ["kind"] = kind, ["id"] = id, ["source"] = source };

    static JsonArray Cells(string intro = "# Beam check\nThe **loads** on the beams.") =>
    [
        Cell("markdown", "intro", intro),
        Cell("code", "calc", "lapin.out.value('q', 12, 'kN/m')"),
        Cell("result", "loads"),
        Cell("prompt", "ask", "make a table"),
        Cell("refs", "refs", "beams = lapin.ref.elements('x')"),
        Cell("markdown", "end", "- checked\n- signed"),
    ];

    static JsonObject Make(Fixture f, JsonArray cells, string source = "project:calc.py") =>
        (JsonObject)f.Run("document.fromNotebook", new JsonObject { ["source"] = source, ["cells"] = cells, ["lang"] = "en" })!;

    static JsonArray Blocks(Fixture f, string id) => (JsonArray)f.Model.Get(id)!.Attrs["blocks"]!;

    static List<string> Kinds(JsonArray blocks) => blocks.Select(b => (string)b!["kind"]! + ":" + ((string?)b!["text"] ?? (string?)b["source"] ?? string.Join("|", (b["items"] as JsonArray ?? []).Select(x => (string?)x)))).ToList();

    [Fact]
    public void A_notebook_becomes_a_document_of_its_text_and_results()
    {
        var f = New();
        var r = Make(f, Cells());
        Assert.True((bool)r["created"]!);
        var id = (string)r["id"]!;
        var doc = f.Model.Get(id)!;
        Assert.Equal("calc", doc.Name);
        Assert.Equal("project:calc.py", doc.Str(NotebookNote.NotebookKey));
        Assert.Equal(["heading:Beam check", "paragraph:The **loads** on the beams.", "result:script:calc.py#loads", "list:checked|signed"], Kinds(Blocks(f, id)));
        Assert.All(Blocks(f, id), b => Assert.NotNull((string?)b!["nb"]));
        // It is an ordinary document: previewed with the result marked as missing until the cell runs.
        var preview = (JsonObject)f.Session.Query("document.preview", new JsonObject { ["id"] = id })!;
        Assert.Equal(["result:script:calc.py#loads"], ((JsonArray)preview["missing"]!).Select(x => (string)x!));
        // Undo takes the whole note away, in one step.
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));

        // A notebook saved nowhere has no results a document can show.
        Assert.Throws<CommandException>(() => Make(f, Cells(), "mine:loose.py"));
        Assert.Throws<CommandException>(() => Make(f, [Cell("markdown", "bad id", "x")]));
    }

    [Fact]
    public void A_calculation_cell_becomes_its_lines_with_their_values()
    {
        // Decision 3506: each line as the notebook shows it; a later calculation cell reads the values of one above it, and the
        // values the cell read from Python at its last run come with it.
        var f = New();
        var cells = new JsonArray
        {
            Cell("calc", "loads", "# Beam B1\nL = 6.0 m\nq = 12 kN/m  # from the slab"),
            new JsonObject { ["kind"] = "calc", ["id"] = "beam", ["source"] = "M = q·L²/8\nk = n * 2\nbad = L + q", ["inputs"] = new JsonObject { ["n"] = 3.0 } },
        };
        var id = (string)Make(f, cells)["id"]!;
        Assert.Equal(
        [
            "paragraph:Beam B1", "paragraph:L = 6.0 m", "paragraph:q = 12 kN/m — from the slab",
            "paragraph:M = q·L²/8 = 12.0 kN/m · (6.0 m)² / 8 = 54.0 kNm", "paragraph:k = n·2 = 3 · 2 = 6",
            "paragraph:bad = L + q — Adding a length (m) and a force per length (kN/m): the units do not match.",
        ], Kinds(Blocks(f, id)));
        Assert.Equal(["loads", "loads", "loads", "beam", "beam", "beam"], Blocks(f, id).Select(b => (string)b!["nb"]!));
    }

    [Fact]
    public void Made_again_it_keeps_its_id_the_users_blocks_and_hand_edited_cells()
    {
        var f = New();
        var id = (string)Make(f, Cells())["id"]!;
        var blocks = (JsonArray)Blocks(f, id).DeepClone();
        // The user adds a paragraph after the result, and one before everything; edits the closing list.
        blocks.Insert(3, new JsonObject { ["kind"] = "paragraph", ["text"] = "Checked by: me" });
        blocks.Insert(0, new JsonObject { ["kind"] = "toc" });
        var list = (JsonObject)blocks[^1]!;
        list["items"] = new JsonArray("checked", "signed", "stamped");
        f.Run("document.update", new JsonObject { ["id"] = id, ["blocks"] = blocks });

        var again = Make(f, Cells("# Beam check, again\nNew text."));
        Assert.False((bool)again["created"]!);
        Assert.Equal(id, (string)again["id"]!);
        Assert.Equal(2, (int)again["added"]!);
        Assert.Equal(["end"], ((JsonArray)again["kept"]!).Select(x => (string)x!));
        Assert.Equal(["toc:", "heading:Beam check, again", "paragraph:New text.", "result:script:calc.py#loads", "paragraph:Checked by: me", "list:checked|signed|stamped"], Kinds(Blocks(f, id)));

        // A cell gone from the notebook: its blocks go, what the user added after it stays.
        var fewer = new JsonArray(Cell("markdown", "intro", "# Only this"), Cell("markdown", "end", "- checked\n- signed"));
        Make(f, fewer);
        Assert.Equal(["toc:", "heading:Only this", "list:checked|signed|stamped", "paragraph:Checked by: me"], Kinds(Blocks(f, id)));

        // A copy is the user's own; Update from template says where the note comes from.
        var copy = (string)f.Run("document.duplicate", new JsonObject { ["id"] = id })!["id"]!;
        Assert.Null(f.Model.Get(copy)!.Str(NotebookNote.NotebookKey));
        Assert.Contains("Make a document", Assert.Throws<CommandException>(() => f.Run("document.refresh", new JsonObject { ["id"] = id })).Message);
    }

    [Fact]
    public void A_blocks_hash_ignores_its_marks_and_its_keys_order()
    {
        var a = new JsonObject { ["kind"] = "heading", ["level"] = 2, ["text"] = "A" };
        var b = new JsonObject { ["text"] = "A", ["nb"] = "x", ["kind"] = "heading", ["level"] = 2, ["nbHash"] = "y" };
        Assert.Equal(NotebookNote.Hash(a), NotebookNote.Hash(b));
        Assert.NotEqual(NotebookNote.Hash(a), NotebookNote.Hash(new JsonObject { ["kind"] = "heading", ["level"] = 2, ["text"] = "B" }));
        Assert.Equal("calc", NotebookNote.NameOf("project:calc.py"));
    }
}
