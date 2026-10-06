namespace NEngine.Core;

public sealed record FighterClassLimits(int Light,int Support,int Heavy)
{
    public int For(string squadronClass)=>squadronClass switch{
        "light"=>Light,"support"=>Support,"heavy"=>Heavy,
        _=>throw new EngineException("FIGHTER_CLASS","Unknown squadron class.")};
}
public sealed record FighterBaySettings(double CapacityCubicMeters,int MaximumSquadrons,double ControlRangeMeters,double DockRangeMeters,double DockRelativeSpeedMetersPerSecond)
{
    public FighterClassLimits? ClassLimits { get; init; }
}
public sealed record FighterMember(string Id,LayeredDefense Defense)
{
    public RechargeState? ShieldRecharge { get; init; }
}
public sealed record FighterSettings(string OwnerId,double VolumePerMemberCubicMeters,List<FighterMember> Members)
{
    public string? SquadronClass { get; init; }
    public FighterServiceSettings? Service { get; init; }
    public RechargeDefinition? MemberShieldRecharge { get; init; }
    public List<FighterMember> ReserveMembers { get; init; } = [];
    public NEngine.Core.Data.FighterTackleBinding? TackleReceiver { get; init; }
}
public sealed record FighterAbilitySettings(long BusyDurationUs,string? ExclusiveGroup=null)
{
    public int? MovementEffectId { get; init; }
}
public sealed record FighterState(FighterSettings Settings,List<FighterMember> Members,string Status="in_bay",long ChangedAtUs=0,string LastReason="INITIAL",string RuleVersion=FighterSystem.RuleVersion)
{
    public FighterServiceOrigin? ServiceRecallOrigin {get;init;}
    public Dictionary<string,int> ServiceStock { get; init; } = [];
    public List<string> ReserveMemberIds { get; init; } = [];
    public int LivingMembers=>Members.Count(m=>!m.Defense.Destroyed);
    public double Hitpoints=>Members.Sum(m=>m.Defense.TotalHitpoints);
}
public sealed record FighterTransition(string SquadronId,string OwnerId,string Previous,string Current,string Reason);
public sealed record FighterActivation(long TimeUs,long Sequence,string SquadronId,string AbilityId,List<string> Members,double PerMemberDamage,long BusyUntilUs)
{
    public EnergyPayload? NativeEnergy { get; init; }
    public NativeFighterWeaponSample? NativeWeapon { get; init; }
    public Vec3? BombAimPoint { get; init; }
}
public sealed record FighterMemberHit(string MemberId,LayeredDamageResult Damage);
public sealed record FighterDamage(long TimeUs,long Sequence,string SquadronId,DamageVector Incoming,List<TypedDamageContribution> Contributions,
    List<string> EffectIds,List<FighterMemberHit> Hits,DamageVector OverkillRaw);
public sealed record FighterShot(string MemberId,TurretShot Shot);

/// <summary>Synthetic squadron model: one spatial target, ordered member layers, raw overflow between members.</summary>
public static class FighterSystem
{
    public const string RuleVersion="ordered-member-squadron-v14";
    public static FighterState Create(FighterSettings settings)=>new(Wire.Clone(settings),settings.Members.Select(m=>Wire.Clone(m) with{
        ShieldRecharge=settings.MemberShieldRecharge is {} r?ResourceSystem.Create(r,m.Defense.Layers[0].Hitpoints):null}).ToList())
        {ServiceStock=settings.Service?.Rearm?.ToDictionary(p=>p.Key,p=>p.Value?.Reserve??0)??[],ReserveMemberIds=settings.ReserveMembers.Select(m=>m.Id).ToList()};
    public static bool InSpace(ShipState s)=>s.Fighter is null||s.Fighter.Status is "deployed" or "returning" or "abandoned";
    public static bool HiddenInBay(ShipState s)=>s.Fighter?.Status is "in_bay" or "servicing"||s.Fighter is{Status:"destroyed",LastReason:"CARRIER_LOST_IN_BAY"};
    static bool Positive(double n)=>double.IsFinite(n)&&n>0&&n<=1e9;
    public static void ValidateSettings(FighterSettings f)
    {
        if(f.SquadronClass is not (null or "light" or "support" or "heavy"))
            throw new EngineException("FIGHTER_CLASS","Expected light, support or heavy squadron class.");
        if(string.IsNullOrWhiteSpace(f.OwnerId)||!Positive(f.VolumePerMemberCubicMeters)||f.Members is null||f.Members.Count is <1 or >12
            ||f.Members.Any(m=>m is null||string.IsNullOrWhiteSpace(m.Id)||m.Id.Length>80||m.Defense is null)
            ||f.Members.Select(m=>m.Id).Distinct().Count()!=f.Members.Count)
            throw new EngineException("FIGHTER_DEFINITION","Explicit owner, volume and 1..12 uniquely named members required.");
        foreach(var member in f.Members){
            LayeredDamage.Validate(member.Defense);
            if(member.ShieldRecharge is not null)throw new EngineException("FIGHTER_DEFINITION","Initial members cannot supply runtime recharge anchors.");
            if(f.MemberShieldRecharge is {} recharge){
                RechargeTimingSystem.ValidateCapacity(recharge.Capacity);RechargeTimingSystem.ValidateSeconds(recharge.RechargeSeconds);
                if(recharge.Capacity!=member.Defense.Layers[0].Capacity)throw new EngineException("FIGHTER_DEFINITION","Member shield capacity differs from recharge definition.");
            }
            if(member.Defense.Destroyed||member.Defense.TotalHitpoints>1e9||Wire.Hash(member.Defense)!=Wire.Hash(f.Members[0].Defense))
                throw new EngineException("FIGHTER_DEFINITION","Initial members must be alive and use identical bounded defense definitions.");
        }
        FighterReplacementSystem.ValidateSettings(f);
    }
    public static void ValidateDefinitions(WorldState world)
    {
        foreach(var s in world.Ships){
            if(s.FighterBay is {} bay){
                if(bay.ClassLimits is {} limits&&new[]{limits.Light,limits.Support,limits.Heavy}.Any(n=>n is <0 or >12))
                    throw new EngineException("FIGHTER_CLASS_LIMIT","Class limits must be integers from zero to twelve.");
                if(s.Drone is not null||s.Fighter is not null||!Positive(bay.CapacityCubicMeters)||bay.MaximumSquadrons is <1 or >12
                    ||!Positive(bay.ControlRangeMeters)||!Positive(bay.DockRangeMeters)||!Positive(bay.DockRelativeSpeedMetersPerSecond))
                    throw new EngineException("FIGHTER_BAY","Explicit bounded carrier bay and docking parameters required.");
                if(FighterBayAccounting.Read(world.Ships,s.Id).RegisteredVolumeCubicMeters>bay.CapacityCubicMeters)
                    throw new EngineException("FIGHTER_BAY_CAPACITY","Initial reserved squadron volume exceeds fighter bay capacity.");
            }
            if(s.Fighter is {} f){
                ValidateSettings(f.Settings);FighterTackle.ValidateDefinition(world,s);var owner=world.Ships.FirstOrDefault(x=>x.Id==f.Settings.OwnerId);
                if(owner?.FighterBay is null||owner.Id==s.Id||owner.Team!=s.Team||owner.Fighter is not null||owner.Drone is not null
                    ||s.Drone is not null||s.DroneBay is not null||s.Defense is not null||s.SignatureRadiusMeters is null||s.ShieldRecharge is not null||s.Modes.Count!=0)
                    throw new EngineException("FIGHTER_DEFINITION","Squadron requires a same-team carrier, signature, independent member defenses and member-only recharge; modes are unsupported.");
                if((owner.FighterBay.ClassLimits is null)!=(f.Settings.SquadronClass is null))
                    throw new EngineException("FIGHTER_CLASS","Classified carriers require classified squadrons; synthetic unclassified carriers require unclassified squadrons.");
            }
            foreach(var a in s.Abilities){
                NativeFighterInterception.ValidateDefinition(world,s,a);NativeFighterSupportControl.ValidateDefinition(world,s,a);NativeFighterEcm.ValidateDefinition(world,s,a);
                if(s.Fighter is not null&&a.Mechanism=="energy"&&!NativeFighterNeutralization.Is(world,s,a))throw new EngineException("FIGHTER_ENERGY_POLICY","Only sourced native neutralization is admitted for fighter energy.");
                FighterMwd.ValidateAbility(s,a);
                if(s.Fighter is not null&&a.Bomb?.Body is {} body&&(body.NeutralizationGj is not null||body.LockbreakerStrengths is not null))
                    throw new EngineException("FIGHTER_BOMB_PAYLOAD","Authored fighter bomb experiments currently support damage payloads only.");
                if((s.Fighter is null)!=(a.FighterAbility is null))throw new EngineException("FIGHTER_ABILITY","Every fighter ability requires an explicit policy, and ordinary entities cannot carry one.");
                if(a.FighterAbility is {} p&&(p.BusyDurationUs<0||p.BusyDurationUs>a.CycleUs||p.ExclusiveGroup is not null&&(string.IsNullOrWhiteSpace(p.ExclusiveGroup)||p.ExclusiveGroup.Length>80)
                    ||a.Mechanism is not ("direct" or "missile" or "bomb" or "fighterAttack" or "effect" or "selfEffect" or "fighterJump" or "energy")||a.SpoolSettings is not null))
                    throw new EngineException("FIGHTER_ABILITY","Supported squadron abilities include fighterAttack, authored direct/missile/bomb, and effects with bounded busy windows; charges/cooldowns are per squadron.");
            }
            FighterServiceSystem.ValidateDefinition(s);
        }
    }
    static void Idle(ShipState s)
    {
        s.PointGuidance=null;s.Navigation=null;s.CommandedVelocity=Vec3.Zero;s.Locks.Clear();s.CompletedLocks.Clear();s.LockProgress.Clear();s.LockTimings.Clear();
        foreach(var a in s.Abilities){a.Active=false;Spooling.Reset(a);}
    }
    internal static FighterTransition Change(ShipState s,string next,long time,string reason)
    {
        var f=s.Fighter!;s.Fighter=f with{Status=next,ChangedAtUs=time,LastReason=reason,ServiceRecallOrigin=next=="returning"?f.ServiceRecallOrigin:null};return new(s.Id,f.Settings.OwnerId,f.Status,next,reason);
    }
    internal static FighterTransition CarrierDeparted(ShipState s,long now)
    {
        if(s.Fighter?.Status is not ("deployed" or "returning"))
            throw new EngineException("FIGHTER_NOT_DEPLOYED","Only deployed or returning squadrons can be abandoned by carrier departure.");
        Idle(s);return Change(s,"abandoned",now,"CARRIER_DEPARTED");
    }
    public static string? ControlFailure(WorldState w,ShipState s)
    {
        if(s.Fighter is not {} f)return null;
        if(!DroneSystem.InSpace(s))return "FIGHTER_NOT_DEPLOYED";
        if(f.Status=="returning")return "FIGHTER_RETURNING";
        var owner=w.Ships.Single(x=>x.Id==f.Settings.OwnerId);
        if(!DroneSystem.InSpace(owner)||f.Status=="abandoned")return "FIGHTER_UNCONTROLLED";
        return (owner.Position-s.Position).Length()>owner.FighterBay!.ControlRangeMeters?"FIGHTER_CONTROL_RANGE":null;
    }
    public static string? Command(WorldState w,ShipState owner,string? id,bool recall,out FighterTransition? change)
    {
        change=null;var s=w.Ships.FirstOrDefault(x=>x.Id==id);
        if(owner.FighterBay is null||s?.Fighter?.Settings.OwnerId!=owner.Id)return "FIGHTER_NOT_OWNED";
        if(s.Destroyed)return "FIGHTER_DESTROYED";
        if(s.Fighter.Status=="servicing")return "FIGHTER_SERVICE_IN_PROGRESS";
        if(recall){
            if(s.Fighter.Status=="returning")return null;
            if(s.Fighter.Status!="deployed")return "FIGHTER_NOT_DEPLOYED";
            Idle(s);s.Navigation=new(new("approach",owner.Id,0,1),w.TimeUs);change=Change(s,"returning",w.TimeUs,"RECALL");return null;
        }
        if(s.Fighter.Status!="in_bay")return "FIGHTER_ALREADY_DEPLOYED";
        if(SlotFailure(w,owner,s) is string slotFailure)return slotFailure;
        s.Position=owner.Position;s.Velocity=owner.Velocity;s.CommandedVelocity=owner.Velocity;
        if(s.InertiaSeconds is not null)s.Motion=new(w.TimeUs,s.Position,s.Velocity,s.CommandedVelocity,ResponseSeconds:s.Capabilities?.InertiaSeconds??s.InertiaSeconds);
        change=Change(s,"deployed",w.TimeUs,"LAUNCH");return null;
    }
    internal static string? SlotFailure(WorldState world,ShipState owner,ShipState squadron)
    {
        var usage=FighterBayAccounting.Read(world.Ships,owner.Id,squadron.Id);
        if(usage.OccupiedSlots>=owner.FighterBay!.MaximumSquadrons)return "FIGHTER_ACTIVE_LIMIT";
        if(owner.FighterBay.ClassLimits is {} limits&&usage.OccupiedClasses.For(squadron.Fighter!.Settings.SquadronClass!)
            >=limits.For(squadron.Fighter!.Settings.SquadronClass!))return "FIGHTER_CLASS_LIMIT";
        return null;
    }
    public static List<FighterTransition> Reconcile(WorldState w)
    {
        var changes=new List<FighterTransition>();
        foreach(var s in w.Ships.Where(x=>x.Fighter is not null).OrderBy(x=>x.Id,StringComparer.Ordinal)){
            var f=s.Fighter!;var owner=w.Ships.Single(x=>x.Id==f.Settings.OwnerId);
            if(owner.Destroyed||s.Destroyed)FighterServiceSystem.Finish(w,s,true,owner.Destroyed?"CARRIER_DESTROYED":"SQUADRON_DESTROYED");
            if(s.Destroyed){if(f.Status!="destroyed"){Idle(s);changes.Add(Change(s,"destroyed",w.TimeUs,"DAMAGE"));}continue;}
            if(owner.Destroyed&&f.Status is "in_bay" or "deployed" or "returning" or "servicing"){
                Idle(s);
                if(f.Status is "in_bay" or "servicing"){
                    s.Fighter=f with{Members=f.Members.Select(m=>m with{Defense=m.Defense with{Layers=m.Defense.Layers.Select(l=>l with{Hitpoints=0}).ToList()}}).ToList()};
                    s.Hitpoints=0;s.Destroyed=true;MotionSystem.Stop(s,w.TimeUs);ResourceSystem.Stop(s,w.TimeUs);
                    changes.Add(Change(s,"destroyed",w.TimeUs,"CARRIER_LOST_IN_BAY"));
                }else changes.Add(Change(s,"abandoned",w.TimeUs,"CARRIER_DESTROYED"));
                continue;
            }
            if(f.Status=="returning"&&DroneSystem.InSpace(owner)&&(s.Position-owner.Position).Length()<=owner.FighterBay!.DockRangeMeters
                &&(s.Velocity-owner.Velocity).Length()<=owner.FighterBay.DockRelativeSpeedMetersPerSecond){
                if(f.Settings.Service is not null&&FighterServiceSystem.Start(w,s) is string failure)throw new EngineException(failure,"Cannot start configured docking service.");
                Idle(s);changes.Add(Change(s,f.Settings.Service is null?"in_bay":"servicing",w.TimeUs,"DOCKED"));
            }
            if(s.Fighter!.Status=="servicing"&&FighterServiceSystem.Finish(w,s,false))changes.Add(Change(s,"in_bay",w.TimeUs,"SERVICE_COMPLETED"));
            if(s.Fighter!.Status is "in_bay" or "servicing"){Idle(s);s.Position=owner.Position;MotionSystem.Stop(s,w.TimeUs);}
        }
        return changes;
    }
    public static string? ActivationFailure(WorldState w,ShipState s,AbilityState a)
    {
        if(s.Fighter is null)return null;
        if(ControlFailure(w,s) is string failure)return failure;
        var group=a.FighterAbility!.ExclusiveGroup;
        return group is not null&&w.FighterActivations.Any(x=>x.SquadronId==s.Id&&FighterMwd.BusyUntil(w,x)>w.TimeUs
            &&s.Abilities.Single(b=>b.Id==x.AbilityId).FighterAbility!.ExclusiveGroup==group)?"FIGHTER_ABILITY_BUSY":null;
    }
    public static FighterActivation Sample(WorldState w,ShipState s,AbilityState a,long sequence)
    {
        var record=new FighterActivation(w.TimeUs,sequence,s.Id,a.Id,s.Fighter!.Members.Where(m=>!m.Defense.Destroyed).Select(m=>m.Id).ToList(),
            NativeFighterDamage.Sample(s,a),checked(w.TimeUs+a.FighterAbility!.BusyDurationUs)){BombAimPoint=a.BombAimPoint,NativeEnergy=NativeFighterNeutralization.Sample(w,s,s.Abilities.Single(x=>x.Id==a.Id)),
                NativeWeapon=w.NativeFighters.TryGetValue(s.Id,out var native)&&NativeFighterDamage.SamplesWeapons(native.Experiment.CarrierUpdates)&&a.FighterAttack is not null?
                    new(NativeFighterDamage.Sample(s,a),s.Capabilities!.Abilities[a.Id].CycleUs,s.Capabilities.Abilities[a.Id].Range,s.Capabilities.Abilities[a.Id].FighterAttack!):null};w.FighterActivations.Add(record);return record;
    }
    public static ActivationPlan Activate(ActivationContext c)
    {
        if(c.Ability.Mechanism=="fighterAttack")return FighterAttackMath.Activate(c);
        if(!Mechanisms.IsDamage(c.Ability.Mechanism))return Mechanisms.Registry[c.Ability.Mechanism].Activate(c);
        var result=new ActivationPlan();var members=c.Source.Fighter!.Members.Where(m=>!m.Defense.Destroyed).ToArray();
        foreach(var member in members){
            // Damage is explicitly per member; do not divide the rounded aggregate back into a payload.
            var plan=Mechanisms.Registry[c.Ability.Mechanism].Activate(c with{Ability=c.Ability with{Damage=c.Source.Abilities.Single(a=>a.Id==c.Ability.Id).Damage},EmitterId=member.Id});
            result.Damage.AddRange(plan.Damage);result.Missiles.AddRange(plan.Missiles);result.Bombs.AddRange(plan.Bombs);
            if(plan.Turret is not null)result.FighterShots.Add(new(member.Id,plan.Turret));
        }
        return result;
    }
    static (List<FighterMember> Members,List<FighterMemberHit> Hits,DamageVector Overkill) ApplyMembers(List<FighterMember> members,DamageVector incoming,IReadOnlyDictionary<string,DamageVector> resonances,long timeUs)
    {
        var output=members.Select(Wire.Clone).ToList();var hits=new List<FighterMemberHit>();var remaining=incoming;
        for(var i=0;i<output.Count&&remaining.Total>0;i++){
            var m=output[i];if(m.Defense.Destroyed)continue;
            var effective=m.Defense with{Layers=m.Defense.Layers.Select(l=>l with{Resonances=resonances[l.Name]}).ToList()};
            var applied=LayeredDamage.Apply(effective,remaining);remaining=applied.OverkillRaw;hits.Add(new(m.Id,applied));
            output[i]=m with{Defense=applied.Defense with{Layers=applied.Defense.Layers.Select((l,j)=>l with{Resonances=m.Defense.Layers[j].Resonances}).ToList()}};
            output[i]=FighterShieldSystem.Changed(output[i],m.Defense.Layers[0].Hitpoints,timeUs);
        }
        return(output,hits,remaining);
    }
    public static FighterDamage Damage(WorldState w,ShipState target,DamageVector incoming,List<TypedDamageContribution> contributions,long sequence)
    {
        var result=ApplyMembers(target.Fighter!.Members,incoming,target.Capabilities!.DefenseResonances,w.TimeUs);
        target.Fighter=target.Fighter with{Members=result.Members};target.Hitpoints=target.Fighter.Hitpoints;
        var record=new FighterDamage(w.TimeUs,sequence,target.Id,incoming,contributions,
            target.Capabilities.Contributions.Where(e=>EffectSystem.DefenseAttribute(e.Channel) is not null).Select(e=>e.EffectId).ToList(),result.Hits,result.Overkill);
        w.FighterDamageHistory.Add(record);return record;
    }
    public static void Validate(WorldState w,WorldState initial)
    {
        ValidateDefinitions(w);
        FighterServiceSystem.Validate(w,initial);
        FighterShieldSystem.ValidateHistory(w);
        NativeFighterEvasion.ValidateHistory(w);NativeFighterInterception.ValidateHistory(w);NativeFighterSupportControl.ValidateHistory(w);NativeFighterEcm.ValidateHistory(w);
        if(w.FighterActivations.Count>50000||w.FighterDamageHistory.Count>50000
            ||w.FighterActivations.Select(x=>x.Sequence).Distinct().Count()!=w.FighterActivations.Count||w.FighterDamageHistory.Select(x=>x.Sequence).Distinct().Count()!=w.FighterDamageHistory.Count)
            throw new EngineException("CHECKPOINT_FIGHTER","Invalid fighter history budget or identities.");
        foreach(var s in w.Ships){
            var original=initial.Ships.FirstOrDefault(x=>x.Id==s.Id);
            if(original is null||s.FighterBay!=original.FighterBay||Wire.Hash(s.Fighter?.Settings)!=Wire.Hash(original.Fighter?.Settings))
                throw new EngineException("CHECKPOINT_FIGHTER","Fighter definitions changed.");
            if(s.Fighter is not {} f)continue;
            var owner=w.Ships.Single(x=>x.Id==f.Settings.OwnerId);var members=original.Fighter!.Members;
            var history=w.FighterDamageHistory.Where(x=>x.SquadronId==s.Id).OrderBy(x=>x.Sequence).ToArray();
            var livingTimeline=new List<(long Sequence,List<string> Members)>{(0,members.Where(m=>!m.Defense.Destroyed).Select(m=>m.Id).ToList())};
            long priorTime=-1;long priorSequence=0;
            foreach(var step in FighterServiceSystem.History(w,s.Id,history)){
                if(step.Sequence<=priorSequence||step.TimeUs<priorTime)throw new EngineException("CHECKPOINT_FIGHTER","Member history event order differs from time.");
                priorTime=step.TimeUs;priorSequence=step.Sequence;
                members=FighterShieldSystem.Materialize(members,step.TimeUs);
                if(step.Shield is not null){members=FighterShieldSystem.ValidateChange(w,s,members,step.Shield);continue;}
                if(step.Service is not null){members=FighterServiceSystem.ValidateMembers(s,members,step.Service,step.Complete);
                    if(step.Complete)livingTimeline.Add((step.Sequence,members.Where(m=>!m.Defense.Destroyed).Select(m=>m.Id).ToList()));continue;}
                var hit=step.Damage!;
                if(hit.TimeUs<0||hit.TimeUs<priorTime||hit.TimeUs>w.TimeUs||hit.Sequence<=0||hit.Sequence>w.EventSequence||hit.Incoming is null||hit.Hits is null||hit.Contributions is null||hit.EffectIds is null)
                    throw new EngineException("CHECKPOINT_FIGHTER","Invalid member damage history.");
                priorTime=hit.TimeUs;hit.Incoming.Validate();
                var sum=DamageVector.Zero;foreach(var c in hit.Contributions){
                    if(!w.Ships.Any(s=>s.Id==c.SourceId)||!long.TryParse(c.CauseId,out var cause)||cause<=0||cause>=hit.Sequence)
                        throw new EngineException("CHECKPOINT_FIGHTER","Member damage source or cause is invalid.");
                    c.Damage.Validate();sum+=c.Damage;
                }
                if(Wire.Hash(sum)!=Wire.Hash(hit.Incoming))throw new EngineException("CHECKPOINT_FIGHTER","Damage contributions differ from member input.");
                var effects=w.Effects.Where(e=>e.TargetId==s.Id&&EffectSystem.DefenseAttribute(e.Channel) is not null&&e.StartEventSequence<hit.Sequence
                    &&(e.EndEventSequence is null||e.EndEventSequence>hit.Sequence)).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
                if(!hit.EffectIds.SequenceEqual(effects.Select(e=>e.Id)))throw new EngineException("CHECKPOINT_FIGHTER","Member defense effects differ from history.");
                var view=EffectSystem.Query(w with{Effects=effects.Select(e=>e with{Status="active"}).ToList()},s.Id);
                var expected=ApplyMembers(members,hit.Incoming,view.DefenseResonances,hit.TimeUs);
                if(Wire.Hash(expected.Hits)!=Wire.Hash(hit.Hits)||expected.Overkill!=hit.OverkillRaw)throw new EngineException("CHECKPOINT_FIGHTER","Member damage does not reproduce.");
                members=expected.Members;
                livingTimeline.Add((step.Sequence,members.Where(m=>!m.Defense.Destroyed).Select(m=>m.Id).ToList()));
            }
            if(f.LastReason=="CARRIER_LOST_IN_BAY"&&owner.Destroyed)members=FighterShieldSystem.Materialize(members,f.ChangedAtUs).Select(m=>FighterShieldSystem.Changed(m with{Defense=m.Defense with{Layers=m.Defense.Layers.Select(l=>l with{Hitpoints=0}).ToList()}},m.Defense.Layers[0].Hitpoints,f.ChangedAtUs)).ToList();
            members=FighterShieldSystem.Materialize(members,w.TimeUs);
            FighterShieldSystem.ValidateCurrent(w,s);
            if(f.RuleVersion!=RuleVersion||Wire.Hash(members)!=Wire.Hash(f.Members)||s.Hitpoints!=f.Hitpoints||s.Destroyed!=(f.LivingMembers==0)
                ||f.ChangedAtUs<0||f.ChangedAtUs>w.TimeUs||s.Destroyed!=(f.Status=="destroyed")
                ||owner.Destroyed&&f.Status is "in_bay" or "deployed" or "returning" or "servicing")
                throw new EngineException("CHECKPOINT_FIGHTER","Member state differs from lifecycle or damage history.");
            var reason=f.Status switch{"in_bay"=>f.LastReason is "INITIAL" or "DOCKED" or "SERVICE_COMPLETED","servicing"=>f.LastReason is "DOCKED" or "SERVICE_REQUESTED","deployed"=>f.LastReason=="LAUNCH","returning"=>f.LastReason=="RECALL",
                "abandoned"=>f.LastReason=="CARRIER_DESTROYED"&&owner.Destroyed
                    ||f.LastReason=="CARRIER_DEPARTED"&&CarriedEntities.AbandonedByDeparture(w,s,owner,f.ChangedAtUs),
                "destroyed"=>f.LastReason=="DAMAGE"||f.LastReason=="CARRIER_LOST_IN_BAY"&&owner.Destroyed,_=>false};
            if(!reason||f.LastReason=="INITIAL"&&f.ChangedAtUs!=0
                ||f.Status is "in_bay" or "servicing"&&(s.Position!=owner.Position||s.Velocity!=Vec3.Zero||s.Navigation is not null||s.CommandedVelocity!=Vec3.Zero||s.Locks.Count>0||s.Abilities.Any(a=>a.Active||a.Reload.DueAtUs is not null))
                ||f.Status=="returning"&&(s.Navigation?.Status!="active"||s.Navigation.Request!=new NavigationRequest("approach",owner.Id,0,1)||s.Abilities.Any(a=>a.Active))
                ||f.Status=="abandoned"&&(s.Navigation is not null||s.CommandedVelocity!=Vec3.Zero||s.Abilities.Any(a=>a.Active)))
                throw new EngineException("CHECKPOINT_FIGHTER","Invalid squadron deployment state.");
            foreach(var a in s.Abilities){
                var samples=w.FighterActivations.Where(x=>x.SquadronId==s.Id&&x.AbilityId==a.Id).OrderBy(x=>x.Sequence).ToArray();
                if(samples.LongLength!=a.Activations)throw new EngineException("CHECKPOINT_FIGHTER","Ability activation receipts missing.");
                FighterActivation? previous=null;
                foreach(var sample in samples){
                    var liveWeapon=w.NativeFighters.TryGetValue(s.Id,out var native)&&NativeFighterDamage.SamplesWeapons(native.Experiment.CarrierUpdates)&&a.FighterAttack is not null;
                    var expectedWeapon=NativeFighterDamage.AtWeapon(w,s,a,sample.Sequence);
                    if(Wire.Hash(sample.NativeWeapon)!=Wire.Hash(liveWeapon?expectedWeapon:null))throw new EngineException("CHECKPOINT_FIGHTER_WEAPON","Fighter weapon snapshot differs from carrier history.");
                    if(sample.BombAimPoint is {} aim){WorldFactory.CheckVector(aim);if(a.Bomb is null)throw new EngineException("CHECKPOINT_FIGHTER_BOMB","Non-bomb activation cannot retain an aim point.");}
                    if(sample.Members is null||Wire.Hash(sample.NativeEnergy)!=Wire.Hash(NativeFighterNeutralization.Sample(w,s,a,sample.Members.Count)))throw new EngineException("CHECKPOINT_FIGHTER_ENERGY","Energy sample differs from retained per-member parameters and historical members.");
                    var before=livingTimeline.LastOrDefault(x=>x.Sequence<sample.Sequence).Members??[];
                    if(sample.TimeUs<0||sample.TimeUs>w.TimeUs||sample.Sequence<=0||sample.Sequence>w.EventSequence||sample.Members is null||sample.Members.Count==0||!sample.Members.SequenceEqual(before)
                        ||sample.PerMemberDamage!=(expectedWeapon?.PerMemberDamage??a.Damage)||sample.BusyUntilUs!=sample.TimeUs+a.FighterAbility!.BusyDurationUs)
                        throw new EngineException("CHECKPOINT_FIGHTER","Activation member snapshot or busy window changed.");
                    if(history.Any(h=>h.TimeUs<sample.TimeUs&&h.Sequence>=sample.Sequence||h.TimeUs>sample.TimeUs&&h.Sequence<sample.Sequence))
                        throw new EngineException("CHECKPOINT_FIGHTER","Activation event position contradicts member damage time.");
                    if(previous is not null&&(sample.TimeUs<previous.TimeUs||sample.TimeUs<previous.TimeUs+(previous.NativeWeapon?.CycleUs??a.CycleUs)
                        &&(FighterMwd.IsMwd(a)||!w.Effects.Any(e=>e.SourceId==s.Id&&e.AbilityId==a.Id&&e.CauseId==previous.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)
                            &&e.EndReason=="PROPULSION_INHIBITED"&&e.EndedAtUs<=sample.TimeUs))))
                        throw new EngineException("CHECKPOINT_FIGHTER","Fighter activation violates its cooldown history.");
                    previous=sample;
                    var group=a.FighterAbility.ExclusiveGroup;
                    if(group is not null&&w.FighterActivations.Any(x=>x.SquadronId==s.Id&&x.Sequence<sample.Sequence&&FighterMwd.BusyUntil(w,x,sample.Sequence)>sample.TimeUs
                        &&s.Abilities.Single(b=>b.Id==x.AbilityId).FighterAbility!.ExclusiveGroup==group))
                        throw new EngineException("CHECKPOINT_FIGHTER","Exclusive fighter abilities overlap.");
                }
                if(previous?.NativeWeapon is {} paid&&a.ReadyAtUs!=previous.TimeUs+paid.CycleUs)
                    throw new EngineException("CHECKPOINT_FIGHTER_WEAPON","Paid fighter cycle differs from the last activation snapshot.");
            }
        }
        if(w.FighterActivations.Any(x=>!w.Ships.Any(s=>s.Id==x.SquadronId&&s.Fighter is not null&&s.Abilities.Any(a=>a.Id==x.AbilityId)))
            ||w.FighterDamageHistory.Any(x=>!w.Ships.Any(s=>s.Id==x.SquadronId&&s.Fighter is not null)))throw new EngineException("CHECKPOINT_FIGHTER","Orphan fighter history.");
        foreach(var owner in w.Ships.Where(s=>s.FighterBay is not null)){
            var occupied=w.Ships.Where(s=>s.Fighter?.Settings.OwnerId==owner.Id&&FighterServiceSystem.OccupiesSlot(s)).ToArray();
            if(occupied.Any(s=>SlotFailure(w,owner,s) is not null))
                throw new EngineException("CHECKPOINT_FIGHTER","Active squadron total or class budget exceeded.");
        }
        foreach(var m in w.Missiles){
            var s=w.Ships.FirstOrDefault(s=>s.Id==m.SourceId);if(s?.Fighter is null)continue;
            var sample=w.FighterActivations.FirstOrDefault(a=>a.SquadronId==s.Id&&a.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)==m.ActivationId&&a.AbilityId==m.AbilityId);
            if(sample is null||m.EmitterId is null||!sample.Members.Contains(m.EmitterId)||m.Damage!=sample.PerMemberDamage||m.Id!="missile-"+m.ActivationId+"-"+m.EmitterId||m.LaunchedAtUs!=sample.TimeUs)
                throw new EngineException("CHECKPOINT_FIGHTER","Fighter projectile differs from its member activation.");
        }
        foreach(var a in w.FighterActivations.Where(a=>w.Ships.Single(s=>s.Id==a.SquadronId).Abilities.Single(x=>x.Id==a.AbilityId).Mechanism=="missile"))
            if(w.Missiles.Count(m=>m.SourceId==a.SquadronId&&m.ActivationId==a.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture))!=a.Members.Count)
                throw new EngineException("CHECKPOINT_FIGHTER","Fighter volley is missing a member projectile.");
        foreach(var b in w.Bombs.Where(b=>w.Ships.Any(s=>s.Id==b.SourceId&&s.Fighter is not null))){
            var sample=w.FighterActivations.SingleOrDefault(a=>a.SquadronId==b.SourceId&&a.AbilityId==b.AbilityId&&a.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)==b.CauseId);
            if(sample is null||b.EmitterId is null||!sample.Members.Contains(b.EmitterId)||b.LaunchedAtUs!=sample.TimeUs||b.Damage!=sample.PerMemberDamage||b.AimPoint!=sample.BombAimPoint)
                throw new EngineException("CHECKPOINT_FIGHTER_BOMB","Bomb differs from its living-member activation snapshot.");
        }
        foreach(var a in w.FighterActivations.Where(a=>w.Ships.Single(s=>s.Id==a.SquadronId).Abilities.Single(x=>x.Id==a.AbilityId).Mechanism=="bomb")){
            var bombs=w.Bombs.Where(b=>b.SourceId==a.SquadronId&&b.AbilityId==a.AbilityId&&b.CauseId==a.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if(!bombs.Select(b=>b.EmitterId).Order(StringComparer.Ordinal).SequenceEqual(a.Members.Order(StringComparer.Ordinal)))
                throw new EngineException("CHECKPOINT_FIGHTER_BOMB","Bomb volley must contain exactly one projectile per activated living member.");
        }
    }
}
