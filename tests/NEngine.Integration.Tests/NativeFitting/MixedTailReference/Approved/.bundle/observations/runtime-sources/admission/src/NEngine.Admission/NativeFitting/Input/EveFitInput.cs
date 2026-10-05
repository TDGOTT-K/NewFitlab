using System.Globalization;
using System.Text.Json;

namespace NEngine.Admission.NativeFitting;

internal sealed record EveFitInputItem(string Id, int TypeId, int? ChargeTypeId, int SlotIndex,
    bool Online, bool Active, bool Overheated, string Path);
internal sealed record EveFitInput(string Id, int ShipTypeId, string? Name, string? Notes, string? FolderId,
    List<string> Tags, Dictionary<int, int> Skills, List<EveFitInputItem> Items)
{
    internal static EveFitInput Read(JsonElement root, int build)
    {
        var r = new EveFitJson(root, "");
        r.Fields("schemaVersion", "id", "buildNumber", "name", "tags", "notes", "folderId", "shipTypeId",
            "omittedSkills", "skills", "items", "subsystems", "tacticalModeTypeId", "drones", "fighters",
            "implants", "boosters", "inventory", "context", "metricContext");
        if (r.Integer("schemaVersion", 1) != 1)
            EveFitJson.Fail(EveFitInstanceFailure.Identity, "/schemaVersion", "Schema 1 required.");
        if (r.Integer("buildNumber") != build)
            EveFitJson.Fail(EveFitInstanceFailure.Identity, "/buildNumber", "Build differs from admitted data.");
        if (r.Text("omittedSkills") != "untrained")
            EveFitJson.Fail(EveFitInstanceFailure.State, "/omittedSkills", "Explicit untrained policy required.");
        var id = r.Text("id"); Identity(id, "/id");
        var name = r.OptionalText("name");
        if (name is not null && (string.IsNullOrWhiteSpace(name) || name.Length > 120))
            EveFitJson.Fail(EveFitInstanceFailure.Structure, "/name", "Nonblank name up to 120 UTF-16 units.");
        var notes = r.OptionalText("notes");
        if (notes is not null && (notes.Length > 8192 || notes.Contains('\0')))
            EveFitJson.Fail(EveFitInstanceFailure.Structure, "/notes", "Bounded notes without NUL required.");
        var folder = r.OptionalText("folderId");
        if (folder is not null && (string.IsNullOrWhiteSpace(folder) || folder.Length > 120
            || folder.Trim() != folder || folder.Any(char.IsControl)))
            EveFitJson.Fail(EveFitInstanceFailure.Structure, "/folderId", "Bounded opaque folder ID required.");
        var tags = new List<string>();
        foreach (var tag in r.Array("tags", 32))
        {
            if (tag.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(tag.Value.GetString())
                || tag.Value.GetString()!.Length > 80 || tags.Contains(tag.Value.GetString()!, StringComparer.Ordinal))
                EveFitJson.Fail(EveFitInstanceFailure.Structure, tag.Path, "Distinct nonblank bounded tag required.");
            tags.Add(tag.Value.GetString()!);
        }
        foreach (var family in new[] { "subsystems", "drones", "fighters", "implants", "boosters" })
        {
            var values = r.Array(family, family == "subsystems" ? 4 : family is "implants" or "boosters" ? 32 : 128);
            foreach (var item in values)
            {
                if (item.Value.ValueKind != JsonValueKind.Object)
                    EveFitJson.Fail(EveFitInstanceFailure.Structure, item.Path, "Expected object entry.");
                EveFitJson.Fail(EveFitInstanceFailure.Capability, r.At(family), "Input family not supported.");
            }
        }
        foreach (var field in new[] { "tacticalModeTypeId", "inventory", "context", "metricContext" })
            if (r.Has(field) && r.Required(field).ValueKind != JsonValueKind.Null)
            {
                if (field == "tacticalModeTypeId") _ = r.Integer(field);
                else _ = r.Object(field);
                EveFitJson.Fail(EveFitInstanceFailure.Capability, r.At(field), "Input family not supported.");
            }
        var skills = new Dictionary<int, int>();
        if (r.Has("skills"))
        {
            var map = r.Object("skills");
            foreach (var field in map.Value.EnumerateObject())
            {
                var path = map.At(field.Name);
                if (!int.TryParse(field.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var type)
                    || type <= 0 || !skills.TryAdd(type, 0))
                    EveFitJson.Fail(EveFitInstanceFailure.Identity, path, "Distinct positive skill type ID required.");
                var level = map.Integer(field.Name);
                if (level is < 0 or > 5)
                    EveFitJson.Fail(EveFitInstanceFailure.State, path, "Skill level must be 0..5.");
                skills[type] = level;
                if (skills.Count > 1000)
                    EveFitJson.Fail(EveFitInstanceFailure.Budget, "/skills", "At most 1000 input skills.");
            }
        }
        var items = new List<EveFitInputItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in r.Array("items", 128))
        {
            item.Fields("id", "typeId", "chargeTypeId", "slotIndex", "online", "active", "overheated", "mutation");
            var identity = item.Text("id"); Identity(identity, item.At("id"));
            if (!seen.Add(identity))
                EveFitJson.Fail(EveFitInstanceFailure.Identity, item.At("id"), "Repeated instance identity.");
            var slot = item.Integer("slotIndex", 0);
            if (slot is < 0 or > 31)
                EveFitJson.Fail(EveFitInstanceFailure.State, item.At("slotIndex"), "Slot index must be 0..31.");
            var online = item.Boolean("online", true);
            var active = item.Boolean("active", false);
            var heated = item.Boolean("overheated", false);
            if (!online && (active || heated))
                EveFitJson.Fail(EveFitInstanceFailure.State, item.At(active ? "active" : "overheated"),
                    "Active/overheated requires Online.");
            if (item.Has("mutation") && item.Required("mutation").ValueKind != JsonValueKind.Null)
            {
                _ = item.Object("mutation");
                EveFitJson.Fail(EveFitInstanceFailure.Capability, item.At("mutation"), "Mutation not supported.");
            }
            int? charge = item.Has("chargeTypeId") && item.Required("chargeTypeId").ValueKind != JsonValueKind.Null
                ? item.Integer("chargeTypeId") : null;
            items.Add(new(identity, item.Integer("typeId"), charge, slot, online, active, heated, item.Path));
        }
        return new(id, r.Integer("shipTypeId"), name, notes, folder, tags, skills, items);
    }

    private static void Identity(string id, string path)
    {
        static bool Alphanumeric(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9';
        if (id.Length is < 1 or > 80 || !Alphanumeric(id[0])
            || id.Any(c => !Alphanumeric(c) && c is not ('_' or '.' or '-')))
            EveFitJson.Fail(EveFitInstanceFailure.Identity, path, "Expected 1..80 ASCII identity characters.");
    }
}
