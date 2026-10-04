using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;

namespace NEngine.Integration.Tests.NativeFitting.SkillReference;

internal static class SkillCases
{
    internal static readonly string[] All =
        ["original", "omitted", "zero", "trained-low", "zero-low", "trained-first"];
    internal static byte[] OriginalBytes => ChargeCases.OriginalBytes(new("rifter-original"));
    internal static JsonObject Request(string id)
    {
        var request = JsonNode.Parse(OriginalBytes)!.AsObject();
        var skills = request["skills"]!.AsObject();
        if (id == "omitted") skills.Remove("3318");
        if (id is "zero" or "zero-low") skills["3318"] = 0;
        if (id is "trained-low" or "trained-first") skills["3318"] = 1;
        if (id is "trained-low" or "zero-low" or "trained-first") skills["3300"] = 1;
        if (id == "trained-first")
        {
            skills.Remove("3318");
            var ordered = new JsonObject { ["3318"] = 1 };
            foreach (var pair in skills) ordered.Add(pair.Key, pair.Value!.DeepClone());
            request["skills"] = ordered;
        }
        return request;
    }
}
