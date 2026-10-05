using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record FighterRearmSettings([property:JsonRequired] int Capacity,[property:JsonRequired] int Reserve,[property:JsonRequired] long TimePerChargeUs);
public sealed record FighterServiceSettings([property:JsonRequired] long BaseDurationUs,[property:JsonRequired] long PerLivingMemberDurationUs,
    [property:JsonRequired] bool RestoreShields,[property:JsonRequired] Dictionary<string,FighterRearmSettings> Rearm)
{
    public long? ReplacementTimePerMemberUs { get; init; }
}
public sealed record FighterRearmReservation(int Before,int Requested,int Reserved,int StockBefore,int StockAfter);
public sealed record FighterShieldRestoration(string MemberId,double Before,double After);
public sealed record FighterServiceRecord
{
    public FighterServiceOrigin? Origin { get; set; }
    public required string Id { get; init; }
    public required string SquadronId { get; init; }
    public required List<string> Members { get; init; }
    public required Dictionary<string,FighterRearmReservation> Rearm { get; init; }
    public required List<FighterShieldRestoration> Shields { get; init; }
    public List<FighterShieldRestoration>? DeliveredShields { get; set; }
    public List<FighterReplacementReservation> Replacements { get; init; } = [];
    public List<FighterMember>? DeliveredMembers { get; set; }
    public long StartedAtUs { get; init; }
    public long DueAtUs { get; init; }
    public long? StartSequence { get; set; }
    public long? EndSequence { get; set; }
    public long? EndedAtUs { get; set; }
    public string Status { get; set; } = "pending";
    public string? Reason { get; set; }
    public string RuleVersion { get; init; } = FighterServiceSystem.RuleVersion;
}
public sealed record FighterServiceView(string Id,long StartedAtUs,long DueAtUs,long RemainingUs,Dictionary<string,int> ReservedCharges,int ShieldMembers)
{
    public int ReplacementMembers { get; init; }
}
internal sealed record FighterMemberHistoryStep(long Sequence,long TimeUs,FighterDamage? Damage,FighterServiceRecord? Service,bool Complete,FighterShieldChange? Shield=null);

/// <summary>Explicit synthetic service policy, finite reserved supplies, completion-only shield/charge delivery.</summary>
public static class FighterServiceSystem
{
    public const string RuleVersion="reserved-fighter-service-v3";
    public static bool OccupiesSlot(ShipState s)=>s.Fighter?.Status is "deployed" or "returning" or "servicing";
    public static int Capacity(ShipState ship,AbilityState ability,int fallback)=>ship.Fighter?.Settings.Service?.Rearm.GetValueOrDefault(ability.Id)?.Capacity??fallback;
    public static long Delivered(WorldState world,string ship,string ability)=>world.FighterServices.Where(s=>s.SquadronId==ship&&s.Status=="completed")
        .Sum(s=>(long)(s.Rearm.GetValueOrDefault(ability)?.Reserved??0));
    public static void ValidateDefinition(ShipState ship)
    {
        if(ship.Fighter?.Settings.Service is not {} settings)return;
        if(settings.BaseDurationUs is <1000 or >3600_000_000L||settings.PerLivingMemberDurationUs is <0 or >3600_000_000L||settings.Rearm is null||settings.Rearm.Count>32
            ||settings.ReplacementTimePerMemberUs is <1000 or >3600_000_000L)
            throw new EngineException("FIGHTER_SERVICE_DEFINITION","Explicit bounded service time, shield policy and charge supplies required.");
        foreach(var (id,stock) in settings.Rearm){
            var ability=ship.Abilities.FirstOrDefault(a=>a.Id==id);
            if(stock is null||ability is null||ability.ReloadSettings is not null||ability.AmmoPerActivation<=0||stock.Capacity<ability.AmmoPerActivation||stock.Capacity>100000
                ||ability.Ammo>stock.Capacity||stock.Reserve is <0 or >100000||stock.TimePerChargeUs is <0 or >3600_000_000L)
                throw new EngineException("FIGHTER_SERVICE_DEFINITION","Service rearm needs a compatible charge-using ability, finite stock and no ordinary reload on that ability.");
        }
        _=Duration(settings,ship.Fighter.Settings.Members.Count,settings.Rearm.ToDictionary(p=>p.Key,p=>p.Value.Capacity),Math.Min(ship.Fighter.Settings.ReserveMembers.Count,ship.Fighter.Settings.Members.Count-1));
    }
    static long Duration(FighterServiceSettings settings,int members,IReadOnlyDictionary<string,int> charges,int replacements=0)
    {
        var rearm=charges.Count==0?0:charges.Max(p=>checked(settings.Rearm[p.Key].TimePerChargeUs*(long)p.Value));
        var duration=checked(settings.BaseDurationUs+settings.PerLivingMemberDurationUs*members+rearm+(settings.ReplacementTimePerMemberUs??0)*replacements);
        if(duration is <1000 or >3600_000_000L)throw new EngineException("FIGHTER_SERVICE_DURATION","Service duration exceeds the explicit one-hour budget.");
        return duration;
    }
    static List<FighterShieldRestoration> Shields(FighterServiceSettings settings,List<FighterMember> members)=>settings.RestoreShields
        ?members.Where(m=>!m.Defense.Destroyed).Select(m=>new FighterShieldRestoration(m.Id,m.Defense.Layers[0].Hitpoints,m.Defense.Layers[0].Capacity)).ToList():[];
    internal static string? Start(WorldState world,ShipState ship)
    {
        if(ship.Fighter?.Settings.Service is not {} settings)return "FIGHTER_SERVICE_UNSUPPORTED";
        if(ship.Destroyed)return "FIGHTER_DESTROYED";
        if(ship.Fighter.Status is not ("in_bay" or "returning"))return "FIGHTER_SERVICE_STATE";
        var owner=world.Ships.Single(s=>s.Id==ship.Fighter.Settings.OwnerId);
        if(owner.Destroyed)return "FIGHTER_UNCONTROLLED";
        if(FighterSystem.SlotFailure(world,owner,ship) is string slotFailure)return slotFailure;
        if(world.FighterServices.Any(s=>s.SquadronId==ship.Id&&s.Status=="pending"))return "FIGHTER_SERVICE_IN_PROGRESS";
        if(world.FighterServices.Count>=50000)throw new EngineException("FIGHTER_SERVICE_BUDGET","Service history budget exceeded.");
        var reservations=new Dictionary<string,FighterRearmReservation>();
        foreach(var (id,stock) in settings.Rearm.OrderBy(p=>p.Key,StringComparer.Ordinal)){
            var ability=ship.Abilities.Single(a=>a.Id==id);var before=ship.Fighter.ServiceStock[id];var missing=stock.Capacity-ability.Ammo;var reserved=Math.Min(missing,before);
            reservations.Add(id,new(ability.Ammo,missing,reserved,before,before-reserved));
        }
        var members=ship.Fighter.Members.Where(m=>!m.Defense.Destroyed).Select(m=>m.Id).ToList();
        var replacements=FighterReplacementSystem.Reserve(ship.Fighter.Members,ship.Fighter.ReserveMemberIds);
        var due=checked(world.TimeUs+Duration(settings,members.Count,reservations.ToDictionary(p=>p.Key,p=>p.Value.Reserved),replacements.Count));
        var record=new FighterServiceRecord{Id="fighter-service-"+(world.FighterServices.Count+1),SquadronId=ship.Id,Members=members,Origin=ship.Fighter.ServiceRecallOrigin,
            Rearm=reservations,Shields=Shields(settings,ship.Fighter.Members),Replacements=replacements,StartedAtUs=world.TimeUs,DueAtUs=due};
        foreach(var (id,r) in reservations)ship.Fighter.ServiceStock[id]=r.StockAfter;
        ship.Fighter.ReserveMemberIds.RemoveRange(0,replacements.Count);
        world.FighterServices.Add(record);return null;
    }
    public static string? Command(WorldState world,ShipState owner,string? targetId,out FighterTransition? transition)
    {
        transition=null;var ship=world.Ships.FirstOrDefault(s=>s.Id==targetId);
        if(ship?.Fighter?.Settings.OwnerId!=owner.Id||owner.FighterBay is null)return "FIGHTER_NOT_OWNED";
        if(ship.Fighter.Status=="servicing")return "FIGHTER_SERVICE_IN_PROGRESS";
        if(ship.Fighter.Status!="in_bay")return "FIGHTER_NOT_IN_BAY";
        var failure=Start(world,ship);if(failure is not null)return failure;
        transition=FighterSystem.Change(ship,"servicing",world.TimeUs,"SERVICE_REQUESTED");return null;
    }
    internal static bool Finish(WorldState world,ShipState ship,bool cancel,string? reason=null)
    {
        var record=world.FighterServices.SingleOrDefault(s=>s.SquadronId==ship.Id&&s.Status=="pending");
        if(record is null||!cancel&&record.DueAtUs>world.TimeUs)return false;
        foreach(var (id,r) in record.Rearm){
            if(cancel)ship.Fighter!.ServiceStock[id]+=r.Reserved;
            else ship.Abilities.Single(a=>a.Id==id).Ammo+=r.Reserved;
        }
        if(!cancel){
            var members=FighterReplacementSystem.Apply(ship,ship.Fighter!.Members,record.Replacements,world.TimeUs);
            record.DeliveredMembers=record.Replacements.Select(r=>Wire.Clone(members[r.Slot])).ToList();
            ship.Fighter=ship.Fighter with{Members=members};
            record.DeliveredShields=Shields(ship.Fighter!.Settings.Service!,ship.Fighter.Members);
            ship.Fighter=ship.Fighter with{Members=ApplyShields(ship.Fighter.Members,record.DeliveredShields,world.TimeUs)};ship.Hitpoints=ship.Fighter.Hitpoints;
        }else{
            var available=ship.Fighter!.ReserveMemberIds.Concat(record.Replacements.Select(r=>r.ReplacementMemberId)).ToHashSet(StringComparer.Ordinal);
            ship.Fighter.ReserveMemberIds.Clear();ship.Fighter.ReserveMemberIds.AddRange(ship.Fighter.Settings.ReserveMembers.Select(m=>m.Id).Where(available.Contains));
        }
        record.Status=cancel?"cancelled":"completed";record.Reason=cancel?reason:null;record.EndedAtUs=world.TimeUs;return true;
    }
    static List<FighterMember> ApplyShields(List<FighterMember> members,List<FighterShieldRestoration> shields,long timeUs)=>members.Select(m=>{
        var repair=shields.FirstOrDefault(r=>r.MemberId==m.Id);return repair is null?m:FighterShieldSystem.Changed(m with{Defense=m.Defense with{Layers=m.Defense.Layers.Select((l,i)=>i==0?l with{Hitpoints=repair.After}:l).ToList()}},m.Defense.Layers[0].Hitpoints,timeUs);
    }).ToList();
    public static FighterServiceView? View(WorldState world,string shipId)
    {
        var pending=world.FighterServices.FirstOrDefault(s=>s.SquadronId==shipId&&s.Status=="pending");
        return pending is null?null:new(pending.Id,pending.StartedAtUs,pending.DueAtUs,Math.Max(0,pending.DueAtUs-world.TimeUs),pending.Rearm.ToDictionary(p=>p.Key,p=>p.Value.Reserved),pending.Shields.Count){ReplacementMembers=pending.Replacements.Count};
    }
    internal static IEnumerable<FighterMemberHistoryStep> History(WorldState world,string shipId,IEnumerable<FighterDamage> damage)
    {
        var services=world.FighterServices.Where(s=>s.SquadronId==shipId).ToArray();
        return damage.Select(d=>new FighterMemberHistoryStep(d.Sequence,d.TimeUs,d,null,false))
            .Concat(services.Select(s=>new FighterMemberHistoryStep(s.StartSequence!.Value,s.StartedAtUs,null,s,false)))
            .Concat(services.Where(s=>s.Status=="completed").Select(s=>new FighterMemberHistoryStep(s.EndSequence!.Value,s.EndedAtUs!.Value,null,s,true)))
            .Concat(world.FighterShieldChanges.Where(c=>c.SquadronId==shipId).Select(c=>new FighterMemberHistoryStep(c.Sequence,c.TimeUs,null,null,false,c))).OrderBy(s=>s.Sequence);
    }
    internal static List<FighterMember> ValidateMembers(ShipState ship,List<FighterMember> members,FighterServiceRecord service,bool complete)
    {
        if(!service.Members.SequenceEqual(members.Where(m=>!m.Defense.Destroyed).Select(m=>m.Id)))
            throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Service members differ from history.");
        if(Wire.Hash(service.Replacements)!=Wire.Hash(FighterReplacementSystem.Reserve(members,service.Replacements.Select(r=>r.ReplacementMemberId).ToList())))
            throw new EngineException("CHECKPOINT_FIGHTER_REPLACEMENT","Service member and replacement slots differ from history.");
        if(complete){
            members=FighterReplacementSystem.Apply(ship,members,service.Replacements,service.EndedAtUs!.Value);
            if(Wire.Hash(service.DeliveredMembers)!=Wire.Hash(service.Replacements.Select(r=>members[r.Slot]).ToList()))
                throw new EngineException("CHECKPOINT_FIGHTER_REPLACEMENT","Replacement bodies differ from named spares and current resources.");
        }
        if(Wire.Hash(complete?service.DeliveredShields:service.Shields)!=Wire.Hash(Shields(ship.Fighter!.Settings.Service!,members)))
            throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Service shield/member snapshot differs from member history.");
        return complete?ApplyShields(members,service.DeliveredShields!,service.EndedAtUs!.Value):members;
    }
    public static void Validate(WorldState world,WorldState initial)
    {
        FighterServiceOrigins.Validate(world);
        var records=world.FighterServices;
        if(records.Count>50000||records.Select(s=>s.Id).Distinct().Count()!=records.Count)
            throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Invalid service identities or budget.");
        var sequences=records.SelectMany(s=>s.EndSequence is long end?new[]{s.StartSequence??0,end}:new[]{s.StartSequence??0}).ToArray();
        if(sequences.Distinct().Count()!=sequences.Length||sequences.Any(n=>n<=0||n>world.EventSequence))throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Invalid service event positions.");
        for(var i=0;i<records.Count;i++){
            var r=records[i];var ship=world.Ships.FirstOrDefault(s=>s.Id==r.SquadronId);var original=initial.Ships.FirstOrDefault(s=>s.Id==r.SquadronId);
            var settings=ship?.Fighter?.Settings.Service;
            if(settings is null||original?.Fighter is null||r.Id!="fighter-service-"+(i+1)||r.RuleVersion!=RuleVersion||r.Members is null||r.Shields is null||r.Rearm is null
                ||r.Members.Count is <1 or >12||r.Members.Distinct().Count()!=r.Members.Count||r.StartedAtUs<0||r.StartedAtUs>world.TimeUs
                ||(r.Status=="completed")!=(r.DeliveredShields is not null)||r.DeliveredShields?.Any(v=>v is null)==true
                ||r.Rearm.Values.Any(v=>v is null)||r.Shields.Any(v=>v is null)||!r.Rearm.Keys.Order().SequenceEqual(settings.Rearm.Keys.Order())||r.Status is not ("pending" or "completed" or "cancelled"))
                throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Invalid service definition or snapshot.");
            FighterReplacementSystem.Validate(world,ship!,r);
            if(r.DueAtUs-r.StartedAtUs!=Duration(settings,r.Members.Count,r.Rearm.ToDictionary(p=>p.Key,p=>p.Value.Reserved),r.Replacements.Count)
                ||r.Status=="pending"&&(r.EndSequence is not null||r.EndedAtUs is not null||r.Reason is not null||r.DueAtUs<=world.TimeUs||ship!.Fighter!.Status!="servicing")
                ||r.Status!="pending"&&(r.EndSequence<=r.StartSequence||r.EndSequence is null||r.EndedAtUs<r.StartedAtUs||r.EndedAtUs>world.TimeUs||r.EndedAtUs is null)
                ||r.Status=="completed"&&(r.EndedAtUs!=r.DueAtUs||r.Reason is not null)
                ||r.Status=="cancelled"&&(r.EndedAtUs>r.DueAtUs||r.Reason is not ("CARRIER_DESTROYED" or "SQUADRON_DESTROYED")||!ship!.Destroyed
                    ||r.Reason=="CARRIER_DESTROYED"&&!world.Ships.Single(s=>s.Id==ship.Fighter!.Settings.OwnerId).Destroyed))
                throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Invalid service timing or ending.");
            var prior=records.Where(s=>s.SquadronId==ship!.Id&&s.StartSequence<r.StartSequence).ToArray();
            if(prior.Any(s=>s.EndSequence is null||s.EndSequence>=r.StartSequence||s.EndedAtUs>r.StartedAtUs))throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Service periods overlap.");
            foreach(var (id,snapshot) in r.Rearm){
                var policy=settings.Rearm[id];var ability=original.Abilities.Single(a=>a.Id==id);
                var delivered=prior.Where(s=>s.Status=="completed").Sum(s=>(long)s.Rearm[id].Reserved);
                var consumed=world.FighterActivations.Count(a=>a.SquadronId==ship!.Id&&a.AbilityId==id&&a.Sequence<r.StartSequence)*(long)ability.AmmoPerActivation;
                var before=ability.Ammo+delivered-consumed;var stock=policy.Reserve-delivered;var requested=policy.Capacity-before;
                if(snapshot.Before!=before||snapshot.Requested!=requested||snapshot.StockBefore!=stock||snapshot.Reserved!=Math.Min(requested,stock)||snapshot.StockAfter!=stock-snapshot.Reserved
                    ||before<0||requested<0||stock<0)throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Service charge reservation differs from activation and supply history.");
            }
            if(world.FighterActivations.Any(a=>a.SquadronId==ship!.Id&&a.Sequence>r.StartSequence&&(r.EndSequence is null||a.Sequence<r.EndSequence))
                ||world.FighterDamageHistory.Any(d=>d.SquadronId==ship!.Id&&d.Sequence>r.StartSequence&&(r.EndSequence is null||d.Sequence<r.EndSequence)))
                throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Servicing squadron cannot fire or receive spatial damage.");
            if(world.FighterActivations.Any(a=>a.SquadronId==ship!.Id&&(a.TimeUs<r.StartedAtUs&&a.Sequence>r.StartSequence||a.TimeUs>r.StartedAtUs&&a.Sequence<r.StartSequence
                ||r.EndSequence is long end&&(a.TimeUs<r.EndedAtUs&&a.Sequence>end||a.TimeUs>r.EndedAtUs&&a.Sequence<end))))
                throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Service event positions contradict activation times.");
        }
        foreach(var ship in world.Ships.Where(s=>s.Fighter is not null)){
            if(ship.Fighter!.ReserveMemberIds is null||!ship.Fighter.ReserveMemberIds.SequenceEqual(FighterReplacementSystem.Available(world,ship)))
                throw new EngineException("CHECKPOINT_FIGHTER_REPLACEMENT","Named spare inventory is not conserved.");
            var settings=ship.Fighter!.Settings.Service;var pending=records.Where(s=>s.SquadronId==ship.Id&&s.Status=="pending").ToArray();
            if(pending.Length>1||(pending.Length==1)!=(ship.Fighter.Status=="servicing")||ship.Fighter.ServiceStock is null
                ||!ship.Fighter.ServiceStock.Keys.Order().SequenceEqual((settings?.Rearm.Keys??Enumerable.Empty<string>()).Order()))
                throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Service state or supplies differ from configuration.");
            if(pending.Length==1&&pending[0].StartedAtUs!=ship.Fighter.ChangedAtUs
                ||ship.Fighter.LastReason=="SERVICE_COMPLETED"&&!records.Any(r=>r.SquadronId==ship.Id&&r.Status=="completed"&&r.EndedAtUs==ship.Fighter.ChangedAtUs)
                ||settings is not null&&ship.Fighter.Status=="in_bay"&&ship.Fighter.LastReason=="DOCKED")
                throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Deployment transition differs from service history.");
            foreach(var (id,policy) in settings?.Rearm??[]){
                var reserved=pending.Sum(p=>p.Rearm[id].Reserved);
                if(ship.Fighter.ServiceStock[id]!=policy.Reserve-Delivered(world,ship.Id,id)-reserved)
                    throw new EngineException("CHECKPOINT_FIGHTER_SERVICE","Service supplies are not conserved.");
            }
        }
    }
}
