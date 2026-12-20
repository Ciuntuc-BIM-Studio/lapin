using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>A paint with no thickness (docs/plan-face-finishes.md, item 5): a 0.5 mm skin to see, 0 mm and 0 m³ in the quantities.</summary>
public sealed class PaintZeroThicknessTests
{
    [Fact]
    public void PaintOnlyZeroThickness_BuildsVisualSkinWithZeroVolume()
    {
        var f = new Fixture();
        var wallId = f.Wall(0, 0, 4, 0, height: 3.0);

        var ftRes = (JsonObject)f.Run("architecture.surfaceFinishTypeFromLibrary", new JsonObject { ["name"] = "Paint (0 mm)" })!;
        var finishTypeId = (string)ftRes["id"]!;

        var zRes = (JsonObject)f.Run("architecture.paintFinish", new JsonObject
        {
            ["hostId"] = wallId,
            ["face"] = "Face.Left",
            ["whole"] = true,
            ["finishType"] = finishTypeId,
        })!;
        var zoneId = (string)zRes["id"]!;
        var geo = f.Session.Geometry(zoneId);
        Assert.NotNull(geo);
        // Must build a visual skin part even though thickness is 0 mm!
        Assert.Single(geo!.Parts);
        var measures = FinishZones.Measures(geo);
        Assert.Single(measures);
        Assert.Equal(0.0, measures[0].Thickness);
        Assert.Equal(0.0, measures[0].Volume);
        Assert.True(measures[0].Net > 10.0); // ~12 m² wall face
    }
}
