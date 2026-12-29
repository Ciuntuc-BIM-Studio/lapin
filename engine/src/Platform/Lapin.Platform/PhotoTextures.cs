using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Whether the project's materials without a texture of their own show a photographed texture set in 3D and in the render (forum
/// topic 660, item 4; decision 5083): brick, concrete, plaster, wood, tiles, stone, metal, earth, roof tiles, gravel… each the set
/// Lapin ships for its kind, tinted to the material's colour, in place of the texture drawn in code. Kept on the project
/// (<c>photoTextures</c>), so everyone sharing it sees the same: a new project has it on; a project saved before has none (off), so it
/// shows the drawn textures it always showed until it is turned on. It changes only what the 3D view and the render draw: the model,
/// its drawings, exports and quantities stay as they are, and nothing is copied into the project (the sets are the app's, a higher
/// resolution fetched for the render).
/// </summary>
public static class PhotoTextures
{
    public const string Key = "photoTextures";

    public static bool On(IModelView m) => On(Spatial.Project(m));

    public static bool On(Entity? project) => project?.Attrs[Key] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public static void Register(IModuleRegistry r)
    {
        // {on: bool} → null. One undo step.
        r.Command("project.setPhotoTextures", "Photographed textures", (ctx, a) =>
        {
            var on = a["on"] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue<bool>(out var b) ? b : throw new CommandException("Say on: true or false.");
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var pa = project.CloneAttrs();
            pa[Key] = on;
            ctx.Replace(project.With(attrs: pa));
            return null;
        });
    }
}
