using System.Globalization;
using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal sealed class EveFitInstanceBuilder
{
    private readonly AdmittedEveStaticData data;
    private readonly EveFitInput input;
    private readonly Dictionary<int, EveTypeMetadata> types;
    private readonly Dictionary<int, EveGroupMetadata> groups;
    private readonly Dictionary<int, EveTypeDogmaMetadata> dogma;
    private readonly Dictionary<int, EveAttributeMetadata> definitions;
    private readonly List<EveFitInstance> items = [];
    private readonly List<EveFitDeclaredState> states = [];

    internal EveFitInstanceBuilder(AdmittedEveStaticData data, EveFitInput input)
    {
        this.data = data; this.input = input;
        types = data.Types.ToDictionary(t => t.Record.Id); groups = data.Groups.ToDictionary(t => t.Record.Id);
        dogma = data.TypeDogma.ToDictionary(t => t.Record.Id);
        definitions = data.Attributes.ToDictionary(t => t.Record.Id);
    }

    internal EveFitInstancePlan Build(string hash)
    {
        Pilot();
        var ship = Add("ship", input.ShipTypeId, 6, "pilot", null, true, false, false, null, "/shipTypeId");
        if (ship.GroupId is 963 or 1305)
            EveFitJson.Fail(EveFitInstanceFailure.Capability, "/shipTypeId", "Special hull not supported.",
                ship.TypeSource);
        foreach (var module in input.Items)
        {
            var moduleId = "module." + module.Id;
            var chargeId = module.ChargeTypeId.HasValue ? "charge." + module.Id : null;
            Add(moduleId, module.TypeId, 7, "ship", chargeId, module.Online, module.Active, module.Overheated,
                module.SlotIndex, module.Path + "/typeId");
            if (module.ChargeTypeId is { } charge)
                Add(chargeId!, charge, 8, moduleId, moduleId, module.Online, module.Active, module.Overheated,
                    null, module.Path + "/chargeTypeId");
        }
        var pending = new Queue<int>(input.Skills.Keys);
        foreach (var item in items)
            foreach (var skill in item.RequiredSkills.Keys) pending.Enqueue(skill);
        var seen = new HashSet<int>();
        while (pending.TryDequeue(out var id))
        {
            if (!seen.Add(id)) continue;
            var path = "/skills/" + id.ToString(CultureInfo.InvariantCulture);
            if (seen.Count > 1000)
                EveFitJson.Fail(EveFitInstanceFailure.Budget, path, "More than 1000 distinct reachable skills.");
            var level = input.Skills.GetValueOrDefault(id);
            var item = Add("skill." + id.ToString(CultureInfo.InvariantCulture), id, 16, "pilot", null,
                true, false, false, null, path, level);
            foreach (var prerequisite in item.RequiredSkills.Keys) pending.Enqueue(prerequisite);
        }
        var diagnostics = new List<EveFitInstanceDiagnostic>();
        foreach (var item in items)
        {
            if (item.TypeId == 0 || item.CategoryId == 16 && input.Skills.GetValueOrDefault(item.TypeId) == 0)
                continue;
            foreach (var (skill, required) in item.RequiredSkills)
            {
                var actual = input.Skills.GetValueOrDefault(skill);
                if (actual < required)
                    diagnostics.Add(new(EveFitInstanceDiagnosticKind.SkillRequired,
                        "/skills/" + skill.ToString(CultureInfo.InvariantCulture), item.Id, skill, actual, required));
            }
        }
        return new(hash, data, input, items, states, diagnostics);
    }

    private void Pilot()
    {
        var type = Type(1373, "/data/types/1373");
        if (type.GroupId != 1)
            EveFitJson.Fail(EveFitInstanceFailure.DataSource, "/data/types/1373/groupID",
                "Generic character group 1 required.", type.Record);
        var values = new Dictionary<int, EveFitInstanceValue>();
        foreach (var id in new[] { 192, 1267, 1277, 458 })
        {
            var path = "/data/typeDogma/1373/" + id;
            var definition = Definition(id, path);
            var value = data.Attribute(1373, id);
            if (value.Status != EveAttributeValueStatus.Available || definition.UnitId != (id == 458 ? 1 : null))
                EveFitJson.Fail(EveFitInstanceFailure.DataSource, path, "Explicit character value/unit required.",
                    value.Source ?? definition.Record);
            var number = value.Value!.Value;
            if (id == 192)
            {
                if (number is < 0 or > 100000 || number != Math.Truncate(number))
                    EveFitJson.Fail(EveFitInstanceFailure.DataSource, path, "Bounded integer count required.",
                        value.Source);
                number = (int)number;
            }
            else if (number <= 0)
                EveFitJson.Fail(EveFitInstanceFailure.DataSource, path, "Positive character value required.",
                    value.Source);
            values.Add(id, new(number, "sde_character_type_1373/" + id, value.Source!));
        }
        items.Add(new("pilot", 0, 0, 0, null, null, true, false, values, [], null));
    }

    private EveFitInstance Add(string id, int typeId, int category, string location, string? other,
        bool online, bool active, bool heated, int? slot, string path, int? level = null)
    {
        var type = Type(typeId, path);
        var group = groups[type.GroupId];
        if (group.CategoryId != category)
            EveFitJson.Fail(EveFitInstanceFailure.Reference, path, "Type has wrong instance category.", type.Record);
        foreach (var source in type.Record.Sources)
            if (source.Raw.TryGetProperty("isDynamicType", out var dynamic))
            {
                if (dynamic.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    EveFitJson.Fail(EveFitInstanceFailure.DataSource, path, "isDynamicType must be boolean.",
                        type.Record);
                if (dynamic.GetBoolean())
                    EveFitJson.Fail(EveFitInstanceFailure.Capability, path, "Dynamic type not supported.", type.Record);
            }
        var values = new Dictionary<int, EveFitInstanceValue>();
        if (dogma.TryGetValue(typeId, out var raw))
            foreach (var attribute in raw.Attributes)
                values.Add(attribute.AttributeId, new(attribute.Value,
                    $"typeDogma:{typeId}:{attribute.AttributeId}", raw.Record));
        var required = Required(values, typeId);
        foreach (var (field, attribute, number) in new (string, int, double?)[]
            { ("capacity", 38, type.Capacity), ("volume", 161, type.Volume), ("mass", 4, type.Mass) })
        {
            if (number is not { } value) continue;
            var sourcePath = "/data/types/" + typeId + "/" + field;
            _ = Definition(attribute, sourcePath);
            if (value < 0)
                EveFitJson.Fail(EveFitInstanceFailure.DataSource, sourcePath, "Nonnegative type property required.",
                    type.Record);
            if (values.TryGetValue(attribute, out var explicitValue) && explicitValue.Value != value)
                EveFitJson.Fail(EveFitInstanceFailure.DataSource, sourcePath, "Conflicting explicit property.",
                    type.Record);
            if (!values.ContainsKey(attribute))
                values.Add(attribute, new(value, $"types:{typeId}:{field}", type.Record));
        }
        if (level is { } skillLevel)
        {
            _ = Definition(280, "/data/dogmaAttributes/280");
            values[280] = new(skillLevel, input.Skills.ContainsKey(typeId)
                ? "pilot_skill_level" : "omitted_skill_policy_untrained", type.Record);
        }
        var result = new EveFitInstance(id, typeId, type.GroupId, group.CategoryId, location, other, online, heated,
            values, required, type.Record);
        items.Add(result); states.Add(new(id, active, slot)); return result;
    }

    private Dictionary<int, int> Required(Dictionary<int, EveFitInstanceValue> values, int type)
    {
        var required = new Dictionary<int, int>();
        foreach (var (skillId, levelId) in new[] { (182, 277), (183, 278), (184, 279),
            (1285, 1286), (1289, 1287), (1290, 1288) })
        {
            if (!values.TryGetValue(skillId, out var skill) || skill.Value == 0) continue;
            var path = "/data/typeDogma/" + type + "/" + skillId;
            var number = skill.Value;
            if (number < 1 || number > int.MaxValue || number != Math.Truncate(number)
                || !values.TryGetValue(levelId, out var level) || level.Value is < 0 or > 5
                || level.Value != Math.Truncate(level.Value) || !required.TryAdd((int)number, (int)level.Value))
                EveFitJson.Fail(EveFitInstanceFailure.DataSource, path, "Invalid required skill pair.", skill.Source);
            _ = Type((int)number, path);
        }
        return required;
    }

    private EveTypeMetadata Type(int id, string path)
    {
        if (!types.TryGetValue(id, out var type))
            EveFitJson.Fail(EveFitInstanceFailure.Reference, path, "Source type missing.");
        return type;
    }
    private EveAttributeMetadata Definition(int id, string path)
    {
        if (!definitions.TryGetValue(id, out var definition))
            EveFitJson.Fail(EveFitInstanceFailure.DataSource, path, "Attribute definition missing.");
        return definition;
    }
}
