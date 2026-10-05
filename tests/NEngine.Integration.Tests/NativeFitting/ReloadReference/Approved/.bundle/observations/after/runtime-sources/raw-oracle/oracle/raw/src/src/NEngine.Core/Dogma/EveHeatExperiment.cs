namespace NEngine.Core.Dogma;

public sealed record HeatSegment(double Seconds,List<string> ActiveOverheatedModules);
public sealed record HeatPlan(List<HeatSegment> Segments){public Dictionary<string,double> InitialFractions { get; init; }=[];}
public sealed record HeatRisk(string SourceModuleId,string RecipientModuleId,bool RecipientOnline,double ConditionalChance,double DamageIfHit)
{
    public string Scope=>"conditional_on_recipient_eligibility_no_roll_or_damage_applied";
}
public sealed record HeatRackSample(string Rack,long TimeUs,double Before,double After,HeatAnchor Anchor,IReadOnlyList<string> HeatedModules,IReadOnlyList<HeatRisk> EndpointRisk);
public sealed record EveHeatExperiment(EveHeatInput Input,HeatPlan Plan,IReadOnlyList<HeatRackSample> Samples)
{
    public string RuleVersion=>HeatMath.RuleVersion;
    public bool RuntimeOverheatingSupported=>false;
    public string Scope=>"declared_constant_activity_segments_rack_curves_and_conditional_endpoint_risk_no_burnout";
    public static EveHeatExperiment Run(EveHeatInput input,HeatPlan plan){
        if(input.RuleVersion!=EveHeat.RuleVersion||plan?.Segments is null||plan.Segments.Count is <1 or >1000||plan.InitialFractions is null||plan.InitialFractions.Keys.Any(k=>!input.Racks.Any(r=>r.Name==k)))throw new EngineException("HEAT_PLAN","Bounded segments and known initial racks required.");
        if(input.Racks.Any(r=>r.Capacity.Value!=100))throw new EngineException("HEAT_CAPACITY_POLICY","Community normalized heat curve currently requires the verified capacity 100 convention.");
        var anchors=input.Racks.ToDictionary(r=>r.Name,r=>new HeatAnchor(0,plan.InitialFractions.GetValueOrDefault(r.Name),false,0,r.Dissipation.Value));foreach(var a in anchors.Values)HeatMath.Validate(a);
        var known=input.Racks.SelectMany(r=>r.Slots).Where(s=>s.Module is not null).ToDictionary(s=>s.Module!.Id,s=>s.Module!);var samples=new List<HeatRackSample>();long now=0;
        foreach(var segment in plan.Segments){
            if(segment is null||!double.IsFinite(segment.Seconds)||segment.Seconds is <.000001 or >3600||segment.ActiveOverheatedModules is null||segment.ActiveOverheatedModules.Count>96||segment.ActiveOverheatedModules.Distinct().Count()!=segment.ActiveOverheatedModules.Count)throw new EngineException("HEAT_PLAN","Distinct declared active overheated modules and bounded positive duration required.");
            foreach(var id in segment.ActiveOverheatedModules)if(!known.TryGetValue(id,out var m)||!m.Online||m.OverloadEffectIds.Count==0||m.GenerationCoefficient is null||m.DamagePerSuccessfulRoll is null||input.ThermodynamicsLevel<1)throw new EngineException("HEAT_MODULE_UNAVAILABLE","Online overload metadata and trained Thermodynamics required: "+id);
            var end=checked(now+(long)Math.Ceiling(segment.Seconds*1e6));if(end>3600_000_000L)throw new EngineException("HEAT_PLAN","Experiment horizon exceeds one hour.");
            foreach(var rack in input.Racks){
                var heated=rack.Slots.Where(s=>s.Module is {} m&&segment.ActiveOverheatedModules.Contains(m.Id)).ToArray();var before=anchors[rack.Name].At(now);var rate=input.GenerationMultiplier.Value*heated.Sum(s=>s.Module!.GenerationCoefficient!.Value);
                var anchor=HeatMath.Change(anchors[rack.Name],now,heated.Length!=0,rate,rack.Dissipation.Value);anchors[rack.Name]=anchor;var after=anchor.At(end);var risk=new List<HeatRisk>();
                foreach(var source in heated)foreach(var recipient in rack.Slots.Where(s=>s.Module is not null))risk.Add(new(source.Module!.Id,recipient.Module!.Id,recipient.Module.Online,HeatMath.DamageChance(after,input.OnlineRackModules,input.TotalHighMidLowAndRigSlots,rack.Attenuation.Value,rack.Slots.Count,source.Index,recipient.Index),source.Module.DamagePerSuccessfulRoll!.Value));
                samples.Add(new(rack.Name,end,before,after,anchor,heated.Select(s=>s.Module!.Id).ToArray(),risk));
            }
            now=end;
        }
        return new(Wire.Clone(input),Wire.Clone(plan),samples);
    }
}
