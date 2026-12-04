using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using Speckle.Sdk;
using Speckle.Sdk.Api;
using Speckle.Sdk.Bundles;
using Speckle.Sdk.Models.Collections;
using Speckle.Sdk.Api.GraphQL.Inputs;
using Speckle.Sdk.Credentials;
using Speckle.Sdk.Helpers;
using Speckle.Sdk.Models;
using Speckle.Sdk.Transports;
using Lapin.Platform;

namespace Lapin.Speckle;

/// <summary>The account a session talks to Speckle with: its server and who the token is; never the token itself.</summary>
public sealed record SpeckleAccount(string Server, string? Name, string? Email);

/// <summary>A Speckle project or model as the pickers list it.</summary>
public sealed record SpeckleItem(string Id, string Name, string? Role, DateTime UpdatedAt);

/// <summary>A version of a model as the receive dialog lists it: its message, the application that sent it, when and by whom.</summary>
public sealed record SpeckleVersionInfo(string Id, string? Message, string? SourceApplication, DateTime CreatedAt, string? Author, string? ReferencedObject);

/// <summary>A version fetched: where it came from, and its objects as Speckle's SDK reads them.</summary>
public sealed record SpeckleFetched(SpeckleSource Source, Base Root);

/// <summary>What a send made: the version, its model and where its page is on the server.</summary>
public sealed record SpeckleSent(string ProjectId, string ModelId, string VersionId, string RootId, string Url, int Objects);

/// <summary>
/// Speckle's server through its official SDK (docs/plan-speckle.md, S1): the account, its projects and models, a send.
/// The token is held in memory only, for as long as the engine runs: the interface keeps it in the system's secure
/// store (Keychain, Credential Manager, Secret Service) and gives it again when it starts; it never goes into the project,
/// a setting, a report or a log. The SDK keeps its own cache of the objects sent (its SQLite, in the user's Speckle folder),
/// never an account (we never add one to its account store).
/// </summary>
public sealed class SpeckleServer
{
    /// <summary>Speckle's public server, the default; any self-hosted one is given by its address.</summary>
    public const string DefaultServer = "https://app.speckle.systems";

    readonly object _lock = new();
    Account? _account;

    public SpeckleAccount? SignedIn
    {
        get { lock (_lock) return _account == null ? null : new SpeckleAccount(_account.serverInfo.url, _account.userInfo.name, _account.userInfo.email); }
    }

    readonly IServiceProvider? _services;

    /// <summary>The SDK's services: the engine's own, or the tests' (a fake HTTP under the SDK and under the sign-in's queries).</summary>
    IServiceProvider Services => _services ?? SpeckleSdk.Services;

    public SpeckleServer() { }

    /// <summary>A server talked to through <paramref name="services"/> (the tests' way in: their ISpeckleHttp answers as a server would).</summary>
    internal SpeckleServer(IServiceProvider services) => _services = services;

    /// <summary>A server's address as Speckle takes it: http(s), no path, no trailing slash.</summary>
    public static string ServerOf(string? text)
    {
        var s = (text ?? "").Trim();
        if (s.Length == 0) s = DefaultServer;
        if (!s.Contains("://", StringComparison.Ordinal)) s = "https://" + s;
        if (!Uri.TryCreate(s, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || string.IsNullOrEmpty(u.Host))
            throw new CommandException($"„{text}” is not a Speckle server's address (https://app.speckle.systems, or your firm's).");
        return u.GetLeftPart(UriPartial.Authority);
    }

    /// <summary>
    /// Signs in: the token checked against the server (who it is), then held for the calls that follow. Only what is needed
    /// is asked (<c>activeUser { id name }</c>, the profile scope); the e-mail separately, kept when the token may read it and
    /// left out when not, so a token without the e-mail scope signs in just the same (Speckle 2026.12's granular scopes,
    /// decision 1105). A refusal says the server's own words and the scopes this server names, never the token.
    /// </summary>
    public SpeckleAccount SignIn(string server, string token, CancellationToken ct)
    {
        server = ServerOf(server);
        if (string.IsNullOrWhiteSpace(token)) throw new CommandException("The token is missing: make one in Speckle, under your profile's Developer settings → Access tokens.");
        token = token.Trim();
        var account = new Account { token = token, serverInfo = new() { url = server }, userInfo = new() };
        var me = Run(async () =>
        {
            var reply = await Graph(server, token, "query LapinSignIn { activeUser { id name } }", ct).ConfigureAwait(false);
            if (reply.Errors is { Count: > 0 } errors) throw new SpeckleRefusal(errors);
            return reply.Data?["activeUser"] as JsonObject;
        }, "sign in", server, SpeckleScopes.Action.SignIn, token);
        if (me == null || (string?)me["id"] is not { Length: > 0 } id)
            throw new CommandException($"Speckle ({server}) could not sign in: the server did not recognise the token (it may be mistyped, expired or revoked, or lack the profile scope). {Hint(server, SpeckleScopes.Action.SignIn)}");
        // The e-mail only shows who is signed in: asked on its own, so a token without its scope is not refused for it.
        string? email = null;
        try
        {
            var reply = Task.Run(() => Graph(server, token, "query LapinSignInEmail { activeUser { email } }", ct)).GetAwaiter().GetResult();
            if (reply.Errors is not { Count: > 0 }) email = (string?)reply.Data?["activeUser"]?["email"];
        }
        catch (OperationCanceledException) { throw new CommandException("Stopped: not signed in."); }
        catch (Exception) { /* no e-mail: the name says who it is */ }
        account.userInfo = new UserInfo { id = id, name = (string?)me["name"], email = email };
        lock (_lock) _account = account;
        return SignedIn!;
    }

    public void SignOut() { lock (_lock) _account = null; }

    Account Current() { lock (_lock) return _account ?? throw new CommandException("Sign in to Speckle first (File → Speckle → Send… or Receive…)."); }

    /// <summary>The projects the account may see, most recently changed first; those whose name has <paramref name="search"/>.</summary>
    public List<SpeckleItem> Projects(string? search, CancellationToken ct)
    {
        var account = Current();
        return Run(async () =>
        {
            using var client = Services.GetRequiredService<IClientFactory>().Create(account);
            var filter = string.IsNullOrWhiteSpace(search) ? null : new UserProjectsFilter(search.Trim(), null, null, null, null);
            var r = await client.ActiveUser.GetProjects(100, null, filter, ct).ConfigureAwait(false);
            return r.items.Select(p => new SpeckleItem(p.id, p.name, p.role, p.updatedAt)).ToList();
        }, "list the projects", account.serverInfo.url, SpeckleScopes.Action.Read, account.token);
    }

    /// <summary>The models of a project, most recently changed first.</summary>
    public List<SpeckleItem> Models(string projectId, CancellationToken ct)
    {
        var account = Current();
        return Run(async () =>
        {
            using var client = Services.GetRequiredService<IClientFactory>().Create(account);
            var r = await client.Model.GetModels(projectId, 100, null, null, ct).ConfigureAwait(false);
            return r.items.Select(x => new SpeckleItem(x.id, x.name, null, x.updatedAt)).ToList();
        }, "list the models", account.serverInfo.url, SpeckleScopes.Action.Read, account.token);
    }

    /// <summary>A model's versions, the newest first (50 at most).</summary>
    public List<SpeckleVersionInfo> Versions(string projectId, string modelId, CancellationToken ct)
    {
        var account = Current();
        return Run(async () =>
        {
            using var client = Services.GetRequiredService<IClientFactory>().Create(account);
            var r = await client.Version.GetVersions(modelId, projectId, 50, null, null, ct).ConfigureAwait(false);
            return r.items.Select(Info).ToList();
        }, "list the versions", account.serverInfo.url, SpeckleScopes.Action.Read, account.token);
    }

    static SpeckleVersionInfo Info(global::Speckle.Sdk.Api.GraphQL.Models.Version v) =>
        new(v.id, v.message, v.sourceApplication, v.createdAt, v.authorUser?.name, v.referencedObject);

    /// <summary>
    /// A version's objects downloaded (the model's latest when no <paramref name="versionId"/>), through the SDK's cache; the
    /// version then marked received by Lapin on the server (what Speckle shows in its history), if the server takes it.
    /// </summary>
    public SpeckleFetched Fetch(string projectId, string modelId, string? versionId, Action<string, int, int>? progress, CancellationToken ct)
    {
        var account = Current();
        var server = account.serverInfo.url;
        return Run(async () =>
        {
            using var client = Services.GetRequiredService<IClientFactory>().Create(account);
            var model = await client.Model.Get(modelId, projectId, ct).ConfigureAwait(false);
            global::Speckle.Sdk.Api.GraphQL.Models.Version version;
            if (string.IsNullOrEmpty(versionId))
                version = (await client.Version.GetVersions(modelId, projectId, 1, null, null, ct).ConfigureAwait(false)).items.FirstOrDefault()
                    ?? throw new CommandException($"The model „{model.name}” has no version yet.");
            else version = await client.Version.Get(versionId, projectId, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(version.referencedObject)) throw new CommandException("That version holds no objects.");
            progress?.Invoke("Downloading from Speckle", 0, 0);
            // Receive2 reads every version a 2.x server holds, and a newer server's bundles as a best-effort tree; the SDK marks it
            // legacy in favour of Receive3, which reads bundles only (Speckle 2026.9 on), so not what a self-hosted 2.x server has.
#pragma warning disable CS0618
            var root = await Services.GetRequiredService<IOperations>().Receive2(new Uri(server), projectId, version.referencedObject, account.token, new Progress(progress), ct).ConfigureAwait(false);
#pragma warning restore CS0618
            try { await client.Version.Received(new MarkReceivedVersionInput(version.id, projectId, SpeckleConvert.SourceApplication, null), ct).ConfigureAwait(false); }
            catch (Exception) { /* only Speckle's history: a server that refuses it receives just the same */ }
            return new SpeckleFetched(new SpeckleSource(server, projectId, modelId, model.name, version.id, version.sourceApplication, version.message), root);
        }, "receive", server, SpeckleScopes.Action.Read, account.token, "Stopped: nothing was received.");
    }

    /// <summary>
    /// <paramref name="root"/> sent to a project's model (one made, named <paramref name="newModel"/>, when no
    /// <paramref name="modelId"/>), then a version of it with <paramref name="message"/>; how the upload goes to
    /// <paramref name="progress"/> (stage, done, total).
    /// </summary>
    public SpeckleSent Send(Base root, string projectId, string? modelId, string? newModel, string? message, Action<string, int, int>? progress, CancellationToken ct)
    {
        var account = Current();
        var server = account.serverInfo.url;
        return Run(async () =>
        {
            using var client = Services.GetRequiredService<IClientFactory>().Create(account);
            if (string.IsNullOrEmpty(modelId))
            {
                var name = (newModel ?? "").Trim();
                if (name.Length == 0) throw new CommandException("Choose a model, or name a new one.");
                modelId = (await client.Model.Create(new CreateModelInput(name, null, projectId), ct).ConfigureAwait(false)).id;
            }
            var text = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
            // A server from Speckle 2026.9 on (app.speckle.systems) takes bundles through a model ingestion: each version a
            // whole bundle of the model sent (SpeckleBundle), so a second send of the same model is as complete as the first.
            // The legacy send uploads only what the server does not already hold (the SDK's local cache, then the server's own
            // check), and there a second send gave a version that showed nothing (decision 1105). Older servers (2.x, as firms
            // host them) have no ingestion: Send2 and Version.Create, as before.
            if (root is RootCollection tree && await TakesBundles(client, projectId, modelId, ct).ConfigureAwait(false))
            {
                progress?.Invoke("Preparing the objects", 0, 0);
                using var bundle = SpeckleBundle.Build(tree, Services.GetRequiredService<ISpeckleApplication>(), ct);
                progress?.Invoke("Uploading to Speckle", 0, 0);
                var ops = Services.GetRequiredService<IOperations>();
                var sentBundle = await ops.Send3(account, projectId, modelId, bundle, SendOptions.Default with { Message = "Sending from Lapin" }, ct).ConfigureAwait(false);
                // The version exists once the server has read the bundle: waited for, so its page opens at once; its message
                // set then (the ingestion has none to give it).
                progress?.Invoke("Speckle is making the version", 0, 0);
                var made = await ops.WaitForVersion(account, sentBundle, IngestionTimeout, ct).ConfigureAwait(false);
                if (text != null)
                {
                    try { await client.Version.Update(new UpdateVersionInput(made.id, projectId, text), ct).ConfigureAwait(false); }
                    catch (Exception) when (!ct.IsCancellationRequested) { /* the version stands without its message */ }
                }
                return new SpeckleSent(projectId, modelId, made.id, made.referencedObject ?? sentBundle.BundleReference ?? "", VersionUrl(server, projectId, modelId, made.id), sentBundle.ObjectCount);
            }
            progress?.Invoke("Sending to Speckle", 0, 0);
            // Send2 and Version.Create are what every Speckle server takes, the 2.x ones included; a server that has dropped
            // the legacy send refuses with LEGACY_SEND_UNSUPPORTED, which Run says as it is.
#pragma warning disable CS0618
            var sent = await Services.GetRequiredService<IOperations>().Send2(new Uri(server), projectId, account.token, root, new Progress(progress), ct).ConfigureAwait(false);
            progress?.Invoke("Making the version", 0, 0);
            var version = await client.Version.Create(new CreateVersionInput(sent.RootId, modelId, projectId, text, SpeckleConvert.SourceApplication, null, null), ct).ConfigureAwait(false);
#pragma warning restore CS0618
            return new SpeckleSent(projectId, modelId, version.id, sent.RootId, VersionUrl(server, projectId, modelId, version.id), sent.ConvertedReferences.Count);
        }, "send", server, SpeckleScopes.Action.Send, account.token);
    }

    /// <summary>How long a send waits for the server to make the version from its bundle.</summary>
    internal TimeSpan IngestionTimeout { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Whether the server takes bundles through a model ingestion (Speckle 2026.9 on), as Speckle's own connectors ask it:
    /// a server whose schema lacks the question is an older one; one that says this token may not make an ingestion is
    /// told as a refusal.
    /// </summary>
    static async Task<bool> TakesBundles(IClient client, string projectId, string modelId, CancellationToken ct)
    {
        try
        {
            var can = await client.Model.CanCreateModelIngestion(projectId, modelId, ct).ConfigureAwait(false);
            if (!can.authorized) throw new SpeckleRefusal([$"{can.code ?? "FORBIDDEN"}: {can.message ?? "this token may not send to this model"}"]);
            return true;
        }
        catch (AggregateException ex) when (ex.InnerExceptions.OfType<SpeckleGraphQLInvalidQueryException>().Any()) { return false; }
        catch (SpeckleGraphQLInvalidQueryException) { return false; }
    }

    /// <summary>A version's page on its server (Speckle's web viewer).</summary>
    public static string VersionUrl(string server, string projectId, string modelId, string versionId) =>
        $"{server.TrimEnd('/')}/projects/{Uri.EscapeDataString(projectId)}/models/{Uri.EscapeDataString(modelId)}@{Uri.EscapeDataString(versionId)}";

    /// <summary>Whether <paramref name="url"/> is a page of the server signed in to (the only one Lapin opens for it).</summary>
    public bool IsOwnPage(string? url)
    {
        if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out var u)) return false;
        string? server;
        lock (_lock) server = _account?.serverInfo.url;
        return server != null && u.GetLeftPart(UriPartial.Authority) == server && u.AbsolutePath.StartsWith("/projects/", StringComparison.Ordinal);
    }

    /// <summary>
    /// The SDK's async work, waited for on the engine's thread (one call at a time, as every call is); what goes wrong is told
    /// as a refusal the user reads: the server's own message and code, and for a refusal the scopes <paramref name="action"/>
    /// needs as this server names them; never the token (<paramref name="token"/> is taken out of anything said).
    /// </summary>
    T Run<T>(Func<Task<T>> work, string what, string server, SpeckleScopes.Action action, string token, string stopped = "Stopped: nothing more was sent.")
    {
        try { return Task.Run(work).GetAwaiter().GetResult(); }
        catch (CommandException) { throw; }
        catch (OperationCanceledException) { throw new CommandException(stopped); }
        catch (Exception ex)
        {
            var why = Why(ex, out var refused);
            if (refused) why = why.TrimEnd('.', ' ') + ". " + Hint(server, action);
            throw new CommandException(Redact($"Speckle ({server}) could not {what}: {why}", token));
        }
    }

    /// <summary>What went wrong in the server's words (its GraphQL errors' codes and messages, an HTTP status), and whether it refused the token.</summary>
    internal static string Why(Exception ex, out bool refused)
    {
        refused = false;
        var all = Flatten(ex).ToList();
        if (all.OfType<HttpRequestException>().FirstOrDefault() is { } h)
        {
            if (h.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            {
                refused = true;
                return $"the server refused the token (HTTP {(int)h.StatusCode.Value})";
            }
            if (h.StatusCode is { } code) return $"the server answered HTTP {(int)code} ({h.Message})";
            return $"the server could not be reached ({h.Message})";
        }
        var said = all.Where(e => e is SpeckleRefusal or SpeckleGraphQLException).Select(e => e.Message).Distinct().ToList();
        if (said.Count == 0) said.Add(all.LastOrDefault()?.Message ?? ex.Message);
        var text = string.Join("; ", said);
        if (text.Contains("LEGACY_SEND_UNSUPPORTED", StringComparison.Ordinal))
            return $"the server no longer takes versions sent the way Lapin sends them (the SDK's object upload and version create): {text}";
        if (Codes.Any(c => text.Contains(c, StringComparison.Ordinal)))
        {
            refused = true;
            return $"the server refused: {text}";
        }
        if (text.Contains("STREAM_NOT_FOUND", StringComparison.Ordinal))
            return $"the project is not there, or this token may not see it: {text}";
        return text;
    }

    /// <summary>The codes a Speckle server refuses with (the SDK's GraphQLErrorHandler maps the same to its forbidden exception).</summary>
    static readonly string[] Codes = ["FORBIDDEN", "UNAUTHENTICATED", "UNAUTHORIZED", "UNAUTHORIZED_ACCESS_ERROR"];

    static IEnumerable<Exception> Flatten(Exception ex)
    {
        yield return ex;
        if (ex is AggregateException a)
            foreach (var i in a.InnerExceptions)
                foreach (var e in Flatten(i)) yield return e;
        else if (ex.InnerException is { } inner)
            foreach (var e in Flatten(inner)) yield return e;
    }

    static string Redact(string text, string token) => token.Length >= 4 ? text.Replace(token, "…", StringComparison.Ordinal) : text;

    readonly Dictionary<string, IReadOnlyDictionary<string, string>?> _scopes = new(StringComparer.Ordinal);

    /// <summary>
    /// The scopes <paramref name="action"/> needs, named as <paramref name="server"/> names them: its own list
    /// (<c>serverInfo.scopes</c>, asked without the token, kept for the session) tells the granular names of Speckle 2026.12
    /// from the older ones; when it does not answer, both are said.
    /// </summary>
    internal string Hint(string server, SpeckleScopes.Action action)
    {
        IReadOnlyDictionary<string, string>? listed;
        lock (_lock) _scopes.TryGetValue(server, out listed);
        if (listed == null)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                var reply = Task.Run(() => Graph(server, null, "query LapinScopes { serverInfo { scopes { name description } } }", cts.Token)).GetAwaiter().GetResult();
                listed = (reply.Data?["serverInfo"]?["scopes"] as JsonArray)?.OfType<JsonObject>()
                    .Where(o => (string?)o["name"] is { Length: > 0 })
                    .GroupBy(o => (string)o["name"]!).ToDictionary(g => g.Key, g => (string?)g.First()["description"] ?? "");
                if (listed != null) lock (_lock) _scopes[server] = listed;
            }
            catch (Exception) { listed = null; }
        }
        return SpeckleScopes.Hint(action, listed);
    }

    /// <summary>A GraphQL reply as this class reads it: its data and its errors (each "CODE: message").</summary>
    internal sealed record GraphReply(JsonObject? Data, List<string>? Errors);

    /// <summary>
    /// A small GraphQL query of our own, through the SDK's HTTP (its proxy and retries; the tests' fake): for the calls the SDK
    /// asks more of than Lapin needs (its activeUser takes the e-mail and the role) and for the server's list of scopes.
    /// </summary>
    async Task<GraphReply> Graph(string server, string? token, string query, CancellationToken ct)
    {
        using var http = Services.GetRequiredService<ISpeckleHttp>().CreateHttpClient(null, 30, token);
        using var body = new StringContent(new JsonObject { ["query"] = query }.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
        using var response = await http.PostAsync(new Uri(new Uri(server), "/graphql"), body, ct).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        JsonObject? json = null;
        try { json = JsonNode.Parse(text) as JsonObject; } catch (System.Text.Json.JsonException) { }
        var errors = (json?["errors"] as JsonArray)?.OfType<JsonObject>().Select(e =>
            $"{(string?)e["extensions"]?["code"] ?? "ERROR"}: {(string?)e["message"] ?? "(no message)"}").ToList();
        if (!response.IsSuccessStatusCode && errors is not { Count: > 0 })
            throw new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
        return new GraphReply(json?["data"] as JsonObject, errors);
    }

    /// <summary>A server's GraphQL errors, as the SDK's own exceptions say them ("CODE: message").</summary>
    internal sealed class SpeckleRefusal(IEnumerable<string> errors) : Exception(string.Join("; ", errors));

    /// <summary>The SDK's progress (objects serialised, bytes uploaded) as the engine's.</summary>
    sealed class Progress(Action<string, int, int>? sink) : IProgress<ProgressArgs>
    {
        public void Report(ProgressArgs value)
        {
            if (sink == null) return;
            var stage = value.ProgressEvent switch
            {
                ProgressEvent.UploadBytes or ProgressEvent.UploadingObjects => "Uploading to Speckle",
                ProgressEvent.FindingChildren => "Gathering the objects",
                ProgressEvent.DownloadBytes or ProgressEvent.DownloadObjects or ProgressEvent.CacheCheck => "Downloading from Speckle",
                ProgressEvent.DeserializeObject => "Reading the objects",
                _ => "Preparing the objects",
            };
            sink(stage, (int)Math.Min(value.Count, int.MaxValue), (int)Math.Min(value.Total ?? 0, int.MaxValue));
        }
    }
}
