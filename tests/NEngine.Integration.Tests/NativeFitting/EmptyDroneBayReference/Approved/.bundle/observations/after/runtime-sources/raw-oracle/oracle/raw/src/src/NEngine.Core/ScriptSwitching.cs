using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ScriptChange(string Id,string ShipId,string AbilityId,string FromKey,string ToKey,int DestinationBefore,
    long StartedAtUs,long DueAtUs,long StartSequence,long ReadyAtStartUs)
{
    public string RuleVersion { get; init; }=ScriptSwitching.RuleVersion;
    public string Status { get; set; }="pending";
    public long? ResolvedAtUs { get; set; }
    public long? EndSequence { get; set; }
    public ScriptSubmission? Submission {get;init;}
    public Intent? InitiatingIntent {get;init;}
    public string? ReasonCode {get;set;}
}
public sealed record ScriptOptionView(string ShipId,string AbilityId,string Key,int? TypeId,long ReloadUs);
public static class ScriptSwitching
{
    public const string RuleVersion="reserved-idle-script-exchange-v1";
    public static NativeScriptRegistry? Registry(WorldState w,string ship,string ability)=>w.FittingGraphs.GetValueOrDefault(ship)?.ScriptVariants.GetValueOrDefault(ability);
    public static long ReloadUs(NativeScriptVariant variant)=>checked((long)Math.Ceiling(variant.ReloadMilliseconds.Value*1000));
    public static bool Pending(WorldState w,string ship,string ability)=>w.ScriptChanges.Any(c=>c.ShipId==ship&&c.AbilityId==ability&&c.Status=="pending");
    public static IReadOnlyList<ScriptOptionView> Options(WorldState w,string team)=>w.Ships.Where(s=>s.Team==team).OrderBy(s=>s.Id,StringComparer.Ordinal)
        .SelectMany(s=>(w.FittingGraphs.GetValueOrDefault(s.Id)?.ScriptVariants??new()).OrderBy(p=>p.Key,StringComparer.Ordinal).SelectMany(p=>p.Value.Variants.OrderBy(v=>v.Key,StringComparer.Ordinal).Select(v=>new ScriptOptionView(s.Id,p.Key,v.Key,v.Value.ScriptTypeId,ReloadUs(v.Value))))).ToArray();
    static string At(WorldState w,ShipState ship,string ability,long sequence)=>w.ScriptChanges.Where(c=>c.ShipId==ship.Id&&c.AbilityId==ability&&c.Status=="completed"&&c.EndSequence<sequence).OrderBy(c=>c.EndSequence).LastOrDefault()?.ToKey??Registry(w,ship.Id,ability)!.InitialKey;
    public static string? SelectedAt(WorldState w,ShipState ship,string ability,long sequence)=>Registry(w,ship.Id,ability) is null?null:At(w,ship,ability,sequence);
    public static AbilityState Template(WorldState w,ShipState ship,AbilityState original,long sequence=long.MaxValue)=>Registry(w,ship.Id,original.Id) is {} registry?registry.Variants[At(w,ship,original.Id,sequence)].Template:original;
    public static WorldState Historical(WorldState w,long sequence)=>NativeModeRuntime.Historical(ModuleThermal.Historical(WeaponOverload.Historical(w.ScriptChanges.Count==0?w:w with{Ships=w.Ships.Select(s=>{
        if(s.ScriptSelections.Count==0)return s;
        var charged=ChargeSwitching.Historical(w,s,sequence);
        return charged with{ScriptSelections=s.ScriptSelections.ToDictionary(p=>p.Key,p=>At(w,s,p.Key,sequence),StringComparer.Ordinal),Abilities=charged.Abilities.Select(a=>ChargeSwitching.WithState(Template(w,s,a,sequence),a)).ToList()};
    }).ToList()},sequence),sequence),sequence);
    public static DogmaGraph SelectedGraph(ShipState ship,NativeMotionBinding binding,DogmaGraph graph){
        foreach(var (id,key) in ship.ScriptSelections.OrderBy(p=>p.Key,StringComparer.Ordinal))if(key!=binding.ScriptVariants[id].InitialKey)graph=binding.ScriptVariants[id].Variants[key].Apply(graph);
        return graph;
    }
    public static string? Start(WorldState w,ShipState ship,AbilityState a,string? key,out ScriptChange? change,ScriptSubmission? submission=null,Intent? intent=null){
        change=null;var registry=Registry(w,ship.Id,a.Id);
        if(key is null||registry is null||!registry.Variants.TryGetValue(key,out var variant))return "SCRIPT_NOT_REGISTERED";
        if(Pending(w,ship.Id,a.Id))return "SCRIPT_CHANGE_IN_PROGRESS";
        if(a.Active)return "MODULE_ACTIVE";
        if(a.ReadyAtUs>w.TimeUs||w.Effects.Any(e=>e.SourceId==ship.Id&&e.AbilityId==a.Id&&e.Status=="active"))return "CYCLE_IN_PROGRESS";
        var from=ship.ScriptSelections[a.Id];if(key==from)return "SCRIPT_ALREADY_SELECTED";
        if(w.ScriptChanges.Count>=10000)return "SCRIPT_HISTORY_LIMIT";
        var available=key=="none"?0:ship.AmmoCargo[key];if(key!="none"&&available==0)return "NO_RESERVE_SCRIPT";
        var proposed=new ScriptChange("script."+(w.EventSequence+1),ship.Id,a.Id,from,key,available,w.TimeUs,checked(w.TimeUs+ReloadUs(variant)),w.EventSequence+1,a.ReadyAtUs){Submission=submission,InitiatingIntent=intent is null?null:Wire.Clone(intent)};
        var probe=ship with{AmmoCargo=new(ship.AmmoCargo,StringComparer.Ordinal)};if(key!="none")probe.AmmoCargo[key]--;
        var projected=w with{ScriptChanges=[..w.ScriptChanges,proposed]};
        if(!ChargeSwitching.CountsFit(projected,probe))return "AMMO_CARGO_LIMIT";
        if(!ChargeSwitching.Fits(projected,probe))return "AMMO_CARGO_VOLUME";
        if(key!="none")ship.AmmoCargo[key]--;w.ScriptChanges.Add(proposed);change=proposed;return null;
    }
    public static void Finish(WorldState w,ShipState ship,ScriptChange c,bool cancelled,long sequence){
        if(c.Status!="pending"||ship.ScriptSelections[c.AbilityId]!=c.FromKey||sequence<=c.StartSequence)throw new EngineException("SCRIPT_STATE","Script exchange no longer matches its module.");
        if(cancelled){if(c.ToKey!="none")ship.AmmoCargo[c.ToKey]++;}
        else{
            if(c.FromKey!="none")ship.AmmoCargo[c.FromKey]++;
            var at=ship.Abilities.FindIndex(a=>a.Id==c.AbilityId);ship.Abilities[at]=ChargeSwitching.WithState(Wire.Clone(Registry(w,ship.Id,c.AbilityId)!.Variants[c.ToKey].Template),ship.Abilities[at]);ship.ScriptSelections[c.AbilityId]=c.ToKey;
        }
        c.Status=cancelled?"cancelled":"completed";c.ResolvedAtUs=w.TimeUs;c.EndSequence=sequence;
        c.ReasonCode=cancelled?(ship.Destroyed?"SOURCE_DESTROYED":ModuleThermal.IsBurned(ship,c.AbilityId)?"MODULE_BURNED_OUT":"SOURCE_NOT_IN_SPACE"):null;
    }
    public static IEnumerable<ScriptChange> PendingFor(WorldState w,string ship)=>w.ScriptChanges.Where(c=>c.ShipId==ship&&c.Status=="pending");
    public static decimal ReservedVolume(WorldState w,ShipState ship){
        var pending=PendingFor(w,ship.Id).ToArray();if(pending.Length==0)return 0;
        var volumes=w.FittingGraphs[ship.Id].AmmoCargo!.Entries.ToDictionary(e=>e.PoolKey,e=>(decimal)e.UnitCubicMeters);
        decimal Volume(string key)=>key=="none"?0:volumes[key];return pending.Sum(c=>Math.Max(Volume(c.FromKey),Volume(c.ToKey)));
    }
    public static long ReservedCount(WorldState w,string ship,string key)=>PendingFor(w,ship).Sum(c=>(c.FromKey==key?1L:0)+(c.ToKey==key?1L:0));
    public static void Validate(WorldState w){
        if(w.ScriptChanges is null||w.ScriptChanges.Count>10000||w.ScriptChanges.Any(c=>c is null)||w.ScriptChanges.Select(c=>c.Id).Distinct().Count()!=w.ScriptChanges.Count)throw new EngineException("CHECKPOINT_SCRIPT","Invalid script history bounds/identities.");
        var sequences=w.ScriptChanges.SelectMany(c=>c.EndSequence is long end?new[]{c.StartSequence,end}:new[]{c.StartSequence}).ToArray();if(sequences.Distinct().Count()!=sequences.Length)throw new EngineException("CHECKPOINT_SCRIPT","Script history reuses event sequences.");
        foreach(var c in w.ScriptChanges){
            var ship=w.Ships.SingleOrDefault(s=>s.Id==c.ShipId);var registry=Registry(w,c.ShipId,c.AbilityId);
            if(ship is null||registry is null||!registry.Variants.ContainsKey(c.FromKey)||!registry.Variants.ContainsKey(c.ToKey)||c.FromKey==c.ToKey||c.RuleVersion!=RuleVersion||c.Id!="script."+c.StartSequence||c.StartSequence<=0||c.StartSequence>w.EventSequence
                ||c.StartedAtUs<0||c.StartedAtUs>w.TimeUs||c.ReadyAtStartUs<0||c.ReadyAtStartUs>c.StartedAtUs||c.DueAtUs-c.StartedAtUs!=ReloadUs(registry.Variants[c.ToKey])||c.DestinationBefore is <0 or >100000||c.ToKey!="none"&&c.DestinationBefore==0||c.ToKey=="none"&&c.DestinationBefore!=0)
                throw new EngineException("CHECKPOINT_SCRIPT","Invalid script exchange source, clock or reservation.");
            var intent=c.InitiatingIntent;var submission=c.Submission;
            if(intent is null||submission is null||submission.FieldsOmitted||intent.CommandId is null||intent.Kind!="ChangeScript"||intent.EntityId!=c.ShipId||intent.AbilityId!=c.AbilityId||intent.ScriptKey!=c.ToKey
                ||submission.Kind!=intent.Kind||submission.EntityId!=intent.EntityId||submission.AbilityId!=intent.AbilityId||submission.TargetId!=intent.TargetId||submission.CommandId!=intent.CommandId
                ||!w.Commands.TryGetValue(CommandIdentity.Key(ship.Team,intent.CommandId),out var hash)||hash!=Wire.Hash(intent)
                ||!w.ScriptCommandOutcomes.TryGetValue(CommandIdentity.Key(ship.Team,intent.CommandId),out var outcome)||outcome.Receipt.Status!=ScriptFeedbackStatus.accepted
                ||outcome.Receipt.Submission!=submission||outcome.Receipt.TimeUs!=c.StartedAtUs||outcome.Receipt.EventSequence<=c.StartSequence)
                throw new EngineException("CHECKPOINT_SCRIPT","Module script exchange requires its original accepted command and destination.");
            if(c.Status!="cancelled"?c.ReasonCode is not null:c.ReasonCode switch{
                "SOURCE_DESTROYED"=>!w.ShipDestructions.Any(d=>d.ShipId==c.ShipId&&d.TimeUs==c.ResolvedAtUs&&d.Sequence<c.EndSequence&&d.Sequence>c.StartSequence),
                "MODULE_BURNED_OUT"=>!w.ModuleBurnouts.Any(b=>b.ShipId==c.ShipId&&b.ModuleId==c.AbilityId&&b.TimeUs==c.ResolvedAtUs&&b.Sequence<c.EndSequence&&b.Sequence>c.StartSequence),
                "SOURCE_NOT_IN_SPACE"=>!SpatialTransit.DepartedAt(w,c.ShipId,c.ResolvedAtUs,c.EndSequence),_=>true})
                throw new EngineException("CHECKPOINT_SCRIPT","Module script cancellation reason requires matching terminal history.");
            if(w.Effects.Any(e=>e.SourceId==c.ShipId&&e.AbilityId==c.AbilityId&&e.StartEventSequence<c.StartSequence&&(e.EndEventSequence is null||e.EndEventSequence>c.StartSequence)))throw new EngineException("CHECKPOINT_SCRIPT","A script exchange overlaps an active paid effect.");
            if(c.Status=="pending"){
                if(c.ResolvedAtUs is not null||c.EndSequence is not null||c.DueAtUs<=w.TimeUs||!DroneSystem.InSpace(ship)||ship.Abilities.Single(a=>a.Id==c.AbilityId).Active)throw new EngineException("CHECKPOINT_SCRIPT","Invalid pending script exchange.");
            }else if(c.Status is not ("completed" or "cancelled")||c.ResolvedAtUs is null||c.EndSequence is null||c.EndSequence<=c.StartSequence||c.EndSequence>w.EventSequence||c.ResolvedAtUs<c.StartedAtUs||c.ResolvedAtUs>w.TimeUs||c.Status=="completed"&&c.ResolvedAtUs!=c.DueAtUs||c.Status=="cancelled"&&((DroneSystem.InSpace(ship)||ship.SpatialPresence!="local")&&!ModuleThermal.IsBurned(ship,c.AbilityId)&&!SpatialTransit.DepartedAt(w,ship.Id,c.ResolvedAtUs,c.EndSequence)||c.ResolvedAtUs>c.DueAtUs))throw new EngineException("CHECKPOINT_SCRIPT","Invalid script resolution.");
        }
        foreach(var ship in w.Ships){
            var registries=w.FittingGraphs.GetValueOrDefault(ship.Id)?.ScriptVariants??new();
            if(ship.ScriptSelections is null||!ship.ScriptSelections.Keys.Order(StringComparer.Ordinal).SequenceEqual(registries.Keys.Order(StringComparer.Ordinal)))throw new EngineException("CHECKPOINT_SCRIPT","Script selection identities differ from registry.");
            var selection=registries.ToDictionary(p=>p.Key,p=>p.Value.InitialKey);var pending=new Dictionary<string,string>();
            var keys=registries.Values.SelectMany(r=>r.Variants.Keys).Where(k=>k!="none").Distinct().ToHashSet();var cargo=w.FittingGraphs.GetValueOrDefault(ship.Id)?.AmmoCargo;
            var stock=keys.ToDictionary(k=>k,k=>cargo!.Entries.Single(e=>e.PoolKey==k).Quantity);
            var timeline=w.ScriptChanges.Where(c=>c.ShipId==ship.Id).SelectMany(c=>c.EndSequence is long end?new[]{(Sequence:c.StartSequence,End:false,Change:c),(Sequence:end,End:true,Change:c)}:new[]{(Sequence:c.StartSequence,End:false,Change:c)}).OrderBy(e=>e.Sequence);
            long lastTime=0;
            foreach(var row in timeline){var c=row.Change;var time=row.End?c.ResolvedAtUs!.Value:c.StartedAtUs;if(time<lastTime)throw new EngineException("CHECKPOINT_SCRIPT","Script events travel backwards in time.");lastTime=time;
                if(!row.End){if(pending.ContainsKey(c.AbilityId)||selection[c.AbilityId]!=c.FromKey||c.ToKey!="none"&&stock[c.ToKey]!=c.DestinationBefore)throw new EngineException("CHECKPOINT_SCRIPT","Script source selection or inventory sample differs.");pending.Add(c.AbilityId,c.Id);if(c.ToKey!="none")stock[c.ToKey]--;}
                else{if(!pending.Remove(c.AbilityId,out var id)||id!=c.Id)throw new EngineException("CHECKPOINT_SCRIPT","Resolution lacks its reservation.");var returned=c.Status=="completed"?c.FromKey:c.ToKey;if(returned!="none")stock[returned]++;if(c.Status=="completed")selection[c.AbilityId]=c.ToKey;}
            }
            if(selection.Any(p=>ship.ScriptSelections[p.Key]!=p.Value)||stock.Any(p=>ship.AmmoCargo is null||!ship.AmmoCargo.TryGetValue(p.Key,out var count)||count!=p.Value))throw new EngineException("CHECKPOINT_SCRIPT","Current selection/inventory differs from replayed exchanges.");
        }
    }
}
