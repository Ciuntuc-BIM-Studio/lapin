using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Foreign IFC walls and floors rebuilt natively (docs/spec-ifc.md,
/// Recunoașterea). A wall: from its vertical prism's footprint, the axis along
/// the long sides, the thickness across them, the height from the sweep; its
/// layers from the file's layer set, else one layer of its material; its
/// openings from their boxes in the wall's frame, filled with doors and
/// windows whose types come from the file's (or from their size). A floor:
/// the prism's base as the contour, its holes as openings, its height as the
/// thickness. Each keeps the file's GlobalId as its id.
/// </summary>
public sealed class ForeignElements : IIfcRecognizer
{
    // A floor from 10 mm, as a wall (decision 1024: a ceiling or a finish floor of 20 mm, Archicad's slabs); the gate measures it.
    const double MinThickness = 0.01, MaxThickness = 1.2, MinSlabThickness = 0.01, MaxSlabThickness = 1.5;

    public bool Takes(string ifcClass) => ifcClass is IfcClass.Wall or "IfcWallStandardCase" or IfcClass.Slab or IfcClass.Space or IfcClass.Roof or CurtainWalls.Class or IfcClass.Stair or "IfcRailing";

    public string? Recognize(IEdit edit, ForeignElement e, RecognitionContext ctx) => e.IfcClass switch
    {
        IfcClass.Wall or "IfcWallStandardCase" => Wall(edit, e, ctx),
        IfcClass.Slab => Slab(edit, e, ctx),
        IfcClass.Space => Room(edit, e, ctx),
        IfcClass.Roof => Roofs.ForeignRoofs.Recognize(edit, e, ctx),
        CurtainWalls.Class => CurtainWall(edit, e, ctx),
        IfcClass.Stair => Stair(edit, e, ctx),
        "IfcRailing" => Railing(edit, e, ctx),
        _ => null,
    };

    /// <summary>
    /// A railing its program describes (decision 982, Archicad: <see cref="ForeignElement.Intent"/> <c>{kind: "railing", points, base, height,
    /// parts}</c>): Lapin's railing of its own along the line, built of those parts (<see cref="Stairs.Railings.Built"/>).
    /// </summary>
    static string? Railing(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        if (e.Intent is not { } it || (string?)it["kind"] != "railing" || it["parts"] is not JsonObject parts || it["points"] is not JsonArray pa || pa.Count < 2)
        { ctx.Skip("a railing only its body describes"); return null; }
        var storey = edit.Model.Get(e.StoreyId);
        if (storey == null) { ctx.Skip("a railing without a storey"); return null; }
        var pts = pa.OfType<JsonArray>().Select(q => new Vec2(Json.Number(q[0]) ?? 0, Json.Number(q[1]) ?? 0)).ToList();
        return Stairs.Railings.PlaceRecognised(edit, storey.Id, pts, (Json.Number(it["base"]) ?? 0) - storey.Num("elevation"), Json.Number(it["height"]) ?? 1, parts, e.Name, e.GlobalId);
    }

    /// <summary>
    /// A stair its program describes (decision 981, Archicad: <see cref="ForeignElement.Intent"/> <c>{kind: "stair", at, rotation, risers,
    /// tread, width, base, height, waist, treadThickness, clad: {bed, riserThickness, riserBed, nosing, topTread, foot, firstRiserSetBack}}</c>):
    /// Lapin's straight concrete stair, clad as the source's, no railing of its own (the source's railings are their own elements).
    /// </summary>
    static string? Stair(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        if (e.Intent is not { } it || (string?)it["kind"] != "stair" || it["clad"] is not JsonObject cj) { ctx.Skip("a stair only its body describes"); return null; }
        double N(JsonNode? n) => Json.Number(n) ?? 0;
        var storey = edit.Model.Get(e.StoreyId);
        if (storey == null) { ctx.Skip("a stair without a storey"); return null; }
        var clad = new Stairs.StairCladding(N(cj["bed"]), N(cj["riserThickness"]), N(cj["riserBed"]), N(cj["nosing"]), cj["topTread"] is JsonValue tv && tv.TryGetValue<bool>(out var top) && top,
            N(cj["foot"]), N(cj["firstRiserSetBack"]));
        var d = Stairs.StairSpec.Default(e.TypeName is { Length: > 0 } tn ? tn : "Stair");
        var spec = d with
        {
            Shape = "straight", Width = N(it["width"]),
            Construction = d.Construction with { Kind = "rc", Waist = N(it["waist"]) },
            Finish = new Stairs.StairFinish(N(it["treadThickness"]), d.Finish.TreadMaterial, clad.Nosing, clad),
            Railing = d.Railing with { Sides = "none" },
        };
        var at = it["at"] is JsonArray { Count: 2 } aa ? new Vec2(N(aa[0]), N(aa[1])) : default;
        try
        {
            return Stairs.StairsModule.PlaceRecognised(edit, storey.Id, spec, at, N(it["rotation"]), (int)N(it["risers"]), N(it["tread"]), N(it["width"]),
                N(it["base"]) - storey.Num("elevation"), N(it["height"]), e.GlobalId);
        }
        catch (CommandException ex) { ctx.Skip($"a stair Lapin cannot make so ({ex.Message.TrimEnd('.')})"); return null; }
    }

    /// <summary>
    /// A curtain wall its program describes (decision 979, Archicad: <see cref="ForeignElement.Intent"/> <c>{kind: "curtainWall", spec,
    /// start, end, base, height}</c>, the axis in the panels' plane, the spec its grid, members and panels): Lapin's curtain wall of that spec.
    /// One only its body describes stays the reference it is.
    /// </summary>
    static string? CurtainWall(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        if (e.Intent is not { } it || (string?)it["kind"] != "curtainWall" || it["spec"] is not JsonObject sj) { ctx.Skip("a curtain wall only its body describes"); return null; }
        static Vec2 P(JsonNode? n) => n is JsonArray { Count: 2 } a ? new Vec2(Json.Number(a[0]) ?? 0, Json.Number(a[1]) ?? 0) : default;
        var spec = CurtainSpec.From(sj);
        if (spec.Problem() is { } problem) { ctx.Skip($"a curtain wall Lapin cannot make so ({problem.TrimEnd('.')})"); return null; }
        var storey = edit.Model.Get(e.StoreyId);
        if (storey == null) { ctx.Skip("a curtain wall without a storey"); return null; }
        string? made = null;
        try
        {
            made = CurtainWalls.PlaceRecognised(edit, storey.Id, spec, e.TypeName, P(it["start"]), P(it["end"]), Json.Number(it["height"]) ?? 0,
                (Json.Number(it["base"]) ?? 0) - storey.Num("elevation"), e.GlobalId, it["grid"] is JsonObject g ? CurtainGridEdits.From(g) : null);
            // Its doors (decision 1184), each in its cell, filling it.
            foreach (var d in (it["doors"] as JsonArray ?? []).OfType<JsonObject>()) CurtainDoor(edit, made, storey.Id, d, ctx);
            // Its windows (forum topic 380), each in its cell, as its doors are.
            foreach (var d in (it["windows"] as JsonArray ?? []).OfType<JsonObject>()) CurtainWindow(edit, made, storey.Id, d, ctx);
            return made;
        }
        catch (CommandException ex)
        {
            if (made != null)
            {
                foreach (var door in CurtainCells.FillsOf(edit.Model, edit.Model.Get(made)!)) edit.Remove(door.Id);
                edit.Remove(made);
            }
            ctx.Skip($"a curtain wall Lapin cannot make so ({ex.Message.TrimEnd('.')})");
            return null;
        }
    }

    /// <summary>
    /// A door in a recognised curtain wall's cell (decision 1184; intent from the bridge's <c>BodyIntents.CurtainDoor</c>): Lapin's curtain wall
    /// door (report #133) filling its cell, on the bottom member when the source's stands on it, of a frameless glass type (decision 444)
    /// as the source's glass is: its thickness, its gaps, its place across, its fittings not modelled (the source has none), no handle (as
    /// a door read from its parts, decision 970). One type per name and spec, the project's when it has that one. Its GlobalId kept
    /// when free; hinged opposite the source's handle; it opens to the wall's left (its body does not say).
    /// </summary>
    static void CurtainDoor(IEdit edit, string wallId, string storeyId, JsonObject d, RecognitionContext ctx)
    {
        var m = edit.Model;
        double N(string k) => Json.Number(d[k]) ?? 0;
        var name = (string?)d["typeName"] is { Length: > 0 } tn ? tn : $"Curtain wall door {Lapin.Model.Numbers.Mm(N("width"))}×{Lapin.Model.Numbers.Mm(N("height"))}";
        var basis = JoinerySpec.DefaultDoor(name);
        var spec = (string?)d["kind"] == "framed" ? FramedLeaves(basis, d) : basis with
        {
            Width = Math.Round(N("width"), 4), Height = Math.Round(N("height"), 4), SillHeight = 0,
            Frame = basis.Frame with { Offset = N("offset") },
            Panels = [new JoineryPanel(0, 0, "swing-left")],
            Details = new JoineryDetails(Reveal: new JoineryReveal("none")),
            Lintel = NoLintel, Board = new JoineryBoard(0, 0), Threshold = 0,
            Frameless = new JoineryFrameless("none", N("glass"), N("gap"), N("floor")),
            Hardware = new JoineryHardware("none"),
        };
        if (Joinery.Problem(spec) is { } problem) throw new CommandException(problem);
        var json = spec.ToJson().ToJsonString();
        var type = m.OfClass(IfcClass.DoorType).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) && JoinerySpec.From(t.Attrs["spec"]) is { } s
            && (s with { Name = spec.Name, Mark = spec.Mark }).ToJson().ToJsonString() == json);
        if (type == null)
        {
            type = Openings.CreateType(edit, spec);
            ctx.CreatedTypes.Add(type.Id);
        }
        var attrs = new JsonObject { [CurtainCells.CellKey] = (string?)d["cell"], ["fit"] = true, ["flipHand"] = (string?)d["hinge"] == "end", ["flipSide"] = false };
        if (d["onSill"] is JsonValue sv && sv.TryGetValue<bool>(out var onSill) && onSill) attrs["onSill"] = true;
        var id = (string?)d["id"] is { Length: 22 } gid && m.Get(gid) == null ? gid : edit.NewId();
        var mark = DoorMark(spec, m);
        var door = new Entity(id, IfcClass.Door, ((string?)d["name"])?.Trim() is { Length: > 0 } dn ? dn : mark, attrs, "DOOR");
        edit.Add(door);
        edit.Relate(IfcClass.RelDefinesByType, type.Id, door.Id);
        Spatial.Contain(edit, storeyId, door.Id);
        edit.Relate(IfcClass.RelAggregates, wallId, door.Id);
        if (CurtainCells.SeatOf(m, m.Get(door.Id)!) is { Problem: { } why }) throw new CommandException($"its door {door.Name}: {why}");
        ctx.Made.Add(door.Id);
    }

    /// <summary>
    /// A curtain wall door of framed leaves and no frame (decision 1227; intent from the bridge's <c>BodyIntents.CurtainDoor</c>, <c>kind</c>
    /// "framed"): one leaf or two side by side (<c>leaves</c>), each a glazed leaf <c>leaf</c> thick with its glass <c>glass</c> thick set
    /// <c>stile</c> in from its sides (<c>glassBottom</c>, <c>glassTop</c> from its bottom and top when otherwise), two meeting butt <c>gap</c>
    /// apart; clear of the cell's sides by <c>side</c> and of its head by <c>head</c>, <c>rise</c> over its bottom; <c>offset</c> across.
    /// No frame, threshold, lintel or board; no handle (its fittings are the gate's hardware, as a door read from its parts, decision 970).
    /// </summary>
    static JoinerySpec FramedLeaves(JoinerySpec basis, JsonObject d)
    {
        double N(string k, double or = 0) => Json.Number(d[k]) ?? or;
        double? Opt(string k) => Json.Number(d[k]) is { } v && Math.Abs(v - N("stile")) > 1e-6 ? Math.Round(v, 5) : null;
        var two = (int)N("leaves", 1) == 2;
        var (side, head, rise) = (N("side"), N("head"), N("rise"));
        return basis with
        {
            Width = Math.Round(N("width"), 4), Height = Math.Round(N("height"), 4), SillHeight = 0,
            Frame = basis.Frame with { Depth = Math.Round(N("leaf"), 5), Offset = N("offset") },
            Sash = basis.Sash with
            {
                Width = Math.Round(N("stile"), 5), LeafThickness = Math.Round(N("leaf"), 5), GlassThickness = Math.Round(N("glass"), 5), Glazing = null,
                // Clear of the cell's sides and head (a lap under 0, decision 1128) and off its bottom (decision 1098).
                Lap = side > 1e-6 ? -Math.Round(side, 5) : null, LapTop = Math.Abs(head - side) > 1e-6 ? -Math.Round(head, 5) : null,
                Rise = rise > 1e-6 ? Math.Round(rise, 5) : null, GlassBottom = Opt("glassBottom"), GlassTop = Opt("glassTop"),
            },
            Columns = two ? d["columns"] is JsonArray { Count: 2 } cs && Json.Number(cs[0]) is > 0 and var c0 && Json.Number(cs[1]) is > 0 and var c1 ? [Math.Round(c0, 5), Math.Round(c1, 5)] : [1, 1] : [1], Rows = [1],
            Panels = two
                ? [new JoineryPanel(0, 0, "swing-left", Glazed: true, Infill: "glass"), new JoineryPanel(1, 0, "swing-right", Glazed: true, Infill: "glass")]
                : [new JoineryPanel(0, 0, "swing-left", Glazed: true, Infill: "glass")],
            Mullions = two ? [0] : null,
            Meeting = two ? new JoineryMeeting("butt", Bolts: false, Gap: Math.Round(N("gap"), 5)) : null,
            Details = new JoineryDetails(Reveal: new JoineryReveal("none")),
            Lintel = NoLintel, Board = new JoineryBoard(0, 0), Threshold = 0,
            Hardware = new JoineryHardware("none"),
            NoFrame = true,
        };
    }

    /// <summary>
    /// A window in a recognised curtain wall's cell (forum topic 380), as its doors are (decision 1184): Lapin's curtain wall window
    /// filling its cell, or (<c>fit</c> false) at its <c>width</c> and <c>height</c> <c>sill</c> over the cell's bottom; a fixed light in an
    /// aluminium frame its intent's <c>frameWidth</c> (default 50 mm) wide and <c>frameDepth</c> deep, <c>offset</c> across, its glass
    /// <c>glass</c> thick, no sill or board. One type per name and spec; its GlobalId kept when free.
    /// </summary>
    static void CurtainWindow(IEdit edit, string wallId, string storeyId, JsonObject d, RecognitionContext ctx)
    {
        var m = edit.Model;
        double N(string k, double or = 0) => Json.Number(d[k]) ?? or;
        var name = (string?)d["typeName"] is { Length: > 0 } tn ? tn : $"Curtain wall window {Lapin.Model.Numbers.Mm(N("width"))}×{Lapin.Model.Numbers.Mm(N("height"))}";
        var basis = JoinerySpec.DefaultWindow(name);
        var spec = basis with
        {
            Width = Math.Round(N("width"), 4), Height = Math.Round(N("height"), 4), SillHeight = 0,
            Frame = basis.Frame with { Width = N("frameWidth", 0.05), Depth = N("frameDepth", basis.Frame.Depth), Offset = N("offset") },
            Columns = [1], Rows = [1],
            Panels = [new JoineryPanel(0, 0, "fixed")],
            Sash = basis.Sash with { GlassThickness = N("glass", basis.Sash.GlassThickness) },
            Details = new JoineryDetails(Reveal: new JoineryReveal("none")),
            Lintel = NoLintel, Board = new JoineryBoard(0, 0),
        };
        if (Joinery.Problem(spec) is { } problem) throw new CommandException(problem);
        var json = spec.ToJson().ToJsonString();
        var type = m.OfClass(IfcClass.WindowType).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) && JoinerySpec.From(t.Attrs["spec"]) is { } s
            && (s with { Name = spec.Name, Mark = spec.Mark }).ToJson().ToJsonString() == json);
        if (type == null)
        {
            type = Openings.CreateType(edit, spec);
            ctx.CreatedTypes.Add(type.Id);
        }
        var fit = d["fit"] is not JsonValue fv || !fv.TryGetValue<bool>(out var f) || f;
        var attrs = new JsonObject { [CurtainCells.CellKey] = (string?)d["cell"], ["fit"] = fit, ["flipHand"] = false, ["flipSide"] = false };
        if (!fit && N("sill") > 1e-9) attrs[CurtainCells.SillKey] = N("sill");
        var id = (string?)d["id"] is { Length: 22 } gid && m.Get(gid) == null ? gid : edit.NewId();
        var mark = $"{spec.Mark}{m.OfClass(IfcClass.Window).Count() + 1}";
        var window = new Entity(id, IfcClass.Window, ((string?)d["name"])?.Trim() is { Length: > 0 } dn ? dn : mark, attrs, "WINDOW");
        edit.Add(window);
        edit.Relate(IfcClass.RelDefinesByType, type.Id, window.Id);
        Spatial.Contain(edit, storeyId, window.Id);
        edit.Relate(IfcClass.RelAggregates, wallId, window.Id);
        if (CurtainCells.SeatOf(m, m.Get(window.Id)!) is { Problem: { } why }) throw new CommandException($"its window {window.Name}: {why}");
        ctx.Made.Add(window.Id);
    }

    static string DoorMark(JoinerySpec spec, IModelView m) => $"{spec.Mark}{m.OfClass(IfcClass.Door).Count() + 1}";

    // ─── Rooms ────────────────────────────────────────────────────────────────

    /// <summary>
    /// A room from a foreign space: its outline from its body (the base of its
    /// largest vertical prism, its holes as islands; else its FootPrint curve;
    /// else the outline of its floor's faces), its height and its base above
    /// the storey from the body; its name from LongName and its number from
    /// Name (as most tools write them; Name alone, or Name the same as
    /// LongName, is its name, and its number is Pset_SpaceCommon's Reference
    /// or the storey's next one); its function from ObjectType or the file's
    /// category or occupancy, its department and floor finish from its
    /// property sets. A space whose shape gives no outline still comes in,
    /// with its properties, as a room without an outline (drawn nowhere until
    /// it is given one). It keeps its outline.
    /// </summary>
    string? Room(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        var storey = edit.Model.Get(e.StoreyId);
        if (storey == null) { ctx.Skip("a space without a storey"); return null; }
        IReadOnlyList<Vec2>? outer = null;
        List<IReadOnlyList<Vec2>> islands = [];
        double? height = null, baseZ = null;
        if (e.Prisms.Where(p => p.Vertical && p.Height > 1e-3).MaxBy(p => Math.Abs(Polygon2.SignedArea(Footprints.Plan(p.Outer)))) is { } prism)
        {
            outer = Footprints.Plan(prism.Outer);
            islands = prism.Holes.Select(h => (IReadOnlyList<Vec2>)Footprints.Plan(h)).Where(h => h.Count >= 3).ToList();
            height = prism.Height;
            baseZ = Math.Min(prism.BaseZ, prism.BaseZ + prism.Sweep.Z);
        }
        else
        {
            if (e.Footprint is { Count: > 0 } fp)
            {
                outer = fp[0];
                islands = fp.Skip(1).Where(h => h.Count >= 3 && Polygon2.Contains(fp[0], h[0])).ToList();
            }
            if (e.Box is { } b) { height = b.Max.Z - b.Min.Z; baseZ = b.Min.Z; }
        }
        if (outer != null && (outer.Count < 3 || Math.Abs(Polygon2.SignedArea(outer)) < 1e-3)) outer = null;
        var attrs = new JsonObject { ["auto"] = false };
        if (outer != null)
        {
            attrs["contour"] = SectionPaths.PointsJson(Polygon2.EnsureCcw(outer));
            if (islands.Count > 0) attrs["islands"] = new JsonArray(islands.Select(i => (JsonNode)SectionPaths.PointsJson(i)).ToArray());
        }
        else ctx.Notes.Add("a space whose shape gives no outline came in as a room without an outline, with its properties: select it (the browser's IFC tab) and give it one in its properties");
        var longName = e.LongName?.Trim() is { Length: > 0 } ln ? ln : null;
        var plainName = e.Name?.Trim() is { Length: > 0 } nm && !Placeholder(nm) ? nm : null;
        var name = longName ?? plainName ?? "Room";
        var number = longName != null && plainName != null && !string.Equals(plainName, longName, StringComparison.OrdinalIgnoreCase) ? plainName
            : Property(e, ("Pset_SpaceCommon", "Reference"), (null, "Number")) is { } reference && !string.Equals(reference, name, StringComparison.OrdinalIgnoreCase) ? reference
            : Rooms.NextNumber(edit.Model, storey.Id);
        attrs["number"] = number;
        if ((e.ObjectType?.Trim() is { Length: > 0 } ot ? ot : Property(e, ("Pset_SpaceCommon", "Category"), ("Pset_SpaceOccupancyRequirements", "OccupancyType"), (null, "Occupancy"), (null, "Function"))) is { } fn)
            attrs["function"] = fn;
        if (Property(e, (null, "Department")) is { } department) attrs["department"] = department;
        if (Property(e, ("Pset_SpaceCoveringRequirements", "FloorCovering"), ("Pset_SpaceCommon", "FloorCovering"), (null, "Floor Finish"), (null, "FloorFinish")) is { } floor) attrs["finishFloor"] = floor;
        if (height is { } h && h > 0.1 && Math.Abs(h - WallTop.StoreyHeight(storey)) > 1e-3) attrs["height"] = Math.Round(h, 6);
        if (baseZ is { } z && Math.Round(z - storey.Num("elevation"), 6) is var offset && Math.Abs(offset) > 1e-3) attrs["baseOffset"] = offset;
        var id = GlobalId.IsValid(e.GlobalId) && edit.Model.Get(e.GlobalId) == null ? e.GlobalId : edit.NewId();
        edit.Add(new Entity(id, Rooms.Class, name, attrs));
        edit.Relate(IfcClass.RelContainedInSpatialStructure, storey.Id, id);
        ctx.Made.Add(id);
        return id;
    }

    /// <summary>
    /// The first of these properties the element has, as text (a set of null:
    /// the property in any of its sets); empty values, and values that are
    /// only a placeholder such as ArchiCAD's „&lt;Raumnummer&gt;”, are none.
    /// </summary>
    static string? Property(ForeignElement e, params (string? Set, string Name)[] wanted)
    {
        foreach (var (set, name) in wanted)
            foreach (var (setName, props) in e.Properties)
            {
                if (set != null && !string.Equals(setName, set, StringComparison.OrdinalIgnoreCase) || props is not JsonObject o) continue;
                foreach (var (k, v) in o)
                    if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase) && v is JsonValue jv && jv.TryGetValue<string>(out var text)
                        && text.Trim() is { Length: > 0 } t && !Placeholder(t))
                        return t;
            }
        return null;
    }

    /// <summary>No lintel: what recognised walls and doors and windows have, as the file has none of Lapin's (a lintel the file models is an element of its own).</summary>
    internal static readonly LintelRule NoLintel = LintelRule.Default with { Mode = "none" };

    /// <summary>A property of a set (by name, any case) as a number, from a number or a text in the invariant culture; null without one.</summary>
    static double? Number(JsonObject properties, string set, string name)
    {
        if (Value(properties, set, name) is not JsonValue v) return null;
        if (v.TryGetValue<double>(out var d)) return d;
        return v.TryGetValue<string>(out var t) && double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) ? x : null;
    }

    /// <summary>A property of a set as a yes or no, from a boolean or its text (True, .T., yes); null without one.</summary>
    static bool? Flag(JsonObject properties, string set, string name)
    {
        if (Value(properties, set, name) is not JsonValue v) return null;
        if (v.TryGetValue<bool>(out var b)) return b;
        return v.TryGetValue<string>(out var t) ? t.Trim().Trim('.').ToUpperInvariant() switch { "T" or "TRUE" or "YES" or "1" => true, "F" or "FALSE" or "NO" or "0" => false, _ => null } : null;
    }

    static JsonNode? Value(JsonObject properties, string set, string name)
    {
        foreach (var (setName, props) in properties)
            if (string.Equals(setName, set, StringComparison.OrdinalIgnoreCase) && props is JsonObject o)
                foreach (var (k, v) in o)
                    if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) return v;
        return null;
    }

    /// <summary>
    /// A tapered wall's faces where a plumb wall running into it stands (decision 1182): at that wall's base and at its top, as the
    /// tapered wall's layers lie there (its leaning face moved in or out with the height), so a T join ends the plumb wall on the
    /// leaning face (Lapin builds it so, the join worked out at the tapered wall's base and top and lofted between) when the file's
    /// does. None for any other pair.
    /// </summary>
    static IEnumerable<JoinWall> TaperedFaces(IModelView m, Entity e, Entity other, JoinWall frame)
    {
        if (e.Class != IfcClass.Wall || other.Class != IfcClass.Wall || WallTaper.Of(m, e) != null || WallTaper.Of(m, other) is not { } taper) yield break;
        var bands = Walls.SectionPlumb(m, other);
        if (bands.Count == 0) yield break;
        var z0 = Spatial.Base(m, other);
        var eb = Spatial.Base(m, e);
        foreach (var z in new[] { eb, eb + Walls.HeightOf(m, e) })
        {
            var h = z - z0;
            if (h <= 1e-6 || h > taper.Height + 1e-6) continue;
            var at = taper.At(bands, Math.Min(h, taper.Height));
            yield return frame with { YMin = at.Min(b => b.From), YMax = at.Max(b => b.To) };
        }
    }

    /// <summary>A text that only stands for a value not filled in („&lt;Raumnummer&gt;”, as ArchiCAD writes an empty zone number).</summary>
    static bool Placeholder(string t) => t.Length > 2 && t[0] == '<' && t[^1] == '>';

    /// <summary>
    /// Finishes exported as walls of their own made layers of the walls they cover (<see cref="FinishLayers"/>), then
    /// the walls made this import joined where the file's walls meet the way a join of Lapin's would leave them
    /// (<see cref="FoundJoins"/>: a mitre, a butt, a T, in line; their ends otherwise square where the file's end), their
    /// openings kept where the file has them while their axes go to the joints.
    /// </summary>
    public void Finish(IEdit edit, RecognitionContext ctx)
    {
        if (FinishLayers.Absorb(edit, ctx.Made, ctx).Count > 0) ctx.Made.RemoveAll(id => edit.Model.Get(id) == null);
        if (ctx.Services.Get<IPathElements>() is not { } paths) return;
        var walls = ctx.Made.Where(id => edit.Model.Get(id)?.Class == IfcClass.Wall).ToList();
        // A wall that took finishes as layers: its footprint and theirs, as one (the outline round them all); its core's own ends kept, for the free ones.
        var cores = new Dictionary<string, (Vec2 Start, Vec2 End, IReadOnlyList<Vec2> Print)>();
        foreach (var id in walls)
        {
            if ((edit.Model.Get(id)!.Attrs["imported"] as JsonObject)?["absorbed"] is not JsonArray absorbed || absorbed.Count == 0) continue;
            var prints = absorbed.Select(a => (string?)a?["id"]).Prepend(id).Select(x => x != null && ctx.Footprints.TryGetValue(x, out var fp) ? fp : null).ToList();
            if (prints.Any(p => p == null)) { ctx.Footprints.Remove(id); continue; }
            var w0 = edit.Model.Get(id)!;
            cores[id] = (Walls.Start(w0), Walls.End(w0), prints[0]!);
            ctx.Footprints[id] = Polygon2.ConvexHull(prints.SelectMany(p => p!));
        }
        // Each opening's place in plan: a join moves its wall's start, which its place along the wall is measured from.
        var placed = new List<(string Opening, string Wall, Vec2 At)>();
        // And a wall's own top (a gable), measured from its start too.
        var starts = new Dictionary<string, Vec2>();
        foreach (var id in walls)
        {
            var w = edit.Model.Get(id)!;
            var (s, d) = (Walls.Start(w), (Walls.End(w) - Walls.Start(w)).Normalized());
            foreach (var op in Openings.Of(edit.Model, id))
                placed.Add((op.Id, id, s + d * op.Num("along")));
            if (w.Attrs[WallTops.TopProfileKey] != null) starts[id] = s;
        }
        // A wall whose layers end where the file's do, each its own way (Walls.LayerEndsKey), keeps those ends: no join takes them.
        try { FoundJoins.Make(edit, paths, [.. walls.Where(id => edit.Model.Get(id)!.Attrs[Walls.LayerEndsKey] == null)], ctx.Footprints, connections: ctx.Connections, asBodies: ctx.JoinsAsBodies, meets: TaperedFaces); }
        catch (CommandException ex) { ctx.Notes.Add($"Walls not joined: {ex.Message}"); }
        foreach (var (id, core) in cores) FinishEnds(edit, id, core.Start, core.End, core.Print);
        foreach (var (wallId, was) in starts)
        {
            if (edit.Model.Get(wallId) is not { } w || w.Attrs[WallTops.TopProfileKey] is not JsonArray top) continue;
            var shift = Math.Round(Vec2.Dot(Walls.Start(w) - was, (Walls.End(w) - Walls.Start(w)).Normalized()), 6);
            if (Math.Abs(shift) < 1e-6) continue;
            var attrs = w.CloneAttrs();
            attrs[WallTops.TopProfileKey] = WallTops.ProfileJson(top.OfType<JsonArray>().Select(q => ((double)q[0]! - shift, (double)q[1]!)));
            edit.Replace(w.With(attrs: attrs));
        }
        foreach (var (opId, wallId, at) in placed)
        {
            if (edit.Model.Get(opId) is not { } op || edit.Model.Get(wallId) is not { } w) continue;
            var along = Math.Round(Vec2.Dot(at - Walls.Start(w), (Walls.End(w) - Walls.Start(w)).Normalized()), 6);
            if (Math.Abs(along - op.Num("along")) < 1e-6) continue;
            var attrs = op.CloneAttrs();
            attrs["along"] = along;
            edit.Replace(op.With(attrs: attrs));
        }
    }

    /// <summary>
    /// A wall's free ends where it took finishes as layers: the core where the file's ends (square there), the finishes run on
    /// past it, or stopping short of it, as far as the file's do (<see cref="Walls.LayerEndsKey"/>: a render round a free corner,
    /// a plaster stopping before a reveal). Without this the outline round them all, stepped at that end, would square the
    /// whole wall halfway between the core's end and the finish's. An end a join takes is the join's; a core whose own end is
    /// not square is left to the joins' reading (the gate measures it).
    /// </summary>
    static void FinishEnds(IEdit edit, string id, Vec2 start, Vec2 end, IReadOnlyList<Vec2> corePrint)
    {
        const double tol = 1e-3;
        if (edit.Model.Get(id) is not { } w || (w.Attrs["imported"] as JsonObject)?["absorbed"] is not JsonArray absorbed) return;
        var length = (end - start).Length;
        if (length < 1e-3) return;
        var dir = (end - start).Normalized();
        // The core's footprint square at an end of the axis it was read on: both its faces end there (not cut at an angle, not stepped).
        var left = dir.Perp;
        var uv = corePrint.Select(p => (U: Vec2.Dot(p - start, dir), V: Vec2.Dot(p - start, left))).ToList();
        if (uv.Count < 3) return;
        var (v0, v1) = (uv.Min(q => q.V), uv.Max(q => q.V));
        bool Square(int i)
        {
            var at = i == 0 ? 0 : length;
            foreach (var face in new[] { v0, v1 })
            {
                var on = uv.Where(q => Math.Abs(q.V - face) <= tol).Select(q => q.U).ToList();
                if (on.Count == 0 || Math.Abs((i == 0 ? on.Min() : on.Max()) - at) > tol) return false;
            }
            // Nothing of it beyond that line, nor short of it between the faces (a notch).
            var near = uv.Where(q => i == 0 ? q.U < length / 2 : q.U >= length / 2).ToList();
            return near.All(q => i == 0 ? q.U >= -tol : q.U <= length + tol)
                && near.Where(q => q.V > v0 + tol && q.V < v1 - tol).All(q => Math.Abs(q.U - at) <= tol || Math.Abs(q.U - at) > length / 4);
        }
        var bands = Walls.Section(edit.Model, w);
        if (bands.Count < 2) return;
        // Each face's finishes: how far they run past the core's ends (negative: short of them).
        var runOn = new Dictionary<int, double[]>();
        foreach (var side in new[] { true, false })
        {
            var pieces = absorbed.OfType<JsonObject>().Where(a => a["left"] is JsonValue l && l.TryGetValue<bool>(out var b) && b == side
                && Json.Number(a["from"]) != null && Json.Number(a["to"]) != null).ToList();
            if (pieces.Count == 0) continue;
            var band = side ? bands.MaxBy(b => b.To)! : bands.MinBy(b => b.From)!;
            runOn[band.Index] = [-pieces.Min(a => Json.Number(a["from"])!.Value), pieces.Max(a => Json.Number(a["to"])!.Value) - length];
        }
        var taken = Joins.Of(edit.Model, id).Select(r => (string?)r.Attrs?[r.Relating == id ? "relatingConnection" : "relatedConnection"]).ToHashSet();
        var free = new[] { !taken.Contains("ATSTART") && Square(0), !taken.Contains("ATEND") && Square(1) };
        if (!runOn.Values.Any(r => free[0] && Math.Abs(r[0]) > tol || free[1] && Math.Abs(r[1]) > tol)) return;
        var attrs = w.CloneAttrs();
        var (s, e) = (Walls.Start(w), Walls.End(w));
        if (free[0]) { s = start; attrs.Remove(Joins.StartAngle); }
        if (free[1]) { e = end; attrs.Remove(Joins.EndAngle); }
        attrs["start"] = new JsonArray(Math.Round(s.X, 9), Math.Round(s.Y, 9));
        attrs["end"] = new JsonArray(Math.Round(e.X, 9), Math.Round(e.Y, 9));
        // Per layer, [start at its first face, start at its second, end at its first, end at its second]; a joined end's are the join's.
        var count = bands.Max(b => b.Index) + 1;
        attrs[Walls.LayerEndsKey] = new JsonArray([.. Enumerable.Range(0, count).Select(i =>
        {
            var r = runOn.GetValueOrDefault(i) ?? [0, 0];
            double a = free[0] ? Math.Round(r[0], 6) : 0, b = free[1] ? Math.Round(r[1], 6) : 0;
            return (JsonNode)new JsonArray(a, a, b, b);
        })]);
        edit.Replace(w.With(attrs: attrs));
    }

    // ─── Walls ────────────────────────────────────────────────────────────────

    /// <summary>
    /// A wall from what the file gives, in this order: its body as one vertical
    /// prism (the footprint gives thickness and, without an 'Axis', the axis);
    /// else its parts (a wall whose layers are IfcBuildingElementParts, each a
    /// prism: they become the layers, side by side); else its 'Axis' with its
    /// layer set and its body's box (a wall cut by a roof, or in several
    /// bodies). The file's 'Axis' is the reference line when it has one, and
    /// the file's layer usage places the layers against it; without them the
    /// axis runs along the middle of the footprint.
    /// </summary>
    string? Wall(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        var storey = edit.Model.Get(e.StoreyId);
        if (storey == null) { ctx.Skip("a wall without a storey"); return null; }
        var axis = e.Axis is { Count: >= 2 } a && (P(a[^1]) - P(a[0])).Length > 1e-3 ? (A: P(a[0]), B: P(a[^1])) : ((Vec2 A, Vec2 B)?)null;
        Vec2 start, end; double thickness, baseZ, height;
        // The file's footprint (for the joins, Finish) and whether its top is its own, flat (no boolean cuts it).
        IReadOnlyList<Vec2>? footprint = null;
        var flatTop = false;
        // The file's top along the axis, when it is its own and not flat (a gable: ForeignWallParts).
        List<(double U, double V)>? topProfile = null;
        // How far each layer's faces run on past the wall's ends, when they end in steps or at a slant (ForeignWallParts).
        List<double[]>? layerEnds = null;
        // The file's plan outline of one upright prism, unclipped (its ends as the file draws them): read per layer after the layers are laid out.
        IReadOnlyList<Vec2>? ownEnds = null;
        // Where the parts cut an opening's hole down further than its opening element goes (ForeignWallParts.HoleFloors).
        IReadOnlyDictionary<ForeignOpening, double>? holeFloors = null;
        List<LayerSpec> layers;
        (bool Negative, double Offset) usage;
        // A wall swept at a slant across its length (an oblique extrusion): a leaning wall (plan-wall-lean-taper, L1b), its lean from the sweep.
        double? lean = null;
        // A wall whose body tapers (decision 1151): its thickness at its top, the face that leans.
        ForeignTaper? taper = null;
        // Its thickness at its end when its footprint is a trapezoid (forum topic 336, decision 1480).
        double? wedgeEnd = null;
        // A curved wall its program describes (Archicad's arc wall, decision 882 A4: ForeignElement.Intent): its axis's ends, the rise
        // of its arc off the chord (left positive, as Lapin's arc), its base and height, its layers against the axis.
        double? rise = null;
        if (e.Intent is { } wi && Json.Number(wi["rise"]) is { } wr && Math.Abs(wr) > 1e-6)
        {
            if (axis is not { } axArc || e.Layers is not { Count: > 0 } arcLayers) { ctx.Skip("a curved wall without an axis or layers"); return null; }
            if (e.Openings.Count > 0) { ctx.Skip("a curved wall with doors or windows (in a later stage)"); return null; }
            (start, end) = (axArc.A, axArc.B);
            thickness = arcLayers.Sum(l => l.Thickness);
            layers = Layers(e, thickness, e.Material ?? "Masonry");
            usage = e.Usage ?? (false, -thickness / 2);
            baseZ = Json.Number(wi["base"]) ?? e.Axis![0].Z;
            height = Json.Number(wi["height"]) ?? 0;
            flatTop = true;
            rise = wr;
        }
        else if (OnePrismOrNull(e, p => p.Vertical) is { } tzPrism && e.Taper == null && !tzPrism.Clipped && Trapezoid(Footprints.Plan(tzPrism.Outer)) is { } tz)
        {
            // A footprint of four corners whose long sides are not parallel, its ends square to one of them (forum topic 336, decision 1480):
            // Lapin's wall whose thickness varies along its length, that side its face as drawn (the first layer's), the axis on the core's
            // middle at its start, parallel to it. The fidelity gate checks it against the file's body.
            (start, end, thickness) = (tz.Start, tz.End, tz.T0);
            layers = Layers(e, thickness, e.Material ?? "Masonry");
            usage = (false, -thickness / 2);
            wedgeEnd = tz.T1;
            baseZ = tzPrism.BaseZ; height = tzPrism.Height;
            footprint = Footprints.Plan(tzPrism.Outer);
            flatTop = true;
        }
        else if (OnePrismOrNull(e, p => p.Vertical) is { } prism)
        {
            if (Footprints.Axis(Footprints.Plan(prism.Outer)) is not { } fp) { ctx.Skip("a wall without a readable footprint"); return null; }
            var dir = (fp.End - fp.Start).Normalized();
            if (axis is { } ax && Math.Abs(Vec2.Cross((ax.B - ax.A).Normalized(), dir)) < 0.05)
            {
                (start, end) = (ax.A, ax.B);
                dir = (end - start).Normalized();
                var (nMin, nMax) = Across(Footprints.Plan(prism.Outer), start, dir);
                thickness = nMax - nMin;
                layers = e.Taper is { } tp && TaperedLayers(e, thickness, tp.Top) is { } tl ? tl : Layers(e, thickness, e.Material ?? "Masonry");
                usage = e.Usage is { } u && Math.Abs(e.Layers?.Sum(l => l.Thickness) - thickness ?? 1) < 0.002 ? u : (false, nMin);
            }
            else
            {
                if (fp.Coverage < 0.5) { ctx.Skip("a wall whose footprint has no two long parallel sides (curved, or not a wall)"); return null; }
                (start, end, thickness) = (fp.Start, fp.End, fp.Thickness);
                layers = e.Taper is { } tp && TaperedLayers(e, thickness, tp.Top) is { } tl ? tl : Layers(e, thickness, e.Material ?? "Masonry");
                usage = (false, -thickness / 2);
            }
            baseZ = prism.BaseZ; height = prism.Height;
            // Thinner (or thicker) at its top, one face upright (decision 1151): Lapin's tapered wall (plan-wall-lean-taper L2).
            if (e.Taper is { } tapers && Math.Abs(tapers.Top - thickness) > 1e-4) taper = tapers;
            // Its top where it steps (decision 1146, read from its triangles): along this wall's axis, over its base.
            if (e.Top is { Count: >= 2 } fileTop) topProfile = TopAlong(fileTop, start, end, baseZ);
            // The file's footprint: its prism's, or as a boolean cuts it (ends trimmed at a corner).
            footprint = prism.Clipped ? BodyFootprint(e) ?? Footprints.Plan(prism.Outer) : Footprints.Plan(prism.Outer);
            flatTop = !prism.Clipped;
            // Its layers ending each their own way at its ends, as its program says (Archicad's composite corners, decision 955).
            if (e.Intent?["layerEnds"] is JsonArray given && e.Layers is { } gl && given.Count == gl.Count)
                layerEnds = [.. given.OfType<JsonArray>().Select(x => x.Select(v => Json.Number(v) ?? 0).ToArray())];
            else if (!prism.Clipped && prism.Holes.Count == 0) ownEnds = Footprints.Plan(prism.Outer);
        }
        else if (OnePrismOrNull(e, p => !p.Vertical && p.Sweep.Z > 1e-3 && p.Outer.Count >= 3 && p.Outer.All(q => Math.Abs(q.Z - p.Outer[0].Z) < 1e-6)) is { } slanted)
        {
            // Its base footprint gives the axis and the thickness across it, as a plumb wall's does; its sweep, the lean, which must
            // run straight across the wall (one swept along its length is no lean: it stays the file's). Thicknesses are normal ones.
            var plan = Footprints.Plan(slanted.Outer);
            if (Footprints.Axis(plan) is not { } fp || fp.Coverage < 0.5) { ctx.Skip("a slanted wall without a readable footprint"); return null; }
            var dir = (fp.End - fp.Start).Normalized();
            if (axis is { } ax && Math.Abs(Vec2.Cross((ax.B - ax.A).Normalized(), dir)) < 0.05) dir = (ax.B - ax.A).Normalized();
            var across = new Vec2(slanted.Sweep.X, slanted.Sweep.Y);
            if (Math.Abs(Vec2.Dot(across, dir)) > 1e-4 * Math.Max(1, across.Length)) { ctx.Skip("a wall swept at a slant along its length (not a lean)"); return null; }
            var deg = Math.Atan2(Vec2.Dot(across, dir.Perp), slanted.Sweep.Z) * 180 / Math.PI;
            if (Math.Abs(deg) > WallLean.Max) { ctx.Skip($"a wall leaning more than {WallLean.Max}°"); return null; }
            var cos = Math.Cos(deg * Math.PI / 180);
            if (axis is { } ax2 && Math.Abs(Vec2.Cross((ax2.B - ax2.A).Normalized(), dir)) < 1e-9)
            {
                (start, end) = (ax2.A, ax2.B);
                var (nMin, nMax) = Across(plan, start, dir);
                thickness = Math.Round((nMax - nMin) * cos, 6);
                layers = Layers(e, thickness, e.Material ?? "Masonry");
                usage = e.Usage is { } u && Math.Abs(e.Layers?.Sum(l => l.Thickness) - thickness ?? 1) < 0.002 ? u : (false, nMin * cos);
            }
            else
            {
                (start, end, thickness) = (fp.Start, fp.End, Math.Round(fp.Thickness * cos, 6));
                layers = Layers(e, thickness, e.Material ?? "Masonry");
                usage = (false, -thickness / 2);
            }
            baseZ = slanted.BaseZ; height = slanted.Sweep.Z;
            footprint = plan;
            flatTop = !slanted.Clipped;
            lean = Math.Round(deg, 6);
        }
        else if (e.Parts is { Count: > 0 } allParts && axis is { } axP && allParts.Any(pt => pt.Extents != null))
        {
            // A wall whose layers are parts: each part a layer, read from its profile (ForeignWallParts), or the wall stays a reference.
            if (ForeignWallParts.Read(e, axP.A, axP.B, out var why) is not { } read) { ctx.Skip(why!); return null; }
            var ad = (axP.B - axP.A).Normalized();
            (start, end) = (axP.A + ad * read.Start, axP.A + ad * read.End);
            layerEnds = read.LayerEnds;
            holeFloors = read.HoleFloors;
            // Its openings must fit it: one left out would leave the file's hole filled (Openings.CheckFits, its length and height).
            var (len, wallBase) = ((end - start).Length, read.BaseZ);
            foreach (var op in e.Openings.Where(o => o.Prisms.Count > 0))
                if (Place(op, start, ad, wallBase, read.Height) is var (al, si, ow, oh, _) && ow > 0 && oh > 0
                    && (al - ow / 2 < -1e-9 || al + ow / 2 > len + 1e-9 || si + oh > read.Height + 1e-9))
                { ctx.Skip("a wall of parts whose openings do not fit it (one at a layer's stepped end, or over its height)"); return null; }
            layers = read.Layers; usage = read.Usage;
            thickness = layers.Sum(l => l.Thickness);
            baseZ = read.BaseZ; height = read.Height;
            footprint = read.Footprint;
            topProfile = read.Top;
            flatTop = true;
        }
        else if (axis is { } ax5 && e.Extents is { } ext)
        {
            // A body that is not a prism (cut by a roof, in several bodies): the file's axis and layers, the body's extents for the rest.
            (start, end) = (ax5.A, ax5.B);
            var fromLayers = e.Layers is { Count: > 0 } ls ? ls.Sum(l => l.Thickness) : 0;
            thickness = fromLayers > 0 ? fromLayers : ext.Across1 - ext.Across0;
            layers = Layers(e, thickness, e.Material ?? "Masonry");
            usage = e.Usage ?? (false, fromLayers > 0 ? -thickness / 2 : ext.Across0);
            baseZ = ext.Z0; height = ext.Z1 - ext.Z0;
            var (es, ed) = (start, (end - start).Normalized());
            footprint = BodyFootprint(e) ?? [.. new[] { (ext.Along0, ext.Across0), (ext.Along1, ext.Across0), (ext.Along1, ext.Across1), (ext.Along0, ext.Across1) }.Select(q => es + ed * q.Item1 + ed.Perp * q.Item2)];
            ctx.Notes.Add($"{(e.Prisms.Count > 0 ? "a wall whose body is not one vertical prism" : "a wall: " + (e.ShapeNote ?? "no prism"))}: made from its axis, its layers and its body's extents ({e.Name ?? e.GlobalId}).");
        }
        else
        {
            var detail = e.Parts is { Count: > 0 } ps ? $" ({ps.Count} parts{(axis == null ? ", no axis" : "")})" : axis == null ? " (no axis)" : "";
            ctx.Skip((e.Prisms.Count == 0 && e.ShapeNote is { } why ? $"a wall: {why}" : e.Prisms.Count > 0 ? "a wall whose body is not one vertical prism" : "a wall without a body") + detail);
            return null;
        }
        var length = (end - start).Length;
        if (thickness < MinThickness || thickness > MaxThickness || length < Math.Min(thickness, 0.3)) { ctx.Skip("a wall whose footprint is not a wall's (too thick for its length)"); return null; }
        var baseOffset = Math.Round(baseZ - storey.Num("elevation"), 6);
        height = Math.Round(height, 6);
        if (!(height > 0)) { ctx.Skip("a wall without a height"); return null; }
        var type = WallType(edit, e, layers, thickness, ctx);
        var predefined = e.PredefinedType is "STANDARD" or "SOLIDWALL" or "PARTITIONING" or "ELEMENTEDWALL" or "PLUMBINGWALL" or "SHEAR" or "MOVABLE" or "PARAPET" or "POLYGONAL" ? e.PredefinedType : "STANDARD";
        var wallAttrs = Walls.Attrs(start, end, height, baseOffset);
        // A top the file keeps flat stays so under whatever is over it (an imported roof, a slab): rising to it, or cut by it, is not the file's wall.
        if (flatTop) wallAttrs["roofTop"] = "none";
        if (topProfile != null) wallAttrs[WallTops.TopProfileKey] = WallTops.ProfileJson(topProfile);
        // Its top planes as its program gives them (Archicad's wall trimmed under a roof, AC6: a point, the normal out of its top, and
        // the stretch it covers along and across the file's axis, null where it runs on past the wall), in its frame.
        if (e.Intent?[WallTopPlanes.Key] is JsonArray givenPlanes && e.Axis is { Count: >= 2 } fileAxis)
        {
            var (af, at) = (P(fileAxis[0]), P(fileAxis[^1]));
            var ownPlanes = WallTopPlanes.FromWorld(givenPlanes.OfType<JsonArray>().Where(x => x.Count == 10).Select(x =>
                (new Vec3(Json.Number(x[0]) ?? 0, Json.Number(x[1]) ?? 0, Json.Number(x[2]) ?? 0), new Vec3(Json.Number(x[3]) ?? 0, Json.Number(x[4]) ?? 0, Json.Number(x[5]) ?? 0),
                    Json.Number(x[6]), Json.Number(x[7]), Json.Number(x[8]), Json.Number(x[9]))),
                af, (at - af).Normalized(), start, (end - start).Normalized(), baseZ);
            if (ownPlanes.Count > 0) wallAttrs[WallTopPlanes.Key] = WallTopPlanes.ToJson(ownPlanes);
        }
        if (layerEnds != null) wallAttrs[Walls.LayerEndsKey] = new JsonArray([.. layerEnds.Select(x => (JsonNode)new JsonArray([.. x.Select(v => (JsonNode)v)]))]);
        if (lean is { } leans && Math.Abs(leans) > 1e-9) wallAttrs[WallLean.Key] = leans;
        if (taper != null) wallAttrs[WallTaper.Key] = Math.Round(taper.Top, 6);
        if (wedgeEnd is { } we) wallAttrs[WallWedge.Key] = Math.Round(we, 6);
        if (rise is { } arcRise) wallAttrs[PathCurve.Key] = Math.Round(arcRise, 9);
        var wall = new Entity(e.GlobalId, IfcClass.Wall, e.Name ?? type.Name, wallAttrs, predefined);
        edit.Add(wall);
        if (footprint is { Count: >= 3 }) ctx.Footprints[wall.Id] = footprint;
        Spatial.Contain(edit, storey.Id, wall.Id);
        edit.Relate(IfcClass.RelDefinesByType, type.Id, wall.Id);
        // The layers where the file has them: the usage's sense and offset against the reference line.
        LayerSets.LayOut(edit, wall, type, "AXIS2", (_, _) => Math.Round(usage.Offset, 6), usage.Negative);
        // The face that stays upright, as the layers are laid: the first layer's (the default) or the last's.
        if (taper != null && edit.Model.Get(wall.Id) is { } laidOut && Walls.SectionPlumb(edit.Model, laidOut) is { Count: > 0 } bands)
        {
            var firstAtMin = bands[0].From <= bands[^1].From + 1e-12;
            var plumbAtMin = Vec2.Dot(taper.Leaning, (end - start).Normalized().Perp) > 0;
            if (plumbAtMin != firstAtMin)
            {
                var ta = laidOut.CloneAttrs();
                ta[WallTaper.FaceKey] = WallTaper.Last;
                edit.Replace(laidOut.With(attrs: ta));
            }
        }
        // One prism whose plan ends are stepped per layer or cut at a slant (Revit's walls as rvt-rs exports them: a partition's core
        // running into the finish of the wall it meets, decision 1013): each layer's two faces end where the file's outline does.
        if (layerEnds == null && ownEnds is { Count: >= 3 } && OwnLayerEnds(edit, wall.Id, start, end, ownEnds) is { } stepped && edit.Model.Get(wall.Id) is { } laid)
        {
            var la = laid.CloneAttrs();
            la[Walls.LayerEndsKey] = new JsonArray([.. stepped.Select(x => (JsonNode)new JsonArray([.. x.Select(v => (JsonNode)v)]))]);
            edit.Replace(laid.With(attrs: la));
        }
        ctx.Made.Add(wall.Id);
        var d = (end - start).Normalized();
        foreach (var op in e.Openings) Opening(edit, wall, start, d, storey.Num("elevation") + baseOffset, height, op, ctx, holeFloors?.GetValueOrDefault(op) ?? op.Floor);
        return wall.Id;
    }

    static Vec2 P(Vec3 v) => new(v.X, v.Y);

    /// <summary>
    /// How far each layer runs past a wall's ends (<see cref="Walls.LayerEndsKey"/>) where one upright prism's outline <paramref name="plan"/>
    /// ends in steps between its layers (decision 1013: a Revit partition's core running on into the finish of the wall it meets,
    /// as rvt-rs exports it): along each face (a hair inside its band) the outline's extent against the axis. Null unless the wall
    /// has two layers or more, each ends square (its two faces together) and they do not all end alike: a square end, a mitre, a
    /// slant or a single layer's notch stay the joins' and the gate's, as before.
    /// </summary>
    static List<double[]>? OwnLayerEnds(IEdit edit, string wallId, Vec2 start, Vec2 end, IReadOnlyList<Vec2> plan)
    {
        const double tol = 5e-4;
        if (edit.Model.Get(wallId) is not { } wall) return null;
        var bands = Walls.Section(edit.Model, wall);
        var length = (end - start).Length;
        // Steps between layers need two of them; a single layer's notch or slant is the joins' and the gate's (as before).
        if (bands.Count < 2 || length < 1e-3) return null;
        var dir = (end - start).Normalized();
        var left = dir.Perp;
        var uv = plan.Select(p => (U: Vec2.Dot(p - start, dir), V: Vec2.Dot(p - start, left))).ToList();
        var (y0, y1) = (bands.Min(b => b.From), bands.Max(b => b.To));
        if (uv.Any(q => q.V < y0 - tol || q.V > y1 + tol)) return null;
        // The outline's extent along the axis on the line across = v.
        (double Min, double Max)? Along(double v)
        {
            var xs = new List<double>();
            for (var i = 0; i < uv.Count; i++)
            {
                var (a, b) = (uv[i], uv[(i + 1) % uv.Count]);
                if ((a.V - v) * (b.V - v) > 0 || Math.Abs(a.V - b.V) < 1e-12) continue;
                xs.Add(a.U + (b.U - a.U) * (v - a.V) / (b.V - a.V));
            }
            return xs.Count >= 2 ? (xs.Min(), xs.Max()) : null;
        }
        var count = bands.Max(b => b.Index) + 1;
        var o = Enumerable.Range(0, count).Select(_ => new double[4]).ToList();
        var any = false;
        foreach (var b in bands)
        {
            var eps = Math.Min(2e-4, (b.To - b.From) / 4);
            if (Along(b.From + eps) is not { } f || Along(b.To - eps) is not { } t) return null;
            var r = new[] { -f.Min, -t.Min, f.Max - length, t.Max - length }.Select(x => Math.Abs(x) < tol ? 0 : Math.Round(x, 6)).ToArray();
            // Each layer square at each end (its two faces end together): a step, not a mitre or a slant (those stay the joins').
            if (Math.Abs(r[0] - r[1]) > tol || Math.Abs(r[2] - r[3]) > tol) return null;
            o[b.Index] = r;
            any |= r.Any(x => x != 0);
        }
        // A step: the layers do not all end alike at some end (all alike is the wall's own end, longer or shorter: the axis's).
        var steps = Enumerable.Range(0, 4).Any(k => o.Select(x => x[k]).Distinct().Count() > 1);
        return any && steps ? o : null;
    }

    /// <summary>The outline round a wall's body as the file cuts it, at its base (its ends as a boolean trims them), when the file's body gave one.</summary>
    static IReadOnlyList<Vec2>? BodyFootprint(ForeignElement e) =>
        e.Footprint is { Count: > 0 } loops && loops.SelectMany(l => l).ToList() is { Count: >= 3 } pts && Polygon2.ConvexHull(pts) is { Length: >= 3 } hull ? hull : null;

    /// <summary>A top given as world points (<see cref="ForeignElement.Top"/>) as a wall's own top: [u from its start, v over its base], in the order u runs.</summary>
    static List<(double U, double V)> TopAlong(IReadOnlyList<Vec3> top, Vec2 start, Vec2 end, double baseZ)
    {
        var dir = (end - start).Normalized();
        var o = top.Select(p => (U: Math.Round(Vec2.Dot(new Vec2(p.X, p.Y) - start, dir), 6), V: Math.Round(p.Z - baseZ, 6))).ToList();
        if (o[0].U > o[^1].U) o.Reverse();
        return o;
    }

    /// <summary>
    /// A wall's footprint read as a trapezoid (forum topic 336, decision 1480): four corners, its two long sides at most 20° apart and
    /// not parallel (their ends' thicknesses more than a millimetre apart), its two ends square to one of them, which is its face as
    /// drawn. The axis parallel to that face, through the middle of the thickness at the start, running so the face is on its right
    /// (the first layer's); the thickness at each end. Null for any other footprint.
    /// </summary>
    internal static (Vec2 Start, Vec2 End, double T0, double T1)? Trapezoid(IReadOnlyList<Vec2> plan)
    {
        var pts = new List<Vec2>();
        foreach (var q in plan) if (pts.Count == 0 || (q - pts[^1]).Length > 1e-6) pts.Add(q);
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length <= 1e-6) pts.RemoveAt(pts.Count - 1);
        // Corners only: points on a straight run left out.
        for (var changed = true; changed && pts.Count > 3;)
        {
            changed = false;
            for (var i = 0; i < pts.Count; i++)
            {
                var (a, b, c) = (pts[(i + pts.Count - 1) % pts.Count], pts[i], pts[(i + 1) % pts.Count]);
                if (Math.Abs(Vec2.Cross((b - a).Normalized(), (c - b).Normalized())) < 1e-7) { pts.RemoveAt(i); changed = true; break; }
            }
        }
        if (pts.Count != 4) return null;
        var len = Enumerable.Range(0, 4).Select(i => (pts[(i + 1) % 4] - pts[i]).Length).ToArray();
        var k = len[0] + len[2] >= len[1] + len[3] ? 0 : 1;
        foreach (var side in new[] { k, k + 2 })
        {
            var (a, b) = (pts[side], pts[(side + 1) % 4]);
            var dir = (b - a).Normalized();
            var (other0, other1) = (pts[(side + 2) % 4], pts[(side + 3) % 4]);
            // Its ends square to this side.
            if (Math.Abs(Vec2.Dot((other1 - a).Normalized(), dir)) > 1e-6 || Math.Abs(Vec2.Dot((other0 - b).Normalized(), dir)) > 1e-6) continue;
            var od = (other0 - other1).Normalized();
            if (Math.Abs(Vec2.Cross(dir, od)) > Math.Sin(20 * Math.PI / 180) || Vec2.Dot(dir, od) < 0) continue;
            // The thickness at each end: how far the other side is across from this one.
            var (t0, t1) = (Math.Abs(Vec2.Cross(dir, other1 - a)), Math.Abs(Vec2.Cross(dir, other0 - a)));
            if (Math.Abs(t1 - t0) <= 1e-3 || Math.Min(t0, t1) < 0.01) return null;
            // The face on the axis's right: the other side to its left.
            var left = Vec2.Cross(dir, other1 - a) > 0;
            var (s, e, u0, u1) = left ? (a, b, t0, t1) : (b, a, t1, t0);
            var d = (e - s).Normalized();
            return (s + d.Perp * (u0 / 2), e + d.Perp * (u0 / 2), u0, u1);
        }
        return null;
    }

    /// <summary>The polygon's extent across a line: the least and the greatest distance left of it (negative right).</summary>
    static (double Min, double Max) Across(IReadOnlyList<Vec2> plan, Vec2 origin, Vec2 dir)
    {
        var n = new Vec2(-dir.Y, dir.X);
        double min = double.MaxValue, max = double.MinValue;
        foreach (var q in plan) { var v = Vec2.Dot(q - origin, n); min = Math.Min(min, v); max = Math.Max(max, v); }
        return (min, max);
    }

    /// <summary>
    /// A tapered wall's layers at its base (decision 1151): the file's when they add up to its thickness at the top (Revit's Width is
    /// measured there), the one that tapers (its core, else its thickest) as thick as the base needs; null when they add up to neither.
    /// </summary>
    static List<LayerSpec>? TaperedLayers(ForeignElement e, double thickness, double top)
    {
        if (e.Layers is not { Count: > 0 } ls || Math.Abs(ls.Sum(l => l.Thickness) - top) >= 0.002) return null;
        var core = ls.ToList().FindIndex(l => l.Core);
        if (core < 0) core = ls.ToList().IndexOf(ls.MaxBy(l => l.Thickness));
        var rest = ls.Where((_, i) => i != core).Sum(l => Math.Round(l.Thickness, 4));
        return [.. ls.Select((l, i) => new LayerSpec(l.Material, i == core ? Math.Round(thickness - rest, 4) : Math.Round(l.Thickness, 4), l.Core))];
    }

    /// <summary>The file's layers when they add up to the thickness; else one layer of the material.</summary>
    static List<LayerSpec> Layers(ForeignElement e, double thickness, string material) =>
        e.Layers is { Count: > 0 } ls && Math.Abs(ls.Sum(l => l.Thickness) - thickness) < 0.002
            ? ls.Select(l => new LayerSpec(l.Material, Math.Round(l.Thickness, 4), l.Core)).ToList()
            : [new LayerSpec(material, Math.Round(thickness, 4), true)];

    /// <summary>The wall type: the file's type by name, else one per layers; made once per import, or found by name in the project.</summary>
    Entity WallType(IEdit edit, ForeignElement e, List<LayerSpec> layers, double thickness, RecognitionContext ctx)
    {
        if (!layers.Any(l => l.Core)) layers = layers.Select((l, i) => i == layers.IndexOf(layers.OrderByDescending(x => x.Thickness).First()) ? l with { Core = true } : l).ToList();
        var signature = string.Join("|", layers.Select(l => $"{l.Material}:{l.Thickness}{(l.From != null || l.To != null ? $"@{l.From}-{l.To}" : "")}"));
        var key = e.TypeName is { Length: > 0 } tn ? "wall:type:" + tn + ":" + signature : "wall:" + signature;
        if (ctx.TypeIds.TryGetValue(key, out var id) && edit.Model.Get(id) is { } known) return known;
        var name = e.TypeName is { Length: > 0 } n ? n : layers.Count == 1 ? $"{layers[0].Material} {thickness * 1000:0}" : $"{string.Join(" + ", layers.Select(l => l.Material))} {thickness * 1000:0}";
        var existing = edit.Model.OfClass(IfcClass.WallType).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) && LayerSets.Of(edit.Model, t.Id) is { } set && Lapin.Model.Layers.Read(set) is var have && Math.Abs(have.Sum(l => l.Thickness) - thickness) < 1e-6
            // Layers of their own heights (a wall of parts): the type's the same.
            && (layers.All(l => l.From == null && l.To == null) && have.All(l => l.From == null && l.To == null) || have.Select(l => (l.From, l.To)).SequenceEqual(layers.Select(l => (l.From, l.To)))));
        // No lintels of Lapin's over its openings (the file has none in this wall: a lintel it models is an element of its own);
        // the type's rule, to be turned on afterwards.
        var type = existing ?? WallTypes.Create(edit, name, layers, lintels: NoLintel.ToJson());
        if (existing == null) ctx.CreatedTypes.Add(type.Id);
        ctx.TypeIds[key] = type.Id;
        return type;
    }

    /// <summary>An opening from its box in the wall's frame; a door or a window in it when the file has one, a bare opening else.</summary>
    void Opening(IEdit edit, Entity wall, Vec2 start, Vec2 dir, double baseZ, double wallHeight, ForeignOpening op, RecognitionContext ctx, double? holeFloor = null)
    {
        if (op.Prisms.Count == 0) { ctx.Skip("an opening without a prism body"); return; }
        var (along, sill, w, h, kind) = Place(op, start, dir, baseZ, wallHeight);
        // The hole down to where the wall's parts cut it (a door on the finished floor in a hole from the slab), its fill where the file's opening puts it.
        var fillOffset = 0.0;
        if (holeFloor is { } hf && Math.Round(Math.Max(0, hf - baseZ), 4) is var floorSill && floorSill < sill - 5e-4)
            (fillOffset, h, sill) = (Math.Round(sill - floorSill, 4), Math.Round(h + sill - floorSill, 4), floorSill);
        if (!(w > 0 && h > 0)) { ctx.Skip($"a {kind} without a size"); return; }
        // Where a bare opening lies across a straight wall, against the outline the file gives the wall's body.
        (double Min, double Max)? wallAcross = null, opAcross = null;
        if (kind == "opening" && wall.Attrs[PathCurve.Key] == null && ctx.Footprints.GetValueOrDefault(wall.Id) is { Count: >= 3 } body)
            (wallAcross, opAcross) = (Across(body, start, dir), Across([.. op.Prisms.SelectMany(p => p.Outer.Concat(p.Outer.Select(q => q + p.Sweep))).Select(P)], start, dir));
        // One wholly beside the wall, touching a face at most (Revit's cut of a wall in front of this one, as rvt-ifc writes it): it
        // cuts nothing of this wall's body, so it makes no hole through it.
        if (wallAcross is { } wa && opAcross is { } oa && (oa.Max <= wa.Min + 1e-4 || oa.Min >= wa.Max - 1e-4))
        {
            ctx.Skip("an opening beside its wall (it cuts nothing of its body)");
            return;
        }
        // A bare opening running on past a straight wall's end, right through its thickness (Revit's cut along a wall's foot through
        // the wall it meets, as rvt-ifc writes it): what lies past the end cuts nothing of this wall's body, so the hole is the part
        // within it, as its height is the part within the wall's height. One not across all the wall's body (a recess), or a door or
        // window running past its wall, stays refused; the gate measures the rest.
        if (wallAcross is { } wb && opAcross is { } ob && ob.Min <= wb.Min + 1e-4 && ob.Max >= wb.Max - 1e-4 && PathCurve.Of(wall).Length is var wallLength
            && Math.Max(0, along - w / 2) is var a0 && Math.Min(wallLength, along + w / 2) is var a1 && a1 - a0 > 1e-3 && a1 - a0 < w - 1e-9)
            (along, w) = ((a0 + a1) / 2, a1 - a0);
        // A recess (decision 1103: a beam pocket): a bare opening across part of a straight wall's thickness only, its own outline in plan
        // kept, cut from its sill to its head; one at the wall's end stops there (its outline runs on past it, which cuts nothing more).
        System.Text.Json.Nodes.JsonArray? recess = null;
        if (kind == "opening" && wall.Attrs[PathCurve.Key] == null && OnePrismOrNull(op.Prisms, p => p.Vertical) is { } rp && Openings.FrameOf(edit.Model, wall, along) is var wf
            && PathCurve.Of(wall).Length is var len)
        {
            var ring = Footprints.Plan(rp.Outer).Select(q => (U: Vec2.Dot(q - wf.Start, wf.Dir), N: Vec2.Dot(q - wf.Start, wf.Left))).ToList();
            var (n0, n1) = (ring.Min(q => q.N), ring.Max(q => q.N));
            // Or one right through it whose sides are not square to the wall (decision 1181: a step at a wall's top whose riser runs
            // askew, 14 mm across 473 in snowdon), its outline kept too: a box would square it.
            var askew = ring.Select((q, i) => (A: q, B: ring[(i + 1) % ring.Count])).Any(e => Math.Abs(e.A.U - e.B.U) > 1e-4 && Math.Abs(e.A.N - e.B.N) > 1e-4);
            if (ring.Count >= 3 && (n0 > wf.YMin + 1e-3 || n1 < wf.YMax - 1e-3 || askew) && n1 > wf.YMin + 1e-3 && n0 < wf.YMax - 1e-3)
            {
                var (u0, u1) = (Math.Max(0, ring.Min(q => q.U)), Math.Min(len, ring.Max(q => q.U)));
                if (u1 - u0 > 1e-3)
                {
                    (along, w) = ((u0 + u1) / 2, u1 - u0);
                    recess = new System.Text.Json.Nodes.JsonArray([.. ring.Select(q => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonArray(
                        Math.Round((q.U >= len - 1e-4 ? len + 0.05 : q.U <= 1e-4 ? -0.05 : q.U) - along, 6), Math.Round(q.N, 6)))]);
                }
            }
        }
        // The hole is the file's opening, its own size and sill; its door or window the fill's size (OverallWidth/Height),
        // which may be smaller (a frame set in a larger structural opening) or larger (a door body running past the hole).
        var (fw, fh) = (op.Fill?.Width is double fwv && fwv > 0 ? Math.Round(fwv, 4) : w, op.Fill?.Height is double fhv && fhv > 0 ? Math.Round(fhv, 4) : h);
        // A hole the file runs to its straight wall's end ends there. Its place and width are kept to 0.1 mm (and a door's hole is its
        // fill's width when the two are within 0.5 mm), which would leave a sliver of wall thinner than that past it, the full height
        // of the hole: a body the file has not (a door at a partition's end, BIM4LCA's office). Moved by no more than that rounding.
        var holeWidth = kind != "opening" && Math.Abs(fw - w) <= 5e-4 ? fw : w;
        if (wall.Attrs[PathCurve.Key] == null && PathCurve.Of(wall).Length is var ownLength && 1e-4 + Math.Abs(holeWidth - w) / 2 + 1e-9 is var slack)
        {
            if (Math.Abs(along - holeWidth / 2) <= slack) along = holeWidth / 2;
            else if (Math.Abs(ownLength - along - holeWidth / 2) <= slack) along = ownLength - holeWidth / 2;
        }
        try { Openings.CheckFits(edit.Model, wall, along, sill, holeWidth, h, alone: true); }
        catch (CommandException ex) { ctx.Skip($"a {kind} that does not fit its wall ({ex.Message.TrimEnd('.')})"); return; }
        var hole = new JsonObject { ["along"] = along, ["sill"] = sill };
        if (recess != null) hole[Openings.OutlineKey] = recess;
        if (kind == "opening") { hole["width"] = w; hole["height"] = h; }
        else
        {
            if (Math.Abs(fw - w) > 5e-4) hole[Openings.HoleWidthKey] = w;
            if (Math.Abs(fh - h) > 5e-4) hole[Openings.HoleHeightKey] = h;
            if (fillOffset > 0) hole[Openings.FillOffsetKey] = fillOffset;
        }
        var opening = new Entity(op.GlobalId is { Length: 22 } og && edit.Model.Get(og) == null ? og : edit.NewId(), IfcClass.OpeningElement, op.Name ?? "Opening", hole, "OPENING");
        edit.Add(opening);
        edit.AddRelation(new Relation(edit.NewId(), IfcClass.RelVoidsElement, wall.Id, [opening.Id]));
        if (op.Fill is not { } fill) { ctx.Made.Add(opening.Id); return; }
        var type = FillType(edit, fill, kind, fw, fh, kind == "window" ? sill + fillOffset : 0, ctx);
        var cls = kind == "door" ? IfcClass.Door : IfcClass.Window;
        var spec = JoinerySpec.From(type.Attrs["spec"]);
        var marks = edit.Model.OfClass(cls).Count() + 1;
        // The type has the file's hand (as seen the way its panels open); the element opens the way the file's +Y points:
        // the wall's left unflipped, so the other way flips its side, and its hand with it to keep the file's.
        var flip = fill.OpensTowards is { } towards && Vec2.Dot(towards, Openings.FrameOf(edit.Model, wall, along).Left) < 0;
        var made = new Entity(fill.GlobalId is { Length: 22 } fg && edit.Model.Get(fg) == null ? fg : edit.NewId(), cls, fill.Name ?? $"{spec?.Mark}{marks}", new JsonObject { ["flipHand"] = flip, ["flipSide"] = flip }, kind == "door" ? "DOOR" : "WINDOW");
        edit.Add(made);
        edit.AddRelation(new Relation(edit.NewId(), IfcClass.RelFillsElement, opening.Id, [made.Id]));
        edit.Relate(IfcClass.RelDefinesByType, type.Id, made.Id);
        if (Spatial.StoreyOf(edit.Model, wall.Id) is { } storey) Spatial.Contain(edit, storey.Id, made.Id);
        var attrs = made.CloneAttrs();
        attrs["imported"] = new JsonObject { ["ifcClass"] = fill.IfcClass, ["name"] = fill.Name, ["typeName"] = fill.TypeName, ["operation"] = fill.Operation, ["userDefinedOperation"] = fill.UserDefined, ["properties"] = fill.Properties.DeepClone() };
        edit.Replace(made.With(attrs: attrs));
        ctx.Made.Add(made.Id);
    }

    /// <summary>Where an opening goes in the wall's frame (along, sill), how big it is (its box's, inside the wall's height: the file's hole) and its kind, from its prisms.</summary>
    static (double Along, double Sill, double Width, double Height, string Kind) Place(ForeignOpening op, Vec2 start, Vec2 dir, double baseZ, double wallHeight)
    {
        double aMin = double.MaxValue, aMax = double.MinValue, zMin = double.MaxValue, zMax = double.MinValue;
        foreach (var p in op.Prisms)
            foreach (var v in p.Outer.Concat(p.Outer.Select(q => q + p.Sweep)))
            {
                var a = Vec2.Dot(new Vec2(v.X, v.Y) - start, dir);
                aMin = Math.Min(aMin, a); aMax = Math.Max(aMax, a); zMin = Math.Min(zMin, v.Z); zMax = Math.Max(zMax, v.Z);
            }
        var width = Math.Round(aMax - aMin, 4);
        var height = Math.Round(Math.Min(zMax, baseZ + wallHeight) - Math.Max(zMin, baseZ), 4);
        var along = Math.Round((aMin + aMax) / 2, 4);
        var sill = Math.Round(Math.Max(0, zMin - baseZ), 4);
        var kind = op.Fill is { } fl ? (fl.IfcClass.StartsWith("IfcDoor") ? "door" : "window") : "opening";
        // A door's sill too is where the file's hole starts (a door on the finished floor over a wall standing on the slab).
        return (along, sill, width, height, kind);
    }

    /// <summary>
    /// A door or window type: the file's by name, else one per size and operation; its panels
    /// from what the file says of its operation (<see cref="JoineryIfc.FromIfc"/>), the rest
    /// from Lapin's default of the kind at that size.
    /// </summary>
    Entity FillType(IEdit edit, ForeignFill fill, string kind, double w, double h, double sill, RecognitionContext ctx)
    {
        var size = $"{w * 1000:0}×{h * 1000:0}";
        var how = $"{fill.Operation}:{fill.UserDefined}:{string.Join(",", (fill.Panels ?? []).Select(p => $"{p.Operation}/{p.Position}/{p.Width}"))}"
            + (fill.Fit is { } ft ? $":fit:{ft.FrameWidth}/{ft.FrameDepth}/{ft.FrameFromRight}/{ft.Sash}/{ft.Glass}/{ft.Lining}/{ft.Architrave}/{ft.Board}/{ft.Threshold}/{(ft.Shutters is { } fs ? $"{string.Join(",", fs.Leaves)}/{fs.Gap}/{fs.Thickness}/{fs.Rise}/{fs.Height}" : "")}/{ft.Operation}/{ft.Handle}/{ft.Wings}/{ft.FrameSection?.ToJsonString()}/{ft.Pair}" : "");
        var key = fill.TypeName is { Length: > 0 } tn ? $"{kind}:type:{tn}:{size}:{how}" : $"{kind}:{size}:{how}";
        if (ctx.TypeIds.TryGetValue(key, out var id) && edit.Model.Get(id) is { } known) return known;
        var name = fill.TypeName is { Length: > 0 } n ? n : kind == "door" ? $"Door {size}" : $"Window {size}";
        var cls = kind == "door" ? IfcClass.DoorType : IfcClass.WindowType;
        // One read from its body (decision 970) is the project's type of that name only when it is that type exactly (its frame, its
        // way of opening, its parts); any other, by its name and size, as before.
        var existing = fill.Fit != null ? null : edit.Model.OfClass(cls).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) && JoinerySpec.From(t.Attrs["spec"]) is { } s && Math.Abs(s.Width - w) < 1e-6 && Math.Abs(s.Height - h) < 1e-6);
        if (existing != null) { ctx.TypeIds[key] = existing.Id; return existing; }
        // No reveal finish of Lapin's: the file's opening is the hole through every layer as it draws it, its finishes cut
        // flush there; a reveal would widen the wall's hole by the finish and take the jambs' masonry (docs/spec-ifc.md).
        // Nor anything else of Lapin's the file does not have (the import brings the file as it is): no lintel over its
        // opening, no window boards, no threshold; its U-value and whether it is external only as the file says. Each is
        // the type's own setting, to be turned on afterwards.
        var common = kind == "door" ? "Pset_DoorCommon" : "Pset_WindowCommon";
        var basis = kind == "door" ? JoinerySpec.DefaultDoor(name) : JoinerySpec.DefaultWindow(name);
        var spec = basis with
        {
            Width = Math.Round(w, 4), Height = Math.Round(h, 4), SillHeight = Math.Round(sill, 4),
            Details = new JoineryDetails(Reveal: new JoineryReveal("none")),
            Lintel = NoLintel,
            Board = new JoineryBoard(0, 0),
            Threshold = 0,
            ThermalTransmittance = Number(fill.Properties, common, "ThermalTransmittance") is > 0 and var u ? u : null,
            IsExternal = Flag(fill.Properties, common, "IsExternal") ?? basis.IsExternal,
        };
        if (JoineryIfc.FromIfc(spec, fill.Operation, fill.UserDefined, fill.Panels) is { } told && Joinery.Problem(told) == null) spec = told;
        // A louvre bank's settings as Lapin writes them in Lapin_Joinery (forum topic 408, decision 1569).
        if (LouvreBanks.Of(spec) && LouvreBanks.FromProperties(n => Value(fill.Properties, IfcJoineryType.PropertySet, n)?.ToString()) is { } louvre
            && Joinery.Problem(spec with { Louvre = louvre }) == null) spec = spec with { Louvre = louvre };
        // Read from its body (decision 970, AC1): its frame, sash or leaf and glass as the file's are, one panel, no handle the file has not.
        if (fill.Fit is { } fit && Fitted(spec, fit, kind == "door") is { } fitted && Joinery.Problem(fitted) == null) spec = fitted;
        // Its material per part as the file's constituent set says (report #76: Frame, Sash, Glazing, Panel…; IFC4's Lining and
        // Framing): the parts it names take the file's materials, the others Lapin's shared ones.
        if (fill.Constituents is { Count: > 0 } constituents)
        {
            var given = new Dictionary<string, string>();
            foreach (var (cname, material) in constituents)
                if (JoineryConstituents.Part(cname, kind == "door") is { } part) given.TryAdd(part, Materials.Ensure(edit, material).Name);
            var mats = given.Aggregate(new JoineryMaterials(), (acc, kv) => acc.With(kv.Key, kv.Value));
            if (given.Count > 0)
            {
                var shared = Openings.WithDefaultMaterials(edit, spec with { Materials = null }).Materials!;
                spec = spec with
                {
                    Materials = new JoineryMaterials(mats.Frame ?? shared.Frame, mats.Glass ?? shared.Glass, mats.Leaf ?? shared.Leaf, mats.Hardware ?? shared.Hardware, mats.Board ?? shared.Board, mats.Sash, mats.Blade),
                };
            }
        }
        if (fill.Fit != null)
        {
            var json = spec.ToJson().ToJsonString();
            if (edit.Model.OfClass(cls).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) && t.Attrs["spec"] is JsonObject ts
                && JoinerySpec.From(ts) is { } s2 && (s2 with { Name = spec.Name, Mark = spec.Mark }).ToJson().ToJsonString() == json) is { } same)
            { ctx.TypeIds[key] = same.Id; return same; }
        }
        var type = Openings.CreateType(edit, spec);
        ctx.CreatedTypes.Add(type.Id);
        ctx.TypeIds[key] = type.Id;
        return type;
    }

    /// <summary>
    /// A door or window type made as its body was read (decision 970, AC1; <see cref="JoineryFit"/>): its frame's face width and
    /// depth, set back from the wall's exterior face as the file's is (the exterior is the wall's right for a door or window not
    /// flipped, as Lapin places one), one panel: a sash (side-hung) or a leaf standing where the file's does, lapping over the
    /// frame as much, its glass as thick; or the glass straight in the frame (fixed). No handle: the file's body shows none
    /// that Lapin would place (its hardware parts are left to the file). Null when the read gives no frame Lapin can make.
    /// </summary>
    /// <summary>
    /// Shutters open beside the opening as a body has them (decision 1001): plank leaves, one on a side moved to where it stands, two
    /// about the opening's centre, as wide as the file's.
    /// </summary>
    static JoineryShutters Shutters(double width, JoineryFitShutters sh)
    {
        var (first, last) = (sh.Leaves[0], sh.Leaves[^1]);
        var lw = first.B - first.A;
        var common = new JoineryShutters(On: true, Style: "planks", Open: true, Thickness: sh.Thickness, Gap: Math.Max(0, sh.Gap), Rise: sh.Rise, Height: sh.Height, Width: lw);
        // One leaf goes open to the type's +X side of its centre: that centre put where the leaf starts, less half the opening.
        if (sh.Leaves.Count == 1) return common with { Leaves = 1, Overlap = 0, Along = first.A - width / 2 };
        var (b0, a1) = (first.B, last.A);
        return common with { Leaves = 2, Along = (a1 + b0) / 2, Overlap = Math.Max(0, (a1 - b0 - width) / 2) };
    }

    static JoinerySpec? Fitted(JoinerySpec spec, JoineryFit fit, bool door)
    {
        if (!(fit.FrameWidth > 0 && fit.FrameDepth > 0)) return null;
        var sash = spec.Sash;
        var op = door ? spec.Panels.FirstOrDefault()?.Operation ?? "swing-left" : "fixed";
        string? infill = null;
        if (fit.Sash is { } s)
        {
            sash = door
                ? sash with { Width = fit.Glass != null ? s.Width : sash.Width, LeafThickness = s.Depth, Offset = s.Offset, Lap = s.Lap != 0 ? s.Lap : null, GlassBottom = s.GlassBottom, GlassTop = s.GlassTop, Rise = s.Rise, LapTop = s.LapTop, Shift = s.Shift }
                : sash with { Width = s.Width, Depth = s.Depth, Offset = s.Offset, Lap = s.Lap > 0 ? s.Lap : null };
            if (!door) op = "side-left";
            if (door && fit.Glass == null) infill = "solid";
        }
        else if (door) return null;
        // How it opens, as the source says (decision 973), where that agrees with the body: a sash for every operation but fixed.
        if (fit.Operation is { } said && (door ? Joinery.DoorOperations.Contains(said) : Joinery.WindowOperations.Contains(said) && (said == "fixed") == (fit.Sash == null)))
            op = said;
        if (fit.Glass is { } g) sash = sash with { GlassThickness = g.Thickness, Glazing = null };
        // Its lining and architraves as the body has them (decision 972); the exterior is the wall's right.
        var details = (spec.Details ?? new JoineryDetails()) with
        {
            Lining = fit.Lining is { } lw ? new JoineryLining(true, lw) : null,
            Architrave = fit.Architrave is { } a ? new JoineryArchitrave(a.Left, a.Right, a.Width, a.Thickness, a.Overlap, Foot: a.Foot) : null,
            Shutters = fit.Shutters is { } sh ? Shutters(spec.Width, sh) : null,
            // A one-piece frame's wings (decision 1098), on the face the body has them; the exterior is the wall's right.
            Wings = fit.Wings is { } wg ? new JoineryWings(wg.Right, wg.Past, wg.Proud, wg.Overlap, wg.Head, wg.Height) : null,
        };
        return spec with
        {
            Details = details,
            Frame = new JoineryFrame(fit.FrameDepth, fit.FrameWidth, fit.FrameWidth, fit.FrameWidth, 0),
            // The frame's own section as the body has it (decision 1102: a one-piece frame's rebate), a profile of the type's own.
            FrameSection = fit.FrameSection is { } fs ? (System.Text.Json.Nodes.JsonObject)fs.DeepClone() : spec.FrameSection,
            Position = new JoineryPosition("exterior", fit.FrameFromRight),
            Sash = sash,
            // Its window boards as the body has them (decision 1001); none where it has none, as an import adds none.
            Board = fit.Board is { } b ? new JoineryBoard(b.Interior, b.Exterior, b.Thickness, b.Bottom) : spec.Board,
            // A door's leaf on its threshold, as high as the body's (decision 1001).
            Threshold = door && fit.Threshold is { } th ? th : spec.Threshold,
            Columns = door && fit.Pair is { } two ? [two.Left, two.Right] : [1], Rows = [1],
            Panels = door && fit.Pair != null
                ? [new JoineryPanel(0, 0, "swing-left", Glazed: fit.Glass != null, Infill: infill), new JoineryPanel(1, 0, "swing-right", Glazed: fit.Glass != null, Infill: infill)]
                : [new JoineryPanel(0, 0, op, Glazed: door && fit.Glass != null, Infill: infill)],
            // Two leaves meeting with no mullion, butt, the gap between them as the body has it (decision 1128); no bolts the file has not.
            Mullions = door && fit.Pair != null ? [0] : spec.Mullions,
            Meeting = door && fit.Pair is { } met ? new JoineryMeeting("butt", Bolts: false, Gap: met.Gap) : spec.Meeting,
            // A handle only where the source says it has one (its body's handle parts are left to the gate's hardware).
            Hardware = fit.Handle == true ? null : new JoineryHardware("none"),
            Profile = null,
        };
    }

    // ─── Floors ──────────────────────────────────────────────────────────────

    string? Slab(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        if (!OnePrism(e, ctx, p => p.Vertical, "a floor whose body is not one vertical prism", out var prism)) return null;
        var thickness = Math.Round(prism.Height, 4);
        if (thickness < MinSlabThickness || thickness > MaxSlabThickness) { ctx.Skip("a floor whose thickness is not a floor's"); return null; }
        var contour = Footprints.Plan(prism.Outer);
        if (contour.Count < 3) { ctx.Skip("a floor without a readable contour"); return null; }
        var storey = edit.Model.Get(e.StoreyId);
        if (storey == null) { ctx.Skip("a floor without a storey"); return null; }
        var voids = e.Openings.Select(op => (Opening: op, Ring: op.Fill == null ? ThroughVoid(op, prism) : null)).ToList();
        if (ctx.GateEnforced && voids.Any(v => v.Ring != null) && (e.OtherVoids || voids.Any(v => v.Ring == null)))
        {
            ctx.Kept.Add(e.GlobalId);
            ctx.Skip("a floor with a through opening and another it cannot take (not an IfcOpeningElement read whole as one vertical void through its depth, or one with a door or window in it)");
            return null;
        }
        var offset = Math.Round(prism.TopZ - storey.Num("elevation"), 6);
        var type = SlabType(edit, e, thickness, ctx);
        var kind = e.PredefinedType is "ROOF" or "LANDING" or "BASESLAB" ? e.PredefinedType : "FLOOR";
        // Its kind kept (issue #187): a type made here says it; a floor of a type that says another says its own.
        if (ctx.CreatedTypes.Contains(type.Id) && Slabs.KindOf(type) != kind && !edit.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Any())
        {
            Slabs.SetTypeKind(edit, type, kind);
            type = edit.Model.Get(type.Id)!;
        }
        var floorAttrs = new JsonObject { ["contour"] = Slabs.ContourJson(contour), ["offset"] = offset };
        if (Slabs.KindOf(type) != kind) floorAttrs[Slabs.OwnKindKey] = true;
        var slab = new Entity(e.GlobalId, IfcClass.Slab, e.Name ?? type.Name, floorAttrs, kind);
        edit.Add(slab);
        Spatial.Contain(edit, storey.Id, slab.Id);
        Slabs.SetType(edit, slab, type);
        foreach (var hole in prism.Holes)
        {
            var ring = Footprints.Plan(hole);
            if (ring.Count < 3) continue;
            try { Slabs.AddOpening(edit, slab, ring); } catch (CommandException ex) { ctx.Notes.Add($"Floor {e.Name}: {ex.Message}"); }
        }
        // What the file voids it with (an IfcOpeningElement's body): a vertical void through its whole depth, its outline in plan
        // (a recess, a sloped void, one the file clipped, one read only in part, one with holes of its own or one with a door or
        // window in it is no such opening); the file's GlobalId and name kept, as a wall's opening keeps them. A floor none of
        // whose openings is carried is the gate's to judge.
        foreach (var (op, ring) in voids)
        {
            if (ring == null) continue;
            try
            {
                var opening = Slabs.AddOpening(edit, slab, ring, id: op.GlobalId, name: op.Name?.Trim());
                ctx.Made.Add(opening.Id);
            }
            catch (CommandException ex) { ctx.Notes.Add($"Floor {e.Name}: {ex.Message}"); }
        }
        ctx.Made.Add(slab.Id);
        return slab.Id;
    }

    /// <summary>
    /// An opening's body as one plan contour through a floor's whole depth (within the gate's millimetre): its one vertical
    /// prism, the whole of it, not one the file clipped, with no holes of its own; null for any other void.
    /// </summary>
    static IReadOnlyList<Vec2>? ThroughVoid(ForeignOpening op, ShapePrism slab)
    {
        if (op.Partial || OnePrismOrNull(op.Prisms, p => p.Vertical) is not { } prism || prism.Clipped || prism.Holes.Count > 0) return null;
        var (slabLow, slabHigh) = (Math.Min(slab.BaseZ, slab.BaseZ + slab.Sweep.Z), Math.Max(slab.BaseZ, slab.BaseZ + slab.Sweep.Z));
        var (low, high) = (Math.Min(prism.BaseZ, prism.BaseZ + prism.Sweep.Z), Math.Max(prism.BaseZ, prism.BaseZ + prism.Sweep.Z));
        if (low > slabLow + 0.001 || high < slabHigh - 0.001) return null;
        var ring = Footprints.Plan(prism.Outer);
        return ring.Count >= 3 ? ring : null;
    }

    Entity SlabType(IEdit edit, ForeignElement e, double thickness, RecognitionContext ctx)
    {
        var layers = e.Layers is { Count: > 0 } ls && Math.Abs(ls.Sum(l => l.Thickness) - thickness) < 0.002
            ? ls.Select(l => new LayerSpec(l.Material, Math.Round(l.Thickness, 4), l.Core)).ToList()
            : [new LayerSpec(e.Material ?? "Reinforced concrete", thickness, true)];
        var key = e.TypeName is { Length: > 0 } tn ? "slab:type:" + tn : "slab:" + string.Join("|", layers.Select(l => $"{l.Material}:{l.Thickness}"));
        if (ctx.TypeIds.TryGetValue(key, out var id) && edit.Model.Get(id) is { } known) return known;
        var name = e.TypeName is { Length: > 0 } n ? n : $"{layers[0].Material} {thickness * 1000:0}";
        var existing = edit.Model.OfClass(IfcClass.SlabType).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        var type = existing ?? Slabs.CreateType(edit, name, layers);
        if (existing == null) ctx.CreatedTypes.Add(type.Id);
        ctx.TypeIds[key] = type.Id;
        return type;
    }

    // ─── Shared ──────────────────────────────────────────────────────────────

    /// <summary>The element's one prism of the wanted kind (a box offers three; one with a hole only one), or a reason.</summary>
    internal static bool OnePrism(ForeignElement e, RecognitionContext ctx, Func<ShapePrism, bool> wanted, string reason, out ShapePrism prism)
    {
        prism = null!;
        if (e.Prisms.Count == 0) { ctx.Skip(e.ShapeNote is { } why ? $"{Label(e)}: {why}" : reason); return false; }
        // Several decompositions of the same body (a B-rep box) share their vertices; several bodies do not.
        var bodies = e.Prisms.GroupBy(p => p.Source == "brep" ? Key(p) : Guid.NewGuid().ToString()).ToList();
        if (bodies.Count > 1) { ctx.Skip($"{Label(e)} made of several bodies"); return false; }
        var candidates = e.Prisms.Where(wanted).ToList();
        if (candidates.Count == 0) { ctx.Skip(reason); return false; }
        prism = candidates.OrderByDescending(p => Math.Abs(Polygon2.SignedArea(Footprints.Plan(p.Outer)))).First();
        return true;
    }

    /// <summary>The element's one prism of the wanted kind, or null (several bodies, none of the kind, no prism).</summary>
    static ShapePrism? OnePrismOrNull(ForeignElement e, Func<ShapePrism, bool> wanted) => OnePrismOrNull(e.Prisms, wanted);

    /// <summary>The one prism of the wanted kind of a body (an element's, a part's), or null (several bodies, none of the kind, no prism).</summary>
    internal static ShapePrism? OnePrismOrNull(IReadOnlyList<ShapePrism> prisms, Func<ShapePrism, bool> wanted)
    {
        if (prisms.Count == 0) return null;
        var bodies = prisms.GroupBy(p => p.Source == "brep" ? Key(p) : Guid.NewGuid().ToString()).Count();
        if (bodies > 1) return null;
        return prisms.Where(wanted).OrderByDescending(p => Math.Abs(Polygon2.SignedArea(Footprints.Plan(p.Outer)))).FirstOrDefault();
    }

    static string Label(ForeignElement e) => e.IfcClass.Length > 3 ? "a " + e.IfcClass[3..].ToLowerInvariant() : e.IfcClass;

    static string Key(ShapePrism p)
    {
        var pts = p.Outer.Concat(p.Outer.Select(q => q + p.Sweep)).Select(q => (Math.Round(q.X, 4), Math.Round(q.Y, 4), Math.Round(q.Z, 4))).OrderBy(t => t).ToList();
        return string.Join(";", pts.Take(8));
    }
}
