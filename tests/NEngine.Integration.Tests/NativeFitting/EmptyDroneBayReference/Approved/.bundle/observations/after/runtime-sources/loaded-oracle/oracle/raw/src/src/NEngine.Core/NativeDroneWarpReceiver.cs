namespace NEngine.Core;

/// <summary>Flat warp-status reception on the drone's own retained carrier graph.</summary>
public static class NativeDroneWarpReceiver
{
    public static string? Failure(WorldState world,ShipState target,EffectPayload payload){
        if(payload.Scrambler is not null)return "DRONE_SCRAMBLER_BUNDLE_UNSUPPORTED";
        if(!world.NativeDrones.TryGetValue(target.Id,out var binding)||target.Drone is null
            ||!binding.Snapshot.Graph.Definitions.TryGetValue(104,out var definition)||definition.Name!="warpScrambleStatus"||definition.UnitId is not null)
            return "WARP_NATIVE_RECEIVER_REQUIRED";
        if(target.EffectResistances.GetValueOrDefault(EffectChannel.WarpScrambleStatus)!=0)return "WARP_PERCENT_RESISTANCE_UNSUPPORTED";
        return target.EffectImmunities.Contains(EffectChannel.WarpScrambleStatus)?"IMMUNE":null;
    }
}
