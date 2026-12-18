using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The name of a storey made over another (the shell's *Add storey above*, decision 3885): the project's own convention goes
/// on, or null for storey.create's "Level N".
/// </summary>
public class StoreyNamesTests
{
    [Theory]
    // The app's English words (new projects, the start screen's templates).
    [InlineData("Ground floor", "First floor")]
    [InlineData("First floor", "Second floor")]
    [InlineData("Second floor", "Third floor")]
    [InlineData("Nineteenth floor", "Twentieth floor")]
    [InlineData("Ground Floor", "First Floor")]
    [InlineData("ground floor", "first floor")]
    [InlineData("GROUND FLOOR", "FIRST FLOOR")]
    [InlineData("First storey", "Second storey")]
    [InlineData(" Ground floor ", "First floor")]
    // Romanian.
    [InlineData("Parter", "Etaj 1")]
    [InlineData("PARTER", "ETAJ 1")]
    [InlineData("P", "E1")]
    // A number counted up.
    [InlineData("Level 1", "Level 2")]
    [InlineData("Level 0", "Level 1")]
    [InlineData("Level 9", "Level 10")]
    [InlineData("Floor 2", "Floor 3")]
    [InlineData("Etaj 1", "Etaj 2")]
    [InlineData("Etajul 3", "Etajul 4")]
    [InlineData("E1", "E2")]
    [InlineData("+1", "+2")]
    [InlineData("L01", "L02")]
    [InlineData("Level-1", "Level-2")]
    [InlineData("Etaj 1 (+3.00)", "Etaj 2 (+3.00)")]
    public void The_next_name_follows_the_convention(string below, string above) => Assert.Equal(above, StoreyNames.Above(below));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Roof")]
    [InlineData("Mansardă")]
    [InlineData("Twentieth floor")]
    [InlineData("Ground")]
    [InlineData("-1")]
    [InlineData("Basement -1")]
    [InlineData("+3.00")]
    public void Otherwise_none(string? below) => Assert.Null(StoreyNames.Above(below));

    [Fact]
    public void A_name_taken_already_is_not_given()
    {
        Assert.Null(StoreyNames.Above("Ground floor", ["Foundations", "first floor"]));
        Assert.Equal("Level 3", StoreyNames.Above("Level 2", ["Level 1", "Level 2"]));
    }
}
