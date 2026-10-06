using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveNaniteParameters(DogmaTrace RatePerMinute,DogmaTrace CostMultiplier)
{
    public double HitpointsPerSecond=>RatePerMinute.Value/60;
    public bool PasteQuantityFormulaVerified=>false;
}
public sealed record EveNaniteModule(string Id,int TypeId,bool Online,bool Active,DogmaTrace StructureCapacity,double? OfficialBasePrice);
public sealed record EveNaniteInput(EveDataBinding Source,EveFitRequest Request,string FitHash,EveNaniteParameters Parameters,int PasteTypeId,double PasteUnitCubicMeters,double? PasteOfficialBasePrice,IReadOnlyList<EveNaniteModule> Modules)
{
    public string RuleVersion { get; init; }=EveNaniteRepair.RuleVersion;
    public bool RuntimeRepairSupported=>false;
    public string Scope=>"official_nanite_rate_and_cost_factor_no_verified_paste_quantity";
}
public sealed record NaniteTimeRequest(string ModuleId,double CurrentHitpoints,double TargetHitpoints);
public sealed record NaniteTimeProjection(string InputHash,NaniteTimeRequest Request,double RestoredHitpoints,double RatePerMinute,double Seconds,long DurationUs)
{
    public string RuleVersion { get; init; }=EveNaniteRepair.RuleVersion;
    public int? PasteQuantity=>null;
    public string PasteQuantityStatus=>"unverified_consumption_formula_and_rounding";
    public string NumericalRule=>NaniteRepairMath.RuleVersion;
    public string TimingScope=>"constant_official_rate_continuous_estimate_microsecond_ceiling_not_server_tick_claim";
}
public static class EveNaniteRepair
{
    public const string RuleVersion="eve-nanite-input-v2";
    public const int PasteTypeId=28668;
    public static EveNaniteParameters Project(DogmaEvaluator evaluator){
        var rate=evaluator.Evaluate("pilot",1267);var cost=evaluator.Evaluate("pilot",1277);
        if(rate.UnitId is not null||cost.UnitId is not null||!double.IsFinite(rate.Value)||rate.Value is <=0 or >1e9||!double.IsFinite(cost.Value)||cost.Value is <=0 or >1e9)throw new EngineException("EVE_NANITE_PARAMETERS","Positive bounded character repair rate and cost multiplier required.");
        return new(rate,cost);
    }
    public static EveNaniteInput Compile(SdeStore store,EveFitRequest request){
        var fit=Wire.Clone(request);if(fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))throw new EngineException("EVE_NANITE_INPUT","Fixed cold fitting without timed boosters required.");
        var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;var graph=compiled.ExportGraph().Graph;var evaluator=new DogmaEvaluator(graph);var modules=new List<EveNaniteModule>();
        foreach(var item in fit.Items){
            var markers=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Select(e=>EveFitting.SlotMarker(e.GetProperty("effectID").GetInt32())).Where(s=>s.HasValue).Select(s=>s!.Value).ToArray();
            if(markers.Length!=1)throw new EngineException("EVE_NANITE_MODULE","Exactly one supported slot marker required.");if(markers[0].Slot=="rig")continue;
            var id="module."+item.Id;if(!graph.Items.Single(i=>i.Id==id).Attributes.ContainsKey(9))throw new EngineException("EVE_NANITE_MODULE","Explicit module structure capacity required.");var hp=evaluator.Evaluate(id,9);
            if(hp.UnitId!=113||!double.IsFinite(hp.Value)||hp.Value<=0)throw new EngineException("EVE_NANITE_MODULE","Positive module structure capacity in HP required.");
            modules.Add(new(item.Id,item.TypeId,item.Online,item.Active,hp,BasePrice(store.Read("types",item.TypeId))));
        }
        var paste=store.Read("types",PasteTypeId);if(!paste.TryGetProperty("volume",out var v)||!v.TryGetDouble(out var volume)||!double.IsFinite(volume)||volume<=0||paste.GetProperty("groupID").GetInt32()!=916)throw new EngineException("EVE_NANITE_PASTE","Pinned paste identity and explicit positive volume required.");
        return new(compiled.Source,fit,compiled.FitHash,analysis.NaniteRepair!,PasteTypeId,volume,BasePrice(paste),modules.OrderBy(m=>m.Id,StringComparer.Ordinal).ToArray());
    }
    static double? BasePrice(System.Text.Json.JsonElement type){if(!type.TryGetProperty("basePrice",out var price))return null;if(!price.TryGetDouble(out var value)||!double.IsFinite(value)||value<0)throw new EngineException("EVE_NANITE_PRICE","Malformed official base price.");return value;}
    public static void Verify(SdeStore store,EveNaniteInput input){if(Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))throw new EngineException("EVE_NANITE_BINDING","Nanite input differs from retained fitting and fixed source.");}
    public static NaniteTimeProjection Time(EveNaniteInput input,NaniteTimeRequest request){
        if(input.RuleVersion!=RuleVersion)throw new EngineException("EVE_NANITE_INPUT","Current nanite input rule required.");
        var module=input.Modules.SingleOrDefault(m=>m.Id==request.ModuleId)??throw new EngineException("EVE_NANITE_MODULE","Unknown repairable module.");
        if(!double.IsFinite(request.CurrentHitpoints)||!double.IsFinite(request.TargetHitpoints)||request.CurrentHitpoints<=0||request.TargetHitpoints<request.CurrentHitpoints||request.TargetHitpoints>module.StructureCapacity.Value)throw new EngineException("EVE_NANITE_HITPOINTS","Positive current HP and an increasing target within module capacity required; burned modules cannot be pasted.");
        var rate=input.Parameters.RatePerMinute.Value;if(!double.IsFinite(rate)||rate<=0||rate>1e9)throw new EngineException("EVE_NANITE_PARAMETERS","Positive bounded repair rate required.");
        try{
            var timing=NaniteRepairMath.Timing(request.CurrentHitpoints,request.TargetHitpoints,rate);
            return new(Wire.Hash(input),request,timing.RestoredHitpoints,rate,timing.Seconds,timing.DurationUs);
        }catch(EngineException e)when(e.Code=="NANITE_REPAIR_BUDGET"){throw new EngineException("EVE_NANITE_TIME","Bounded one-hour repair estimate required.");}
    }
}
