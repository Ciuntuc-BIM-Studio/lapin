using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Tests for Cluster C1: 0-thickness paint-only face finishes + generic Paint face support for roofs, stairs, and Studio solids.</summary>
public sealed class ClusterC1Tests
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

    [Fact]
    public void GenericElementFaces_ExtractsPlanarFacesFromAnySolid()
    {
        var f = new Fixture();
        var wallId = f.Wall(0, 0, 2, 0, height: 2.0);
        var solids = f.Session.Geometry(wallId)!.Parts.Select(p => p.Solid);
        var faces = ElementFaces.FromSolids(solids);
        Assert.True(faces.Count >= 6);
        Assert.All(faces, face =>
        {
            Assert.False(face.IsEdge);
            Assert.True(face.Size > 0);
        });
    }
}
