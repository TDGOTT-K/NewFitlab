using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveCrystalInstance
{
    public required string Id { get; init; }
    public required decimal InitialDamage { get; init; }
}
public sealed record EveCrystalExperiment
{
    public required string Policy { get; init; }
    public required Dictionary<string,EveCrystalInstance> Instances { get; init; }
}

public sealed record EveCrystalProjection(int TypeId,bool TakesDamage,bool FixedRuntimeSupported,string RuleVersion="fixed-undamaged-laser-crystal-v1")
{
    public string Scope=>"installed_crystal_identity_in_fitting_graph_no_consumable_magazine_no_runtime_exchange";
    public string? RuntimeUnsupportedReason=>TakesDamage?"CRYSTAL_WEAR_EXPERIMENT_REQUIRED":null;
}
public static class EveCrystals
{
    public static Dictionary<string,InstalledCrystal> Installations(EveFitAnalysis analysis,EveCrystalExperiment? experiment)
    {
        if(experiment is null)return [];
        var weapons=analysis.Weapons.Where(p=>p.Value.Crystal is not null).ToDictionary();
        if(experiment.Policy!=CrystalRuntime.Policy||experiment.Instances is null||weapons.Count==0||experiment.Instances.Count!=weapons.Count
            ||!weapons.Keys.Order(StringComparer.Ordinal).SequenceEqual(experiment.Instances.Keys.Order(StringComparer.Ordinal)))
            throw new EngineException("EVE_CRYSTAL_EXPERIMENT","An explicit timing policy and one physical instance per loaded laser are required.");
        var result=new Dictionary<string,InstalledCrystal>();
        foreach(var (id,weapon) in weapons){
            var instance=experiment.Instances[id]??throw new EngineException("EVE_CRYSTAL_EXPERIMENT","Missing crystal instance.");
            double Read(int attribute,int unit){
                if(!analysis.Attributes.TryGetValue("charge."+id+"/"+attribute,out var t)||t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value))
                    throw new EngineException("EVE_CRYSTAL_ATTRIBUTE","Explicit fitted crystal attributes required.");
                return t.Value;
            }
            var flag=Read(786,137);if(flag is not(0 or 1))throw new EngineException("EVE_CRYSTAL_ATTRIBUTE","Invalid damage flag.");
            var settings=new CrystalWearSettings(flag==1,(decimal)Read(9,113),Read(783,127),(decimal)Read(784,113));
            _=CrystalWear.Create(settings,instance.Id,instance.InitialDamage);
            result.Add(id,new(instance.Id,weapon.ChargeTypeId,settings,instance.InitialDamage,experiment.Policy));
        }
        if(result.Values.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()!=result.Count)throw new EngineException("CRYSTAL_INSTANCE_DUPLICATE","Distinct installed crystals require distinct identities.");
        return result;
    }
    public static void ValidateActivation(DogmaItem module,JsonElement effect,bool isDefault)
    {
        if(module.CategoryId!=7||module.GroupId!=53||!isDefault||effect.GetProperty("name").GetString()!="targetAttack"
            ||effect.GetProperty("effectCategoryID").GetInt32()!=2||effect.GetProperty("durationAttributeID").GetInt32()!=51
            ||effect.GetProperty("dischargeAttributeID").GetInt32()!=6||effect.TryGetProperty("modifierInfo",out var modifiers)&&modifiers.GetArrayLength()!=0)
            throw new EngineException("EVE_LASER_METADATA","Expected sourced energy turret activation.");
    }
    public static EveCrystalProjection Project(DogmaEvaluator evaluator,DogmaItem charge)
    {
        var damage=evaluator.Evaluate(charge.Id,786);
        if(!charge.Attributes.ContainsKey(786)||damage.Value is not(0 or 1))throw new EngineException("EVE_CRYSTAL_METADATA","Explicit crystalsGetDamaged flag required.");
        return new(charge.TypeId,damage.Value==1,damage.Value==0);
    }
}
