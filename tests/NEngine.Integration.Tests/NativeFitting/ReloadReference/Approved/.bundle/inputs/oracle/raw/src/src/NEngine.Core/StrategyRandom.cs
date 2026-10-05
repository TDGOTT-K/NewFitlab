using System.Buffers.Binary;

namespace NEngine.Core;

public sealed record StrategyRandomContext(string Version,string Key);

/// <summary>Stateless policy-only samples; decision time couples paired interventions without global revision.</summary>
public static class StrategyRandom
{
    public const string Version="strategy-sha256-v1";
    public static StrategyRandomContext Context(ulong seed,string team,long timeUs)=>new(Version,
        Wire.Hash(new{version=Version,seed,team,timeUs}));

    public static double Sample(StrategyRandomContext? context,string stream,double index)
    {
        if(context is null||context.Version!=Version||context.Key is null||context.Key.Length!=64||context.Key.Any(c=>!char.IsAsciiHexDigit(c)))
            throw new EngineException("STRATEGY_RANDOM_CONTEXT","A supported decision random context is required.");
        if(string.IsNullOrWhiteSpace(stream)||stream.Length>128||stream.Any(char.IsControl)||!double.IsFinite(index)||index<0||index>9007199254740991d||Math.Truncate(index)!=index)
            throw new EngineException("STRATEGY_RANDOM_ARGUMENT","Use a nonempty stream of at most 128 characters and a nonnegative safe integer index.");
        var digest=Convert.FromHexString(Wire.Hash(new{version=Version,key=context.Key,stream,index=(long)index}));
        return (BinaryPrimitives.ReadUInt64BigEndian(digest)>>11)/9007199254740992d;
    }
}
