using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Energy;

/// <summary>
/// File → Export → Energy model… (GitHub issue #25, docs/energy-export.md): the project's rooms as a thermal model for OpenStudio
/// and EnergyPlus, gbXML (<see cref="GbXml"/>) or an EnergyPlus IDF (<see cref="EnergyIdf"/>). <c>architecture.energySurvey</c>:
/// the storeys with rooms; <c>architecture.energyPreview</c>: the pre-flight check and the counts; <c>architecture.energyExport</c>:
/// the file (base64), refused only when there is no room. Read only: nothing in the project changes.
/// </summary>
public static class EnergyExport
{
    public static EnergyModel.Options OptionsFrom(JsonObject a) =>
        new(a["storeys"] is JsonArray arr ? arr.Select(x => (string?)x).OfType<string>().ToHashSet() : null);

    public static void Register(IModuleRegistry r)
    {
        r.Query("energySurvey", (q, _) =>
        {
            var rooms = q.Model.OfClass(Rooms.Class).Select(x => Spatial.StoreyOf(q.Model, x.Id)?.Id).OfType<string>().ToList();
            return new JsonObject
            {
                ["storeys"] = new JsonArray([.. Spatial.Storeys(q.Model).Select(s => (JsonNode)new JsonObject
                {
                    ["id"] = s.Id, ["name"] = s.Name, ["elevation"] = s.Num("elevation"), ["rooms"] = rooms.Count(x => x == s.Id),
                })]),
            };
        });
        r.Query("energyPreview", (q, a) => EnergyModel.Build(q, OptionsFrom(a)).Report());
        r.Query("energyExport", (q, a) =>
        {
            var model = EnergyModel.Build(q, OptionsFrom(a));
            if (model.Issues.FirstOrDefault(i => i.Blocking) is { } stop) throw new CommandException(stop.Text);
            var idf = (string?)a["format"] == "idf";
            var bytes = idf ? EnergyIdf.Write(model) : GbXml.Write(model);
            return new JsonObject
            {
                ["name"] = $"{q.Title ?? "project"}.{(idf ? "idf" : "xml")}",
                ["data"] = Convert.ToBase64String(bytes),
                ["report"] = model.Report(),
            };
        });
    }
}
