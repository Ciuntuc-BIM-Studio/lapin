using System.Text.Json.Nodes;
using Lapin.Architecture.Shell;
using Lapin.Model;

namespace Lapin.Engine.Tests;

/// <summary>
/// A shell as a project saved before the guard has it (docs/plan-shell-simple.md §2.3, decision 3842): its last build not marked
/// <c>built.guard</c>, so its elements could still be edited by hand. The tests of the hand edits taken back (decisions 3756,
/// 3770, 3771) and of the conflict question make their edits through <see cref="ByHand"/>, as an older project's user did.
/// </summary>
static class ShellLegacy
{
    /// <summary>Every shell's build made unguarded (outside any command, as a file saved before the guard reads).</summary>
    public static void Unguard(Fixture f)
    {
        f.Session.Edit("an older project", edit =>
        {
            foreach (var shell in edit.Model.OfClass(ShellModel.Class).ToList())
                if (shell.Attrs["built"] is JsonObject built && built.ContainsKey("guard"))
                {
                    var attrs = shell.CloneAttrs();
                    ((JsonObject)attrs["built"]!).Remove("guard");
                    edit.Replace(shell.With(attrs: attrs));
                }
        });
    }

    /// <summary>A command made by hand on what an unguarded (older) shell built.</summary>
    public static JsonNode? ByHand(Fixture f, string command, JsonObject args)
    {
        Unguard(f);
        return f.Run(command, args);
    }
}
