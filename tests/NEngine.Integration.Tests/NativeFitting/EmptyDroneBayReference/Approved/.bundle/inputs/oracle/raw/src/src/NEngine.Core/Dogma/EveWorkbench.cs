using NEngine.Core.Data;
using NEngine.Core.Persistence;
namespace NEngine.Core.Dogma;

public sealed record EveWorkbenchAbilities(List<int> ExcludedAbilities,List<int> IncludedSecondaryAbilities);
public sealed record EveWorkbenchRequest
{
 public string Operation {get;init;}="analyze";
 public EveFitRequest? Fit {get;init;}
 public string? SessionId {get;init;}
 public long Revision {get;init;}
 public string? RequestId {get;init;}
 public List<EveEditCommand>? Commands {get;init;}
 public EveMetricContext? Context {get;init;}
 public string Metric {get;init;}="nominalCycleDps";
 public bool Effective {get;init;}
 public bool Installation {get;init;}
 public Dictionary<string,EveWorkbenchAbilities> Fighters {get;init;}=[];
}
public sealed record EveWorkbenchResult(EveFitRequest Fit,EveFitAnalysis Analysis,OutputAggregate? BaselineSelection,
 long? Revision,long? AppliedRevision,string? AppliedFitHash,bool Replayed,string? BeforeFitHash)
{
 public string RuleVersion=>"fit-workbench-v1";
 public string AttributeDetail=>"values_only_request_fit_attributes_for_traces";
 public string CoverageDetail=>"non_skill_and_unsupported_only_request_fit_analyze_for_full_coverage";
}
// No fitting formulas: atomic editor composition plus explicit output selection and wire projection.
public sealed class EveWorkbench(SdeStore store)
{
 readonly EveEditor editor=new(store,compactAnalysis:true);
 readonly EveFitting calculator=new(store,compactAnalysis:true);
 public EveWorkbenchResult Run(EveWorkbenchRequest request,string? sessionPath=null){
  if(request.Operation is not("analyze" or "apply" or "undo" or "redo")||request.Metric is not("nominalCycleDps" or "loadedCycleDps")||request.Fighters is null||request.Fighters.Count>200)
   throw new EngineException("WORKBENCH_INPUT","Unsupported workbench operation or metric.");
  foreach(var pair in request.Fighters){var p=pair.Value;if(string.IsNullOrWhiteSpace(pair.Key)||p is null||p.ExcludedAbilities is null||p.IncludedSecondaryAbilities is null||p.ExcludedAbilities.Count>16||p.IncludedSecondaryAbilities.Count>16)
   throw new EngineException("WORKBENCH_SELECTION","Bounded explicit fighter ability selections required.");}
  var context=request.Context??new();context.Output?.Validate();
  if(context.Output?.Selection is not null||context.Output?.Targets.Count>0)throw new EngineException("WORKBENCH_CONTEXT","Workbench owns selection and accepts a single target only.");
  if(request.Operation=="analyze"){
   if(request.Fit is null||request.SessionId is not null||request.RequestId is not null||request.Commands is not null||request.Revision!=0)throw new EngineException("WORKBENCH_INPUT","Analyze requires only a fit and display policy.");
   return Project(request,request.Fit,calculator.Analyze(request.Fit,context),null);
  }
  if(string.IsNullOrWhiteSpace(sessionPath)||string.IsNullOrWhiteSpace(request.SessionId)||string.IsNullOrWhiteSpace(request.RequestId))throw new EngineException("WORKBENCH_SESSION","Session and request identity required.");
  return FittingStore.Locked(sessionPath,path=>{
   EveEditSession session;
   if(File.Exists(path)){
    session=EveSessionStore.Read(path);
    if(request.Fit is not null&&Wire.Hash(request.Fit)!=Wire.Hash(session.Initial))throw new EngineException("WORKBENCH_INITIAL","Initial fit differs from this session.");
   }else{
    if(request.Operation!="apply"||request.Revision!=0||request.Fit is null)throw new EngineException("SESSION_NOT_FOUND","Initial apply requires revision zero and an explicit fit.");
    session=editor.Create(request.Fit,allowIncompleteDraft:true);
   }
   var before=Wire.Hash(session.Working);
   var operationHash=Wire.Hash(new{request.Operation,request.Revision,request.Commands,request.Installation});
   if(session.WorkbenchReceipts.TryGetValue(request.RequestId!,out var priorHash)?priorHash!=operationHash:session.Receipts.ContainsKey(request.RequestId!))
    throw new EngineException("REQUEST_CONFLICT","Request identity belongs to a different operation or installation policy.");
   var transition=editor.Execute(session,request.Revision,request.RequestId!,request.Operation,request.Commands,context);
   var r=transition.Result;
   if(request.Installation&&request.Operation=="apply"&&!r.Replayed){
    var blockers=r.Analysis.Errors.Where(e=>e.Code is "HARDPOINT_LIMIT" or "QUANTITY_LIMIT" or "ACTIVE_GROUP_LIMIT" or "SLOT_UNAVAILABLE" or "SLOT_OCCUPIED" or "SLOT_UNSUPPORTED").ToArray();
    if(blockers.Length>0)throw new EngineException("INSTALLATION_REJECTED","Installation exceeds a native slot or group limit."){Issues=blockers};
   }
   var result=Project(request,r.Working,r.Analysis,r) with{BeforeFitHash=before};
   if(!r.Replayed){transition.Session.WorkbenchReceipts[request.RequestId!]=operationHash;EveSessionStore.Write(path,transition.Session);}
   return result;
  });
 }
 static EveWorkbenchResult Project(EveWorkbenchRequest request,EveFitRequest fit,EveFitAnalysis full,EveEditResult? receipt){
  var output=full.OutputContributions;
  OutputAggregate? baseline=null;
  if(output is not null){
   var ids=output.Items.Where(i=>{
    if(i.Source.Deployed==false)return false;
    if(!i.Kind.StartsWith("fighter_",StringComparison.Ordinal))return true;
    request.Fighters.TryGetValue(i.Source.SquadronId??"",out var policy);
    var ability=i.Source.OfficialAbilityId;
    return i.Kind is "fighter_primary" or "fighter_missile_primary"?ability is null||policy?.ExcludedAbilities.Contains(ability.Value)!=true:
     ability is not null&&policy?.IncludedSecondaryAbilities.Contains(ability.Value)==true;
   }).Select(i=>i.Id).ToList();
   baseline=OutputContributions.Aggregate(output.Items,new(request.Metric,ids));
   var target=full.MetricContext.Output?.Target;
   var metric=request.Effective?(request.Metric=="loadedCycleDps"?"effectiveLoadedCycleDps":"effectiveCycleDps"):
    target is null?request.Metric:(request.Metric=="loadedCycleDps"?"appliedLoadedCycleDps":"appliedCycleDps");
   var selection=new OutputSelection(metric,ids);
   full=full with{MetricContext=full.MetricContext with{Output=(full.MetricContext.Output??new()) with{Selection=selection}},OutputContributions=output with{Selection=OutputContributions.Aggregate(output.Items,selection)}};
  }
  var summary=full with{
   MetricReadouts=full.MetricReadouts with{Detail="attribute_key_references_only_request_fit_analyze_for_trace_steps_and_dependencies"},
   Attributes=full.Attributes.Where(p=>!p.Key.StartsWith("skill.",StringComparison.Ordinal)).ToDictionary(p=>p.Key,p=>p.Value with{Steps=[],Dependencies=[]}),
   Coverage=full.Coverage.Where(c=>!c.SourceId.StartsWith("skill.",StringComparison.Ordinal)||c.Status=="unsupported_static").ToList()
  };
  return new(Wire.Clone(fit),summary,baseline,receipt?.Revision,receipt?.AppliedRevision,receipt?.AppliedFitHash,receipt?.Replayed??false,null);
 }
}
