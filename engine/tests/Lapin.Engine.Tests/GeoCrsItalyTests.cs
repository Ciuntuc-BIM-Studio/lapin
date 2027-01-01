using Lapin.Civil;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>RDN2008 / UTM, the systems of Italy's surveys (issue #293, step 5).</summary>
public class GeoCrsItalyTests
{
    /// <summary>PROJ 9.8.1's numbers (EPSG:4326 to each), at the middle of a city: Florence, Milan, Naples, and the heel for zone 34.</summary>
    [Theory]
    [InlineData(7791, 11.25, 43.77, 681089.2197, 4848788.1080)]
    [InlineData(7791, 9.19, 45.46, 514854.5989, 5034070.1915)]
    [InlineData(7792, 14.25, 40.85, 436780.8055, 4522376.5027)]
    [InlineData(7793, 18.4, 40.1, 278375.7643, 4442096.5243)]
    public void A_place_has_PROJs_numbers_both_ways(int code, double lon, double lat, double e, double n)
    {
        // The same grid by its code with the axes listed northing first.
        foreach (var id in new[] { $"EPSG:{code}", $"EPSG:{code - 1084}" })
        {
            var (x, y) = GeoRef.FromWgs84(id, lon, lat);
            // To half a millimetre: PROJ takes RDN2008 as WGS 84 with no step between their ellipsoids, a tenth of one apart here.
            Assert.Equal(e, x, 0.0005);
            Assert.Equal(n, y, 0.0005);
            var (lon2, lat2) = GeoRef.ToWgs84(id, x, y);
            Assert.Equal((lon, lat), (Math.Round(lon2, 9), Math.Round(lat2, 9)));
        }
    }

    [Fact]
    public void They_are_named_offered_and_not_taken_for_their_neighbours()
    {
        Assert.Equal(("RDN2008 / UTM zone 32N", "RDN2008"), (GeoRef.Get("EPSG:7791")!.Name, GeoRef.Get("EPSG:7791")!.Datum));
        Assert.Equal("RDN2008 / UTM zone 33N (N-E)", GeoRef.Get("6708")!.Name);
        Assert.All(new[] { "EPSG:7791", "EPSG:7792" }, id => Assert.Contains(id, GeoRef.Offered));
        // 7794 is another projection (the Italy zone), 7790 and 6710 are no zones of Italy's.
        Assert.All(new[] { "EPSG:7790", "EPSG:7794", "EPSG:6706", "EPSG:6710" }, id => Assert.Null(GeoRef.Get(id)));
    }

    [Fact]
    public void A_prj_names_them_by_code_or_by_name()
    {
        Assert.Equal("EPSG:7791", AscGrid.CrsOfPrj("""PROJCRS["RDN2008 / UTM zone 32N",BASEGEOGCRS["RDN2008"],ID["EPSG",7791]]"""));
        Assert.Equal("EPSG:7792", AscGrid.CrsOfPrj("""PROJCS["RDN2008_UTM_Zone_33N",GEOGCS["GCS_RDN2008",DATUM["D_Rete_Dinamica_Nazionale_2008"]]]"""));
        Assert.Null(AscGrid.CrsOfPrj("""PROJCS["RDN2008_UTM_Zone_31N"]"""));
    }
}
