using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Whether the project's IFC exports write an IfcOwnerHistory (forum topic 387, GitHub issue 138, decision 1198): kept on the
/// project (<c>ifcOwnerHistory</c>), off unless set, so the choice made in the export dialog comes back with the project. IFC4
/// leaves OwnerHistory optional; some readers (CYPECAD MEP 2027.a, with spaces in the file) stop without it.
/// </summary>
public static class IfcOwnerHistorySetting
{
    public const string Key = "ifcOwnerHistory";

    public static bool Of(IModelView m) => Spatial.Project(m)?.Bool(Key) == true;

    public static void Register(IModuleRegistry r)
    {
        r.Command("project.setIfcOwnerHistory", "IFC owner history", (ctx, a) =>
        {
            var on = (bool?)a["on"] ?? throw new CommandException("Say on: true or false.");
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            if (project.Bool(Key) == on) return null;
            var pa = project.CloneAttrs();
            if (on) pa[Key] = true;
            else pa.Remove(Key);
            ctx.Replace(project.With(attrs: pa));
            return null;
        });
    }
}
