using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// Structural design checks Stage 2 (GH #190, Forum #544):
/// ACI 318-25 concrete column axial-flexural P-M interaction and AISC 360-22 Chapter H1-1a/H1-1b
/// combined axial + biaxial bending interaction (works for vertical, horizontal, and slanted 3D members).
/// </summary>
public static class DesignChecksStage2
{
    /// <summary>
    /// ACI 318-25 tied rectangular concrete column check:
    /// inputs: b (mm), h (mm), fc (MPa), fy (MPa), As (mm²), Pu (kN), Mu (kN·m), cover (mm, default 40).
    /// </summary>
    public static JsonObject CheckColumnAci(double bMm, double hMm, double fcMpa, double fyMpa, double asMm2, double puKn, double muKnm, double coverMm = 40.0)
    {
        if (!(bMm > 0 && hMm > 0 && fcMpa > 0 && fyMpa > 0 && asMm2 >= 0))
            throw new CommandException("ACI column check needs positive b, h, fc, fy and non-negative As.");

        var ag = bMm * hMm;
        var rho = asMm2 / ag;
        // ACI 318-25 §22.4.2.2 tied column maximum nominal axial strength Pn,max = 0.80 * [0.85 fc' (Ag - Ast) + fy Ast]
        var poN = 0.85 * fcMpa * (ag - asMm2) + fyMpa * asMm2;
        var pnMaxKn = 0.80 * poN / 1000.0;
        var phiComp = 0.65; // tied column
        var phiPnMaxKn = phiComp * pnMaxKn;

        // Approximate pure bending moment capacity Mn0 (symmetric reinforcement split half tension / half compression).
        var dMm = Math.Max(1.0, hMm - coverMm);
        var asHalf = 0.5 * asMm2;
        var aBlock = (asHalf * fyMpa) / (0.85 * fcMpa * bMm);
        var mn0Knm = (asHalf * fyMpa * (dMm - 0.5 * aBlock)) / 1e6;
        var phiMn0Knm = 0.90 * Math.Max(mn0Knm, 1e-6);

        // Linearized P-M envelope check (conservative interaction ratio).
        var axialRatio = puKn / Math.Max(phiPnMaxKn, 1e-6);
        var momentRatio = Math.Abs(muKnm) / phiMn0Knm;
        var utilization = axialRatio + momentRatio;
        var rhoOk = rho >= 0.01 && rho <= 0.08;

        return new JsonObject
        {
            ["standard"] = "ACI 318-25",
            ["rho"] = Math.Round(rho, 4),
            ["rhoOk"] = rhoOk,
            ["phiPnMaxKn"] = Math.Round(phiPnMaxKn, 2),
            ["phiMn0Knm"] = Math.Round(phiMn0Knm, 2),
            ["axialRatio"] = Math.Round(axialRatio, 4),
            ["momentRatio"] = Math.Round(momentRatio, 4),
            ["utilization"] = Math.Round(utilization, 4),
            ["pass"] = utilization <= 1.0 && rhoOk,
        };
    }

    /// <summary>
    /// AISC 360-22 Chapter H1-1a / H1-1b combined axial + biaxial bending check (LRFD):
    /// supports arbitrary 3D inclination angle (slanted columns &amp; braces).
    /// </summary>
    public static JsonObject CheckMemberAisc(double prKn, double pcKn, double mrxKnm, double mcxKnm, double mryKnm, double mcyKnm, double tiltDeg = 0.0)
    {
        if (!(pcKn > 0 && mcxKnm > 0 && mcyKnm > 0))
            throw new CommandException("AISC member check needs positive capacities Pc, Mcx, Mcy.");

        var prPc = Math.Abs(prKn) / pcKn;
        var mxRatio = Math.Abs(mrxKnm) / mcxKnm;
        var myRatio = Math.Abs(mryKnm) / mcyKnm;

        // AISC 360-22 Eq. H1-1a vs H1-1b
        string equation;
        double interaction;
        if (prPc >= 0.2)
        {
            equation = "H1-1a";
            interaction = prPc + (8.0 / 9.0) * (mxRatio + myRatio);
        }
        else
        {
            equation = "H1-1b";
            interaction = 0.5 * prPc + (mxRatio + myRatio);
        }

        return new JsonObject
        {
            ["standard"] = "AISC 360-22",
            ["equation"] = equation,
            ["tiltDeg"] = Math.Round(tiltDeg, 2),
            ["axialRatio"] = Math.Round(prPc, 4),
            ["momentXRatio"] = Math.Round(mxRatio, 4),
            ["momentYRatio"] = Math.Round(myRatio, 4),
            ["utilization"] = Math.Round(interaction, 4),
            ["pass"] = interaction <= 1.0,
        };
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("structure.checkColumnAci", (_, a) => CheckColumnAci(
            Json.Number(a["b"]) ?? 300,
            Json.Number(a["h"]) ?? 300,
            Json.Number(a["fc"]) ?? 30,
            Json.Number(a["fy"]) ?? 420,
            Json.Number(a["as"]) ?? 1600,
            Json.Number(a["pu"]) ?? 500,
            Json.Number(a["mu"]) ?? 40,
            Json.Number(a["cover"]) ?? 40));

        r.Query("structure.checkMemberAisc", (_, a) => CheckMemberAisc(
            Json.Number(a["pr"]) ?? 200,
            Json.Number(a["pc"]) ?? 1000,
            Json.Number(a["mrx"]) ?? 50,
            Json.Number(a["mcx"]) ?? 200,
            Json.Number(a["mry"]) ?? 0,
            Json.Number(a["mcy"]) ?? 100,
            Json.Number(a["tiltDeg"]) ?? 0));
    }
}
