using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NaniteRepairExperiment(string Policy,IReadOnlyDictionary<string,decimal> BasePasteUnitsPerHitpoint);
public sealed record NaniteRepairBinding(EveNaniteInput Input,NaniteRepairExperiment Experiment);
public sealed record NaniteRepairJob(string Id,string ShipId,string ModuleId,long StartedAtUs,long DueAtUs,long StartSequence,
    double InitialHitpoints,double TargetHitpoints,double RatePerMinute,decimal PasteUnitsPerHitpoint,int ReservedPaste,Intent Command)
{
    public string Status {get;init;}="pending";
    public long? EndedAtUs {get;init;}
    public long? EndSequence {get;init;}
    public string? Reason {get;init;}
    public double RestoredHitpoints {get;init;}
    public int? ConsumedPaste {get;init;}
    public int? ReturnedPaste {get;init;}
    public int? LostPaste {get;init;}
    public Intent? StopCommand {get;init;}
}
public sealed record NaniteRepairView(string ShipId,int AvailablePaste,IReadOnlyDictionary<string,double> ModuleHitpoints,IReadOnlyList<NaniteRepairJob> RecentJobs)
{
    public IReadOnlyList<ScriptNaniteModule> Modules {get;init;}=[];
    public int OmittedJobs {get;init;}
    public string Policy=>NaniteRepairSystem.Policy;
    public string NumericalRule=>NaniteRepairMath.RuleVersion;
    public string NativePasteQuantityState=>"unknown";
    public bool CheckpointRecoverySupported=>true;
}
public static class NaniteRepairSystem
{
    public const string Policy="native-rate-authored-base-paste-ceiling-reserve-partial-refund-experiment-v1";
    public static string PasteKey=>EveAmmoCargo.PoolKey(EveNaniteRepair.PasteTypeId);
    public static bool Pending(WorldState w,string ship,string? module=null)=>w.NaniteRepairs.Any(j=>j.ShipId==ship&&(module is null||j.ModuleId==module)&&j.Status=="pending");
    public static decimal ReservedVolume(WorldState w,string ship)=>w.NaniteRepairs.Where(j=>j.ShipId==ship&&j.Status=="pending").Sum(j=>j.ReservedPaste)*(decimal)(w.NaniteBindings.GetValueOrDefault(ship)?.Input.PasteUnitCubicMeters??0);
    public static double Restored(NaniteRepairJob j,long time)=>NaniteRepairMath.Restored(j.InitialHitpoints,j.TargetHitpoints,j.RatePerMinute,time-j.StartedAtUs,time>=j.DueAtUs);
    public static int ConsumedPaste(NaniteRepairJob j,long time)=>NaniteRepairMath.Paste(j.InitialHitpoints,j.TargetHitpoints,j.RatePerMinute,time-j.StartedAtUs,time>=j.DueAtUs,j.PasteUnitsPerHitpoint);
    public static void Initialize(WorldState w,Scenario scene){
        foreach(var definition in scene.Ships.Where(s=>s.NaniteRepair is not null)){
            var b=Wire.Clone(definition.NaniteRepair!);var p=b.Experiment;var ship=w.Ships.Single(s=>s.Id==definition.Id);
            if(p.Policy!=Policy||p.BasePasteUnitsPerHitpoint is null||p.BasePasteUnitsPerHitpoint.Count is <1 or >128||p.BasePasteUnitsPerHitpoint.Any(x=>x.Value is <=0 or >1_000_000)||!w.FittingGraphs.TryGetValue(ship.Id,out var native)||native.WeaponHeat?.ThermalDamage is null||native.AmmoCargo is null)
                throw new EngineException("NANITE_BINDING","Explicit calibrated paste policy, native thermal durability and shared cargo required.");
            var eval=new DogmaEvaluator(native.Snapshot.Graph);var source=b.Input;
            if(source.Source!=native.Snapshot.Source||Wire.Hash(source.Request)!=source.FitHash||source.RuleVersion!=EveNaniteRepair.RuleVersion||source.FitHash!=native.Snapshot.FitHash||source.PasteTypeId!=28668||source.PasteUnitCubicMeters!=native.AmmoCargo.Entries.SingleOrDefault(e=>e.TypeId==28668)?.UnitCubicMeters||Wire.Hash(source.Parameters)!=Wire.Hash(EveNaniteRepair.Project(eval)))throw new EngineException("NANITE_BINDING","Nanite source parameters or shared paste volume differ.");
            foreach(var id in p.BasePasteUnitsPerHitpoint.Keys){
                var module=source.Modules.SingleOrDefault(m=>m.Id==id);
                if(module is null||!ship.ModuleThermal.TryGetValue(id,out var thermal)||thermal.Capacity!=module.StructureCapacity.Value||Wire.Hash(module.StructureCapacity)!=Wire.Hash(eval.Evaluate("module."+id,9)))throw new EngineException("NANITE_BINDING","Registered native module structure required.");
            }
            w.NaniteBindings.Add(ship.Id,b);
        }
    }
    public static IReadOnlyList<NaniteRepairView> Observe(WorldState w,string team)=>w.Ships.Where(s=>s.Team==team&&w.NaniteBindings.ContainsKey(s.Id)).OrderBy(s=>s.Id,StringComparer.Ordinal).Select(s=>{
        var binding=w.NaniteBindings[s.Id];var jobs=w.NaniteRepairs.Where(j=>j.ShipId==s.Id).ToArray();
        var modules=binding.Experiment.BasePasteUnitsPerHitpoint.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new ScriptNaniteModule(p.Key,
            s.ModuleThermal[p.Key].Hitpoints,s.ModuleThermal[p.Key].Capacity,binding.Input.Parameters.RatePerMinute.Value,
            p.Value*(decimal)binding.Input.Parameters.CostMultiplier.Value is var units&&units>0?ScriptNumber.Known((double)units):ScriptNumber.Read(null,"NANITE_PASTE_PRECISION_UNSUPPORTED"),ScriptNumber.Read(null,"NATIVE_PASTE_FORMULA_UNVERIFIED"))).ToArray();
        return new NaniteRepairView(s.Id,s.AmmoCargo[PasteKey],modules.ToDictionary(m=>m.ModuleId,m=>m.HitpointsHP,StringComparer.Ordinal),jobs.TakeLast(64).Select(Wire.Clone).ToArray()){
            Modules=modules,OmittedJobs=Math.Max(0,jobs.Length-64)};
    }).ToArray();
}
