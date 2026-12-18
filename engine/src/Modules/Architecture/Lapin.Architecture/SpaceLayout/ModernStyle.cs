using System.Text.Json.Nodes;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// The built-in <c>Modern</c> layout style (docs/plan-shell-volume.md §2.5, decision 3812): a contemporary house from the same
/// layout. A flat roof behind a parapet (<c>roof.parapet</c>), walls of 380 thermal blocks in a light render, the double heights'
/// façades glass (<c>doubleHeights.facade</c>), a living room glazed floor to ceiling toward the garden (sliding panoramic windows on its south side, else the first façade it has), a kitchen's
/// wide window over the worktop, tall narrow windows in the bedrooms and offices with a fixed pane below as their guard, a
/// strip window high in the baths, an entrance door 1.20 × 2.40 under a flat canopy, dark anthracite frames, glass railings on
/// the terraces and round the double heights; the terraces the upper storeys leave are built. Plain rules, as a project's style
/// is: saved under another name it is the user's to change (sizes and shares indicative).
/// </summary>
public static class ModernStyle
{
    public const string Name = "Modern";

    public const string PanoramicTypeName = "Panoramic sliding window 3000×2500", HorizontalTypeName = "Horizontal window 2400×1200",
        TallTypeName = "Tall window 1000×2300", StripTypeName = "Strip window 1200×500", EntranceTypeName = "Entrance door 1200×2400";

    /// <summary>Anthracite (RAL 7016-like) frames, the glass as Lapin's, an oak entrance leaf.</summary>
    const string Anthracite = "#383e42", Glass = "#9cc8e8", Oak = "#a47148";

    /// <summary>Its frames' colour, as its card shows it (its types carry it; its rules have no <c>frame</c>, so its build is as before).</summary>
    public const string Frame = Anthracite;

    public static JsonObject Rules() => new()
    {
        ["types"] = new JsonObject
        {
            ["shell"] = new JsonObject
            {
                ["name"] = "Rendered thermal block 415",
                ["layers"] = new JsonArray(
                    Layer("White render", 0.02), Layer("Thermal masonry block", 0.38, core: true), Layer("Interior plaster", 0.015)),
            },
            ["structural"] = 0.25,
            ["partition"] = 0.10,
        },
        ["glazing"] = 0.2,
        ["windowType"] = TallTypeName,
        ["smallWindowType"] = StripTypeName,
        ["entranceType"] = EntranceTypeName,
        ["openings"] = new JsonObject
        {
            ["living"] = new JsonArray(
                new JsonObject { ["defaults"] = "doors" },
                new JsonObject { ["kind"] = "window", ["type"] = PanoramicTypeName, ["glazing"] = 0.3, ["facade"] = new JsonArray("S", "W", "E", "N") }),
            ["kitchen"] = new JsonArray(
                new JsonObject { ["defaults"] = "doors" },
                new JsonObject { ["kind"] = "window", ["type"] = HorizontalTypeName, ["glazing"] = 0.2, ["facade"] = new JsonArray("S", "E", "W", "N") }),
        },
        ["railing"] = new JsonObject { ["style"] = "glass", ["height"] = 1.0, ["profile"] = "round", ["barSize"] = 0.04, ["postSize"] = 0.02, ["postSpacing"] = 3 },
        ["terraces"] = "build",
        ["outdoor"] = new JsonObject { ["terrace"] = new JsonObject { ["edge"] = "railing" } },
        ["doubleHeights"] = new JsonObject { ["facade"] = "glazed" },
        ["roof"] = new JsonObject { ["kind"] = "flat", ["parapet"] = 0.6 },
    };

    static JsonObject Layer(string material, double thickness, bool core = false) => new() { ["material"] = material, ["thickness"] = thickness, ["core"] = core };

    /// <summary>The style's door and window types by name (made in the project on first use, as the defaults' are); null for another name.</summary>
    public static JoinerySpec? JoineryType(string name)
    {
        var (frame, sash, profile) = Lapin.Architecture.Joinery.ProfileSystems["aluminium"];
        var colors = new JoineryColors(Anthracite, Glass, Anthracite);
        JoinerySpec Window(string n, string mark, double w, double h, double sill) => JoinerySpec.DefaultWindow(n) with
        {
            Mark = mark, Width = w, Height = h, SillHeight = sill, Frame = frame, Sash = sash with { Glazing = "4-16-4-16-4" }, Profile = profile,
            Colors = colors, ThermalTransmittance = 0.9, Style = "modern",
        };
        return name switch
        {
            // Floor to ceiling: a fixed pane and one lifting and sliding over it, no boards, a flush sill.
            PanoramicTypeName => Window(name, "PW", 3.0, 2.5, 0) with
            {
                Columns = [1, 1], Rows = [1], Panels = [new(0, 0, "fixed"), new(1, 0, "sliding-right")], Board = new JoineryBoard(0, 0),
                Frame = frame with { Depth = 0.16 },
            },
            // Over the worktop (sill 1.10), its top with the others' at 2.30 over the floor's line: a fixed pane between two that tilt and turn.
            HorizontalTypeName => Window(name, "HW", 2.4, 1.2, 1.1) with
            {
                Columns = [1, 2, 1], Rows = [1], Panels = [new(0, 0, "tilt-turn-left"), new(1, 0, "fixed"), new(2, 0, "tilt-turn-right")],
            },
            // From 0.20 over the floor to 2.50: a fixed pane below (the guard, 0.80) and a sash over it.
            TallTypeName => Window(name, "TW", 1.0, 2.3, 0.2) with
            {
                Columns = [1], Rows = [0.8, 1.5], Panels = [new(0, 0, "fixed"), new(0, 1, "tilt-turn-left")], Board = new JoineryBoard(0.05, 0.05),
            },
            // High in a bath (sill 1.90), hopper.
            StripTypeName => Window(name, "SW", 1.2, 0.5, 1.9) with { Columns = [1], Rows = [1], Panels = [new(0, 0, "tilt-turn-left")] },
            EntranceTypeName => JoinerySpec.DefaultDoor(name) with
            {
                Mark = "ED", Width = 1.2, Height = 2.4, IsExternal = true, Threshold = 0.02, ThermalTransmittance = 1.0,
                Frame = new JoineryFrame(0.11, 0.06, 0.06, 0.06, 0), Colors = new JoineryColors(Anthracite, Glass, Oak),
                Hardware = new JoineryHardware("pull", Color: "#2a2d30"),
                Details = new JoineryDetails(Canopy: new JoineryCanopy(On: true, Projection: 1.2, Thickness: 0.12, Overhang: 0.3, Rise: 0.3, Slope: 0, Color: Anthracite)),
                Style = "modern",
            },
            _ => null,
        };
    }
}
