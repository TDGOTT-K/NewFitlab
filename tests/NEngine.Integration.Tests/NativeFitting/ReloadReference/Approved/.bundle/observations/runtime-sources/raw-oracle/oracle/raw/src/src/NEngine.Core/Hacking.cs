using System.Text.Json;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record HackingNodeDefinition(string Id,string Kind,IReadOnlyList<string> Neighbors,double Coherence,double Strength){public HackingCacheOptions? Cache {get;init;}}
public sealed record HackingSiteDefinition(string Id,Vec3 Position,string Kind,string EntryNode,int MaximumAttempts,IReadOnlyList<HackingNodeDefinition> Nodes);
public sealed record HackingEnvironment(IReadOnlyList<HackingSiteDefinition> Sites){public string Policy {get;init;}=Hacking.Policy;}
public sealed record HackingModuleDefinition(string ModuleId,int TypeId,JsonElement Effect);
public sealed record HackingModuleSample(long CycleUs,double RangeMeters,double CapacitorCostGJ,double VirusCoherence,double VirusStrength,int UtilitySlots,IReadOnlyList<string> Kinds);
public sealed record HackingSiteState(HackingSiteDefinition Definition){public string Status {get;set;}="locked";public int Attempts {get;set;}public string? ActiveSessionId {get;set;}}
public sealed record HackingNodeState(string Id,bool Revealed,double Coherence){public string? ResolvedKind {get;init;}public double? ResolvedStrength {get;init;}public bool Collected {get;init;}}
public sealed record HackingSession(string Id,string EntityId,string ModuleId,string SiteId,long StartedAtUs,long StartSequence,string CommandId,HackingModuleSample Sample)
{
    public string Status {get;set;}="active";public string? Reason {get;set;}public long? EndedAtUs {get;set;}public long? EndSequence {get;set;}
    public int Turns {get;set;}public double VirusCoherence {get;set;}public List<HackingNodeState> Nodes {get;init;}=[];
    public List<HackingUtility> Utilities {get;init;}=[];public List<HackingTimedEffect> TimedEffects {get;init;}=[];public int ShieldCharges {get;set;}
}
public sealed record HackingNodeView(string Id,IReadOnlyList<string> Neighbors,bool Revealed,bool Accessible,string? Kind,ScriptNumber Coherence,ScriptNumber Strength){public bool? Collected {get;init;}}
public sealed record HackingSessionView(string Id,string EntityId,string ModuleId,string SiteId,string CommandId,long StartedAtUs,string Status,string? Reason,
    int Turns,double VirusCoherence,HackingModuleSample Sample,IReadOnlyList<HackingNodeView> Nodes){public HackingAdvancedView? Advanced {get;init;}}
public sealed record HackingSiteView(string Id,Vec3 Position,string Kind,string Status,int AttemptsRemaining);
public sealed record HackingModuleView(string EntityId,string ModuleId,HackingModuleSample Sample,ScriptAvailability Availability);
public sealed record HackingView(ScriptSupport Support,string? Policy,IReadOnlyList<HackingSiteView> Sites,IReadOnlyList<HackingModuleView> Modules,int OmittedSessions,IReadOnlyList<HackingSessionView> Sessions);

/// <summary>Explicit basic authored-board experiment, with native fitted analyzer parameters.</summary>
public static class Hacking
{
    public const string Policy="native-analyzer-single-paid-basic-authored-board-range-maintained-experiment-v1";
    public static bool Contains(WorldState w,string owner,string? module)=>w.HackingModules.GetValueOrDefault(owner)?.Any(m=>m.ModuleId==module)==true;
    public static HackingModuleSample Sample(DogmaGraph graph,string module){
        var node=graph.Items.Single(n=>n.Id=="module."+module);var evaluator=new DogmaEvaluator(graph);
        double R(int id,int? unit){var t=evaluator.Evaluate(node.Id,id);if(!node.Attributes.ContainsKey(id)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("HACKING_ATTRIBUTE","Explicit finite fitted native attribute and unit required: "+t.Key);return t.Value;}
        var ms=R(73,101);var range=R(54,1);var cap=R(6,114);var coherence=R(1909,null);var strength=R(1910,null);var slots=R(1911,null);
        var kinds=new List<string>();if(node.RequiredSkills.ContainsKey(21718))kinds.Add("data");if(node.RequiredSkills.ContainsKey(13278))kinds.Add("relic");
        if(ms is <1 or >3600000||range<=0||coherence<=0||strength<=0||slots<0||slots>32||slots!=Math.Truncate(slots)||kinds.Count==0)throw new EngineException("HACKING_ATTRIBUTE","Bounded native analyzer clocks, virus and skill-qualified kinds required.");
        return new(checked((long)Math.Round(ms*1000)),range,cap,coherence,strength,(int)slots,kinds);
    }
    public static HackingModuleSample Sample(WorldState w,ShipState ship,string module){var graph=NativeModeRuntime.Graph(w,ship,w.FittingGraphs[ship.Id]);CommandBursts.Overlay(graph,w.Effects.Where(e=>e.TargetId==ship.Id&&e.Status=="active"&&e.CommandBurst is not null).ToArray());return Sample(graph,module);}
    public static void ValidateEffect(JsonElement e){
        if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty("guid",out var guid)||guid.GetString()!="effects.TargetScan"||e.TryGetProperty("modifierInfo",out _)||e.GetProperty("_key").GetInt32()!=1738||e.GetProperty("name").GetString()!="doHacking"||e.GetProperty("effectCategoryID").GetInt32()!=2||e.GetProperty("durationAttributeID").GetInt32()!=73||e.GetProperty("rangeAttributeID").GetInt32()!=54||e.GetProperty("dischargeAttributeID").GetInt32()!=6||new[]{"isOffensive","isAssistance","isWarpSafe","rangeChance","electronicChance","propulsionChance","disallowAutoRepeat"}.Any(k=>e.GetProperty(k).GetBoolean()))throw new EngineException("HACKING_EFFECT","Native analyzer effect metadata required.");
    }
    public static void ValidateEnvironment(HackingEnvironment? environment){
        if(environment is null)return;
        if(!HackingAdvanced.KnownPolicy(environment.Policy)||environment.Sites is null||environment.Sites.Count is <1 or >128||environment.Sites.Any(s=>s is null)||environment.Sites.Select(s=>s.Id).Distinct().Count()!=environment.Sites.Count)throw new EngineException("HACKING_ENVIRONMENT","Unique bounded authored sites and explicit board policy required.");
        foreach(var s in environment.Sites){
            Fitting.FittingCompiler.CheckId(s.Id);if(s.Position is null)throw new EngineException("HACKING_ENVIRONMENT","Site position required.");WorldFactory.CheckVector(s.Position);
            if(s.Kind is not("data" or "relic")||s.MaximumAttempts is <1 or >10||s.Nodes is null||s.Nodes.Count is <2 or >128||s.Nodes.Any(n=>n is null)||s.Nodes.Select(n=>n.Id).Distinct().Count()!=s.Nodes.Count||s.Nodes.Count(n=>n.Kind=="core")!=1||s.Nodes.SingleOrDefault(n=>n.Id==s.EntryNode)?.Kind!="empty")throw new EngineException("HACKING_BOARD","Basic connected board with one core and an empty entry required.");
            var nodes=s.Nodes.ToDictionary(n=>n.Id,StringComparer.Ordinal);
            foreach(var n in s.Nodes){
                Fitting.FittingCompiler.CheckId(n.Id);
                HackingAdvanced.ValidateNode(n,environment.Policy);
                if(n.Neighbors is null||n.Neighbors.Count is <1 or >6||n.Neighbors.Distinct().Count()!=n.Neighbors.Count||n.Neighbors.Any(id=>id==n.Id||!nodes.TryGetValue(id,out var other)||other.Neighbors is null||!other.Neighbors.Contains(n.Id)))throw new EngineException("HACKING_BOARD","Symmetric finite topology required.");
            }
            var visited=new HashSet<string>();var queue=new Queue<string>();queue.Enqueue(s.EntryNode);while(queue.TryDequeue(out var id))if(visited.Add(id))foreach(var neighbor in nodes[id].Neighbors)queue.Enqueue(neighbor);
            if(visited.Count!=nodes.Count)throw new EngineException("HACKING_BOARD","Disconnected authored board.");
        }
    }
    public static void Validate(WorldState w,WorldState initial){
        ValidateEnvironment(w.HackingEnvironment);
        if(Wire.Hash(w.HackingEnvironment)!=Wire.Hash(initial.HackingEnvironment)||Wire.Hash(w.HackingModules)!=Wire.Hash(initial.HackingModules)||Wire.Hash(w.HackingSites.Select(s=>s.Definition).ToArray())!=Wire.Hash(initial.HackingSites.Select(s=>s.Definition).ToArray()))throw new EngineException("CHECKPOINT_HACKING","Scenario-bound module and site definitions required.");
        foreach(var (id,modules) in w.HackingModules){
            if(w.HackingEnvironment is null||!w.Ships.Any(s=>s.Id==id)||modules is null||modules.Any(m=>m is null)||!w.FittingGraphs.TryGetValue(id,out var graph)||modules.Count is <1 or >8||modules.Select(m=>m.ModuleId).Distinct().Count()!=modules.Count)throw new EngineException("HACKING_MODULE_BINDING","Native modules and explicit site experiment required.");
            foreach(var m in modules){var node=graph.Snapshot.Graph.Items.SingleOrDefault(n=>n.Id=="module."+m.ModuleId);if(node is null||node.TypeId!=m.TypeId||node.GroupId!=538||!node.Online||node.OtherId is not null)throw new EngineException("HACKING_MODULE_BINDING","Installed uncharged analyzer required.");ValidateEffect(m.Effect);_=Sample(graph.Snapshot.Graph,m.ModuleId);}
        }
        // Complete mandatory production replay authenticates every turn, source snapshot, payment and site transition.
    }
    public static string? Failure(WorldState w,ShipState ship,string module,HackingSiteState? site){
        if(!Contains(w,ship.Id,module))return "HACKING_MODULE_UNSUPPORTED";
        if(ship.Destroyed)return "SOURCE_DESTROYED";if(!DroneSystem.InSpace(ship))return "SOURCE_NOT_IN_SPACE";
        if(NativeJumpCloaking.Protected(ship,w.TimeUs))return "HACKING_JUMP_CLOAK_UNVERIFIED";
        if(NativeCloaking.ActionFailure(ship,w.TimeUs,CloakedAction.NonOffensiveModule) is {} reason)return reason;
        if(ModuleThermal.IsBurned(ship,module))return "MODULE_BURNED_OUT";if(NaniteRepairSystem.Pending(w,ship.Id,module))return "NANITE_MODULE_REPAIRING";
        if(site is null||!SensorSystem.Detects(w,ship.Team,site.Definition.Position))return "HACKING_SITE_UNAVAILABLE";
        var sample=Sample(w,ship,module);
        if(!sample.Kinds.Contains(site.Definition.Kind))return "HACKING_ANALYZER_KIND";
        if((ship.Position-site.Definition.Position).Length()>sample.RangeMeters)return "HACKING_RANGE";
        return null;
    }
    public static bool Accessible(HackingSiteDefinition site,HackingSession session,string id){
        var node=site.Nodes.Single(n=>n.Id==id);var state=session.Nodes.Single(n=>n.Id==id);
        if(state.Revealed)return true;
        // Revealed live defenses block adjacent unexplored nodes until defeated.
        if(node.Neighbors.Any(k=>session.Nodes.Single(n=>n.Id==k) is{Revealed:true,Coherence:>0}))return false;
        return node.Neighbors.Any(k=>session.Nodes.Single(n=>n.Id==k) is{Revealed:true,Coherence:0});
    }
    public static HackingSessionView View(WorldState w,HackingSession session){
        var site=w.HackingSites.Single(s=>s.Definition.Id==session.SiteId).Definition;
        return new(session.Id,session.EntityId,session.ModuleId,session.SiteId,session.CommandId,session.StartedAtUs,session.Status,session.Reason,session.Turns,session.VirusCoherence,Wire.Clone(session.Sample),site.Nodes.Select(n=>{
            var state=session.Nodes.Single(s=>s.Id==n.Id);return new HackingNodeView(n.Id,n.Neighbors.ToArray(),state.Revealed,session.Status=="active"&&Accessible(site,session,n.Id),state.Revealed?HackingAdvanced.Kind(n,state):null,state.Revealed?ScriptNumber.Known(state.Coherence):ScriptNumber.Read(null,"HIDDEN_NODE"),state.Revealed?ScriptNumber.Known(state.ResolvedStrength??n.Strength):ScriptNumber.Read(null,"HIDDEN_NODE")){Collected=state.Revealed&&HackingAdvanced.Utility(HackingAdvanced.Kind(n,state))?state.Collected:null};
        }).ToArray()){Advanced=w.HackingEnvironment?.Policy==HackingAdvanced.Policy?HackingAdvanced.View(site,session):null};
    }
    public static HackingView Observe(WorldState w,string team){
        var owned=w.Ships.Where(s=>s.Team==team).Select(s=>s.Id).ToHashSet(StringComparer.Ordinal);var sessions=w.HackingSessions.Where(s=>owned.Contains(s.EntityId)).ToArray();
        var retained=sessions.Where(s=>s.Status=="active").Concat(sessions.Where(s=>s.Status!="active").TakeLast(32)).OrderBy(s=>s.StartSequence).ToArray();
        return new(w.HackingEnvironment is null?ScriptSupport.unsupported:ScriptSupport.supported,w.HackingEnvironment?.Policy,
            w.HackingSites.Where(s=>SensorSystem.Detects(w,team,s.Definition.Position)).Select(s=>new HackingSiteView(s.Definition.Id,s.Definition.Position with{},s.Definition.Kind,s.Status,s.Definition.MaximumAttempts-s.Attempts)).ToArray(),
            w.HackingModules.Where(p=>owned.Contains(p.Key)).SelectMany(p=>p.Value.Select(m=>{var ship=w.Ships.Single(s=>s.Id==p.Key);var sample=Sample(w,ship,m.ModuleId);var error=Failure(w,ship,m.ModuleId,null);var prior=sessions.Where(s=>s.EntityId==p.Key&&s.ModuleId==m.ModuleId).ToArray();
                var reason=error!="HACKING_SITE_UNAVAILABLE"?error:prior.Any(s=>s.Status=="active")?"HACKING_BUSY":prior.Any(s=>s.StartedAtUs+s.Sample.CycleUs>w.TimeUs)?"HACKING_MODULE_COOLDOWN":ship.Capacitor<sample.CapacitorCostGJ?"CAPACITOR_INSUFFICIENT":null;
                return new HackingModuleView(p.Key,m.ModuleId,sample,new(reason is null?ScriptAvailabilityState.unknown:ScriptAvailabilityState.blocked,reason??"TARGET_NOT_EVALUATED"));})).ToArray(),sessions.Length-retained.Length,retained.Select(s=>View(w,s)).ToArray());
    }
}

public sealed partial class Simulation
{
    private void HackingEvent(CombatEventKind kind,HackingSession session,string? command=null){var ev=Emit(kind,session.EntityId,entity:session.Id,cause:command??session.CommandId,reason:session.Reason??World.HackingEnvironment!.Policy,amount:kind==CombatEventKind.HackingStarted?session.Sample.CapacitorCostGJ:null);Events[^1]=ev with{Hacking=Wire.Clone(session)};}
    private void EndHacking(HackingSession session,string status,string reason,string? command=null){
        var site=World.HackingSites.Single(s=>s.Definition.Id==session.SiteId);session.Status=status;session.Reason=reason;session.EndedAtUs=World.TimeUs;session.EndSequence=World.EventSequence+1;site.ActiveSessionId=null;
        site.Status=status=="completed"?"unlocked":site.Attempts>=site.Definition.MaximumAttempts?"exhausted":"locked";HackingEvent(CombatEventKind.HackingEnded,session,command);
    }
    private string? PrepareHacking(ShipState ship,Intent command,out Action? commit){
        commit=null;
        if(command.AbilityId is null||command.TargetId is null||EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null||command.EndAimPoint is not null||command.DestinationId is not null)return "HACKING_COMMAND_PARAMETERS";
        var site=World.HackingSites.SingleOrDefault(s=>s.Definition.Id==command.TargetId);var module=command.AbilityId;
        if(Hacking.Failure(World,ship,module,site) is {} error)return error;
        var session=World.HackingSessions.SingleOrDefault(s=>s.EntityId==ship.Id&&s.ModuleId==module&&s.Status=="active");
        if(command.Kind=="StartHacking"){
            if(command.HackingNodeId is not null)return "HACKING_COMMAND_PARAMETERS";
            if(session is not null||site!.ActiveSessionId is not null)return "HACKING_BUSY";
            if(site.Status!="locked")return "HACKING_SITE_"+site.Status.ToUpperInvariant();
            if(World.HackingSessions.Count>=4096)return "HACKING_HISTORY_BUDGET";
            if(World.HackingSessions.Any(s=>s.EntityId==ship.Id&&s.ModuleId==module&&s.StartedAtUs+s.Sample.CycleUs>World.TimeUs))return "HACKING_MODULE_COOLDOWN";
            var sample=Hacking.Sample(World,ship,module);if(ship.Capacitor<sample.CapacitorCostGJ)return "CAPACITOR_INSUFFICIENT";
            commit=()=>{ResourceSystem.SpendCapacitor(ship,sample.CapacitorCostGJ,World.TimeUs);var seq=World.EventSequence+1;
                var created=new HackingSession("hack:"+seq,ship.Id,module,site.Definition.Id,World.TimeUs,seq,command.CommandId,sample){VirusCoherence=sample.VirusCoherence,Nodes=site.Definition.Nodes.Select(n=>new HackingNodeState(n.Id,n.Id==site.Definition.EntryNode,n.Coherence)).ToList()};
                site.Attempts++;site.ActiveSessionId=created.Id;World.HackingSessions.Add(created);HackingEvent(CombatEventKind.HackingStarted,created);};return null;
        }
        if(session is null||session.SiteId!=site!.Definition.Id)return "HACKING_SESSION_REQUIRED";
        if(command.Kind=="CancelHacking"){
            if(command.HackingNodeId is not null)return "HACKING_COMMAND_PARAMETERS";
            commit=()=>EndHacking(session,"cancelled","MANUAL_CANCEL_NO_REFUND",command.CommandId);return null;
        }
        if(World.HackingEnvironment!.Policy==HackingAdvanced.Policy){
            var failure=HackingAdvanced.Prepare(World,site.Definition,session,command,out var turn);
            if(failure is not null)return failure;
            commit=()=>{turn!();HackingEvent(CombatEventKind.HackingAdvanced,session,command.CommandId);
                if(HackingAdvanced.CoreDisabled(site.Definition,session))EndHacking(session,"completed","SYSTEM_CORE_DISABLED",command.CommandId);
                else if(session.VirusCoherence==0)EndHacking(session,"failed","VIRUS_DESTROYED",command.CommandId);};return null;
        }
        if(command.Kind=="UseHackingUtility")return "HACKING_UTILITIES_UNSUPPORTED";
        var node=site.Definition.Nodes.SingleOrDefault(n=>n.Id==command.HackingNodeId);if(node is null)return "HACKING_NODE_UNKNOWN";
        var index=session.Nodes.FindIndex(n=>n.Id==node.Id);var state=session.Nodes[index];
        if(!Hacking.Accessible(site.Definition,session,node.Id))return "HACKING_NODE_BLOCKED";
        if(state.Revealed&&state.Coherence==0)return "HACKING_NODE_CLEARED";
        if(session.Turns>=4096)return "HACKING_TURN_BUDGET";
        commit=()=>{session.Turns++;
            if(!state.Revealed)session.Nodes[index]=state with{Revealed=true};
            else{var remaining=Math.Max(0,state.Coherence-session.Sample.VirusStrength);session.Nodes[index]=state with{Coherence=remaining};if(remaining>0)session.VirusCoherence=Math.Max(0,session.VirusCoherence-node.Strength);}
            HackingEvent(CombatEventKind.HackingAdvanced,session,command.CommandId);
            if(node.Kind=="core"&&session.Nodes[index].Coherence==0)EndHacking(session,"completed","SYSTEM_CORE_DISABLED",command.CommandId);
            else if(session.VirusCoherence==0)EndHacking(session,"failed","VIRUS_DESTROYED",command.CommandId);
        };return null;
    }
    private void ResolveHacking(){foreach(var session in World.HackingSessions.Where(s=>s.Status=="active").OrderBy(s=>s.StartSequence)){
        var ship=World.Ships.Single(s=>s.Id==session.EntityId);var site=World.HackingSites.Single(s=>s.Definition.Id==session.SiteId);
        if(Hacking.Failure(World,ship,session.ModuleId,site) is {} failure)EndHacking(session,"cancelled",failure);
    }}
}
