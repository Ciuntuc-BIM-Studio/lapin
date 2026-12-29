using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

// What the engine sends the interface. The shapes match the BubbleBIM Pro
// protocol (ui/src/platform/types.ts there), so the same client reads both:
// an entity travels as a node, its IFC class as the node's type.

/// <summary>An entity as the interface sees it.</summary>
public sealed record NodeDto(string Id, string Type, string Name, string? ParentId, double Px, double Py, JsonObject Props, bool Editable, string? Module, string? StoreyId);

/// <summary>Unused by Lapin (its relationships travel as <see cref="RelationDto"/>); kept for the protocol's shape.</summary>
public sealed record EdgeDto(string Id, string From, string To, string Type, int FromGrip, int ToGrip);

/// <summary>An IFC relationship: one relating entity, the entities it relates.</summary>
public sealed record RelationDto(string Id, string Class, string Relating, IReadOnlyList<string> Related);

/// <summary>A plan item for the interface: its kind, points (x, y, …), text; the levels of detail it is drawn at when not all (<see cref="PlanDetail"/>) and its dash pattern when it has one of its own;
/// a layered element's cut piece, its layer's subcategory (<see cref="PlanItem.Sub"/>); sized on paper, its anchor and scale [x, y, n] (<see cref="PlanItem.Paper"/>).</summary>
public sealed record PlanItemDto(string Kind, bool Closed, double[] Points, string? Text = null, int? MinDetail = null, int? MaxDetail = null, string? Pattern = null, string? Sub = null, double[]? Paper = null, int[]? Lods = null);

/// <summary>
/// One part of an element's render. <see cref="HiddenBy"/>: the layers modes of a 3D view
/// (docs/view-styles.md) that leave it out, noFinishes and/or core (a wall's plaster: both;
/// its insulation: core); null when every mode shows it. Every part is a closed solid of its own,
/// so what is kept stays closed.
/// <para><see cref="Lods"/>: coarser copies for the screen (docs/plan-display-precision.md), finest first, each with the
/// most it strays from the part (m); the interface draws one when that is under a pixel or so. Only a part of many triangles has them.</para>
/// <para><see cref="Key"/>: the part's key (a layered element's <c>layer:&lt;n&gt;</c>), so a look may show one layer and not another (the 4D simulation).</para>
/// <para><see cref="Soft"/>: its soft edges, the seams between a curve's flats (<see cref="Lapin.Geometry.Silhouettes.Soft"/>), 12 floats a
/// segment (A, B, both faces' normals): the 3D view draws one where its faces turn differently from the camera, the surface's
/// outline (decision 1773); null when it has none.</para>
/// <para><see cref="Grain"/>: a board's grain [x, y, z] in the part's coordinates when one is set (decision 1573): its texture is laid along it.</para>
/// <para><see cref="Of"/>: a part that is another one's render placed (a free bar set's copies, bars of one shape in other sets: decision
/// 3472), sent as that render's mesh (<see cref="Diff.Meshes"/>, once) and a placement, its own arrays empty; null for a part drawn
/// from its own arrays. Its name, colour, material, layers modes, key and grain are its own.</para>
/// <para><see cref="Uv"/>: its texture coordinates, metres (u v a vertex: a texture of w × h metres divides them), when its mapping is not
/// today's box (a material's flat, cylinder or sphere projection, an element's or a wall layer's own origin or rotation: GitHub #265,
/// #266, decision 3935), worked out by <see cref="Lapin.Geometry.TextureProjection"/> as the mesh exports work them out; null: the
/// interface lays the box as it always did. Such a part has no coarser copies (they would need coordinates of their own).</para>
/// </summary>
public sealed record RenderPart(string Name, string Color, float[] Positions, float[] Normals, int[] Indices, float[] Edges, string? Material = null, string[]? HiddenBy = null, IReadOnlyList<RenderLod>? Lods = null, string? Key = null, double[]? Grain = null, float[]? Soft = null, PartRef? Of = null)
{
    /// <summary>Its texture coordinates in metres when its mapping is not the box (see the record's remarks); null otherwise.</summary>
    public float[]? Uv { get; init; }

    /// <summary>
    /// The part with its texture mapping, when it has one of its own (<see cref="TextureMaps.Map"/>): its mesh with the seam's
    /// vertices again and its coordinates, no coarser copies; else as it is.
    /// </summary>
    public RenderPart Mapped(IModelView m, Entity? element, Lapin.Geometry.TriMesh mesh)
    {
        if (TextureMaps.Map(m, element, Material, Key, mesh) is not { } uv) return this;
        return this with { Positions = uv.Positions, Normals = uv.Normals, Indices = uv.Indices, Lods = null, Uv = uv.Uv };
    }

    /// <summary>A part's grain as it travels: three numbers, or null when none is set.</summary>
    public static double[]? GrainOf(GeometryPart p) => p.Grain is { } g ? [Math.Round(g.X, 6), Math.Round(g.Y, 6), Math.Round(g.Z, 6)] : null;

    /// <summary>
    /// The part with arrays of its own: a part sent as another's render placed (<see cref="Of"/>) is that render's part placed by its
    /// matrix (what the interface draws: tests, tools); any other as it is. Null when <paramref name="meshes"/> lacks its mesh.
    /// </summary>
    public RenderPart? Placed(Func<string, SharedMesh?> meshes)
    {
        if (Of is not { } of) return this;
        if (meshes(of.Mesh) is not { } mesh || of.Part < 0 || of.Part >= mesh.Parts.Count) return null;
        var m = of.Matrix;
        var src = mesh.Parts[of.Part];
        var placed = Lapin.Platform.Session.TurnedPart(src, new(m[0], m[1], m[2]), new(m[3], m[4], m[5]), new(m[6], m[7], m[8]), new(m[9], m[10], m[11]));
        return placed with { Name = Name, Color = Color, Material = Material, HiddenBy = HiddenBy, Key = Key, Grain = Grain, Of = null };
    }
}

/// <summary>
/// A part drawn as a part of a shared mesh placed (<see cref="RenderPart.Of"/>, decision 3472): <see cref="Mesh"/> the mesh's id (in
/// <see cref="Diff.Meshes"/>), <see cref="Part"/> its part, <see cref="Matrix"/> 12 numbers as <see cref="RenderInstance.Matrix"/>'s (the
/// images of X, Y, Z and the origin): a move, or a turn and a move.
/// </summary>
public sealed record PartRef(string Mesh, int Part, float[] Matrix)
{
    /// <summary>The mesh itself, for the diff that sends it first (the engine's own: never on the wire).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public SharedMesh? Source { get; init; }
}

/// <summary>
/// A coarser copy of a part (<see cref="Lapin.Geometry.MeshSimplify"/>): its triangles as three corners each (no normals or indices:
/// shaded flat), its edges, the most it strays (m). No edges: the copy draws the part's own (<see cref="RenderPart.Edges"/>, as the
/// seams left them) and its silhouettes, which the copy holds to within its error (GitHub #201, in-app report #254, decision 2150).
/// </summary>
public sealed record RenderLod(float Error, float[] Positions, float[] Normals, int[] Indices, float[] Edges)
{
    /// <summary>
    /// The part's coarser copies; with <paramref name="keepEdges"/> each draws the part's own edges (<see cref="GeometryPart.LodKeepsEdges"/>,
    /// a model solid's: <see cref="KeepsEdges"/>), sent once with the part, not with each copy.
    /// </summary>
    public static IReadOnlyList<RenderLod>? Of(Lapin.Geometry.TriMesh m, bool keepEdges = false) =>
        Lapin.Geometry.MeshSimplify.Levels(m)?.Select(l => new RenderLod(l.Error, l.Mesh.Positions, l.Mesh.Normals, l.Mesh.Indices, keepEdges ? [] : l.Mesh.Edges)).ToList();

    /// <summary>
    /// Whether a part's coarser copies draw its own edges: a terrain's (<see cref="GeometryPart.LodKeepsEdges"/>) and every model solid's
    /// (GitHub #201, decision 2150). A copy's own folds past 40° drew a curved wall's flats as lines once the view was far enough
    /// (the facets "artifacts" zoomed out), and the joint the seams hide (<see cref="Lapin.Geometry.Seams"/>) came back, the outline
    /// gone, whenever a copy was drawn: the wall raised a little nearer the camera's threshold showed it. A body read as triangles
    /// (an IFC reference's) keeps its copies' lighter edges.
    /// </summary>
    public static bool KeepsEdges(GeometryPart p) => p.LodKeepsEdges || p.Mesh == null;
}

/// <summary>
/// A part's caps where a section cuts it in 3D (<see cref="Session.Caps"/>): <see cref="Part"/> is its index in the element's parts.
/// Drawn as on a sheet (the section's style), its cut <see cref="Fill"/> (white when the material has none) and its
/// <see cref="Hatch"/> as segments on the caps (x y z pairs), the material's section hatch at the drawing's scale.
/// </summary>
public sealed record CapPart(int Part, string Color, string? Material, float[] Positions, float[] Normals, int[] Indices, float[] Edges, string? Fill = null, float[]? Hatch = null);

/// <summary>An element's caps, part by part.</summary>
public sealed record CapItem(string NodeId, IReadOnlyList<CapPart> Parts);

/// <summary>An element's parts as a 3D view at LOD 400 draws them (<see cref="Session.FineBodies"/>), in place of its render's.</summary>
public sealed record FineBody(string NodeId, IReadOnlyList<RenderPart> Parts);

/// <summary>
/// A 3D view's level of development and its vegetation's style (decision 818), and the bodies it draws otherwise than the render
/// has them: finer from LOD 400, the plants' maquette bodies in the maquette style.
/// </summary>
public sealed record FineBodies(int Lod, IReadOnlyList<FineBody> Items)
{
    public string Vegetation { get; init; } = "coloured";
}

public sealed record RenderItem(
    string NodeId,
    string Type,
    string? StoreyId,
    bool Editable,
    string Color,
    float[] Positions,
    float[] Normals,
    int[] Indices,
    float[] Edges,
    IReadOnlyList<PlanItemDto> Plan,
    double[] Snaps,
    IReadOnlyList<string> Diagnostics,
    IReadOnlyList<RenderPart>? Parts = null,
    RenderInstance? Instance = null,
    /// <summary>Lines in space with no body (CAD linework with heights): x y z pairs, a segment each six numbers, drawn in <see cref="Color"/>.</summary>
    float[]? Lines = null,
    /// <summary>True when <see cref="Lines"/> are a ghost (<see cref="ElementGeometry.GhostLines"/>: a cutter's edges); null otherwise.</summary>
    bool? GhostLines = null,
    /// <summary>True when the ghost <see cref="Lines"/> keep their colour when the element is lit (<see cref="ElementGeometry.GhostReference"/>: a driving body); null otherwise.</summary>
    bool? GhostReference = null,
    /// <summary>The edges the seams took away (<see cref="RenderJoint"/>, GitHub #263); null when none.</summary>
    IReadOnlyList<RenderJoint>? Joints = null);

/// <summary>
/// Edges of an element's part the seams took away (<see cref="Lapin.Geometry.Seams"/>: its surface goes on there into a neighbour of
/// the same material), with the neighbours whose faces take them (GitHub #263, decision 3916). The 3D view draws them while every
/// one of <see cref="By"/> is hidden (a storey left out, an element hidden, a section box taking it away), so a wall whose storey
/// below is hidden gets its bottom edge back, as the drawings have it. <see cref="Part"/>: the part's index in the item's parts (a
/// copy's: in its mesh's); <see cref="Edges"/>: six numbers a segment, in world coordinates.
/// </summary>
public sealed record RenderJoint(int Part, IReadOnlyList<string> By, float[] Edges);

/// <summary>
/// An element drawn as an instance of a shared mesh (<see cref="SharedMesh"/>, docs/plan-instancing.md):
/// its item has no parts of its own; <see cref="Matrix"/> places the mesh, 12 numbers (the images of X, Y, Z and the origin).
/// <para><see cref="Element"/>: drawn as an element of its own (<see cref="SharedInstance.Element"/>, decision 2406), not by the instance layer.</para>
/// <para><see cref="Edges"/>: a copy's edges where a neighbour trims them (the seams, decision 2431), per part of the mesh, in the mesh's own
/// coordinates; null (or a null entry): the mesh part's own edges.</para>
/// </summary>
/// <remarks><see cref="Uvs"/> (GitHub #340, decision 4743): per part of the mesh, a copy's own texture coordinates in metres, worked out
/// on the part placed (the box in the world, turned by its material), for a part whose texture lies in the world
/// (<see cref="GeometryPart.WorldTexture"/>: a reveal); null (or a null entry): the mesh's, in its own frame.</remarks>
public sealed record RenderInstance(string Mesh, float[] Matrix, bool? Element = null, IReadOnlyList<float[]?>? Edges = null, IReadOnlyList<float[]?>? Uvs = null);

/// <summary>A mesh many elements are drawn with, in its own coordinates, part by part (or the render many parts are drawn with: <see cref="PartRef"/>).</summary>
public sealed record SharedMesh(string Id, IReadOnlyList<RenderPart> Parts, float[] Box);

/// <param name="Adjust">The caller's last step when Adjust last operation can do it again with other values (docs/plan-adjust-last.md); null otherwise.</param>
public sealed record DocState(bool CanUndo, bool CanRedo, string? UndoLabel, string? RedoLabel, bool Dirty, string? Path, int NodeCount, int EdgeCount, AdjustState? Adjust = null);

/// <summary>
/// The last step Adjust last operation offers (docs/plan-adjust-last.md, decision 4801): its command, its undo label, its sequence
/// number (a new one at each adjustment), the values it can take again, and the ids it touched or was given (what a selection may
/// name without making the panel stale; empty when there are too many to send).
/// </summary>
public sealed record AdjustState(string Command, string Label, long Seq, IReadOnlyList<AdjustValue> Params, IReadOnlyList<string> Ids);

/// <summary>One value of <see cref="AdjustState"/>: its argument's name, its kind (length, angle, count, factor, vector: lengths; choice: the index of one of its options), its value (one number, or a vector's), its bounds, a choice's options.</summary>
public sealed record AdjustValue(string Name, string Kind, IReadOnlyList<double> Value, double? Min = null, double? Max = null, IReadOnlyList<string>? Options = null);

public sealed record Diff(
    long Version,
    bool Reset,
    IReadOnlyList<NodeDto> Nodes,
    IReadOnlyList<string> RemovedNodes,
    IReadOnlyList<EdgeDto> Edges,
    IReadOnlyList<string> RemovedEdges,
    IReadOnlyList<RenderItem> Render,
    IReadOnlyList<string> RenderRemoved,
    DocState State,
    IReadOnlyList<RelationDto> Relations,
    IReadOnlyList<string> RemovedRelations,
    IReadOnlyList<SharedMesh>? Meshes = null,
    IReadOnlyList<string>? MeshesRemoved = null)
{
    /// <summary>
    /// This reset followed by <paramref name="next"/> as one reset (a new project made from a file, then the file
    /// imported into it): what <paramref name="next"/> adds or changes over this, without what it removes.
    /// </summary>
    public Diff Then(Diff next)
    {
        if (!Reset || next.Reset) return next;
        static List<T> Over<T>(IEnumerable<T> first, IEnumerable<T> then, IEnumerable<string> removed, Func<T, string> id)
        {
            var gone = removed.ToHashSet();
            var o = new Dictionary<string, T>();
            var order = new List<string>();
            foreach (var x in first.Concat(then))
            {
                var k = id(x);
                if (!o.ContainsKey(k)) order.Add(k);
                o[k] = x;
            }
            return [.. order.Where(k => !gone.Contains(k)).Select(k => o[k])];
        }
        return new Diff(next.Version, true,
            Over(Nodes, next.Nodes, next.RemovedNodes, n => n.Id), [],
            Over(Edges, next.Edges, next.RemovedEdges, e => e.Id), [],
            Over(Render, next.Render, next.RenderRemoved, r => r.NodeId), [],
            next.State,
            Over(Relations, next.Relations, next.RemovedRelations, r => r.Id), [],
            Over(Meshes ?? [], next.Meshes ?? [], next.MeshesRemoved ?? [], m => m.Id), []);
    }
}

public sealed record ModuleInfo(string Id, string Name, int SchemaVersion);

public sealed record NodeTypeInfo(string Type, string Label, string Module, string Color, string GraphColor, string Category, string Description, bool Placeable, IReadOnlyList<FieldDescriptor> Fields, IReadOnlyList<object> Relations, bool Reference);

public sealed record CommandInfo(string Name, string Label);

/// <summary>A command or query another module wraps (docs/overrides.md): its kind ("command", "query"), its full id and the module that wraps it.</summary>
public sealed record OverrideInfo(string Kind, string Name, string Module);

/// <summary>
/// A product: an edition, the modules it is made of (UI and engine alike); what a new project of it starts with
/// (its storeys; none said: foundations, ground and first floor) and the disciplines its browser groups views by
/// (none said: architecture, structure, MEP) — a civil edition starts on one site level, its views civil. <paramref name="Sideload"/>:
/// whether it loads extensions installed from a file (docs/plan-extension-sideload.md §3; false for a company's or a classroom's
/// build), true unless it says false.
/// </summary>
public sealed record ProductManifest(string Id, string Name, string[] Modules, string[]? Extensions = null, ProductStorey[]? Storeys = null, string[]? Disciplines = null, bool? Sideload = null);

/// <summary>A storey a new project of a product starts with: its name, base level and height (m).</summary>
public sealed record ProductStorey(string Name, double Elevation, double Height);

public sealed record SessionInfo(
    ProductManifest Product,
    IReadOnlyList<ModuleInfo> Modules,
    IReadOnlyList<object> Categories,
    IReadOnlyList<NodeTypeInfo> NodeTypes,
    IReadOnlyList<object> EdgeTypes,
    IReadOnlyList<CommandInfo> Commands,
    string Units,
    string EngineVersion,
    IReadOnlyDictionary<string, JsonNode> Catalogs,
    /// <summary>What the product's modules override (docs/overrides.md); null, written as nothing, when none.</summary>
    IReadOnlyList<OverrideInfo>? Overrides = null);
