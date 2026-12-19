using System.Text.Json.Nodes;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Tests for Miro-like Ideation Canvas → Cell Complex → Shell + Per-Element Author/Decision Audit Log + AI/MCP Context.</summary>
public sealed class IdeationBoardTests
{
    [Fact]
    public void Board_CellsToShell_NotesLogicEdges_AuthorAuditLog_AndAiMcpContext()
    {
        var f = new Fixture();

        // 1. Create board with author & decision tracking enabled
        var bRes = (JsonObject)f.Run("board.create", new JsonObject
        {
            ["name"] = "Ground Floor Concept",
            ["storeyId"] = f.Storey,
            ["trackAuthors"] = true,
            ["author"] = "Ionut",
            ["decision"] = "Start P+1E concept ideation",
        })!;
        var boardId = (string)bRes["id"]!;

        // 2. Add two touching cells (Living 5x4 = 20 m², Kitchen 3x4 = 12 m², sharing edge x=5)
        var c1Res = (JsonObject)f.Run("board.addCell", new JsonObject
        {
            ["boardId"] = boardId,
            ["name"] = "Living",
            ["function"] = "Living",
            ["polygon"] = new JsonArray(
                new JsonArray(0.0, 0.0), new JsonArray(5.0, 0.0),
                new JsonArray(5.0, 4.0), new JsonArray(0.0, 4.0)),
            ["roomConfig"] = new JsonObject
            {
                ["doors"] = new JsonArray(new JsonObject { ["side"] = "east", ["width"] = 0.9 }),
                ["finishes"] = new JsonObject { ["floor"] = "Oak parquet" },
            },
            ["author"] = "Ionut",
            ["decision"] = "South-facing living room",
        })!;
        var c1Id = (string)c1Res["id"]!;
        Assert.Equal(20.0, c1Res["area"]!.GetValue<double>(), 2);

        var c2Res = (JsonObject)f.Run("board.addCell", new JsonObject
        {
            ["boardId"] = boardId,
            ["name"] = "Kitchen",
            ["function"] = "Kitchen",
            ["polygon"] = new JsonArray(
                new JsonArray(5.0, 0.0), new JsonArray(8.0, 0.0),
                new JsonArray(8.0, 4.0), new JsonArray(5.0, 4.0)),
            ["author"] = "Ana",
        })!;
        var c2Id = (string)c2Res["id"]!;

        // 3. Update cell status & record decision by second author
        f.Run("board.updateCell", new JsonObject
        {
            ["id"] = c1Id,
            ["status"] = "approved",
            ["author"] = "Radu",
            ["decision"] = "Client approved living area",
        });

        // 4. Add Miro-style decision card & logic connector
        var nRes = (JsonObject)f.Run("board.addNote", new JsonObject
        {
            ["boardId"] = boardId,
            ["kind"] = "decision",
            ["title"] = "Open kitchen pass-through",
            ["text"] = "Keep 2.4m opening between Living and Kitchen",
            ["x"] = 2.0,
            ["y"] = 6.0,
            ["linkedCellIds"] = new JsonArray((JsonNode)c1Id, (JsonNode)c2Id),
            ["author"] = "Ana",
        })!;
        var noteId = (string)nRes["id"]!;

        f.Run("board.connect", new JsonObject
        {
            ["boardId"] = boardId,
            ["fromId"] = c1Id,
            ["toId"] = c2Id,
            ["kind"] = "flow",
            ["label"] = "Direct service access",
            ["author"] = "Ana",
        });

        // 5. Derive Cell Complex -> Shell silhouette & touching adjacencies
        var shell = (JsonObject)f.Session.Query("board.toShell", new JsonObject { ["boardId"] = boardId })!;
        Assert.Equal(2, shell["cellCount"]!.GetValue<int>());
        Assert.Equal(32.0, shell["totalArea"]!.GetValue<double>(), 2);
        Assert.Equal(6, shell["shellEdges"]!.AsArray().Count);
        Assert.Single(shell["interiorEdges"]!.AsArray());
        Assert.Single(shell["adjacencies"]!.AsArray());

        // 6. Query AI / MCP context (structured JSON + Markdown narrative)
        var ctx = (JsonObject)f.Session.Query("board.context", new JsonObject { ["boardId"] = boardId })!;
        var md = (string)ctx["markdown"]!;
        Assert.Contains("# Ideation Board: Ground Floor Concept", md);
        Assert.Contains("**Living**", md);
        Assert.Contains("Living ↔ Kitchen", md);
        Assert.Contains("Client approved living area", md);
        Assert.Single(ctx["decisions"]!.AsArray());

        // 7. Query Author & Decision Audit Log with filters (coordination & PM)
        var raduLog = (JsonObject)f.Session.Query("board.auditLog", new JsonObject { ["boardId"] = boardId, ["author"] = "Radu" })!;
        Assert.Single(raduLog["entries"]!.AsArray());
        var decLog = (JsonObject)f.Session.Query("board.auditLog", new JsonObject { ["boardId"] = boardId, ["onlyDecisions"] = true })!;
        Assert.True(decLog["entries"]!.AsArray().Count >= 4);

        // 8. Toggle audit tracking off -> subsequent updates do NOT append new audit entries
        f.Run("board.setAuditTracking", new JsonObject { ["boardId"] = boardId, ["enabled"] = false });
        var beforeCount = ((JsonObject)f.Session.Query("board.auditLog", new JsonObject { ["boardId"] = boardId, ["elementId"] = c2Id })!)["entries"]!.AsArray().Count;
        f.Run("board.updateCell", new JsonObject { ["id"] = c2Id, ["status"] = "locked", ["author"] = "Ionut" });
        var afterCount = ((JsonObject)f.Session.Query("board.auditLog", new JsonObject { ["boardId"] = boardId, ["elementId"] = c2Id })!)["entries"]!.AsArray().Count;
        Assert.Equal(beforeCount, afterCount);

        // Clean up note
        f.Run("board.removeItem", new JsonObject { ["id"] = noteId });
        Assert.Null(f.Model.Get(noteId));
    }
}
