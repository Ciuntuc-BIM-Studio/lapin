using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The standard sets' values written as IFC 4 types each property (StandardPsetTypes, from IFC4 ADD2 TC1's PSD-XML): an integer
/// as IfcInteger, a power as IfcPowerMeasure in watts, an enumerated Status as an IfcPropertyEnumeratedValue, a boolean as
/// IfcBoolean, a logical as IfcLogical; a file read back keeps the values as they were, and written again types them the same.
/// And the class chosen for an element or its type (IfcReclass) is the one the mesh exports and the layers by IFC class read.
/// </summary>
public sealed class PsetTypesTests
{
    static Fixture F() => new(new ArchitectureModule(), new MepModule());

    static JsonNode? Run(Fixture f, string command, JsonObject a) { f.Session.Execute(command, a, out var r); return r; }
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    static string Device(Fixture f, double x, string kind = "box3") => (string)Run(f, "mep.placeDevice", new JsonObject { ["storeyId"] = f.Storey, ["kind"] = kind, ["x"] = x, ["y"] = 0.4 })!["id"]!;

    static List<JsonObject> Params(Entity e) => e.Attrs["params"] is JsonArray a ? [.. a.OfType<JsonObject>()] : [];

    static byte[] Export(Fixture f)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "types.ifc", new IfcExportOptions());
        return ms.ToArray();
    }

    /// <summary>The properties of <paramref name="setName"/> on the entity of GlobalId <paramref name="gid"/> (an element by its rels, a type by its HasPropertySets).</summary>
    static Dictionary<string, StepEntity> Props(StepFile step, string gid, string setName)
    {
        var owner = step.Entities.Values.First(x => x.Args.Count > 0 && x[0] is string g && StepFile.Decode(g) == gid && x.Type != "IFCPROPERTYSET");
        var sets = step.OfType("IFCRELDEFINESBYPROPERTIES").Where(r => (r[4] as List<object?> ?? []).Contains(new StepRef(owner.Id))).Select(r => step.Get(r[5])!).ToList();
        if (owner.Type.EndsWith("TYPE", StringComparison.Ordinal) && owner[5] is List<object?> has) sets.AddRange(has.Select(h => step.Get(h)!));
        var set = sets.First(s => s.Type == "IFCPROPERTYSET" && (string?)s[2] == setName);
        return (set[4] as List<object?> ?? []).Select(p => step.Get(p)!).ToDictionary(p => (string)p[0]!, p => p);
    }

    static StepTyped Value(StepEntity p) => Assert.IsType<StepTyped>(p[2]);

    [Fact]
    public void Standard_sets_are_written_as_IFC4_types_them_and_read_back_unchanged()
    {
        var f = F();
        var box = Device(f, 2);
        var type = DeviceTypes.TypeOf(f.Model, f.Model.Get(box)!)!;
        Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(type.Id), ["class"] = "IfcLightFixture", ["predefinedType"] = "DIRECTIONSOURCE" });
        void Set(string id, string pset, string name, JsonNode value) => Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(id), ["pset"] = pset, ["name"] = name, ["value"] = value });
        Set(type.Id, "Pset_LightFixtureTypeCommon", "NumberOfSources", 2);
        Set(type.Id, "Pset_LightFixtureTypeCommon", "TotalWattage", 36);
        Set(type.Id, "Pset_LightFixtureTypeCommon", "Status", "new");
        Set(type.Id, "Pset_LightFixtureTypeCommon", "LightFixtureMountingType", "Magnetic rail");
        Set(type.Id, "Pset_LightFixtureTypeCommon", "Reference", "L-01");
        // A wall's common set: a boolean, a thermal transmittance, an enumerated Status the user wrote in IFC's word.
        var wall = f.Wall(0, 3, 5, 3);
        Set(wall, "Pset_WallCommon", "Combustible", false);
        Set(wall, "Pset_WallCommon", "ThermalTransmittance", 0.25);
        Set(wall, "Pset_WallCommon", "Status", "EXISTING");
        // An outlet's IsPluggableOutlet is an IfcLogical in IFC 4.
        var other = Device(f, 5, "socket");
        var outletType = DeviceTypes.TypeOf(f.Model, f.Model.Get(other)!)!;
        Assert.NotEqual(type.Id, outletType.Id);
        Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(outletType.Id), ["class"] = "IfcOutlet" });
        Set(outletType.Id, "Pset_OutletTypeCommon", "IsPluggableOutlet", true);
        Set(outletType.Id, "Pset_OutletTypeCommon", "NumberOfSockets", 2.5);

        var bytes = Export(f);
        var step = StepFile.Read(bytes);
        var light = Props(step, type.Id, "Pset_LightFixtureTypeCommon");
        Assert.Equal(("IFCINTEGER", 2L), (Value(light["NumberOfSources"]).Type, Convert.ToInt64(Value(light["NumberOfSources"]).Value)));
        Assert.Equal("IFCPOWERMEASURE", Value(light["TotalWattage"]).Type);
        Assert.Equal(36.0, Convert.ToDouble(Value(light["TotalWattage"]).Value));
        // The power's unit named on the property: W, which the project's unit assignment does not name.
        var watt = step.Get(light["TotalWattage"][3])!;
        Assert.Equal(("IFCSIUNIT", "POWERUNIT", "WATT"), (watt.Type, ((StepEnum)watt[1]!).Value, ((StepEnum)watt[3]!).Value));
        Assert.Equal("IFCIDENTIFIER", Value(light["Reference"]).Type);
        // Status: an enumerated value of PEnum_ElementStatus, the user's „new” as IFC's NEW.
        var status = light["Status"];
        Assert.Equal("IFCPROPERTYENUMERATEDVALUE", status.Type);
        Assert.Equal("NEW", Assert.IsType<StepTyped>(Assert.Single((List<object?>)status[2]!)).Value);
        var statusEnum = step.Get(status[3])!;
        Assert.Equal(("IFCPROPERTYENUMERATION", "PEnum_ElementStatus"), (statusEnum.Type, (string?)statusEnum[0]));
        Assert.Contains((List<object?>)statusEnum[1]!, v => v is StepTyped { Value: "DEMOLISH" });
        // A value IFC's enumeration does not have: OTHER, with the user's words as the property's description.
        var mounting = light["LightFixtureMountingType"];
        Assert.Equal("IFCPROPERTYENUMERATEDVALUE", mounting.Type);
        Assert.Equal("OTHER", ((StepTyped)((List<object?>)mounting[2]!)[0]!).Value);
        Assert.Equal("Magnetic rail", (string?)mounting[1]);
        Assert.Equal("PEnum_LightFixtureMountingType", (string?)step.Get(mounting[3])![0]);
        // One enumeration of a name in the file, however many properties use it.
        Assert.Single(step.OfType("IFCPROPERTYENUMERATION"), x => (string?)x[0] == "PEnum_ElementStatus");

        var common = Props(step, wall, "Pset_WallCommon");
        Assert.Equal(("IFCBOOLEAN", "F"), (Value(common["Combustible"]).Type, ((StepEnum)Value(common["Combustible"]).Value!).Value));
        Assert.Equal("IFCTHERMALTRANSMITTANCEMEASURE", Value(common["ThermalTransmittance"]).Type);
        Assert.Equal("EXISTING", ((StepTyped)((List<object?>)common["Status"][2]!)[0]!).Value);

        var outlet = Props(step, outletType.Id, "Pset_OutletTypeCommon");
        Assert.Equal(("IFCLOGICAL", "T"), (Value(outlet["IsPluggableOutlet"]).Type, ((StepEnum)Value(outlet["IsPluggableOutlet"]).Value!).Value));
        // 2.5 sockets is no integer: the real the user wrote, not rounded.
        Assert.Equal(("IFCREAL", 2.5), (Value(outlet["NumberOfSockets"]).Type, Convert.ToDouble(Value(outlet["NumberOfSockets"]).Value)));

        // Read back: the parameters as they were (value, kind, set), on the type and the wall.
        var g = F();
        IfcImport.Run(g.Session, bytes, "types.ifc", null, out _);
        static string Key(JsonObject p) => $"{(string?)p["pset"]}|{(string?)p["name"]}|{(string?)p["kind"]}|{p["value"]?.ToJsonString()}";
        Assert.Equal(Params(f.Model.Get(type.Id)!).Select(Key).Order(), Params(g.Model.Get(type.Id)!).Select(Key).Order());
        Assert.Equal(Params(f.Model.Get(wall)!).Select(Key).Order(), Params(g.Model.Get(wall)!).Select(Key).Order());
        Assert.Equal(Params(f.Model.Get(outletType.Id)!).Select(Key).Order(), Params(g.Model.Get(outletType.Id)!).Select(Key).Order());
        // Written again, the same types.
        var again = StepFile.Read(Export(g));
        var light2 = Props(again, type.Id, "Pset_LightFixtureTypeCommon");
        Assert.Equal("IFCINTEGER", Value(light2["NumberOfSources"]).Type);
        Assert.Equal("IFCPOWERMEASURE", Value(light2["TotalWattage"]).Type);
        Assert.Equal("IFCPROPERTYENUMERATEDVALUE", light2["Status"].Type);
        Assert.Equal("Magnetic rail", (string?)light2["LightFixtureMountingType"][1]);
        Assert.Equal("IFCBOOLEAN", Value(Props(again, wall, "Pset_WallCommon")["Combustible"]).Type);
    }

    [Fact]
    public void Lapins_own_sets_and_the_users_are_written_as_before()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(wall), ["pset"] = "Mike_Data", ["name"] = "Status", ["kind"] = "text", ["value"] = "new" });
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(wall), ["pset"] = "Mike_Data", ["name"] = "Count", ["kind"] = "number", ["value"] = 3 });
        Run(f, "element.setParam", new JsonObject { ["ids"] = Ids(wall), ["name"] = "Sockets", ["kind"] = "number", ["value"] = 2 });
        var step = StepFile.Read(Export(f));
        var mine = Props(step, wall, "Mike_Data");
        Assert.Equal(("IFCPROPERTYSINGLEVALUE", "IFCTEXT"), (mine["Status"].Type, Value(mine["Status"]).Type));
        Assert.Equal("IFCREAL", Value(mine["Count"]).Type);
        Assert.Equal("IFCREAL", Value(Props(step, wall, IfcExport.ParamsSetName)["Sockets"]).Type);
    }

    [Fact]
    public void The_table_covers_every_standard_property_IFC4_types_and_its_enumerations_have_OTHER()
    {
        foreach (var set in StandardPsets.All)
            foreach (var (name, kind) in set.Properties)
            {
                // Properties IFC 4 does not define in the set (IFC 2x3's roof areas, a chimney's acoustic rating) are written by their kind.
                if ((set.Name, name) is ("Pset_RoofCommon", "ProjectedArea" or "TotalArea") or ("Pset_ChimneyCommon", "AcousticRating")) continue;
                // No data type in IFC 4's own definition: an IfcReal, as before.
                if (set.Name == "Pset_ElectricFlowStorageDeviceTypeCommon" && name is "RadiativeFraction" or "ModuleCapacity" or "ModulesInParallel" or "ModulesInSeries") continue;
                var t = StandardPsetTypes.Of(set.Name, name);
                Assert.True(t != null, $"{set.Name}.{name}");
                if (t!.Enumeration != null) { Assert.Equal("text", kind); Assert.Contains("OTHER", t.Values); }
                if (kind == "bool") Assert.Contains(t.Measure, new[] { "IFCBOOLEAN", "IFCLOGICAL" });
                if (kind == "length") Assert.Contains(t.Measure, new[] { "IFCLENGTHMEASURE", "IFCPOSITIVELENGTHMEASURE" });
            }
        // The material measures, derived from the same table, as before.
        Assert.Equal("IFCTHERMALCONDUCTIVITYMEASURE", StandardPsets.MaterialMeasures["ThermalConductivity"]);
        Assert.Equal("IFCMASSDENSITYMEASURE", StandardPsets.MaterialMeasures["MassDensity"]);
        Assert.Equal(26, StandardPsets.MaterialMeasures.Count);
    }

    [Fact]
    public void Mesh_exports_and_layers_by_IFC_class_follow_the_class_chosen()
    {
        var f = F();
        var box = Device(f, 2);
        var type = DeviceTypes.TypeOf(f.Model, f.Model.Get(box)!)!;
        string MeshClass() => MeshScene.Build(f.Session, new MeshExportOptions()).Groups.SelectMany(g => g.Elements).SelectMany(e => e.Flatten()).Single(e => e.GlobalId == box).IfcClass;
        // None chosen: as before, its own class.
        var native = f.Model.Get(box)!.Class;
        Assert.Equal(native, MeshClass());
        Assert.Equal(native, ClassLayers.ClassOf(f.Model, f.Model.Get(box)!));
        Assert.Equal(native, IfcReclass.WrittenClass(f.Model, f.Model.Get(box)!));

        Run(f, "element.setIfcClass", new JsonObject { ["ids"] = Ids(type.Id), ["class"] = "IfcOutlet", ["predefinedType"] = "POWEROUTLET" });
        Assert.Equal("IfcOutlet", MeshClass());
        Assert.Equal("IfcOutlet", IfcReclass.WrittenClass(f.Model, f.Model.Get(box)!));
        // The glTF's extras say it too.
        var (glb, _) = MeshExport.Write(f.Session, new MeshExportOptions(Format: "gltf"));
        Assert.Contains("\"ifcClass\":\"IfcOutlet\"", System.Text.Encoding.UTF8.GetString(glb).Replace(" ", ""));
        // The layers by IFC class file it as an outlet.
        Assert.Equal("IfcOutlet", ClassLayers.ClassOf(f.Model, f.Model.Get(box)!));
        Run(f, "layers.setClassMap", new JsonObject { ["rows"] = new JsonArray(new JsonObject { ["class"] = "IfcOutlet", ["layer"] = "Outlets" }) });
        Run(f, "layers.fromClasses", new JsonObject());
        Assert.Equal("Outlets", f.Model.Get(box)!.Str(ClassLayers.ElementKey));
        // And the DXF's layer map and metadata, through the chosen class.
        Assert.Equal("IfcOutlet", DxfExports.ChosenClassOf(f.Model)(box));
    }
}
