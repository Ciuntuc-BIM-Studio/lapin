using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

public static partial class LayoutBuild
{
    sealed partial class Builder
    {
        /// <summary>
        /// Storeys given as they are (<c>rules.raw</c>, docs/plan-shell-volume.md stage 6: a shell's cut storeys, a leaning side or
        /// a diagonal knife the layout's grid cannot hold): <c>{label: {storeyId, walls: [{key, a, b, role}], rooms: [{key, at,
        /// name, function?}], floor: {key, loops}}}</c>. Walls of the role's type (a shell wall with the building on its left),
        /// a room found in its walls from its point, the floor on the loops; each keyed, so built again it keeps its id.
        /// </summary>
        void Raw(Dictionary<string, string> types, string slabType, JsonObject rooms)
        {
            if (rules["raw"] is not JsonObject raw) return;
            foreach (var (label, node) in raw)
            {
                if (node is not JsonObject st || ctx.Model.Get((string?)st["storeyId"] ?? "") is not { Class: IfcClass.BuildingStorey } storey) continue;
                var height = storey.Num("height", 3);
                foreach (var w in (st["walls"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var role = (string?)w["role"] ?? SegmentRoles.Partition;
                    if (!SegmentRoles.IsWall(role) || !types.TryGetValue(role, out var type)) continue;
                    var (p1, p2) = (Args.PointOf(w["a"]), Args.PointOf(w["b"]));
                    if ((p2 - p1).Length < 0.05) continue;
                    var args = new JsonObject { ["storeyId"] = storey.Id, ["typeId"] = type, ["x1"] = p1.X, ["y1"] = p1.Y, ["x2"] = p2.X, ["y2"] = p2.Y, ["height"] = height };
                    if (role != SegmentRoles.Partition) args[StructuralUsage.Key] = true;
                    var key = (string)w["key"]!;
                    var id = Make(key, IfcClass.Wall, () => Cmd("architecture.addWall", args));
                    Reattach(key, id);
                    Count("walls");
                }
                if (st["floor"] is JsonObject floor && floor["loops"] is JsonArray loops && loops.Count > 0)
                {
                    var args = new JsonObject { ["storeyId"] = storey.Id, ["typeId"] = slabType, ["points"] = loops[0]!.DeepClone() };
                    if (loops.Count > 1) args[OutlineHoles.Key] = new JsonArray([.. loops.Skip(1).Select(l => l!.DeepClone())]);
                    var key = (string?)floor["key"] ?? $"{label}|slab";
                    Wanted.Add(key);
                    var slab = Make(key, IfcClass.Slab, () => Cmd("architecture.addSlab", args));
                    Reattach(key, slab);
                    Count("slabs");
                }
                foreach (var r in (st["rooms"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var at = Args.PointOf(r["at"]);
                    var args = new JsonObject { ["storeyId"] = storey.Id, ["x"] = at.X, ["y"] = at.Y, ["name"] = (string?)r["name"] ?? "" };
                    if ((string?)r["function"] is { Length: > 0 } f) args["function"] = f;
                    try
                    {
                        var id = Make((string)r["key"]!, Rooms.Class, () => Cmd("architecture.addRoom", args));
                        rooms[$"{label}/{(string?)r["space"]}"] = id;
                        Count("rooms");
                    }
                    catch (CommandException ex) { _warnings.Add($"„{(string?)r["space"]}” on {storey.Name}: {ex.Message}"); }
                }
            }
        }
    }
}
