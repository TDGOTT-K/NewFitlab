using System.Text.Json;
namespace NEngine.Core.Dogma;

public sealed record EveRepairSpoolStep(int CompletedCycles,double Multiplier,double Amount,double NominalHpPerSecond);
public sealed record EveRepairSpoolProjection(double BonusPerCycle,double MaximumBonus,int CyclesToMaximum,
    double MaximumAmount,double MaximumNominalHpPerSecond,IReadOnlyList<EveRepairSpoolStep> Steps)
{
    public string RuleVersion=>"mutadaptive-static-spool-v1";
    public string Scope=>"same_target_uninterrupted_completed_cycle_reference_before_range_and_receiver_not_runtime_delivery";
    public string BaseProjection=>"initial_unspooled";
    public bool RuntimeSupported=>false;
}
public static class EveMutadaptiveRepair
{
    public const int EffectId=7166;
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect){
        if(effect.GetProperty("name").GetString()!="ShipModuleRemoteArmorMutadaptiveRepairer"
            ||effect.GetProperty("guid").GetString()!="effects.TriglavianBeam,effects.AttackMode"
            ||!effect.TryGetProperty("distribution",out var distribution)||distribution.GetInt32()!=2
            ||new[]{"isAssistance","propulsionChance","published"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.True)
            ||new[]{"electronicChance","isOffensive","isWarpSafe","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||effect.TryGetProperty("falloffAttributeID",out _))
            throw new EngineException("MUTADAPTIVE_REPAIR_METADATA","Reviewed mutadaptive assistance signature required.");
        foreach(var id in new[]{2796,2797,2044}){
            if(!module.Attributes.TryGetValue(id,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)||value.Value<0
                ||id!=2044&&value.Value==0||!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=(id==2044?1:127))
                throw new EngineException("MUTADAPTIVE_REPAIR_ATTRIBUTE","Explicit spool and falloff sources with correct units required: "+module.Id+"/"+id);
        }
    }
    public static EveRepairSpoolProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveRepairProjection repair){
        double Read(int id){var t=evaluator.Evaluate(module.Id,id);if(t.UnitId!=127||!double.IsFinite(t.Value)||t.Value<=0||t.Value>100)
            throw new EngineException("MUTADAPTIVE_REPAIR_VALUE","Positive bounded spool source required.");return t.Value;}
        var step=Read(2796);var maximum=Read(2797);
        // Decimal source ratios avoid an extra row from binary roundoff at the cap.
        decimal Decimal(double v){
            if(!decimal.TryParse(v.ToString("R",System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n)||n<=0)
                throw new EngineException("MUTADAPTIVE_REPAIR_VALUE","Spool source exceeds exact decimal projection precision.");
            return n;
        }
        if(maximum/step>1000)throw new EngineException("MUTADAPTIVE_REPAIR_BUDGET","Static spool table exceeds 1000 completed cycles.");
        var increment=Decimal(step);var cap=Decimal(maximum);var count=decimal.Ceiling(cap/increment);
        if(count>1000)throw new EngineException("MUTADAPTIVE_REPAIR_BUDGET","Static spool table exceeds 1000 completed cycles.");
        var rows=new List<EveRepairSpoolStep>();
        for(var n=0;n<=(int)count;n++){
            var multiplier=(double)(1+Math.Min(cap,n*increment));var amount=AttributeEvaluator.Finite(repair.Payload.Amount*multiplier);
            rows.Add(new(n,multiplier,amount,RepairSystem.Rate(amount,repair.CycleSeconds)));
        }
        return new(step,maximum,(int)count,rows[^1].Amount,rows[^1].NominalHpPerSecond,rows);
    }
}
