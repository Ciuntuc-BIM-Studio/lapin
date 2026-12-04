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
/// The send of servers from Speckle 2026.9 on (decision 1105): the model as a bundle (<see cref="SpeckleBundle"/>), every
/// element an object keyed by its GlobalId with its meshes, material and storey; sent through a model ingestion (Send3)
/// against a fake server, twice to the same model, each version a whole bundle (a legacy second send uploaded only what
/// the server already lacked, and app.speckle.systems showed it empty). An older server, without ingestions, still gets
/// the legacy send. No real server, no real token.
/// </summary>
[Collection("Speckle SDK")]
public sealed class SpeckleBundleTests
{
    const string Url = "https://speckle.test";
    const string Token = "fake-token-0123456789";

    [Fact]
    public void The_bundle_holds_every_element_by_its_GlobalId_with_its_meshes_material_and_storey()
    {
        var (f, ids) = SpeckleTests.Project();
        var c = SpeckleTests.Convert(f);
        var objects = SpeckleTests.Objects(c.Root);
        using var b = SpeckleBundle.Build(c.Root, SpeckleSdk.Services.GetRequiredService<ISpeckleApplication>());
        Assert.Equal(objects.Select(o => o.applicationId!).Order(), b.Objects.Select(o => o.ApplicationId).Order());
        Assert.Equal(ids.Values.Order(), b.Objects.Select(o => o.ApplicationId).Where(ids.ContainsValue).Order());
        foreach (var o in objects)
        {
            Assert.True(b.TryGetObject(o.applicationId!, out var bo));
            Assert.True(bo.PropertiesWritten);
            Assert.Equal(o.displayValue.Count, bo.Geometries.Count);
            Assert.All(bo.Geometries, g => Assert.NotNull(g.Material));
            Assert.NotNull(bo.Level);
            Assert.True(bo.Collection != null || bo.Parent != null);
        }
        var files = b.Build();
        Assert.Equal(objects.Count, files.ObjectCount);
        Assert.NotEmpty(files.ByName);
        Assert.All(files.ByName.Values, p => Assert.True(new FileInfo(p).Length > 0));
    }

    /// <summary>A server with model ingestions (or, <paramref name="bundles"/> false, an older one without): what it was asked.</summary>
    sealed class FakeServer(bool bundles) : HttpMessageHandler
    {
        public readonly List<string> Asked = [];
        public readonly List<(string Name, long Bytes)> Put = [];
        public readonly List<JsonNode> Completed = [];
        public readonly List<string> Messages = [];
        int _ingestions;

        static string Data(JsonNode inner, int depth)
        {
            for (var i = 0; i < depth; i++) inner = new JsonObject { ["data"] = inner };
            return inner.ToJsonString();
        }

        static JsonObject Version(string id) => new()
        {
            ["id"] = id, ["referencedObject"] = $"bundle.p1.m1.{id}", ["message"] = null, ["sourceApplication"] = "lapin",
            ["createdAt"] = "2026-12-04T10:00:00Z", ["previewUrl"] = $"{Url}/preview/{id}", ["authorUser"] = null,
        };

        JsonObject Ingestion(int n, string status) => new()
        {
            ["id"] = $"ing{n}", ["createdAt"] = "2026-12-04T10:00:00Z", ["updatedAt"] = "2026-12-04T10:00:00Z", ["modelId"] = "m1",
            ["projectId"] = "p1", ["userId"] = "u1", ["cancellationRequested"] = false, ["versionId"] = $"v{n}",
            ["statusData"] = new JsonObject { ["status"] = status, ["progressMessage"] = "", },
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct);
            HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            lock (Asked) Asked.Add($"{request.Method} {request.RequestUri.Host}{path}");
            if (request.RequestUri.Host == "s3.test")
            {
                var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
                lock (Put) Put.Add((path.Split('/')[^1], bytes.Length));
                var ok = new HttpResponseMessage(HttpStatusCode.OK);
                ok.Headers.TryAddWithoutValidation("ETag", $"\"etag-{Put.Count}\"");
                return ok;
            }
            Assert.Equal($"Bearer {Token}", request.Headers.Authorization?.ToString());
            if (path.EndsWith("/uploads/sign", StringComparison.Ordinal))
            {
                var files = JsonNode.Parse(body)!["files"]!.AsArray().Select(x => (string)x!).ToList();
                var uploads = new JsonObject();
                foreach (var name in files) uploads[name] = new JsonObject { ["url"] = $"https://s3.test/{path.Split('/')[^3]}/{name}", ["key"] = name, ["additionalRequestHeaders"] = new JsonObject() };
                return Json(new JsonObject { ["uploads"] = uploads }.ToJsonString());
            }
            if (path.EndsWith("/uploads/complete", StringComparison.Ordinal))
            {
                Completed.Add(JsonNode.Parse(body)!);
                return Json("");
            }
            if (path != "/graphql") return new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("legacy route") };
            var query = (string)JsonNode.Parse(body)!["query"]!;
            var variables = JsonNode.Parse(body)!["variables"];
            if (query.Contains("LapinSignIn ", StringComparison.Ordinal)) return Json(Data(new JsonObject { ["activeUser"] = new JsonObject { ["id"] = "u1", ["name"] = "Ana" } }, 1));
            if (query.Contains("LapinSignInEmail", StringComparison.Ordinal)) return Json(Data(new JsonObject { ["activeUser"] = new JsonObject { ["email"] = null } }, 1));
            if (query.Contains("canCreateIngestion", StringComparison.Ordinal))
                return Json(bundles
                    ? Data(new JsonObject { ["authorized"] = true, ["code"] = "OK", ["message"] = "OK" }, 5)
                    : new JsonObject { ["errors"] = new JsonArray(new JsonObject { ["message"] = "Cannot query field \"canCreateIngestion\" on type \"ModelPermissionChecks\".", ["extensions"] = new JsonObject { ["code"] = "GRAPHQL_VALIDATION_FAILED" } }) }.ToJsonString());
            if (query.Contains("IngestionCreate", StringComparison.Ordinal)) return Json(Data(Ingestion(Interlocked.Increment(ref _ingestions), "queued"), 4));
            if (query.Contains("ingestion(id", StringComparison.Ordinal))
            {
                var id = (string)variables!["modelIngestionId"]!;
                var n = int.Parse(id[3..]);
                var ing = Ingestion(n, "success");
                ing["statusData"]!["versionId"] = $"v{n}";
                return Json(Data(ing, 3));
            }
            if (query.Contains("VersionGet", StringComparison.Ordinal)) return Json(Data(Version((string)variables!["versionId"]!), 3));
            if (query.Contains("VersionUpdate", StringComparison.Ordinal))
            {
                var input = variables!["input"]!;
                lock (Messages) Messages.Add($"{(string)input["versionId"]!}: {(string)input["message"]!}");
                return Json(Data(Version((string)input["versionId"]!), 3));
            }
            return Json(new JsonObject { ["errors"] = new JsonArray(new JsonObject { ["message"] = "unexpected: " + query, ["extensions"] = new JsonObject { ["code"] = "INTERNAL_SERVER_ERROR" } }) }.ToJsonString());
        }
    }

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
        var server = new SpeckleServer(services.BuildServiceProvider()) { IngestionTimeout = TimeSpan.FromSeconds(20) };
        server.SignIn(Url, Token, default);
        return server;
    }

    [Fact]
    public void Sent_twice_to_the_same_model_each_version_is_a_whole_bundle()
    {
        var (f, ids) = SpeckleTests.Project();
        var fake = new FakeServer(bundles: true);
        var server = Server(fake);
        var stages = new List<string>();
        var c1 = SpeckleTests.Convert(f);
        var first = server.Send(c1.Root, "p1", "m1", null, "first", (s, _, _) => stages.Add(s), default);
        var putFirst = fake.Put.ToList();
        var c2 = SpeckleTests.Convert(f);
        var second = server.Send(c2.Root, "p1", "m1", null, "second", null, default);
        var putSecond = fake.Put.Skip(putFirst.Count).ToList();

        Assert.Equal(("v1", "v2"), (first.VersionId, second.VersionId));
        Assert.Equal($"{Url}/projects/p1/models/m1@v2", second.Url);
        var elements = SpeckleTests.Objects(c1.Root).Count;
        Assert.True(elements >= ids.Count);
        Assert.Equal([elements, elements], fake.Completed.Select(x => (int)x["totalChildrenCount"]!));
        // The second send uploads the same whole bundle again, file for file, not only what changed.
        Assert.NotEmpty(putFirst);
        Assert.Equal(putFirst.Count, putSecond.Count);
        Assert.All(putSecond, p => Assert.True(p.Bytes > 0));
        Assert.Equal(putFirst.Select(p => p.Bytes).Sum(), putSecond.Select(p => p.Bytes).Sum());
        Assert.All(putFirst, p => Assert.StartsWith("v1", p.Name));
        Assert.All(putSecond, p => Assert.StartsWith("v2", p.Name));
        // The version is waited for, then given its message; no legacy route is touched.
        Assert.Equal(["v1: first", "v2: second"], fake.Messages);
        Assert.Contains("Speckle is making the version", stages);
        Assert.DoesNotContain(fake.Asked, a => a.Contains("/objects/", StringComparison.Ordinal) || a.Contains("/api/diff", StringComparison.Ordinal));
        Assert.Equal(elements, first.Objects);
    }

    [Fact]
    public void An_older_server_without_ingestions_gets_the_legacy_send()
    {
        var (f, _) = SpeckleTests.Project();
        var fake = new FakeServer(bundles: false);
        var server = Server(fake);
        // The fake refuses the legacy object routes: enough to see the send took them, not the bundle rail.
        var e = Assert.Throws<CommandException>(() => server.Send(SpeckleTests.Convert(f).Root, "p1", "m1", null, null, null, default));
        Assert.Contains("could not send", e.Message);
        Assert.DoesNotContain(Token, e.Message);
        Assert.Empty(fake.Put);
        Assert.DoesNotContain(fake.Asked, a => a.Contains("uploads/sign", StringComparison.Ordinal));
        Assert.Contains(fake.Asked, a => !a.EndsWith("/graphql", StringComparison.Ordinal));
    }
}
