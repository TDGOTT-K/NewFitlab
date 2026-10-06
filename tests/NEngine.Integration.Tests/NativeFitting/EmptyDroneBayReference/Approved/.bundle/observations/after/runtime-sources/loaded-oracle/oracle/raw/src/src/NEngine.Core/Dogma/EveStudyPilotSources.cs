using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveStudyPilotSource
{
    public required string FitHash { get; init; }
    public EveCharacterSkillSnapshot? Character { get; init; }
    public EveBoosterPlanReceipt? BoosterPlan { get; init; }
    public EveBoosterConsumption? BoosterConsumption { get; init; }
    public double? ElapsedSeconds { get; init; }
}

/// <summary>Bind retained provenance to actual study fits; all game rules stay in their existing authorities.</summary>
public static class EveStudyPilotSources
{
    static string Skills(Dictionary<int,int> skills)=>Wire.Hash(skills.Where(p=>p.Value!=0).OrderBy(p=>p.Key).ToArray());
    public static void Validate(SdeStore store,EveStudyRequest request){
        var sources=request.PilotSources;
        if(sources is null||sources.Count>64||sources.Any(s=>s is null||string.IsNullOrWhiteSpace(s.FitHash))
            ||sources.Select(s=>s.FitHash).Distinct(StringComparer.Ordinal).Count()!=sources.Count)
            throw new EngineException("STUDY_PILOT_INPUT","At most 64 unique fit-bound pilot sources required.");
        if(sources.Count==0)return;
        var fits=new[]{request.Fit}.Concat(request.Targets.Select(t=>t.Fit))
            .Concat(request.Capacitor?.External?.Where(e=>e?.SourceFit is not null).Select(e=>e.SourceFit!)??[])
            .Concat(new[]{request.Context}.Concat(request.Targets.Where(t=>t.Context is not null).Select(t=>t.Context!)).SelectMany(ContextFits))
            .GroupBy(Wire.Hash).ToDictionary(g=>g.Key,g=>g.First());
        foreach(var source in sources){
            if(!fits.TryGetValue(source.FitHash,out var fit))throw new EngineException("STUDY_PILOT_BINDING","Pilot source must reference a current primary, target, external capacitor or static environment source fit hash.");
            if(source.Character is null&&source.BoosterPlan is null&&source.BoosterConsumption is null
                ||source.BoosterPlan is not null&&source.BoosterConsumption is not null
                ||source.BoosterConsumption is null&&source.ElapsedSeconds is not null)
                throw new EngineException("STUDY_PILOT_INPUT","Provide character and/or one receipt kind; elapsed time belongs only to fit consumption receipts.");
            if(source.Character is not null){
                var character=EveCharacterSkills.Analyze(store,new(fit.BuildNumber,source.Character));
                if(fit.OmittedSkills!="untrained"||Skills(character.ActiveSkills)!=Skills(fit.Skills))
                    throw new EngineException("STUDY_CHARACTER_BINDING","Snapshot active levels must match the fit; trained levels and SP do not substitute for active levels.");
            }
            if(source.BoosterPlan is {} receipt){
                var verified=new EveBoosterPlans(store).Verify(receipt);var plan=verified.Receipt.Plan;
                var selected=plan.Boosters.Select(b=>b with{EnabledSideEffects=verified.Receipt.Doses.Single(d=>d.InstanceId==b.Id).Rolls.Where(r=>r.Applied).Select(r=>r.EffectId).ToList()}).ToList();
                if(plan.BuildNumber!=fit.BuildNumber||plan.OmittedSkills!=fit.OmittedSkills||Skills(plan.Skills)!=Skills(fit.Skills)
                    ||Wire.Hash(plan.Implants.OrderBy(i=>i.Id).ToArray())!=Wire.Hash(fit.Implants.OrderBy(i=>i.Id).ToArray())
                    ||BoosterIdentity(selected)!=BoosterIdentity(fit.Boosters))
                    throw new EngineException("STUDY_BOOSTER_BINDING","Verified plan pilot inputs and selected outcomes must match the fit.");
            }
            if(source.BoosterConsumption is {} consumption){
                if(source.ElapsedSeconds is not double elapsed)throw new EngineException("STUDY_PILOT_INPUT","Explicit elapsed seconds required for consumption provenance.");
                var observation=new EveBoosterConsumptionLab(store).ObserveRoll(consumption,elapsed);
                if(Wire.Hash(observation.Fit)!=source.FitHash)throw new EngineException("STUDY_BOOSTER_BINDING","Verified fit receipt and elapsed-time selection must match the current fit.");
            }
        }
    }
    static IEnumerable<EveFitRequest> ContextFits(EveMetricContext c)
        =>(c.CommandBurstSources?.Select(s=>s.Fit)??[]).Concat(c.PhenomenaSources?.Select(s=>s.Fit)??[])
            .Concat(c.RemoteTrackingSources?.Select(s=>s.Fit)??[]).Concat(c.WeaponDisruptionSources?.Select(s=>s.Fit)??[])
            .Concat(c.RemoteSensorSources?.Select(s=>s.Fit)??[]).Concat(c.SensorDampeningSources?.Select(s=>s.Fit)??[]).Concat(c.EwarSources?.Select(s=>s.Fit)??[]).Concat(c.EcmSources?.Select(s=>s.Fit)??[])
            .Concat(c.RemoteRepairSources?.Select(s=>s.Fit)??[])
            .Concat(c.RemoteRepairDroneSources?.Select(s=>s.Fit)??[]);
    static string BoosterIdentity(List<EveFitBooster> boosters){
        EveBoosters.ValidateInput(boosters);
        return Wire.Hash(boosters.OrderBy(b=>b.Id).Select(b=>b with{EnabledSideEffects=b.EnabledSideEffects.Order().ToList()}).ToArray());
    }
}
