using System.Globalization;

namespace NEngine.Core;

internal sealed record DoomsdayEnergyWave(IReadOnlyList<BeamReceiverSample> Receivers,IReadOnlyList<EnergyRequest> Requests);

/// <summary>Shared explicit linear-signature activation wave. Requests are resolved by EnergySystem, not here.</summary>
internal static class DoomsdayEnergyWaves
{
    public static double Applied(double amount,double signature,double reference){
        if(!double.IsFinite(amount)||amount<0||!double.IsFinite(signature)||signature<=0||!double.IsFinite(reference)||reference<=0)
            throw new EngineException("BEAM_APPLICATION","Explicit finite nonnegative amount and positive signature inputs required.");
        return amount*Math.Min(1,signature/reference);
    }
    public static string? ReceiverFailure(WorldState world,ShipState target,bool energy)=>target.Drone is not null||target.Fighter is not null||!world.FittingGraphs.ContainsKey(target.Id)?"BEAM_RECEIVER_UNSUPPORTED":
        NativeJumpCloaking.Protected(target,world.TimeUs)?"TARGET_PROTECTED":target.Capabilities?.SignatureRadiusMeters is null?"TARGET_SIGNATURE_REQUIRED":
        energy&&target.CapacitorRecharge is null?"TARGET_CAPACITOR_REQUIRED":!energy&&target.Defense is null?"LAYERED_TARGET_REQUIRED":null;

    public static DoomsdayEnergyWave Capture(WorldState world,ShipState source,string moduleId,long activationSequence,
        double radiusMeters,double amountGJ,double signatureReferenceMeters){
        var rows=new List<BeamReceiverSample>();var requests=new List<EnergyRequest>();
        foreach(var target in world.Ships.Where(s=>s.Id!=source.Id&&DroneSystem.InSpace(s)).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            var inside=(target.Position-source.Position).Length()<=radiusMeters;
            var reason=ReceiverFailure(world,target,true);double? signature=target.Capabilities?.SignatureRadiusMeters;double? amount=null;
            if(!inside)reason="OUT_OF_RANGE";
            else if(reason is null){
                amount=Applied(amountGJ,signature!.Value,signatureReferenceMeters);
                requests.Add(new(source.Id,target.Id,moduleId,activationSequence.ToString(CultureInfo.InvariantCulture),new("neutralize","always",amount.Value)));
            }
            rows.Add(new(target.Id,inside,signature,amount,reason));
        }
        return new(rows.ToArray(),requests.ToArray());
    }
}
