using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A curtain panel type (report #133): what fills a cell of a curtain wall, saved once and given to chosen cells of any wall.
/// <see cref="Kind"/> "glass" or "solid" (a sheet <see cref="Thickness"/> thick), "framed" (a frame <see cref="FrameWidth"/> wide
/// and <see cref="FrameDepth"/> deep round the cell, its <see cref="Infill"/> sheet set <see cref="Inset"/> back from the frame's
/// outer face), or "empty" (the cell left open). <see cref="Offset"/>: the panel's centre across the wall, metres, + out of the
/// building. <see cref="Material"/> the infill's and <see cref="FrameMaterial"/> the frame's, by name; null: the curtain wall
/// type's glass, opaque or frame material.
/// <para>"louvre" (forum topic 420, U2): a fixed louvre bank filling the cell, its blades and carriers laid by <see cref="LouvreBanks"/>
/// from <see cref="Louvre"/> (null: its defaults), its pivots' plane at <see cref="Offset"/>; a ventilation or screen panel of the façade.
/// Operable louvres are a window in the cell, not a panel.</para>
/// </summary>
public sealed record CurtainPanelSpec(string Kind = "glass", double Thickness = 0.024, double Offset = 0, double FrameWidth = 0.05, double FrameDepth = 0.06,
    double Inset = 0.01, string Infill = "glass", string? Material = null, string? FrameMaterial = null, JoineryLouvre? Louvre = null)
{
    public static readonly string[] Kinds = ["glass", "solid", "framed", "empty", "louvre"];
    public static readonly string[] Infills = ["glass", "solid"];

    /// <summary>What fills the cell: the sheet's kind, glass or solid (a framed panel's infill); null when it is empty or a louvre bank.</summary>
    public string? Sheet => Kind is "empty" or "louvre" ? null : Kind == "framed" ? Infill : Kind;

    /// <summary>A louvre panel's bank settings: its own, else the defaults.</summary>
    public JoineryLouvre LouvreOf => Louvre ?? new JoineryLouvre();

    public static CurtainPanelSpec From(JsonNode? n, CurtainPanelSpec? fallback = null)
    {
        var d = fallback ?? new CurtainPanelSpec();
        if (n is not JsonObject o) return d;
        static string? Named(JsonNode? x) => x is JsonValue v && v.TryGetValue<string>(out var t) && t.Trim().Length > 0 ? t.Trim() : null;
        return new CurtainPanelSpec(
            (string?)o["kind"] is { } k && Kinds.Contains(k) ? k : d.Kind,
            Json.Number(o["thickness"]) ?? d.Thickness,
            Json.Number(o["offset"]) ?? d.Offset,
            Json.Number(o["frameWidth"]) ?? d.FrameWidth,
            Json.Number(o["frameDepth"]) ?? d.FrameDepth,
            Json.Number(o["inset"]) ?? d.Inset,
            (string?)o["infill"] is { } i && Infills.Contains(i) ? i : d.Infill,
            o.ContainsKey("material") ? Named(o["material"]) : d.Material,
            o.ContainsKey("frameMaterial") ? Named(o["frameMaterial"]) : d.FrameMaterial,
            o["louvre"] is JsonObject lo ? LouvreFrom(lo, d.Louvre) : d.Louvre);
    }

    static JoineryLouvre? LouvreFrom(JsonObject o, JoineryLouvre? fallback)
    {
        try
        {
            // What it does not say is the fallback's, else the defaults.
            var merged = fallback != null ? (JsonObject)System.Text.Json.JsonSerializer.SerializeToNode(fallback, ArchitectureJson.Default.JoineryLouvre)! : new JsonObject();
            foreach (var (k, v) in o) merged[k] = v?.DeepClone();
            return System.Text.Json.JsonSerializer.Deserialize(merged, ArchitectureJson.Default.JoineryLouvre);
        }
        catch (System.Text.Json.JsonException) { return fallback; }
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["kind"] = Kind, ["thickness"] = Thickness, ["offset"] = Offset };
        if (Kind == "framed") { o["frameWidth"] = FrameWidth; o["frameDepth"] = FrameDepth; o["inset"] = Inset; o["infill"] = Infill; }
        if (Material != null) o["material"] = Material;
        if (FrameMaterial != null && Kind == "framed") o["frameMaterial"] = FrameMaterial;
        if (Kind == "louvre") o["louvre"] = System.Text.Json.JsonSerializer.SerializeToNode(LouvreOf, ArchitectureJson.Default.JoineryLouvre);
        return o;
    }

    /// <summary>Why the panel cannot be built (null: it can).</summary>
    public string? Problem()
    {
        static bool Ok(double v) => double.IsFinite(v);
        if (Kind == "empty") return null;
        if (Kind == "louvre")
        {
            if (!Ok(Offset) || Math.Abs(Offset) > 0.5) return "A panel stands at most 500 mm out of the curtain wall's axis.";
            return LouvreBanks.Problem(CurtainLouvres.SpecFor(this) with { Panels = [] });
        }
        if (!(Thickness > 0) || Thickness > 0.5) return "A panel is more than nothing and at most 500 mm thick.";
        if (!Ok(Offset) || Math.Abs(Offset) > 0.5) return "A panel stands at most 500 mm out of the curtain wall's axis.";
        if (Kind == "framed")
        {
            if (!(FrameWidth > 0) || FrameWidth > 0.5 || !(FrameDepth > 0) || FrameDepth > 0.5) return "A panel's frame needs a width and a depth (at most 500 mm).";
            if (!(Inset >= 0) || Inset + Thickness > FrameDepth + 1e-9) return "The infill and its inset are deeper than the panel's frame.";
        }
        return null;
    }
}

/// <summary>
/// A curtain wall's cells (report #133, a tester's request, as Revit's curtain panels): each cell (its panel's key,
/// <c>panel:i:j</c>, the bay along and the row up) takes a panel type of its own (<see cref="PanelTypeClass"/>, kept in the
/// wall's <see cref="PanelTypesKey"/> by key, or by <c>panel</c> for every cell), or is replaced by a curtain wall door: an
/// IfcDoor of a door type, part of the wall (IfcRelAggregates) and on its storey, knowing its cell (<c>cell</c>), whether it
/// fills it (<c>fit</c>: its width and height the cell's, else its type's) and where it stands in it (<c>align</c> left, center
/// or right, <c>offset</c> from there inwards), with <c>flipHand</c> and <c>flipSide</c> as any door. A door smaller than its
/// cell has a transom over it and a mullion beside it where glass is left, the cell's own panel round it; one in the bottom row
/// stands on the floor, the sill transom cut away under it, or (<c>onSill</c>, decision 1184, as Revit's) on the sill transom, which
/// stays. A cell is its members' faces (a panel running into them, decision 979, is larger than the door that replaces it). The settings are by key, so a changed grid keeps them: a cell that
/// is gone keeps its own until it is back, and its door says so meanwhile.
/// <para>A curtain wall window (forum topic 380) is the door's twin, by the same code: an IfcWindow of a window type, filling its cell
/// or at its type's size aligned as a door is, at its own height in the cell (<c>sill</c>, from the cell's bottom member's face; it
/// never stands on the floor), with a transom and the cell's panel under it as over it, and mullions beside it.</para>
/// </summary>
public static class CurtainCells
{
    public const string PanelTypeClass = "IfcPlateType";
    public const string PanelTypesKey = "panelTypes";
    public const string CellKey = "cell";
    /// <summary>A curtain wall window's height in its cell (forum topic 380): from the cell's bottom (its member's face) to the window's.</summary>
    public const string SillKey = "sill";
    public static readonly string[] Aligns = ["left", "center", "right"];

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(PanelTypeClass, "Curtain panel type", [], "#9cc3e6", Kind: "type"));
        r.Service<IDeletion>(new CurtainDeletion());
        r.Service<IElementPlacement>(new CurtainWallPlacement());
        r.Service<IHostedPlacement>(new CurtainDoorPlacement());
        r.Catalog("curtainPanelDefault", new CurtainPanelSpec().ToJson());

        r.Command("createCurtainPanelType", "New curtain panel type", (ctx, a) =>
        {
            var spec = CheckedPanel(a["panel"], null);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"Curtain panel {Numbering.Next(PanelTypes(ctx.Model))}";
            var type = new Entity(ctx.NewId(), PanelTypeClass, name, new JsonObject { ["panel"] = spec.ToJson() }, "CURTAIN_PANEL");
            ctx.Add(type);
            return new JsonObject { ["id"] = type.Id };
        });

        r.Command("updateCurtainPanelType", "Change curtain panel type", (ctx, a) =>
        {
            var type = PanelType(ctx.Model, (string?)a["id"]) ?? throw new CommandException("There is no such curtain panel type.");
            var attrs = type.CloneAttrs();
            if (a["panel"] != null) attrs["panel"] = CheckedPanel(a["panel"], CurtainPanelSpec.From(type.Attrs["panel"])).ToJson();
            ctx.Replace(type.With(name: ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : null, attrs: attrs));
            return null;
        });

        // {id, keys, typeId | clear}: the cells chosen — by key (panel:1:0) or every one (panel) — take the panel type, or go back to the wall type's.
        r.Command("setCurtainPanels", "Curtain wall panels", (ctx, a) =>
        {
            var w = Spatial.Require(ctx.Model, (string?)a["id"], CurtainWalls.Class);
            var keys = KeysOf(a);
            var (_, _, layout) = CurtainWalls.LayoutOf(ctx.Model, w);
            var known = layout.Pieces.Where(p => p.Role == "panel").Select(p => p.Key).Append("panel").ToHashSet();
            if (keys.FirstOrDefault(k => !known.Contains(k)) is { } bad) throw new CommandException($"The curtain wall has no cell „{bad}”.");
            var clear = a["clear"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c;
            var typeId = clear ? null : PanelType(ctx.Model, (string?)a["typeId"])?.Id ?? throw new CommandException("Which curtain panel type?");
            // A louvre panel (forum topic 420, U2) only where its bank stands: two blades at least between the carriers.
            if (typeId != null && CurtainPanelSpec.From(ctx.Model.Get(typeId)!.Attrs["panel"]) is { Kind: "louvre" } louvre)
            {
                var (_, curve, _) = CurtainWalls.LayoutOf(ctx.Model, w);
                foreach (var p in layout.Pieces.Where(p => p.Role == "panel" && (keys.Contains("panel") || keys.Contains(p.Key))))
                    if (CurtainWalls.LouvreLaid(curve, layout, p, louvre).Problem is { } why) throw new CommandException($"{p.Key}: {why}");
            }
            var attrs = w.CloneAttrs();
            var own = attrs[PanelTypesKey] as JsonObject ?? new JsonObject();
            foreach (var k in keys)
            {
                own.Remove(k);
                if (typeId != null) own[k] = typeId;
            }
            if (own.Count > 0) attrs[PanelTypesKey] = own; else attrs.Remove(PanelTypesKey);
            ctx.Replace(w.With(attrs: attrs));
            return new JsonObject { ["cells"] = keys.Count };
        });

        // A door type made for curtain walls: {leaves 1 | 2, operation swing | sliding, width, height, glazed (default true), frameSection?, name?}.
        // catalogue description: A door type for curtain walls: {leaves 1 | 2, operation swing | sliding, width, height, glazed (default true), frameSection?, name?} → {id}.
        r.Command("createCurtainDoorType", "New curtain wall door type", (ctx, a) => new JsonObject { ["id"] = CreateDoorType(ctx, a).Id });

        // {id (the curtain wall), keys (its cells), typeId? | door? (a new type's createCurtainDoorType terms), fit?, align?, offset?, onSill?}:
        // a door in each cell, its panel replaced; one undo step.
        r.Command("addCurtainDoor", "Curtain wall door", (ctx, a) => AddFills(ctx, a, door: true));

        // A window type made for curtain walls (forum topic 380): {lights 1 | 2, operation (a window's: fixed, side-left, tilt-turn-left…), width, height, frameSection?, name?}.
        // catalogue description: A window type for curtain walls (forum topic 380): {lights 1 | 2, operation (a window's: fixed, side-left, tilt-turn-left…), width, height, …} → {id}.
        r.Command("createCurtainWindowType", "New curtain wall window type", (ctx, a) => new JsonObject { ["id"] = CreateWindowType(ctx, a).Id });

        // {id, keys, typeId? | window? (createCurtainWindowType's terms; reuse: the type made once for those terms, forum topic 420 U3), fit?, align?,
        // offset?, sill?}: a window in each cell, as a door is (forum topic 380). An operable sash or louvre in a cell is one of these.
        r.Command("addCurtainWindow", "Curtain wall window", (ctx, a) => AddFills(ctx, a, door: false));

        // A light of any window type as a cell's window (forum topic 420, U3): {typeId (a window type), col, row (a cell of its grid), name?,
        // id? and keys? (a curtain wall's cells to fill with it)}: a one-light curtain window type copied from that light (its operation,
        // sash, glazing build-up, louvre settings, profile system and frame), written as a new spec; the source type is left as it is.
        r.Command("curtainWindowFromLight", "Curtain window from a light", (ctx, a) =>
        {
            var type = FromLight(ctx, a);
            var o = new JsonObject { ["typeId"] = type.Id };
            if ((string?)a["id"] != null)
            {
                var fill = new JsonObject { ["id"] = a["id"]!.DeepClone(), ["keys"] = a["keys"]?.DeepClone(), ["key"] = a["key"]?.DeepClone(), ["typeId"] = type.Id, ["fit"] = a["fit"]?.DeepClone() ?? true };
                o["ids"] = AddFills(ctx, fill, door: false)["ids"]!.DeepClone();
            }
            return o;
        });

        // {id | ids (curtain wall doors or windows), key?, fit?, align?, offset?, onSill? (a door's), sill? (a window's)}: another cell, or its size and place in its own.
        r.Command("updateCurtainDoor", "Change curtain wall door", (ctx, a) => UpdateFills(ctx, a));
        r.Command("updateCurtainWindow", "Change curtain wall window", (ctx, a) => UpdateFills(ctx, a));

        // The cells of a curtain wall for the dialog that gives them panels, doors and windows: each cell (its key, place, outline, panel
        // type and door or window), the pieces as built (round its doors and windows too), and its doors and windows (<c>doors</c>, each
        // with its <c>kind</c>) with their place and what is wrong with one.
        r.Query("curtainCells", (q, a) =>
        {
            var m = q.Model;
            var w = Spatial.Require(m, (string?)a["id"], CurtainWalls.Class);
            var (spec, c, layout) = CurtainWalls.LayoutOf(m, w);
            var own = w.Attrs[PanelTypesKey] as JsonObject;
            var seats = FillsOf(m, w).Select(d => SeatIn(m, w, spec, layout, c, d)).ToList();
            double U(CurtainPiece p, double x)
            {
                var chord = (c.PointAt(layout.U[p.I1]) - c.PointAt(layout.U[p.I0])).Length;
                return layout.U[p.I0] + x * (layout.U[p.I1] - layout.U[p.I0]) / Math.Max(chord, 1e-9);
            }
            JsonObject Rect(CurtainPiece p)
            {
                var (x0, x1) = p.Role == "mullion" && p.I0 == p.I1 ? (layout.U[p.I0] - p.A0, layout.U[p.I0] + p.A1) : (layout.U[p.I0] + p.A0, layout.U[p.I1] - p.A1);
                if (p.I0 != p.I1) { var chord = (c.PointAt(layout.U[p.I1]) - c.PointAt(layout.U[p.I0])).Length; (x0, x1) = (U(p, p.A0), U(p, chord - p.A1)); }
                var o = new JsonObject { ["key"] = p.Key, ["role"] = p.Role, ["x0"] = x0, ["x1"] = x1, ["z0"] = p.Z0, ["z1"] = p.Z1 };
                if (p.Outline != null) o["outline"] = new JsonArray(p.Outline.Select(v => (JsonNode)new JsonArray(v.X, v.Y)).ToArray());
                return o;
            }
            var built = Built(m, w, spec, layout, c, null);
            return new JsonObject
            {
                ["length"] = c.Length, ["height"] = layout.V[^1],
                ["cells"] = new JsonArray(layout.Pieces.Where(p => p.Role == "panel").Select(p =>
                {
                    var o = Rect(p);
                    var (_, type) = PanelOf(m, w, p.Key);
                    o["panelType"] = type?.Id;
                    o["own"] = own?[p.Key] != null;
                    // A louvre panel's read-out (U2): its blades and free area as laid in the cell, or why it cannot stand.
                    if (PanelOf(m, w, p.Key).Spec is { Kind: "louvre" } louvre)
                    {
                        var laid = CurtainWalls.LouvreLaid(c, layout, p, louvre);
                        o["louvre"] = new JsonObject
                        {
                            ["blades"] = laid.Problem == null ? laid.Blades.Count : 0, ["bladeLength"] = laid.BladeLength, ["freeArea"] = laid.Problem == null ? laid.FreeArea : 0,
                            ["problem"] = laid.Problem,
                        };
                    }
                    // Its door or window (forum topic 380: either, one a cell).
                    o["door"] = seats.FirstOrDefault(s => s.Key == p.Key)?.Fill.Id;
                    return (JsonNode)o;
                }).ToArray()),
                ["pieces"] = new JsonArray(built.Pieces.Select(p => (JsonNode)Rect(p)).ToArray()),
                ["doors"] = new JsonArray(seats.Select(s =>
                {
                    var o = new JsonObject
                    {
                        ["id"] = s.Fill.Id, ["name"] = s.Fill.Name, ["key"] = s.Key, ["problem"] = s.Problem,
                        ["kind"] = s.Fill.Class == IfcClass.Door ? "door" : "window",
                        ["fit"] = s.Fill.Bool("fit"), ["align"] = s.Fill.Str("align") ?? "center", ["offset"] = s.Fill.Num("offset"), ["onSill"] = s.Fill.Bool("onSill"),
                        ["sill"] = s.Fill.Num(SillKey),
                        ["type"] = m.RelatingOf(s.Fill.Id, IfcClass.RelDefinesByType)?.Id,
                    };
                    if (s.Problem == null)
                    {
                        o["x0"] = U(s.Cell, s.X0); o["x1"] = U(s.Cell, s.X1); o["z0"] = s.Placed.Sill; o["z1"] = s.Placed.Sill + s.Placed.Height;
                        o["width"] = s.Placed.Width; o["height"] = s.Placed.Height;
                    }
                    return (JsonNode)o;
                }).ToArray()),
            };
        });
    }

    static List<string> KeysOf(JsonObject a)
    {
        var keys = (a["keys"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
        if ((string?)a["key"] is { Length: > 0 } one && !keys.Contains(one)) keys.Add(one);
        if (keys.Count == 0) throw new CommandException("Which cells?");
        return keys;
    }

    /// <summary>A door or window (<paramref name="door"/>) in each cell chosen, its panel replaced: one shared path (forum topic 380).</summary>
    static JsonObject AddFills(ICommandContext ctx, JsonObject a, bool door)
    {
        var w = Spatial.Require(ctx.Model, (string?)a["id"], CurtainWalls.Class);
        var keys = KeysOf(a);
        var (typeClass, what) = door ? (IfcClass.DoorType, "door") : (IfcClass.WindowType, "window");
        var terms = door ? a["door"] as JsonObject : a["window"] as JsonObject;
        var type = (string?)a["typeId"] is { } tid
            ? ctx.Model.Get(tid) is { } t && t.Class == typeClass ? t : throw new CommandException($"There is no such {what} type.")
            : terms != null ? door ? CreateDoorType(ctx, terms) : ReusedWindowType(ctx, terms) : door ? EnsureDoorType(ctx) : EnsureWindowType(ctx);
        var fit = a["fit"] is JsonValue fv && fv.TryGetValue<bool>(out var f) ? f : a["typeId"] == null && terms == null;
        var spec = JoinerySpec.From(type.Attrs["spec"]) is { } s && s.IsDoor == door ? s : throw new CommandException($"„{type.Name}” is not a {what} type with a configuration.");
        var cls = door ? IfcClass.Door : IfcClass.Window;
        var made = new JsonArray();
        foreach (var key in keys)
        {
            var attrs = new JsonObject { [CellKey] = key, ["fit"] = fit, ["flipHand"] = false, ["flipSide"] = false };
            SetPlace(attrs, a, door);
            var fill = new Entity(ctx.NewId(), cls, $"{spec.Mark}{Numbering.Next(ctx.Model.OfClass(cls))}", attrs, door ? "DOOR" : "WINDOW");
            ctx.Add(fill);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, fill.Id);
            if (Spatial.StoreyOf(ctx.Model, w.Id) is { } storey) Spatial.Contain(ctx, storey.Id, fill.Id);
            ctx.Relate(IfcClass.RelAggregates, w.Id, fill.Id);
            Check(ctx.Model, ctx.Model.Get(fill.Id)!);
            made.Add((JsonNode)fill.Id);
        }
        return new JsonObject { ["ids"] = made };
    }

    static JsonNode? UpdateFills(ICommandContext ctx, JsonObject a)
    {
        var ids = Args.Ids(a);
        if (ids.Count == 0) throw new CommandException("Which door or window?");
        foreach (var id in ids)
        {
            var fill = ctx.Model.Get(id) is { } d && WallOf(ctx.Model, d) != null ? d : throw new CommandException("That is not a curtain wall door or window.");
            var attrs = fill.CloneAttrs();
            if ((string?)a["key"] is { Length: > 0 } key) attrs[CellKey] = key;
            if (a["fit"] is JsonValue fv && fv.TryGetValue<bool>(out var fit)) attrs["fit"] = fit;
            SetPlace(attrs, a, fill.Class == IfcClass.Door);
            ctx.Replace(fill.With(attrs: attrs));
            Check(ctx.Model, ctx.Model.Get(id)!);
        }
        return null;
    }

    static void SetPlace(JsonObject attrs, JsonObject a, bool door)
    {
        // On the bottom member, which stays under it (decision 1184, Revit's way); else, in the bottom row, on the floor with the member cut away.
        if (door && a["onSill"] is JsonValue sv && sv.TryGetValue<bool>(out var onSill))
        {
            if (onSill) attrs["onSill"] = true; else attrs.Remove("onSill");
        }
        // A window's height in its cell (forum topic 380): from the face of the member under the cell to its bottom.
        if (!door && Json.Number(a[SillKey]) is { } sill)
        {
            if (!double.IsFinite(sill) || sill < -1e-9) throw new CommandException("A window's sill in its cell is a length from the cell's bottom, 0 or more.");
            if (sill < 1e-9) attrs.Remove(SillKey); else attrs[SillKey] = sill;
        }
        if ((string?)a["align"] is { } al)
        {
            if (!Aligns.Contains(al)) throw new CommandException($"A {(door ? "door" : "window")} aligns {string.Join(", ", Aligns)} in its cell.");
            if (al == "center") attrs.Remove("align"); else attrs["align"] = al;
        }
        if (Json.Number(a["offset"]) is { } off)
        {
            if (!double.IsFinite(off)) throw new CommandException("An offset is a length.");
            if (Math.Abs(off) < 1e-9) attrs.Remove("offset"); else attrs["offset"] = off;
        }
    }

    static CurtainPanelSpec CheckedPanel(JsonNode? n, CurtainPanelSpec? fallback)
    {
        var spec = CurtainPanelSpec.From(n, fallback);
        if (spec.Problem() is { } p) throw new CommandException(p);
        return spec;
    }

    public static IEnumerable<Entity> PanelTypes(IModelView m) => m.OfClass(PanelTypeClass).Where(t => t.Attrs["panel"] is JsonObject);

    /// <summary>A curtain panel type's spec by its id (forum topic 420: curtain systems take them too); null for no such type.</summary>
    public static CurtainPanelSpec? PanelSpecOf(IModelView m, string? id) => PanelType(m, id) is { } t ? CurtainPanelSpec.From(t.Attrs["panel"]) : null;

    static Entity? PanelType(IModelView m, string? id) => id != null && m.Get(id) is { Class: PanelTypeClass } t && t.Attrs["panel"] is JsonObject ? t : null;

    /// <summary>The cell a piece belongs to: a panel's key itself, a piece round a door its cell's (<c>panel:1:0:head</c> → <c>panel:1:0</c>).</summary>
    public static string CellKeyOf(string key)
    {
        var parts = key.Split(':');
        return parts.Length > 3 ? string.Join(':', parts.Take(3)) : key;
    }

    /// <summary>The panel type a cell takes: its own (by its key), else the wall's for every cell; null: the curtain wall type's panel.</summary>
    public static (CurtainPanelSpec? Spec, Entity? Type) PanelOf(IModelView m, Entity w, string cellKey)
    {
        if (w.Attrs[PanelTypesKey] is not JsonObject own) return (null, null);
        var id = (string?)own[cellKey] ?? (string?)own["panel"];
        return PanelType(m, id) is { } t ? (CurtainPanelSpec.From(t.Attrs["panel"]), t) : (null, null);
    }

    // ------------------------------------------------------------ doors

    /// <summary>
    /// The curtain wall a door or window is part of, in a cell of it; null for any other (a door or window an imported file
    /// aggregates under its curtain wall, a reference with no cell, stays as it came).
    /// </summary>
    public static Entity? WallOf(IModelView m, Entity fill) =>
        InCell(fill) && m.RelatingOf(fill.Id, IfcClass.RelAggregates) is { Class: CurtainWalls.Class } w ? w : null;

    /// <summary>A curtain wall's doors and windows (forum topic 380), each in its cell.</summary>
    public static List<Entity> FillsOf(IModelView m, Entity w) => m.RelatedOf(w.Id, IfcClass.RelAggregates).Where(InCell).ToList();

    static bool InCell(Entity e) => e.Class is IfcClass.Door or IfcClass.Window && e.Str(CellKey) != null;

    /// <summary>
    /// Where a curtain wall door or window (<see cref="Fill"/>) stands: its cell (<see cref="Key"/>, the panel piece), its place along the bay's chord from the
    /// bay's first grid line (<see cref="X0"/>..<see cref="X1"/>; the cell's <see cref="CellX0"/>..<see cref="CellX1"/>), its
    /// type's spec at the size it stands (<see cref="Spec"/>), the frame and place the joinery body and symbol are drawn in;
    /// <see cref="Problem"/> why it cannot stand there (its cell gone, too small, a strip too narrow beside it).
    /// </summary>
    public sealed record CellSeat(Entity Fill, Entity Wall, string Key, CurtainPiece Cell, JoinerySpec? Spec, Openings.WallFrame Frame, Openings.Placed Placed,
        double Chord, double CellX0, double CellX1, double X0, double X1, bool Bottom, string? Problem)
    {
        /// <summary>A cell trimmed by the wall's boundary (#127): its outline along the bay's chord (x from the bay's first line, up); null for a rectangle.</summary>
        public IReadOnlyList<Vec2>? Trimmed { get; init; }

        /// <summary>The cell's bottom and top between its members' faces (decision 1184; its panel's own when it runs into none).</summary>
        public double CellZ0 { get; init; }
        public double CellZ1 { get; init; }
    }

    /// <summary>A curtain wall door's or window's seat; null for one that is no curtain wall's.</summary>
    public static CellSeat? SeatOf(IModelView m, Entity fill)
    {
        if (WallOf(m, fill) is not { } w) return null;
        var (spec, c, layout) = CurtainWalls.LayoutOf(m, w);
        return SeatIn(m, w, spec, layout, c, fill);
    }

    static void Check(IModelView m, Entity fill)
    {
        if (SeatOf(m, fill) is not { } s) return;
        if (s.Problem != null) throw new CommandException(s.Problem);
        if (FillsOf(m, s.Wall).FirstOrDefault(o => o.Id != fill.Id && o.Str(CellKey) == s.Key) is { } other)
            throw new CommandException($"The cell {s.Key} already has a {(other.Class == IfcClass.Door ? "door" : "window")}.");
    }

    /// <summary>A door's or window's seat checked as a command leaves it (its type changed, the type itself changed): refused when it no longer fits.</summary>
    public static void CheckDoor(IModelView m, Entity fill) => Check(m, fill);

    internal static CellSeat SeatIn(IModelView m, Entity w, CurtainSpec spec, CurtainLayout l, PathCurve c, Entity fill)
    {
        var key = fill.Str(CellKey) ?? "";
        var cell = l.Pieces.FirstOrDefault(p => p.Role == "panel" && p.Key == key);
        var baseZ = CurtainWalls.Base(m, w);
        var isDoor = fill.Class == IfcClass.Door;
        var what = isDoor ? "door" : "window";
        var The = isDoor ? "The door" : "The window";
        CellSeat Fail(string why, CurtainPiece at = default) => new(fill, w, key, at, null, default, default, 0, 0, 0, 0, 0, false, why);
        if (cell.Key == null) return Fail($"Its cell ({key}) is no longer in the curtain wall's grid.");
        if (key.Split(':') is not [_, _, var row]) return Fail($"„{key}” is not a cell.", cell);
        if (m.RelatingOf(fill.Id, IfcClass.RelDefinesByType) is not { } type || JoinerySpec.From(type.Attrs["spec"]) is not { } ts || ts.IsDoor != isDoor) return Fail($"A {what} needs its {what} type.", cell);
        var (pa, pb) = (c.PointAt(l.U[cell.I0]), c.PointAt(l.U[cell.I1]));
        var chord = (pb - pa).Length;
        var d = (pb - pa).Normalized();
        // Between the members' faces (decision 1184): a panel running into its members (decision 979's engage) is larger than its cell.
        var clear = cell.Clear ?? new CurtainClear(cell.A0, cell.A1, cell.Z0, cell.Z1);
        var (cx0, cx1) = (clear.A0, chord - clear.A1);
        var (cz0, cz1) = (clear.Z0, clear.Z1);
        var tw = spec.Transom.Width;
        // A cell under the wall's boundary (#127, panel:i:top): its outline along the chord; the door goes where its rectangle fits under it.
        var poly = cell.Outline is { Count: >= 3 } o ? ChordOutline(l, cell, chord, o) : null;
        double TopAt(double x) => poly == null ? cz1 : Top(poly, x);
        // In the bottom row it stands on the floor: the sill transom is cut away under it (a trimmed cell is the bottom one when it starts on the sill).
        // One on its sill (decision 1184, Revit's way: <c>onSill</c>) stands on the bottom member, which stays. A window never stands on the floor:
        // it is at its own height in its cell (forum topic 380), from the face of the member under it; filling the cell, on it.
        var bottom = isDoor && (row == "0" || poly != null && cell.Z0 <= (spec.Edge ? tw : 0) + 1e-6) && !fill.Bool("onSill");
        var fit = fill.Bool("fit");
        var z0 = bottom ? 0 : cz0 + (isDoor || fit ? 0 : fill.Num(SillKey));
        double width, height;
        if (!fit) (width, height) = (ts.Width, ts.Height);
        else if (poly == null) (width, height) = (cx1 - cx0, cz1 - z0);
        else
        {
            // Filling a trimmed cell: as wide as the cell, as high as its lowest side leaves under a transom (none where the top is level).
            var low = Math.Min(TopAt(cx0), TopAt(cx1));
            var level = Math.Abs(TopAt(cx0) - TopAt(cx1)) <= Gap && poly.Where(q => q.X > cx0 + 1e-6 && q.X < cx1 - 1e-6).All(q => q.Y <= low + Gap || q.Y <= cell.Z0 + 1e-6);
            (width, height) = (cx1 - cx0, low - z0 - (level ? 0 : tw));
        }
        var off = fill.Num("offset");
        var x0 = fit ? cx0 : fill.Str("align") switch { "left" => cx0 + off, "right" => cx1 - width - off, _ => (cx0 + cx1 - width) / 2 + off };
        var (x1, z1) = (x0 + width, z0 + height);
        static string Mm(double v) => Lapin.Model.Numbers.Mm(v);
        var (minW, minH) = isDoor ? (0.4, 1.0) : (0.3, 0.3);
        if (width < minW - 1e-9 || height < minH - 1e-9)
            return Fail($"A {what} needs at least {Mm(minW)} mm of width and {Mm(minH)} mm of height: {Mm(width)} × {Mm(height)} mm is too small for one.", cell);
        if (x0 < cx0 - 1e-6 || x1 > cx1 + 1e-6) return Fail($"{The}, {Mm(width)} mm wide, does not fit in its cell ({Mm(cx1 - cx0)} mm) there.", cell);
        var (side, top) = (spec.Mullion.Width + 0.05, tw + 0.05);
        bool Strip(double gap, double min) => gap > Gap && gap < min - 1e-9;
        if (Strip(x0 - cx0, side) || Strip(cx1 - x1, side)) return Fail($"{The} leaves a strip too narrow for glass beside it: leave at least {Mm(side)} mm, or none.", cell);
        // A window over the cell's bottom: a transom under it, glazed below (forum topic 380).
        if (!bottom && Strip(z0 - cz0, top)) return Fail($"{The} leaves a strip too narrow for glass under it: leave at least {Mm(top)} mm, or none.", cell);
        if (poly == null)
        {
            if (z1 > cz1 + 1e-6) return Fail($"{The}, {Mm(height)} mm high, is taller than its cell{(isDoor ? "" : " over its sill")} ({Mm(cz1 - z0)} mm).", cell);
            if (Strip(cz1 - z1, top)) return Fail($"{The} leaves a strip too narrow for glass over it: leave at least {Mm(top)} mm, or none.", cell);
        }
        else
        {
            // Under the boundary: its head (the boundary's top over it is lowest at one of its sides, the outline being convex), with room
            // for a transom over it unless the boundary is level on its head, and the mullions beside it reaching over its head.
            var under = Math.Min(TopAt(x0), TopAt(x1));
            var levelHead = Math.Abs(TopAt(x0) - z1) <= Gap && Math.Abs(TopAt(x1) - z1) <= Gap;
            if (!(under >= z1 - 1e-6) || !levelHead && under < z1 + tw - 1e-6)
                return Fail($"{The}, {Mm(height)} mm high, does not fit under the curtain wall's boundary there: it leaves {Mm(Math.Max(0, under - z0))} mm over its sill at its lower side{(levelHead ? "" : $", and a transom over it needs {Mm(tw)} mm more")}. Lower it, move it to the higher side or choose a higher cell.", cell);
            if (x0 - cx0 > Gap && TopAt(x0 - spec.Mullion.Width) < z1 + (levelHead ? 0 : tw) - 1e-6 || cx1 - x1 > Gap && TopAt(x1 + spec.Mullion.Width) < z1 + (levelHead ? 0 : tw) - 1e-6)
                return Fail($"The curtain wall's boundary comes down beside the {what} under its head: move it in, or let it reach the cell's side.", cell);
        }
        var sized = fit ? ts with { Width = width, Height = height } : ts;
        if (Joinery.Problem(sized) is { } problem) return Fail(problem, cell);
        var frame = new Openings.WallFrame(pa, d, d.Perp, baseZ, -spec.Mullion.Depth / 2, spec.Mullion.Depth / 2);
        var placed = new Openings.Placed(fill, fill, sized, (x0 + x1) / 2, z0, width, height);
        return new CellSeat(fill, w, key, cell, sized, frame, placed, chord, cx0, cx1, x0, x1, bottom, null) { Trimmed = poly, CellZ0 = cz0, CellZ1 = cz1 };
    }

    /// <summary>A trimmed cell's outline (along the wall, up) along its bay's chord: x from the bay's first grid line.</summary>
    static List<Vec2> ChordOutline(CurtainLayout l, CurtainPiece cell, double chord, IReadOnlyList<Vec2> outline)
    {
        var span = Math.Max(l.U[cell.I1] - l.U[cell.I0], 1e-9);
        return outline.Select(q => new Vec2((q.X - l.U[cell.I0]) * chord / span, q.Y)).ToList();
    }

    /// <summary>The top of a convex outline over <paramref name="x"/>: its highest crossing there; −∞ off it.</summary>
    internal static double Top(IReadOnlyList<Vec2> poly, double x)
    {
        var best = double.NegativeInfinity;
        for (var k = 0; k < poly.Count; k++)
        {
            var (a, b) = (poly[k], poly[(k + 1) % poly.Count]);
            if (x < Math.Min(a.X, b.X) - 1e-9 || x > Math.Max(a.X, b.X) + 1e-9) continue;
            best = Math.Max(best, Math.Abs(b.X - a.X) < 1e-12 ? Math.Max(a.Y, b.Y) : a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X));
        }
        return best;
    }

    /// <summary>A convex outline cut to <paramref name="xa"/>..<paramref name="xb"/> and between <paramref name="zMin"/> and <paramref name="zMax"/>; null when under 1 mm² is left.</summary>
    internal static List<Vec2>? Cut(IReadOnlyList<Vec2> poly, double xa, double xb, double zMin = double.NegativeInfinity, double zMax = double.PositiveInfinity)
    {
        List<Vec2> Half(List<Vec2> p, Func<Vec2, double> side)
        {
            var o = new List<Vec2>();
            for (var k = 0; k < p.Count; k++)
            {
                var (a, b) = (p[k], p[(k + 1) % p.Count]);
                var (sa, sb) = (side(a), side(b));
                if (sa >= 0) o.Add(a);
                if (sa >= 0 != sb >= 0) o.Add(a + (b - a) * (sa / (sa - sb)));
            }
            return o;
        }
        var r = Half(poly.ToList(), q => q.X - xa);
        r = Half(r, q => xb - q.X);
        if (!double.IsNegativeInfinity(zMin)) r = Half(r, q => q.Y - zMin);
        if (!double.IsPositiveInfinity(zMax)) r = Half(r, q => zMax - q.Y);
        var dedup = new List<Vec2>();
        foreach (var q in r) if (dedup.Count == 0 || (q - dedup[^1]).Length > 1e-9) dedup.Add(q);
        if (dedup.Count > 1 && (dedup[0] - dedup[^1]).Length <= 1e-9) dedup.RemoveAt(dedup.Count - 1);
        return dedup.Count >= 3 && Area(dedup) > 1e-6 ? dedup : null;
    }

    static double Area(IReadOnlyList<Vec2> p) => Math.Abs(Polygon2.SignedArea(p));

    /// <summary>A gap under a millimetre is none: the door meets the cell's edge.</summary>
    const double Gap = 1e-3;

    /// <summary>
    /// The layout as built with its doors and windows: each one's cell without its panel (and in the bottom row the sill transom under
    /// a door on the floor), a transom over one lower than its cell with the glass above, a transom under a window over its cell's bottom
    /// with the glass below (forum topic 380), a mullion and a pane beside one narrower; those <see cref="CurtainPiece.Plain"/>. One that
    /// cannot stand says why in <paramref name="problems"/> and leaves its cell glazed.
    /// </summary>
    internal static CurtainLayout Built(IModelView m, Entity w, CurtainSpec spec, CurtainLayout l, PathCurve c, List<string>? problems)
    {
        var fills = FillsOf(m, w);
        if (fills.Count == 0) return l;
        var pieces = l.Pieces.ToList();
        var taken = new HashSet<string>();
        foreach (var fill in fills.OrderBy(x => m.Order(x.Id)))
        {
            var s = SeatIn(m, w, spec, l, c, fill);
            if (s.Problem != null) { problems?.Add($"{fill.Name}: {s.Problem}"); continue; }
            if (!taken.Add(s.Key)) { problems?.Add($"{fill.Name}: The cell {s.Key} already has a door or window."); continue; }
            pieces.RemoveAll(p => p.Key == s.Key);
            var cell = s.Cell;
            var parts = s.Key.Split(':');
            var (i, j) = (parts[1], parts[2]);
            var (mw, tw) = (spec.Mullion.Width, spec.Transom.Width);
            var (z0, z1) = (s.Placed.Sill, s.Placed.Sill + s.Placed.Height);
            var (left, right, over) = (s.X0 - s.CellX0 > Gap, s.CellX1 - s.X1 > Gap, s.CellZ1 - z1 > Gap);
            // A window over its cell's bottom: a transom under it across the cell, the cell's panel below; the panes beside it from its sill.
            var under = !s.Bottom && z0 - s.CellZ0 > Gap;
            var sideFrom = under ? z0 : s.CellZ0;
            CurtainPiece Piece(string role, string k, double x0, double x1, double za, double zb, double depth) =>
                new(role, k, cell.I0, cell.I1, x0, s.Chord - x1, za, zb, depth, null, true);
            if (s.Trimmed is { } poly)
            {
                // Under the boundary: the mullions beside the door rise to it, the panes beside them fill up to it, a transom spans
                // the door's head and the glass over it follows the boundary.
                var span = l.U[cell.I1] - l.U[cell.I0];
                CurtainPiece? Shaped(string role, string k, List<Vec2>? outline, double depth, double? floor = null)
                {
                    if (outline == null) return null;
                    var low = outline.Min(q => q.Y);
                    if (floor is { } fz) outline = outline.Select(q => q.Y <= low + 1e-9 ? new Vec2(q.X, fz) : q).ToList();
                    var (xa, xb) = (outline.Min(q => q.X), outline.Max(q => q.X));
                    var inU = outline.Select(q => new Vec2(l.U[cell.I0] + q.X * span / s.Chord, q.Y)).ToList();
                    return new CurtainPiece(role, k, cell.I0, cell.I1, xa, s.Chord - xb, outline.Min(q => q.Y), outline.Max(q => q.Y), depth, inU, true);
                }
                var head = Math.Max(Top(poly, s.X0), Top(poly, s.X1)) - z1 > Gap;
                var added = new List<CurtainPiece?>();
                var zMin = under ? z0 : double.NegativeInfinity;
                if (left)
                {
                    added.Add(Shaped("mullion", $"mullion:{i}:{j}:left", Cut(poly, s.X0 - mw, s.X0, zMin), spec.Mullion.Depth, z0));
                    added.Add(Shaped("panel", $"panel:{i}:{j}:left", Cut(poly, s.CellX0, s.X0 - mw, zMin), spec.PanelThickness));
                }
                if (right)
                {
                    added.Add(Shaped("mullion", $"mullion:{i}:{j}:right", Cut(poly, s.X1, s.X1 + mw, zMin), spec.Mullion.Depth, z0));
                    added.Add(Shaped("panel", $"panel:{i}:{j}:right", Cut(poly, s.X1 + mw, s.CellX1, zMin), spec.PanelThickness));
                }
                if (head)
                {
                    added.Add(Piece("transom", $"transom:{i}:{j}:head", s.X0, s.X1, z1, z1 + tw, spec.Transom.Depth));
                    if (Cut(poly, s.X0, s.X1, z1 + tw) is { } above && above.Max(q => q.Y) - above.Min(q => q.Y) > 0.02)
                        added.Add(Shaped("panel", $"panel:{i}:{j}:head", above, spec.PanelThickness));
                }
                if (under)
                {
                    added.Add(Shaped("transom", $"transom:{i}:{j}:sill", Cut(poly, s.CellX0, s.CellX1, z0 - tw, z0), spec.Transom.Depth));
                    added.Add(Shaped("panel", $"panel:{i}:{j}:sill", Cut(poly, s.CellX0, s.CellX1, double.NegativeInfinity, z0 - tw), spec.PanelThickness));
                }
                pieces.AddRange(added.OfType<CurtainPiece>());
            }
            else
            {
                if (over)
                {
                    pieces.Add(Piece("transom", $"transom:{i}:{j}:head", s.CellX0, s.CellX1, z1, z1 + tw, spec.Transom.Depth));
                    if (s.CellZ1 - (z1 + tw) > 0.02) pieces.Add(Piece("panel", $"panel:{i}:{j}:head", s.CellX0, s.CellX1, z1 + tw, s.CellZ1, spec.PanelThickness));
                }
                if (under)
                {
                    pieces.Add(Piece("transom", $"transom:{i}:{j}:sill", s.CellX0, s.CellX1, z0 - tw, z0, spec.Transom.Depth));
                    if (z0 - tw - s.CellZ0 > 0.02) pieces.Add(Piece("panel", $"panel:{i}:{j}:sill", s.CellX0, s.CellX1, s.CellZ0, z0 - tw, spec.PanelThickness));
                }
                if (left)
                {
                    pieces.Add(Piece("mullion", $"mullion:{i}:{j}:left", s.X0 - mw, s.X0, z0, z1, spec.Mullion.Depth));
                    pieces.Add(Piece("panel", $"panel:{i}:{j}:left", s.CellX0, s.X0 - mw, sideFrom, z1, spec.PanelThickness));
                }
                if (right)
                {
                    pieces.Add(Piece("mullion", $"mullion:{i}:{j}:right", s.X1, s.X1 + mw, z0, z1, spec.Mullion.Depth));
                    pieces.Add(Piece("panel", $"panel:{i}:{j}:right", s.X1 + mw, s.CellX1, sideFrom, z1, spec.PanelThickness));
                }
            }
            // The sill transom under a door in the bottom row is cut away; what is left of it beside the door stays.
            if (s.Bottom && pieces.FindIndex(p => p.Key == $"transom:{i}:0") is var at and >= 0)
            {
                var sill = pieces[at];
                pieces.RemoveAt(at);
                if (left) pieces.Add(Piece("transom", $"transom:{i}:0:left", s.CellX0, s.X0 - mw, sill.Z0, sill.Z1, sill.Depth));
                if (right) pieces.Add(Piece("transom", $"transom:{i}:0:right", s.X1 + mw, s.CellX1, sill.Z0, sill.Z1, sill.Depth));
            }
        }
        return l with { Pieces = pieces };
    }

    /// <summary>The project's door type for curtain walls (<c>curtainDoor</c>), made when it has none: a glazed aluminium door, one leaf.</summary>
    static Entity EnsureDoorType(ICommandContext ctx) =>
        ctx.Model.OfClass(IfcClass.DoorType).FirstOrDefault(t => t.Bool("curtainDoor")) ?? CreateDoorType(ctx, new JsonObject());

    static Entity CreateDoorType(ICommandContext ctx, JsonObject a)
    {
        var leaves = (int)(Json.Number(a["leaves"]) ?? 1);
        if (leaves is not (1 or 2)) throw new CommandException("A curtain wall door has one leaf or two.");
        var operation = (string?)a["operation"] ?? "swing";
        if (operation is not ("swing" or "sliding")) throw new CommandException("A curtain wall door swings or slides.");
        var width = Json.Number(a["width"]) ?? (leaves == 2 ? 1.8 : 1.0);
        var height = Json.Number(a["height"]) ?? 2.2;
        var glazed = a["glazed"] is not JsonValue gv || !gv.TryGetValue<bool>(out var g) || g;
        var (frame, sash, profile) = Joinery.ProfileSystems["aluminium"];
        var ops = (operation, leaves) switch
        {
            ("sliding", 2) => new[] { "door-sliding-left", "door-sliding-right" },
            ("sliding", _) => ["door-sliding-left"],
            (_, 2) => ["swing-left", "swing-right"],
            _ => ["swing-left"],
        };
        static string Mm(double v) => Lapin.Model.Numbers.Mm(v);
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"Curtain wall door {Mm(width)}×{Mm(height)}";
        var section = a["frameSection"] as JsonObject;
        var spec = JoinerySpec.DefaultDoor(name) with
        {
            Width = width, Height = height,
            Frame = frame with { Offset = 0 }, Sash = sash, Profile = profile,
            Columns = [.. Enumerable.Repeat(1.0, leaves)], Rows = [1],
            Panels = [.. ops.Select((op, i) => new JoineryPanel(i, 0, op, Glazed: glazed, Infill: glazed ? "glass" : "solid"))],
            FrameSection = section?.DeepClone() as JsonObject,
            Colors = new JoineryColors("#3f3f46", "#9cc3e6", "#c8a27a"),
            Hardware = new JoineryHardware("pull"),
            IsExternal = true,
        };
        var type = Openings.CreateType(ctx, NormalisedSpec(spec));
        var attrs = type.CloneAttrs();
        attrs["curtainDoor"] = true;
        ctx.Replace(type.With(attrs: attrs));
        return ctx.Model.Get(type.Id)!;
    }

    /// <summary>The project's window type for curtain walls (<c>curtainWindow</c>), made when it has none: an aluminium tilt-and-turn window, one light.</summary>
    static Entity EnsureWindowType(ICommandContext ctx) =>
        ctx.Model.OfClass(IfcClass.WindowType).FirstOrDefault(t => t.Bool("curtainWindow")) ?? CreateWindowType(ctx, new JsonObject());

    /// <summary>
    /// A window type for a cell made once and found again (forum topic 420, U3: the cells dialog's Sash and operable Louvre): terms with
    /// <c>reuse</c> look for the curtain window type made before for the same lights, operation and frame section; else a new one, as ever.
    /// </summary>
    static Entity ReusedWindowType(ICommandContext ctx, JsonObject terms)
    {
        if (terms["reuse"] is not JsonValue rv || !rv.TryGetValue<bool>(out var reuse) || !reuse) return CreateWindowType(ctx, terms);
        var key = $"{(int)(Json.Number(terms["lights"]) ?? 1)}|{(string?)terms["operation"] ?? "tilt-turn-left"}|{terms["frameSection"]?.ToJsonString() ?? ""}";
        if (ctx.Model.OfClass(IfcClass.WindowType).FirstOrDefault(t => t.Str(SashKey) == key && JoinerySpec.From(t.Attrs["spec"]) != null) is { } found) return found;
        var made = CreateWindowType(ctx, terms);
        var attrs = made.CloneAttrs();
        attrs[SashKey] = key;
        ctx.Replace(made.With(attrs: attrs));
        return ctx.Model.Get(made.Id)!;
    }

    /// <summary>What a window type made for a cell by the cells dialog was made for (lights, operation, frame section), so it is found again.</summary>
    public const string SashKey = "curtainSash";

    /// <summary>The one-light curtain window type copied from a light of a window type (U3): its panel's operation and infill, its sash, glazing, louvres, profiles and frame.</summary>
    static Entity FromLight(ICommandContext ctx, JsonObject a)
    {
        var source = ctx.Model.Get((string?)a["typeId"] ?? "") is { Class: IfcClass.WindowType } t ? t : throw new CommandException("Which window type?");
        var spec = JoinerySpec.From(source.Attrs["spec"]) is { IsDoor: false } s ? s : throw new CommandException($"„{source.Name}” is not a window type with a configuration.");
        var (col, row) = ((int)(Json.Number(a["col"]) ?? 0), (int)(Json.Number(a["row"]) ?? 0));
        var panel = Joinery.Normalised(spec).FirstOrDefault(p => col >= p.Col && col < p.Col + p.ColSpan && row >= p.Row && row < p.Row + p.RowSpan)
            ?? throw new CommandException($"„{source.Name}” has no light at column {col + 1}, row {row + 1}.");
        var r = Joinery.PanelRect(spec, panel);
        var (width, height) = (r.X1 - r.X0 + 2 * spec.Frame.Width, r.Z1 - r.Z0 + 2 * spec.Frame.Width);
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"{source.Name}, light {col + 1}.{row + 1}";
        var light = spec with
        {
            Name = name, Width = width, Height = height, SillHeight = 0,
            Frame = spec.Frame with { Offset = 0 },
            Columns = [1], Rows = [1],
            Panels = [panel with { Col = 0, Row = 0, ColSpan = 1, RowSpan = 1 }],
            Mullions = null, Transoms = null, Meeting = null, Bay = null, Shape = null, Position = null,
            Board = new JoineryBoard(0, 0), Classification = null, Representations = null, Style = null,
        };
        var type = Openings.CreateType(ctx, NormalisedSpec(light));
        var attrs = type.CloneAttrs();
        attrs["curtainWindow"] = true;
        // Where it came from (Lapin_Intent's FromLight): a snapshot, not a link.
        attrs["fromLight"] = new JsonObject { ["typeId"] = source.Id, ["col"] = col, ["row"] = row };
        ctx.Replace(type.With(attrs: attrs));
        return ctx.Model.Get(type.Id)!;
    }

    /// <summary>The other hand's operation of a window's light (a fixed or a hung one is its own).</summary>
    static string Mirrored(string op) => op.EndsWith("-left", StringComparison.Ordinal) ? op[..^5] + "-right" : op.EndsWith("-right", StringComparison.Ordinal) ? op[..^6] + "-left" : op;

    /// <summary>
    /// A window type made for curtain walls (forum topic 380), from the joinery configurator's window as a door's is from its door: an
    /// aluminium frame, one light or two (the second the first's other hand), its operation a window's, no board or lintel; then edited
    /// in the configurator as any window type.
    /// </summary>
    static Entity CreateWindowType(ICommandContext ctx, JsonObject a)
    {
        var lights = (int)(Json.Number(a["lights"]) ?? 1);
        if (lights is not (1 or 2)) throw new CommandException("A curtain wall window has one light or two.");
        var operation = (string?)a["operation"] ?? "tilt-turn-left";
        if (!Joinery.WindowOperations.Contains(operation)) throw new CommandException($"A window's light opens {string.Join(", ", Joinery.WindowOperations)}.");
        var width = Json.Number(a["width"]) ?? (lights == 2 ? 1.6 : 1.0);
        var height = Json.Number(a["height"]) ?? 1.2;
        var (frame, sash, profile) = Joinery.ProfileSystems["aluminium"];
        string[] ops = lights == 2 ? [operation, Mirrored(operation)] : [operation];
        static string Mm(double v) => Lapin.Model.Numbers.Mm(v);
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"Curtain wall window {Mm(width)}×{Mm(height)}";
        var section = a["frameSection"] as JsonObject;
        var spec = JoinerySpec.DefaultWindow(name) with
        {
            Width = width, Height = height, SillHeight = 0,
            Frame = frame with { Offset = 0 }, Sash = sash, Profile = profile,
            Columns = [.. Enumerable.Repeat(1.0, lights)], Rows = [1],
            Panels = [.. ops.Select((op, i) => new JoineryPanel(i, 0, op))],
            FrameSection = section?.DeepClone() as JsonObject,
            Board = new JoineryBoard(0, 0),
            Colors = new JoineryColors("#3f3f46", "#9cc3e6", "#c8a27a"),
            IsExternal = true,
        };
        var type = Openings.CreateType(ctx, NormalisedSpec(spec));
        var attrs = type.CloneAttrs();
        attrs["curtainWindow"] = true;
        ctx.Replace(type.With(attrs: attrs));
        return ctx.Model.Get(type.Id)!;
    }

    /// <summary>A spec read back as it is kept (a profile's sizes become the frame's, as <see cref="JoinerySpec.From"/> does).</summary>
    static JoinerySpec NormalisedSpec(JoinerySpec s) => JoinerySpec.From(s.ToJson()) ?? s;

    // ------------------------------------------------------------ placement, deletion

    /// <summary>A curtain wall deleted takes its doors and windows with it.</summary>
    sealed class CurtainDeletion : IDeletion
    {
        public bool Delete(ICommandContext ctx, string id)
        {
            if (ctx.Model.Get(id) is not { Class: CurtainWalls.Class } w) return false;
            var doors = FillsOf(ctx.Model, w);
            if (doors.Count == 0) return false;
            foreach (var d in doors) ctx.Remove(d.Id);
            ctx.Remove(w.Id);
            return true;
        }
    }

    /// <summary>A curtain wall moved, turned or mirrored as the platform does it (its doors and windows follow from their cells); a copy takes them.</summary>
    sealed class CurtainWallPlacement : IElementPlacement
    {
        public bool Handles(Entity e) => e.Class == CurtainWalls.Class;

        public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving) => Placement.Own(ctx, ctx.Model.Get(e.Id) ?? e, t, moving);

        public string? Copy(ICommandContext ctx, Entity e, Placement2D t)
        {
            var id = Placement.DeepCopy(ctx, e, t);
            foreach (var d in FillsOf(ctx.Model, e)) CopyFill(ctx, d, id, d.Str(CellKey)!);
            return id;
        }
    }

    static string CopyFill(ICommandContext ctx, Entity d, string wallId, string key)
    {
        var m = ctx.Model;
        var type = m.RelatingOf(d.Id, IfcClass.RelDefinesByType);
        var mark = type != null && JoinerySpec.From(type.Attrs["spec"]) is { } spec ? spec.Mark : "";
        var attrs = d.CloneAttrs();
        attrs[CellKey] = key;
        var copy = new Entity(ctx.NewId(), d.Class, mark.Length > 0 ? $"{mark}{Numbering.Next(m.OfClass(d.Class))}" : d.Name, attrs, d.PredefinedType);
        ctx.Add(copy);
        if (type != null) ctx.Relate(IfcClass.RelDefinesByType, type.Id, copy.Id);
        if (Spatial.StoreyOf(m, wallId) is { } storey) Spatial.Contain(ctx, storey.Id, copy.Id);
        ctx.Relate(IfcClass.RelAggregates, wallId, copy.Id);
        return copy.Id;
    }

    /// <summary>
    /// A curtain wall door or window (forum topic 380) moved or copied on its own (as a door along its wall, report #82): it goes to the cell of its row the
    /// transformation takes its middle into; refused off the wall or where a door already is.
    /// </summary>
    sealed class CurtainDoorPlacement : IHostedPlacement
    {
        public bool Handles(IModelView m, Entity e) => WallOf(m, e) != null;

        public string? HostOf(IModelView m, Entity e) => WallOf(m, e)?.Id;

        public IReadOnlyList<string> Transform(ICommandContext ctx, IReadOnlyList<Entity> elements, Placement2D t, bool copy)
        {
            var made = new List<string>();
            var moves = new List<(Entity Door, string Key)>();
            foreach (var door in elements)
            {
                var s = SeatOf(ctx.Model, door) ?? throw new CommandException("That is not a curtain wall door or window.");
                if (s.Problem != null) throw new CommandException($"{door.Name}: {s.Problem}");
                var (spec, c, layout) = CurtainWalls.LayoutOf(ctx.Model, s.Wall);
                var to = t.Point(s.Frame.At(s.Placed.Along, 0, 0).Xy);
                var along = c.IsArc ? c.Project(to) : Openings.AlongOf(s.Wall, to);
                // The cell of its row there: the panel across that place at its cell's middle height (cells merged or added, decision 1175).
                var mid = (s.Cell.Z0 + s.Cell.Z1) / 2;
                var key = layout.Pieces.Where(p => p.Role == "panel" && p.Key.Split(':').Length == 3 && along >= layout.U[p.I0] - 1e-9 && along < layout.U[p.I1] + 1e-9 && mid >= p.Z0 - 1e-9 && mid <= p.Z1 + 1e-9)
                    .Select(p => p.Key).FirstOrDefault() ?? throw new CommandException($"{door.Name} would land off its curtain wall.");
                moves.Add((door, key));
            }
            foreach (var (door, key) in moves)
            {
                if (copy)
                {
                    var id = CopyFill(ctx, door, WallOf(ctx.Model, door)!.Id, key);
                    Check(ctx.Model, ctx.Model.Get(id)!);
                    made.Add(id);
                    continue;
                }
                var now = ctx.Model.Get(door.Id)!;
                var attrs = now.CloneAttrs();
                attrs[CellKey] = key;
                ctx.Replace(now.With(attrs: attrs));
            }
            if (!copy) foreach (var (door, _) in moves) Check(ctx.Model, ctx.Model.Get(door.Id)!);
            return made;
        }
    }
}
