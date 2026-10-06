using System.Buffers.Binary;
using System.Security.Cryptography;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveMutationRange(int AttributeId,string Name,int? UnitId,double BaseValue,string BaseOrigin,
    double SdeMinMultiplier,double SdeMaxMultiplier,double MinimumValue,double MaximumValue,bool? HighIsGood)
{
    public SdeRecordSource? DirectionSource { get; init; }
    public string DirectionPolicy=>"dynamic_explicit_then_dogma_explicit_else_unknown-v1";
}
public sealed record EveMutationRule(int BaseTypeId,int ResultTypeId,int MutaplasmidTypeId,SdeRecordSource Source,
    string IndexSha256,IReadOnlyList<EveMutationRange> Attributes)
{
    public string RuleVersion=>EveMutations.RuleVersion;
    public bool NativeInstanceSupported { get; init; }
    public string NativeInstanceAdmission { get; init; }="not_evaluated";
}
public sealed record EveMutationRoll(EveMutationRange Range,double Sample,double Multiplier,double Value,
    double? RangePercentile,double? QualityPercentile)
{
    public EveMutationComparison Comparison=>EveMutationComparison.Compare(Range,Value);
}
public sealed record EveMutationGeneration(string Seed,string ContextKey,EveMutationRule Rule,
    EveItemMutation Mutation,IReadOnlyList<EveMutationRoll> Rolls)
{
    public string ModelVersion=>EveMutationGenerator.ModelVersion;
    public string RandomVersion=>EveMutationGenerator.RandomVersion;
    public string Verification=>"community_independent_uniform_model_not_ccp_server_rng_or_authenticated_item";
    public string PercentileConvention=>"original_sde_multiplier_endpoint_position_not_combat_utility_constant_range_is_null";
    public EveMutationComparisonSummary ComparisonSummary=>new(Rolls.Count,
        Rolls.Count(r=>r.Comparison.ChangeState=="improved"),Rolls.Count(r=>r.Comparison.ChangeState=="degraded"),
        Rolls.Count(r=>r.Comparison.ChangeState=="unchanged"),Rolls.Count(r=>r.Comparison.ChangeState=="unknown"));
}

/// <summary>Independent named samples, separate from combat and strategy randomness.</summary>
public static class EveMutationGenerator
{
    public const string ModelVersion="abyssal-independent-uniform-v1";
    public const string RandomVersion="abyssal-sha256-53-v1";
    public static EveMutationGeneration Generate(SdeStore store,int baseTypeId,int mutaplasmidTypeId,string? seed=null){
        return Generate(EveMutations.Inspect(store,baseTypeId,mutaplasmidTypeId),seed);
    }
    internal static EveMutationGeneration Generate(EveMutationRule rule,string? seed){
        seed??=Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        // Printable ASCII makes seed bytes and canonical JSON portable without normalization ambiguity.
        if(seed.Length is <1 or >256||seed.Any(c=>c<' '||c>'~'))
            throw new EngineException("EVE_MUTATION_SEED","Seed must contain 1–256 printable ASCII characters.");
        var baseTypeId=rule.BaseTypeId;var mutaplasmidTypeId=rule.MutaplasmidTypeId;
        var key=Wire.Hash(new{modelVersion=ModelVersion,randomVersion=RandomVersion,seed,baseTypeId,mutaplasmidTypeId,
            indexSha256=rule.IndexSha256,sourceSha256=rule.Source.SourceSha256});
        var rolls=rule.Attributes.Select(a=>Roll(a,Sample(key,a.AttributeId))).ToArray();
        return new(seed,key,rule,new(baseTypeId,mutaplasmidTypeId,rolls.ToDictionary(a=>a.Range.AttributeId,a=>a.Value)),rolls);
    }
    internal static double Sample(string key,int attributeId){
        var digest=Convert.FromHexString(Wire.Hash(new{randomVersion=RandomVersion,key,attributeId}));
        return (BinaryPrimitives.ReadUInt64BigEndian(digest)>>11)/9007199254740992d;
    }
    internal static EveMutationRoll Roll(EveMutationRange range,double sample){
        if(!double.IsFinite(sample)||sample<0||sample>=1)
            throw new EngineException("EVE_MUTATION_SAMPLE","Sample must be finite in [0,1).");
        var multiplier=range.SdeMinMultiplier+(range.SdeMaxMultiplier-range.SdeMinMultiplier)*sample;
        var value=range.BaseValue*multiplier;
        if(!double.IsFinite(value)||value<range.MinimumValue||value>range.MaximumValue)
            throw new EngineException("EVE_MUTATION_BOUNDS","Generated value is outside finite source bounds.");
        double? percentile=range.SdeMinMultiplier==range.SdeMaxMultiplier?null:
            (multiplier-range.SdeMinMultiplier)/(range.SdeMaxMultiplier-range.SdeMinMultiplier);
        return new(range,sample,multiplier,value,percentile,range.HighIsGood is null?null:range.HighIsGood.Value?percentile:1-percentile);
    }
}
