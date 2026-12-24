using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// The light families of decision 515 (docs/plan-user-extensibility.md §5.6), made parts by decision 517 (docs/plan-studio-parametric.md
/// §9): a family is a part (<see cref="Parts"/>: a <c>LapinSolidType</c> carrying a definition), an object of a family a placed part.
/// The family commands were shortcuts onto the part ones; since the command triage of 24.12.2026 their old names are aliases
/// kept for one release (<see cref="IModuleRegistry.Alias"/>), and only <c>studio.families</c> and <c>studio.familyFromSketch</c>
/// stay. A <c>.lapinfamily</c> file is still read as a part (<see cref="Parts.RegisterFormats"/>, <c>library.import</c>); projects
/// saved with families are upgraded when they open (<see cref="FamilyPartUpgrade"/>).
/// </summary>
public static class Families
{
    /// <summary>The class a family is now: a part type.</summary>
    public const string Class = Parts.TypeClass;
    /// <summary>The class an object of a family is now: a placed part (a Studio solid).</summary>
    public const string InstanceClass = Parts.InstanceClass;
    public const string FileFormat = "lapin-family";
    public static readonly string[] Planes = Parts.Planes;
    public static readonly string[] ParamKinds = Parts.ParamKinds;

    public static void Register(IModuleRegistry r)
    {
        // The project's families: its parts that have a definition.
        r.Query("families", (q, _) => new JsonObject
        {
            ["families"] = new JsonArray(q.Model.OfClass(Class).Where(e => Parts.DefOf(e) != null).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Select(e => (JsonNode)new JsonObject
            {
                ["id"] = e.Id, ["name"] = e.Name, ["def"] = e.Attrs["def"]?.DeepClone(), ["uses"] = Parts.Uses(q.Model, e),
            }).ToArray()),
        });
        r.Command("familyFromSketch", "Family from sketch", (ctx, a) => Parts.FromSketch(ctx, a, "Family"));

        // The old family names, kept for one release (the command triage of 24.12.2026): each the part command it wrapped.
        r.Alias("familyPreview", "studio.partPreview");
        r.Alias("createFamily", "studio.createPart");
        r.Alias("updateFamily", "studio.updatePart");
        r.Alias("deleteFamily", "studio.deletePart");
        // catalogue description: Deprecated: use studio.placePart (familyId is its typeId).
        r.Alias("placeFamily", "studio.placePart", a =>
        {
            var o = (JsonObject)a.DeepClone();
            o.Remove("familyId");
            o["typeId"] = a["familyId"]?.DeepClone();
            return o;
        });
        r.Alias("setFamilyValues", "studio.setPartValues");
        // catalogue description: Deprecated: use studio.exportPart (it writes a .lapinpart, which library.import reads as a .lapinfamily was).
        r.Alias("exportFamily", "studio.exportPart");
        r.Alias("importFamily", "library.import");
    }
}
