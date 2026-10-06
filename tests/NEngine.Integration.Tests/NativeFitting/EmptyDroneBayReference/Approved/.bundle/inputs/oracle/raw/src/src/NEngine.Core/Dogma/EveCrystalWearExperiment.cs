using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCrystalWearInput(EveDataBinding Source,int TypeId,CrystalWearSettings Settings,IReadOnlyList<SdeValue> Attributes);
public sealed record EveCrystalWearPlan
{
    public required int TypeId { get; init; }
    public required string CrystalId { get; init; }
    public required ulong Seed { get; init; }
    public required decimal InitialDamage { get; init; }
    public required int Cycles { get; init; }
}
public sealed record EveCrystalWearResult(EveCrystalWearPlan Plan,EveCrystalWearInput Input,CrystalWearState State,
    CrystalWearLifetime Lifetime,decimal Damage,bool Destroyed,IReadOnlyList<CrystalWearSample> DamageSamples)
{
    public string Scope=>"isolated_admitted_cycle_wear_experiment_not_native_battle_or_crystal_exchange";
    public string RuleVersion=>CrystalWear.RuleVersion;
}
public static class EveCrystalWearExperiment
{
    public const string InputRule="eve-laser-crystal-wear-source-v1";
    public static EveCrystalWearInput Read(SdeStore store,int typeId)
    {
        var raw=store.Read("types",typeId);var group=SdeCompiler.Integer(raw,"groupID");
        if(group is not(86 or 374 or 375)||SdeCompiler.Integer(store.Read("groups",group),"categoryID")!=8
            ||!raw.GetProperty("published").GetBoolean())throw new EngineException("EVE_CRYSTAL_TYPE","A published frequency or advanced laser crystal is required.");
        var values=new List<SdeValue>();
        double Attribute(int id,int unit){var v=store.Attribute(typeId,id);if(v.UnitId!=unit||!double.IsFinite(v.Value)||v.Value<0)throw new EngineException("EVE_CRYSTAL_ATTRIBUTE",id.ToString());values.Add(v);return v.Value;}
        var hp=Attribute(9,113);var chance=Attribute(783,127);var damage=Attribute(784,113);var flag=Attribute(786,137);
        if(flag is not(0 or 1)||hp>1e9||damage>1e9)throw new EngineException("EVE_CRYSTAL_ATTRIBUTE","Bounded crystal HP, damage and explicit damageable flag required.");
        var settings=new CrystalWearSettings(flag==1,(decimal)hp,chance,(decimal)damage);CrystalWear.Validate(settings);
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,InputRule),typeId,settings,values);
    }
    public static EveCrystalWearResult Run(SdeStore store,EveCrystalWearPlan plan)
    {
        if(plan.Cycles<0||plan.Cycles>CrystalWear.MaximumCycles)throw new EngineException("CRYSTAL_CYCLE_BUDGET","Use 0..200000 admitted cycles.");
        var input=Read(store,plan.TypeId);var state=CrystalWear.Create(input.Settings,plan.CrystalId,plan.InitialDamage);var samples=new List<CrystalWearSample>();
        for(var i=0;i<plan.Cycles&&!CrystalWear.Destroyed(input.Settings,state);i++){
            var transition=CrystalWear.Advance(input.Settings,state,plan.Seed);state=transition.State;
            if(transition.Sample.Damaged)samples.Add(transition.Sample);
        }
        return new(plan,input,state,CrystalWear.Lifetime(input.Settings,state),CrystalWear.Damage(input.Settings,state),CrystalWear.Destroyed(input.Settings,state),samples);
    }
}
