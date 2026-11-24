using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Admission;

namespace NEngine.Host.Fitting;

internal sealed record BoosterPlanData(int DataBuild, string DataSourceSha256)
{
    internal void Validate()
    {
        if (DataBuild <= 0 || !BoosterPlanReceipt.IsDigest(DataSourceSha256))
            throw RpcFault.InvalidParams("Expected positive dataBuild and lowercase dataSourceSha256.");
    }
}

internal sealed record BoosterEffectRoll(int EffectId, double Probability, double Sample, bool Applied);

internal sealed record BoosterDose(PlanSlotRequest Item, double DurationSeconds,
    IReadOnlyList<BoosterEffectRoll> Rolls);

internal sealed record BoosterPlanReceiptPayload(BoosterPlanData Data, string RuleVersion, string RandomVersion,
    JsonElement Plan, PlanSlotRequest? Target, long Seed, string InputPlanHash, string ResultPlanHash,
    string ProfileHash, IReadOnlyList<BoosterDose> Doses);

internal sealed record BoosterPlanReceipt(BoosterPlanReceiptPayload Payload, string ReceiptHash)
{
    internal const string Version = "booster-plan-roll-v1";
    internal const string RuleVersion = "independent-booster-plan-v1";
    internal const string RandomVersion = "sha256-canonical-v1";
    private const string SampleRule = "eve-booster-consumption-v1";

    internal static bool IsDigest(string value)
        => value.Length == 64 && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    internal static string Hash(BoosterPlanReceiptPayload payload)
        => ReplayJson.Hash(FittingOutputJson.Element(payload))["sha256:".Length..];

    internal string? StaleReason(BoosterPlanData loaded)
    {
        Payload.Data.Validate();
        if (Payload.Data != loaded) return "dataMismatch";
        return Payload.RuleVersion != RuleVersion || Payload.RandomVersion != RandomVersion ? "ruleMismatch" : null;
    }

    internal bool HasValidShape()
        => IsDigest(Payload.InputPlanHash) && IsDigest(Payload.ResultPlanHash)
            && IsDigest(Payload.ProfileHash) && Payload.Seed is >= 0 and <= CharacterSkillContract.MaxSafeInteger
            && Payload.Doses.Count is > 0 and <= 3 && Payload.Doses.All(dose => dose is not null
                && dose.Item.Kind == "booster" && dose.Item.Slot is >= 1 and <= 3 && dose.Item.TypeId > 0
                && double.IsFinite(dose.DurationSeconds) && dose.DurationSeconds > 0
                && dose.Rolls.Count <= 32 && dose.Rolls.All(roll => roll is not null && roll.EffectId > 0
                    && roll.Probability is >= 0 and <= 1 && roll.Sample is >= 0 and < 1
                    && roll.Applied == (roll.Sample < roll.Probability)));

    internal static long Seed(long? supplied)
    {
        const long max = CharacterSkillContract.MaxSafeInteger;
        if (supplied is < 0 or > max) throw RpcFault.InvalidParams("Seed must be a nonnegative safe integer.");
        if (supplied is long seed) return seed;
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        RandomNumberGenerator.Fill(bytes);
        return BinaryPrimitives.ReadInt64LittleEndian(bytes) & max;
    }

    internal static BoosterEffectRoll Sample(long seed, PlanSlotRequest item, int effectId, double probability)
    {
        var sample = SampleKeyCompiler.Compile([
            new("version", Text: RandomVersion), new("seed", Unsigned: (ulong)seed),
            new("source", Text: FormattableString.Invariant($"booster.boosters-{item.Slot}")),
            new("ability", Text: item.TypeId.ToString(CultureInfo.InvariantCulture)),
            new("rule", Text: FormattableString.Invariant($"{SampleRule}.{effectId}")),
            new("target", Text: "pilot"),
        ], "ordinal").Sample(0);
        return new(effectId, probability, sample, sample < probability);
    }
}
