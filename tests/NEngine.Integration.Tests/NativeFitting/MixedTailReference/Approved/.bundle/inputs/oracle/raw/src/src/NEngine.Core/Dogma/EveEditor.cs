using System.Text.Json.Serialization;
using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveDataBinding(int BuildNumber,string ArchiveSha256,string IndexSha256,string RuleVersion);
public sealed record EveCopyOrigin(string RequestId,string RequestHash,string SourceSessionId,long SourceRevision,string Snapshot,string SourceFitHash,string InitialFitHash);
public sealed record EveCreateOrigin(string RequestId,string RequestHash,string InitialFitHash);
public sealed record EveImportOrigin(string RequestId,string RequestHash,string InitialFitHash);
public sealed record EveDeleteResult(long Revision,long AppliedRevision,bool Replayed,string Status,string RetainedFitHash,bool DataRetained=true);
public sealed record EveDeleteTransition(EveEditSession Session,EveDeleteResult Result);
public sealed record EveEditSession : IRevisionState<EveFitRequest>
{
    public bool AllowIncompleteDraft { get; init; }
    public int SchemaVersion { get; init; } = 1;
    public EveCopyOrigin? CopyOrigin { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveCreateOrigin? CreateOrigin { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveImportOrigin? ImportOrigin { get; init; }
    public required EveDataBinding Source { get; init; }
    public required EveFitRequest Initial { get; init; }
    public required EveFitRequest Working { get; set; }
    public EveFitRequest? Saved { get; set; }
    public long Revision { get; set; }
    public string Status { get; set; } = "open";
    public List<EveFitRequest> Undo { get; init; } = [];
    public List<EveFitRequest> Redo { get; init; } = [];
    public Dictionary<string,EditReceipt> Receipts { get; init; } = [];
    public Dictionary<string,string> WorkbenchReceipts { get; init; } = [];
    public bool Dirty => Status=="open"&&(Saved is null||Wire.Hash(Working)!=Wire.Hash(Saved));
}
public sealed record EveEditCommand
{
    public EveFitInventory? Inventory { get; init; }
    public required string Kind { get; init; }
    public EveFitItem? Item { get; init; }
    public List<EveFitSubsystem>? Subsystems { get; init; }
    public List<EveFitFighter>? Fighters { get; init; }
    public List<EveFitDrone>? Drones { get; init; }
    public List<EveFitImplant>? Implants { get; init; }
    public List<EveFitBooster>? Boosters { get; init; }
    public string? InstanceId { get; init; }
    public int? ShipTypeId { get; init; }
    public int? TacticalModeTypeId { get; init; }
    public int? ChargeTypeId { get; init; }
    public Dictionary<int,int>? Skills { get; init; }
    public bool? Online { get; init; }
    public bool? Active { get; init; }
    public bool? Overheated { get; init; }
    public string? Name { get; init; }
    public List<string>? Tags { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? FolderId { get; init; }
}
public sealed record MetricDelta(string Id,string Unit,double? Before,double? After);
public sealed record EveEditResourceDelta(string Id,string Unit,double? UsedBefore,double? UsedAfter,
    double? CapacityBefore,double? CapacityAfter)
{
    public string StateBefore=>UsedBefore is not null&&CapacityBefore is not null?"available":"unavailable";
    public string StateAfter=>UsedAfter is not null&&CapacityAfter is not null?"available":"unavailable";
    public string? ReasonBefore=>StateBefore=="available"?null:"BASELINE_RESOURCE_UNAVAILABLE";
    public string? ReasonAfter=>StateAfter=="available"?null:"CANDIDATE_RESOURCE_UNAVAILABLE";
}
public sealed record EveEditPreview(long BaseRevision,string CandidateHash,EveFitRequest Candidate,EveFitAnalysis Analysis,
    bool Committable,IReadOnlyList<EveEditResourceDelta> ResourceDeltas,IReadOnlyList<MetricDelta> MetricDeltas)
{
    public required EveFitAnalysis BaselineAnalysis { get; init; }
    public bool ResourceComparisonComplete=>ResourceDeltas.Count>0&&ResourceDeltas.All(r=>r.StateBefore=="available"&&r.StateAfter=="available");
    public string? ResourceComparisonReason=>ResourceComparisonComplete?null:ResourceDeltas.Count==0?"RESOURCE_READOUTS_UNAVAILABLE":"RESOURCE_READOUTS_INCOMPLETE";
}
public sealed record EveEditResult(long Revision,long AppliedRevision,string AppliedFitHash,bool Replayed,bool Dirty,
    string Status,EveFitRequest Working,EveFitAnalysis Analysis);
public sealed record EveEditTransition(EveEditSession Session,EveEditResult Result);
public sealed record EveFitDocument(int SchemaVersion,EveDataBinding Source,EveFitRequest Fit,string FitHash,string Snapshot)
{
    public bool AllowIncompleteDraft { get; init; }
}

public sealed class EveEditor
{
    private readonly EveFitting calculator;
    private readonly EveDataBinding binding;
    private readonly object validationGate=new();
    private readonly HashSet<string> validatedDrafts=[];
    public EveEditor(SdeStore store,bool compactAnalysis=false)
    {
        calculator=new(store,compactAnalysis:compactAnalysis);var manifest=store.Manifest;
        binding=new(manifest.Source.BuildNumber,manifest.Source.Sha256,manifest.IndexSha256,EveFitting.RuleVersion);
    }
    public EveEditSession Create(EveFitRequest initial,bool saved=false,bool allowIncompleteDraft=false)
    {
        ValidateDraft(initial,allowIncompleteDraft);
        return new(){AllowIncompleteDraft=allowIncompleteDraft,Source=binding,Initial=Wire.Clone(initial),Working=Wire.Clone(initial),Saved=saved?Wire.Clone(initial):null};
    }
    public EveFitAnalysis Inspect(EveEditSession session,EveMetricContext? context=null)
    {Validate(session);return calculator.Analyze(session.Working,context);}
    public EveEditPreview Preview(EveEditSession session,long expectedRevision,List<EveEditCommand> commands,EveMetricContext? context=null)
    {
        Validate(session);RevisionKernel.CheckRevision(session,expectedRevision);
        return BuildPreview(session,Change(Wire.Clone(session.Working),commands),context);
    }
    public EveEditPreview PreviewInput(EveFitRequest fit,List<EveEditCommand> commands,EveMetricContext? context=null)
    {
        if(commands is null||commands.Count>128)throw new EngineException("EDIT_SIZE","Use 0..128 preview commands.");
        var session=Create(fit,allowIncompleteDraft:true);
        var candidate=commands.Count==0?Wire.Clone(session.Working):Change(Wire.Clone(session.Working),commands);
        return BuildPreview(session,candidate,context);
    }
    private EveEditPreview BuildPreview(EveEditSession session,EveFitRequest candidate,EveMetricContext? context)
    {
        var before=calculator.Analyze(session.Working,context);var after=calculator.Analyze(candidate,context);
        var resources=before.Resources.Select(r=>r.Id).Union(after.Resources.Select(r=>r.Id)).Select(id=>{
            var b=before.Resources.SingleOrDefault(r=>r.Id==id);var a=after.Resources.SingleOrDefault(r=>r.Id==id);
            return new EveEditResourceDelta(id,(a??b!).Unit,b?.Used,a?.Used,b?.Capacity,a?.Capacity);
        }).ToArray();
        MetricDelta[] metrics=[new("fighterPrimaryNominalDps","hp/s",before.FighterPrimaryNominalDps,after.FighterPrimaryNominalDps),new("nominalDps","hp/s",before.NominalDps,after.NominalDps),
            new("maximumNominalDps","hp/s",before.MaximumNominalDps,after.MaximumNominalDps),
            new("weaponNominalDps","hp/s",before.WeaponNominalDps,after.WeaponNominalDps),new("droneNominalDps","hp/s",before.DroneNominalDps,after.DroneNominalDps),
            new("effectiveHitpoints","hp",before.Defense?.EffectiveHitpoints,after.Defense?.EffectiveHitpoints),
            new("capacitorCapacity","gj",before.CapacitorRecharge?.Capacity,after.CapacitorRecharge?.Capacity),
            new("peakCapacitorRecharge","gj/s",before.CapacitorRecharge?.PeakRecharge,after.CapacitorRecharge?.PeakRecharge),
            new("maximumSpeed","m/s",before.Motion?.MaximumSpeedMetersPerSecond,after.Motion?.MaximumSpeedMetersPerSecond),
            new("mass","kg",before.Motion?.MassKilograms,after.Motion?.MassKilograms),
            new("inertiaResponse","s",before.Motion?.ResponseSeconds,after.Motion?.ResponseSeconds),
            new("signatureRadius","m",before.SignatureRadiusMeters,after.SignatureRadiusMeters)];
        return new(session.Revision,Wire.Hash(candidate),candidate,after,session.AllowIncompleteDraft||Committable(after),resources,metrics){BaselineAnalysis=before};
    }
    public EveEditTransition Execute(EveEditSession input,long expectedRevision,string requestId,string operation,
        List<EveEditCommand>? commands=null,EveMetricContext? context=null)
    {
        Validate(input);
        var transition=RevisionKernel.Execute<EveEditSession,EveFitRequest,EveEditCommand>(input,expectedRevision,requestId,operation,commands,
            Change,fit=>ValidateDraft(fit,input.AllowIncompleteDraft));
        var session=transition.Session;var receipt=transition.Receipt;
        var result=new EveEditResult(session.Revision,receipt.AppliedRevision,receipt.AppliedBlueprintHash,transition.Replayed,session.Dirty,session.Status,
            Wire.Clone(session.Working),calculator.Analyze(session.Working,context));
        return new(session,result);
    }
    public EveDataBinding SourceBinding=>binding;
    public EveDeleteTransition Delete(EveEditSession input,long expectedRevision,string requestId){
        ValidateHeader(input);
        var transition=RevisionKernel.Execute<EveEditSession,EveFitRequest,EveEditCommand>(input,expectedRevision,requestId,"delete",null,
            Change,_=>{},allowDelete:true);
        return new(transition.Session,new(transition.Session.Revision,transition.Receipt.AppliedRevision,transition.Replayed,transition.Session.Status,transition.Receipt.AppliedBlueprintHash));
    }
    public static void ValidateHeader(EveEditSession session){
        if(session is null||session.SchemaVersion!=1||session.Revision<0||session.Source is null||session.Initial is null||session.Working is null||session.Undo is null||session.Redo is null||session.Receipts is null||session.WorkbenchReceipts is null||session.Status is not("open" or "discarded" or "deleted"))throw new EngineException("SESSION_SCHEMA","Unsupported session.");
    }
    public EveFitDocument Export(EveEditSession session,string snapshot)
    {
        Validate(session);
        if(session.Status!="open")throw new EngineException("SESSION_CLOSED",session.Status);
        var fit=snapshot switch{"working"=>session.Working,"saved"=>session.Saved??throw new EngineException("NOT_SAVED","No saved snapshot."),
            _=>throw new EngineException("SNAPSHOT_SELECTION","Choose saved or working explicitly.")};
        ValidateDraft(fit,session.AllowIncompleteDraft);return new(1,binding,Wire.Clone(fit),Wire.Hash(fit),snapshot){AllowIncompleteDraft=session.AllowIncompleteDraft};
    }
    public EveEditSession Import(EveFitDocument document)
    {
        if(document.SchemaVersion!=1||document.FitHash!=Wire.Hash(document.Fit)||document.Snapshot is not("saved" or "working"))
            throw new EngineException("FIT_DOCUMENT","Invalid exported fit.");
        CheckBinding(document.Source);return Create(document.Fit,saved:document.Snapshot=="saved",allowIncompleteDraft:document.AllowIncompleteDraft);
    }
    private void Validate(EveEditSession session)
    {
        ValidateHeader(session);
        CheckBinding(session.Source);ValidateDraft(session.Working,session.AllowIncompleteDraft);
    }
    private void ValidateDraft(EveFitRequest fit,bool allowIncompleteDraft)
    {
        var key=Wire.Hash(new{fit,allowIncompleteDraft});
        lock(validationGate)if(validatedDrafts.Contains(key))return;
        // Parsing, source identity and structural invariants still use the real analyzer.
        // A diagnostic result can be stored; an exception is never swallowed or made zero.
        var analysis=calculator.Analyze(fit);
        if(!allowIncompleteDraft)RequireCommittable(analysis);
        // Remember successes only, scoped to this editor's pinned source.
        // Full input identity includes skills, inventory and draft policy.
        lock(validationGate){if(validatedDrafts.Count>=128)validatedDrafts.Clear();validatedDrafts.Add(key);}
    }
    private void CheckBinding(EveDataBinding source)
    {if(source!=binding)throw new EngineException("EVE_SESSION_SOURCE","Session requires its pinned dataset, index and rule version.");}
    private static bool Committable(EveFitAnalysis analysis)=>analysis.StaticCoverageComplete&&analysis.Errors.All(e=>e.Code=="SKILL_REQUIRED");
    private static void RequireCommittable(EveFitAnalysis analysis)
    {
        if(!analysis.StaticCoverageComplete)throw new EngineException("EVE_STATIC_INCOMPLETE","Unsupported static effects must be resolved before committing this fitting.");
        var errors=analysis.Errors.Where(e=>e.Code!="SKILL_REQUIRED").ToArray();
        if(errors.Length>0)throw new EngineException("INSTALLATION_REJECTED",string.Join("; ",errors.Select(e=>e.Code+": "+e.Message))){Issues=errors};
    }
    private static EveFitRequest Change(EveFitRequest fit,List<EveEditCommand> commands)
    {
        if(commands is null||commands.Count is < 1 or > 128)throw new EngineException("EDIT_SIZE","Use 1..128 commands.");
        for(var commandIndex=0;commandIndex<commands.Count;commandIndex++)
        {
            var c=commands[commandIndex]??throw new EngineException("EDIT_COMMAND","Edit command must not be null.",new(FieldPath:"/commands/"+commandIndex));
            string[] allowed=c.Kind switch{
                "setInventory"=>["inventory"],"clearInventory"=>[],
                "setSubsystems"=>["subsystems"],
                "install"=>["item"],"replace"=>["instanceId","item"],"remove"=>["instanceId"],"setShip"=>["shipTypeId"],"setTacticalMode"=>["tacticalModeTypeId"],"setDrones"=>["drones"],"setFighters"=>["fighters"],"setImplants"=>["implants"],
                "setBoosters"=>["boosters"],"setCharge"=>["instanceId","chargeTypeId"],"setSkills"=>["skills"],"setOnline"=>["instanceId","online"],
                "setActive"=>["instanceId","active"],"setOverheated"=>["instanceId","overheated"],"setName"=>["name"],"setTags"=>["tags"],"setNotes"=>["notes"],"clearNotes"=>[],"setFolder"=>["folderId"],"clearFolder"=>[],
                _=>throw new EngineException("EDIT_COMMAND",c.Kind)};
            var fields=new Dictionary<string,object?>{["inventory"]=c.Inventory,["subsystems"]=c.Subsystems,["fighters"]=c.Fighters,["item"]=c.Item,["drones"]=c.Drones,["implants"]=c.Implants,["instanceId"]=c.InstanceId,["shipTypeId"]=c.ShipTypeId,["chargeTypeId"]=c.ChargeTypeId,
                ["tacticalModeTypeId"]=c.TacticalModeTypeId,["boosters"]=c.Boosters,["skills"]=c.Skills,["online"]=c.Online,["active"]=c.Active,["overheated"]=c.Overheated,["name"]=c.Name,["tags"]=c.Tags,["notes"]=c.Notes,["folderId"]=c.FolderId};
            if(fields.Any(p=>p.Value is not null&&!allowed.Contains(p.Key)))throw new EngineException("EDIT_ARGUMENTS","Unexpected field for "+c.Kind);
            int Index(){var i=fit.Items.FindIndex(x=>x.Id==c.InstanceId);return i>=0?i:throw new EngineException("INSTANCE_NOT_FOUND",c.InstanceId??"Missing identity.");}
            T Need<T>(T? value) where T:class=>value??throw new EngineException("EDIT_ARGUMENTS",c.Kind);
            switch(c.Kind)
            {
                case "setInventory":fit=fit with{Inventory=Wire.Clone(Need(c.Inventory))};break;
                case "clearInventory":fit=fit with{Inventory=null};break;
                case "install":fit.Items.Add(Wire.Clone(Need(c.Item)));break;
                case "setSubsystems":fit=fit with{Subsystems=Wire.Clone(Need(c.Subsystems))};break;
                case "setFighters":fit=fit with{Fighters=Wire.Clone(Need(c.Fighters))};break;
                case "setDrones":fit=fit with{Drones=Wire.Clone(Need(c.Drones))};break;
                case "setImplants":fit=fit with{Implants=Wire.Clone(Need(c.Implants))};break;
                case "setBoosters":fit=fit with{Boosters=Wire.Clone(Need(c.Boosters))};break;
                case "replace":fit.Items[Index()]=Wire.Clone(Need(c.Item));break;
                case "remove":fit.Items.RemoveAt(Index());break;
                case "setShip":fit=fit with{ShipTypeId=c.ShipTypeId??throw new EngineException("EDIT_ARGUMENTS",c.Kind)};break;
                case "setTacticalMode":fit=fit with{TacticalModeTypeId=c.TacticalModeTypeId};break;
                case "setCharge":{var i=Index();fit.Items[i]=fit.Items[i] with{ChargeTypeId=c.ChargeTypeId};break;}
                case "setSkills":fit=fit with{Skills=Wire.Clone(Need(c.Skills))};break;
                case "setOnline":{var i=Index();var online=c.Online??throw new EngineException("EDIT_ARGUMENTS",c.Kind);
                    fit.Items[i]=fit.Items[i] with{Online=online,Active=online&&fit.Items[i].Active,Overheated=online&&fit.Items[i].Overheated};break;}
                case "setActive":{var i=Index();fit.Items[i]=fit.Items[i] with{Active=c.Active??throw new EngineException("EDIT_ARGUMENTS",c.Kind)};break;}
                case "setOverheated":{var i=Index();fit.Items[i]=fit.Items[i] with{Overheated=c.Overheated??throw new EngineException("EDIT_ARGUMENTS",c.Kind)};break;}
                case "setNotes":fit=fit with{Notes=Need(c.Notes)};break;
                case "clearNotes":fit=fit with{Notes=null};break;
                case "setFolder":fit=fit with{FolderId=Need(c.FolderId)};break;
                case "clearFolder":fit=fit with{FolderId=null};break;
                case "setName":fit=fit with{Name=Need(c.Name)};break;
                case "setTags":fit=fit with{Tags=Wire.Clone(Need(c.Tags))};break;
            }
        }
        return fit;
    }
}
