using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

/// <summary>Complete native absolute rolls before skills; not final fitted attributes or multipliers.</summary>
public sealed record FitMutationRollRequest(int AttributeId, double Value);

/// <summary>
/// Opt-in structured input. The containing item's typeId remains the actual result type.
/// Base and mutaplasmid identify an official SDE mapping; no separate caller result ID is accepted.
/// Rolls must be complete. Endpoint values are accepted; null/omitted means ordinary fitting only
/// for types outside the SDE mutation result mappings. Mapped results require the full object.
/// Admission failures are invalid params, not fitting issues or substituted default values.
/// </summary>
public sealed record FitMutationRequest(int BaseTypeId, int MutaplasmidTypeId,
    IReadOnlyList<FitMutationRollRequest> Rolls)
{
    internal FitMutation Admit(StaticData data, int typeId)
    {
        // Preserve list entries until Dogma admission so duplicate attributes cannot be overwritten.
        var rolls = new TypeAttribute[Rolls.Count];
        for (var i = 0; i < rolls.Length; i++)
        {
            var roll = Rolls[i];
            if (roll is null) throw RpcFault.InvalidParams("mutation.rolls cannot contain null.");
            rolls[i] = new(roll.AttributeId, roll.Value);
        }
        if (!FitMutation.TryCreate(data, BaseTypeId, MutaplasmidTypeId, rolls, out var mutation, out var error))
            throw RpcFault.InvalidParams(error);
        if (typeId != mutation!.ResultTypeId)
            throw RpcFault.InvalidParams($"MUTATION_PAIR: typeId {typeId} must match result {mutation.ResultTypeId}.");
        return mutation;
    }
}

/// <summary>Keep strict member admission local to the new opt-in object, not legacy fit fields.</summary>
internal sealed class FitMutationRequestJson : JsonConverter<FitMutationRequest>
{
    public override FitMutationRequest Read(ref Utf8JsonReader reader, Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return CharacterSkillContract.Read<FitMutationRequest>(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, FitMutationRequest value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, options);
}
