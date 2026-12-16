using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>The shell's rooms (docs/plan-shell-volume.md §2.4, decision 3671; stage 4): its programme and the cells assigned to it.</summary>
public static class ShellRooms
{
    /// <summary>The shell's programme entries, as the space layout reads them.</summary>
    public static List<LayoutSpace> Programme(JsonObject spec) => [];

    /// <summary>The lines the shell adds after its storeys: its needs and edges.</summary>
    public static IEnumerable<string> Lines(ShellRead read) => [];
}
