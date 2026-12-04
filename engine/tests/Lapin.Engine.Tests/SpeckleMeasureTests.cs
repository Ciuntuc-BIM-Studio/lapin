using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Speckle;
using Lapin.Steel;
using Lapin.Structure;
using Lapin.Studio;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A measurement on a real server, not a test (docs/plan-speckle.md, "Măsurat"): each model named in LAPIN_SPECKLE_MEASURE
/// (<c>project:model,…</c>) received with recognition into a new project, and what came in written out per class, native and
/// references, with the reasons kept and the time. Only with LAPIN_SPECKLE_TEST_URL, LAPIN_SPECKLE_TEST_TOKEN and
/// LAPIN_SPECKLE_MEASURE (never in CI); the report also to LAPIN_SPECKLE_MEASURE_OUT when given.
/// </summary>
[Collection("Speckle SDK")]
public sealed class SpeckleMeasureTests(ITestOutputHelper output)
{
    [Fact]
    public void Received_models_measured_per_class()
    {
        var url = Environment.GetEnvironmentVariable("LAPIN_SPECKLE_TEST_URL");
        var token = Environment.GetEnvironmentVariable("LAPIN_SPECKLE_TEST_TOKEN");
        var which = Environment.GetEnvironmentVariable("LAPIN_SPECKLE_MEASURE");
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(token) || string.IsNullOrEmpty(which)) return;
        var report = new System.Text.StringBuilder();
        foreach (var pm in which.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var (project, model) = (pm.Split(':')[0], pm.Split(':')[1]);
            var f = new Fixture(new ArchitectureModule(), new StructureModule(), new SteelModule(), new StudioModule(), new SpeckleModule());
            f.Session.Query("speckle.setAccount", new JsonObject { ["server"] = url, ["token"] = token });
            f.Session.Query("speckle.survey", new JsonObject { ["projectId"] = project, ["modelId"] = model });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = f.Run("speckle.receive", new JsonObject { ["projectId"] = project, ["modelId"] = model, ["recognize"] = true })!;
            sw.Stop();
            var all = f.Model.Entities.Where(e => e.Attrs[SpeckleReceive.Key] is JsonObject && e.Class != StoredBodies.SharedClass).ToList();
            report.AppendLine($"## {pm}: {all.Count} elements, {(int)r["native"]!} native, {(int)r["references"]!} references, receive {sw.Elapsed.TotalSeconds:0.0} s (after the download)");
            foreach (var g in all.GroupBy(e => e.Str("exportAs") ?? e.Class).OrderByDescending(g => g.Count()))
                report.AppendLine($"  {g.Key}: native {g.Count(e => !StoredBodies.Has(e))}, references {g.Count(StoredBodies.Has)}");
            report.AppendLine("  recognition: " + r["recognition"]?.ToJsonString());
            // LAPIN_SPECKLE_MEASURE_DETAIL (classes, "IfcDoor,IfcWall"): each reference of them with why it stayed one.
            var detail = (Environment.GetEnvironmentVariable("LAPIN_SPECKLE_MEASURE_DETAIL") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();
            foreach (var e in all.Where(e => StoredBodies.Has(e) && detail.Contains(e.Str("exportAs") ?? e.Class)).OrderBy(e => (string?)(e.Attrs[SpeckleReceive.Key] as JsonObject)?["why"]))
            {
                var sp = e.Attrs["properties"]?["Speckle"] as JsonObject;
                report.AppendLine($"    {e.Str("exportAs") ?? e.Class} {e.Id} \"{e.Name}\" [{sp?["family"]} / {sp?["type"]}]: {(e.Attrs[SpeckleReceive.Key] as JsonObject)?["why"]}");
            }
        }
        output.WriteLine(report.ToString());
        if (Environment.GetEnvironmentVariable("LAPIN_SPECKLE_MEASURE_OUT") is { Length: > 0 } outPath) File.WriteAllText(outPath, report.ToString());
    }
}
