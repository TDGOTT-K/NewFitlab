using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ChargeChange(string Id,string ShipId,string AbilityId,string FromKey,string ToKey,int OldLoaded,int Reserved,int DestinationBefore,
    long StartedAtUs,long DueAtUs,long StartSequence)
{
    public string RuleVersion { get; init; }=ChargeSwitching.RuleVersion;
    public string Status { get; set; }="pending";
    public long? ResolvedAtUs { get; set; }
    public long? EndSequence { get; set; }
    public ScriptSubmission? Submission { get; init; }
    public Intent? InitiatingIntent { get; init; }
    public string? ReasonCode { get; set; }
}
public sealed record ChargeOptionView(string ShipId,string AbilityId,string Key,int TypeId,int MagazineCharges,long ReloadUs);
public static class ChargeSwitching
{
    public const string RuleVersion="reserved-charge-exchange-v1";
    public static IReadOnlyList<ChargeOptionView> Options(WorldState w,string team)=>w.Ships.Where(s=>s.Team==team).OrderBy(s=>s.Id,StringComparer.Ordinal)
        .SelectMany(s=>(w.FittingGraphs.GetValueOrDefault(s.Id)?.ChargeVariants??new()).OrderBy(p=>p.Key,StringComparer.Ordinal)
            .SelectMany(p=>p.Value.Variants.OrderBy(v=>v.Key,StringComparer.Ordinal).Select(v=>new ChargeOptionView(s.Id,p.Key,v.Key,v.Value.ChargeTypeId,v.Value.Template.ReloadSettings!.Capacity,v.Value.Template.ReloadSettings.DurationUs)))).ToArray();
    public static NativeChargeRegistry? Registry(WorldState w,string ship,string ability)=>w.FittingGraphs.GetValueOrDefault(ship)?.ChargeVariants.GetValueOrDefault(ability);
    public static AbilityState Template(WorldState w,ShipState ship,AbilityState original,long sequence=long.MaxValue)
    {
        var registry=Registry(w,ship.Id,original.Id);if(registry is null)return original;
        var selected=w.ChargeChanges.Where(c=>c.ShipId==ship.Id&&c.AbilityId==original.Id&&c.Status=="completed"&&c.EndSequence<sequence).OrderBy(c=>c.EndSequence).LastOrDefault()?.ToKey??registry.InitialPoolKey;
        return registry.Variants[selected].Template;
    }
    public static AbilityState WithState(AbilityState template,AbilityState current,int? loaded=null)=>template with{
        Ammo=loaded??current.Ammo,AmmoConsumedByPool=current.AmmoConsumedByPool,Activations=current.Activations,Active=current.Active,TargetId=current.TargetId,
        ReadyAtUs=current.ReadyAtUs,Retry=current.Retry,Spool=current.Spool,Reload=current.Reload,ChargeChangeId=current.ChargeChangeId};
    public static ShipState Historical(WorldState w,ShipState ship,long sequence)=>CrystalSwitching.Historical(w,ship with{Abilities=ship.Abilities.Select(a=>WithState(Template(w,ship,a,sequence),a)).ToList()},sequence);
    public static DogmaGraph SelectedGraph(WorldState w,ShipState ship,NativeMotionBinding binding)
    {
        var patches=ship.Abilities.OrderBy(a=>a.Id,StringComparer.Ordinal)
            .Where(a=>binding.ChargeVariants.TryGetValue(a.Id,out var registry)&&a.ReloadSettings?.CargoKey is string key&&key!=registry.InitialPoolKey)
            .Select(a=>binding.ChargeVariants[a.Id].Variants[a.ReloadSettings!.CargoKey!].Patch);
        return CrystalSwitching.Graph(w,ship,ScriptSwitching.SelectedGraph(ship,binding,EveChargeGraph.ApplyAll(binding.Snapshot.Graph,patches)));
    }
    public static string? Start(WorldState w,ShipState ship,AbilityState a,string? key,out ChargeChange? change,ScriptSubmission? submission=null,Intent? intent=null)
    {
        change=null;var registry=Registry(w,ship.Id,a.Id);
        if(key is null||registry is null||!registry.Variants.TryGetValue(key,out var variant))return "CHARGE_NOT_REGISTERED";
        if(a.Reload.DueAtUs is not null||a.ChargeChangeId is not null)return "RELOAD_IN_PROGRESS";
        if(a.ReadyAtUs>w.TimeUs)return "CYCLE_IN_PROGRESS";
        if(key==a.ReloadSettings!.CargoKey)return "CHARGE_ALREADY_SELECTED";
        if(w.ChargeChanges.Count>=10000)return "CHARGE_HISTORY_LIMIT";
        var available=ship.AmmoCargo[key];if(available==0)return "NO_RESERVE_AMMO";
        var count=Math.Min(variant.Template.ReloadSettings!.Capacity,available);
        if(ship.AmmoCargo[a.ReloadSettings.CargoKey!]+a.Ammo>100000)return "AMMO_CARGO_LIMIT";
        var proposed=new ChargeChange("charge."+(w.EventSequence+1),ship.Id,a.Id,a.ReloadSettings.CargoKey!,key,a.Ammo,count,available,w.TimeUs,
            checked(w.TimeUs+variant.Template.ReloadSettings.DurationUs),w.EventSequence+1){Submission=submission,InitiatingIntent=intent is null?null:Wire.Clone(intent)};
        var probe=ship with{AmmoCargo=new(ship.AmmoCargo,StringComparer.Ordinal)};probe.AmmoCargo[key]-=count;
        if(!CountsFit(w,probe,proposed))return "AMMO_CARGO_LIMIT";
        if(!Fits(w,probe,proposed))return "AMMO_CARGO_VOLUME";
        ship.AmmoCargo[key]-=count;a.Retry=null;a.ChargeChangeId=proposed.Id;w.ChargeChanges.Add(proposed);change=proposed;return null;
    }
    public static void Finish(WorldState w,ShipState ship,ChargeChange change,bool cancelled,long sequence)
    {
        var at=ship.Abilities.FindIndex(a=>a.Id==change.AbilityId);var a=ship.Abilities[at];
        if(change.Status!="pending"||a.ChargeChangeId!=change.Id||a.Ammo!=change.OldLoaded||sequence<=change.StartSequence)
            throw new EngineException("CHARGE_STATE","Charge exchange has already resolved or no longer matches its magazine.");
        if(cancelled)ship.AmmoCargo[change.ToKey]+=change.Reserved;
        else {
            ship.AmmoCargo[change.FromKey]+=a.Ammo;
            var template=Registry(w,ship.Id,a.Id)!.Variants[change.ToKey].Template;
            ship.Abilities[at]=WithState(template,a,change.Reserved);
        }
        ship.Abilities[at].ChargeChangeId=null;change.Status=cancelled?"cancelled":"completed";change.ResolvedAtUs=w.TimeUs;change.EndSequence=sequence;
        change.ReasonCode=cancelled?(ship.Destroyed?"SOURCE_DESTROYED":ModuleThermal.IsBurned(ship,change.AbilityId)?"MODULE_BURNED_OUT":"SOURCE_NOT_IN_SPACE"):null;
    }
    public static bool Fits(WorldState w,ShipState ship,ChargeChange? additional=null)
    {
        if(!CountsFit(w,ship,additional))return false;
        var cargo=w.FittingGraphs.GetValueOrDefault(ship.Id)?.AmmoCargo;
        if(cargo is null)return additional is null;
        var crystals=ship.CrystalLedger is {} ledger?CrystalExchangeSchedule.RequiredCargoVolume(ledger.Schedule):0;
        return RequiredCargoVolume(w,ship,additional)+crystals+CollectionCargo.ExtraVolume(w,ship)<=(decimal)cargo.Capacity.Value;
    }
    public static decimal RequiredCargoVolume(WorldState w,ShipState ship,ChargeChange? additional=null)
    {
        var cargo=w.FittingGraphs.GetValueOrDefault(ship.Id)?.AmmoCargo;
        if(cargo is null){
            if(ship.AmmoCargo.Count!=0||additional is not null)throw new EngineException("CARGO_VOLUME_METADATA","Explicit native volume metadata required for shared pools.");
            return 0;
        }
        var volumes=cargo.Entries.ToDictionary(e=>e.PoolKey,e=>(decimal)e.UnitCubicMeters,StringComparer.Ordinal);
        decimal used=ProbeRuntime.ReservedVolume(w,ship.Id)+ship.AmmoCargo.Sum(p=>p.Value*volumes[p.Key])+ScriptSwitching.ReservedVolume(w,ship)+NaniteRepairSystem.ReservedVolume(w,ship.Id);
        var pending=w.ChargeChanges.Where(c=>c.ShipId==ship.Id&&c.Status=="pending");if(additional is not null)pending=pending.Append(additional);
        // Reserve sufficient hold space for either completion (old magazine returned) or cancellation (new reservation returned).
        foreach(var c in pending)used+=Math.Max(c.OldLoaded*volumes[c.FromKey],c.Reserved*volumes[c.ToKey]);
        foreach(var a in ship.Abilities.Where(a=>a.Reload.Reserved>0))used+=a.Reload.Reserved*volumes[a.ReloadSettings!.CargoKey!];
        return used;
    }
    public static bool CountsFit(WorldState w,ShipState ship,ChargeChange? additional=null)
    {
        var pending=w.ChargeChanges.Where(c=>c.ShipId==ship.Id&&c.Status=="pending");if(additional is not null)pending=pending.Append(additional);
        var changes=pending.ToArray();
        return ship.AmmoCargo.All(p=>(long)p.Value+ship.Abilities.Where(a=>a.ReloadSettings?.CargoKey==p.Key).Sum(a=>(long)a.Reload.Reserved)
            +changes.Sum(c=>(c.FromKey==p.Key?(long)c.OldLoaded:0)+(c.ToKey==p.Key?(long)c.Reserved:0))+ScriptSwitching.ReservedCount(w,ship.Id,p.Key)<=100000);
    }
    public static void Validate(WorldState w)
    {
        if(w.ChargeChanges is null||w.ChargeChanges.Count>10000||w.ChargeChanges.Select(c=>c.Id).Distinct().Count()!=w.ChargeChanges.Count)
            throw new EngineException("CHECKPOINT_CHARGE","Invalid charge history identities or bounds.");
        var sequences=w.ChargeChanges.SelectMany(c=>c.EndSequence is long end?new[]{c.StartSequence,end}:new[]{c.StartSequence}).ToArray();
        if(sequences.Distinct().Count()!=sequences.Length)throw new EngineException("CHECKPOINT_CHARGE","Charge history reuses an event sequence.");
        var last=new Dictionary<string,(string Key,long Time,long Sequence)>();
        foreach(var c in w.ChargeChanges.OrderBy(c=>c.StartSequence)){
            var ship=w.Ships.SingleOrDefault(s=>s.Id==c.ShipId);var a=ship?.Abilities.SingleOrDefault(a=>a.Id==c.AbilityId);var registry=Registry(w,c.ShipId,c.AbilityId);
            if(a is null||registry is null||!registry.Variants.ContainsKey(c.FromKey)||!registry.Variants.ContainsKey(c.ToKey)||c.FromKey==c.ToKey)
                throw new EngineException("CHECKPOINT_CHARGE","Unregistered charge history.");
            var intent=c.InitiatingIntent;var submission=c.Submission;
            if(intent is null||submission is null||submission.FieldsOmitted||intent.CommandId is null||intent.Kind!="ChangeCharge"||intent.EntityId!=c.ShipId||intent.AbilityId!=c.AbilityId||intent.ChargeKey!=c.ToKey
                ||submission.Kind!=intent.Kind||submission.EntityId!=intent.EntityId||submission.AbilityId!=intent.AbilityId||submission.TargetId!=intent.TargetId||submission.CommandId!=intent.CommandId
                ||!w.Commands.TryGetValue(CommandIdentity.Key(ship!.Team,intent.CommandId),out var hash)||hash!=Wire.Hash(intent)
                ||!w.ScriptCommandOutcomes.TryGetValue(CommandIdentity.Key(ship.Team,intent.CommandId),out var outcome)||outcome.Receipt.Status!=ScriptFeedbackStatus.accepted
                ||outcome.Receipt.Submission!=submission||outcome.Receipt.TimeUs!=c.StartedAtUs||outcome.Receipt.EventSequence<=c.StartSequence)
                throw new EngineException("CHECKPOINT_CHARGE","Charge exchange requires its original accepted command and destination.");
            if(c.Status!="cancelled"?c.ReasonCode is not null:c.ReasonCode switch{
                "SOURCE_DESTROYED"=>!w.ShipDestructions.Any(d=>d.ShipId==c.ShipId&&d.TimeUs==c.ResolvedAtUs&&d.Sequence<c.EndSequence&&d.Sequence>c.StartSequence),
                "MODULE_BURNED_OUT"=>!w.ModuleBurnouts.Any(b=>b.ShipId==c.ShipId&&b.ModuleId==c.AbilityId&&b.TimeUs==c.ResolvedAtUs&&b.Sequence<c.EndSequence&&b.Sequence>c.StartSequence),
                "SOURCE_NOT_IN_SPACE"=>!SpatialTransit.DepartedAt(w,c.ShipId,c.ResolvedAtUs,c.EndSequence),_=>true})
                throw new EngineException("CHECKPOINT_CHARGE","Charge cancellation reason requires matching terminal history.");
            var token=c.ShipId+"/"+c.AbilityId;var previous=last.GetValueOrDefault(token,(registry.InitialPoolKey,0,0));
            if(c.RuleVersion!=RuleVersion||c.Id!="charge."+c.StartSequence||c.StartSequence<=previous.Sequence||c.StartSequence>w.EventSequence||c.StartedAtUs<previous.Time||c.StartedAtUs>w.TimeUs
                ||c.FromKey!=previous.Key||c.OldLoaded<0||c.OldLoaded>registry.Variants[c.FromKey].Template.ReloadSettings!.Capacity
                ||c.DestinationBefore is <1 or >100000||c.Reserved!=Math.Min(c.DestinationBefore,registry.Variants[c.ToKey].Template.ReloadSettings!.Capacity)
                ||c.DueAtUs-c.StartedAtUs!=registry.Variants[c.ToKey].Template.ReloadSettings!.DurationUs)
                throw new EngineException("CHECKPOINT_CHARGE","Invalid charge history clock, selection or reservation.");
            if(c.Status=="pending"){
                if(c.ResolvedAtUs is not null||c.EndSequence is not null||c.DueAtUs<=w.TimeUs||ship!.Destroyed||a.ChargeChangeId!=c.Id||a.Ammo!=c.OldLoaded||a.Reload.DueAtUs is not null||a.ReadyAtUs>c.StartedAtUs)
                    throw new EngineException("CHECKPOINT_CHARGE","Invalid pending charge exchange.");
                last[token]=(c.FromKey,long.MaxValue,long.MaxValue);
            }else{
                if(c.Status is not ("completed" or "cancelled")||c.Status=="cancelled"&&(DroneSystem.InSpace(ship!)||ship!.SpatialPresence!="local")&&!ModuleThermal.IsBurned(ship!,c.AbilityId)&&!SpatialTransit.DepartedAt(w,ship!.Id,c.ResolvedAtUs,c.EndSequence)||c.ResolvedAtUs is null||c.EndSequence is null||c.EndSequence<=c.StartSequence||c.EndSequence>w.EventSequence
                    ||c.ResolvedAtUs<c.StartedAtUs||c.ResolvedAtUs>w.TimeUs||c.Status=="completed"&&c.ResolvedAtUs!=c.DueAtUs||c.Status=="cancelled"&&c.ResolvedAtUs>c.DueAtUs)
                    throw new EngineException("CHECKPOINT_CHARGE","Invalid charge exchange resolution.");
                last[token]=(c.Status=="completed"?c.ToKey:c.FromKey,c.ResolvedAtUs.Value,c.EndSequence.Value);
            }
        }
        foreach(var ship in w.Ships){
            foreach(var a in ship.Abilities){
                if(a.ChargeChangeId is string id&&!w.ChargeChanges.Any(c=>c.Id==id&&c.Status=="pending"&&c.ShipId==ship.Id&&c.AbilityId==a.Id))throw new EngineException("CHECKPOINT_CHARGE","Unknown pending exchange.");
                if(Registry(w,ship.Id,a.Id) is {} registry&&a.ReloadSettings?.CargoKey!=(last.TryGetValue(ship.Id+"/"+a.Id,out var row)?row.Key:registry.InitialPoolKey))
                    throw new EngineException("CHECKPOINT_CHARGE","Current selection differs from charge history.");
            }
            if(w.FittingGraphs.GetValueOrDefault(ship.Id)?.AmmoCargo is not null&&!Fits(w,ship))throw new EngineException("CHECKPOINT_CHARGE","Cargo and guaranteed return space exceed capacity.");
        }
    }
}
