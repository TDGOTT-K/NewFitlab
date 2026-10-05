using System.Globalization;
using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveBoosterRoll(int EffectId,double Probability,double Sample,bool Applied);
public sealed record EveBoosterDose(string InstanceId,int TypeId,int Slot,double DurationSeconds,List<EveBoosterRoll> Rolls);
public sealed record EveBoosterAdmission(bool Admitted,List<FitIssue> Errors,List<FitIssue> Warnings);
public sealed record EveBoosterFitRoll(EveBoosterConsumption Receipt,EveBoosterAdmission Before,EveBoosterAdmission After,EveFitAnalysis SelectedAnalysis)
{
    public string Scope=>"read_only_sample_receipt_separate_from_fitting_admission_not_live_consumption";
}
public sealed record EveBoosterConsumption
{
    public int SchemaVersion { get; init; } = 1;
    public string RuleVersion { get; init; } = EveBoosterConsumptionLab.RuleVersion;
    public string RandomVersion { get; init; } = DeterministicRandom.Version;
    public required EveDataBinding Source { get; init; }
    public required EveFitRequest FrozenFit { get; init; }
    public required string FitHash { get; init; }
    public ulong Seed { get; init; }
    public required List<EveBoosterDose> Doses { get; init; }
}
public sealed record EveBoosterLifetime(string InstanceId,string Status,double ExpiresAtSeconds);
public sealed record EveBoosterObservation(string RuleVersion,double ElapsedSeconds,List<EveBoosterLifetime> Lifetimes,EveFitAnalysis Analysis)
{
    public required EveFitRequest Fit { get; init; }
    public string Verification => "frozen_fit_consumption_and_expiry_projection";
    public bool FullCombatSupported => false;
}

/// <summary>Frozen, simultaneous consumption experiment. No live combat HP/capacitor transition is implied.</summary>
public sealed class EveBoosterConsumptionLab(SdeStore store)
{
    public const string RuleVersion="eve-booster-consumption-v1";
    private EveDataBinding Binding=>new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion);
    public EveBoosterConsumption Consume(EveFitRequest request,ulong seed)
    {
        var fit=Wire.Clone(request);
        EveBoosters.ValidateInput(fit.Boosters);
        if(fit.Boosters.Count==0||fit.Boosters.Any(b=>b.EnabledSideEffects.Count!=0))
            throw new EngineException("BOOSTER_CONSUMPTION_INPUT","Provide boosters without preselected side effects; the consumption operation owns their outcomes.");
        var analysis=new EveFitting(store).Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("BOOSTER_CONSUMPTION_ADMISSION","Complete valid fitting and trained consumption prerequisites required.");
        var doses=RollDoses(analysis.Boosters,seed);
        // Preserve the historical strict operation and its replay semantics.
        var selected=new EveFitting(store).Analyze(Select(fit,doses,0));
        if(!selected.StaticCoverageComplete||selected.Errors.Count!=0||selected.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))throw new EngineException("BOOSTER_CONSUMPTION_ADMISSION","Sampled branch is not supported.");
        return new(){Source=Binding,FrozenFit=fit,FitHash=Wire.Hash(fit),Seed=seed,Doses=doses};
    }
    public EveBoosterFitRoll RollForFit(EveFitRequest request,ulong seed)
    {
        var fit=Wire.Clone(request);
        EveBoosters.ValidateInput(fit.Boosters);
        if(fit.Boosters.Count==0||fit.Boosters.Any(b=>b.EnabledSideEffects.Count!=0))
            throw new EngineException("BOOSTER_CONSUMPTION_INPUT","Provide boosters without preselected side effects.");
        var analysis=new EveFitting(store).Analyze(fit);
        if(!analysis.StaticCoverageComplete)
            throw new EngineException("BOOSTER_ROLL_COVERAGE","Complete probability dependencies are required to sample a receipt.");
        var doses=RollDoses(analysis.Boosters,seed);
        var selected=new EveFitting(store).Analyze(Select(fit,doses,0));
        var receipt=new EveBoosterConsumption{Source=Binding,FrozenFit=fit,FitHash=Wire.Hash(fit),Seed=seed,Doses=doses};
        return new(receipt,Admission(analysis),Admission(selected),selected);
    }
    static EveBoosterAdmission Admission(EveFitAnalysis a)=>new(a.StaticCoverageComplete&&a.Errors.Count==0&&!a.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"),[..a.Errors],[..a.Warnings]);
    internal static List<EveBoosterDose> RollDoses(IEnumerable<EveBoosterProjection> projections,ulong seed)
    {
        var doses=new List<EveBoosterDose>();
        foreach(var booster in projections.OrderBy(b=>b.InstanceId,StringComparer.Ordinal)){
            var rolls=new List<EveBoosterRoll>();
            foreach(var effect in booster.SideEffects){
                var sample=DeterministicRandom.EffectSample(seed,"booster."+booster.InstanceId,booster.TypeId.ToString(CultureInfo.InvariantCulture),0,
                    RuleVersion+"."+effect.EffectId.ToString(CultureInfo.InvariantCulture),"pilot");
                rolls.Add(new(effect.EffectId,effect.Probability,sample,sample<effect.Probability));
            }
            doses.Add(new(booster.InstanceId,booster.TypeId,booster.Slot,booster.DurationSeconds,rolls));
        }
        return doses;
    }
    public EveBoosterObservation Observe(EveBoosterConsumption input,double elapsedSeconds)
        =>ObserveCore(input,elapsedSeconds,false);
    public EveBoosterObservation ObserveRoll(EveBoosterConsumption input,double elapsedSeconds)
        =>ObserveCore(input,elapsedSeconds,true);
    private EveBoosterObservation ObserveCore(EveBoosterConsumption input,double elapsedSeconds,bool planning)
    {
        if(!double.IsFinite(elapsedSeconds)||elapsedSeconds<0)throw new EngineException("BOOSTER_TIME","Elapsed seconds must be finite and nonnegative.");
        var receipt=Wire.Clone(input);
        if(receipt.FrozenFit is null)throw new EngineException("BOOSTER_CONSUMPTION_RECEIPT","A frozen fit is required in the receipt.");
        if(receipt.SchemaVersion!=1||receipt.RuleVersion!=RuleVersion||receipt.RandomVersion!=DeterministicRandom.Version||receipt.Source!=Binding)
            throw new EngineException("BOOSTER_CONSUMPTION_SOURCE","Consumption requires its pinned source and rules.");
        if(receipt.FitHash!=Wire.Hash(receipt.FrozenFit)||Wire.Hash(receipt)!=Wire.Hash(planning?RollForFit(receipt.FrozenFit,receipt.Seed).Receipt:Consume(receipt.FrozenFit,receipt.Seed)))
            throw new EngineException("BOOSTER_CONSUMPTION_RECEIPT","Frozen inputs, durations or sampled outcomes differ from the receipt.");
        var fit=Select(receipt.FrozenFit,receipt.Doses,elapsedSeconds);
        var analysis=new EveFitting(store).Analyze(fit);
        return new(RuleVersion,elapsedSeconds,receipt.Doses.Select(d=>new EveBoosterLifetime(d.InstanceId,elapsedSeconds<d.DurationSeconds?"active":"expired",d.DurationSeconds)).ToList(),analysis){Fit=fit};
    }
    private static EveFitRequest Select(EveFitRequest fit,List<EveBoosterDose> doses,double time)=>fit with{
        Boosters=fit.Boosters.Where(b=>time<doses.Single(d=>d.InstanceId==b.Id).DurationSeconds).Select(b=>b with{
            EnabledSideEffects=doses.Single(d=>d.InstanceId==b.Id).Rolls.Where(r=>r.Applied).Select(r=>r.EffectId).ToList()
        }).ToList()
    };
}
