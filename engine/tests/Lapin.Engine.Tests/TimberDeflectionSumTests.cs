using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Engine.Tests;

/// <summary>
/// Timber's deflection in a combination (EN 1995-1-1 2.3.2.2) is each case's two components, (v) about the strong axis and (w) about
/// the weak one, added with the combination's factors before the magnitude is taken once: loads in different directions add as a
/// vector, loads in opposite senses cancel, a zoned case's zones add as the case does, and the final deflection takes each case's own
/// creep factor (1 + kdef for a permanent case, 1 + ψ2 kdef for a variable one). The reference is a C24 beam 100 × 300 over 6 m on
/// two pins with no self weight, so a load's deflection at mid-span is 5 q L⁴ / (384 E I) with E0,mean = 11 000 MPa (EN 338), a little
/// more where shear deformation adds to it (about 4 % about the strong axis, under 1 % about the weak one).
/// </summary>
public class TimberDeflectionSumTests
{
    const double Length = 6, E = 11e6; // m, kN/m²
    const double Psi2A = 0.3; // EN 1990 Table A1.1, category A (the Q-A case)

    /// <summary>Mid-span deflection in mm of a load q (kN/m) over the span, bending about the axis whose second moment of area is i (m⁴).</summary>
    static double Bending(double q, double i) => 5 * q * Math.Pow(Length, 4) / (384 * E * i) * 1000;
    static readonly double StrongAxis = 0.1 * Math.Pow(0.3, 3) / 12, WeakAxis = 0.3 * Math.Pow(0.1, 3) / 12;

    /// <summary>
    /// The deflection check of the beam under the loads (case code, direction, kN/m, from, to along the beam, zone), the worst
    /// characteristic combination's winst and wfin in mm and the kdef it used. The Q-A case is zoned L and R when a load names a zone.
    /// </summary>
    static (double Winst, double Wfin, double Kdef) Check(params (string Case, string Direction, double Value, double From, double To, string? Zone)[] loads)
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var type = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "T10x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.1, ["depth"] = 0.3 }, ["material"] = "Timber C24",
        })!["id"]!;
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = Length, ["y2"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == "Timber C24").Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        f.Run("analysis.defaultCases", []);
        if (loads.Any(l => l.Zone != null))
            f.Run("analysis.updateCase", new JsonObject { ["id"] = LoadCaseTests.IdOf(f, "Q-A"), ["zoneGroup"] = new JsonArray("L", "R") });
        var z = (double)NodeSupportTests.NodeOf(f, 0, 0)["at"]![2]!;
        foreach (var x in new[] { 0.0, Length })
            f.Run("analysis.placeSupport", new JsonObject
            {
                ["at"] = new JsonArray(x, 0, z), ["dofs"] = new JsonArray("held", "held", "held", "held", "free", "free"),
            });
        foreach (var (code, direction, value, from, to, zone) in loads)
        {
            var load = new JsonObject
            {
                ["storeyId"] = f.Storey, ["a"] = new JsonArray(from, 0), ["b"] = new JsonArray(to, 0), ["z"] = z, ["value"] = value,
                ["caseId"] = LoadCaseTests.IdOf(f, code), ["direction"] = direction,
            };
            if (zone != null) load["zone"] = zone;
            f.Run("analysis.addLineLoad", load);
        }
        var checks = f.Session.Query("analysis.check", new JsonObject { ["id"] = beam })!["members"]!.AsArray().Single()!["checks"]!.AsArray();
        var defl = checks.Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "timber.deflection");
        Assert.True((bool)defl["done"]!, defl.ToJsonString());
        double Val(string name) => (double)defl["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        return (Val("winst"), Val("wfin"), Val("kdef"));
    }

    // Shear deformation adds to the beam theory's deflection, never takes from it.
    static void Within(double beamTheory, double actual, string what) =>
        Assert.True(actual >= beamTheory - 1e-9 && actual <= beamTheory * 1.06, $"{what}: {actual} mm, expected {beamTheory} to {beamTheory * 1.06} mm");

    [Fact]
    public void A_vertical_and_a_horizontal_case_add_as_a_vector_in_the_instantaneous_and_the_final_deflection()
    {
        // 10 kN/m of finishes down (permanent) and 1.1 kN/m of imposed load sideways: about 68 mm each way, so the vector is 96 mm,
        // not the 136 mm of the two magnitudes added, and not 68 mm of either alone.
        var (winst, wfin, kdef) = Check(("G2", "down", 10, 0, Length, null), ("Q-A", "+y", 1.1, 0, Length, null));
        var (v, w) = (Bending(10, StrongAxis), Bending(1.1, WeakAxis));
        Within(Math.Sqrt(v * v + w * w), winst, "winst");
        Within(Math.Sqrt(Math.Pow((1 + kdef) * v, 2) + Math.Pow((1 + Psi2A * kdef) * w, 2)), wfin, "wfin");
    }

    [Fact]
    public void Loads_in_opposite_senses_cancel_before_the_magnitude_is_taken_each_with_its_own_creep()
    {
        // 10 kN/m down (permanent) against 4 kN/m up (imposed): 6 kN/m net now, and (1 + kdef) 10 − (1 + ψ2 kdef) 4 once crept.
        var (winst, wfin, kdef) = Check(("G2", "down", 10, 0, Length, null), ("Q-A", "up", 4, 0, Length, null));
        var per = Bending(1, StrongAxis);
        Within(6 * per, winst, "winst");
        Within(((1 + kdef) * 10 - (1 + Psi2A * kdef) * 4) * per, wfin, "wfin");
    }

    [Fact]
    public void A_zoned_case_adds_its_zones_as_the_whole_case_does()
    {
        // The sideways 1.1 kN/m of the first test, as the case's two zones of 3 m each: the serviceability combination loads both
        // (accompanying and serviceability combinations take every zone), so the deflection is the unzoned case's.
        var (winst, wfin, kdef) = Check(("G2", "down", 10, 0, Length, null), ("Q-A", "+y", 1.1, 0, Length / 2, "L"), ("Q-A", "+y", 1.1, Length / 2, Length, "R"));
        var (v, w) = (Bending(10, StrongAxis), Bending(1.1, WeakAxis));
        Within(Math.Sqrt(v * v + w * w), winst, "winst");
        Within(Math.Sqrt(Math.Pow((1 + kdef) * v, 2) + Math.Pow((1 + Psi2A * kdef) * w, 2)), wfin, "wfin");
    }
}
