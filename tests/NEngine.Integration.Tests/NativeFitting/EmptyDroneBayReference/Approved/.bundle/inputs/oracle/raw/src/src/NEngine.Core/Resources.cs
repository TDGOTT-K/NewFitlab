using NEngine.Core.Dogma;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record RechargeDefinition([property: JsonRequired] double Capacity,[property: JsonRequired] double RechargeSeconds,
    DefenseProvenance? Provenance=null);
public sealed record RechargeState(RechargeDefinition Definition,double AnchorAmount,long AnchorUs,long? StoppedAtUs=null)
{
    public RechargeTiming? Timing { get; init; }
    public double RechargeSeconds => Timing?.Seconds ?? Definition.RechargeSeconds;
    public double Capacity => Timing?.Capacity ?? Definition.Capacity;
    public double At(long timeUs)
    {
        if(timeUs<AnchorUs)throw new EngineException("RESOURCE_TIME","Cannot query before the resource anchor.");
        var effective=Math.Min(timeUs,StoppedAtUs??timeUs);
        return effective==AnchorUs ? AnchorAmount : RechargeMath.AmountAfterNoLoad(Capacity,RechargeSeconds,
            Capacity==0 ? 0 : AnchorAmount/Capacity,(effective-AnchorUs)/1_000_000d);
    }
}
public sealed record ResourceSnapshot(string Resource,double Amount,double Capacity,double RechargePerSecond,
    long AnchorUs,double AnchorAmount,long? StoppedAtUs,string Unit)
{
    public double BaseRechargeSeconds { get; init; }
    public double RechargeSeconds { get; init; }
    public double BaseCapacity { get; init; }
}
public sealed record EveRechargeProjection(DefenseProvenance Provenance,RechargeDefinition CapacitorRecharge,RechargeDefinition ShieldRecharge);

/// <summary>Analytic recharge anchors change only on external resource changes, never on observations or motion steps.</summary>
public static class ResourceSystem
{
    public const string RuleVersion="anchored-recharge-v4";
    public static EveRechargeProjection FromFit(EveFitAnalysis fit)
    {
        if(!fit.StaticCoverageComplete||fit.Errors.Count!=0||fit.Capacitor is null||fit.ShieldRecharge is null||fit.RuleVersion!=EveFitting.RuleVersion)
            throw new EngineException("RECHARGE_COVERAGE","Valid covered static recharge metrics required.");
        var provenance=new DefenseProvenance(fit.BuildNumber,fit.SourceSha256,fit.FitHash,fit.RuleVersion);
        return new(provenance,
            new(fit.Capacitor.Recharge.Capacity,fit.Capacitor.Recharge.NominalRechargeSeconds,provenance),
            new(fit.ShieldRecharge.Capacity,fit.ShieldRecharge.NominalRechargeSeconds,provenance));
    }
    public static RechargeState Create(RechargeDefinition definition,double amount)
    {
        RechargeMath.Rate(definition.Capacity,definition.RechargeSeconds,0);
        if(!double.IsFinite(amount)||amount<0||amount>definition.Capacity)
            throw new EngineException("RESOURCE_AMOUNT","Initial amount must be within capacity.");
        return new(definition,amount,0);
    }
    public static void Materialize(ShipState ship,long timeUs)
    {
        FighterShieldSystem.Materialize(ship,timeUs);
        if(ship.CapacitorRecharge is not null)ship.Capacitor=ship.CapacitorRecharge.At(timeUs);
        if(ship.ShieldRecharge is not null)
        {
            var defense=ship.Defense!;
            // Replace the list: an earlier damage event owns its own immutable snapshot.
            ship.Defense=defense with{Layers=defense.Layers.Select((l,i)=>i==0 ? l with{Hitpoints=ship.ShieldRecharge.At(timeUs)} : l).ToList()};
            ship.Hitpoints=ship.Defense.TotalHitpoints;
        }
    }
    public static void SpendCapacitor(ShipState ship,double amount,long timeUs)
    {
        if(!double.IsFinite(amount)||amount<0||amount>ship.Capacitor||ship.Destroyed)
            throw new EngineException("RESOURCE_AMOUNT","Invalid capacitor expenditure.");
        if(amount==0)return;
        ship.Capacitor-=amount;
        if(ship.CapacitorRecharge is not null)
            ship.CapacitorRecharge=ship.CapacitorRecharge with{AnchorAmount=ship.Capacitor,AnchorUs=timeUs};
    }
    public static void SetCapacitor(ShipState ship,double amount,long timeUs)
    {
        if(ship.CapacitorRecharge is null||ship.Destroyed||!double.IsFinite(amount)||amount<0||amount>ship.CapacitorRecharge.Capacity
            ||timeUs<ship.CapacitorRecharge.AnchorUs)
            throw new EngineException("RESOURCE_AMOUNT","Energy changes require a live bounded capacitor and valid time.");
        if(amount==ship.Capacitor)return;
        ship.Capacitor=amount;ship.CapacitorRecharge=ship.CapacitorRecharge with{AnchorAmount=amount,AnchorUs=timeUs};
    }
    public static void ShieldChanged(ShipState ship,double previous,long timeUs)
    {
        if(ship.ShieldRecharge is not null && ship.Defense!.Layers[0].Hitpoints!=previous)
            ship.ShieldRecharge=ship.ShieldRecharge with{AnchorAmount=ship.Defense.Layers[0].Hitpoints,AnchorUs=timeUs};
    }
    public static void Stop(ShipState ship,long timeUs)
    {
        FighterShieldSystem.Stop(ship,timeUs);
        if(ship.CapacitorRecharge is not null)ship.CapacitorRecharge=ship.CapacitorRecharge with{StoppedAtUs=timeUs};
        if(ship.ShieldRecharge is not null)ship.ShieldRecharge=ship.ShieldRecharge with{StoppedAtUs=timeUs};
    }
    public static List<ResourceSnapshot> Describe(ShipState ship,long timeUs)
    {
        var result=new List<ResourceSnapshot>();
        foreach(var (name,state) in new[]{("capacitor",ship.CapacitorRecharge),("shield",ship.ShieldRecharge)})
        {
            if(state is null)continue;
            var amount=state.At(timeUs);var d=state.Definition;
            result.Add(new(name,amount,state.Capacity,state.StoppedAtUs is not null ? 0 : RechargeMath.Rate(state.Capacity,state.RechargeSeconds,state.Capacity==0?0:amount/state.Capacity),
                state.AnchorUs,state.AnchorAmount,state.StoppedAtUs,name=="capacitor"?"gj":"hp"){BaseCapacity=d.Capacity,BaseRechargeSeconds=d.RechargeSeconds,RechargeSeconds=state.RechargeSeconds});
        }
        return result;
    }
    public static void Validate(ShipState ship,ShipState initial,long timeUs)
    {
        foreach(var (state,original,amount) in new[]{(ship.CapacitorRecharge,initial.CapacitorRecharge,ship.Capacitor),
            (ship.ShieldRecharge,initial.ShieldRecharge,ship.Defense?.Layers[0].Hitpoints??0)})
        {
            if((state is null)!=(original is null))throw new EngineException("CHECKPOINT_RESOURCE","Resource representation changed.");
            if(state is null)continue;
            if(state.Definition!=original!.Definition||!double.IsFinite(state.AnchorAmount)||state.AnchorAmount<0||state.AnchorAmount>state.Capacity
                ||state.AnchorUs<0||state.AnchorUs>timeUs||state.StoppedAtUs is long stopped&&(stopped<state.AnchorUs||stopped>timeUs)
                ||ship.Destroyed!=(state.StoppedAtUs is not null)||state.At(timeUs)!=amount)
                throw new EngineException("CHECKPOINT_RESOURCE","Invalid anchor, recharge definition, death state or derived amount.");
        }
    }
}
