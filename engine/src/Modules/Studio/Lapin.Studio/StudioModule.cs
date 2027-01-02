using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Studio (the old Lapin's, grown into a geometry editor: docs/plan-studio-editor.md):
/// solids from sketches drawn on a plan, a section, an elevation or a work
/// plane (any face picked in 3D), an extrusion (straight, symmetric, tapered,
/// or up to a face), a sweep along a path (twisted, scaled, rising into a
/// helix), a loft, a revolution, or a primitive placed with a click; each
/// rebuilt whenever its sketch changes, then the steps it was given done in
/// order (push/pull, chamfer, fillet, shell, slice, arrays, 3D placement:
/// <see cref="Features"/>); and live booleans between any elements
/// (IfcRelInterferesElements): a target less its tools, or united or
/// intersected with them (the tools then hidden, kept editable).
/// </summary>
public sealed partial class StudioModule : ILapinModule, IGeometryFilter
{
    public string Id => "studio";
    public string Name => "Studio";

    /// <summary>The classes a Studio solid can be (those no other module builds); others, the stair and the ramp among them since architecture builds them (decision 252), are written as a proxy with <c>exportAs</c>.</summary>
    public static readonly string[] Classes =
        [IfcClass.BuildingElementProxy, "IfcMember", "IfcPlate", "IfcCovering", "IfcRailing", "IfcChimney", "IfcFurnishingElement"];

    /// <summary>
    /// A Studio solid's type (shared by the solids that take it); exported as the type of the solid's IFC class (IfcMemberType, IfcSlabType…).
    /// It is the part of decision 517: one that carries a definition (<c>def</c>) is placed as parts (<see cref="Parts"/>); one without is
    /// the named type it always was, its solids keeping their own recipe.
    /// </summary>
    public const string TypeClass = "LapinSolidType";

    /// <summary>What a Studio solid can be, as the inspector offers it: its IFC class (written as itself, or as a proxy that exports as it) and that class's predefined types (IFC4).</summary>
    public static readonly (string Class, string Label, string[] Predefined)[] Offered =
    [
        (IfcClass.BuildingElementProxy, "Proxy (generic)", ["COMPLEX", "ELEMENT", "PARTIAL", "PROVISIONFORVOID", "PROVISIONFORSPACE"]),
        ("IfcMember", "Member", ["BRACE", "CHORD", "COLLAR", "MEMBER", "MULLION", "PLATE", "POST", "PURLIN", "RAFTER", "STRINGER", "STRUT", "STUD"]),
        ("IfcPlate", "Plate", ["CURTAIN_PANEL", "SHEET"]),
        ("IfcCovering", "Covering", ["CEILING", "FLOORING", "CLADDING", "ROOFING", "MOLDING", "SKIRTINGBOARD", "INSULATION", "MEMBRANE", "SLEEVING", "WRAPPING"]),
        ("IfcRailing", "Railing", ["HANDRAIL", "GUARDRAIL", "BALUSTRADE"]),
        ("IfcStair", "Stair", ["STRAIGHT_RUN_STAIR", "TWO_STRAIGHT_RUN_STAIR", "QUARTER_WINDING_STAIR", "QUARTER_TURN_STAIR", "HALF_WINDING_STAIR", "HALF_TURN_STAIR", "SPIRAL_STAIR", "CURVED_RUN_STAIR"]),
        ("IfcRamp", "Ramp", ["STRAIGHT_RUN_RAMP", "TWO_STRAIGHT_RUN_RAMP", "QUARTER_TURN_RAMP", "TWO_QUARTER_TURN_RAMP", "HALF_TURN_RAMP", "SPIRAL_RAMP"]),
        ("IfcChimney", "Chimney", []),
        ("IfcFurnishingElement", "Furniture", []),
        (IfcClass.Wall, "Wall", ["MOVABLE", "PARAPET", "PARTITIONING", "PLUMBINGWALL", "SHEAR", "SOLIDWALL", "STANDARD", "POLYGONAL", "ELEMENTEDWALL"]),
        (IfcClass.Slab, "Slab", ["FLOOR", "ROOF", "LANDING", "BASESLAB", "PAVING"]),
        (IfcClass.Column, "Column", ["COLUMN", "PILASTER"]),
        (IfcClass.Beam, "Beam", ["BEAM", "JOIST", "HOLLOWCORE", "LINTEL", "SPANDREL", "T_BEAM"]),
        (IfcClass.Roof, "Roof", ["FLAT_ROOF", "SHED_ROOF", "GABLE_ROOF", "HIP_ROOF", "MANSARD_ROOF", "DOME_ROOF", "FREEFORM"]),
        (IfcClass.Footing, "Footing", ["CAISSON_FOUNDATION", "FOOTING_BEAM", "PAD_FOOTING", "PILE_CAP", "STRIP_FOOTING"]),
        // A door or a window modelled freely, classed so for its export (docs/plan-bimify.md, decision 1193).
        (IfcClass.Door, "Door", ["DOOR", "GATE", "TRAPDOOR"]),
        (IfcClass.Window, "Window", ["WINDOW", "SKYLIGHT", "LIGHTDOME"]),
    ];

    /// <summary>The words EXTRUDE takes for a class, as in the old Lapin.</summary>
    public static readonly Dictionary<string, string> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PROXY"] = IfcClass.BuildingElementProxy, ["MEMBER"] = "IfcMember", ["PLATE"] = "IfcPlate", ["COVERING"] = "IfcCovering",
        ["RAILING"] = "IfcRailing", ["STAIR"] = "IfcStair", ["RAMP"] = "IfcRamp", ["CHIMNEY"] = "IfcChimney", ["FURNITURE"] = "IfcFurnishingElement",
        ["WALL"] = IfcClass.Wall, ["SLAB"] = IfcClass.Slab, ["FLOOR"] = IfcClass.Slab, ["COLUMN"] = IfcClass.Column, ["BEAM"] = IfcClass.Beam,
        ["ROOF"] = IfcClass.Roof, ["FOOTING"] = IfcClass.Footing, ["DOOR"] = IfcClass.Door, ["WINDOW"] = IfcClass.Window,
    };

    /// <summary>
    /// The operations a solid is made by: from a sketch (extrude, sweep, revolve, loft), without one (a primitive;
    /// a prism, a face pushed or pulled on an element Studio does not build; a body, an element's or a mesh file's
    /// triangles made into a Studio solid), or a part placed from its type's definition (<see cref="Parts"/>).
    /// </summary>
    public static readonly string[] Operations = ["extrude", "sweep", "revolve", "loft", "primitive", "prism", "body", "followMe", SubDOperation, Parts.Operation];

    public void Register(IModuleRegistry r)
    {
        foreach (var cls in Classes)
        {
            r.Class(new(cls, cls == IfcClass.BuildingElementProxy ? "Solid" : Offered.FirstOrDefault(o => o.Class == cls).Label ?? cls[3..],
            [
                // Its material (forum topic 60): a project material's id; none, its type's.
                new("material", "Material", "materialRef"),
                new("depth", "Depth", "length"),
                new("angle", "Angle (°)", "number", Min: -360, Max: 360),
                new("offset", "Offset from the sketch", "length"),
                new("place", "Profile on the path", "choice", Choices: Solids.Places),
                new("placeOffset", "Gap from the path", "length"),
                new("symmetric", "Both ways from the sketch", "bool"),
                new("taper", "Taper (°)", "number", Min: -89, Max: 89),
                new("twist", "Twist (°)", "number", Min: -3600, Max: 3600),
                new("scaleEnd", "Scale at the end", "number", Min: 0.01, Max: 100),
                new("rise", "Rise along the path", "length"),
                new("turns", "Turns (a rising ring)", "number", Min: 0.1, Max: 100),
                new("smooth", "Smooth through the profiles", "bool"),
                // A loft's profiles lined up by their length, or corner to corner as given (decision 4352).
                new("match", "Profiles matched (index: corner to corner)", "choice", Choices: Solids.Matches),
                // Follow Me's section kept upright all along its path (forum topic 381, decision 1177).
                new("upright", "Keep the profile upright", "bool"),
                // Where a Follow Me profile is taken to its path's start, and how it is turned, mirrored and moved there (forum topic 613).
                new(ProfileAtKey, "Profile at the path's start", "choice", Choices: ProfileAts),
                new(ProfileTurnKey, "Profile turned (°)", "number", Min: -360, Max: 360),
                new(ProfileMirrorKey, "Profile mirrored", "bool"),
                new(ProfileShiftXKey, "Profile moved across", "length"),
                new(ProfileShiftYKey, "Profile moved up", "length"),
                new("shape", "Primitive", "choice", Choices: Solids.Primitives, ReadOnly: true),
                new("width", "Width", "length", Min: 0),
                new("length", "Length", "length", Min: 0),
                new("radius", "Radius", "length", Min: 0),
                new("radius2", "Second radius", "length", Min: 0),
                new("rotation", "Rotation (°)", "number", Min: -360, Max: 360),
                // A SubD solid's (decision 780): its subdivisions at most.
                new("levels", "SubD levels (at most)", "number", Min: 1, Max: SubD.MaxLevels),
                new("cutPriority", "Cut priority", "number", Min: 0, Max: 100),
                // A placed part's (decision 4334): cut by the elements ranked over it (null: as its type, else the project, says).
                new(Parts.CutByOthersKey, "Cut by elements ranked over it", "bool"),
                new("exportAs", "Export as", "text"),
                // Rings, boxes and wall strips (Thick).
                new("thickness", "Thickness", "length", Min: 0.001),
                new("height", "Height (negative: away)", "length"),
                new("justify", "Thickness lies", "choice", Choices: Thick.Justifications),
                new("bottom", "Bottom", "bool"),
                new("bottomThickness", "Bottom thickness", "length", Min: 0.001),
                new("top", "Top", "bool"),
                new("topThickness", "Top thickness", "length", Min: 0.001),
            ], "#b9b2a6"));
            r.Geometry(cls, Geometry);
            // With a placed part's parameters marked as measures (R6), Lapin_PartQuantities.
            r.Quantities(cls, (e, g, m) => PartFields.Quantities(m, e) is { } measured ? [.. Quantities(e, g, m), measured] : Quantities(e, g, m));
            // Studio solids give way to the building's elements; furniture to everything.
            r.Cutter(cls, cls == "IfcFurnishingElement" ? 10 : 40, (e, m) => !IsVoid(e) && !IsOpenSurface(e) && Geometry(e, m, null)?.Parts is [{ } only] ? only.Solid : null);
        }
        // Its material: what its solids are made of when they name none of their own (forum topic 60).
        r.Class(new(TypeClass, "Solid type", [new("description", "Description", "text"), new("material", "Material", "materialRef"),
            new(Parts.CutByOthersKey, "Copies cut by elements ranked over them", "bool")], "#b9b2a6", Kind: "type"));
        // Parts (decision 517): a solid type carrying a definition, placed as Studio solids; the families of the user's own
        // (docs/plan-user-extensibility.md §5.6) are parts now, their commands shortcuts onto the parts' and saved ones upgraded.
        Parts.Register(r);
        // Light strings (the Christmas model's gap 3): copies of a part strung along a line, kept as arrays, with their cable.
        LightStrings.Register(r);
        // A placed part's published parameters as its fields (schedules, filters, formulas, tags), worked out on every ask (R6).
        PartFields.Register();
        Families.Register(r);
        PartMembers.Register(r);
        // A part in IFC (P3): its class's type with the body of its defaults as its map, its parameters in Lapin_PartParameters.
        var partIfc = new PartIfc();
        r.Service<IIfcTypeShapes>(partIfc);
        r.Service<IIfcElementSets>(partIfc);
        r.Service<IIfcExportKind>(partIfc);
        // Part types an extension brings in from another program's file (contract 1.5, decision 5015): Studio parts of fixed bodies.
        r.Service<IPartImports>(new ExtensionParts());
        // Sketch constraints (stage C0): kept per sketch, carried through the drafting commands that replace shapes.
        SketchConstraints.Register(r);
        OutlineSketches.Register(r);
        StairSketches.Register(r);
        // The wall profile and the section profile on the shared sketch canvas (audit S11 stage 2).
        ProfileBoards.Register(r);
        // Parts that follow a master sketch (plan-sketch-regions-parts R3), after the constraints have solved the master's lines.
        r.Command("partsFromRegions", "Parts from regions", PartSketches.PartsFromRegions);
        r.Command("unlinkPartMaster", "Unlink from master", PartSketches.UnlinkMaster);
        r.Command("repickPartRegions", "Re-pick regions", PartSketches.RepickRegions);
        r.Service<ICommandFollowUp>(new PartSketches.MasterFollow());
        r.Service<IProjectUpgrade>(new FamilyPartUpgrade());
        // After it: every part's bodies of formula corners drawn from sketches of its own (audit S6), as the part editor edits them.
        r.Service<IProjectUpgrade>(new PartSketchUpgrade());
        r.Service<IProjectUpgrade>(new PartEditorUpgrade());
        // A project saved before decision 4334 keeps its placed parts cut by the cut order, as it drew them.
        r.Service<IProjectUpgrade>(new PartCutsUpgrade());
        // Placed parts raised by an upright move step (an array climbing, decision 4496) put back on their z, copies of their shared body.
        r.Service<IProjectUpgrade>(new PartRiseUpgrade());
        // A box's walls with its bottom and top: an assembly (IfcElementAssembly) of separate elements, without a body of its own.
        r.Class(new(Boxes.AssemblyClass, "Assembly", [], "#b9b2a6"));
        // Domes and panelled shells (docs/plan-studio-domes.md, decision 1138): a configurator's element of members, nodes and panels.
        Domes.Register(r);
        r.Service<IGeometryFilter>(this);
        // Cutter bodies (decision 1233): their cuts written to IFC as openings voiding what they cut.
        r.Service<IIfcElementVoids>(new CutterVoids());
        Cutters.Register(r);
        // Boards (decision 1573, docs/plan-woodworking.md): grain and part type, the part list, the board facts STEP by property reads.
        StudioBoards.Register(r);
        // What its solids are exactly, for the IFC (advanced B-rep) and STEP exports (docs/plan-studio-freeform.md §9).
        r.Service<IIfcExactBodies>(new StudioExactBodies());
        r.Service<IProjectUpgrade>(new RampSolidUpgrade());
        // A project saved before decision 4354 keeps its lofts lined up by length, as it drew them.
        r.Service<IProjectUpgrade>(new LoftMatchUpgrade());
        r.Service<IElementPlacement>(new StudioPlacement());
        // Its voids (and a union's or an intersection's tools) go with what they work on, a group's member or one alone.
        var attached = new StudioAttached();
        r.Service<IAttachedElements>(attached);
        r.Service<ITransformFollowers>(attached);
        // A placed part's own axes for its drawings (decision 579).
        r.Service<IElementFrames>(new PartFrames());
        // Raised or lowered by a 3D move: a move step (docs/plan-3d-modelling.md).
        r.Service<IElementRise>(new StudioRise());
        r.Service<IStoreyShift>(new StudioStoreyShift());
        // Its solids cut in a drawing are filled white when their material gives no fill.
        r.Service<ICutFill>(new StudioCutFill());
        // An import's references made editable on request (the import's third way, docs/spec-ifc.md).
        r.Service<IReferenceEditor>(new ReferenceSolids());
        // File → Import STEP… (docs/plan-studio-parametric.md X2): a STEP file's solids as Studio body solids.
        StepImport.Register(r);
        r.Service<IElementUpdate>(new Boxes());
        r.Service<IDeletion>(new Boxes());
        // A solid drawn from a sketch on a plan goes with its sketch, when no other solid is made from it (forum topic 362, decision 1080).
        r.Service<IDeletionFollowers>(new StudioSketchDeletions());

        // One word, two stores (decision 3803): in the Parts editor (a profile on a part's sketch board, or a partId) a body of the
        // part; in the model a Studio solid, as before. A sweep along edges of other elements keeps them (pathRef).
        r.Command("extrude", "Extrude", (ctx, a) => InPart(ctx, a, "extrude") ?? Create(ctx, a, "extrude"));
        r.Command("sweep", "Sweep", (ctx, a) => InPart(ctx, a, "sweep") ?? EdgeSweep(ctx, a) ?? Create(ctx, a, "sweep"));
        r.Command("revolve", "Revolve", (ctx, a) => InPart(ctx, a, "revolve") ?? Create(ctx, a, "revolve"));
        r.Command("loft", "Loft", (ctx, a) => InPart(ctx, a, "loft") ?? Create(ctx, a, "loft"));
        // Thick solids from a drafted shape: {profileId, thickness, height, justify, class?; a box's bottom, top and their thicknesses}.
        r.Command("ring", "Ring", (ctx, a) => CreateThick(ctx, a, Thick.Ring));
        r.Command("box", "Box", (ctx, a) => CreateThick(ctx, a, Thick.Box));
        r.Command("wall", "Wall strip", (ctx, a) => CreateThick(ctx, a, Thick.Wall));
        r.Command("primitive", "Primitive", Primitive);
        // A free-form solid from another program (an Archicad morph, decision 985) made a Studio solid of the user's own.
        r.Service<IIfcRecognizer>(new ForeignSolids());
        // SubD solids (decision 780): a cage made smooth; IFC keeps the cage in Lapin_SubD.
        RegisterSubD(r);
        var subdIfc = new SubDIfc();
        r.Service<IIfcElementSets>(subdIfc);
        r.Service<IIfcExportFilter>(subdIfc);
        RegisterEdits(r);
        RegisterOnFace(r);
        // Dissociate and Re-host (decision 3802): drafts and solids let go of their plane, or hosted on another.
        RegisterHosting(r);
        RegisterSubPick(r);
        RegisterMoveSub(r);
        RegisterFollowMe(r);
        RegisterPaths3D(r);
        RegisterEdgePaths(r);
        // Save as part and Explode part (decision 3805, stage U7).
        RegisterSavePart(r);
        // 3D to BIM (decision 1193): free solids classed by their shape and made native where they fit.
        RegisterBimify(r);

        // A solid's class (and its predefined type) changed: written again under the new class, same id, same sketch, same type and booleans.
        r.Command("setClass", "Change class", (ctx, a) =>
        {
            foreach (var id in a["ids"] is JsonArray ? Args.Ids(a) : [(string?)a["id"] ?? ""])
                SetClass(ctx, Solid(ctx.Model, id), a.ContainsKey("class"), (string?)a["class"], a.ContainsKey("predefinedType"), (string?)a["predefinedType"]);
            return null;
        });

        // Solids given a type (an existing one, or a new one by name), or none.
        r.Command("setType", "Solid type", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            Entity? type = null;
            if ((string?)a["typeId"] is { } tid) type = Spatial.Require(ctx.Model, tid, TypeClass);
            else if (((string?)a["name"])?.Trim() is { Length: > 0 } name)
            {
                type = ctx.Model.OfClass(TypeClass).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
                if (type == null) { type = new Entity(ctx.NewId(), TypeClass, name, new JsonObject()); ctx.Add(type); }
            }
            foreach (var id in ids)
            {
                var solid = Solid(ctx.Model, id);
                // A placed part is made by its part: it takes another part (keeping the values that part has), never a plain type or none.
                if (Parts.IsInstance(solid))
                {
                    if (Parts.DefOf(type) == null) throw new CommandException($"„{solid.Name}” is a placed part: give it another part, one with a definition.");
                    var attrs = solid.CloneAttrs();
                    if (Parts.Kept(type!, attrs["values"] as JsonObject) is { } kept) attrs["values"] = kept; else attrs.Remove("values");
                    if (Parts.SizeOf(Parts.DefOf(type), solid.Str("size")) == null) attrs.Remove("size");
                    ctx.Replace(solid.With(attrs: attrs));
                }
                ctx.Unrelate(IfcClass.RelDefinesByType, id);
                if (type != null) ctx.Relate(IfcClass.RelDefinesByType, type.Id, id);
            }
            return type == null ? null : new JsonObject { ["id"] = type.Id };
        });

        r.Query("studio.classes", (_, _) => new JsonArray(Offered.Select(o => (JsonNode)new JsonObject
        {
            ["class"] = o.Class, ["label"] = o.Label, ["predefined"] = new JsonArray(o.Predefined.Select(p => (JsonNode)p).ToArray()),
        }).ToArray()));

        // ------------------------------------------------------------ booleans

        // The first is the target, the others its tools: subtract, union or intersect, live.
        r.Command("boolean", "Boolean", (ctx, a) =>
        {
            // Bodies of the part edited (`partId#part:Name`): the tools made Cut, Join or Intersect of the target (decision 3803).
            if (PartBoolean(ctx, a) is { } inPart) return inPart;
            var op = ((string?)a["op"])?.ToLowerInvariant() switch { "subtract" => "Subtract", "union" => "Union", "intersect" or "intersection" => "Intersection", var x => throw new CommandException($"„{x}” is not subtract, union or intersect.") };
            var target = ctx.Model.Get((string?)a["target"] ?? "") ?? throw new CommandException("Select the target first, then the elements to combine with it.");
            // Archicad's subtraction with upward or downward extrusion (GitHub #130, decision 1371): the tool taken as reaching up (or
            // down) past the target, so what lies over (or under) it is cut too; plain without.
            var extrude = (string?)a["extrude"] switch { null or "" or "none" => null, "up" => "up", "down" => "down", var x => throw new CommandException($"„{x}” is not up or down: a subtraction extrudes its tool upward or downward.") };
            if (extrude != null && op != "Subtract") throw new CommandException("Only a subtraction extrudes its tool upward or downward.");
            var tools = (a["tools"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().Where(t => t != target.Id).ToList() ?? [];
            if (tools.Count == 0) throw new CommandException("Select the target first, then the elements to combine with it.");
            var rels = Rels(ctx.Model).ToList();
            if (op != "Subtract" && rels.Any(x => x.Related.Contains(target.Id) && TypeOf(x) != "Subtract")) throw new CommandException("The target is already another element's operand.");
            var added = 0;
            foreach (var t in tools)
            {
                if (ctx.Model.Get(t) is not { } tool) throw Refusal.Gone(t);
                if (ctx.Model.Get(t) is null || Spatial.StoreyOf(ctx.Model, t) == null) throw new CommandException($"„{tool.Name}” is not an element.");
                if (op != "Subtract" && rels.Any(x => x.Related.Contains(t) && TypeOf(x) != "Subtract")) throw new CommandException($"„{tool.Name}” already takes part in a union or an intersection.");
                if (rels.Any(x => x.Relating == target.Id && x.Related.Contains(t)))
                {
                    if (op == "Subtract" && rels.FirstOrDefault(x => x.Relating == target.Id && x.Related.Contains(t) && TypeOf(x) == "Subtract") is { } was)
                    {
                        // Subtracted already: its extrusion changed to the one asked (one relation each, its id kept).
                        if ((string?)was.Attrs?["extrude"] == extrude) continue;
                        var wa = (JsonObject)(was.Attrs?.DeepClone() ?? new JsonObject());
                        if (extrude != null) wa["extrude"] = extrude; else wa.Remove("extrude");
                        ctx.RemoveRelation(was.Id);
                        ctx.AddRelation(was with { Attrs = wa });
                        added++;
                        continue;
                    }
                    throw new CommandException($"„{tool.Name}” already works on the target.");
                }
                if (rels.Any(x => x.Relating == t && x.Related.Contains(target.Id))) throw new CommandException($"„{tool.Name}” already works on the target.");
                var ra = new JsonObject { ["interferenceType"] = op, ["name"] = $"Lapin {op.ToLowerInvariant()}" };
                if (extrude != null) ra["extrude"] = extrude;
                ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelInterferesElements, target.Id, [t], ra));
                added++;
            }
            return new JsonObject { ["added"] = added };
        });

        // The operations the selected elements take part in (as target or tool) removed: each is whole again.
        r.Command("removeBoolean", "Remove operation", (ctx, a) =>
        {
            var ids = (a["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
            var gone = Rels(ctx.Model).Where(x => ids.Contains(x.Relating) || x.Related.Any(ids.Contains)).ToList();
            foreach (var x in gone) ctx.RemoveRelation(x.Id);
            return new JsonObject { ["removed"] = gone.Count };
        });

        // Apply operation (in-app report #374, decision 4221): a Studio solid's live booleans made its own body, as it is seen.
        r.Command("applyBoolean", "Apply operation", ApplyBoolean);

        // A union's or intersection's tools shown for editing, or hidden again.
        r.Command("operands", "Show operands", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Select a united or intersected element.");
            if (!Rels(ctx.Model).Any(x => x.Relating == e.Id && TypeOf(x) != "Subtract")) throw new CommandException("Select a united or intersected element: its operands are shown for editing, or hidden again.");
            var attrs = e.CloneAttrs();
            var show = a["show"] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : !(e.Attrs["showOperands"] is JsonValue sv && sv.TryGetValue<bool>(out var sb) && sb);
            if (show) attrs["showOperands"] = true; else attrs.Remove("showOperands");
            ctx.Replace(e.With(attrs: attrs));
            return new JsonObject { ["shown"] = show };
        });

        // What the properties card shows of a Studio solid: its operation, sketch and steps.
        r.Query("studio.feature", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { } e || e.Str("operation") is not { } op) return null;
            // A box's bottom or top: its box's sketch.
            var source = op == Thick.BoxSlab ? q.Model.Get(e.Str("box") ?? "") : e;
            var profile = q.Model.Get(source?.Str("profile") ?? "");
            var view = profile != null ? Views.Find(q.Model, profile.Str("viewId") ?? "") : null;
            var outline = profile != null ? Sketches.OutlineOf(q.Model, profile) : null;
            var holes = profile != null ? Sketches.HoleOutlines(q.Model, profile, ProfileIds(q.Model)) : [];
            var sketch = (outline?.Ids ?? (profile != null ? [profile.Id] : [])).Concat(new[] { e.Str("guide"), e.Str("endProfile"), e.Str("rail") }.OfType<string>())
                .Concat(holes.SelectMany(h => h.Ids)).Distinct().Select(x => (JsonNode)x).ToArray();
            var steps = new JsonArray();
            foreach (var f in (e.Attrs["features"] as JsonArray)?.OfType<JsonObject>() ?? [])
            {
                var step = (JsonObject)f.DeepClone();
                step["label"] = Features.Label(f);
                steps.Add((JsonNode)step);
            }
            var built = q.Geometry(e.Id);
            return new JsonObject
            {
                ["operation"] = op, ["view"] = view?.Name, ["viewId"] = view?.Id, ["viewKind"] = view?.Str("kind"), ["profile"] = profile?.Id, ["holes"] = holes.Count,
                ["sketch"] = new JsonArray(sketch),
                ["area"] = outline == null ? null : Math.Abs(Polygon2.SignedArea(outline.Loop)) - holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Loop))),
                ["guide"] = e.Str("guide") is { } g ? (q.Model.Get(g) is { } ge ? ge.Name : "missing") : null,
                ["upTo"] = e.Attrs["upTo"] is JsonObject ut && q.Model.Get((string?)ut["id"] ?? "") is { } target ? target.Name : e.Attrs["upTo"] is JsonObject ? "missing" : null,
                ["features"] = steps,
                ["volume"] = built?.Parts.Sum(pt => Measure.Volume(pt.Solid)),
                ["problems"] = built?.Diagnostics is { Count: > 0 } d ? new JsonArray(d.Select(x => (JsonNode)x).ToArray()) : null,
            };
        });
    }

    // ------------------------------------------------------------ solids

    static Entity Solid(IModelView m, string? id) =>
        m.Get(id ?? "") is { } e && e.Str("operation") != null ? e : throw new CommandException("Not a Studio solid.");

    /// <summary>
    /// A solid's class (and its predefined type) changed: written again under the new class, same id, same sketch, same type and
    /// booleans. A new class drops a predefined type it does not have, unless one is given. The solid as it is now.
    /// </summary>
    internal static Entity SetClass(ICommandContext ctx, Entity e, bool classGiven, string? classWord, bool predefinedGiven, string? predefined)
    {
        var (cls, exportAs) = classGiven ? ClassOf(classWord) : (e.Class, e.Str("exportAs"));
        var attrs = e.CloneAttrs();
        if (exportAs != null) attrs["exportAs"] = exportAs; else attrs.Remove("exportAs");
        var pre = predefinedGiven ? predefined?.Trim().ToUpperInvariant() is { Length: > 0 } p ? p : null
            : (exportAs ?? cls) == (e.Str("exportAs") ?? e.Class) ? e.PredefinedType : null;
        if (pre != null && !System.Text.RegularExpressions.Regex.IsMatch(pre, "^[A-Z0-9_]+$")) throw new CommandException($"„{pre}” is not a predefined type (capitals, digits and _).");
        var storey = Spatial.StoreyOf(ctx.Model, e.Id)?.Id;
        var keep = ctx.Model.Relations.Where(x => x.Touches(e.Id) && x.Class is IfcClass.RelInterferesElements or IfcClass.RelDefinesByType or IfcClass.RelAggregates or Groups.Rel).ToList();
        ctx.Remove(e.Id);
        var now = new Entity(e.Id, cls, e.Name, attrs, pre);
        ctx.Add(now);
        if (storey != null) Spatial.Contain(ctx, storey, e.Id);
        foreach (var x in keep)
        {
            // Its type, its assembly or part, and its groups (decision 1193: a group's member classed stays in it).
            if (x.Class is IfcClass.RelDefinesByType or IfcClass.RelAggregates or Groups.Rel) { if (x.Relating != e.Id && ctx.Model.Get(x.Relating) != null) ctx.Relate(x.Class, x.Relating, e.Id); continue; }
            if (ctx.Model.Get(x.Relating) != null && x.Related.All(r2 => ctx.Model.Get(r2) != null)) ctx.AddRelation(x with { Id = ctx.NewId() });
        }
        return now;
    }

    static (string Class, string? ExportAs) ClassOf(string? word)
    {
        if (string.IsNullOrWhiteSpace(word)) return (IfcClass.BuildingElementProxy, null);
        var cls = Words.TryGetValue(word.Trim(), out var c) ? c : word.Trim().StartsWith("Ifc", StringComparison.OrdinalIgnoreCase) ? word.Trim() : throw new CommandException($"„{word}” is not a class Studio knows.");
        var known = Classes.FirstOrDefault(x => string.Equals(x, cls, StringComparison.OrdinalIgnoreCase));
        return known != null ? (known, null) : (IfcClass.BuildingElementProxy, cls);
    }

    /// <summary>Every drafted shape a solid uses as a profile: its own, the one it ends with, a loft's.</summary>
    static HashSet<string> ProfileIds(IModelView m) =>
        Classes.SelectMany(m.OfClass).SelectMany(e => new[] { e.Str("profile"), e.Str("endProfile") }
            .Concat((e.Attrs["profiles"] as JsonArray)?.Select(x => (string?)x) ?? [])).OfType<string>().ToHashSet();

    static Entity ClosedDraft(IModelView m, string? id, string what)
    {
        var d = Drafts.Require(m, id, editable: false);
        if (Sketches.OutlineOf(m, d) is not { } outline) throw new CommandException($"The {what} must be closed: a closed polyline, a circle, or lines and arcs meeting end to end.");
        if (outline.Ids.Any(ProfileIds(m).Contains)) throw new CommandException($"That outline is a solid's profile already.");
        return d;
    }

    /// <summary>The plane a drafted shape lies on, for a new solid: an elevation drawn on for the first time takes a plane of its own here.</summary>
    static SketchPlane PlaneFor(ICommandContext ctx, Entity draft)
    {
        var view = Views.Find(ctx.Model, draft.Str("viewId") ?? "") ?? throw new CommandException("The sketch's view is gone.");
        if (view.Str("kind") == "elevation" && Views.ElevationPlane(view) == null) view = Views.FixElevationPlane(ctx, view);
        return Sketches.PlaneOf(ctx.Model, view, ctx.Services, Sketches.MidX(Drafts.ShapeOf(draft)))
            ?? throw new CommandException("Solids are sketched on a plan, a section, an elevation or a reference plane.");
    }

    static JsonNode? CreateThick(ICommandContext ctx, JsonObject a, string op)
    {
        var profile = Drafts.Require(ctx.Model, (string?)a["profileId"], editable: false);
        var shape = Drafts.ShapeOf(profile);
        if (Thick.ShapeProblem(op, shape) is { } bad) throw new CommandException(bad);
        if (ProfileIds(ctx.Model).Contains(profile.Id)) throw new CommandException("That shape is a solid's sketch already.");
        var thickness = Json.Number(a["thickness"]) ?? 0.2;
        var height = Json.Number(a["height"]) ?? 3;
        if (!(thickness > 0)) throw new CommandException("The thickness must be positive.");
        if (Math.Abs(height) < 1e-6) throw new CommandException("The solid needs a height (negative: away from you).");
        var justify = (string?)a["justify"] ?? Thick.DefaultJustify(op);
        if (Thick.JustifyProblem(op, justify) is { } jp) throw new CommandException(jp);
        if (Thick.Build(shape!, thickness, justify).Problem is { } problem) throw new CommandException(problem);
        var plane = PlaneFor(ctx, profile);
        var (cls, exportAs) = ClassOf((string?)a["class"] ?? "WALL");
        var attrs = new JsonObject { ["operation"] = op, ["profile"] = profile.Id, ["thickness"] = thickness, ["height"] = height, ["justify"] = justify };
        if (exportAs != null) attrs["exportAs"] = exportAs;
        if (Json.Number(a["offset"]) is { } off) attrs["offset"] = off;
        if (op == Thick.Box)
        {
            static bool B(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
            attrs["bottom"] = B(a["bottom"]);
            attrs["top"] = B(a["top"]);
            attrs["bottomThickness"] = Json.Number(a["bottomThickness"]) ?? thickness;
            attrs["topThickness"] = Json.Number(a["topThickness"]) ?? thickness;
            if ((bool)attrs["bottom"]! || (bool)attrs["top"]!) Boxes.CheckSlabs(height, attrs);
        }
        var word = op == Thick.Wall ? "Wall strip" : char.ToUpperInvariant(op[0]) + op[1..];
        var taken = ctx.Model.Entities.Where(x => x.Str("operation") == op).Select(x => x.Name).ToHashSet();
        var k = 1;
        while (taken.Contains($"{word} {k}")) k++;
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"{word} {k}";
        var e = new Entity(ctx.NewId(), cls, name, attrs);
        ctx.Add(e);
        var storey = (string?)a["storeyId"] ?? plane.StoreyId ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        Spatial.Contain(ctx, storey, e.Id);
        if (op == Thick.Box) Boxes.Reconcile(ctx, ctx.Model.Get(e.Id)!);
        var o = new JsonObject { ["id"] = e.Id };
        if (op == Thick.Box)
        {
            o["slabs"] = new JsonArray(Boxes.SlabsOf(ctx.Model, e.Id).Select(s => (JsonNode)s.Id).ToArray());
            if (Boxes.AssemblyOf(ctx.Model, e.Id) is { } asm) o["assembly"] = asm.Id;
        }
        return o;
    }

    /// <summary>The plane the solid's sketch lies on now, or why there is none.</summary>
    static (SketchPlane? Plane, string? Problem) PlaneOfSketch(IModelView m, IServices? services, Entity draft)
    {
        var view = Views.Find(m, draft.Str("viewId") ?? "");
        if (view == null) return (null, "The solid's sketch view is gone.");
        var plane = Sketches.PlaneOf(m, view, services, Sketches.MidX(Drafts.ShapeOf(draft)));
        return plane == null ? (null, view.Str("kind") == "elevation" ? "The elevation the solid is sketched on has no sketch plane: give it one (its Sketch plane depth)." : "The solid's sketch view lies on no plane.") : (plane, null);
    }

    /// <summary>A ring, box, wall strip or a box's bottom or top: the band of the shape, extruded along the plane's normal.</summary>
    static ElementGeometry? ThickGeometry(Entity e, IModelView m, IServices? services)
    {
        ElementGeometry Fail(string why) => new([], Diagnostics: [why]);
        var op = e.Str("operation")!;
        var owner = op == Thick.BoxSlab ? m.Get(e.Str("box") ?? "") : e;
        if (owner == null) return Fail("The box this bottom or top belongs to is gone.");
        if (m.Get(owner.Str("profile") ?? "") is not { } profile || Drafts.ShapeOf(profile) is not { } shape) return Fail("The solid's sketch is gone: draw its shape again.");
        if (Thick.ShapeProblem(owner.Str("operation")!, shape) is { } bad) return Fail(bad);
        var (plane, problem) = PlaneOfSketch(m, services, profile);
        if (plane == null) return Fail(problem!);
        var t = owner.NumOrNull("thickness") ?? 0.2;
        var h = owner.NumOrNull("height") ?? 3;
        var band = Thick.Build(shape, t, owner.Str("justify") ?? Thick.DefaultJustify(owner.Str("operation")!));
        if (band.Problem != null) return Fail(band.Problem);
        var shift = plane.Normal * owner.Num("offset");
        List<Vec3> W(IReadOnlyList<Vec2> l, double up = 0) => l.Select(p => plane.World(p) + shift + plane.Normal * up).ToList();
        Solid? solid;
        IReadOnlyList<Vec2> outline;
        IReadOnlyList<IReadOnlyList<Vec2>> holes;
        if (op == Thick.BoxSlab)
        {
            if (band.Inner == null) return Fail("The box has no inside for a bottom or top.");
            var bottom = e.Str("side") != "top";
            var st = owner.NumOrNull(bottom ? "bottomThickness" : "topThickness") ?? t;
            var sign = Math.Sign(h);
            if (!(st > 0) || st >= Math.Abs(h)) return Fail($"The {(bottom ? "bottom" : "top")} ({st:0.###} m) is as thick as the box is high.");
            solid = Solids.Extrude(W(band.Inner, bottom ? 0 : h - sign * st), [], plane.Normal * (sign * st));
            (outline, holes) = (band.Inner, []);
        }
        else
        {
            solid = Solids.Extrude(W(band.Outer), band.Holes.Select(x => (IReadOnlyList<Vec3>)W(x)).ToList(), plane.Normal * h);
            (outline, holes) = (band.Outer, band.Holes);
        }
        if (solid == null) return Fail("The solid could not be built from its sketch.");
        var plan = new List<PlanItem>();
        if (Math.Abs(plane.Normal.Z) > 0.999)
        {
            plan.Add(new PlanItem("outline", true, outline));
            plan.AddRange(holes.Select(x => new PlanItem("outline", true, x)));
        }
        else if (Polygon2.ConvexHull(solid.Vertices.Select(v => new Vec2(v.X, v.Y))) is { Length: >= 3 } hull) plan.Add(new PlanItem("outline", true, hull));
        var material = MaterialOf(e, m);
        var parts = new List<GeometryPart> { new(e.Name, material != null ? Materials.ColorOf(m, material) : "#b9b2a6", solid, material, "body") };
        var problems = new List<string>();
        parts = CutPriorities.Apply(e, m, services, parts, problems);
        return new ElementGeometry(parts, plan, plan.SelectMany(p => p.Points).ToList(), problems.Count > 0 ? problems : null);
    }

    /// <summary>
    /// A solid measured as the class it is written as: always its volume and
    /// surface; a member, beam or column its length (along its path, or its
    /// depth) and section; a slab, plate or covering its area and thickness;
    /// a wall its length, height and width; a railing its length.
    /// </summary>
    static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        if (g == null || g.Parts.Count == 0) yield break;
        var cls = e.Str("exportAs") ?? e.Class;
        // An open SubD surface holds no volume: its area only.
        if (IsOpenSurface(e))
        {
            yield return new QuantitySet($"Qto_{(cls.StartsWith("Ifc") ? cls[3..] : cls)}BaseQuantities", [new("GrossSurfaceArea", g.Parts.Sum(p => Measure.SurfaceArea(p.Solid)), "AREA", "Surface area")]);
            yield break;
        }
        var volume = g.Parts.Sum(p => Measure.Volume(p.Solid));
        var list = new List<Quantity>
        {
            new("NetVolume", volume, "VOLUME", "Net volume"),
            new("GrossSurfaceArea", g.Parts.Sum(p => Measure.SurfaceArea(p.Solid)), "AREA", "Surface area"),
        };
        var (section, along, width, height) = Measure2(e, m);
        switch (cls)
        {
            case "IfcMember" or IfcClass.Beam or IfcClass.Column or IfcClass.Footing:
                if (along > 0) list.Add(new("Length", along, "LENGTH", "Length"));
                if (section > 0) list.Add(new("CrossSectionArea", section, "AREA", "Section area"));
                break;
            case IfcClass.Slab or "IfcPlate" or "IfcCovering" or IfcClass.Roof:
            {
                var thick = e.Str("operation") switch
                {
                    "extrude" => Math.Abs(e.Num("depth")),
                    Thick.BoxSlab => SlabThickness(e, m),
                    _ => height,
                };
                if (thick > 0) list.Add(new("Width", thick, "LENGTH", "Thickness"));
                if (thick > 0) list.Add(new("NetArea", volume / thick, "AREA", "Area"));
                break;
            }
            case IfcClass.Wall:
                if (along > 0) list.Add(new("Length", along, "LENGTH", "Length"));
                if (height > 0) list.Add(new("Height", height, "LENGTH", "Height"));
                if (width > 0) list.Add(new("Width", width, "LENGTH", "Width"));
                break;
            case "IfcRailing":
                if (along > 0) list.Add(new("Length", along, "LENGTH", "Length"));
                break;
        }
        yield return new QuantitySet($"Qto_{(cls.StartsWith("Ifc") ? cls[3..] : cls)}BaseQuantities", list);
    }

    /// <summary>A solid's section area, its run (path length, or extrusion depth), and its profile's width and height.</summary>
    /// <summary>A box's bottom or top: how thick its box says it is.</summary>
    static double SlabThickness(Entity e, IModelView m) =>
        m.Get(e.Str("box") ?? "") is { } box ? box.NumOrNull(e.Str("side") == "top" ? "topThickness" : "bottomThickness") ?? box.NumOrNull("thickness") ?? 0.2 : 0;

    static (double Section, double Along, double Width, double Height) Measure2(Entity e, IModelView m)
    {
        // A ring, box or wall strip: along its middle line, its thickness wide, its height high, its band the section.
        if (Thick.Is(e.Str("operation")))
        {
            if (m.Get(e.Str("profile") ?? "") is not { } d || Drafts.ShapeOf(d) is not { } s) return (0, 0, 0, 0);
            var t = e.NumOrNull("thickness") ?? 0.2;
            var band = Thick.Build(s, t, e.Str("justify") ?? Thick.DefaultJustify(e.Str("operation")!));
            return band.Problem != null ? (0, 0, 0, 0) : (t * Math.Abs(e.NumOrNull("height") ?? 3), band.Length, t, Math.Abs(e.NumOrNull("height") ?? 3));
        }
        if (e.Str("operation") == Thick.BoxSlab) return (0, 0, 0, SlabThickness(e, m));
        var profile = m.Get(e.Str("profile") ?? "");
        if (e.Str("operation") == "primitive")
            return (0, e.Num("height"), Math.Max(e.Num("width"), 2 * e.Num("radius")), e.Num("height"));
        // A thickened SubD surface: its thickness is what a slab or a covering is thick.
        if (e.Str("operation") == SubDOperation) return (0, 0, 0, e.Num("thickness"));
        var outer = profile != null ? Sketches.OutlineOf(m, profile)?.Loop : null;
        if (outer == null) return (0, 0, 0, 0);
        var holes = Sketches.Holes(m, profile!, ProfileIds(m));
        var section = Math.Abs(Polygon2.SignedArea(outer)) - holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Loop)));
        var (w, h) = (outer.Max(p => p.X) - outer.Min(p => p.X), outer.Max(p => p.Y) - outer.Min(p => p.Y));
        var along = e.Str("operation") switch
        {
            "extrude" => Math.Abs(e.Num("depth")),
            "sweep" when m.Get(e.Str("guide") ?? "") is { } gd && Drafts.ShapeOf(gd) is { } gs => Geo.Polylines(gs)[0] is var pl ? pl.Zip(pl.Skip(1), (p, q) => (q - p).Length).Sum() : 0,
            _ => 0,
        };
        return (section, along, w, h);
    }

    // ------------------------------------------------------------ live booleans

    static IEnumerable<Relation> Rels(IModelView m) => m.Relations.Where(x => x.Class == IfcClass.RelInterferesElements);

    /// <summary>
    /// Apply operation (in-app report #374, decision 4221): each selected Studio solid's live booleans (what is subtracted from it,
    /// united or intersected with it) made its own body as the views show it, a solid of its body (the operation <c>body</c>, as Make
    /// Studio solid makes), with its id, name, class, material and relationships; the operations go. A plain solid that cut it
    /// stays the user's own; what was only for it (a void, a union's or an intersection's tool, the sketch it was made from) goes
    /// with them. Where it was itself another's tool it still is. A native element (a wall) keeps its operations live: it stays
    /// what it is. One undo step.
    /// </summary>
    /// <summary>What a solid is built from (its sketch, sizes and options), which a solid of its body no longer reads.</summary>
    static readonly string[] BuiltFrom = ["profile", "guide", "rail", "profiles", "endProfile", "depth", "offset", "symmetric", "symmetry", "taper", "twist", "scaleEnd", "rise", "turns", "twistAbout", "twistSteps", "upTo", "angle",
        "shape", "width", "length", "height", "radius", "radius2", "levels", "cage", "smooth", "match", "thickness", "justify", "bottom", "bottomThickness", "top", "topThickness",
        "side", "upright", "hidePath", "place", "placeOffset", "host", "void", "showOperands",
        // Where a solid drawn off the plan was put (its body is baked where it stands), a Follow Me's profile placing, its library
        // profile, its path's edges (decision 4478's Make plain body: none of it is read by a body).
        "placed", ProfileAtKey, ProfileTurnKey, ProfileMirrorKey, ProfileShiftXKey, ProfileShiftYKey, LibraryKey, PathRefKey];

    static JsonObject Unbuilt(Entity e)
    {
        var attrs = e.CloneAttrs();
        foreach (var k in BuiltFrom) attrs.Remove(k);
        return attrs;
    }

    static JsonNode? ApplyBoolean(ICommandContext ctx, JsonObject a)
    {
        var ids = Args.Ids(a).Distinct().ToList();
        if (ids.Count == 0) throw new CommandException("Select the solid that is cut, united or intersected.");
        var applied = new JsonArray();
        foreach (var id in ids)
        {
            var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id);
            var mine = Rels(ctx.Model).Where(x => x.Relating == e.Id).ToList();
            if (mine.Count == 0) throw new CommandException($"„{e.Name}” has no operation to apply: select the solid that is cut, united or intersected.");
            if (e.Str("operation") == null || !Classes.Contains(e.Class))
                throw new CommandException($"„{e.Name}” keeps its operations live: it stays what it is (Remove operation gives it back whole).");
            if (IsVoid(e)) throw new CommandException($"„{e.Name}” only cuts: there is nothing of it to keep.");
            if (Parts.IsInstance(e)) throw new CommandException($"„{e.Name}” is a placed part: it keeps its parameters, and its operations stay live.");
            var parts = ctx.Query.Geometry(e.Id)?.Parts ?? [];
            if (parts.Count == 0 || parts.All(p => p.Solid.Faces.Length == 0)) throw new CommandException($"Nothing is left of „{e.Name}” to keep.");
            // What was there only for it: a void, a union's or an intersection's tool, that works on nothing else.
            var consumed = mine.SelectMany(x => x.Related.Where(t => TypeOf(x) != "Subtract" || ctx.Model.Get(t) is { } te && IsVoid(te))).Distinct()
                .Where(t => Rels(ctx.Model).Where(x => x.Related.Contains(t) || x.Relating == t).All(x => x.Relating == e.Id)).ToList();
            // Where it is a tool of another, it stays one.
            var asTool = Rels(ctx.Model).Where(x => x.Relating != e.Id && x.Related.Contains(e.Id)).ToList();
            var sketch = StudioPlacement.FromSketch(e) ? StudioPlacement.SketchIds(ctx.Model, e).ToList() : [];
            foreach (var x in mine) ctx.RemoveRelation(x.Id);
            foreach (var x in asTool) ctx.RemoveRelation(x.Id);
            var kept = MakeSolid(ctx, e.With(attrs: Unbuilt(e)), parts, keep: false);
            foreach (var x in asTool) if (ctx.Model.Get(x.Relating) != null) ctx.AddRelation(x with { Id = ctx.NewId() });
            foreach (var t in consumed)
            {
                if (ctx.Model.Get(t) is not { } te) continue;
                var theirs = StudioPlacement.FromSketch(te) ? StudioPlacement.SketchIds(ctx.Model, te).ToList() : [];
                ctx.Remove(t);
                sketch.AddRange(theirs);
            }
            // The sketch it was made from, when no other solid is made from it: it would show again on its view.
            var used = Classes.SelectMany(ctx.Model.OfClass).Where(StudioPlacement.FromSketch).SelectMany(x => StudioPlacement.SketchIds(ctx.Model, x)).ToHashSet();
            foreach (var d in sketch.Distinct()) if (!used.Contains(d) && ctx.Model.Get(d) is { Class: IfcClass.Annotation }) ctx.Remove(d);
            applied.Add((JsonNode)kept);
        }
        return new JsonObject { ["ids"] = applied };
    }
    static string TypeOf(Relation r) => (string?)r.Attrs?["interferenceType"] ?? "Subtract";

    /// <summary>A Studio solid that only cuts (an extrusion made to cut, a face pushed into an element): never drawn itself.</summary>
    /// <summary>
    /// A Studio solid's material (forum topic 60): its own (<c>material</c>, a project material's id), else its solid type's
    /// default; worked out on every ask, never copied onto the solid. Null when neither names a material of the project.
    /// </summary>
    public static string? MaterialOf(Entity e, IModelView m) =>
        OwnMaterial(m, e) ?? (m.RelatingOf(e.Id, IfcClass.RelDefinesByType) is { Class: TypeClass } type ? OwnMaterial(m, type) : null);

    /// <summary>
    /// The material an entity names itself: a project material's id; a name, the project's material of that name (else the name,
    /// as before: a drawing guesses its look from it).
    /// </summary>
    internal static string? OwnMaterial(IModelView m, Entity e) => e.Str("material") is { Length: > 0 } mat
        ? m.Get(mat) is { Class: IfcClass.Material } ? mat : Materials.Find(m, mat)?.Id ?? mat
        : null;

    public static bool IsVoid(Entity e) => e.Str("operation") != null && e.Attrs["void"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public ElementGeometry? Apply(Entity e, ElementGeometry g, IModelView m, IServices services)
    {
        // What the assembly's cutters take away (decision 1233), then the live booleans on what is left.
        // A native element its group's cutter names (a wall, a floor…) is cut the same way (decision 4190).
        var cut = e.Str("operation") != null || Cutters.Native(e) ? Cutters.Apply(e, g, m, services) : null;
        return Booleans(e, cut ?? g, m, services) ?? cut;
    }

    ElementGeometry? Booleans(Entity e, ElementGeometry g, IModelView m, IServices services)
    {
        if (e.Class == IfcClass.Annotation) return g.Lines is { Count: > 0 } && (ConsumedOnFace(e, m) || ConsumedOnPlan(e, m) || Flag(e.Attrs[HiddenKey])) ? g with { Lines = [] } : null;
        var rels = m.RelationsOf(e.Id).Where(x => x.Class == IfcClass.RelInterferesElements).ToList();
        if (IsVoid(e)) return g with { Parts = [], Plan = null };
        if (rels.Count == 0) return null;
        // A union's or intersection's tool is drawn inside its target, unless the target shows its operands.
        var asTool = rels.FirstOrDefault(x => x.Related.Contains(e.Id) && TypeOf(x) != "Subtract");
        if (asTool != null && m.Get(asTool.Relating) is { } owner && !(owner.Attrs["showOperands"] is JsonValue sv && sv.TryGetValue<bool>(out var show) && show))
            return g with { Parts = [], Plan = null };
        var mine = rels.Where(x => x.Relating == e.Id).ToList();
        if (mine.Count == 0 || g.Parts.Count == 0) return null;
        if (services.Get<ISolidBooleans>() is not { } booleans) return g with { Diagnostics = [.. g.Diagnostics ?? [], "Booleans need the boolean library (manifold), missing here."] };
        var producers = services.Get<IGeometryProducers>();
        List<Solid> ToolSolids(Relation x) => x.Related.Select(m.Get).OfType<Entity>()
            .SelectMany(t => producers?.Geometry(t.Class)?.Invoke(t, m, services)?.Parts.Select(p => p.Solid) ?? []).ToList();
        var parts = g.Parts.ToList();
        var problems = new List<string>();
        foreach (var x in mine.OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            var tools = ToolSolids(x);
            if (tools.Count == 0) continue;
            try
            {
                switch (TypeOf(x))
                {
                    case "Union":
                    {
                        // A tool only touching its target (a face on a face) is sunk into it a hair, so the two share volume.
                        var sunk = tools.Select(t => parts.Aggregate(t, (acc, p) => Flush.Sunk(acc, p.Solid))).ToList();
                        var u = booleans.Union([.. parts.Select(p => p.Solid), .. sunk], "studio");
                        if (u != null) parts = [parts[0] with { Solid = u, Key = "body" }];
                        break;
                    }
                    case "Intersection":
                    {
                        var self = parts.Count == 1 ? parts[0].Solid : booleans.Union(parts.Select(p => p.Solid).ToList(), "studio");
                        var other = tools.Count == 1 ? tools[0] : booleans.Union(tools, "studio");
                        if (self != null && other != null) other = Flush.Proud(other, self);
                        var i = self != null && other != null ? booleans.Intersection(self, other, "studio") : null;
                        parts = i != null ? [parts[0] with { Solid = i, Key = "body" }] : [];
                        break;
                    }
                    default:
                    {
                        // Extruded upward or downward (decision 1371): each tool swept past the target's top (or bottom).
                        if ((string?)x.Attrs?["extrude"] is "up" or "down" && parts.Count > 0)
                        {
                            var up = (string?)x.Attrs?["extrude"] == "up";
                            var zs = parts.SelectMany(p => p.Solid.Vertices).Select(v => v.Z).ToList();
                            var limit = up ? zs.Max() + 1 : zs.Min() - 1;
                            tools = [.. tools.Select(t => SolidSweep.Vertical(t, limit, booleans) ?? t)];
                        }
                        // The tools' faces lying on the target's moved out a hair, so no sliver of a face is left (decision 518).
                        parts = parts.Select(p => booleans.Difference(p.Solid, tools.Select(t => Flush.Proud(t, p.Solid)).ToList(), p.Solid.Tag) is { } d ? p with { Solid = d } : null).OfType<GeometryPart>().ToList();
                        break;
                    }
                }
            }
            catch (InvalidOperationException ex) { problems.Add($"The boolean could not be done: {ex.Message}"); }
        }
        return g with { Parts = parts, Diagnostics = problems.Count > 0 ? [.. g.Diagnostics ?? [], .. problems] : g.Diagnostics };
    }
}

/// <summary>
/// A Studio solid an older Lapin classed IfcRamp, from before architecture built ramps (decision 252): a proxy
/// that exports as IfcRamp, as a solid classed a stair always was.
/// </summary>
public sealed class RampSolidUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        if (!entities.Any(IsRampSolid)) return (entities, relations);
        return (entities.Select(e =>
        {
            if (!IsRampSolid(e)) return e;
            var attrs = e.CloneAttrs();
            attrs["exportAs"] = IfcClass.Ramp;
            return new Entity(e.Id, IfcClass.BuildingElementProxy, e.Name, attrs, e.PredefinedType);
        }).ToList(), relations);
    }

    static bool IsRampSolid(Entity e) => e.Class == IfcClass.Ramp && e.Str("operation") != null;
}
