using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Host;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The engine's error contract (audit 24.12.2026, P16b): a refusal's stable code, a user message without ids or IFC class names,
/// the elements it is about, and the engine's own text kept as the detail and as the reply's <c>error</c>, which every older
/// reader (scripts, the MCP bridge, the guide's scenes) goes on reading.
/// </summary>
public class ErrorContractTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static JsonObject Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString(), Caller.Local);
        return (JsonObject)JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
    }

    static JsonObject Execute(EngineDispatcher d, string command, JsonObject args) =>
        Call(d, "doc.execute", new JsonObject { ["command"] = command, ["args"] = args });

    static bool Internal(string text) => text.Contains("Ifc", StringComparison.Ordinal) || System.Text.RegularExpressions.Regex.IsMatch(text, @"[0-9A-Za-z_$]{22}");

    [Fact]
    public void Every_code_is_kebab_case_and_listed_once()
    {
        Assert.Equal(Refusal.Codes.Count, Refusal.Codes.Distinct().Count());
        Assert.All(Refusal.Codes, c => Assert.Matches("^[a-z]+(-[a-z]+)*$", c));
        Assert.InRange(Refusal.Codes.Count, 5, 16);
    }

    [Fact]
    public void A_missing_or_wrong_class_id_is_not_found_or_wrong_kind_its_detail_as_before()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        var gone = Assert.Throws<CommandException>(() => Spatial.Require(f.Model, "0aBcDeFgHiJkLmNoPqRsTu", IfcClass.BuildingStorey));
        Assert.Equal(Refusal.NotFound, gone.Code);
        Assert.Equal("There is no IfcBuildingStorey 0aBcDeFgHiJkLmNoPqRsTu.", gone.Message);
        Assert.False(Internal(gone.UserMessage!));
        Assert.Equal(IfcClass.BuildingStorey, gone.Class);

        var wrong = Assert.Throws<CommandException>(() => Spatial.Require(f.Model, wall, IfcClass.BuildingStorey));
        Assert.Equal(Refusal.WrongKind, wrong.Code);
        Assert.Equal($"There is no IfcBuildingStorey {wall}.", wrong.Message);
        Assert.Equal([wall], wrong.FocusIds);
        Assert.Contains("{name}", wrong.UserMessage);
        Assert.False(Internal(wrong.UserMessage!));
    }

    [Fact]
    public void A_pinned_element_is_refused_pinned_and_names_itself_as_the_focus()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(wall) });
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var o = Execute(d, "element.delete", new JsonObject { ["ids"] = new JsonArray(wall) });
        // The older readers' text, unchanged.
        Assert.Contains("is pinned: unpin it first", (string)o["error"]!);
        Assert.Equal(Refusal.Pinned, (string?)o["code"]);
        Assert.Equal(Refusal.PinnedMessage, (string?)o["userMessage"]);
        Assert.Equal(wall, (string?)o["focusIds"]![0]);
        Assert.Equal((string)o["error"]!, (string?)o["detail"]);
    }

    [Fact]
    public void Common_texts_take_their_code_and_others_carry_none()
    {
        Assert.Equal(Refusal.NoProject, new CommandException("The model has no project.").Code);
        Assert.Equal(Refusal.NotFound, new CommandException("There is no such view.").Code);
        Assert.Equal(Refusal.NothingSelected, new CommandException("Select what to pin.").Code);
        Assert.Equal(Refusal.NothingSelected, new CommandException("Which wall?").Code);
        Assert.Equal(Refusal.InvalidArgument, new CommandException("height is a number.").Code);
        Assert.Equal(Refusal.HostOnly, new CommandException("Only the host can do that.").Code);
        Assert.Equal(Refusal.Locked, new CommandException("The layer „A-WALL” is locked.").Code);
        Assert.Equal(Refusal.NothingToPaste, new CommandException("The clip holds nothing to paste.").Code);
        Assert.Equal(Refusal.Pinned, new CommandException("The view is pinned to the sheet: unpin it first.").Code);
        Assert.Null(new CommandException("A wall needs two different ends.").Code);
        // Its text is what the user reads: no user message of its own.
        Assert.Null(new CommandException("Select what to pin.").UserMessage);
    }

    [Fact]
    public void A_reply_without_a_code_stays_as_it_was()
    {
        var f = F();
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var o = Execute(d, "no.suchCommand", []);
        // A known kind of text: its code, its text as the user message.
        Assert.Equal(Refusal.InvalidArgument, (string?)o["code"]);
        Assert.Equal((string?)o["error"], (string?)o["userMessage"]);
        Assert.Null(o["focusIds"]);
        // A text Lapin does not know the kind of: the reply as it always was, its error alone.
        var raw = Reply.Failed(1, new CommandException("A wall of this shape is not made yet."));
        Assert.Equal("A wall of this shape is not made yet.", raw.Error);
        Assert.Null(raw.Code);
        Assert.Null(raw.UserMessage);
        Assert.Null(raw.Detail);
        var ok = Execute(d, "architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 3, ["y2"] = 0 });
        Assert.Null(ok["error"]);
        Assert.Null(ok["code"]);
    }

    [Fact]
    public void A_missing_id_in_a_command_is_not_found_in_the_reply()
    {
        var f = F();
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var o = Execute(d, "element.moveToStorey", new JsonObject { ["ids"] = new JsonArray("0aBcDeFgHiJkLmNoPqRsTu"), ["storeyId"] = f.Storey });
        Assert.Equal(Refusal.NotFound, (string?)o["code"]);
        Assert.Equal("There is no 0aBcDeFgHiJkLmNoPqRsTu.", (string?)o["error"]);
        Assert.False(Internal((string)o["userMessage"]!));
    }

    [Fact]
    public void A_malformed_argument_is_invalid_with_the_argument_in_the_detail_only()
    {
        var e = Assert.Throws<CommandException>(() => Args.Number(new JsonObject(), "height"));
        Assert.Equal(Refusal.InvalidArgument, e.Code);
        Assert.Equal("Missing height.", e.Message);
        Assert.DoesNotContain("height", e.UserMessage);
    }

    [Fact]
    public void A_door_copied_without_its_wall_is_refused_hosted_focusing_the_wall()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var e = Assert.Throws<CommandException>(() => f.Session.Query("clip.copy", new JsonObject { ["ids"] = new JsonArray(door) }));
        Assert.Equal(Refusal.Hosted, e.Code);
        Assert.Equal(wall, e.FocusIds[0]);
        Assert.Contains("{name}", e.UserMessage);
    }
}

/// <summary>"Why is it like this?" in Properties (audit P18): <c>element.why</c>, derived on every ask.</summary>
public class ElementWhyTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static List<JsonObject> Why(Fixture f, string id, string? view = null)
    {
        var a = new JsonObject { ["ids"] = new JsonArray(id) };
        if (view != null) a["viewId"] = view;
        var o = (JsonObject)f.Session.Query("element.why", a)!;
        return [.. o["items"]![0]!["reasons"]!.AsArray().OfType<JsonObject>()];
    }

    static JsonObject Kind(List<JsonObject> reasons, string kind) => Assert.Single(reasons, r => (string?)r["kind"] == kind);

    [Fact]
    public void An_element_hidden_in_the_view_says_so_and_its_action_shows_it_again()
    {
        var f = F();
        var a = f.Wall(0, 0, 10, 0);
        var plan = "plan:" + f.Storey;
        Assert.DoesNotContain(Why(f, a, plan), r => ((string)r["kind"]!).StartsWith("hidden", StringComparison.Ordinal));
        var view = (string)f.Run("view.hideElements", new JsonObject { ["viewId"] = plan, ["ids"] = new JsonArray(a) })!["id"]!;
        var hidden = Kind(Why(f, a, view), "hidden-element");
        var action = hidden["action"]!.AsObject();
        f.Run((string)action["command"]!, (JsonObject)action["args"]!.DeepClone());
        Assert.DoesNotContain(Why(f, a, view), r => (string?)r["kind"] == "hidden-element");
    }

    [Fact]
    public void A_category_turned_off_is_named_and_shown_again_keeping_the_rest_of_its_row()
    {
        var f = F();
        var a = f.Wall(0, 0, 10, 0);
        var plan = "plan:" + f.Storey;
        f.Run("view.graphics", new JsonObject { ["id"] = "3d", ["category"] = "walls", ["value"] = new JsonObject { ["hidden"] = true, ["lineColor"] = "#ff0000" } });
        var r = Kind(Why(f, a, "3d"), "hidden-category");
        Assert.Equal("walls", (string?)r["args"]!["category"]);
        var action = r["action"]!.AsObject();
        Assert.Equal("view.graphics", (string?)action["command"]);
        f.Run("view.graphics", (JsonObject)action["args"]!.DeepClone());
        Assert.DoesNotContain(Why(f, a, "3d"), x => (string?)x["kind"] == "hidden-category");
        // The resolver and the answer agree: shown again, its colour kept.
        var vg = VisibilityGraphics.Of(f.Model, GraphicsSets.As3dView(f.Model));
        Assert.False(vg.Hides(f.Model.Get(a)!));
        Assert.Equal("#ff0000", (string?)vg.Graphics!["categories"]!["walls"]!["lineColor"]);
        _ = plan;
    }

    [Fact]
    public void A_wall_in_a_plan_is_cut_and_a_low_one_is_seen_from_above()
    {
        var f = F();
        var tall = f.Wall(0, 0, 10, 0, height: 3);
        var low = f.Wall(0, 5, 10, 5, height: 0.6);
        var plan = "plan:" + f.Storey;
        Assert.NotNull(Kind(Why(f, tall, plan), "cut")["args"]!["height"]);
        Kind(Why(f, low, plan), "below-cut");
    }

    [Fact]
    public void Pinned_reference_and_failed_builds_are_said_with_their_way_out()
    {
        var f = F();
        var a = f.Wall(0, 0, 10, 0);
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(a) });
        var pinned = Kind(Why(f, a), "pinned");
        Assert.Equal("element.pin", (string?)pinned["action"]!["command"]);
        Assert.False((bool)pinned["action"]!["args"]!["pinned"]!);
    }

    [Fact]
    public void A_free_end_that_does_not_join_automatically_is_said_and_switched_back_on()
    {
        var f = F();
        var a = f.Wall(0, 0, 10, 0);
        f.Run("element.setAutoJoin", new JsonObject { ["ids"] = new JsonArray(a), ["start"] = false });
        var r = Kind(Why(f, a), "join-auto-off");
        Assert.Equal("Its start does not join automatically.", (string?)r["text"]);
        f.Run((string)r["action"]!["command"]!, (JsonObject)r["action"]!["args"]!.DeepClone());
        Assert.DoesNotContain(Why(f, a), x => (string?)x["kind"] == "join-auto-off");
    }

    [Fact]
    public void A_wall_ending_on_another_storeys_wall_says_why_they_are_not_joined()
    {
        var f = F();
        var a = f.Wall(0, 0, 10, 0);
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1" })!["id"]!;
        var b = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = upper, ["x1"] = 10, ["y1"] = 0, ["x2"] = 10, ["y2"] = 8 })!["id"]!;
        var r = Kind(Why(f, b), "join-other-storey");
        Assert.StartsWith("Its start meets", (string?)r["text"]);
        Assert.Equal(f.Model.Get(a)!.Name, (string?)r["args"]!["other"]);
    }

    [Fact]
    public void Another_storeys_element_in_a_plan_names_its_storey()
    {
        var f = F();
        var plan = "plan:" + f.Storey;
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1" })!["id"]!;
        var b = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = upper, ["x1"] = 0, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        var r = Kind(Why(f, b, plan), "other-storey");
        Assert.Equal("Level 1", (string?)r["args"]!["storey"]);
        Assert.Equal(upper, (string?)r["action"]!["storeyId"]);
    }

    [Fact]
    public void Every_reason_text_is_a_phrase_without_ids_or_classes()
    {
        var f = F();
        var a = f.Wall(0, 0, 10, 0);
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(a) });
        f.Run("element.setAutoJoin", new JsonObject { ["ids"] = new JsonArray(a), ["end"] = false });
        foreach (var r in Why(f, a, "plan:" + f.Storey))
        {
            var text = (string)r["text"]!;
            Assert.DoesNotContain("Ifc", text);
            Assert.DoesNotMatch(@"[0-9A-Za-z_$]{22}", text);
        }
    }
}
