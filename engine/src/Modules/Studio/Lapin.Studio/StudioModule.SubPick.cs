using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Faces and edges as a selection in 3D (docs/plan-direct-3d-modelling.md, stage 2, decision 3222): what lies under the
/// cursor on an element's built body, for the 3D view's selection filter (Select Faces, Select Edges) and Ctrl's hover.
/// </summary>
public sealed partial class StudioModule
{
    static void RegisterSubPick(IModuleRegistry r) =>
        // {id, point, normal, reach?, edges?, faces?}: an edge of the face picked within reach (m) of the point when edges are
        // asked for, {kind: "edge", a, b, normal}; else the face (or its region round the pick), {kind: "face", outline, …};
        // null when there is no flat face there or neither is asked for.
        r.Query("subAt", (q, a) =>
        {
            if (Pick(q, a) is not var (_, solids, p, n)) return null;
            var edges = Flag(a["edges"]);
            var faces = a["faces"] is null || Flag(a["faces"]);
            var reach = Json.Number(a["reach"]) ?? 0.05;
            if (edges && BrepPick.EdgeAt(solids, p, n) is { } e && BrepPick.SegDistance(e.A, e.B, p) <= reach)
                return new JsonObject { ["kind"] = "edge", ["a"] = Features.J(e.A), ["b"] = Features.J(e.B), ["normal"] = Features.J(e.First.Normal), ["length"] = (e.B - e.A).Length };
            if (!faces || BrepPick.Face(solids, p, n) is not { } f) return null;
            var o = FaceJson(q.Model, f, p).AsObject();
            o["kind"] = "face";
            o["side"] = SideOf(f.Normal);
            return o;
        });
}
