using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The IFC class and properties of MEP elements (forum topic 451, Mike's post 7, point 1): a box, a device, a run, a carrier and
/// their types written as the IFC class, predefined type and object type the user chose (element.setIfcClass), keeping their own
/// class, role and GlobalId; standard sets of the class chosen; parameters and sets renamed; and a file written and read back
/// keeping them on the instance and on the type.
/// </summary>
public sealed class MepIfcClassTests
{
    static Fixture F() => new(new ArchitectureModule(), new MepModule());

    static JsonNode? Run(Fixture f, string command, JsonObject a) { f.Session.Execute(command, a, out var r); return r; }
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static Entity E(Fixture f, string id) => f.Model.Get(id)!;

    static string Device(Fixture f, JsonObject a)
    {
        a["storeyId"] = f.Storey;
        return (string)Run(f, "mep.placeDevice", a)!["id"]!;
    }

    static JsonObject Ifc(Fixture f, string id) => (JsonObject)f.Session.Query("element.ifcClass", new JsonObject { ["id"] = id })!;

    static List<JsonObject> Params(Entity e) => e.Attrs["params"] is JsonArray a ? [.. a.OfType<JsonObject>()] : [];

    [Fact]
    public void A_box_written_as_an_outlet_keeps_its_class_role_and_id_and_takes_the_outlets_set()
    {
        var f = F();
        var box = Device(f, new JsonObject { ["kind"] = "box3", ["x"] = 2, ["y"] = 0.4 });
        var type = DeviceTypes.TypeOf(f.Model, E(f, box))!;
        // The box's type is the one that says the class: on the box itself it is refused, on the type it goes to every box of it.
        Assert.ThrowsAny<Exception>(() => Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["class"] = "IfcOutlet" }));
        var q = Ifc(f, type.Id);
        Assert.Equal("IfcJunctionBox", (string?)q["native"]);
        Assert.True((bool)q["isType"]!);
        Assert.Contains(((JsonArray)q["classes"]!).OfType<JsonObject>(), c => (string?)c["class"] == "IfcOutlet" && ((JsonArray)c["predefined"]!).Any(p => (string?)p == "POWEROUTLET"));
        // A standard property of the box's class: its kind is IFC's.
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(type.Id), ["pset"] = "Pset_JunctionBoxTypeCommon", ["name"] = "NumberOfGangs", ["value"] = 3 });
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(type.Id), ["pset"] = "Mike_Data", ["name"] = "Circuit", ["kind"] = "text", ["value"] = "L1" });
        // An outlet's set is refused while it is a junction box.
        Assert.ThrowsAny<Exception>(() => Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(type.Id), ["pset"] = "Pset_OutletTypeCommon", ["name"] = "NumberOfSockets", ["value"] = 2 }));
        var r = Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(type.Id), ["class"] = "IfcOutlet", ["predefinedType"] = "POWEROUTLET" });
        // The junction box's set went (one value), the user's own stayed.
        Assert.Equal(1, (int)r!["removed"]!);
        Assert.Equal(["Mike_Data"], Params(E(f, type.Id)).Select(p => (string?)p["pset"]));
        var e = E(f, box);
        Assert.Equal("IfcJunctionBox", e.Class);
        Assert.Equal(Frames.Role, e.Str("role"));
        Assert.True(Nodes.IsNode(e));
        var eq = Ifc(f, box);
        Assert.Equal("IfcOutlet", (string?)eq["effective"]!["class"]);
        Assert.Equal("POWEROUTLET", (string?)eq["effective"]!["predefinedType"]);
        Assert.Equal(type.Id, (string?)eq["type"]!["id"]);
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(type.Id), ["pset"] = "Pset_OutletTypeCommon", ["name"] = "NumberOfSockets", ["value"] = 2 });
        // The box's own predefined type within the outlet's (the type's class it keeps); one not of it is refused.
        Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["predefinedType"] = "DATAOUTLET" });
        Assert.Equal("DATAOUTLET", (string?)Ifc(f, box)["effective"]!["predefinedType"]);
        Assert.ThrowsAny<Exception>(() => Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["predefinedType"] = "POWER" }));
        // Each change is one step: undone, the box is a data outlet no longer, then the type a junction box again with its set.
        f.Session.Undo();
        Assert.Null(IfcReclass.Own(E(f, box)));
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(IfcReclass.Own(E(f, type.Id)));
        Assert.Contains(Params(E(f, type.Id)), p => (string?)p["pset"] == "Pset_JunctionBoxTypeCommon");
    }

    [Fact]
    public void Classes_and_predefined_types_are_checked_and_user_defined_needs_its_object_type()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var box = f.Node(s, Frames.Role, 0, 0);
        var light = f.Node(s, "light", 3, 0);
        var run = f.Draw(s, MepFixture.Pts((0, 0), (3, 0)), new JsonObject { ["nodeId"] = box }, new JsonObject { ["nodeId"] = light });
        // Not a distribution element, and a node never a segment, a run never a node.
        Assert.ThrowsAny<Exception>(() => f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["class"] = "IfcWall" }));
        Assert.ThrowsAny<Exception>(() => f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["class"] = "IfcCableSegment" }));
        Assert.ThrowsAny<Exception>(() => f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(run), ["class"] = "IfcOutlet" }));
        // A wall is not one whose class is chosen here.
        Assert.ThrowsAny<Exception>(() => f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(f.Storey), ["class"] = "IfcOutlet" }));
        Assert.Null(f.Session.Query("element.ifcClass", new JsonObject { ["id"] = f.Storey }));
        Assert.ThrowsAny<Exception>(() => f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["class"] = "IfcSwitchingDevice", ["predefinedType"] = "USERDEFINED" }));
        f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["class"] = "IfcSwitchingDevice", ["predefinedType"] = "USERDEFINED", ["objectType"] = "Pull cord switch" });
        Assert.Equal(new IfcClassing("IfcSwitchingDevice", "USERDEFINED", "Pull cord switch"), IfcReclass.Own(f.Model.Get(box)!));
        // The run as a conduit: it is still a cable run of its system, drawn and measured as one.
        f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(run), ["class"] = "IfcCableCarrierSegment", ["predefinedType"] = "CONDUITSEGMENT" });
        var r = f.Model.Get(run)!;
        Assert.Equal("IfcCableSegment", r.Class);
        Assert.True(Runs.IsRun(r));
        Assert.Equal(new IfcClassing("IfcCableCarrierSegment", "CONDUITSEGMENT", null), IfcReclass.Resolved(f.Model, r));
        // IFC 4's carrier segment set has Reference and Status only (no NominalWidth: that is IFC 4.3's).
        Assert.ThrowsAny<Exception>(() => f.Run("element.setParam", new JsonObject { ["ids"] = Ids(run), ["pset"] = "Pset_CableCarrierSegmentTypeCommon", ["name"] = "NominalWidth", ["value"] = 0.025 }));
        f.Run("element.setParam", new JsonObject { ["ids"] = Ids(run), ["pset"] = "Pset_CableCarrierSegmentTypeCommon", ["name"] = "Reference", ["value"] = "C-25" });
        Assert.Equal("text", (string?)Params(f.Model.Get(run)!).Single()["kind"]);
        // Back to its own class: the attribute goes, and the carrier's set with it.
        var back = f.Run("element.setIfcClass", new JsonObject { ["ids"] = Ids(run), ["class"] = "", ["predefinedType"] = "" });
        Assert.Equal(1, (int)back!["removed"]!);
        Assert.Null(IfcReclass.Own(f.Model.Get(run)!));
        Assert.Null(IfcReclass.Resolved(f.Model, f.Model.Get(run)!));
    }

    [Fact]
    public void Parameters_and_sets_are_renamed_a_standard_one_only_to_its_own_names()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var box = f.Node(s, Frames.Role, 0, 0);
        f.Run("element.setParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Mike_Data", ["name"] = "Circuit", ["kind"] = "text", ["value"] = "L1" });
        f.Run("element.setParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Mike_Data", ["name"] = "Gangs", ["kind"] = "number", ["value"] = 3 });
        f.Run("element.setParam", new JsonObject { ["ids"] = Ids(box), ["name"] = "Note", ["kind"] = "text", ["value"] = "x" });
        f.Run("element.renameParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Mike_Data", ["name"] = "Circuit", ["to"] = "CircuitRef" });
        Assert.Contains(Params(f.Model.Get(box)!), p => (string?)p["name"] == "CircuitRef" && (string?)p["value"] == "L1" && (string?)p["pset"] == "Mike_Data");
        // A name the set has already is refused.
        Assert.ThrowsAny<Exception>(() => f.Run("element.renameParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Mike_Data", ["name"] = "CircuitRef", ["to"] = "Gangs" }));
        f.Run("element.renamePset", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Mike_Data", ["to"] = "Electrical_Data" });
        Assert.Equal(2, Params(f.Model.Get(box)!).Count(p => (string?)p["pset"] == "Electrical_Data"));
        // Into a standard set only with that set's names: CircuitRef is not the junction box's.
        Assert.ThrowsAny<Exception>(() => f.Run("element.renamePset", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Electrical_Data", ["to"] = "Pset_JunctionBoxTypeCommon" }));
        Assert.ThrowsAny<Exception>(() => f.Run("element.renamePset", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Electrical_Data", ["to"] = "Pset_MyOwn" }));
        f.Run("element.removeParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Electrical_Data", ["name"] = "CircuitRef" });
        f.Run("element.renameParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Electrical_Data", ["name"] = "Gangs", ["to"] = "NumberOfGangs" });
        f.Run("element.renamePset", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Electrical_Data", ["to"] = "Pset_JunctionBoxTypeCommon" });
        var gangs = Params(f.Model.Get(box)!).Single(p => (string?)p["pset"] == "Pset_JunctionBoxTypeCommon");
        Assert.Equal(("NumberOfGangs", "number", 3.0), ((string)gangs["name"]!, (string)gangs["kind"]!, (double)gangs["value"]!));
        // Within a standard set, a property renamed only to another of its own (ClearDepth: a length now).
        Assert.ThrowsAny<Exception>(() => f.Run("element.renameParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Pset_JunctionBoxTypeCommon", ["name"] = "NumberOfGangs", ["to"] = "Gangs" }));
        f.Run("element.renameParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Pset_JunctionBoxTypeCommon", ["name"] = "NumberOfGangs", ["to"] = "ClearDepth" });
        Assert.Equal("length", (string?)Params(f.Model.Get(box)!).Single(p => (string?)p["pset"] == "Pset_JunctionBoxTypeCommon")["kind"]);
        // The user's own set back to Lapin_Parameters.
        f.Run("element.renamePset", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Pset_JunctionBoxTypeCommon", ["to"] = "" });
        Assert.All(Params(f.Model.Get(box)!), p => Assert.Null((string?)p["pset"]));
    }

    [Fact]
    public void Ifc_writes_the_class_chosen_on_instance_and_type_and_a_file_read_back_keeps_them()
    {
        var f = F();
        var box = Device(f, new JsonObject { ["kind"] = "box3", ["x"] = 2, ["y"] = 0.4 });
        var type = DeviceTypes.TypeOf(f.Model, E(f, box))!;
        Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(type.Id), ["class"] = "IfcOutlet", ["predefinedType"] = "POWEROUTLET" });
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(type.Id), ["pset"] = "Pset_OutletTypeCommon", ["name"] = "NumberOfSockets", ["value"] = 2 });
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(box), ["pset"] = "Mike_Data", ["name"] = "Circuit", ["kind"] = "text", ["value"] = "L1" });
        Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(box), ["predefinedType"] = "USERDEFINED", ["objectType"] = "Floor box outlet" });
        // An untyped node, a switchboard by its predefined type (its class is the board's already, so none of its own is kept).
        var system = (string)E(f, box).Str("systemId")!;
        var board = (string)Run(f, "mep.placeNode", new JsonObject { ["systemId"] = system, ["role"] = "panel", ["x"] = 5, ["y"] = 0 })!["id"]!;
        Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(board), ["class"] = "IfcElectricDistributionBoard", ["predefinedType"] = "SWITCHBOARD" });
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(board), ["pset"] = "Pset_ElectricDistributionBoardTypeCommon", ["name"] = "Reference", ["value"] = "DB-1" });

        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "mep-classes.ifc", new IfcExportOptions());
        var bytes = ms.ToArray();
        var step = StepFile.Read(bytes);
        var outlet = Assert.Single(step.OfType("IFCOUTLET"));
        Assert.Equal(box, StepFile.Decode((string)outlet[0]!));
        Assert.Equal("USERDEFINED", ((StepEnum)outlet[8]!).Value);
        Assert.Equal("Floor box outlet", (string?)outlet[4]);
        var outletType = Assert.Single(step.OfType("IFCOUTLETTYPE"));
        Assert.Equal("POWEROUTLET", ((StepEnum)outletType[9]!).Value);
        Assert.Empty(step.OfType("IFCJUNCTIONBOX"));
        Assert.Empty(step.OfType("IFCJUNCTIONBOXTYPE"));
        var boards = step.OfType("IFCELECTRICDISTRIBUTIONBOARD").ToList();
        Assert.Contains(boards, b => StepFile.Decode((string)b[0]!) == board && ((StepEnum)b[8]!).Value == "SWITCHBOARD");
        var sets = step.OfType("IFCPROPERTYSET").Select(x => (string?)x[2]).ToList();
        Assert.Contains("Pset_OutletTypeCommon", sets);
        Assert.Contains("Mike_Data", sets);
        Assert.Contains("Pset_ElectricDistributionBoardTypeCommon", sets);

        var g = F();
        IfcImport.Run(g.Session, bytes, "mep-classes.ifc", null, out _);
        var back = g.Model.Get(box)!;
        Assert.Equal("IfcJunctionBox", back.Class);
        Assert.Equal(Frames.Role, back.Str("role"));
        Assert.Equal(new IfcClassing(null, "USERDEFINED", "Floor box outlet"), IfcReclass.Own(back));
        var backType = DeviceTypes.TypeOf(g.Model, back)!;
        Assert.Equal(type.Id, backType.Id);
        Assert.Equal(new IfcClassing("IfcOutlet", "POWEROUTLET", null), IfcReclass.Own(backType));
        Assert.Contains(Params(backType), p => (string?)p["pset"] == "Pset_OutletTypeCommon" && (string?)p["name"] == "NumberOfSockets");
        Assert.Contains(Params(back), p => (string?)p["pset"] == "Mike_Data" && (string?)p["value"] == "L1");
        var backBoard = g.Model.Get(board)!;
        Assert.Equal(new IfcClassing(null, "SWITCHBOARD", null), IfcReclass.Own(backBoard));
        Assert.Contains(Params(backBoard), p => (string?)p["pset"] == "Pset_ElectricDistributionBoardTypeCommon");
        // Written again, the same classes.
        using var again = new MemoryStream();
        IfcExport.Write(g.Session, again, "again.ifc", new IfcExportOptions());
        var step2 = StepFile.Read(again.ToArray());
        Assert.Single(step2.OfType("IFCOUTLET"));
        Assert.Single(step2.OfType("IFCOUTLETTYPE"));
    }

    /// <summary>
    /// The distribution sets as IFC4 ADD2 TC1 defines them (StandardPsets' comment has the pages): a few properties of each, with the
    /// kind they are held as, and names IFC 4 does not give the set refused.
    /// </summary>
    [Theory]
    [InlineData("Pset_JunctionBoxTypeCommon", "IfcJunctionBoxType", "NumberOfGangs:number ClearDepth:length IP_Code:text IsExternal:bool", "")]
    [InlineData("Pset_OutletTypeCommon", "IfcOutlet", "IsPluggableOutlet:bool NumberOfSockets:number", "")]
    [InlineData("Pset_SwitchingDeviceTypeCommon", "IfcSwitchingDevice", "SwitchFunction:text HasLock:bool Legend:text", "SetPoint")]
    [InlineData("Pset_ElectricDistributionBoardTypeCommon", "IfcElectricDistributionBoard", "Reference:text Status:text", "IsMain IsSkilledOperator")]
    [InlineData("Pset_LightFixtureTypeCommon", "IfcLightFixtureType", "TotalWattage:number MaximumPlenumSensibleLoad:number SensibleLoadToRadiant:number", "")]
    [InlineData("Pset_LampTypeCommon", "IfcLamp", "LampBallastType:text LampCompensationType:text ColorTemperature:number", "Spectrum")]
    [InlineData("Pset_ElectricFlowStorageDeviceTypeCommon", "IfcElectricFlowStorageDevice", "NominalSupplyVoltage:number ConnectedConductorFunction:text ModulesInSeries:number", "NominalSupplyVoltageOffset")]
    [InlineData("Pset_AudioVisualApplianceTypeCommon", "IfcAudioVisualAppliance", "Reference:text", "MediaSource AudioVolume")]
    [InlineData("Pset_AlarmTypeCommon", "IfcAlarm", "Status:text", "Condition")]
    [InlineData("Pset_UnitaryControlElementTypeCommon", "IfcUnitaryControlElement", "Status:text", "Mode")]
    [InlineData("Pset_CableCarrierSegmentTypeCommon", "IfcCableCarrierSegmentType", "Reference:text Status:text", "NominalWidth NominalHeight")]
    [InlineData("Pset_PipeSegmentTypeCommon", "IfcPipeSegment", "WorkingPressure:number NominalDiameter:length OuterDiameter:length", "PressureRange")]
    [InlineData("Pset_PipeFittingTypeCommon", "IfcPipeFitting", "PressureClass:number FittingLossFactor:number", "TemperatureRange")]
    [InlineData("Pset_DuctSegmentTypeCommon", "IfcDuctSegment", "Shape:text NominalDiameterOrWidth:length ReinforcementSpacing:length", "")]
    [InlineData("Pset_DuctFittingTypeCommon", "IfcDuctFitting", "PressureClass:number", "PressureRange")]
    public void Distribution_sets_hold_IFC4s_properties_only(string set, string ifcClass, string held, string refused)
    {
        foreach (var pk in held.Split(' '))
        {
            var (name, kind) = (pk.Split(':')[0], pk.Split(':')[1]);
            Assert.Equal((set, kind), StandardPsets.Check(ifcClass, set, name));
        }
        foreach (var name in refused.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            Assert.ThrowsAny<Exception>(() => StandardPsets.Check(ifcClass, set, name));
        Assert.ThrowsAny<Exception>(() => StandardPsets.Check("IfcWall", set, "Reference"));
    }
}
