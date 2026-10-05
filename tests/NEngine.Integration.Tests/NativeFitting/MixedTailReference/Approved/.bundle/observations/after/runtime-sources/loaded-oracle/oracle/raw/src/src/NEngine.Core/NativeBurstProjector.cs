using System.Globalization;

namespace NEngine.Core;

public sealed record NativeBurstProjectorParameters(long CycleUs,long WarningUs,long? EffectDurationUs,double RangeMeters,
    double RadiusMeters,double CapacitorCostGJ,int FuelTypeId,long FuelUnits,double? NeutralizationGJ,
    double? SignatureReferenceMeters,IReadOnlyList<EffectPayload> Effects);
public sealed record NativeBurstProjectorBinding(string Policy,int TypeId,int EffectId,NativeBurstProjectorParameters Parameters);
public sealed record NativeBurstProjectorEffectOrigin(string ShotId,long ResolveSequence);
public sealed record NativeBurstProjectorReceiverOutcome(string EntityId,Vec3 PositionMeters,double? SignatureMeters,
    double? RequestedEnergyGJ,string? Reason)
{
    public List<EffectRoll> Rolls {get;init;}=[];
    public EnergyOutcome? Energy {get;set;}
}
public sealed record NativeBurstProjectorShot(string Id,string SourceId,string AbilityId,long ActivationSequence,
    long ActivationOrdinal,long StartedAtUs,long ResolveAtUs,long CooldownUntilUs,long? ExpiresAtUs,
    Vec3 SourcePositionMeters,Vec3 Center,NativeBurstProjectorParameters Parameters,ModeResourcePayment Payment,
    ScriptExecutionOrigin Origin)
{
    public string Status {get;set;}="pending";
    public long StartSequence {get;set;}
    public long? ResolveSequence {get;set;}
    public long? EndSequence {get;set;}
    public long? EndedAtUs {get;set;}
    public string? Reason {get;set;}
    public List<string> Recipients {get;init;}=[];
    public List<NativeBurstProjectorReceiverOutcome> Outcomes {get;init;}=[];
}
public sealed record NativeBurstProjectorShotView(string Id,string Phase,long ActivationSequence,long StartedAtUs,
    long ResolveAtUs,long CooldownUntilUs,long? ExpiresAtUs,Vec3 Center,long? ResolveSequence,long? EndSequence,
    long? EndedAtUs,string? Reason,ScriptExecutionOrigin Origin,IReadOnlyList<string> OwnRecipientIds);
public sealed record NativeBurstProjectorView(string SourceId,string AbilityId,string Policy,ScriptSupport Support,
    ScriptAvailability ActivationAvailability,NativeBurstProjectorParameters Parameters,long ReadyAtUs,
    int OmittedShots,IReadOnlyList<NativeBurstProjectorShotView> Shots);

public static partial class NativeBurstProjector
{
    public const string EnergyScope="delayed_burst_projector_energy_phase";
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok,string code="CHECKPOINT_BURST_PROJECTOR")
    {
        if(!ok)throw new EngineException(code,"Source-bound paid delayed projector history is required.");
    }
    public static NativeBurstProjectorParameters Sample(WorldState world,ShipState ship,AbilityState ability)
    {
        var native=world.FittingGraphs[ship.Id];var stats=ship.Capabilities!.Abilities[ability.Id];
        return Parameters(ability.Id,native.BurstProjectors[ability.Id].EffectId,ship.Capabilities.NativeGraphTraces!)
            with{CycleUs=stats.CycleUs,RangeMeters=stats.Range,CapacitorCostGJ=stats.CapacitorCost};
    }
    public static string? ActivationFailure(WorldState world,ShipState ship,AbilityState ability)
    {
        if(!Is(world,ship,ability))return "BURST_PROJECTOR_NATIVE_BINDING";
        if(!DroneSystem.InSpace(ship))return "SOURCE_NOT_IN_SPACE";
        if(NativeCloaking.Hidden(ship))return "SOURCE_CLOAKED";
        if(ModuleThermal.IsBurned(ship,ability.Id))return "MODULE_BURNED_OUT";
        if(world.TimeUs<ability.ReadyAtUs||world.BurstProjectorShots.Any(s=>s.SourceId==ship.Id&&s.AbilityId==ability.Id&&s.Status=="pending"))return "BURST_PROJECTOR_COOLDOWN";
        if(world.BurstProjectorShots.Count>=10000)return "BURST_PROJECTOR_HISTORY_BUDGET";
        if(!BattleFuelAccounts.Shared(world,ship.Id))return "BURST_PROJECTOR_SHARED_FUEL_REQUIRED";
        return null;
    }
    public static string? CommandFailure(WorldState world,ShipState ship,AbilityState ability,Intent command)
    {
        if(command.TargetId is not null||command.AimPoint is null||command.EndAimPoint is not null||EntityCommandPolicy.ExtraMovement(command))return "BURST_PROJECTOR_POINT_COMMAND_REQUIRED";
        try{WorldFactory.CheckVector(command.AimPoint);}catch(EngineException){return "BURST_PROJECTOR_POINT_INVALID";}
        if(ActivationFailure(world,ship,ability) is {} failure)return failure;
        return (command.AimPoint-ship.Position).Length()>ship.Capabilities!.Abilities[ability.Id].Range?"BURST_PROJECTOR_POINT_OUT_OF_RANGE":null;
    }
    public static bool Exists(NativeBurstProjectorShot shot,long time,long sequence)=>shot.Parameters.EffectDurationUs is not null
        &&shot.Status is "resolved" or "completed"&&shot.ResolveAtUs<=time&&time<shot.ExpiresAtUs
        &&shot.ResolveSequence<sequence&&(shot.EndSequence is null||shot.EndSequence>=sequence);
    public static IReadOnlyList<string> Covering(WorldState world,Vec3 position,long time,long sequence)=>world.BurstProjectorShots
        .Where(s=>world.FittingGraphs[s.SourceId].BurstProjectors[s.AbilityId].EffectId==6482&&Exists(s,time,sequence)
            &&(position-s.Center).Length()<=s.Parameters.RadiusMeters).Select(s=>s.Id).Order(StringComparer.Ordinal).ToArray();
    public static IReadOnlyList<NativeBurstProjectorView> Observe(WorldState world,string team)
    {
        var own=world.Ships.Where(s=>s.Team==team).Select(s=>s.Id).ToHashSet(StringComparer.Ordinal);
        return world.Ships.Where(s=>s.Team==team).OrderBy(s=>s.Id,StringComparer.Ordinal).SelectMany(ship=>ship.Abilities
            .Where(a=>Is(world,ship,a)).OrderBy(a=>a.Id,StringComparer.Ordinal).Select(a=>{
                var all=world.BurstProjectorShots.Where(s=>s.SourceId==ship.Id&&s.AbilityId==a.Id).OrderBy(s=>s.ActivationSequence).ToArray();
                var failure=ActivationFailure(world,ship,a);
                var rows=all.TakeLast(16).Select(s=>new NativeBurstProjectorShotView(s.Id,s.Status,s.ActivationSequence,s.StartedAtUs,
                    s.ResolveAtUs,s.CooldownUntilUs,s.ExpiresAtUs,s.Center with{},s.ResolveSequence,s.EndSequence,s.EndedAtUs,s.Reason,
                    Wire.Clone(s.Origin),s.Recipients.Where(own.Contains).ToArray())).ToArray();
                return new NativeBurstProjectorView(ship.Id,a.Id,Policy,ScriptSupport.supported,
                    new(failure is null?ScriptAvailabilityState.unknown:ScriptAvailabilityState.blocked,failure??"POINT_AND_PHYSICAL_PAYMENT_REQUIRED"),
                    Wire.Clone(Sample(world,ship,a)),a.ReadyAtUs,all.Length-rows.Length,rows);
            })).ToArray();
    }
    public static EffectPayload? Payload(WorldState world,EffectState effect)=>effect.BurstProjector is {} origin
        ?world.BurstProjectorShots.SingleOrDefault(s=>s.Id==origin.ShotId)?.Parameters.Effects.SingleOrDefault(p=>p.RuleId==effect.RuleId&&p.Channel==effect.Channel):null;
    public static void ValidateShape(WorldState world)
    {
        Need(world.BurstProjectorShots is not null&&world.BurstProjectorShots.Count<=10000);
        foreach(var s in world.BurstProjectorShots){
            Need(s is not null&&s.Parameters is not null&&s.Parameters.Effects is not null&&s.Parameters.Effects.All(p=>p is not null)
                &&s.Payment is not null&&s.Origin is not null&&s.SourcePositionMeters is not null&&s.Center is not null
                &&s.Recipients is not null&&s.Outcomes is not null&&s.Outcomes.All(r=>r is not null&&r.PositionMeters is not null&&r.Rolls is not null&&r.Rolls.All(r=>r is not null)));
            WorldFactory.CheckVector(s.SourcePositionMeters);WorldFactory.CheckVector(s.Center);
        }
    }
    public static void ValidateHistory(WorldState world)
    {
        ValidateShape(world);Need(world.BurstProjectorShots.Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()==world.BurstProjectorShots.Count);
        foreach(var ship in world.Ships)foreach(var ability in ship.Abilities.Where(a=>Is(world,ship,a))){
            var rows=world.BurstProjectorShots.Where(s=>s.SourceId==ship.Id&&s.AbilityId==ability.Id).OrderBy(s=>s.ActivationSequence).ToArray();
            Need(rows.LongLength==ability.Activations&&rows.Select((s,i)=>s.ActivationOrdinal==i+1).All(v=>v)&&!ability.Active&&ability.Retry is null);
            foreach(var s in rows){
                var p=s.Parameters;
                Need(s.Id=="burst-projector:"+s.ActivationSequence&&s.ActivationSequence>0&&s.ActivationSequence<s.StartSequence&&s.StartSequence<=world.EventSequence
                    &&s.StartedAtUs>=0&&s.StartedAtUs<=world.TimeUs&&s.ResolveAtUs==checked(s.StartedAtUs+p.WarningUs)
                    &&s.CooldownUntilUs==checked(s.StartedAtUs+p.CycleUs)&&s.ExpiresAtUs==(p.EffectDurationUs is long duration?checked(s.ResolveAtUs+duration):(long?)null)
                    &&s.Origin==world.ScriptExecutionOrigins.GetValueOrDefault(s.ActivationSequence)
                    &&s.Payment.CapacitorBefore-s.Payment.CapacitorAfter==p.CapacitorCostGJ&&s.Payment.ChargedFuelUnits==p.FuelUnits
                    &&s.Recipients.SequenceEqual(s.Recipients.Order(StringComparer.Ordinal))&&s.Recipients.Distinct(StringComparer.Ordinal).Count()==s.Recipients.Count
                    &&s.Outcomes.Select(r=>r.EntityId).SequenceEqual(s.Recipients)
                    &&s.Status is "pending" or "resolved" or "completed" or "cancelled");
                if(s.Status=="pending")Need(s.ResolveSequence is null&&s.EndSequence is null&&s.EndedAtUs is null&&s.Reason is null&&s.Recipients.Count==0&&world.TimeUs<s.ResolveAtUs);
                if(s.Status=="resolved")Need(s.ResolveSequence>s.StartSequence&&s.ResolveSequence<=world.EventSequence&&s.EndSequence is null&&s.EndedAtUs is null&&s.Reason is null&&world.TimeUs<s.ExpiresAtUs);
                if(s.Status is "completed" or "cancelled")Need(s.EndSequence>s.StartSequence&&s.EndSequence<=world.EventSequence&&s.EndedAtUs>=s.StartedAtUs&&s.EndedAtUs<=world.TimeUs&&s.Reason is not null);
                if(s.Status=="cancelled")Need(s.ResolveSequence is null&&s.Recipients.Count==0&&s.Reason is "SOURCE_UNAVAILABLE" or "MODULE_BURNED_OUT");
                if(s.Status=="completed")Need(s.ResolveSequence>s.StartSequence&&s.EndSequence>s.ResolveSequence&&s.EndedAtUs==(s.ExpiresAtUs??s.ResolveAtUs)&&s.Reason==(s.ExpiresAtUs is null?"DELIVERED":"EXPIRED"));
            }
        }
        Need(world.BurstProjectorShots.All(s=>world.Ships.Any(ship=>ship.Id==s.SourceId&&ship.Abilities.Any(a=>a.Id==s.AbilityId&&Is(world,ship,a)))));
    }
    public static void ValidateEffect(WorldState world,EffectState effect,EffectPayload payload)
    {
        var origin=effect.BurstProjector!;var shot=world.BurstProjectorShots.SingleOrDefault(s=>s.Id==origin.ShotId);
        Need(shot is not null&&shot.ResolveSequence==origin.ResolveSequence&&shot.Recipients.Contains(effect.TargetId)
            &&shot.Outcomes.Single(r=>r.EntityId==effect.TargetId).Rolls.Any(r=>r.EffectId==effect.Id&&r.Applied)
            &&effect.SourceId==shot.SourceId&&effect.AbilityId==shot.AbilityId&&effect.CauseId==shot.ActivationSequence.ToString(CultureInfo.InvariantCulture)
            &&effect.Id==CommandBursts.EffectId(effect.CauseId,payload.RuleId,effect.TargetId,true)
            &&effect.StartedAtUs==shot.ResolveAtUs&&effect.StartEventSequence>shot.ResolveSequence&&effect.ActivationOrdinal==shot.ActivationOrdinal
            &&effect.ExpiresAtUs==shot.ExpiresAtUs&&effect.Range==shot.Parameters.RadiusMeters&&!effect.MaintainRange
            &&effect.StackingGroup==payload.StackingGroup&&effect.CommandBurst is null&&effect.StasisProbe is null&&effect.PulsedReceiver is null
            &&effect.EndReason is null or "TARGET_UNAVAILABLE" or "EXPIRED" or "REFRESHED");
        // Complete world replay authenticates warning-end geometry, receiver sampling, rolls and all terminal clocks.
    }
}
