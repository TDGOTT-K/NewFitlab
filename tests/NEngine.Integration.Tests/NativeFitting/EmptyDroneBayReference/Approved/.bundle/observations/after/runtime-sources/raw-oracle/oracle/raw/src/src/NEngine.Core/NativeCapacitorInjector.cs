using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeCapacitorInjector
{
    public const string Policy="native-fixed-charge-post-payment-cycle-end-reload-v1";
    public static bool Is(AbilityState ability)=>ability.Energy?.Operation=="inject";
    public static EveCapacitorInjectorProjection Read(NativeMotionBinding binding,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces){
        var module=binding.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+ability.Id);
        var charge=binding.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="charge."+ability.Id);
        if(module is not {CategoryId:7,GroupId:76}||charge is not {CategoryId:8,GroupId:87}||charge.OtherId!=module.Id
            ||binding.ActivationCosts.GetValueOrDefault(ability.Id) is not {EffectId:48,AttributeId:null})
            throw new EngineException("NATIVE_INJECTOR_BINDING","Exact injector, installed booster charge and discharge-free effect required.");
        return EveCapacitorInjector.Project(new(){Id=ability.Id,TypeId=module.TypeId,ChargeTypeId=charge.TypeId},(node,attribute)=>
            traces.TryGetValue(node+"/"+attribute,out var trace)?trace:throw new EngineException("NATIVE_INJECTOR_BINDING","Missing sourced injector attribute."));
    }
    public static void Validate(NativeMotionBinding binding,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces){
        var p=Read(binding,ability,traces);var charge=binding.Snapshot.Graph.Items.Single(i=>i.Id=="charge."+ability.Id);
        if(ability.Mechanism!="energy"||ability.AmmoPerActivation!=1||ability.CapacitorCost!=0
            ||ability.ReloadSettings is not {} reload||reload.Capacity!=p.MagazineCharges||reload.DurationUs!=(long)Math.Round(p.ReloadSeconds*1e6)
            ||reload.CargoKey is not null&&reload.CargoKey!=EveAmmoCargo.PoolKey(charge.TypeId)
            ||binding.ChargeVariants.ContainsKey(ability.Id)||binding.ScriptVariants.ContainsKey(ability.Id))
            throw new EngineException("NATIVE_INJECTOR_BINDING","Injector ammunition, reload or fixed-charge policy differs from sourced inputs.");
    }
}
