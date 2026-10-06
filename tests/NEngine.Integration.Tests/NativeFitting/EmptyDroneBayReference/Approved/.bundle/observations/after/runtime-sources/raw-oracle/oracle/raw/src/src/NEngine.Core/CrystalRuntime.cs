using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record InstalledCrystal(string Id,int TypeId,CrystalWearSettings Settings,
    [property:System.Text.Json.Serialization.JsonRequired] decimal InitialDamage,string Policy);
public sealed record CrystalStatus(string Id,int TypeId,decimal Damage,decimal Hitpoints,bool Destroyed,long Cycles);

public static class CrystalRuntime
{
    public const string Policy="crystal-wear-on-admitted-shot-v1";
    public static CrystalStatus? Observe(AbilityState ability)
    {
        if(ability.Crystal is not {} crystal)return null;
        var state=ability.CrystalWear??throw new EngineException("CRYSTAL_WEAR_STATE","Installed crystal is missing its state.");
        return new(crystal.Id,crystal.TypeId,CrystalWear.Damage(crystal.Settings,state),crystal.Settings.Hitpoints,CrystalWear.Destroyed(crystal.Settings,state),state.Cycles);
    }
    public static CrystalWearState? Initialize(AbilityDefinition ability)
    {
        if(ability.Crystal is not {} crystal)return null;
        if(crystal.Policy!=Policy||crystal.TypeId<=0||ability.Mechanism!="direct"||ability.Turret is null||ability.AmmoPerActivation!=0||ability.Reload is not null)
            throw new EngineException("CRYSTAL_INSTALLATION","An explicit fixed crystal policy and non-consuming turret are required.");
        return CrystalWear.Create(crystal.Settings,crystal.Id,crystal.InitialDamage);
    }
    public static string? Failure(AbilityState ability)=>ability.Crystal is {} crystal&&ability.CrystalWear is {} state
        ?CrystalWear.Destroyed(crystal.Settings,state)?"CRYSTAL_DESTROYED":state.Cycles>=CrystalWear.MaximumCycles?"CRYSTAL_CYCLE_BUDGET":null:null;
    public static CrystalWearSample? Fired(AbilityState ability,ulong seed)
    {
        if(ability.Crystal is not {} crystal)return null;
        var state=ability.CrystalWear??throw new EngineException("CRYSTAL_WEAR_STATE","Installed crystal is missing its state.");
        if(state.Cycles!=ability.Activations-1)throw new EngineException("CRYSTAL_CYCLE_ACCOUNTING","Wear advances exactly once per admitted activation.");
        var transition=CrystalWear.Advance(crystal.Settings,state,seed);ability.CrystalWear=transition.State;
        if(transition.Sample.Destroyed){ability.Active=false;ability.Retry=null;}
        return transition.Sample;
    }
    public static void ValidateState(AbilityState ability,ulong seed)
    {
        if(ability.Crystal is null){if(ability.CrystalWear is not null)throw new EngineException("CHECKPOINT_CRYSTAL","Unbound crystal state.");return;}
        var state=ability.CrystalWear;var initial=ability.Crystal;
        if(state is null||state.CrystalId!=initial.Id||state.InitialDamage!=initial.InitialDamage||state.Cycles!=ability.Activations||CrystalWear.Destroyed(initial.Settings,state)&&ability.Active)
            throw new EngineException("CHECKPOINT_CRYSTAL","Crystal identity, initial damage or paid cycles changed.");
        CrystalWear.VerifyHistory(initial.Settings,state,seed);
    }
    public static void ValidateNative(NativeMotionBinding binding,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        foreach(var ability in ship.Abilities.Where(a=>a.Crystal is not null)){
            var crystal=ability.Crystal!;
            var module=binding.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+ability.Id);
            var charge=binding.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="charge."+ability.Id);
            if(module?.GroupId!=53||charge?.TypeId!=crystal.TypeId||crystal.Policy!=Policy)throw new EngineException("NATIVE_CRYSTAL_BINDING","Installed crystal differs from its native laser graph.");
            double Read(int id,int unit){
                if(!traces.TryGetValue(charge.Id+"/"+id,out var t)||t.UnitId!=unit||!charge.Attributes.ContainsKey(id)||!double.IsFinite(t.Value))throw new EngineException("NATIVE_CRYSTAL_BINDING","Explicit native crystal attributes required.");
                return t.Value;
            }
            var settings=new CrystalWearSettings(Read(786,137)==1,(decimal)Read(9,113),Read(783,127),(decimal)Read(784,113));
            if(Read(786,137) is not(0 or 1)||settings!=crystal.Settings)throw new EngineException("NATIVE_CRYSTAL_BINDING","Crystal durability differs from source attributes.");
        }
    }
}
