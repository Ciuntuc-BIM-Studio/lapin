using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// JSON with each object's keys in order and numbers in one spelling: the same text for the same content, whatever order a
/// load gave the keys (a project opened again writes its attributes in another order than the commands that made them).
/// What a cache keys on content uses it, so the same body keeps its key across a save and an open.
/// </summary>
public static class CanonicalJson
{
    /// <summary><paramref name="n"/> as canonical JSON text.</summary>
    public static string Text(JsonNode? n)
    {
        var b = new StringBuilder();
        void Write(JsonNode? x)
        {
            switch (x)
            {
                case null: b.Append("null"); break;
                case JsonObject o:
                    b.Append('{');
                    foreach (var (k, v) in o.OrderBy(p => p.Key, StringComparer.Ordinal)) { b.Append(JsonValue.Create(k).ToJsonString()).Append(':'); Write(v); b.Append(','); }
                    b.Append('}');
                    break;
                case JsonArray a:
                    b.Append('[');
                    foreach (var v in a) { Write(v); b.Append(','); }
                    b.Append(']');
                    break;
                default:
                    b.Append(Json.Number(x) is { } d && x.GetValueKind() == System.Text.Json.JsonValueKind.Number ? d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : x.ToJsonString());
                    break;
            }
        }
        Write(n);
        return b.ToString();
    }
}
