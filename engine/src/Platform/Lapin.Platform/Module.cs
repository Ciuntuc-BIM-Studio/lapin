using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A Lapin module (architecture, structure, civil, MEP…). The platform owns
/// the model, the spatial structure (project, site, building, storeys) and the
/// materials; a module owns the IFC classes it authors (IfcWall,
/// IfcWallType), the commands that make and change them, and how they look.
/// A product is a list of modules: what a product does not list is not in
/// its package at all.
/// </summary>
public interface ILapinModule
{
    /// <summary>Short id, the same as its folder and its UI half: "architecture".</summary>
    string Id { get; }
    string Name { get; }
    /// <summary>Version of the module's part of the project file.</summary>
    int SchemaVersion => 1;
    void Register(IModuleRegistry registry);
}

public interface IModuleRegistry
{
    /// <summary>An IFC class this module authors. A class has exactly one owner across the product.</summary>
    void Class(ClassDescriptor descriptor);

    /// <summary>A command, named under the module: "architecture.addWall". One undo step.</summary>
    void Command(string name, string label, CommandHandler handler);

    /// <summary>A question the module answers about the model: read-only, never an undo step.</summary>
    void Query(string name, QueryHandler handler);

    /// <summary>Builds the geometry of every entity of <paramref name="ifcClass"/>.</summary>
    void Geometry(string ifcClass, GeometryProducer producer);

    /// <summary>What an entity of <paramref name="ifcClass"/> measures: its quantity sets, from its geometry and the model.</summary>
    void Quantities(string ifcClass, QuantityProducer producer);

    /// <summary>
    /// Entities of <paramref name="ifcClass"/> take part in cut priorities: where
    /// two overlap, the one of higher priority cuts the other (a column through
    /// a wall, a slab over its head). <paramref name="priority"/> is the
    /// class's (an entity's <c>cutPriority</c> attribute overrides it, among
    /// the classes above the one it would cut: a wall never cuts a wall);
    /// <paramref name="envelope"/> is the solid it cuts with, from its attributes; null: the class ranks in the cut order but
    /// cuts by its own means (an MEP run cuts provision openings, decision 293, read through <see cref="Coordination.IProvisionOpenings"/>).
    /// </summary>
    void Cutter(string ifcClass, int priority, EnvelopeProducer? envelope);

    /// <summary>
    /// Entities of <paramref name="ifcClass"/> are path elements: along an axis
    /// (<c>start</c>, <c>end</c>), joined at corners, in line and in T with
    /// others of their class (<see cref="Joins"/>). <paramref name="frame"/>
    /// gives an entity's axis and its body's extent across it.
    /// </summary>
    void PathElement(string ifcClass, PathFrame frame);

    /// <summary>Data the module's interface reads (a catalogue of types), published as "module.name".</summary>
    void Catalog(string name, JsonNode data);

    /// <summary>A service other modules may use through its contract; they must work without it.</summary>
    void Service<T>(T implementation) where T : class;

    /// <summary>
    /// Another module's command wrapped, by its full id ("architecture.addWall"), for an edition that replaces what Lapin does
    /// (docs/overrides.md): <paramref name="handler"/> may change the args, the result, or do the work itself; its
    /// <c>next</c> calls the command as it was (or the override loaded before this one). It runs inside the command's own
    /// transaction (one undo step), under its name, label and owner, so who may call it is as before. A command no module of
    /// the product registers is refused when the product loads.
    /// </summary>
    void Override(string command, CommandOverride handler);

    /// <summary>Another module's query wrapped, by its full id ("core.faceAt"), as <see cref="Override"/> wraps a command.</summary>
    void OverrideQuery(string query, QueryOverride handler);

    /// <summary>
    /// A query or command of this module no guest of a shared session may call, by its name, or a namespace of them ending in
    /// "." ("convergeifc."): what speaks for the host (their account on another service) or reads and writes their disk. The
    /// dispatcher refuses it to a guest as it refuses EngineDispatcher.HostOnlyQueries (contract 1.1, decision 952).
    /// </summary>
    void HostOnly(string name);

    /// <summary>
    /// An old name of a command or query kept for one release, forwarding to <paramref name="target"/> (its full name, registered
    /// before): what a user's script, a notebook or a visual graph named still runs, as the target, its arguments first passed
    /// through <paramref name="map"/> when the names differ. Listed in the catalogue with <c>deprecated: true</c> and <c>use</c>;
    /// the graphs' node list leaves it out. The source's <c>scripts/command-catalogue.mjs</c> reads <c>r.Alias("name", "target"</c>.
    /// </summary>
    void Alias(string name, string target, Func<JsonObject, JsonObject>? map = null) { }
}

/// <summary>
/// A service there is one of per key in a product (contract 1.2): <see cref="IModuleRegistry.Service{T}"/> refuses a second with
/// the same <see cref="Key"/> under the same contract, whichever module registers it (an extension's whole registration then
/// fails and leaves nothing). Lapin.Mesh's <c>MeshFormat</c> (a 3D format an extension adds) is one.
/// </summary>
public interface IKeyedService
{
    /// <summary>Its key, unique among the services of its contract ("fbx").</summary>
    string Key { get; }
    /// <summary>What it is, as a refusal names it ("3D format").</summary>
    string What { get; }
}

public delegate JsonNode? CommandHandler(ICommandContext context, JsonObject args);

public delegate JsonNode? QueryHandler(IQueryContext context, JsonObject args);

/// <summary>A command's override: the context and args the command got, and <paramref name="next"/>, the command as it was.</summary>
public delegate JsonNode? CommandOverride(ICommandContext context, JsonObject args, Func<JsonObject, JsonNode?> next);

/// <summary>A query's override: the context and args the query got, and <paramref name="next"/>, the query as it was.</summary>
public delegate JsonNode? QueryOverride(IQueryContext context, JsonObject args, Func<JsonObject, JsonNode?> next);

/// <summary>An entity's geometry, read from the model (never stored in it).</summary>
public delegate ElementGeometry? GeometryProducer(Entity entity, IModelView model, IServices services);

/// <summary>The solid an entity cuts others with: its body's envelope, from its attributes (never from built geometry).</summary>
public delegate Solid? EnvelopeProducer(Entity entity, IModelView model);

/// <summary>Cut priorities, offered by the platform as a service: what cuts an entity.</summary>
/// <summary>The geometry producers of the product's classes, for a module that builds on another element's shape (a boolean's tools).</summary>
public interface IGeometryProducers
{
    GeometryProducer? Geometry(string ifcClass);
}

/// <summary>
/// A change a module makes to an element's geometry once it is built (a live
/// boolean: the target with its tools, a union's tools hidden). It reads the
/// model through the same tracking view, so what it reads rebuilds the element.
/// </summary>
public interface IGeometryFilter
{
    ElementGeometry? Apply(Entity entity, ElementGeometry geometry, IModelView model, IServices services);
}

/// <summary>
/// Quantities a module adds to another module's element (docs/plan-roof-panels.md §2.7: a roof's panels, accessories and
/// fixings on the roof), worked out on every ask like the element's own: the sets come after its class's, so its schedules,
/// formulas, IFC export and the estimate read them with the rest. Not asked for a reference or an external body.
/// </summary>
public interface IQuantityFilter
{
    IEnumerable<QuantitySet> Add(Entity entity, IModelView model);
}

/// <summary>
/// Quantities of articles (docs/plan-roof-panels.md, stage S4): a set whose <see cref="QuantitySet.Part"/> is <see cref="Part"/>
/// holds lines already counted in their article's unit — a quantity's name is the article's code (and, after <see cref="Variant"/>,
/// what tells two lines of one code apart: the panels' length), its label the line's text, its value how many of the article's
/// unit (pieces, boxes, rolls, m²). The estimate prices each by its code, whatever the element's type says.
/// </summary>
public static class ArticleQuantities
{
    public const string Part = "articles";
    public const char Variant = '#';

    /// <summary>A quantity's name for an article code and a variant.</summary>
    public static string Name(string code, string? variant) => variant is { Length: > 0 } ? $"{code}{Variant}{variant}" : code;

    /// <summary>The code and variant a quantity's name holds.</summary>
    public static (string Code, string? Variant) Split(string name)
    {
        var i = name.IndexOf(Variant);
        return i < 0 ? (name, null) : (name[..i], name[(i + 1)..]);
    }
}

/// <summary>
/// Quantities an element's author marked as its measures (a Studio part's parameters marked Length, Count, Area or Volume, R6 of
/// docs/plan-forum-round-1126.md), worked out on every ask: a set of the whole element named <see cref="Set"/> (Lapin's own, never
/// Qto_), each quantity named by its parameter's key. An article that measures the whole element by one of these measures reads
/// the first of them before the element's own quantities (a fence of L = 20 m priced at 20 m, not by its volume); a count read
/// from it is its value, not one an element.
/// </summary>
public static class AuthoredQuantities
{
    public const string Set = "Lapin_PartQuantities";

    /// <summary>The measures a part's parameter may be marked as, and IFC's kind of quantity for each.</summary>
    public static readonly (string Measure, string Kind)[] Measures = [("length", "LENGTH"), ("count", "COUNT"), ("area", "AREA"), ("volume", "VOLUME")];

    /// <summary>IFC's kind of quantity for a measure; null when it is none of <see cref="Measures"/>.</summary>
    public static string? KindOf(string? measure) => Measures.FirstOrDefault(x => x.Measure == measure).Kind;

    /// <summary>Whether a set is one of these.</summary>
    public static bool Is(QuantitySet s) => s.Name == Set && s.Part == null;

    /// <summary>
    /// The value an article's basis reads off such a set: a measure (length, count, area, volume, gross area, gross volume) its first
    /// quantity of that kind, any other basis the quantity of that name; null when the set has none.
    /// </summary>
    public static double? Pick(QuantitySet s, string basis)
    {
        var kind = basis switch { "grossArea" => "AREA", "grossVolume" => "VOLUME", _ => KindOf(basis) };
        if (kind != null) return s.Quantities.FirstOrDefault(q => q.Kind == kind)?.Value;
        return basis is "weight" ? null : s.Quantities.FirstOrDefault(q => q.Name == basis)?.Value;
    }
}

/// <summary>An article's price as the project's price lists give it: the list's row (its unit, its unit price in the list's currency, where it was taken from).</summary>
public sealed record ArticlePrice(string Code, string Name, string Unit, double Price, string Currency, string List, bool Indicative,
    string? Source = null, string? Url = null, string? Checked = null);

/// <summary>
/// The project's prices by article code (the cost module's price lists, in the order an estimate takes them), for a module
/// that shows what its own lines cost (the roof panels' Cost tab). No service: the product has no cost module.
/// </summary>
public interface IArticlePrices
{
    ArticlePrice? Price(IModelView model, string code);
}

/// <summary>
/// A price list a module ships as a template (docs/plan-roof-panels.md §2.7): indicative, with its date and sources on its
/// rows, added to a project only when the user asks (Price lists → Templates). <see cref="Read"/> is the list as a
/// <c>.lapinprices</c> file has it: <c>{format: "lapin-price-list", version: 1, name, currency, indicative: true, rows}</c>.
/// </summary>
public interface IPriceListTemplate
{
    string Id { get; }
    string Name { get; }
    /// <summary>What it is and where its prices come from, for the dialog.</summary>
    string Note { get; }
    JsonObject Read();
}

/// <summary>
/// What the interface is told of an entity besides its attributes: derived, never stored, worked out each time the
/// entity is sent (a roof window's frame on its slope, so its grips stand on its edges). A failure leaves the props as they are.
/// </summary>
public interface INodeProps
{
    void Add(Entity entity, IModelView model, JsonObject props);
    /// <summary>
    /// The other entities whose props read <paramref name="changed"/> (a hardscape's <c>kerbId</c>, its kerb): their nodes are
    /// sent again whenever it is added, changed or removed (its state before and after the edit are both asked).
    /// </summary>
    IEnumerable<string> Concerning(Entity changed) => [];
}

/// <summary>
/// An element standing on several storeys (a lift's shaft, docs/plan-elevators.md): contained in one, drawn by the plans
/// of the others it reaches too, with the symbols it has on each (its landing doors only where it stops).
/// </summary>
public interface IStoreySpans
{
    bool Handles(Entity e);
    /// <summary>Whether a plan of <paramref name="storey"/> draws it.</summary>
    bool On(IModelView m, Entity e, Entity storey);
    /// <summary>Its plan symbols on <paramref name="storey"/>; null: its geometry's own.</summary>
    IReadOnlyList<PlanItem>? PlanOn(IModelView m, Entity e, Entity storey) => null;
}

/// <summary>
/// An element's plan symbols at a plan's own cut height (audit 22.11.2026): its geometry's are drawn at
/// <see cref="Views.DefaultCut"/>; a plan cut elsewhere draws these instead (a window's shutters cut or seen, a sunshade).
/// </summary>
public interface IPlanAtCut
{
    bool Handles(Entity e);
    /// <summary>Its plan symbols with the plan cut <paramref name="cut"/> over its storey's level; null: its geometry's own.</summary>
    IReadOnlyList<PlanItem>? PlanAt(IModelView m, Entity e, double cut);
}

/// <summary>
/// Texts a module writes into the .lapin beside the model, for whoever opens the zip without Lapin: copies of what its
/// entities hold (a project's scripts as <c>scripts/&lt;name&gt;.py</c>, decision 489). The entities stay what Lapin reads;
/// the paths are in the package's text folders (Lapin.Package's <c>LapinPackage.TextFolders</c>).
/// </summary>
public interface IPackageTexts
{
    /// <summary>The module writing them.</summary>
    string Module { get; }
    IEnumerable<(string Path, string Text)> Texts(IModelView model);
}

/// <summary>Deleting what is not an entity of its own (one axis of a grid, selected as grid#tag): true when it was handled.</summary>
/// <summary>
/// What a module gives a new project the user starts (the start screen, <see cref="Session.New(bool, IReadOnlyList{ValueTuple{string, double, double}}?, IReadOnlyList{string}?)"/>),
/// not one another file fills: written onto the IfcProject's attributes, so an older project, which has none of it, keeps
/// what it gave before (the analysis module's combinations: CR 0-2012 for new projects, EN for those before, plan-fem §13.1).
/// </summary>
public interface INewProject
{
    void Start(System.Text.Json.Nodes.JsonObject projectAttrs);
}

public interface IDeletion
{
    bool Delete(ICommandContext ctx, string id);

    /// <summary>
    /// Before element.delete removes anything: throws when <paramref name="e"/> may not go while what stays (not in
    /// <paramref name="deleting"/>) still uses it, as a type in use stays (an entourage kind its figures are of).
    /// </summary>
    void Check(IModelView m, Entity e, IReadOnlySet<string> deleting) { }
}

/// <summary>
/// After every command, in its undo step (after driven elements are told, before type defaults and components settle): what the
/// command changed (<paramref name="edit"/>'s changes, each entity before and after), its name and arguments, and its result,
/// which it returns, maybe with what it did added (Studio's sketch constraints carried through TRIM, JOIN… and the ones it had
/// to drop, decision 520).
/// </summary>
public interface ICommandFollowUp
{
    JsonNode? After(ICommandContext ctx, Lapin.Model.IEdit edit, string command, JsonObject args, JsonNode? result);
}

/// <summary>
/// An element's cutting envelope layer by layer (decision 1036, the cut order "by layers"): each layer's solid with its material (a
/// wall's skins across it, a floor's layers through it), so a part of another element is cut only by the layers whose material
/// outranks its own. Null for an element it does not lay so (its class's, or a tapered or leaning wall: its whole envelope stands).
/// A module registers one as a service for the classes it owns.
/// </summary>
public interface ILayeredEnvelopes
{
    IReadOnlyList<(Solid Solid, string? Material)>? Layers(Entity element, IModelView model);
}

/// <summary>
/// The arc an element's outline follows in plan where its class's module makes that curve of its own chords (<see cref="Chords"/>):
/// a round column's or pile's section about where it stands. A curved element along a path (a wall, a beam) is read from its path
/// (<see cref="PathCurve"/>) and needs none. The fidelity gate allows two facetings of one arc by it (decision 955). Null for an
/// element whose outline follows no arc. A module registers one as a service for the classes it owns.
/// </summary>
public interface IPlanArcs
{
    Vec2? Centre(Entity element, IModelView model);
}

public interface ICutters
{
    /// <summary>The classes that take part in cutting, with the priority their module gives them.</summary>
    IReadOnlyDictionary<string, int> CutDefaults { get; }
    /// <summary>A class's priority in this project (the cut order, else the default); null when it takes no part.</summary>
    int? ClassPriority(string ifcClass, IModelView model);
    /// <summary>An element's priority in this project: its own, its material's, its class's; null when it takes no part.</summary>
    int? PriorityOf(Entity e, IModelView model) => ClassPriority(e.Class, model);
    /// <summary>The envelopes of the entities of higher priority that reach into <paramref name="bounds"/> (the target's own, of its body); never of one joined to the target (its join settles their meeting).</summary>
    IReadOnlyList<Solid> For(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds);
    /// <summary>An element's envelope as its class gives it (its body from its attributes, without the openings); null when its class cuts nothing.</summary>
    Solid? EnvelopeOf(Entity element, IModelView model) => null;
    /// <summary>
    /// The cut order "by layers" (decision 1036): the layers of the elements that reach into <paramref name="bounds"/>, each with the
    /// priority its material has in the cut order (else its element's), whatever the elements' own ranks; a part of the target is
    /// cut by those ranked over its own material's. A reference cutting as its body stands ranks over everything. Without the
    /// cut order's switch: <see cref="For"/>'s envelopes, each over everything.
    /// </summary>
    IReadOnlyList<(Solid Solid, double Priority)> ForLayers(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds) =>
        [.. For(target, model, bounds).Select(s => (s, double.MaxValue))];
    /// <summary>
    /// <see cref="For"/>'s envelopes with the element each is of (null when not known), for a target that shapes what cuts it
    /// (a stair keeps the opening it made in the floor above, decision 1125: <see cref="CutPriorities.Apply"/>'s <c>shape</c>).
    /// </summary>
    IReadOnlyList<(Entity? By, Solid Solid)> ForEach(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds) =>
        [.. For(target, model, bounds).Select(s => ((Entity?)null, s))];
    /// <summary><see cref="ForLayers"/>'s layers with the element each is of (null when not known).</summary>
    IReadOnlyList<(Entity? By, Solid Solid, double Priority)> ForLayersEach(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds) =>
        [.. ForLayers(target, model, bounds).Select(x => ((Entity?)null, x.Solid, x.Priority))];
}

/// <summary>An entity's quantity sets, from its built geometry (null: none) and the model.</summary>
public delegate IEnumerable<QuantitySet> QuantityProducer(Entity entity, ElementGeometry? geometry, IModelView model);

/// <summary>One measured value: its IFC name (NetVolume), the value in SI units, and what kind it is.</summary>
public sealed record Quantity(string Name, double Value, string Kind, string? Label = null)
{
    /// <summary>The unit the value is in: m, m², m³, pcs, kg.</summary>
    public string Unit => Kind switch { "LENGTH" => "m", "AREA" => "m²", "VOLUME" => "m³", "COUNT" => "pcs", "WEIGHT" => "kg", _ => "" };
}

/// <summary>
/// A quantity set (IFC: an IfcElementQuantity), of the element itself or of
/// one of its parts (a zone, a finish layer: <see cref="Part"/> is its key).
/// </summary>
public sealed record QuantitySet(string Name, IReadOnlyList<Quantity> Quantities, string? Part = null, string? PartName = null, string? Material = null);

/// <summary>What is done to quantity sets as a whole.</summary>
public static class QuantitySets
{
    /// <summary>
    /// The sets without their net values (NetVolume, NetSideArea, NetArea, …): what an element whose cuts were not made
    /// (<see cref="ElementGeometry.CutsMissing"/>) measures, its gross values and counts kept (forum topic 612). A set left with
    /// nothing goes.
    /// </summary>
    public static List<QuantitySet> WithoutNet(IEnumerable<QuantitySet> sets) =>
        [.. sets.Select(s => s with { Quantities = [.. s.Quantities.Where(q => !q.Name.StartsWith("Net", StringComparison.Ordinal))] }).Where(s => s.Quantities.Count > 0)];
}

public interface IServices
{
    T? Get<T>() where T : class;
    IReadOnlyList<T> All<T>() where T : class;
}

/// <summary>What a command can do: edit the model (one transaction) and use the services.</summary>
public interface ICommandContext : IEdit
{
    IServices Services { get; }
    /// <summary>What a class is in this product (its fields), whichever module owns it; null when none does.</summary>
    ClassDescriptor? Describe(string ifcClass);
    /// <summary>The model's geometry as it was when the command began (read before editing): what a view draws now.</summary>
    IQueryContext Query { get; }
    /// <summary>Where a result worked out in the background goes once ready (<see cref="IDeliveries"/>); null where there is no session.</summary>
    IDeliveries? Deliveries => null;
    /// <summary>The bytes of the project's reference documents (docs/plan-cde-references.md): the project's file's, through the host; null where there is no session.</summary>
    Cde.References.IReferenceFiles? ReferenceFiles => null;
    /// <summary>
    /// What the command has changed so far (the step's own edit's <see cref="IEdit.EntityChanges"/>), for what tells an element made
    /// by it (a design option's new element, docs/plan-design-options.md). Apart from <see cref="IEdit.EntityChanges"/>, which a
    /// context does not pass on, so the callers that read that one are left as they were.
    /// </summary>
    IReadOnlyList<Change<Entity>> CommandChanges => [];
    /// <summary>
    /// Who the command is run by: the session's author for this call (<see cref="History.Me"/>, the computer's own user, or a
    /// shared session's guest, as the host sets it per call). What a module records as its author (the ideation board's log)
    /// reads it here, never from an argument.
    /// </summary>
    string Author => History.Me;
}

public interface IQueryContext
{
    IModelView Model { get; }
    IServices Services { get; }
    ElementGeometry? Geometry(string entityId);
    /// <summary>
    /// The element as a view at LOD 400 draws it (<see cref="ElementGeometry.FineShape"/>: a steel section's root fillets, toe
    /// radii and sloping flanges), built when first asked for; the element's own geometry when it has no finer shape.
    /// </summary>
    ElementGeometry? FineGeometry(string entityId) => Geometry(entityId);
    /// <summary>
    /// The element as a view in the vegetation's maquette style draws it (<see cref="ElementGeometry.VegetationShape"/>: a planting's
    /// neutral faceted trees, decision 818), built when first asked for; the element's own geometry when it has no such body.
    /// </summary>
    ElementGeometry? MaquetteGeometry(string entityId) => Geometry(entityId);
    /// <summary>
    /// What went wrong building an element (its builder refused or threw, a solid the tessellator could not read: the messages its
    /// render carries), as the session built it last; empty when nothing did, or with no session (audit P18).
    /// </summary>
    IReadOnlyList<string> BuildProblems(string entityId) => [];
    /// <summary>The project's file name without its extension ("House"), what the interface calls the project; null before it has a file.</summary>
    string? Title => null;
    /// <summary>The project's file (its full path), where linked files are found relative to it; null before it has one, or in a browser.</summary>
    string? ProjectPath => null;
    /// <summary>The elements built from what <paramref name="id"/> is (its attributes, or its relationships): built again when it changes (<see cref="Dependencies"/>).</summary>
    IReadOnlyList<string> DependentsOf(string id) => [];
    /// <summary>What the element <paramref name="id"/> was built from: the entities its geometry read (its type, its host, the walls it joins).</summary>
    IReadOnlyList<string> DependenciesOf(string id) => [];
    /// <summary>What the entity <paramref name="id"/> measures (its quantity sets and its parts'), as the properties panel shows it; none when its class has no measures.</summary>
    IReadOnlyList<QuantitySet> Quantities(string id) => [];
    /// <summary>What a class is in this product (its label), whichever module owns it; null when none does.</summary>
    ClassDescriptor? Describe(string ifcClass) => null;
    /// <summary>Told how a long command goes (its stage, how much of it is done) for the window to show; null when no one listens. Any thread.</summary>
    Action<string, int, int>? Progress => null;
    /// <summary>Set when the user stops the long call running (<c>cancel.long</c>): a command that looks at it throws, and its edit is undone.</summary>
    CancellationToken Cancellation => default;
    /// <summary>Where a result worked out in the background goes once ready (<see cref="IDeliveries"/>); null where there is no session.</summary>
    IDeliveries? Deliveries => null;
    /// <summary>The bytes of the project's reference documents (docs/plan-cde-references.md): the project's file's, through the host; null where there is no session.</summary>
    Cde.References.IReferenceFiles? ReferenceFiles => null;
    /// <summary>What this copy keeps apart from the model and its commits (a connector's link: <see cref="ICopyState"/>); null where there is no session.</summary>
    ICopyState? CopyState => null;
    /// <summary>What writes the project's render links' files (docs/plan-render-bridge.md R2): the desktop's; null in the browser and where there is no host.</summary>
    IRenderLinkWriter? RenderLinks => null;
    /// <summary>Something that went wrong beside a call that still went through (a module that could not draw on a sheet), for the reply to tell (<see cref="Session.TakeWarnings"/>).</summary>
    void Warn(string message) { }
    /// <summary>
    /// A what-if (docs/plan-fem-optimization.md O2): <paramref name="command"/> run by its own handler on a copy of the model, and
    /// <paramref name="read"/> handed the copy's queries (the elements it changed built and measured afresh) before the copy is given
    /// back. The model is left as it is: no undo step, no diff. A refusal of the command is thrown; null where there is no session
    /// (or inside a what-if already).
    /// </summary>
    T? WhatIf<T>(string command, JsonObject args, Func<IQueryContext, T> read) where T : class => null;
}

/// <summary>
/// How the inspector shows and edits one attribute. Lengths are metres in the engine; the UI shows mm.
/// <see cref="ShowIf"/> (decision 333): when the field applies, as alternatives (any one holding shows it), each a set of
/// attributes and the values they may have (all must hold); a value written "!x" excludes x, a missing attribute is "".
/// A roof's deck shows as <c>[{shape: [flat, barrel]}, {structure: [none]}]</c>, its rafters as
/// <c>[{shape: [!flat, !barrel], structure: [!none]}]</c>. Null: always shown.
/// </summary>
public sealed record FieldDescriptor(
    string Key,
    string Label,
    string Kind = "number",          // number | length | angle | text | bool | choice | ref | color | table | material (by name) | materialRef (by id) | storeyTop ("above" or a storey id; none: unconnected)
    double? Min = null,
    double? Max = null,
    string[]? Choices = null,
    bool ReadOnly = false,
    IReadOnlyList<FieldDescriptor>? Columns = null,
    IReadOnlyList<IReadOnlyDictionary<string, string[]>>? ShowIf = null,
    /// <summary>
    /// An angle that is a slope (a roof's pitch, forum topic 646): kept in degrees, typed in the project's slope input unit
    /// (<c>StyleBook.SlopeInput</c>: degrees or percent), the interface converting it.
    /// </summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Slope = false)
{
    /// <summary>Whether the field applies to an entity whose attributes read as <paramref name="value"/> (null or missing: "").</summary>
    public bool Shown(Func<string, string?> value) => ShowIf is not { Count: > 0 } any || any.Any(all => all.All(c => Holds(c.Value, value(c.Key) ?? "")));

    /// <summary>Whether the field applies to an entity, by its attributes (a string, a number or a bool, as the interface reads them).</summary>
    public bool Shown(Lapin.Model.Entity e) => Shown(k => e.Attrs[k] is System.Text.Json.Nodes.JsonValue v
        ? v.TryGetValue<string>(out var s) ? s : v.TryGetValue<bool>(out var b) ? (b ? "true" : "false") : v.ToJsonString() : null);

    static bool Holds(string[] values, string v)
    {
        var positives = values.Where(x => !x.StartsWith('!')).ToList();
        return (positives.Count == 0 || positives.Contains(v)) && !values.Any(x => x.StartsWith('!') && x[1..] == v);
    }

    /// <summary>A condition of one alternative: <paramref name="key"/> among <paramref name="values"/>.</summary>
    public static IReadOnlyList<IReadOnlyDictionary<string, string[]>> When(string key, params string[] values) => [new Dictionary<string, string[]> { [key] = values }];
}

/// <summary>An IFC class a module authors: its label, inspector fields and what kind of thing it is.</summary>
public sealed record ClassDescriptor(
    string Class,
    string Label,
    IReadOnlyList<FieldDescriptor> Fields,
    string Color = "#c9ced6",
    /// <summary>"element" (placed on a storey), "type", "resource".</summary>
    string Kind = "element",
    /// <summary>
    /// Whether a project template (<see cref="ProjectTemplates"/>) starts from it: null, by its kind (types, resources,
    /// storeys and views are kept; elements, annotations and groups are not); false, a resource that is the project's own
    /// content (an issue, a link, an estimate), kept only when something the template keeps uses it.
    /// </summary>
    bool? Template = null)
{
    /// <summary>
    /// Whether plans draw its elements by their plan symbols (<see cref="ElementGeometry.Plan"/>) whatever their height, never cut
    /// or left out because they stand over the plan's cut, and site plans by them as the site (contract 1.3): site and landscape
    /// content, as plantings and terrain features are (a garden's raised bed on a slope). Its body still draws in 3D, sections
    /// and elevations. Adds the class to <c>Generator.SymbolicInPlan</c> and <see cref="SitePlans.SiteClasses"/>.
    /// </summary>
    public bool PlanBySymbol { get; init; }
}

/// <summary>
/// One coloured part of an element: a wall's layer or zone, a window's frame. <see cref="Key"/> is stable within the element ("layer:0", "zone:ring-beam").
/// <para>
/// A part read from a file as a big triangle mesh keeps it as <see cref="Mesh"/> (its coordinates and triangles, world) and
/// makes its <see cref="Solid"/> only when a consumer asks for it (a plan, a section, an export): the 3D view draws the mesh
/// (docs/plan-instancing.md, "A real model"). A solid given anew (a boolean's cut) stands on its own: the mesh goes.
/// </para>
/// </summary>
public sealed record GeometryPart
{
    public string Name { get; init; }
    public string Color { get; init; }
    public string? Material { get; init; }
    public string? Key { get; init; }
    /// <summary>
    /// Whether its texture lies in the world's coordinates even when its element is drawn as a copy of a shared body (decision 2431
    /// lays a copy's textures in its own frame): a door's or window's reveal, which goes on from its wall's layers (GitHub #340,
    /// decision 4743). The copy then carries the part's world coordinates (<see cref="RenderInstance.Uvs"/>).
    /// </summary>
    public bool WorldTexture { get; init; }
    /// <summary>
    /// The key its IFC GlobalId is derived from when that is not <see cref="Key"/>: a piece renamed by an upgrade that keeps the id it
    /// was exported with (a curtain wall's piece right of a bend line, decision 1557). Null: its key.
    /// </summary>
    public string? IdKey { get; init; }
    /// <summary>A part made of copies of one body (a track's sleepers): the body once, in its own frame, and where each copy stands; IFC writes it as a representation map.</summary>
    public Solid? Unit { get; init; }
    public IReadOnlyList<PartInstance>? Instances { get; init; }
    /// <summary>The part as a triangle mesh (x y z …; a b c …), when it came as one: drawn as such, its solid made on demand.</summary>
    public (double[] Xyz, int[] Tris)? Mesh { get; private init; }
    /// <summary>The part's own properties (a roof timber member's role, section, grade and length), written to IFC as the set <see cref="PropertySet"/>.</summary>
    public IReadOnlyList<(string Name, string Value)>? Properties { get; init; }
    public string? PropertySet { get; init; }
    /// <summary>The part's own numbers, written to IFC in its <see cref="PropertySet"/> beside <see cref="Properties"/> as measures (a roof panel's length and widths).</summary>
    public IReadOnlyList<PartMeasure>? Measures { get; init; }
    /// <summary>The part's own quantity sets, written to IFC on the part's element (a roof panel's Qto_CoveringBaseQuantities); never the element's quantities, so a takeoff counts them once.</summary>
    public IReadOnlyList<QuantitySet>? Quantities { get; init; }
    /// <summary>The group IFC assigns the part's element to (IfcGroup, IfcRelAssignsToGroup): a roof panel's roof plane.</summary>
    public PartGroup? Group { get; init; }
    /// <summary>The type the part is an occurrence of (a wall's lintel made of a beam type, report #135): IFC types the part's element by it.</summary>
    public string? TypeId { get; init; }
    /// <summary>
    /// What the part's element is in IFC when its element is written over its parts (an <c>IfcElementAssembly</c>'s): its own
    /// class, predefined type and object type (a greenhouse's hoop an IfcMember, its film an IfcCovering ROOFING), said by the
    /// module that makes it, before the export's own table of part keys (contract 1.4). Null: the export's table decides.
    /// </summary>
    public PartIfcClass? Ifc { get; init; }
    /// <summary>A part plans cut as any other although its class draws by its symbols there (a lift's shaft walls round its car's symbol).</summary>
    public bool CutInPlan { get; init; }
    /// <summary>
    /// The ground (a terrain's body, decision 3882): a section or an elevation draws its cut only as a band this deep
    /// (m) under its top, the ground line and the earth under it, as civil and building sections show the ground, not the whole
    /// body down to its base. Null: cut whole, as any part.
    /// </summary>
    public double? CutBand { get; init; }
    /// <summary>
    /// A part of an element plans draw by its symbols that hides, in plan, what lies under it (a window's sill over the parapet's
    /// layers, decision 1640; a reveal's piece where the plan cuts it): the bodies' lines seen in its footprint are left out, in views at LOD 300
    /// and up, where the sills are drawn (<c>DrawPart.Covers</c>).
    /// </summary>
    public bool CoversInPlan { get; init; }
    /// <summary>
    /// A part cut in plan (<see cref="CutInPlan"/>) only where the view draws every layer (its style's layers "all"): a door's or
    /// window's reveal lining the wall's layers (decision 1641), which a plan showing the walls without their finishes leaves out as
    /// it leaves out theirs. Drawn by its cut and what is seen, never its hidden lines (its foot under its own cut).
    /// </summary>
    public bool CutInPlanWithLayers { get; init; }
    /// <summary>
    /// Its flats stand for a smooth surface (a free-form SubD body, <see cref="SmoothBodies"/>): plans, sections and elevations draw its
    /// outline and real edges, not the folds between its flats (decision 1154), as a member's fillets at LOD 400 are drawn.
    /// </summary>
    public bool Smooth { get; init; }
    /// <summary>
    /// Its coarser copies in 3D (<see cref="RenderLod"/>) draw its own edges, not their folds: a terrain's, whose triangles a coarser
    /// copy draws out into long slivers whose folds are noise (stray lines out of a hardscape's corners). Its edges are its creases
    /// and open edges, which the copies hold to within their error.
    /// </summary>
    public bool LodKeepsEdges { get; init; }
    /// <summary>
    /// A board's grain in the part's coordinates (the world's, or a shared body's own), when one is set on it or its part (decision 1573,
    /// docs/plan-woodworking.md): the 3D view lays its material's texture along it. Null: the box projection it always had.
    /// </summary>
    public Vec3? Grain { get; init; }
    /// <summary>
    /// The part in pieces its element knows apart (a roof covering's slopes, issue #139): each a key of its own within the part
    /// ("slope:1") and its body, the part's <see cref="Solid"/> being them together. The IFC export writes each piece an element
    /// of its own when asked; nothing else reads them. A solid given anew drops them (a cut part's pieces are its maker's to give).
    /// </summary>
    public IReadOnlyList<PartPiece>? Pieces { get => _pieces; init => _pieces = value; }

    IReadOnlyList<PartPiece>? _pieces;
    Solid? _solid;
    Func<Solid>? _make;
    /// <summary>
    /// A mesh part's solid once made (<see cref="Solid"/>), held only while someone holds it: a plan or an export of a body of
    /// millions of triangles made it (a face per triangle, ~0.7 GB for 6.8 million) and the stored bodies' cache kept it for
    /// good (docs/plan-performance.md, S1.2). The same object comes back while it is held, so what is keyed on it stays true;
    /// made again, it is the same solid (<see cref="_make"/> reads the same triangles).
    /// </summary>
    WeakReference<Solid>? _made;

    public GeometryPart(string Name, string Color, Solid Solid, string? Material = null, string? Key = null, Solid? Unit = null, IReadOnlyList<PartInstance>? Instances = null)
    {
        this.Name = Name; this.Color = Color; _solid = Solid; this.Material = Material; this.Key = Key; this.Unit = Unit; this.Instances = Instances;
    }

    /// <summary>A part that is a triangle mesh: its solid made by <paramref name="solid"/> the first time it is asked for.</summary>
    public GeometryPart(string Name, string Color, (double[] Xyz, int[] Tris) mesh, Func<Solid> solid, string? Material = null, string? Key = null)
    {
        this.Name = Name; this.Color = Color; Mesh = mesh; _make = solid; this.Material = Material; this.Key = Key;
    }

    public Solid Solid
    {
        get
        {
            if (_solid != null) return _solid;
            lock (_make!)
            {
                if (_made != null && _made.TryGetTarget(out var made)) return made;
                made = _make();
                _made = new WeakReference<Solid>(made);
                return made;
            }
        }
        init { _solid = value; _make = null; _made = null; Mesh = null; _pieces = null; }
    }

    /// <summary>Whether the solid is there (given, or made and still held): a mesh part's is not until asked for, nor once let go.</summary>
    public bool HasSolid => _solid != null || (_made != null && _made.TryGetTarget(out _));

    /// <summary>The part's box: from its mesh, or its solid.</summary>
    public (Vec3 Min, Vec3 Max)? Bounds() => Mesh is { } m ? MeshShading.Bounds(m.Xyz) : Measure.Bounds(Solid);

    /// <summary>How many faces the part has, without making a mesh part's solid: its triangles.</summary>
    public int FaceCount => Mesh is { } m ? m.Tris.Length / 3 : Solid.Faces.Length;

    /// <summary>The part's render: a mesh drawn as one (shared vertices, smooth, crease edges), a solid tessellated face by face.</summary>
    public TriMesh Tessellate() => Mesh is { } m ? MeshShading.Smooth(m.Xyz, m.Tris) : Tessellator.Tessellate(Solid);
}

/// <summary>
/// A part's own IFC kind (<see cref="GeometryPart.Ifc"/>): its class (<c>IfcMember</c>), its predefined type (<c>PURLIN</c>, or
/// <c>USERDEFINED</c> with <see cref="ObjectType"/> naming it: "Hoop"). A predefined type the schema's class does not have is
/// written USERDEFINED, named by the object type or by it.
/// </summary>
public sealed record PartIfcClass(string Class, string Predefined = "USERDEFINED", string? ObjectType = null);

/// <summary>One piece of a part (<see cref="GeometryPart.Pieces"/>): its key within the part, its name, its body.</summary>
public sealed record PartPiece(string Key, string Name, Solid Solid);

/// <summary>
/// A number of a part's own for IFC: <see cref="Kind"/> LENGTH (m), AREA (m²), ANGLE (degrees, written in the file's radians),
/// COUNT, or REAL.
/// </summary>
public sealed record PartMeasure(string Name, double Value, string Kind);

/// <summary>
/// A group of an element's parts in IFC (an IfcGroup the parts' elements are assigned to): its <see cref="Key"/> stable within the
/// element (its GlobalId is derived from the element's and the key), its name, and its own property set.
/// </summary>
public sealed record PartGroup(string Key, string Name, string? Description = null, string? ObjectType = null, string? PropertySet = null,
    IReadOnlyList<(string Name, string Value)>? Properties = null, IReadOnlyList<PartMeasure>? Measures = null);

/// <summary>
/// Where one copy of a part's <see cref="GeometryPart.Unit"/> stands (a
/// track's sleepers: one box, thousands of poses): its origin and its unit
/// axes, world metres. The part's <see cref="GeometryPart.Solid"/> stays the
/// copies joined, for the views; the IFC export writes the unit once
/// (IfcRepresentationMap) and each copy as an IfcMappedItem.
/// </summary>
public sealed record PartInstance(Vec3 Origin, Vec3 X, Vec3 Y, Vec3 Z);

/// <summary>
/// Plan linework of an element: its cut outline, a symbol. It may be drawn only between two levels of detail
/// (<see cref="PlanDetail"/>: a plan's scale says which — a track is a thick axis at 1:2000, its two rails at 1:500,
/// every rail edge and sleeper at 1:100) and in a style of its own (a centre line's dash-dot). <see cref="Mode"/>: the
/// entourage mode it draws in (<see cref="ViewStyles.EntourageModes"/>: a person's, car's or plant's symbol); null, every one.
/// <see cref="Sub"/>: a layered element's cut piece, the subcategory of its layer (<see cref="LayerSets.SubOf"/>: core, finishes…),
/// so the interface snaps only to what a plan draws (a plan without the walls' finishes: their cores' faces).
/// </summary>
public sealed record PlanItem(string Kind, bool Closed, IReadOnlyList<Vec2> Points, int MinDetail = PlanDetail.Coarse, int MaxDetail = PlanDetail.Fine, Lapin.Drawing.LineStyleSpec? Style = null, string? Mode = null, string? Sub = null)
{
    public bool At(int detail) => detail >= MinDetail && detail <= MaxDetail;
    /// <summary>Whether it draws in a view whose entourage mode is <paramref name="mode"/>.</summary>
    public bool In(string mode) => Mode == null || Mode == mode;

    /// <summary>
    /// The levels of development (<see cref="PlanDetail.Lods"/>, inclusive) a view must draw at for the item to draw (decision 1022:
    /// a furniture type's plan symbol for LOD 100, 200 or 300); null: every level. Judged against the view's level, never its scale,
    /// besides <see cref="MinDetail"/> and <see cref="MaxDetail"/>.
    /// </summary>
    public (int Min, int Max)? Lods { get; init; }

    /// <summary>
    /// What a window has seen beside its frame (its sills, its dressings): drawn at the view's level of development even where a plan's
    /// scale draws the window's own symbol simpler (<see cref="WindowPlan"/>), so a sill does not vanish from a plan at 1:100 while it
    /// still covers the parapet's lines under it.
    /// </summary>
    public bool KeepsLevel { get; init; }

    /// <summary>Whether a view at level of development <paramref name="lod"/> draws it (<see cref="Lods"/>).</summary>
    public bool AtLod(int lod) => Lods is not { } r || (lod >= r.Min && lod <= r.Max);

    /// <summary>
    /// The heights (world metres, lowest and highest) of what the item stands for, when the plan should draw it by where it lies
    /// (an MEP run under the ceiling): wholly above a plan's cut it draws as overhead, wholly under the plan's level as beyond,
    /// both in <see cref="AboveStyle"/>; null: drawn as its kind says, wherever it is.
    /// </summary>
    public (double Lo, double Hi)? Heights { get; init; }

    /// <summary>The style it draws in out of the cut's reach (<see cref="Heights"/>); null: its own, its pattern left to the role (overhead's dashes).</summary>
    public Lapin.Drawing.LineStyleSpec? AboveStyle { get; init; }

    /// <summary>
    /// Sized on paper, as a text is (an MEP device's symbol, a rise's mark): its points are drawn as they read at
    /// 1:<see cref="PaperAnchor.Scale"/>, about <see cref="PaperAnchor.At"/>; a plan at another scale draws them that much larger
    /// or smaller round that point (<see cref="OnPaper"/>), so 1:50 and 1:100 print them the same size. Null: the model's size.
    /// </summary>
    public PaperAnchor? Paper { get; init; }

    /// <summary>A text of kind <c>text</c> (a drawn symbol's letter): its words, its height (metres on the model) and angle (°), at its first point.</summary>
    public string? Text { get; init; }
    public double TextHeight { get; init; }
    public double TextAngle { get; init; }

    /// <summary>The item as a plan at 1:<paramref name="scale"/> draws it: sized on paper (<see cref="Paper"/>), its points and text scaled about its anchor.</summary>
    public PlanItem OnPaper(double scale)
    {
        if (Paper is not { } p || !(scale > 0) || Math.Abs(scale - p.Scale) < 1e-9) return this;
        var k = scale / p.Scale;
        return this with { Points = [.. Points.Select(q => p.At + (q - p.At) * k)], TextHeight = TextHeight * k, Paper = null };
    }
}

/// <summary>Where a plan item sized on paper is scaled about, and the scale (1 : n) its points are drawn at (<see cref="PlanItem.Paper"/>).</summary>
public sealed record PaperAnchor(Vec2 At, double Scale);

/// <summary>
/// An element of another storey a plan draws by its module's marks alone, not by its body or its symbols (a stair coming up
/// from the storey below into the plan's: forum topic 404): the lines of it the plan shows (model plan coordinates), for a
/// dimension's point, a snap and a pick to hold on it as on the same element in its own storey's plan; null: the plan does
/// not draw it. Asked only of the elements the plan leaves out otherwise.
/// </summary>
public interface IPlanMarkedOutline
{
    bool Handles(Entity e);
    IReadOnlyList<(Vec2 A, Vec2 B)>? OutlineIn(IModelView m, Entity view, Entity e);
}

/// <summary>
/// An element's plan symbols as one view draws them (MEP: a device's coverage drawn in every view, only on the selected
/// ones, or in none, as the view or the system says): given its symbols, the ones the view draws.
/// </summary>
public interface IPlanInView
{
    bool Handles(Entity e);
    IReadOnlyList<PlanItem> PlanIn(IModelView m, Entity view, Entity e, IReadOnlyList<PlanItem> items);
}

/// <summary>
/// How much a plan draws, by its scale: coarse at 1:1000 and smaller (an overview: axes), medium down to 1:200
/// (a site plan: outlines), fine at 1:200 and larger (a detail plan: every piece). Drawn symbols choose by it.
/// </summary>
public static class PlanDetail
{
    public const int Coarse = 0, Medium = 1, Fine = 2;
    /// <summary>The scales where the levels change (1 : n).</summary>
    public const double CoarseFrom = 1000, FineTo = 200;

    public static int Of(double scale) => scale >= CoarseFrom - 1e-9 ? Coarse : scale <= FineTo + 1e-9 ? Fine : Medium;

    /// <summary>
    /// The levels of development a view draws the building at (decision 404, after the LOD Specification's meaning; never by
    /// its scale): 100 the massing (an element one outline hatched as its core, steel members as their axes, a door or a
    /// window as its opening and swing); 200 the layers and the doors' and windows' frames and sashes, simplified; 300 the
    /// details of doors and windows (reveals, sills, surrounds, thresholds, boards, hardware, shutters) and the openings'
    /// linings; 350 the connections (steel nodes, fasteners); 400 the fabrication: a linked model's reinforcing bars. A view
    /// style gives its views theirs (350; a structural one 400), a view may set its own (<c>styleOverrides.detail</c>).
    /// </summary>
    public const int Lod100 = 100, Lod200 = 200, Lod300 = 300, Lod350 = 350, Lod400 = 400;

    public static readonly int[] Lods = [Lod100, Lod200, Lod300, Lod350, Lod400];

    public const string LodProblem = "A level of development is 100, 200, 300, 350 or 400.";

    /// <summary>A level as stored or given (100…400, "lod300", "300"; the old coarse, medium and fine of decision 394 as 100, 200, 400); null when it is none of them.</summary>
    public static int? LodOf(System.Text.Json.Nodes.JsonNode? n)
    {
        if (n is not System.Text.Json.Nodes.JsonValue v) return null;
        if (v.TryGetValue<string>(out var s))
        {
            s = s.Trim().ToLowerInvariant();
            switch (s) { case "coarse": return Lod100; case "medium": return Lod200; case "fine": return Lod400; }
            if (s.StartsWith("lod", StringComparison.Ordinal)) s = s[3..].Trim();
            return int.TryParse(s, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var i) && Lods.Contains(i) ? i : null;
        }
        return Json.Number(v) is { } d && d == Math.Floor(d) && Lods.Contains((int)d) ? (int)d : null;
    }

    /// <summary>How much of a plan's drawn symbols a level draws (their <see cref="PlanItem.MinDetail"/>): 100 coarse, 200 medium, 300 and up fine.</summary>
    public static int SymbolsOf(int lod) => lod <= Lod100 ? Coarse : lod <= Lod200 ? Medium : Fine;

    /// <summary>The parts of doors and windows only a view at LOD 300 or more draws: sills, surrounds, thresholds, window boards, hardware, shutters, grilles, boxes, canopies.</summary>
    static readonly string[] JoineryDetails = ["sill", "surround", "threshold", "board", "hardware", "shutters", "grille", "windowbox", "canopy"];

    /// <summary>
    /// Whether a part is a detail a view under LOD 300 leaves out (decisions 401, 404): a door's or a window's reveals and the
    /// pieces round it (<see cref="JoineryDetails"/>), an opening's lining.
    /// </summary>
    /// <summary>
    /// Whether a view at a level draws a part (decisions 401, 404, 405): the details from LOD 300 (<see cref="IsDetailPart"/>);
    /// a door's or a window's glazing bars and handles from LOD 300 too, its sashes from LOD 200 (at LOD 100 a door or a
    /// window is its frame, its leaf and its glass: the opening); any other part at every level.
    /// </summary>
    public static bool Shows(string ifcClass, string? key, int lod)
    {
        if (lod >= Lod300 || key == null) return true;
        if (IsDetailPart(ifcClass, key)) return false;
        if (ifcClass is not ("IfcDoor" or "IfcWindow")) return true;
        if (key is "muntin" or "handle") return false;
        return !(lod <= Lod100 && key == "sash");
    }

    public static bool IsDetailPart(string ifcClass, string? key)
    {
        if (key == null) return false;
        if (key.StartsWith("lining:", StringComparison.Ordinal)) return true;
        if (ifcClass is not ("IfcDoor" or "IfcWindow")) return false;
        if (key.StartsWith("reveal", StringComparison.Ordinal)) return true;
        foreach (var d in JoineryDetails)
            if (key == d || key.StartsWith(d + ":", StringComparison.Ordinal)) return true;
        return false;
    }
}

public sealed record ElementGeometry(IReadOnlyList<GeometryPart> Parts, IReadOnlyList<PlanItem>? Plan = null, IReadOnlyList<Vec2>? Snaps = null, IReadOnlyList<string>? Diagnostics = null, SharedInstance? Instance = null,
    IReadOnlyList<IReadOnlyList<Vec3>>? Lines = null, string? LineColor = null, IReadOnlyList<Lapin.Drawing.Views.Silhouette>? Silhouettes = null)
{
    // Lines: polylines in space with no body (CAD linework with heights), drawn as such in 3D, in LineColor.
    // Silhouettes: what elevations and sections draw instead of the body's edges (people, cars, plants: decision 341).

    /// <summary>
    /// Its producer builds a finer body when asked (<see cref="GeometryOptions.Fine"/>): a steel section's real outline, which
    /// only a view at LOD 400 draws (decision 415); everything else, the quantities, exports and every lower level, keep this one.
    /// </summary>
    public bool FineShape { get; init; }

    /// <summary>
    /// Cuts its body should have had were not made (no boolean library here, or a boolean that failed: an opening left uncut;
    /// forum topic 612): the body is drawn whole and its <see cref="Diagnostics"/> say why, and its net quantities are left out
    /// (<see cref="QuantitySets.WithoutNet"/>) rather than its gross ones given as net, so a takeoff never counts it silently.
    /// </summary>
    public bool CutsMissing { get; init; }

    /// <summary>
    /// Its <see cref="Lines"/> are a ghost (a cutter body's edges, decision 1233): drawn through the faces that would hide them, in
    /// every display quality, and hidden with View → Cutters, which deletes nothing.
    /// </summary>
    public bool GhostLines { get; init; }

    /// <summary>
    /// Its ghost <see cref="Lines"/> are a reference (a part's driving body, decision 3180): drawn in their own colour whether the
    /// element is selected, under the cursor or neither; a cutter's ghost takes the selection's colour as other lines do.
    /// </summary>
    public bool GhostReference { get; init; }

    /// <summary>
    /// Its producer builds another body for a view whose vegetation style is the maquette (<see cref="GeometryOptions.Maquette"/>,
    /// decision 818): a planting's neutral faceted trees, which only such a view draws; everything else, the quantities, the IFC
    /// export and every coloured view, keep this one.
    /// </summary>
    public bool VegetationShape { get; init; }

    /// <summary>
    /// What an elevation or a section draws of the element from each side instead of its body's edges (decision 1022: a furniture
    /// type's elevation symbols); null: its body, from every side.
    /// </summary>
    public ElementElevations? Elevations { get; init; }
}

/// <summary>
/// An element's drawn sides (decision 1022): the strokes an elevation or a section draws of it when it sees its front, its side
/// or its back, in place of its body's edges. Each side's strokes are (across, up) metres from <see cref="Foot"/>, drawn as seen:
/// the front's across runs along <see cref="X"/>, the back's against it, the side's along <see cref="Y"/> (towards its back, so a
/// side is drawn as seen from its right, and mirrored from its left). A side with no strokes is drawn by the body.
/// </summary>
/// <param name="Foot">The middle of its footprint at its lowest (world metres).</param>
/// <param name="X">Its local x in the plan (its width, to the right of one facing its front).</param>
/// <param name="Y">Its local y in the plan (from its front to its back).</param>
public sealed record ElementElevations(Vec3 Foot, Vec2 X, Vec2 Y,
    IReadOnlyList<Lapin.Drawing.Views.SilhouetteStroke>? Front, IReadOnlyList<Lapin.Drawing.Views.SilhouetteStroke>? Side, IReadOnlyList<Lapin.Drawing.Views.SilhouetteStroke>? Back)
{
    /// <summary>
    /// Which side a view looking along <paramref name="dir"/>, with <paramref name="right"/> to its right, sees (front, side or
    /// back: the nearest of its four faces) and that side's strokes laid in the view: across scaled by how square the side stands
    /// to the view, mirrored when seen against its axis. Null when the view looks down or up, or that side is drawn by the body.
    /// </summary>
    public (string Side, IReadOnlyList<Lapin.Drawing.Views.SilhouetteStroke> Strokes)? Seen(Vec3 dir, Vec3 right)
    {
        var d = new Vec2(dir.X, dir.Y);
        if (d.Length < 0.2) return null;
        var (dx, dy) = (Vec2.Dot(d, X), Vec2.Dot(d, Y));
        // The front is seen looking along +y (from in front of it), the back along −y, a side along ±x.
        var (side, strokes, axis) = Math.Abs(dy) >= Math.Abs(dx)
            ? dy > 0 ? ("front", Front, X) : ("back", Back, -X)
            : ("side", Side, Y);
        if (strokes is not { Count: > 0 }) return null;
        var k = axis.X * right.X + axis.Y * right.Y;
        if (Math.Abs(k) < 1e-9) return null;
        return (side, [.. strokes.Select(s => s with { Points = [.. s.Points.Select(p => new Vec2(p.X * k, p.Y))] })]);
    }
}

/// <summary>
/// An element's parts are a shared body's (<see cref="StoredBodies"/>), placed by
/// <see cref="Xf"/>: the interface draws one mesh for all of them (docs/plan-instancing.md).
/// <para>A body no entity holds (a Studio part's per set of values, decision 520 P3) comes with its parts in its own frame,
/// <see cref="Local"/>, and <see cref="Body"/> is its key: the session tessellates them once for as long as they are the same
/// list, and the IFC export writes them as a representation map. A filter that changes the parts drops the instance.</para>
/// </summary>
public sealed record SharedInstance(string Body, double[] Xf)
{
    public IReadOnlyList<GeometryPart>? Local { get; init; }

    /// <summary>
    /// Drawn by the interface as an element of its own (picked, lit, carried and given looks as any other, its parts the shared
    /// mesh's placed by <see cref="Xf"/>), the 3D view's merged drawing instancing the copies (decision 2406: furniture of one
    /// type); false, the interface's instance layer draws it (an IFC file's shared shapes, a placed Studio part).
    /// The <see cref="ElementGeometry.Parts"/> of such an element stay its own, built where it stands: only the render shares the body.
    /// </summary>
    public bool Element { get; init; }
}

/// <summary>
/// A command refused for a reason the user should read. Its <see cref="Exception.Message"/> is the engine's own text, kept as the
/// technical detail (scripts, the MCP bridge and old windows read it). The structured form (audit P16b, <see cref="Refusal"/>) adds
/// a stable <see cref="Code"/>, a <see cref="UserMessage"/> without ids or IFC class names (a fixed phrase every language of the
/// interface translates, <c>{name}</c> standing for the first of <see cref="FocusIds"/> and <c>{class}</c> for <see cref="Class"/>),
/// and the elements it is about. A refusal made from text alone takes its code from the text when it is one of the common ones
/// (<see cref="Refusal.Classify"/>), its user message the text itself.
/// </summary>
public sealed class CommandException : ModelException
{
    public CommandException(string message) : base(message) => (Code, UserMessage) = Refusal.Classify(message);

    public CommandException(string code, string userMessage, string detail, IEnumerable<string>? focusIds = null, string? ifcClass = null) : base(detail)
    {
        Code = code;
        UserMessage = userMessage;
        FocusIds = focusIds?.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToArray() ?? [];
        Class = ifcClass;
    }

    /// <summary>What kind of refusal it is (<see cref="Refusal"/>'s codes); null when the text is not one Lapin knows.</summary>
    public string? Code { get; }

    /// <summary>What the user reads: no ids and no IFC class names; null when <see cref="Exception.Message"/> is it.</summary>
    public string? UserMessage { get; }

    /// <summary>The elements the refusal is about (the one pinned, the host to select): the window offers to show them.</summary>
    public IReadOnlyList<string> FocusIds { get; } = [];

    /// <summary>The IFC class the refusal names (<c>{class}</c> in <see cref="UserMessage"/>), said in words by the window.</summary>
    public string? Class { get; }
}

/// <summary>
/// How geometry is built when a reader wants something other than what the
/// views show: an IFC export wants the bodies the openings have not cut, as
/// IFC writes the openings and subtracts them itself. Offered to producers
/// through <see cref="IServices"/>; absent, the views' geometry.
/// </summary>
/// <param name="Fine">The real section of a member (<see cref="ElementGeometry.FineShape"/>), as a view at LOD 400 draws it.</param>
/// <param name="Maquette">The vegetation as an architectural model's (<see cref="ElementGeometry.VegetationShape"/>, decision 818), as a view in the maquette style draws it.</param>
public sealed record GeometryOptions(bool CutOpenings = true, bool Fine = false, bool Maquette = false);

/// <summary>The body of a void (an IfcOpeningElement) in its host, for whoever writes it out; a service of the module that owns the host.</summary>
public interface IVoidShapes
{
    Solid? Shape(Entity opening, IModelView model);

    /// <summary>
    /// The opening's void as the IFC export writes it (forum topic 612): what its host's body less it leaves is the host's native
    /// cut body, <paramref name="hostCut"/>, so a reader measuring the voided body finds the native net volume (a door's reveals
    /// and rebates cut, the lintel over it kept). <see cref="Shape"/> when it cannot be worked out (no boolean library, a boolean
    /// that fails or leaves nothing), with what happened said in <paramref name="problems"/>; never throws for that.
    /// </summary>
    Solid? ExportShape(Entity opening, IModelView model, IServices services, ElementGeometry? hostCut, ICollection<string>? problems = null) => Shape(opening, model);

    /// <summary>
    /// The voids <paramref name="element"/> takes from openings other elements host (an opening cutting every wall it passes
    /// through, the forum's topic 64): each the opening's id and its body in the element. IFC wants an opening element per
    /// element voided, so each is written as an IfcOpeningElement of its own voiding this element.
    /// </summary>
    IEnumerable<(string OpeningId, Solid Body)> Through(Entity element, IModelView model) => [];
}

/// <summary>
/// A table a module offers as a schedule: its title, its columns and its rows (text); optionally what each row lists (an
/// element's id, null for a totals line, <see cref="HeadingKey"/> and its group for a group's heading), so what the user types
/// in a row stays with it while the model changes (decision 251).
/// </summary>
public sealed record ScheduleGrid(string Title, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, IReadOnlyList<string?>? Keys = null)
{
    /// <summary>
    /// A row whose key starts with this is a group's heading (decision 3320: a discipline's in the sheet index): its first cell's
    /// text drawn bold across the table, no column lines through it; a sort by a column keeps each group's rows under it.
    /// </summary>
    public const string HeadingKey = "heading:";

    /// <summary>
    /// The columns (by their place) whose repeated values merge (forum topic 121): consecutive rows with the same value show it
    /// once, in one cell spanning them, nested within the merged columns to its left. Null: none (every table made before).
    /// </summary>
    public IReadOnlyList<int>? Merge { get; init; }

    /// <summary>
    /// The columns (by their place) kept in the table but not drawn on sheets, nor so in their PDF and DXF (docs/plan-schedules-2.md
    /// S4, decision 4883): the editor shows them greyed, CSV and workbooks keep them. Null: none.
    /// </summary>
    public IReadOnlyList<int>? SheetHidden { get; init; }
}

/// <summary>A schedule another module fills (a planting schedule): the kind a schedule entity names, its label, and the table as the model is now.</summary>
public interface IScheduleSource
{
    string Kind { get; }
    string Label { get; }
    ScheduleGrid Grid(IQueryContext query);
    /// <summary>The table as <paramref name="schedule"/> (the schedule entity showing it) asks for it: its own options (a takeoff's grouping); by default the plain table.</summary>
    ScheduleGrid Grid(IQueryContext query, Entity schedule) => Grid(query);
    /// <summary>A value typed in a row's cell written into what the row lists (<paramref name="key"/>, from the grid's keys) under <paramref name="column"/>; false when that column is not the model's to write (the value is then kept on the schedule).</summary>
    bool Write(ICommandContext ctx, string key, string column, string? text) => false;
}

/// <summary>
/// The parts of an element a field schedule lists as its rows when it is set to (audit S1, decision 613): a plant of a planting,
/// a timber member of a framed roof or wall. <paramref name="Key"/> tells the part apart within its element (the row's key is
/// the element's id, <c>#</c>, it); <paramref name="Fields"/> are the part's own values, read before the element's own (any
/// field a part does not have, <c>storey.name</c>, <c>name</c>, is its element's). Worked out on every ask, never stored.
/// </summary>
public sealed record ElementPart(string Key, IReadOnlyDictionary<string, FieldValue> Fields)
{
    /// <summary>
    /// Where the part is in the model, when its source knows (world metres, its outline's corners; a window's sill, decision 736):
    /// a tag of the part (<c>part</c>) points its leader at their middle, and a click inside them in a view tags the part. Null: none.
    /// </summary>
    public IReadOnlyList<Vec3>? Points { get; init; }

    /// <summary>A part of its values, by their keys (case aside): a text, a number (shown as given), or a number and the text it is shown as.</summary>
    public static ElementPart Of(string key, params (string Field, object? Value)[] values)
    {
        var d = new Dictionary<string, FieldValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var (f, v) in values)
            d[f] = v switch
            {
                FieldValue fv => fv,
                string s => FieldValue.OfText(s),
                double n => new FieldValue(n, null),
                int i => new FieldValue(i, null),
                bool b => new FieldValue(b ? 1 : 0, b ? "yes" : "no"),
                _ => FieldValue.Missing,
            };
        return new ElementPart(key, d);
    }
}

/// <summary>
/// A kind of parts field schedules can list (<see cref="ElementPart"/>): its id (a schedule's <c>source</c>), its name, the
/// fields its parts have (for the pickers) and each element's parts. Several modules may give parts of the same id (the
/// timber of roofs, of timber-frame walls); a schedule lists them all.
/// </summary>
public interface IPartSource
{
    string Source { get; }
    string Label { get; }
    /// <summary>The fields its parts have: each key and a few words.</summary>
    IReadOnlyList<(string Key, string Label)> Fields { get; }
    /// <summary>The parts of <paramref name="element"/>; none when it is not an element of this source's.</summary>
    IEnumerable<ElementPart> PartsOf(IQueryContext query, Entity element);
    /// <summary>
    /// Parts whose owner a schedule does not list as an element (a bar drawn on a view is an annotation of it): each with the
    /// entity it is read through, listed after the elements' parts when the schedule's filter takes that entity (audit S1,
    /// the rebar's bars). None by default.
    /// </summary>
    IEnumerable<(Entity Owner, ElementPart Part)> LooseParts(IQueryContext query) => [];
}

/// <summary>
/// A field schedule a module ships (audit S1, decision 613): a template as a <c>.lapinschedule</c> holds it (its name, its
/// <c>fields</c> options, its columns of its own), offered beside the user's own. <paramref name="Kind"/>: the fixed schedule
/// it stands for, whose ribbon button now makes it (the id stays an alias: scripts and saved schedules of that kind still work).
/// </summary>
public sealed record ShippedScheduleTemplate(string Id, string Label, string? Kind, Func<JsonObject> Template)
{
    /// <summary>A template from its <c>fields</c> options written as JSON: named <paramref name="label"/>, as a <c>.lapinschedule</c> holds it.</summary>
    public static ShippedScheduleTemplate Of(string id, string label, string? kind, string fields) => new(id, label, kind, () => new JsonObject
    {
        ["format"] = "lapin-schedule", ["version"] = 1, ["name"] = label, ["fields"] = JsonNode.Parse(fields),
    });
}

/// <summary>
/// What a module draws as a single line at LOD 100 instead of its body (decision 405): a steel member's axis, from its start
/// to its end, world metres; null when the element is none of its.
/// </summary>
public interface IStickAxes
{
    (Vec3 A, Vec3 B)? StickOf(IModelView model, Entity element);
}

/// <summary>A drafted shape in the model (world metres): its points, curves in chords (<see cref="Chords"/>), whether it closes, its centre if it has one.</summary>
public sealed record DraftedRun(IReadOnlyList<Vec3> Points, bool Closed, Vec3? Centre = null);

/// <summary>
/// The drafted shapes a module draws on views (lines, polylines, rectangles, arcs, circles, a DXF's linework), placed in
/// the model the way the 3D view places them: on their view's plane (a plan's at its storey's level), a DXF's 3D lines at
/// their heights. What visual graphs read as drafting geometry (decision 534); null when the element is none of its.
/// </summary>
public interface IDraftedGeometry
{
    IReadOnlyList<DraftedRun>? RunsOf(IModelView model, IServices services, Entity element);
}
