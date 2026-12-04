using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Platform;
using Lapin.Speckle;
using Microsoft.Extensions.DependencyInjection;
using Speckle.Sdk;
using Speckle.Sdk.Helpers;

namespace Lapin.Engine.Tests;

/// <summary>
/// Signing in to Speckle and what a refusal says (decision 1105), against a fake GraphQL server under the SDK's HTTP: one
/// that names Speckle 2026.12's granular scopes (app.speckle.systems) and one that names the older ones (a self-hosted 2.x).
/// Sign-in asks only <c>activeUser { id name }</c>, the e-mail apart and left out when refused; a refusal says the server's
/// own code and message and the scopes this server names, never the token. No real server, no real token.
/// </summary>
[Collection("Speckle SDK")]
public sealed class SpeckleSignInTests
{
    const string Url = "https://speckle.test";
    const string Token = "fake-token-0123456789";

    static readonly JsonArray GranularScopes =
    [
        new JsonObject { ["name"] = "user.profile.read", ["description"] = "Read your profile" },
        new JsonObject { ["name"] = "user.email.read", ["description"] = "Read the email address you registered with" },
        new JsonObject { ["name"] = "project.core.read", ["description"] = "Read your projects, and the models, versions and objects inside them" },
        new JsonObject { ["name"] = "project.core.write", ["description"] = "Create and edit your projects, and the models, versions and objects inside them" },
        new JsonObject { ["name"] = "project.model.write", ["description"] = "Create and edit models in your projects" },
        new JsonObject { ["name"] = "project.version.read", ["description"] = "Read versions in your projects' models" },
        new JsonObject { ["name"] = "project.version.write", ["description"] = "Create and edit versions in your projects' models" },
        new JsonObject { ["name"] = "project.modelIngestion.write", ["description"] = "Create and edit model data ingestion in your projects" },
    ];

    static readonly JsonArray LegacyScopes =
    [
        new JsonObject { ["name"] = "streams:read", ["description"] = "Read your streams and their objects." },
        new JsonObject { ["name"] = "streams:write", ["description"] = "Create streams on your behalf." },
        new JsonObject { ["name"] = "profile:read", ["description"] = "Read your profile information" },
        new JsonObject { ["name"] = "profile:email", ["description"] = "Access your email." },
    ];

    static string Error(string code, string message) =>
        new JsonObject { ["errors"] = new JsonArray(new JsonObject { ["message"] = message, ["extensions"] = new JsonObject { ["code"] = code } }), ["data"] = null }.ToJsonString();

    static string Data(JsonNode data) => new JsonObject { ["data"] = data }.ToJsonString();

    /// <summary>A Speckle server as far as these calls go: the requests it got (query, Authorization), its answers by query.</summary>
    sealed class FakeServer(Func<string, string?, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public readonly List<(string Query, string? Auth)> Asked = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(Url + "/graphql", request.RequestUri!.ToString());
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
            var query = (string)body["query"]!;
            var auth = request.Headers.Authorization?.ToString();
            lock (Asked) Asked.Add((query, auth));
            var (status, json) = answer(query, auth);
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    /// <summary>The SDK's HTTP with the fake server under it (its GraphQL client and Lapin's own queries both take it).</summary>
    sealed class FakeHttp(HttpMessageHandler server) : ISpeckleHttp
    {
        public Task<HttpResponseMessage> HttpPing(Uri uri) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        public Task<HttpResponseMessage> HttpPing(Uri uri, HttpClient httpClient) => HttpPing(uri);
        public HttpClient CreateHttpClient(HttpMessageHandler? innerHandler = null, int timeoutSeconds = 30, string? authorizationToken = null)
        {
            var client = new HttpClient(server, disposeHandler: false);
            if (!string.IsNullOrEmpty(authorizationToken)) client.DefaultRequestHeaders.Add("Authorization", $"Bearer {authorizationToken}");
            return client;
        }
    }

    static SpeckleServer Server(FakeServer fake)
    {
        var services = new ServiceCollection();
        services.AddSpeckleSdk(new Application("Lapin", SpeckleConvert.SourceApplication), "test", typeof(global::Speckle.Objects.Geometry.Mesh).Assembly);
        services.AddSingleton<ISpeckleHttp>(new FakeHttp(fake));
        return new SpeckleServer(services.BuildServiceProvider());
    }

    /// <summary>
    /// A server: its scopes (asked without a token); the profile as <paramref name="profile"/> answers it; the e-mail as
    /// <paramref name="email"/>; anything else as <paramref name="rest"/>.
    /// </summary>
    static FakeServer Fake(JsonArray scopes, Func<string> profile, Func<string> email, Func<string, string>? rest = null) => new((query, auth) =>
    {
        if (query.Contains("serverInfo", StringComparison.Ordinal))
        {
            Assert.Null(auth);
            return (HttpStatusCode.OK, Data(new JsonObject { ["serverInfo"] = new JsonObject { ["scopes"] = scopes.DeepClone() } }));
        }
        Assert.Equal($"Bearer {Token}", auth);
        if (query.Contains("LapinSignInEmail", StringComparison.Ordinal)) return (HttpStatusCode.OK, email());
        if (query.Contains("LapinSignIn", StringComparison.Ordinal)) return (HttpStatusCode.OK, profile());
        return rest == null ? (HttpStatusCode.OK, Error("INTERNAL_SERVER_ERROR", "unexpected")) : (HttpStatusCode.OK, rest(query));
    });

    static string Me => Data(new JsonObject { ["activeUser"] = new JsonObject { ["id"] = "u1", ["name"] = "Ana Pop" } });

    static string Projects => Data(new JsonObject
    {
        ["data"] = new JsonObject
        {
            ["data"] = new JsonObject
            {
                ["totalCount"] = 1, ["cursor"] = null,
                ["items"] = new JsonArray(new JsonObject
                {
                    ["id"] = "p1", ["name"] = "House", ["description"] = null, ["visibility"] = "PRIVATE", ["allowPublicComments"] = false,
                    ["role"] = "stream:owner", ["createdAt"] = "2026-12-01T00:00:00Z", ["updatedAt"] = "2026-12-02T00:00:00Z",
                    ["sourceApps"] = new JsonArray(), ["workspaceId"] = null,
                }),
            },
        },
    });

    [Fact]
    public void A_token_without_the_email_scope_signs_in_on_a_granular_server_and_lists_its_projects()
    {
        var fake = Fake(GranularScopes, () => Me,
            () => Error("FORBIDDEN", "Your auth token does not have the required scope: user.email.read."),
            q => q.Contains("projects", StringComparison.Ordinal) ? Projects : Error("INTERNAL_SERVER_ERROR", "unexpected"));
        var server = Server(fake);
        var account = server.SignIn(Url + "/", "  " + Token + " ", default);
        Assert.Equal(new SpeckleAccount(Url, "Ana Pop", null), account);
        // Only who the token is: no e-mail, no role in the sign-in's query (the SDK's activeUser asks both).
        var signIn = fake.Asked.First(a => a.Query.Contains("LapinSignIn ", StringComparison.Ordinal) || a.Query.Contains("LapinSignIn{", StringComparison.Ordinal)).Query;
        Assert.Contains("activeUser { id name }", signIn);
        Assert.DoesNotContain("email", signIn);
        Assert.DoesNotContain("role", signIn);
        var projects = server.Projects(null, default);
        Assert.Equal("House", Assert.Single(projects).Name);
    }

    [Fact]
    public void An_older_server_gives_the_email_when_the_token_may_read_it()
    {
        var fake = Fake(LegacyScopes, () => Me, () => Data(new JsonObject { ["activeUser"] = new JsonObject { ["email"] = "ana@example.ro" } }));
        Assert.Equal(new SpeckleAccount(Url, "Ana Pop", "ana@example.ro"), Server(fake).SignIn(Url, Token, default));
    }

    [Fact]
    public void A_token_without_the_profile_scope_is_refused_in_the_servers_words_with_its_scopes()
    {
        var fake = Fake(GranularScopes, () => Error("FORBIDDEN", "Your auth token does not have the required scope: user.profile.read."), () => Me);
        var server = Server(fake);
        var e = Assert.Throws<CommandException>(() => server.SignIn(Url, Token, default));
        Assert.Contains("could not sign in", e.Message);
        Assert.Contains("FORBIDDEN: Your auth token does not have the required scope: user.profile.read.", e.Message);
        // Everything Lapin does, so one new token is enough, named as this server names it.
        foreach (var s in new[] { "Read your profile (user.profile.read)", "(project.core.read)", "(project.core.write)", "(project.model.write)", "(project.version.write)", "(user.email.read)" })
            Assert.Contains(s, e.Message);
        Assert.DoesNotContain("streams:", e.Message);
        Assert.DoesNotContain("profile:read", e.Message);
        Assert.DoesNotContain(Token, e.Message);
        Assert.Null(server.SignedIn);
    }

    [Fact]
    public void On_an_older_server_the_refusal_names_its_scopes()
    {
        var fake = Fake(LegacyScopes, () => Error("FORBIDDEN", "Your auth token does not have the required scope: profile:read."), () => Me);
        var e = Assert.Throws<CommandException>(() => Server(fake).SignIn(Url, Token, default));
        Assert.Contains("FORBIDDEN: Your auth token does not have the required scope: profile:read.", e.Message);
        Assert.Contains("profile:read, streams:read, streams:write", e.Message);
        Assert.DoesNotContain("user.profile.read", e.Message);
        Assert.DoesNotContain(Token, e.Message);
    }

    [Fact]
    public void A_token_the_server_does_not_know_is_told_as_such()
    {
        // Speckle answers an unknown token's activeUser with null, not an error.
        var fake = Fake(GranularScopes, () => Data(new JsonObject { ["activeUser"] = null }), () => Me);
        var e = Assert.Throws<CommandException>(() => Server(fake).SignIn(Url, Token, default));
        Assert.Contains("did not recognise the token", e.Message);
        Assert.Contains("Read your profile (user.profile.read)", e.Message);
    }

    [Fact]
    public void A_refused_request_on_a_server_that_does_not_list_its_scopes_names_both()
    {
        var fake = new FakeServer((query, _) => query.Contains("serverInfo", StringComparison.Ordinal)
            ? (HttpStatusCode.InternalServerError, "oops")
            : (HttpStatusCode.Unauthorized, "Unauthorized"));
        var e = Assert.Throws<CommandException>(() => Server(fake).SignIn(Url, Token, default));
        Assert.Contains("HTTP 401", e.Message);
        Assert.Contains("(user.profile.read)", e.Message);
        Assert.Contains("profile:read", e.Message);
        Assert.Contains("app.speckle.systems", e.Message);
        Assert.DoesNotContain(Token, e.Message);
    }

    [Fact]
    public void A_forbidden_project_says_the_server_and_the_read_scopes_not_streams_write()
    {
        var fake = Fake(GranularScopes, () => Me, () => Error("FORBIDDEN", "no"),
            _ => Error("FORBIDDEN", "You do not have the required privileges to access this project."));
        var server = Server(fake);
        server.SignIn(Url, Token, default);
        var e = Assert.Throws<CommandException>(() => server.Models("p2", default));
        Assert.Contains("could not list the models", e.Message);
        Assert.Contains("FORBIDDEN: You do not have the required privileges to access this project.", e.Message);
        Assert.Contains("(project.core.read)", e.Message);
        Assert.DoesNotContain("(project.core.write)", e.Message);
        Assert.DoesNotContain("streams:write", e.Message);
        Assert.DoesNotContain(Token, e.Message);
    }

    [Fact]
    public void A_server_that_dropped_the_legacy_send_is_said_as_such()
    {
        var why = SpeckleServer.Why(new AggregateException(new global::Speckle.Sdk.Api.SpeckleGraphQLException("LEGACY_SEND_UNSUPPORTED: Legacy send is not supported on this server.")), out var refused);
        Assert.False(refused);
        Assert.Contains("no longer takes versions sent the way Lapin sends them", why);
        Assert.Contains("LEGACY_SEND_UNSUPPORTED", why);
    }

    [Fact]
    public void The_hint_names_each_actions_scopes()
    {
        Assert.Equal(["user.profile.read", "project.core.read", "project.version.read"], SpeckleScopes.Needed(SpeckleScopes.Action.Read, SpeckleScopes.Granular).Select(s => s.Name));
        Assert.Equal(["profile:read", "streams:read", "streams:write"], SpeckleScopes.Needed(SpeckleScopes.Action.Send, SpeckleScopes.Legacy).Select(s => s.Name));
        var both = SpeckleScopes.Hint(SpeckleScopes.Action.Send, null);
        Assert.Contains("Read your profile (user.profile.read)", both);
        Assert.Contains("profile:read, streams:read, streams:write", both);
    }
}
