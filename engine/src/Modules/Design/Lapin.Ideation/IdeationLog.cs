using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ideation;

/// <summary>
/// A board's log of who changed what and why (PR #278's audit log), <b>off by default</b>: an opt-in per board
/// (<c>ideation.setLog</c>), since it keeps people's names and times in the project's file. Its entries live on the board, never
/// on the items, so a removed cell's entries stay; there are at most <see cref="Limit"/> of them (the board's <c>logLimit</c>,
/// else <see cref="DefaultLimit"/>), the oldest dropped first, and <c>ideation.clearLog</c> prunes them. The author is the
/// session's for the call (<see cref="ICommandContext.Author"/>): the computer's user name for the local user, the guest's id in a
/// shared session; never an argument.
/// <para>An entry: <c>{seq, at, author, action, itemId?, itemName?, itemClass?, decision?, summary?, changes?}</c>.</para>
/// </summary>
public static class IdeationLog
{
    public const int DefaultLimit = 500;
    public const int MaxLimit = 10000;

    public static bool On(Entity board) => Ideations.Bool(board.Attrs["log"], false);

    public static int Limit(Entity board) => Json.Number(board.Attrs["logLimit"]) is { } l && l >= 1 ? (int)Math.Min(l, MaxLimit) : DefaultLimit;

    /// <summary>Who the command is by, as the log writes it.</summary>
    public static string Author(ICommandContext ctx) =>
        ctx.Author != History.Me ? ctx.Author : Environment.UserName is { Length: > 0 } u ? u : History.Me;

    public static JsonArray Entries(Entity board) => board.Attrs["logEntries"] as JsonArray ?? [];

    /// <summary>
    /// An entry added to <paramref name="attrs"/> (the board's, being written) when its log is on; nothing otherwise. The caller
    /// writes the board.
    /// </summary>
    public static bool Add(ICommandContext ctx, Entity board, JsonObject attrs, string action, Entity? item, string? decision, string? summary, JsonObject? changes = null)
    {
        if (!Ideations.Bool(attrs["log"], false)) return false;
        var log = attrs["logEntries"] as JsonArray ?? [];
        var seq = (long)(Json.Number(attrs["logSeq"]) ?? 0) + 1;
        var e = new JsonObject { ["seq"] = seq, ["at"] = DateTimeOffset.UtcNow.ToString("O"), ["author"] = Author(ctx), ["action"] = action };
        if (item != null) { e["itemId"] = item.Id; e["itemName"] = item.Name; e["itemClass"] = item.Class; }
        if (!string.IsNullOrWhiteSpace(decision)) e["decision"] = decision.Trim();
        if (!string.IsNullOrWhiteSpace(summary)) e["summary"] = summary.Trim();
        if (changes is { Count: > 0 }) e["changes"] = changes;
        var kept = new JsonArray();
        var limit = Json.Number(attrs["logLimit"]) is { } l && l >= 1 ? (int)Math.Min(l, MaxLimit) : DefaultLimit;
        foreach (var x in log.Skip(Math.Max(0, log.Count + 1 - limit))) kept.Add(x?.DeepClone());
        kept.Add((JsonNode)e);
        attrs["logEntries"] = kept;
        attrs["logSeq"] = seq;
        return true;
    }

    /// <summary>An entry written on the board straight away (an item's command: the board is written beside the item).</summary>
    public static void Write(ICommandContext ctx, Entity board, string action, Entity? item, string? decision, string? summary, JsonObject? changes = null)
    {
        if (!On(board)) return;
        var b = ctx.Model.Get(board.Id) ?? board;
        var attrs = b.CloneAttrs();
        if (Add(ctx, b, attrs, action, item, decision, summary, changes)) ctx.Replace(b.With(attrs: attrs));
    }
}
