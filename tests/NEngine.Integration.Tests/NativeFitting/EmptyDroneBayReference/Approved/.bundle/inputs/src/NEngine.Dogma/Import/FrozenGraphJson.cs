using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Import;

internal static class FrozenGraphJson
{
    internal static AttributeGraph Read(string json)
    {
        using var document = JsonDocument.Parse(json,
            new JsonDocumentOptions { MaxDepth = 64, AllowDuplicateProperties = false });
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false,
            MaxDepth = 64,
        };
        var input = document.RootElement.Deserialize<FrozenGraphDocument>(options)
            ?? throw new JsonException("A frozen graph object is required.");
        if (input.Definitions is null || input.Items is null || input.Modifiers is null)
            throw new JsonException("Frozen graph containers cannot be null.");
        if (document.RootElement.TryGetProperty("definitions", out var rawDefinitions)) IntegerKeys(rawDefinitions);
        var definitions = new List<AttributeDefinition>(input.Definitions.Count);
        foreach (var pair in input.Definitions)
        {
            var definition = pair.Value ?? throw new JsonException("Null attribute definition.");
            if (pair.Key != definition.Id)
                throw new JsonException("Definition dictionary key must match its attribute identity.");
            definitions.Add(new(definition.Id, definition.DefaultValue, definition.Stackable,
                definition.MinAttributeId, definition.MaxAttributeId));
        }
        var items = new List<AttributeItem>(input.Items.Count);
        foreach (var entry in input.Items)
        {
            var item = entry ?? throw new JsonException("Null graph item.");
            if (item.Attributes is null || item.RequiredSkills is null)
                throw new JsonException("Item attribute and skill containers cannot be null.");
            var values = new Dictionary<int, double>(item.Attributes.Count);
            foreach (var pair in item.Attributes)
                values.Add(pair.Key, (pair.Value ?? throw new JsonException("Null instance value.")).Value);
            items.Add(new(item.Id, values));
        }
        if (document.RootElement.TryGetProperty("items", out var rawItems))
            foreach (var item in rawItems.EnumerateArray())
            {
                if (item.TryGetProperty("attributes", out var attributes)) IntegerKeys(attributes);
                if (item.TryGetProperty("requiredSkills", out var skills)) IntegerKeys(skills);
            }
        var modifiers = new List<AttributeModifier>(input.Modifiers.Count);
        foreach (var entry in input.Modifiers)
        {
            var modifier = entry ?? throw new JsonException("Null graph modifier.");
            if (modifier.Operation is < -1 or > 7)
                throw new JsonException("Unsupported modifier operation: " + modifier.Operation);
            if (modifier.Id is null || modifier.SourceId is null || modifier.TargetId is null
                || modifier.PenaltyGroup is null)
                throw new JsonException("Modifier identities and penalty group cannot be null.");
            var nodes = 0;
            modifiers.Add(new(modifier.Id, new(modifier.SourceId, modifier.SourceAttribute),
                new(modifier.TargetId, modifier.TargetAttribute), (ModifierOperation)modifier.Operation,
                modifier.PenaltyEligible, modifier.PenaltyGroup,
                modifier.Formula is null ? null : Formula(modifier.Formula, 0, ref nodes)));
        }
        return new(definitions, items, modifiers);
    }

    private static AttributeFormula Formula(FrozenFormula input, int depth, ref int nodes)
    {
        if (depth > 24 || ++nodes > 128 || input.Arguments is null)
            throw new JsonException("Formula exceeds frozen limits or has null arguments.");
        if ((input.ItemId is null) != (input.AttributeId is null))
            throw new JsonException("Formula reference requires both item and attribute identity.");
        var operation = input.Operation switch
        {
            "constant" => FormulaOp.Constant,
            "reference" => FormulaOp.Slot,
            "add" => FormulaOp.Add,
            "multiply" => FormulaOp.Multiply,
            "divide" => FormulaOp.Divide,
            "minimum" => FormulaOp.Minimum,
            "maximum" => FormulaOp.Maximum,
            _ => throw new JsonException("Unsupported formula operation: " + input.Operation),
        };
        var arguments = new AttributeFormula[input.Arguments.Count];
        for (var i = 0; i < arguments.Length; i++)
            arguments[i] = Formula(input.Arguments[i] ?? throw new JsonException("Null formula argument."),
                depth + 1, ref nodes);
        return new(operation, input.Constant,
            input.ItemId is string id ? new AttributeKey(id, input.AttributeId!.Value) : null,
            input.RequirePositive, arguments);
    }

    private static void IntegerKeys(JsonElement dictionary)
    {
        if (dictionary.ValueKind != JsonValueKind.Object) throw new JsonException("Integer dictionary required.");
        foreach (var property in dictionary.EnumerateObject())
            if (!int.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
                || property.Name != id.ToString(CultureInfo.InvariantCulture))
                throw new JsonException("Noncanonical integer dictionary key: " + property.Name);
    }
}
