using Lapin.Architecture;

namespace Lapin.Engine.Tests;

/// <summary>
/// Decision 1227: a door with no frame round its opening, its leaves carrying their own (Revit's storefront doors in curtain wall cells):
/// the leaves fill the opening from side to side and from the floor to the head; no jambs, head or threshold.
/// </summary>
public class DoorWithoutFrameTests
{
    /// <summary>1.6 × 2.2 m, two leaves 44 mm thick meeting butt 4 mm apart, each a frame 60 mm wide round 20 mm glass.</summary>
    static JoinerySpec Pair() => JoinerySpec.DefaultDoor("Storefront") with
    {
        Width = 1.6, Height = 2.2, Threshold = 0, NoFrame = true,
        Sash = new JoinerySash(0.06, 0.06, 0.044, 0.02),
        Frame = new JoineryFrame(0.044, 0.05, 0.05, 0.05, 0),
        Columns = [1, 1], Rows = [1], Mullions = [0],
        Panels = [new JoineryPanel(0, 0, "swing-left", Glazed: true, Infill: "glass"), new JoineryPanel(1, 0, "swing-right", Glazed: true, Infill: "glass")],
        Meeting = new JoineryMeeting("butt", Bolts: false, Gap: 0.004),
        Hardware = new JoineryHardware("none"),
    };

    [Fact]
    public void Its_leaves_fill_the_opening_and_nothing_frames_it()
    {
        var s = Pair();
        Assert.Null(Joinery.Problem(s));
        Assert.Equal(new CellRect(-0.8, 0.8, 0, 2.2), Joinery.InnerRect(s));
        Assert.Equal((1.6, 2.2), Joinery.ClearOpening(s));
        var boxes = Joinery.Boxes(s);
        Assert.DoesNotContain(boxes, b => b.Role == "frame");
        // Each leaf one piece round its glass: the left from −0.8 to −0.002 (half the gap short of the middle), 2.2 m high, 44 mm thick.
        var leaves = boxes.Where(b => b.Role == "leaf").OrderBy(b => b.Min.X).ToList();
        Assert.Equal(2, leaves.Count);
        Assert.Equal((-0.8, -0.002, 0, 2.2), (leaves[0].Min.X, Math.Round(leaves[0].Max.X, 6), leaves[0].Min.Z, leaves[0].Max.Z));
        Assert.Equal((-0.022, 0.022), (Math.Round(leaves[0].Min.Y, 6), Math.Round(leaves[0].Max.Y, 6)));
        Assert.Equal(0.002, leaves[1].Min.X, 6);
        Assert.NotNull(leaves[0].Holes);
        // Its glass 60 mm in from the leaf's edges, 20 mm thick.
        var glass = boxes.Where(b => b.Role == "glass").OrderBy(b => b.Min.X).First();
        Assert.Equal((-0.74, -0.062, 0.06, 2.14), (Math.Round(glass.Min.X, 6), Math.Round(glass.Max.X, 6), Math.Round(glass.Min.Z, 6), Math.Round(glass.Max.Z, 6)));
        Assert.Equal(0.02, glass.Max.Y - glass.Min.Y, 6);
        // The same type framed (as before): jambs and a head, the leaves inside them.
        var framed = Joinery.Boxes(s with { NoFrame = null });
        Assert.Contains(framed, b => b.Role == "frame");
        Assert.Equal(-0.75, framed.Where(b => b.Role == "leaf").Min(b => b.Min.X), 6);
    }

    [Fact]
    public void Only_a_rectangle_of_leaves_goes_without_a_frame()
    {
        var s = Pair();
        Assert.Equal("Only a door goes without a frame: a window's sashes close on theirs.", Joinery.Problem(s with { Kind = "window" }));
        Assert.Equal("A door without a frame has its leaves meet with no mullion between them.", Joinery.Problem(s with { Mullions = null }));
        Assert.Equal("A door without a frame is all leaves: no fixed panes or sashes.",
            Joinery.Problem(s with { Panels = [new JoineryPanel(0, 0, "swing-left"), new JoineryPanel(1, 0, "fixed")] }));
        Assert.Equal("A door without a frame has its leaves in one row.", Joinery.Problem(s with { Rows = [1, 1] }));
    }
}
