using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Host;

/// <summary>
/// The hub's part documents (docs/plan-parts-editor-window.md §2.1, decision 5295, stage P1): the Parts editor window's models, each a
/// session of its own beside the project's. A call goes to one when its connection is bound to it (<c>session.bind</c>, which the part
/// window sends first) or when it names it (<c>document: "part:1"</c>, at the top of the message or in its params); every other call
/// goes to the project, as it always did, so scripts, the MCP bridge and Python are unchanged. A document's diffs go only to the
/// connections bound to it, the project's only to the others. One gate for all: a part's call and the project's never run together.
/// A guest of a shared session never reaches a part document (<c>document</c>, <c>session.bind</c> or <c>part.*</c>: "Only the host can do that.").
/// </summary>
public sealed partial class EngineHub
{
    public PartDocuments PartDocs { get; }

    /// <summary>The calls a part document answers; the rest (projects, files, sharing, the CDE…) are the project's window's.</summary>
    static readonly string[] PartDocumentPrefixes = ["doc.", "session.", "view.", "quantities.", "mesh.", "export."];

    /// <summary>What a call a part document does not answer is told.</summary>
    public const string NotInPart = "A part document does not do that: do it in the project's window.";

    /// <summary>The part document a call goes to (null: the project): the one it names, else the one its connection is bound to.</summary>
    static string? DocumentOf(string text, Client? client)
    {
        var bound = client?.Document;
        // Cheap test first: a call that names no document keeps its connection's.
        if (!text.Contains("\"document\"", StringComparison.Ordinal)) return bound;
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(text) is not JsonObject o) return bound;
            var named = o["document"] ?? (o["params"] as JsonObject)?["document"];
            if (named is not JsonValue v || !v.TryGetValue<string>(out var d)) return bound;
            return d is "" or "project" ? null : d;
        }
        catch (System.Text.Json.JsonException) { return bound; }
    }

    static string? MethodOf(string text)
    {
        try { return System.Text.Json.Nodes.JsonNode.Parse(text) is JsonObject o && o["method"] is JsonValue mv && mv.TryGetValue<string>(out var m) ? m : null; }
        catch (System.Text.Json.JsonException) { return null; }
    }

    static JsonNode? IdOf(string text)
    {
        try { return System.Text.Json.Nodes.JsonNode.Parse(text) is JsonObject o ? o["id"]?.DeepClone() : null; }
        catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>One call to a part document: its dispatcher's answer; its diff to the document's windows only.</summary>
    async Task<byte[]?> HandlePart(string text, Client? client, Caller caller, string document)
    {
        // A guest of a shared session, or a page of another site, never reaches a part document.
        if (caller.Remote || client?.Web != null) return BinaryFrame.Encode(new Reply(IdOf(text), null, "Only the host can do that."));
        var method = MethodOf(text) ?? "";
        if (!PartDocumentPrefixes.Any(x => method.StartsWith(x, StringComparison.Ordinal)))
            return BinaryFrame.Encode(new Reply(IdOf(text), null, NotInPart));
        using var working = Idle?.Begin();
        await _gate.WaitAsync();
        try
        {
            if (PartDocs.Get(document) is not { } d) return BinaryFrame.Encode(new Reply(IdOf(text), null, PartDocuments.Closed));
            d.Dispatcher.Progress = client is SocketClient asking ? o => asking.Post(new JsonObject { ["event"] = "progress", ["data"] = o }.ToJsonString()) : null;
            var (reply, diff) = await d.Dispatcher.HandleAsync(text, caller);
            d.Dispatcher.Progress = null;
            foreach (var frame in d.Dispatcher.TakeCallerFrames()) client?.Post(frame);
            if (diff != null)
            {
                BroadcastPart(d, diff);
                // The project's windows show the part's name and whether it has changes not loaded: told when either moved.
                var now = (d.Name, d.Changed);
                if (d.Told != now) { d.Told = now; TellProjectWindows(); }
            }
            return reply;
        }
        finally { _gate.Release(); }
    }

    /// <summary>A part document's diff to the connections bound to it (none of the project's, no guest).</summary>
    void BroadcastPart(PartDocument d, Diff diff)
    {
        foreach (var part in d.Dispatcher.Parts(diff))
        {
            byte[]? frame = null;
            foreach (var c in Clients())
                if (c.Document == d.Id && (frame ??= d.Dispatcher.TryDiffFrame(part, History.Me)) is { } f) c.Post(f);
        }
    }

    /// <summary>An event to the connections bound to a part document.</summary>
    void TellPart(string document, string name, JsonNode data)
    {
        var text = new JsonObject { ["event"] = name, ["data"] = data }.ToJsonString();
        foreach (var c in Clients().Where(c => c.Document == document)) c.Post(text);
    }

    /// <summary>
    /// The open part documents told to the project's own windows (not a guest, not a site, not a part window): the chips of the tabs'
    /// row (docs/plan-parts-editor-window.md §4.1) follow them.
    /// </summary>
    void TellProjectWindows()
    {
        foreach (var d in PartDocs.Open) d.Told = (d.Name, d.Changed);
        var text = new JsonObject { ["event"] = "part.documents", ["data"] = PartDocs.List() }.ToJsonString();
        foreach (var c in Clients().Where(c => c.Document == null && c.Web == null && !c.Caller.Remote)) c.Post(text);
    }

    /// <summary>
    /// The project the part windows load into, told to them when it changed (made, opened or saved: stage P6, a part opened with no
    /// project offers Load into project once one is open).
    /// </summary>
    void TellPartWindowsProject()
    {
        var text = new JsonObject { ["event"] = "part.project", ["data"] = PartDocs.ProjectState() }.ToJsonString();
        foreach (var c in Clients().Where(c => c.Document != null)) c.Post(text);
    }

    /// <summary>A part document's module results delivered between calls, as the project's are (<see cref="Deliveries"/>).</summary>
    async Task PartDeliveries(PartDocument d)
    {
        await _gate.WaitAsync();
        try
        {
            if (PartDocs.Get(d.Id) != d) return;
            foreach (var o in d.Session.TakeDeliveries())
                if (o.Diff != null) BroadcastPart(d, o.Diff);
        }
        catch (Exception ex) { Console.Error.WriteLine($"[engine] {ex}"); }
        finally { _gate.Release(); }
    }

    /// <summary>The host's own part calls (session.bind, part.*), under the gate.</summary>
    async Task<JsonNode?> PartCall(string method, JsonObject p, Client? client)
    {
        await _gate.WaitAsync();
        try
        {
            switch (method)
            {
                case "session.bind":
                {
                    if (client == null) throw new CommandException("A connection is bound, not a call.");
                    var named = (string?)p["document"];
                    if (named is null or "" or "project") { client.Document = null; return new JsonObject { ["document"] = "project" }; }
                    client.Document = PartDocs.Require(named).Id;
                    return PartDocs.Get(named)!.ToJson();
                }
                case "part.open":
                {
                    var o = PartDocs.OpenPart(p);
                    TellProjectWindows();
                    return o;
                }
                case "part.list": return PartDocs.List();
                case "part.recoverable": return PartDocs.Recoverable();
                case "part.discardRecovery": return PartDocs.DiscardRecovery((string?)p["file"]);
                case "part.save":
                {
                    var d = PartDocs.Require((string?)p["document"] ?? client?.Document);
                    var o = PartDocs.Save(d.Id, (string?)p["path"]);
                    TellPart(d.Id, "part.state", d.ToJson());
                    TellProjectWindows();
                    return o;
                }
                case "part.loadPreview":
                    return PartDocs.LoadPreview((string?)p["document"] ?? client?.Document, (string?)p["choice"], p["resources"] as JsonObject);
                case "part.load":
                {
                    var document = (string?)p["document"] ?? client?.Document;
                    var (result, diff) = PartDocs.Load(document, (string?)p["choice"], p["resources"] as JsonObject);
                    if (diff != null)
                    {
                        Broadcast(diff);
                        AfterChange(diff, client, byScript: false);
                        // The report stays in the project's window too (§5.4).
                        var told = new JsonObject { ["event"] = "part.loaded", ["data"] = result.DeepClone() }.ToJsonString();
                        foreach (var c in Clients().Where(c => c.Document == null && c.Web == null && !c.Caller.Remote)) c.Post(told);
                    }
                    if (PartDocs.Get(document) is { } d) TellPart(d.Id, "part.state", d.ToJson());
                    TellProjectWindows();
                    return result;
                }
                case "part.close":
                {
                    var document = (string?)p["document"] ?? client?.Document;
                    var o = PartDocs.Close(document);
                    var id = (string)o["document"]!;
                    // Its windows told (they close); they stay bound to it, so nothing of the project's reaches them meanwhile.
                    TellPart(id, "part.closed", new JsonObject { ["document"] = id });
                    TellProjectWindows();
                    return o;
                }
                default: throw new CommandException($"No such call: {method}.");
            }
        }
        finally { _gate.Release(); }
    }
}
