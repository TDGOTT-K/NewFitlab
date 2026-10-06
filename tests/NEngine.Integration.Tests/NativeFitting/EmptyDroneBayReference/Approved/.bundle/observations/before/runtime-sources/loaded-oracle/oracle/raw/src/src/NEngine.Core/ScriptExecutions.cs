using System.Globalization;
using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ScriptExecutionPhase>))]
public enum ScriptExecutionPhase { scheduled, resolved, ended }
public sealed record ScriptExecutionEvent(string EventKind,ScriptExecutionPhase Phase,string? ObjectKind,string? Metric,string? Unit,string Meaning);
public sealed record ScriptExecutionOrigin(long ActivationSequence,long TimeUs,string Team,string EntityId,string AbilityId,long? SubmissionId,string? CommandId);
public sealed record ScriptExecutionRecord(long Sequence,long TimeUs,long EventSequence,ScriptExecutionOrigin Origin,
    string EventKind,ScriptExecutionPhase Phase,string? ObjectId,string? TargetId,string? ReasonCode,string? Metric,string? Unit,ScriptNumber Value)
{
    public ScriptModeCycle? PaidModeCycle {get;init;}
    public bool? EffectApplied {get;init;}
    public bool? Hit {get;init;}
    public string TargetKind {get;init;}="ship";
}
public sealed record ScriptExecutionWindow(int RetentionLimit,int RetentionCharacters,long FirstAvailableSequence,long LastSequence,IReadOnlyList<ScriptExecutionRecord> Records);
public sealed record ScriptExecutionLane
{
    public long LastSequence {get;set;}
    public int RetainedCharacters {get;set;}
    public List<ScriptExecutionRecord> Records {get;init;}=[];
}

/// <summary>Own-source outcome projection, published only after the boundary settles. Never copies raw event payloads.</summary>
public static class ScriptExecutions
{
    public const int RetentionLimit=128;
    public const int RetentionCharacters=262144;
    public static IReadOnlyList<ScriptExecutionEvent> Events {get;}=Array.AsReadOnly(new ScriptExecutionEvent[]{
        new("ReactiveArmorCycleStarted",ScriptExecutionPhase.scheduled,"reactiveArmorCycle",null,null,"paid_armor_protection_started_not_adaptation_or_completed_cycle"),
        new("ReactiveArmorCycleEnded",ScriptExecutionPhase.ended,"reactiveArmorCycle",null,null,"paid_armor_window_ended_reason_distinguishes_paid_boundary_and_physical_end"),
        new("DefenderScanned",ScriptExecutionPhase.scheduled,"defenderScan","consumedRounds","rounds","paid_visible_bomb_scan_empty_scan_consumes_no_round_not_an_interception"),
        new("DefenderLaunched",ScriptExecutionPhase.scheduled,"defenderProjectile","launchDamageHP","HP","physical_bomb_target_projectile_created_not_damage_delivered"),
        new("DefenderImpactResolved",ScriptExecutionPhase.resolved,"defenderProjectile","attributedAppliedDamageHP","HP","own_packet_share_of_actual_bomb_layer_loss_not_batch_total_or_kill_credit"),
        new("DefenderEnded",ScriptExecutionPhase.ended,"defenderProjectile",null,null,"projectile_ended_without_bomb_impact_original_paid_scan_origin"),
        new("BreacherPodLaunched",ScriptExecutionPhase.scheduled,"missile",null,null,"physical_pod_created_not_damage_delivered"),
        new("BreacherAttached",ScriptExecutionPhase.scheduled,"breacherAttachment",null,null,"hp_only_dot_attached_not_cumulative_damage"),
        new("BreacherTickResolved",ScriptExecutionPhase.resolved,"breacherAttachment","appliedDamageHP","HP","strongest_attached_pod_actual_hp_loss_bypassing_ordinary_resonances"),
        new("BreacherEnded",ScriptExecutionPhase.ended,"breacherAttachment",null,null,"attached_dot_ended_original_paid_origin"),
        new("PhenomenaEmitted",ScriptExecutionPhase.scheduled,null,null,null,"paid_native_phenomena_emission_not_recipient_count_or_completed_effect"),
        new("BurstProjectorStarted",ScriptExecutionPhase.scheduled,"burstProjector",null,null,"paid_warning_not_effect_or_energy_delivery"),
        new("BurstProjectorResolved",ScriptExecutionPhase.scheduled,"burstProjector",null,null,"warning_end_recipient_snapshot_not_final_effect_roll_or_energy_result"),
        new("BurstProjectorEnded",ScriptExecutionPhase.ended,"burstProjector",null,null,"reason_distinguishes_warning_cancellation_from_detached_expiry_or_energy_delivery"),
        new("StasisProbeDamageAttributed",ScriptExecutionPhase.resolved,"stasisProbe","attributedAppliedDamageHP","HP","own_packet_share_of_actual_layer_loss_not_batch_total_or_kill_credit"),
        new("StasisProbeDetonated",ScriptExecutionPhase.resolved,"stasisProbe",null,null,"probe_detonated_receiver_outcomes_in_effect_events_not_numeric_damage"),
        new("InterdictionProbeDamageAttributed",ScriptExecutionPhase.resolved,"warpProbe","attributedAppliedDamageHP","HP","own_packet_share_of_actual_layer_loss_not_batch_total_or_kill_credit"),
        new("TransportDoomsdayStarted",ScriptExecutionPhase.scheduled,"transportDoomsday",null,null,"paid_transport_not_displacement_delivered"),
        new("TransportDoomsdayEnergyWave",ScriptExecutionPhase.scheduled,"transportDoomsday",null,null,"energy_requests_not_final_receiver_results"),
        new("TransportDoomsdayEnded",ScriptExecutionPhase.ended,"transportDoomsday",null,null,"ended_reason_distinguishes_completion_and_cancellation"),
        new("BeamDoomsdayStarted",ScriptExecutionPhase.scheduled,"beamDoomsday",null,null,"paid_beam_not_damage_delivered"),
        new("BeamDoomsdayEnergyWave",ScriptExecutionPhase.scheduled,"beamDoomsday",null,null,"energy_requests_not_final_receiver_results"),
        new("BeamDoomsdayPulse",ScriptExecutionPhase.scheduled,"beamDoomsday",null,null,"pulse_submitted_not_final_receiver_damage"),
        new("BeamDoomsdayEnded",ScriptExecutionPhase.ended,"beamDoomsday",null,null,"ended_reason_distinguishes_completion_and_cancellation"),
        new("BastionCycleStarted",ScriptExecutionPhase.scheduled,"paidCycleMode",null,null,"paid_mode_started_not_completed"),
        new("BastionCycleEnded",ScriptExecutionPhase.ended,"paidCycleMode",null,null,"paid_mode_ended_reason_distinguishes_expiry_stop_and_physical_end"),
        new("CycleModeStarted",ScriptExecutionPhase.scheduled,"paidCycleMode",null,null,"paid_mode_started_not_completed"),
        new("CycleModeEnded",ScriptExecutionPhase.ended,"paidCycleMode",null,null,"paid_mode_ended_reason_distinguishes_expiry_stop_and_physical_end"),
        new("ShipJumpPreparing",ScriptExecutionPhase.scheduled,"shipMicroJump",null,null,"paid_preparation_not_displacement"),
        new("ShipJumpCompleted",ScriptExecutionPhase.resolved,"shipMicroJump","displacementMeters","m","actual_position_displacement_velocity_preserved"),
        new("ShipJumpCancelled",ScriptExecutionPhase.ended,"shipMicroJump",null,null,"preparation_cancelled_not_zero_distance_success"),
        new("ShipJumpFailed",ScriptExecutionPhase.ended,"shipMicroJump",null,null,"completion_failed_not_zero_distance_success"),
        new("MissileLaunched",ScriptExecutionPhase.scheduled,"missile","launchDamageHP","HP","projectile_created_not_damage_delivered"),
        new("MissileImpacted",ScriptExecutionPhase.resolved,"missile","damageBeforeLayersHP","HP","impact_not_final_hitpoint_loss"),
        new("MissileExpired",ScriptExecutionPhase.ended,"missile",null,null,"projectile_expired_without_impact"),
        new("MissileTargetLost",ScriptExecutionPhase.ended,"missile",null,null,"projectile_lost_target"),
        new("ProjectileDestroyed",ScriptExecutionPhase.ended,"missile",null,null,"projectile_destroyed_before_impact"),
        new("BombLaunched",ScriptExecutionPhase.scheduled,"bomb","launchDamageHP","HP","bomb_created_not_damage_delivered"),
        new("BombDetonated",ScriptExecutionPhase.resolved,"bomb","detonationBaseDamageHP","HP","base_yield_not_receiver_damage_or_total"),
        new("BombDestroyed",ScriptExecutionPhase.ended,"bomb",null,null,"bomb_destroyed_before_detonation"),
        new("RepairScheduled",ScriptExecutionPhase.scheduled,"repair","requestedRepairHP","HP","amount_may_be_sampled_at_completion"),
        new("RepairApplied",ScriptExecutionPhase.resolved,"repair","repairAppliedHP","HP","actual_restored_hitpoints_zero_is_valid"),
        new("RepairCancelled",ScriptExecutionPhase.ended,"repair",null,null,"cancelled_not_a_zero_value_success"),
        new("EnergyResolved",ScriptExecutionPhase.resolved,null,"energyAppliedGJ","GJ","actual_energy_application_zero_is_valid"),
        new("EffectAttempted",ScriptExecutionPhase.resolved,"effect",null,null,"attempt_reason_is_rejection_not_proof_of_applied_effect"),
        new("BurstJammerResolved",ScriptExecutionPhase.resolved,null,"locksCleared","count","actual_locks_cleared_instantaneously_not_sustained_jam_duration"),
        new("EffectStarted",ScriptExecutionPhase.scheduled,"effect",null,null,"effect_started_lifetime_not_completed"),
        new("EffectEnded",ScriptExecutionPhase.ended,"effect",null,null,"effect_lifetime_ended_original_activation_origin"),
        new("TurretResolved",ScriptExecutionPhase.resolved,null,"damageBeforeLayersHP","HP","hit_miss_roll_not_final_hitpoint_loss"),
        new("FighterTurretResolved",ScriptExecutionPhase.resolved,null,"damageBeforeLayersHP","HP","fighter_shot_not_final_hitpoint_loss"),
        new("FighterAttackResolved",ScriptExecutionPhase.resolved,null,"damageBeforeLayersHP","HP","fighter_attack_not_final_hitpoint_loss"),
        new("DamageRequested",ScriptExecutionPhase.resolved,null,"requestedDamageHP","HP","requested_layer_input_not_attributed_final_hitpoint_loss"),
        new("DamageBlocked",ScriptExecutionPhase.resolved,null,"blockedDamageHP","HP","blocked_request_not_delivered_damage")
    });
    static readonly IReadOnlyDictionary<string,ScriptExecutionEvent> ByKind=Events.ToDictionary(e=>e.EventKind,StringComparer.Ordinal);
    static long? Activation(string? value)=>long.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var id)&&id>0?id:null;

    public static void Activated(WorldState world,CombatEvent ev)
    {
        if(ev.Kind!="Activated"||ev.SourceId is null||ev.EntityId is null)return;
        var ship=world.Ships.Single(s=>s.Id==ev.SourceId);
        var command=world.ScriptActivationOrigins.GetValueOrDefault(CommandIdentity.Key(ship.Id,ev.EntityId));
        world.ScriptExecutionOrigins.Add(ev.Sequence,new(ev.Sequence,ev.TimeUs,ship.Team,ship.Id,ev.EntityId,command?.SubmissionId,command?.CommandId));
    }
    public static void Publish(WorldState world,IEnumerable<CombatEvent> events)
    {
        // Final boundary visibility is authoritative for this new projection. Missing records are not a success/failure signal.
        foreach(var ev in events)
        {
            if(!ByKind.TryGetValue(ev.Kind,out var descriptor))continue;
            var cause=ev.CauseId;var targetId=ev.TargetId;var targetKind="ship";Vec3? projectilePosition=null;
            if(descriptor.ObjectKind=="missile"){
                var missile=world.Missiles.SingleOrDefault(m=>m.Id==ev.EntityId);if(missile is null)continue;
                cause=missile.ActivationId;targetId=missile.TargetId;projectilePosition=missile.Position;
            }else if(descriptor.ObjectKind=="defenderProjectile"){
                var missile=world.Missiles.SingleOrDefault(m=>m.Id==ev.EntityId&&m.Defender is not null);if(missile is null)continue;
                cause=missile.ActivationId;targetId=missile.TargetId;targetKind="bomb";projectilePosition=missile.Position;
            }else if(descriptor.ObjectKind=="defenderScan"){
                if(ev.DefenderScan is not {} scan)continue;
                cause=scan.ActivationSequence.ToString(CultureInfo.InvariantCulture);targetId=scan.BombId;targetKind="bomb";
            }else if(descriptor.ObjectKind=="bomb"){
                var bomb=world.Bombs.SingleOrDefault(b=>b.Id==ev.EntityId);if(bomb is null)continue;
                cause=bomb.CauseId;projectilePosition=bomb.Position;
            }else if(descriptor.ObjectKind=="stasisProbe"){
                var probe=world.StasisProbes.SingleOrDefault(p=>p.Id==ev.EntityId);if(probe is null)continue;
                projectilePosition=probe.Position;
            }else if(descriptor.ObjectKind=="warpProbe"){
                var probe=world.WarpProbes.SingleOrDefault(p=>p.Id==ev.EntityId);if(probe is null)continue;
                projectilePosition=probe.Position;
            }else if(descriptor.ObjectKind=="effect"){
                var effect=world.Effects.SingleOrDefault(e=>e.Id==ev.EntityId);if(effect is null&&ev.Kind!="EffectAttempted")continue;
                // EndCauseEffectId can point at a different effect. The paid origin remains effect.CauseId.
                if(effect is not null){cause=EffectActivation(world,effect);targetId=effect.TargetId;}
            }
            if(Activation(cause) is not long sequence||!world.ScriptExecutionOrigins.TryGetValue(sequence,out var origin))continue;
            if(targetId is not null){
                if(targetKind=="bomb"){
                    var bomb=world.Bombs.SingleOrDefault(b=>b.Id==targetId);if(bomb is null||!SensorSystem.Detects(world,origin.Team,bomb.Position))continue;
                }else{
                    var target=world.Ships.SingleOrDefault(s=>s.Id==targetId);if(target is null||!SensorSystem.Visible(world,origin.Team,target))continue;
                }
            }
            if(projectilePosition is not null&&!SensorSystem.Detects(world,origin.Team,projectilePosition))continue;
            var value=descriptor.Metric is null?new ScriptNumber(ScriptValueState.notApplicable,null,"NO_NUMERIC_OUTCOME"):
                ev.Amount is double amount?ScriptNumber.Known(amount):new(ScriptValueState.unknown,null,"AMOUNT_NOT_SAMPLED");
            if(!world.ScriptExecutions.TryGetValue(origin.Team,out var lane))world.ScriptExecutions[origin.Team]=lane=new();
            var record=new ScriptExecutionRecord(++lane.LastSequence,ev.TimeUs,ev.Sequence,origin,ev.Kind,descriptor.Phase,
                descriptor.ObjectKind is null?null:ev.EntityId,targetId,ev.Reason,descriptor.Metric,descriptor.Unit,value){
                    TargetKind=targetKind,
                    PaidModeCycle=descriptor.ObjectKind=="paidCycleMode"?ScriptCycleModes.Cycle(world,ev.CycleMode??(ev.BastionCycle is {} legacy?BastionCycle.ToMode(legacy):null)):null,
                    EffectApplied=ev.Kind=="EffectAttempted"?ev.Roll?.Applied:ev.Kind=="BurstJammerResolved"?ev.BurstJammer?.Request.Applied:null,
                    Hit=ev.Kind=="TurretResolved"?ev.Turret?.Hit:ev.Kind=="FighterTurretResolved"?ev.FighterShot?.Shot.Hit:null};
            lane.Records.Add(record);lane.RetainedCharacters+=Wire.Encode(record).Length;
            while(lane.Records.Count>RetentionLimit||lane.RetainedCharacters>RetentionCharacters){lane.RetainedCharacters-=Wire.Encode(lane.Records[0]).Length;lane.Records.RemoveAt(0);}
        }
        var required=RequiredOrigins(world);
        foreach(var key in world.ScriptExecutionOrigins.Keys.Where(k=>!required.Contains(k)).ToArray())world.ScriptExecutionOrigins.Remove(key);
    }
    static HashSet<long> RequiredOrigins(WorldState world)
    {
        var required=world.ScriptExecutions.Values.SelectMany(l=>l.Records).Select(r=>r.Origin.ActivationSequence).ToHashSet();
        foreach(var cause in world.Missiles.Where(m=>m.Status=="inFlight").Select(m=>m.ActivationId)
            .Concat(world.Bombs.Where(b=>b.Status=="inFlight").Select(b=>b.CauseId))
            .Concat(world.Repairs.Where(r=>r.Status=="pending").Select(r=>r.CauseId))
            .Concat(world.Effects.Where(e=>e.Status=="active").Select(e=>EffectActivation(world,e))))
            if(Activation(cause) is long id)required.Add(id);
        // The bounded script window is not the lifetime of durable lifecycle provenance.
        // Every retained jump (including terminal ones) still requires its paid origin for checkpoint validation.
        required.UnionWith(world.StasisProbes.Where(p=>!StasisProbes.Ended(p)).Select(p=>p.ActivationSequence));
        required.UnionWith(world.BeamDoomsdayShots.Select(s=>s.ActivationSequence));
        required.UnionWith(world.TransportDoomsdayShots.Select(s=>s.ActivationSequence));
        required.UnionWith(world.ShipJumps.Select(j=>j.ActivationSequence));
        required.UnionWith(world.BastionCycles.Select(c=>c.ActivationSequence));
        required.UnionWith(world.BattleFuelAccounts.Values.SelectMany(a=>a.Payments).Select(p=>p.Transaction.ActivationSequence));
        required.UnionWith(world.PhenomenaEmissions.Select(p=>p.ActivationSequence));
        required.UnionWith(world.BurstProjectorShots.Select(p=>p.ActivationSequence));
        required.UnionWith(world.DefenderActivations.Select(c=>c.ActivationSequence));
        required.UnionWith(world.ReactiveArmorCycles.Select(c=>c.ActivationSequence));
        foreach(var attached in world.BreacherAttachments)if(Activation(attached.ActivationId) is long id)required.Add(id);
        required.UnionWith(world.ModeResourceAccounts.Values.SelectMany(a=>a.Payments).Select(p=>p.ActivationSequence));
        return required;
    }
    static string? EffectActivation(WorldState world,EffectState effect)=>effect.PulsedReceiver is {} pulse
        ?world.BeamDoomsdayShots.SingleOrDefault(s=>s.Id==pulse.ShotId)?.ActivationSequence.ToString(CultureInfo.InvariantCulture):effect.CauseId;
    public static ScriptExecutionWindow Observe(WorldState world,string team)=>world.ScriptExecutions.TryGetValue(team,out var lane)
        ?new(RetentionLimit,RetentionCharacters,lane.LastSequence-lane.Records.Count+1,lane.LastSequence,lane.Records.ToArray())
        :new(RetentionLimit,RetentionCharacters,1,0,[]);

    public static void Validate(WorldState world)
    {
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_SCRIPT_EXECUTIONS","Invalid execution window or activation origin.");}
        Need(world.ScriptExecutions is not null&&world.ScriptExecutionOrigins is not null);
        var expected=RequiredOrigins(world);Need(expected.SetEquals(world.ScriptExecutionOrigins!.Keys));
        var commands=world.ScriptCommandOutcomes.Values.Where(o=>o.Receipt.Status==ScriptFeedbackStatus.accepted&&EntityCommandPolicy.ActivationCommand(o.Receipt.Submission!.Kind))
            .ToLookup(o=>CommandIdentity.Key(o.Receipt.EntityId!,o.Receipt.AbilityId??""));
        foreach(var (key,origin) in world.ScriptExecutionOrigins){
            Need(origin is not null&&key==origin.ActivationSequence&&key>0&&key<=world.EventSequence&&origin.TimeUs>=0&&origin.TimeUs<=world.TimeUs);
            Need(world.Ships.Any(s=>s.Id==origin!.EntityId&&s.Team==origin.Team&&s.Abilities.Any(a=>a.Id==origin.AbilityId)));
            var latest=commands[CommandIdentity.Key(origin!.EntityId,origin.AbilityId)].Where(o=>o.Receipt.EventSequence<key).MaxBy(o=>o.Receipt.EventSequence);
            Need(origin.SubmissionId==latest?.Receipt.Submission!.Id&&origin.CommandId==latest?.Receipt.Submission!.CommandId);
        }
        foreach(var (team,lane) in world.ScriptExecutions!){
            Need(world.Memory.ContainsKey(team)&&lane is not null&&lane.LastSequence>=0&&lane.LastSequence<=world.EventSequence&&lane.Records is not null);
            Need(lane!.Records!.Count<=Math.Min(RetentionLimit,lane.LastSequence)&&lane.RetainedCharacters==lane.Records.Sum(r=>Wire.Encode(r).Length)&&lane.RetainedCharacters<=RetentionCharacters);
            long lastEvent=0,lastTime=0;
            foreach(var (r,index) in lane.Records.Select((r,i)=>(r,i))){
                Need(r is not null&&r.Sequence==lane.LastSequence-lane.Records.Count+index+1&&r.EventSequence>lastEvent&&r.EventSequence<=world.EventSequence&&r.TimeUs>=lastTime&&r.TimeUs<=world.TimeUs);
                Need(r!.Origin is not null&&r.Origin.Team==team&&r.Origin.ActivationSequence<r.EventSequence&&r.Origin.TimeUs<=r.TimeUs
                    &&world.ScriptExecutionOrigins.TryGetValue(r.Origin.ActivationSequence,out var origin)&&origin==r.Origin);
                Need(ByKind.TryGetValue(r.EventKind,out var descriptor));
                Need(r.Phase==descriptor!.Phase&&r.Metric==descriptor.Metric&&r.Unit==descriptor.Unit&&(descriptor.ObjectKind is null?r.ObjectId is null:r.ObjectId is not null));
                Need(r.TargetKind==(descriptor.ObjectKind is "defenderScan" or "defenderProjectile"?"bomb":"ship"));
                Need(r.TargetId is null||(r.TargetKind=="bomb"?world.Bombs.Any(b=>b.Id==r.TargetId):world.Ships.Any(s=>s.Id==r.TargetId)));
                if(r.TargetKind=="bomb"){
                    var scan=world.DefenderActivations.SingleOrDefault(c=>c.ActivationSequence==r.Origin.ActivationSequence);
                    Need(scan is not null&&r.TargetId==scan.BombId&&r.ObjectId==(descriptor.ObjectKind=="defenderScan"?scan.AbilityId:scan.ProjectileId));
                }
                if(descriptor.ObjectKind=="warpProbe")Need(r.TargetId is null&&r.ReasonCode==LayeredDamageAllocation.RuleVersion&&world.WarpProbes.Any(p=>p.Id==r.ObjectId));
                if(descriptor.ObjectKind=="stasisProbe")Need(r.TargetId is null&&(r.EventKind=="StasisProbeDetonated"?StasisProbes.KnownPolicy(r.ReasonCode!)&&world.StasisProbes.Any(p=>p.Id==r.ObjectId&&p.DetonationSequence==r.EventSequence):r.ReasonCode==LayeredDamageAllocation.RuleVersion&&world.StasisProbes.Any(p=>p.Id==r.ObjectId)));
                if(descriptor.ObjectKind=="paidCycleMode"){
                    var cycle=CycleModeRuntime.All(world).SingleOrDefault(c=>c.ActivationSequence==r.Origin.ActivationSequence);
                    Need(cycle is not null&&cycle.SourceId==r.Origin.EntityId&&cycle.AbilityId==r.ObjectId&&r.TargetId is null);
                    var started=descriptor.Phase==ScriptExecutionPhase.scheduled;
                    var legacy=world.Ships.Single(s=>s.Id==cycle!.SourceId).Abilities.Single(a=>a.Id==cycle.AbilityId).Bastion is not null;
                    Need(r.EventKind==(legacy?(started?"BastionCycleStarted":"BastionCycleEnded"):(started?"CycleModeStarted":"CycleModeEnded")));
                    var snapshot=started?cycle! with{Status="active",StopReceiptSequence=null,StopRequestedAtUs=null,EndedAtUs=null,EndSequence=null,CauseSequence=null,Reason=null}:cycle!;
                    Need(r.TimeUs==(started?cycle!.StartedAtUs:cycle!.EndedAtUs)&&r.EventSequence==(started?cycle.ActivationSequence+1:cycle.EndSequence)
                        &&r.ReasonCode==snapshot.Reason&&r.PaidModeCycle==ScriptCycleModes.Cycle(world,snapshot));
                }else Need(r.PaidModeCycle is null);
                Need(r.EventKind is "EffectAttempted" or "BurstJammerResolved"?r.EffectApplied is not null:r.EffectApplied is null);
                Need(r.EventKind is "TurretResolved" or "FighterTurretResolved"?r.Hit is not null:r.Hit is null);
                Need(r.Value is not null&&(r.Metric is null?r.Value==new ScriptNumber(ScriptValueState.notApplicable,null,"NO_NUMERIC_OUTCOME"):
                    r.Value.State==ScriptValueState.known?r.Value.Value is double n&&double.IsFinite(n)&&n>=0&&r.Value.ReasonCode is null:
                    r.EventKind=="RepairScheduled"&&r.Value==new ScriptNumber(ScriptValueState.unknown,null,"AMOUNT_NOT_SAMPLED")));
                lastEvent=r.EventSequence;lastTime=r.TimeUs;
            }
        }
    }
}
