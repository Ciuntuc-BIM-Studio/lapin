using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>
/// A part of a curtain wall as its program gives it (a mullion, a panel, a door or window set in a cell): its kind, its body's points
/// (world metres), its type's name (a panel's says whether it is glazed) and its one material by name.
/// </summary>
/// <param name="Kind"><c>member</c> (a mullion or transom), <c>panel</c>, <c>door</c>, <c>window</c>, or anything else.</param>
/// <param name="Id">A door's id and <paramref name="Name"/> its name (decision 1184): what the native door keeps.</param>
/// <param name="Pieces">A door's body's separate pieces (its glass, its handles), each its points; null: the body one piece.</param>
public sealed record CurtainPart(string Kind, IReadOnlyList<Vec3> Vertices, string? TypeName = null, string? Material = null, string? Id = null, string? Name = null,
    IReadOnlyList<IReadOnlyList<Vec3>>? Pieces = null);

/// <summary>
/// The bridge's readers of intent from bodies (docs/plan-bim-bridge.md, docs/plan-speckle.md S4.1; decision 1028): what a program gives
/// of a curtain wall (its mullions' and panels' bodies), a stair (its run's body), a railing (its pieces) and a roof (its planes), said as
/// the intent Lapin's recognisers read (<see cref="ForeignElement.Intent"/>, the shapes Archicad's translator writes: a curtain wall's
/// grid and sections, a stair's risers and going, a railing's line and parts, a roof's contour and planes), or why not. Serving the Speckle
/// receive first (Revit's v3 connector, the route users have: decision 1095); the local Revit bench (rvt-rs's IFC, never published) may use them too. Nothing is taken beyond the bodies and the parts' kinds: the sections, the grid, the risers and the planes
/// are measured, and the fidelity gate still measures what the recognisers make.
/// </summary>
public static class BodyIntents
{
    static double R(double x) => Math.Round(x, 6);
    static JsonArray Pt(Vec2 p) => new(R(p.X), R(p.Y));

    /// <summary>A box in a frame: along <c>dir</c>, across it (to its left), up.</summary>
    readonly record struct Box(double U0, double U1, double N0, double N1, double Z0, double Z1)
    {
        public double Du => U1 - U0;
        public double Dn => N1 - N0;
        public double Dz => Z1 - Z0;
        public double Uc => (U0 + U1) / 2;
        public double Nc => (N0 + N1) / 2;
        public double Zc => (Z0 + Z1) / 2;
        public static Box Of(IReadOnlyList<Vec3> v, Vec2 dir)
        {
            var left = dir.Perp;
            return new(v.Min(p => Vec2.Dot(p.Xy, dir)), v.Max(p => Vec2.Dot(p.Xy, dir)), v.Min(p => Vec2.Dot(p.Xy, left)), v.Max(p => Vec2.Dot(p.Xy, left)), v.Min(p => p.Z), v.Max(p => p.Z));
        }
    }

    /// <summary>The direction most of the points spread along in plan (their main axis), pointing to +X (or +Y when across X).</summary>
    public static Vec2 MainAxis(IReadOnlyList<Vec3> pts)
    {
        double mx = pts.Average(p => p.X), my = pts.Average(p => p.Y);
        double sxx = 0, syy = 0, sxy = 0;
        foreach (var p in pts) { var (dx, dy) = (p.X - mx, p.Y - my); sxx += dx * dx; syy += dy * dy; sxy += dx * dy; }
        var angle = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
        var d = new Vec2(Math.Cos(angle), Math.Sin(angle));
        // Snapped to the axes within a hundredth of a degree (Revit's walls along the grid stay exactly on it).
        if (Math.Abs(d.Y) < 2e-4) d = new Vec2(1, 0);
        else if (Math.Abs(d.X) < 2e-4) d = new Vec2(0, 1);
        return d.X < -1e-9 || (Math.Abs(d.X) <= 1e-9 && d.Y < 0) ? -d : d;
    }

    /// <summary>Values within a millimetre of each other as one (their mean), in order.</summary>
    static List<double> Lines(IEnumerable<double> values)
    {
        var o = new List<List<double>>();
        foreach (var v in values.Order())
            if (o.Count > 0 && v - o[^1][^1] < 1e-3) o[^1].Add(v); else o.Add([v]);
        return [.. o.Select(g => g.Average())];
    }

    static bool Same(IEnumerable<double> values) => values.ToList() is { Count: > 0 } l && l.Max() - l.Min() < 1e-3;

    // ─── Curtain walls ────────────────────────────────────────────────────────

    /// <summary>
    /// A curtain wall as Lapin's (decision 979) from its parts' bodies (a program that gives it no body of its own: rvt-ifc, Revit's
    /// Speckle connector), its mullions and panels each a box of their own. Straight and plumb, its panels in one plane (Lapin's axis),
    /// its mullions standing on its vertical grid lines and lying on its horizontal ones, each line running the whole wall, a panel in
    /// every cell, all glazed or all solid; the outer members its boundary, all four of one section, the inner vertical ones its
    /// mullions, the horizontal ones its transoms, each kind of one section (width in the wall's plane, depth across it, its centre off
    /// the panels' plane). The world's frame: the intent's points and heights as the parts' are.
    /// <para>
    /// A door in a cell (decision 1184) fills it between its members' faces, standing on the bottom member in the bottom row (Revit's
    /// way: the member stays under it), and is frameless glass (<see cref="CurtainDoor"/>); the intent lists it under <c>doors</c>.
    /// </para>
    /// </summary>
    public static (JsonObject? Intent, string? Why) CurtainWall(IReadOnlyList<CurtainPart> parts)
    {
        if (parts.Count == 0) return (null, "a curtain wall without mullions or panels");
        if (parts.Any(p => p.Kind == "window")) return (null, "a curtain wall with a window in a cell (a later stage)");
        if (parts.Any(p => p.Kind is not ("member" or "panel" or "door"))) return (null, "a curtain wall with parts other than mullions and panels");
        if (parts.Any(b => b.Vertices.Count == 0)) return (null, "a curtain wall a part of which has no body");
        var doorParts = parts.Where(p => p.Kind == "door").ToList();
        parts = [.. parts.Where(p => p.Kind != "door")];
        if (parts.Count == 0) return (null, "a curtain wall without mullions or panels");
        var dir = MainAxis([.. parts.SelectMany(b => b.Vertices)]);
        var left = dir.Perp;
        var boxes = parts.Select(p => (p, box: Box.Of(p.Vertices, dir))).ToList();
        var plates = boxes.Where(b => b.p.Kind == "panel").ToList();
        var members = boxes.Where(b => b.p.Kind == "member").Select(b => b.box).ToList();
        if (plates.Count == 0) return (null, "a curtain wall without panels");
        if (members.Count == 0) return (null, "a curtain wall without mullions");
        if (!Same(plates.Select(p => p.box.Nc)) || !Same(plates.Select(p => p.box.Dn))) return (null, "a curtain wall whose panels are not in one plane (curved, or of several segments: a later stage)");
        var plane = plates.Average(p => p.box.Nc);
        var thickness = plates.Average(p => p.box.Dn);
        // Each member upright or lying, as wide in the wall's plane as its other members of its kind.
        var uprights = members.Where(b => b.Dz > b.Du).ToList();
        var lying = members.Where(b => b.Dz <= b.Du).ToList();
        if (uprights.Count == 0 || lying.Count == 0) return (null, "a curtain wall without mullions on its ends, bottom and top");
        var ts = Lines(uprights.Select(b => b.Uc));
        if (ts.Count < 2) return (null, "a curtain wall without mullions on its ends, bottom and top");
        double U0 = boxes.Min(b => b.box.U0), U1 = boxes.Max(b => b.box.U1), Z0 = boxes.Min(b => b.box.Z0), Z1 = boxes.Max(b => b.box.Z1);
        // Its base and top: where its end mullions stand (Lapin's run its whole height); its bottom and top members those lying on
        // them, which may stand out past them (decision 1094: Revit's storefront sill and head), the rest its transoms.
        var outerUp = uprights.Where(b => Math.Abs(b.Uc - ts[0]) < 1e-3 || Math.Abs(b.Uc - ts[^1]) < 1e-3).ToList();
        var (zb, zt) = (outerUp.Min(b => b.Z0), outerUp.Max(b => b.Z1));
        var bottom = lying.Where(b => b.Z0 <= zb + 1e-3).ToList();
        var top = lying.Where(b => b.Z1 >= zt - 1e-3).ToList();
        if (bottom.Count == 0 || top.Count == 0) return (null, "a curtain wall without mullions on its ends, bottom and top");
        var inner = lying.Except(bottom).Except(top).ToList();
        var zs = Lines(inner.Select(b => b.Zc));
        var vs0 = zs.Prepend(zb).Append(zt).ToList();
        // Every grid line runs the whole wall (Lapin's grid lines do): its members cover it, end to end, but for the segments with no
        // member, where the cells either side meet (decision 1227: Revit's grid segment with no mullion or transom).
        static bool Covers(IEnumerable<(double A, double B)> spans, double from, double to)
        {
            var at = from;
            foreach (var (a, b) in spans.OrderBy(s => s.A)) { if (a > at + 2e-3) return false; at = Math.Max(at, b); }
            return at >= to - 2e-3;
        }
        // The corners where a bottom or top member runs over the end mullion to its grid line, the mullion stopping at its face (decision 1227).
        var corners = new List<string>();
        foreach (var (end, t) in new[] { ("start", ts[0]), ("end", ts[^1]) })
        {
            var on = uprights.Where(b => Math.Abs(b.Uc - t) < 1e-3).ToList();
            bool Over(Box b) => end == "start" ? Math.Abs(b.U0 - t) < 1e-3 : Math.Abs(b.U1 - t) < 1e-3;
            var (lo, hi) = (on.Min(b => b.Z0), on.Max(b => b.Z1));
            if (hi < zt - 1e-3)
            {
                if (!top.Any(b => Math.Abs(b.Z0 - hi) < 1e-3 && Over(b))) return (null, "a curtain wall a vertical grid line of which does not run its whole height (a later stage)");
                corners.Add(end + "Top");
            }
            if (lo > zb + 1e-3)
            {
                if (!bottom.Any(b => Math.Abs(b.Z1 - lo) < 1e-3 && Over(b))) return (null, "a curtain wall a vertical grid line of which does not run its whole height (a later stage)");
                corners.Add(end + "Bottom");
            }
        }
        var open = new List<string>();
        for (var i = 0; i < ts.Count; i++)
        {
            var t = ts[i];
            var on = uprights.Where(b => Math.Abs(b.Uc - t) < 1e-3).ToList();
            var mid = i > 0 && i < ts.Count - 1;
            // An inner mullion runs between the transoms (Revit's way, Lapin's too): it covers the wall's height with the transoms it meets;
            // an end mullion at a joined corner with the bottom or top member over it.
            var spans = on.Select(b => (b.Z0, b.Z1)).Concat(mid ? inner.Where(b => b.U0 <= t + 1e-3 && b.U1 >= t - 1e-3).Select(b => (b.Z0, b.Z1))
                : bottom.Concat(top).Where(b => b.U0 <= t + 1e-3 && b.U1 >= t - 1e-3).Select(b => (b.Z0, b.Z1))).ToList();
            if (!mid) { if (!Covers(spans, zb, zt)) return (null, "a curtain wall a vertical grid line of which does not run its whole height (a later stage)"); continue; }
            // Row by row: a row the mullion stands in is covered there; a row with no mullion on the line at all is a segment left out.
            for (var r = 0; r + 1 < vs0.Count; r++)
            {
                if (!on.Any(b => b.Z1 > vs0[r] + 2e-3 && b.Z0 < vs0[r + 1] - 2e-3)) { open.Add($"mullion:{i}:{r}"); continue; }
                if (!Covers(spans.Where(x => x.Item2 > vs0[r] - 2e-3 && x.Item1 < vs0[r + 1] + 2e-3), vs0[r], vs0[r + 1]))
                    return (null, "a curtain wall a vertical grid line of which does not run its whole height (a later stage)");
            }
        }
        var levels = new[] { bottom, top }.Concat(zs.Select(z => inner.Where(b => Math.Abs(b.Zc - z) < 1e-3).ToList())).ToList();
        for (var k = 0; k < levels.Count; k++)
        {
            var line = levels[k];
            var (lz0, lz1) = (line.Min(b => b.Z0), line.Max(b => b.Z1));
            // A transom runs between the mullions: the line is covered with the mullions it meets.
            var spans = line.Select(b => (b.U0, b.U1)).Concat(uprights.Where(b => b.Z0 <= lz1 + 1e-3 && b.Z1 >= lz0 - 1e-3).Select(b => (b.U0, b.U1))).ToList();
            if (k < 2) { if (!Covers(spans, U0, U1)) return (null, "a curtain wall a horizontal grid line of which does not run its whole length (a later stage)"); continue; }
            // Bay by bay: a bay with no transom on the line at all is a segment left out (level k - 1 up, counting the base as 0).
            for (var b = 0; b + 1 < ts.Count; b++)
            {
                if (!line.Any(m => m.U1 > ts[b] + 2e-3 && m.U0 < ts[b + 1] - 2e-3)) { open.Add($"transom:{b}:{k - 1}"); continue; }
                if (!Covers(spans.Where(x => x.Item2 > ts[b] - 2e-3 && x.Item1 < ts[b + 1] + 2e-3), ts[b], ts[b + 1]))
                    return (null, "a curtain wall a horizontal grid line of which does not run its whole length (a later stage)");
            }
        }
        var openSet = open.ToHashSet();
        // Whether a member stands on a cell's side: its line along (i) in row j, or its level up (j) in bay i; the edges always.
        bool MullionOn(int i, int j) => !openSet.Contains($"mullion:{i}:{j}");
        bool TransomOn(int i, int j) => !openSet.Contains($"transom:{i}:{j}");
        if (plates.Count + doorParts.Count != (ts.Count - 1) * (zs.Count + 1)) return (null, "a curtain wall whose cells are not each one panel (a later stage)");
        // The sections: the boundary's (its end mullions), the bottom and top members', the mullions' and the transoms'.
        JsonObject? Section(List<Box> of, bool upright)
        {
            if (of.Count == 0) return null;
            var widths = of.Select(b => upright ? b.Du : b.Dz).ToList();
            if (!Same(widths) || !Same(of.Select(b => b.Dn)) || !Same(of.Select(b => b.Nc))) return null;
            var nc = of.Average(b => b.Nc);
            return new JsonObject
            {
                ["width"] = R(widths.Average()), ["depth"] = R(of.Average(b => b.Dn)),
                // Off the panels' plane towards the axis's right (Lapin's CurtainSection), the way its across runs to the left.
                ["offset"] = R(-(nc - plane)) + 0.0, ["engage"] = 0,
            };
        }
        var boundary = Section(outerUp, true);
        if (boundary == null) return (null, "a curtain wall whose outer mullions are not all of one section");
        var half = (double)boundary["width"]! / 2;
        var rails = Section([.. bottom, .. top], false);
        if (rails == null) return (null, "a curtain wall whose bottom and top members are not all of one section");
        // How far the bottom and top members stand out past the base and the top: the same at both, never into the wall.
        var (outB, outT) = (zb - bottom.Min(b => b.Z0), top.Max(b => b.Z1) - zt);
        if (Math.Abs(outB - outT) > 1e-3 || outB < -1e-3) return (null, "a curtain wall whose bottom and top members stand out unevenly (a later stage)");
        var outside = Math.Max(0, (outB + outT) / 2);
        var railW = (double)rails["width"]!;
        if (outside >= railW - 1e-4) return (null, "a curtain wall whose bottom and top members stand wholly outside it");
        if (outside > 1e-4) rails["outside"] = R(outside);
        // Its own bottom and top section only where it is not the boundary's, as Lapin's edge members were before (one section).
        var ownRails = rails.ToJsonString() != boundary.ToJsonString();
        var mullion = Section([.. uprights.Except(outerUp)], true);
        var transom = Section(inner, false);
        if (uprights.Except(outerUp).Any() && mullion == null || inner.Count > 0 && transom == null)
            return (null, "a curtain wall whose inner mullions are not all of one section");
        // Lapin's edge members lie inside its extent: the ends half a boundary member past the outer lines, as Revit's.
        var (t0, t1) = (ts[0] - half, ts[^1] + half);
        if (Math.Abs(t0 - U0) > 1e-3 || Math.Abs(t1 - U1) > 1e-3 || Math.Abs(zb - outside - Z0) > 1e-3 || Math.Abs(zt + outside - Z1) > 1e-3)
            return (null, "a curtain wall whose outer mullions are not on its edges");
        // How far the panels run into each kind of member past its face (Revit's panel runs to the grid line behind members set off its
        // plane): each panel's edges against the members of its cell's lines, the same for every panel of a kind, else none.
        var mw = mullion is { } mj ? (double)mj["width"]! : (double)boundary["width"]!;
        var tw = transom is { } tj ? (double)tj["width"]! : railW;
        var vs = zs.Prepend(zb).Append(zt).ToList();
        var into = new Dictionary<string, List<double>> { ["boundary"] = [], ["rails"] = [], ["mullion"] = [], ["transom"] = [] };
        foreach (var (_, b) in plates)
        {
            var i = ts.FindLastIndex(t => t <= b.Uc);
            var j = vs.FindLastIndex(z => z <= b.Zc);
            if (i < 0 || i + 1 >= ts.Count || j < 0 || j + 1 >= vs.Count) continue;
            // A side with no member (a segment left out) has none to run into: the panel meets the line there (the gate measures it).
            if (MullionOn(i, j)) into[i == 0 ? "boundary" : "mullion"].Add(ts[i] + (i == 0 ? half : mw / 2) - b.U0);
            if (MullionOn(i + 1, j)) into[i + 1 == ts.Count - 1 ? "boundary" : "mullion"].Add(b.U1 - (ts[i + 1] - (i + 1 == ts.Count - 1 ? half : mw / 2)));
            if (TransomOn(i, j)) into[j == 0 ? "rails" : "transom"].Add(vs[j] + (j == 0 ? railW - outside : tw / 2) - b.Z0);
            if (TransomOn(i, j + 1)) into[j + 1 == vs.Count - 1 ? "rails" : "transom"].Add(b.Z1 - (vs[j + 1] - (j + 1 == vs.Count - 1 ? railW - outside : tw / 2)));
        }
        foreach (var (kind, overlaps) in into)
            if (overlaps.Count > 0 && Same(overlaps) && overlaps.Average() > 1e-4)
                if ((kind switch { "boundary" => boundary, "rails" => rails, "mullion" => mullion, _ => transom }) is { } sec) sec["engage"] = R(overlaps.Average());
        ownRails = rails.ToJsonString() != boundary.ToJsonString();
        // Its doors (decision 1184): each in a cell no panel is in, filling it between its members' faces, frameless glass.
        var doors = new JsonArray();
        var edgeRail = railW - outside;
        foreach (var dp in doorParts)
        {
            var b = Box.Of(dp.Vertices, dir);
            var i = ts.FindLastIndex(t => t <= b.Uc);
            var j = vs.FindLastIndex(z => z <= b.Zc);
            if (i < 0 || i + 1 >= ts.Count || j < 0 || j + 1 >= vs.Count
                || plates.Any(p => ts.FindLastIndex(t => t <= p.box.Uc) == i && vs.FindLastIndex(z => z <= p.box.Zc) == j))
                return (null, "a curtain wall a door of which is not in a cell of its own");
            var cell = new Box(ts[i] + (!MullionOn(i, j) ? 0 : i == 0 ? half : mw / 2), ts[i + 1] - (!MullionOn(i + 1, j) ? 0 : i + 1 == ts.Count - 1 ? half : mw / 2), 0, 0,
                vs[j] + (!TransomOn(i, j) ? 0 : j == 0 ? edgeRail : tw / 2), vs[j + 1] - (!TransomOn(i, j + 1) ? 0 : j + 1 == vs.Count - 1 ? edgeRail : tw / 2));
            if (Math.Abs(b.U0 - cell.U0) > 1e-3 || Math.Abs(b.U1 - cell.U1) > 1e-3 || Math.Abs(b.Z0 - cell.Z0) > 1e-3 || Math.Abs(b.Z1 - cell.Z1) > 1e-3)
                return (null, "a curtain wall a door of which does not fill its cell between its members (a later stage)");
            var (door, why) = CurtainDoor(dp, dir, cell.U0, cell.U1, cell.Z0, cell.Z1, plane);
            if (door == null) return (null, why);
            door["cell"] = $"panel:{i}:{j}";
            // In the bottom row it stands on the bottom member, which stays (Revit's way; Lapin's own stands on the floor).
            if (j == 0) door["onSill"] = true;
            doors.Add((JsonNode)door);
        }
        var kinds = plates.Select(p => PanelKind(p.p.TypeName ?? "")).Distinct().ToList();
        if (kinds.Count != 1) return (null, "a curtain wall of glazed and solid panels (a later stage: a panel type per cell)");
        var spec = new JsonObject
        {
            ["u"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray([.. ts.Skip(1).SkipLast(1).Select(t => (JsonNode)R(t - t0))]) },
            ["v"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray([.. zs.Select(z => (JsonNode)R(z - zb))]) },
            ["mullion"] = mullion ?? (JsonObject)boundary.DeepClone(), ["transom"] = transom ?? (JsonObject)boundary.DeepClone(), ["boundary"] = boundary, ["edge"] = true,
            ["panel"] = new JsonObject { ["thickness"] = R(thickness), ["kind"] = kinds[0] },
        };
        if (ownRails) spec["edgeRails"] = rails;
        // Its materials (decision 1038): its mullions' and its panels' own, when each kind is of one, so its glass is the source's glass.
        static string? One(IEnumerable<string?> names) => names.Distinct().ToList() is [{ Length: > 0 } n] ? n : null;
        if (One(parts.Where(p => p.Kind == "member").Select(p => p.Material)) is { } frame) spec["frameMaterial"] = frame;
        if (One(plates.Select(p => p.p.Material)) is { } panel) spec[kinds[0] == "glass" ? "glassMaterial" : "opaqueMaterial"] = panel;
        var origin = left * plane;
        var intent = new JsonObject
        {
            ["kind"] = "curtainWall", ["spec"] = spec, ["start"] = Pt(origin + dir * t0), ["end"] = Pt(origin + dir * t1),
            ["base"] = R(zb), ["height"] = R(zt - zb),
        };
        if (doors.Count > 0) intent["doors"] = doors;
        // Its own grid (decision 1227): the segments with no member, the corners joined over the end mullions, as Lapin's wall keeps them.
        if (open.Count > 0 || corners.Count > 0)
        {
            var grid = new JsonObject();
            if (open.Count > 0) grid["open"] = new JsonArray([.. open.Select(k => (JsonNode)k)]);
            if (corners.Count > 0) grid["corners"] = new JsonArray([.. corners.Select(k => (JsonNode)k)]);
            intent["grid"] = grid;
        }
        return (intent, null);
    }

    /// <summary>
    /// A curtain wall's door read from its pieces (decision 1184) in the wall's frame (along <paramref name="dir"/>), in its cell
    /// <paramref name="u0"/>..<paramref name="u1"/>, <paramref name="z0"/>..<paramref name="z1"/>: frameless glass (decision 444), one
    /// leaf of toughened glass 6 to 25 mm thick, as far in from the cell's sides as from its head, the rest small (handles: hardware).
    /// Its glass's place across, from the panels' plane <paramref name="plane"/> towards the wall's right (Lapin's exterior, a joinery
    /// type's +Y); the hinges opposite its handle (<c>start</c> or <c>end</c> of the wall's line; null when it shows none off its middle),
    /// the side it opens to not said (both faces alike). Each piece's role (glass, hardware) in the order given, for the gate.
    /// Framed leaves, a frame, two leaves: why not.
    /// </summary>
    public static (JsonObject? Door, string? Why) CurtainDoor(CurtainPart door, Vec2 dir, double u0, double u1, double z0, double z1, double plane)
    {
        const string Framed = "a curtain wall a door of which is not one frameless glass leaf (framed leaves, a frame or two leaves: a later stage)";
        var pieces = door.Pieces is { Count: > 0 } ps ? ps : [door.Vertices];
        var boxes = pieces.Select(p => p.Count == 0 ? (Box?)null : Box.Of(p, dir)).ToList();
        var face = (u1 - u0) * (z1 - z0);
        var large = Enumerable.Range(0, boxes.Count).Where(k => boxes[k] is { } b && b.Du * b.Dz >= face / 20).ToList();
        // Framed leaves and no frame (decision 1227): leaves with their glass in them.
        if (large.Count > 1) return FramedLeaves(door, boxes, large, dir, u0, u1, z0, z1, plane);
        if (large.Count != 1) return (null, Framed);
        var g = boxes[large[0]]!.Value;
        if (g.Dn < 0.006 - 1e-4 || g.Dn > 0.025 + 1e-4) return (null, Framed);
        var (gl, gr, gt, floor) = (g.U0 - u0, u1 - g.U1, z1 - g.Z1, g.Z0 - z0);
        if (Math.Max(gl, Math.Max(gr, gt)) - Math.Min(gl, Math.Min(gr, gt)) > 1e-3 || Math.Min(gl, Math.Min(gr, gt)) < -1e-4 || gl > 0.02 + 1e-4 || floor < -1e-4 || floor > 0.03 + 1e-4)
            return (null, "a curtain wall a door of which stands in its cell otherwise than frameless glass does (its gaps)");
        var roles = new JsonArray([.. Enumerable.Range(0, boxes.Count).Select(k => (JsonNode)(k == large[0] ? "glass" : "hardware"))]);
        // Its handles: the hinges are at the other side.
        var mid = (u0 + u1) / 2;
        var handles = boxes.Where((b, k) => k != large[0] && b != null).Select(b => b!.Value.Uc).ToList();
        string? hinge = handles.Count == 0 || Math.Abs(handles.Average() - mid) < (u1 - u0) / 6 ? null : handles.Average() < mid ? "end" : "start";
        var o = new JsonObject
        {
            ["id"] = door.Id, ["name"] = door.Name, ["typeName"] = door.TypeName,
            ["width"] = R(u1 - u0), ["height"] = R(z1 - z0),
            ["glass"] = R(g.Dn), ["gap"] = R(Math.Max(0, (gl + gr + gt) / 3)), ["floor"] = R(Math.Max(0, floor)),
            ["offset"] = R(-(g.Nc - plane)) + 0.0, ["roles"] = roles,
        };
        if (hinge != null) o["hinge"] = hinge;
        return (o, null);
    }

    /// <summary>
    /// A curtain wall's door of framed leaves and no frame (decision 1227, Revit's storefront double door) from its pieces' boxes in the
    /// wall's frame, in its cell <paramref name="u0"/>..<paramref name="u1"/>, <paramref name="z0"/>..<paramref name="z1"/>: one leaf or two
    /// side by side (the large pieces no other stands within), as thick as each other, across and up as each other, two a few millimetres
    /// apart; in each its one pane of glass (a large piece within it, thinner, on its middle across), set in from its sides alike and from
    /// its bottom and top; the leaves as far in from the cell's sides as each other, from its head and off its bottom by little; the rest
    /// small (handles: hardware). Each piece's role (leaf, glass, hardware) in the order given, for the gate.
    /// </summary>
    static (JsonObject? Door, string? Why) FramedLeaves(CurtainPart door, List<Box?> boxes, List<int> large, Vec2 dir, double u0, double u1, double z0, double z1, double plane)
    {
        const string Not = "a curtain wall a door of which is neither frameless glass nor framed leaves with no frame (a later stage)";
        static bool Within(Box a, Box b) => a.U0 >= b.U0 - 1e-3 && a.U1 <= b.U1 + 1e-3 && a.Z0 >= b.Z0 - 1e-3 && a.Z1 <= b.Z1 + 1e-3;
        var leaves = large.Where(k => !large.Any(o => o != k && Within(boxes[k]!.Value, boxes[o]!.Value) && !Within(boxes[o]!.Value, boxes[k]!.Value))).OrderBy(k => boxes[k]!.Value.U0).ToList();
        var glass = large.Except(leaves).ToList();
        if (leaves.Count is not (1 or 2) || glass.Count == 0) return (null, Not);
        var L = leaves.Select(k => boxes[k]!.Value).ToList();
        if (!Same(L.Select(b => b.Dn)) || !Same(L.Select(b => b.N0)) || !Same(L.Select(b => b.Z0)) || !Same(L.Select(b => b.Z1)) || L[0].Dn < 0.02 || L[0].Dn > 0.1)
            return (null, "a curtain wall a door of which has leaves unlike each other (a later stage)");
        // Each leaf's one pane, on its middle across.
        var panes = L.Select(l => glass.Select(k => boxes[k]!.Value).Where(g => Within(g, l)).ToList()).ToList();
        if (panes.Any(p => p.Count != 1) || panes.Sum(p => p.Count) != glass.Count) return (null, "a curtain wall a door of which has a leaf of more than one pane or none (a later stage)");
        var G = panes.Select(p => p[0]).ToList();
        if (G.Any(g => g.Dn < 0.003 || g.Dn > 0.06) || !Same(G.Select(g => g.Dn)) || G.Zip(L).Any(x => x.First.Dn >= x.Second.Dn - 1e-3 || Math.Abs(x.First.Nc - x.Second.Nc) > 1e-3))
            return (null, "a curtain wall a door of which has its glass otherwise than on its leaves' middle (a later stage)");
        var stiles = G.Zip(L).SelectMany(x => new[] { x.First.U0 - x.Second.U0, x.Second.U1 - x.First.U1 }).ToList();
        var (bottoms, tops) = (G.Zip(L).Select(x => x.First.Z0 - x.Second.Z0).ToList(), G.Zip(L).Select(x => x.Second.Z1 - x.First.Z1).ToList());
        if (!Same(stiles) || !Same(bottoms) || !Same(tops) || stiles[0] < 0.01) return (null, "a curtain wall a door of which has its leaves' stiles or rails unlike each other (a later stage)");
        // Its place in the cell: as far in from both sides, from the head, off the bottom; two leaves a few millimetres apart.
        var (side, sideR, head, rise) = (L[0].U0 - u0, u1 - L[^1].U1, z1 - L[0].Z1, L[0].Z0 - z0);
        if (Math.Abs(side - sideR) > 1e-3 || Math.Min(side, Math.Min(head, rise)) < -1e-4 || side > 0.02 || head > 0.02 || rise > 0.03 || side < 1e-4 && head > 1e-3)
            return (null, "a curtain wall a door of which stands in its cell otherwise than its leaves can (its gaps)");
        var gap = leaves.Count == 2 ? L[1].U0 - L[0].U1 : 0;
        if (gap < -1e-4 || gap > 0.02) return (null, "a curtain wall a door of which has its leaves too far apart (a later stage)");
        var roles = new JsonArray([.. Enumerable.Range(0, boxes.Count).Select(k => (JsonNode)(leaves.Contains(k) ? "leaf" : glass.Contains(k) ? "glass" : "hardware"))]);
        var o = new JsonObject
        {
            ["id"] = door.Id, ["name"] = door.Name, ["typeName"] = door.TypeName, ["kind"] = "framed", ["leaves"] = leaves.Count,
            ["width"] = R(u1 - u0), ["height"] = R(z1 - z0),
            ["leaf"] = R(L[0].Dn), ["glass"] = R(G[0].Dn), ["stile"] = R(stiles.Average()), ["glassBottom"] = R(bottoms.Average()), ["glassTop"] = R(tops.Average()),
            ["side"] = R(Math.Max(0, (side + sideR) / 2)), ["head"] = R(Math.Max(0, head)), ["rise"] = R(Math.Max(0, rise)),
            ["offset"] = R(-(L[0].Nc - plane)) + 0.0, ["roles"] = roles,
        };
        if (leaves.Count == 2)
        {
            // The two shares of the cell, parted at the middle of the gap between the leaves.
            var meet = (L[0].U1 + L[1].U0) / 2;
            o["gap"] = R(Math.Max(0, gap));
            o["columns"] = new JsonArray(R(meet - u0), R(u1 - meet));
        }
        else
        {
            // One leaf: hinged opposite its handles.
            var mid = (u0 + u1) / 2;
            var handles = boxes.Where((b, k) => b != null && !leaves.Contains(k) && !glass.Contains(k)).Select(b => b!.Value.Uc).ToList();
            if (handles.Count > 0 && Math.Abs(handles.Average() - mid) >= (u1 - u0) / 6) o["hinge"] = handles.Average() < mid ? "end" : "start";
        }
        return (o, null);
    }

    /// <summary>A panel's kind by its type's name: glazed or solid (Revit's system panels are named so).</summary>
    public static string PanelKind(string name) =>
        name.Contains("Glaz", StringComparison.OrdinalIgnoreCase) || name.Contains("Glass", StringComparison.OrdinalIgnoreCase) ? "glass" : "opaque";

    // ─── Stairs ───────────────────────────────────────────────────────────────

    /// <summary>
    /// A stair as Lapin's (decision 981) from one straight monolithic run's body (its steps on a waist, one solid), no landing: its steps'
    /// tops (the treads, the last at the top floor), the risers between them, its width across, the waist square to the slope under the
    /// steps' inner corners, how far its foot goes under the floor. Lapin's concrete stair, no boards on it (a monolithic run is one solid).
    /// </summary>
    public static (JsonObject? Intent, string? Why) Stair(MeshBuilder run)
    {
        if (run.T.Count == 0) return (null, "a stair whose run has no body");
        var w = run.Welded();
        // Its faces: the upward ones its steps' tops (and the floor it starts from, if any), by height.
        var tops = new List<(double Z, List<Vec3> V)>();
        Vec3? soffit = null;
        foreach (var (ia, ib, ic) in w.T)
        {
            var (pa, pb, pc) = (w.V[ia], w.V[ib], w.V[ic]);
            var n = Vec3.Cross(pb - pa, pc - pa);
            if (n.Length < 1e-12) continue;
            n = n.Normalized();
            if (n.Z > 0.999)
            {
                var z = (pa.Z + pb.Z + pc.Z) / 3;
                var at = tops.FindIndex(t => Math.Abs(t.Z - z) < 1e-4);
                if (at < 0) tops.Add((z, [pa, pb, pc])); else tops[at].V.AddRange([pa, pb, pc]);
            }
            else if (n.Z < -0.05 && n.Z > -0.999) soffit ??= n;
        }
        tops = [.. tops.OrderBy(t => t.Z)];
        var bottom = w.V.Min(v => v.Z);
        if (tops.Count < 2) return (null, "a stair whose run has fewer than two steps");
        if (soffit is not { } sn) return (null, "a stair whose run has no sloped underside (not a monolithic run)");
        // The way up: from the first step's top to the last's, in plan.
        static Vec2 Centre(List<Vec3> v) => new(v.Average(p => p.X), v.Average(p => p.Y));
        var dir = (Centre(tops[^1].V) - Centre(tops[0].V)).Normalized();
        if (dir.Length < 0.5) return (null, "a stair whose steps do not rise along a line");
        var left = dir.Perp;
        var steps = tops.Select(t => Box.Of(t.V, dir)).ToList();
        // Each step's top from its riser's line forward; the risers as high as each other, the treads as deep.
        var rises = tops.Select((t, i) => t.Z - (i == 0 ? bottom : tops[i - 1].Z)).ToList();
        var goings = steps.Skip(1).Select((s, i) => s.U0 - steps[i].U0).ToList();
        if (!Same(rises) || !Same(goings)) return (null, "a stair whose risers or treads are not all alike (winders, a later stage)");
        if (!Same(steps.Select(s => s.Du))) return (null, "a stair whose treads are not all alike");
        var (k, h, b) = (tops.Count, rises.Average(), goings.Average());
        if (Math.Abs(steps[^1].Du - b) > 1e-3) return (null, "a stair whose top tread is not as deep as the others");
        if (!Same(steps.Select(s => s.N0)) || !Same(steps.Select(s => s.N1))) return (null, "a stair whose steps are not as wide as each other");
        // The waist: the soffit's plane square to the slope under the steps' inner corners (the first riser's line at u0).
        var u0 = steps[0].U0;
        var slope = new Vec2(Vec2.Dot(sn.Xy, dir), sn.Z);
        if (Math.Abs(slope.X) < 1e-6) return (null, "a stair whose underside does not slope along it");
        // The soffit's height at the run's end (u0 + k b): its lowest point there on the end face.
        var endU = u0 + k * b;
        var soffitAtEnd = w.V.Where(v => Math.Abs(Vec2.Dot(v.Xy, dir) - endU) < 1e-4).Select(v => v.Z).DefaultIfEmpty(double.NaN).Min();
        if (double.IsNaN(soffitAtEnd)) return (null, "a stair whose run does not end under its top tread");
        var wv = bottom + k * h - soffitAtEnd;
        var waist = wv * b / Math.Sqrt(h * h + b * b);
        var foot = tops[0].Z - h - bottom;
        var start = dir * u0 + left * ((steps[0].N0 + steps[0].N1) / 2);
        return (new JsonObject
        {
            ["kind"] = "stair", ["at"] = Pt(start), ["rotation"] = R(Math.Atan2(dir.Y, dir.X) * 180 / Math.PI),
            ["risers"] = k, ["tread"] = R(b), ["width"] = R(steps[0].Dn), ["base"] = R(tops[0].Z - h), ["height"] = R(k * h),
            ["waist"] = R(waist), ["treadThickness"] = 0,
            ["clad"] = new JsonObject
            {
                ["bed"] = 0, ["riserThickness"] = 0, ["riserBed"] = 0, ["nosing"] = 0, ["topTread"] = true, ["foot"] = R(Math.Max(0, foot)), ["firstRiserSetBack"] = 0,
            },
        }, null);
    }

    // ─── Railings ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A railing as Lapin's built of its parts (decision 982): one straight run, level (not along a stair), its pieces (the bodies' separate
    /// solids) read along its line as Archicad's are (<see cref="RailingFits"/>): its rails, posts and balusters.
    /// </summary>
    public static (JsonObject? Intent, string? Why) Railing(IReadOnlyList<MeshBuilder> meshes)
    {
        var pieces = meshes.SelectMany(Pieces).ToList();
        if (pieces.Count == 0) return (null, "a railing without a body");
        var pts = pieces.SelectMany(p => p.V).ToList();
        var dir = MainAxis(pts);
        var all = Box.Of(pts, dir);
        if (all.Dn > 0.3) return (null, "a railing of more than one straight run (a later stage)");
        // Level: its top as high at both ends.
        double TopAt(double u) => pts.Where(p => Math.Abs(Vec2.Dot(p.Xy, dir) - u) < Math.Max(0.1, all.Du * 0.05)).Select(p => p.Z).DefaultIfEmpty(double.NaN).Max();
        if (Math.Abs(TopAt(all.U0) - TopAt(all.U1)) > 0.01) return (null, "a railing that rises along a stair or ramp (a later stage)");
        var baseZ = all.Z0;
        var bodies = pieces.Select(p => (IReadOnlyList<Vec3>)p.V).ToList();
        var (fit, why) = RailingFits.Read(bodies, dir, baseZ);
        if (fit == null) return (null, why ?? "a railing whose parts do not read");
        // Lapin lays its balusters from its line's start, a spacing apart: Revit's from either end. Its line runs from the end they are laid from.
        bool LaidFromStart(RailingFit f)
        {
            if (Lapin.Model.Json.Number(f.Parts["balusters"]?["spacing"]) is not { } spacing || spacing <= 0) return true;
            var d = (f.To - f.From).Normalized();
            return bodies.Where((_, i) => f.Roles[i] == "balusters").All(b =>
            {
                var u = b.Average(v => Vec2.Dot(v.Xy - f.From, d)) / spacing;
                return Math.Abs(u - Math.Round(u)) * spacing < 1e-3;
            });
        }
        if (!LaidFromStart(fit) && RailingFits.Read(bodies, -dir, baseZ) is ({ } back, _) && LaidFromStart(back)) fit = back;
        var height = Math.Max(all.Dz, Lapin.Model.Json.Number(fit.Parts["posts"]?["top"]) ?? 0);
        return (new JsonObject
        {
            ["kind"] = "railing", ["points"] = new JsonArray(Pt(fit.From), Pt(fit.To)), ["base"] = R(baseZ), ["height"] = R(height), ["parts"] = fit.Parts,
        }, null);
    }

    /// <summary>A mesh's separate pieces (its triangles that share a corner, once welded), each a mesh of its own.</summary>
    public static IEnumerable<MeshBuilder> Pieces(MeshBuilder mesh)
    {
        var w = mesh.Welded();
        var parent = Enumerable.Range(0, w.V.Count).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        foreach (var (a, b, c) in w.T) { parent[Find(a)] = Find(b); parent[Find(b)] = Find(c); }
        foreach (var group in w.T.GroupBy(t => Find(t.A)))
        {
            var piece = new MeshBuilder();
            var index = new Dictionary<int, int>();
            int At(int v) { if (!index.TryGetValue(v, out var k)) { k = index[v] = piece.V.Count; piece.V.Add(w.V[v]); } return k; }
            foreach (var (a, b, c) in group) piece.T.Add((At(a), At(b), At(c)));
            yield return piece;
        }
    }

    /// <summary>Several meshes as one (their points welded), for a reader that takes a body whole.</summary>
    public static MeshBuilder Merged(IEnumerable<MeshBuilder> meshes)
    {
        var o = new MeshBuilder();
        foreach (var m in meshes)
        {
            var off = o.V.Count;
            o.V.AddRange(m.V);
            foreach (var (a, b, c) in m.T) o.T.Add((a + off, b + off, c + off));
        }
        return o.Welded();
    }

    // ─── Roofs ────────────────────────────────────────────────────────────────

    /// <summary>
    /// A roof as Lapin's (the roof configurator, decision 882 A4's intent) from its body (one solid): a sloped one over a convex outline,
    /// each edge of it an eave (a plane sloping down to it, its fascia plumb or square to the slope) or a gable (a vertical face on it),
    /// every plane as thick (square to its slope) as the others; its contour the line where the planes' undersides are as high as the
    /// highest eave's underside; each eave's overhang from there out; one layer, the roof's thickness (<paramref name="layers"/>' when they
    /// come to it). A flat one over a convex outline, a deck under a covering, only with its layers (bottom up): else why not.
    /// </summary>
    public static (JsonObject? Intent, string? Why) Roof(MeshBuilder body, IReadOnlyList<(string? Material, double Thickness)>? layers)
    {
        if (body.T.Count == 0) return (null, "a roof without a body");
        var w = body.Welded();
        var planes = new List<(Vec3 N, double D, List<Vec3> V)>();
        foreach (var (a, b, c) in w.T)
        {
            var (pa, pb, pc) = (w.V[a], w.V[b], w.V[c]);
            var n = Vec3.Cross(pb - pa, pc - pa);
            if (n.Length < 1e-12) continue;
            n = n.Normalized();
            var d = Vec3.Dot(n, pa);
            var at = planes.FindIndex(p => Vec3.Dot(p.N, n) > 1 - 1e-6 && Math.Abs(p.D - d) < 1e-4);
            if (at < 0) planes.Add((n, d, [pa, pb, pc])); else planes[at].V.AddRange([pa, pb, pc]);
        }
        var hull = Polygon2.ConvexHull(w.V.Select(v => v.Xy));
        // Its layers as given, when they come to its thickness; else one, of that thickness.
        JsonArray Layers(double thickness) =>
            layers is { Count: > 0 } ls && Math.Abs(ls.Sum(l => l.Thickness) - thickness) < 1e-3
                ? new JsonArray([.. ls.Select(l => (JsonNode)new JsonObject { ["material"] = l.Material, ["thickness"] = R(l.Thickness) })])
                : new JsonArray(new JsonObject { ["material"] = null, ["thickness"] = R(thickness) });
        if (planes.All(p => p.N.Z > 0.999 || p.N.Z < -0.999 || Math.Abs(p.N.Z) < 1e-6))
        {
            // Flat: a slab over its outline (convex, which its top fills), its layers its layer set's, a deck under a covering.
            double TopArea() => planes.Where(p => p.N.Z > 0.999).Sum(p => Enumerable.Range(0, p.V.Count / 3).Sum(i => Vec3.Cross(p.V[3 * i + 1] - p.V[3 * i], p.V[3 * i + 2] - p.V[3 * i]).Length / 2));
            if (Math.Abs(TopArea() - Math.Abs(Polygon2.SignedArea(hull))) > 1e-3 * Math.Abs(Polygon2.SignedArea(hull))) return (null, "a flat roof of an outline with recesses or holes (a later stage)");
            var (z0, z1) = (w.V.Min(v => v.Z), w.V.Max(v => v.Z));
            var flatLayers = Layers(z1 - z0);
            if (flatLayers.Count < 2) return (null, "a flat roof whose layers are not given (Lapin's is a deck under a covering)");
            return (new JsonObject
            {
                ["kind"] = "roof", ["shape"] = "flat", ["contour"] = new JsonArray([.. Polygon2.EnsureCcw(hull).Select(p => (JsonNode)Pt(p))]), ["z"] = R(z0), ["layers"] = flatLayers,
            }, null);
        }
        var tops = planes.Where(p => p.N.Z > 0.05 && p.N.Z < 0.999).ToList();
        if (tops.Count == 0) return (null, "a roof without sloped planes");
        // The outline's corners only (no point on an edge's line).
        var outline = new List<Vec2>();
        for (var i = 0; i < hull.Length; i++)
        {
            var (p, q, r) = (hull[(i - 1 + hull.Length) % hull.Length], hull[i], hull[(i + 1) % hull.Length]);
            if (Math.Abs(Vec2.Cross((q - p).Normalized(), (r - q).Normalized())) > 1e-6) outline.Add(q);
        }
        if (outline.Count < 3) return (null, "a roof without an outline in plan");
        static double Area(IReadOnlyList<Vec2> ring) => Math.Abs(Polygon2.SignedArea(ring));
        var edges = new JsonArray();
        var overhangs = new List<double>();
        var eaveZ = new List<(int Edge, double Z, double Tan)>();
        double? thickness = null;
        for (var i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            var along = (b - a).Normalized();
            var outward = new Vec2(along.Y, -along.X);
            bool OnEdge(Vec3 v) => Math.Abs(Vec2.Dot(v.Xy - a, outward)) < 1e-3;
            var top = tops.FirstOrDefault(p => Vec2.Dot(p.N.Xy.Normalized(), outward) > 1 - 1e-5 && p.V.Any(OnEdge));
            var fascia = planes.FirstOrDefault(p => Math.Abs(p.N.Z) < 1e-3 && Vec2.Dot(p.N.Xy.Normalized(), outward) > 1 - 1e-5 && p.V.All(OnEdge));
            if (top.V == null)
            {
                if (fascia.V == null) return (null, "a roof an edge of which is neither an eave nor a gable");
                edges.Add((JsonNode)new JsonObject { ["kind"] = "gable", ["pitch"] = 0, ["overhang"] = 0 });
                overhangs.Add(0);
                continue;
            }
            // Its underside: the plane parallel to its top, facing down.
            var under = planes.FirstOrDefault(p => Vec3.Dot(p.N, -top.N) > 1 - 1e-5);
            if (under.V == null) return (null, "a roof plane without an underside parallel to it");
            static double ZOn((Vec3 N, double D, List<Vec3> V) p, Vec2 xy) => (p.D - p.N.X * xy.X - p.N.Y * xy.Y) / p.N.Z;
            var tv = ZOn(top, a) - ZOn(under, a);
            var pitch = Math.Atan2(top.N.Xy.Length, top.N.Z);
            var t = tv * Math.Cos(pitch);
            if (thickness is { } t0 && Math.Abs(t0 - t) > 1e-3) return (null, "a roof whose planes are not all as thick");
            thickness ??= t;
            var cut = fascia.V != null ? "plumb" : "square";
            edges.Add((JsonNode)new JsonObject { ["kind"] = "eave", ["pitch"] = R(pitch * 180 / Math.PI), ["overhang"] = 0, ["cut"] = cut });
            eaveZ.Add((i, ZOn(under, a), Math.Tan(pitch)));
            overhangs.Add(0);
        }
        if (eaveZ.Count == 0) return (null, "a roof with no eave");
        var z = eaveZ.Max(e => e.Z);
        foreach (var (edge, ez, tan) in eaveZ)
        {
            var oh = (z - ez) / tan;
            overhangs[edge] = oh;
            edges[edge]!["overhang"] = R(oh);
        }
        if (Polygon2.SignedArea(outline) <= 0) return (null, "a roof whose outline does not read");
        var contour = Polygon2.Offset(outline, [.. overhangs.Select(o => -o)]);
        if (Area(contour) < 1e-4) return (null, "a roof whose contour does not read");
        return (new JsonObject
        {
            ["kind"] = "roof", ["contour"] = new JsonArray([.. contour.Select(p => (JsonNode)Pt(p))]), ["z"] = R(z), ["edges"] = edges,
            ["layers"] = Layers(thickness ?? 0),
        }, null);
    }
}
