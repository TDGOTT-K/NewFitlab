using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeAncillaryRepairBinding(int EffectId,int ChargeTypeId,int ChargesPerCycle,int MagazineCapacity,long ReloadUs,DogmaModifier FuelModifier);
public sealed record AncillaryRepairPayment(bool Fueled,AmmunitionSpend Ammunition,double CapacitorCostGJ)
{
    public string RuleVersion { get; init; } = NativeAncillaryRepair.Policy;
}

public static class NativeAncillaryRepair
{
    public const string Policy="local_ancillary_paid_fuel_experiment_v1";
    public const string RemotePolicy="remote_ancillary_paid_fuel_experiment_v1";
    public static bool Local(int effect)=>effect is 4936 or 5275;
    public static bool Remote(int effect)=>effect is 6651 or 6652;
    public static bool Recognized(int effect)=>Local(effect)||Remote(effect);
    public static bool Shield(int effect)=>effect is 4936 or 6652;
    public static string SelectionPolicy(IEnumerable<int> effects)=>effects.Any(Remote)?RemotePolicy:Policy;
    public static string PaymentPolicy(int effect)=>Remote(effect)?RemotePolicy:Policy;
    public static bool Is(AbilityState ability)=>ability.AncillaryRepair is not null;
    public static NativeAncillaryRepairBinding Compile(DogmaGraph graph,string id,int effect,int chargeType)
    {
        var module=graph.Items.SingleOrDefault(i=>i.Id=="module."+id);
        var charge=graph.Items.SingleOrDefault(i=>i.Id=="charge."+id);
        var shield=Shield(effect);
        var group=effect switch{4936=>1156,5275=>1199,6652=>1697,6651=>1698,_=>0};
        if(!Recognized(effect)||module is null||charge is null||module.CategoryId!=7
            ||!module.Online||!charge.Online||module.Overheated
            ||module.GroupId!=group||charge.TypeId!=chargeType||charge.CategoryId!=8
            ||charge.GroupId!=(shield?87:916)||module.OtherId!=charge.Id||charge.OtherId!=module.Id
            ||module.OwnerId!=charge.OwnerId||module.ShipId!=charge.ShipId)
            throw new EngineException("NATIVE_ANCILLARY_BINDING","A fixed source-bound ancillary repair and reciprocal compatible fuel mount are required.");
        EveAncillaryRepairs.Validate(graph,module);
        var evaluator=new DogmaEvaluator(graph);
        double Read(string item,int attribute,int? unit){
            var trace=evaluator.Evaluate(item,attribute);
            if(trace.UnitId!=unit||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)||trace.Value<=0)
                throw new EngineException("NATIVE_ANCILLARY_BINDING","Explicit positive ancillary source attribute required: "+trace.Key);
            return trace.Value;
        }
        var rate=Read(module.Id,56,null);
        if(rate!=Math.Truncate(rate)||rate>100000)throw new EngineException("NATIVE_ANCILLARY_BINDING","A bounded complete fuel batch is required.");
        var capacity=EveReload.MagazineCharges(Read(module.Id,38,9),Read(charge.Id,161,9));
        var reload=checked((long)Math.Round(Read(module.Id,1795,101)*1000));
        if(capacity<rate||reload is <1 or >3600_000_000L)
            throw new EngineException("NATIVE_ANCILLARY_BINDING","A complete magazine and bounded source reload duration are required.");
        var modifiers=graph.Modifiers.Where(m=>shield?m.SourceId==charge.Id&&m.EffectId==804:m.Id==module.Id+".ancillary-fuel").ToArray();
        if(modifiers.Length!=1)throw new EngineException("NATIVE_ANCILLARY_BINDING","Exactly one reviewed fuel modifier is required.");
        var modifier=modifiers[0];
        if(modifier.SourceId!=(shield?charge.Id:module.Id)||modifier.SourceAttribute!=(shield?317:1886)
            ||modifier.TargetId!=module.Id||modifier.TargetAttribute!=(shield?6:84)||modifier.Operation!=(shield?6:4)
            ||modifier.EffectId!=(shield?804:effect)||modifier.PenaltyEligible||modifier.PenaltyGroup!="default"||modifier.Formula is not null)
            throw new EngineException("NATIVE_ANCILLARY_BINDING","Fuel modifier differs from the reviewed source signature.");
        return new(effect,chargeType,(int)rate,capacity,reload,modifier);
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        var runtimeIds=ship.Abilities.Select(a=>a.Id).ToHashSet(StringComparer.Ordinal);
        var expected=binding.Snapshot.Graph.Items.Where(i=>i.CategoryId==7&&EveAncillaryRepairs.Group(i.GroupId)
            &&i.Id.StartsWith("module.",StringComparison.Ordinal)&&(i.Online||runtimeIds.Contains(i.Id[7..])))
            .Select(i=>i.Id[7..]).Order(StringComparer.Ordinal).ToArray();
        if(binding.AncillaryRepairs is null||!expected.SequenceEqual(binding.AncillaryRepairs.Keys.Order(StringComparer.Ordinal))
            ||!expected.SequenceEqual(binding.ActivationCosts.Where(p=>Recognized(p.Value.EffectId)).Select(p=>p.Key).Order(StringComparer.Ordinal))
            ||!expected.SequenceEqual(ship.Abilities.Where(Is).Select(a=>a.Id).Order(StringComparer.Ordinal))
            ||(expected.Length==0?binding.AncillaryRepairPolicy is not null:
                binding.AncillaryRepairPolicy!=SelectionPolicy(binding.ActivationCosts.Where(p=>expected.Contains(p.Key)).Select(p=>p.Value.EffectId))))
            throw new EngineException("NATIVE_ANCILLARY_BINDING","Ancillary policy, native bindings and runtime abilities must cover exactly the ancillary modules.");
        foreach(var (id,input) in binding.AncillaryRepairs){
            var ability=ship.Abilities.Single(a=>a.Id==id);
            if(input is null||binding.ActivationCosts[id]!=new NativeActivationCost(input.EffectId,6)
                ||input!=ability.AncillaryRepair||input!=Compile(binding.Snapshot.Graph,id,input.EffectId,input.ChargeTypeId)
                ||ability.Mechanism!="repair"||ability.Repair?.Targeting!=(Remote(input.EffectId)?"remote":"self")
                ||ability.Repair.Layer!=(Shield(input.EffectId)?"shield":"armor")
                ||ability.Repair.Timing!=(Shield(input.EffectId)?"start":"end")
                ||ability.Repair.AmountSampling!=(input.EffectId==4936?"activation":"completion")
                ||ability.AmmoPerActivation!=input.ChargesPerCycle||ability.ReloadSettings is not {} settings
                ||settings.Capacity!=input.MagazineCapacity||settings.DurationUs!=input.ReloadUs
                ||settings.CargoKey!=EveAmmoCargo.PoolKey(input.ChargeTypeId)||ability.Reload.Reserve!=0
                ||binding.AmmoCargo?.Entries.SingleOrDefault(e=>e.TypeId==input.ChargeTypeId) is not {} cargo
                ||cargo.UnitCubicMeters!=new DogmaEvaluator(binding.Snapshot.Graph).Evaluate("charge."+id,161).Value
                ||binding.ChargeVariants.ContainsKey(id)||binding.ScriptVariants.ContainsKey(id))
                throw new EngineException("NATIVE_ANCILLARY_BINDING","Ancillary stock, amount sampling and fixed fuel identity must match their source binding.");
        }
    }
    public static void Overlay(DogmaGraph graph,WorldState world,ShipState ship,NativeMotionBinding native)
    {
        foreach(var (id,input) in native.AncillaryRepairs){
            var ability=ship.Abilities.Single(a=>a.Id==id);
            var fueled=world.AncillaryPaidContext is {} paid&&paid.ShipId==ship.Id&&paid.AbilityId==id
                ?paid.Payment.Fueled:AmmunitionSystem.HasEnough(ability);
            // Preserve charge nodes and reciprocal mounts until every strict graph patch is applied.
            if(!fueled)graph.Modifiers.RemoveAll(m=>m==input.FuelModifier);
        }
    }
    public static WorldState PaidContext(WorldState world,string ship,string ability,long activation)
    {
        if(!Is(world.Ships.Single(s=>s.Id==ship).Abilities.Single(a=>a.Id==ability)))return world;
        var repair=world.Repairs.SingleOrDefault(r=>r.SourceId==ship&&r.AbilityId==ability&&r.CauseId==activation.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var payment=repair?.AncillaryPayment??throw new EngineException("CHECKPOINT_ANCILLARY_REPAIR","An immutable paid ancillary repair sample is required.");
        return world with{AncillaryPaidContext=new(ship,ability,payment)};
    }
    public static AmmunitionSpend Consume(AbilityState ability)
    {
        if(!Is(ability)||AmmunitionSystem.HasEnough(ability)){
            var spent=AmmunitionSystem.Consume(ability);
            if(Is(ability))ability.AncillaryFueledActivations++;
            return spent;
        }
        return new(ability.Ammo,0,ability.Ammo);
    }
    public static bool StoppedReload(AbilityState ability)=>Is(ability)&&!ability.Active;
    public static void ValidatePayments(WorldState world)
    {
        foreach(var repair in world.Repairs){
            var ability=world.Ships.FirstOrDefault(s=>s.Id==repair.SourceId)?.Abilities.FirstOrDefault(a=>a.Id==repair.AbilityId);
            if(ability?.AncillaryRepair is not {} input){
                if(repair.AncillaryPayment is not null)throw new EngineException("CHECKPOINT_ANCILLARY_REPAIR","Fuel payment belongs only to an admitted ancillary repair.");
                continue;
            }
            var payment=repair.AncillaryPayment;var ammo=payment?.Ammunition;
            if(payment is null||ammo is null||payment.RuleVersion!=PaymentPolicy(input.EffectId)
                ||!double.IsFinite(payment.CapacitorCostGJ)||payment.CapacitorCostGJ<0
                ||ammo.RuleVersion!=AmmunitionSystem.RuleVersion||ammo.Before is <0||ammo.Before>input.MagazineCapacity
                ||payment.Fueled!=(ammo.Before>=input.ChargesPerCycle)||ammo.Consumed!=(payment.Fueled?input.ChargesPerCycle:0)
                ||ammo.After!=ammo.Before-ammo.Consumed
                ||(payment.Fueled?ammo.Cargo is null||ammo.Cargo.Key!=EveAmmoCargo.PoolKey(input.ChargeTypeId)
                    ||ammo.Cargo.BeforeConsumed<0||ammo.Cargo.AfterConsumed-ammo.Cargo.BeforeConsumed!=ammo.Consumed:ammo.Cargo is not null))
                throw new EngineException("CHECKPOINT_ANCILLARY_REPAIR","Paid fuel selection, complete batch consumption and cargo identity must agree.");
        }
        foreach(var ship in world.Ships)foreach(var ability in ship.Abilities){
            var repairs=world.Repairs.Where(r=>r.SourceId==ship.Id&&r.AbilityId==ability.Id).ToArray();
            if(Is(ability)?repairs.LongLength!=ability.Activations||repairs.LongCount(r=>r.AncillaryPayment?.Fueled==true)!=ability.AncillaryFueledActivations
                :ability.AncillaryFueledActivations!=0)
                throw new EngineException("CHECKPOINT_ANCILLARY_REPAIR","Paid repair history and fueled activation counters disagree.");
        }
    }
}

internal sealed record AncillaryPaidContext(string ShipId,string AbilityId,AncillaryRepairPayment Payment);
