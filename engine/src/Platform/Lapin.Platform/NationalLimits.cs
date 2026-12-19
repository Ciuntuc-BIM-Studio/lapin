using System.Text.Json.Nodes;

namespace Lapin.Platform;

/// <summary>
/// National Rule Packs N4 (fire resistance limits) &amp; N5 (thermal U-value limits) for RO, SE, PL, IN, TH
/// (GH #161, #170, #218; App #339; Forum #342, #261; Amânate #23, #24).
/// </summary>
public static class NationalLimits
{
    public sealed record CountryPreset(
        string Code,
        string Name,
        string ThermalStandard,
        string FireStandard,
        double MaxWallU,
        double MaxRoofU,
        double MaxFloorU,
        double MaxWindowU,
        int MinWallFireMinutes,
        int MinFloorFireMinutes);

    public static readonly IReadOnlyList<CountryPreset> Presets =
    [
        new("RO", "Romania", "MC 001-2022", "P118-99 / P118-2025", 0.56, 0.20, 0.35, 1.30, 120, 60),
        new("SE", "Sweden", "BBR 29 / BFS 2024", "BBR Avsnitt 5", 0.18, 0.13, 0.15, 1.20, 60, 60),
        new("PL", "Poland", "WT 2021", "WT Dz.U. 2022", 0.20, 0.15, 0.30, 0.90, 60, 60),
        new("IN", "India", "ECBC 2017 / ENS", "NBC 2016 Part 4", 0.40, 0.20, 0.40, 3.00, 120, 120),
        new("TH", "Thailand", "BEC 2020", "Ministerial Reg. B.E. 2564", 0.45, 0.25, 0.45, 2.80, 120, 120),
    ];

    public static CountryPreset? Find(string? code) =>
        Presets.FirstOrDefault(p => string.Equals(p.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static void Register(IModuleRegistry r)
    {
        r.Query("standards.nationalLimits", (_, a) =>
        {
            var code = (string?)a["country"];
            if (!string.IsNullOrWhiteSpace(code))
            {
                var p = Find(code) ?? throw new CommandException($"Unknown national preset „{code}”.");
                return ToJson(p);
            }
            return new JsonObject
            {
                ["presets"] = new JsonArray(Presets.Select(p => (JsonNode)ToJson(p)).ToArray()),
            };
        });
    }

    static JsonObject ToJson(CountryPreset p) => new()
    {
        ["country"] = p.Code,
        ["name"] = p.Name,
        ["thermalStandard"] = p.ThermalStandard,
        ["fireStandard"] = p.FireStandard,
        ["uMax"] = new JsonObject
        {
            ["wall"] = p.MaxWallU,
            ["roof"] = p.MaxRoofU,
            ["floor"] = p.MaxFloorU,
            ["window"] = p.MaxWindowU,
        },
        ["fireMinMinutes"] = new JsonObject
        {
            ["wall"] = p.MinWallFireMinutes,
            ["floor"] = p.MinFloorFireMinutes,
        },
    };
}
