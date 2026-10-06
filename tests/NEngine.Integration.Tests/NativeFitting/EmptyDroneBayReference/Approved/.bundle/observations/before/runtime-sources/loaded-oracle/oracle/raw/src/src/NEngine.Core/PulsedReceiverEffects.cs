using System.Globalization;

namespace NEngine.Core;

public sealed record PulsedReceiverEffectOrigin(string ShotId,long PulseOrdinal,long PulseSequence);
public sealed record PulsedWarpRestriction(string Policy,IReadOnlyList<string> EffectIds,long LatestKnownExpiryUs);

/// <summary>Explicit historical experiment. Reuses detached typed effects and the pinned unified2116 receiver.</summary>
public static class PulsedReceiverEffects
{
    public const string Policy="historical50percent-unified2116-strongest-per-pulse-refresh-detached-experiment-v1";
    public const string WarpPolicy="paid-pulsed-recipient-hard-warp-entry-wait-experiment-v1";
    public static PulsedWarpRestriction? WarpRestriction(WorldState world,string shipId,long timeUs,long beforeSequence){
        var effects=world.Effects.Where(e=>e.TargetId==shipId&&e.PulsedReceiver is not null
            &&world.BeamDoomsdayBindings.GetValueOrDefault(e.SourceId)?.Experiment.ReceiverWarpPolicy==WarpPolicy
            &&e.StartedAtUs<=timeUs&&timeUs<e.ExpiresAtUs&&e.StartEventSequence<beforeSequence
            &&(e.EndEventSequence is null||e.EndEventSequence>=beforeSequence)).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        return effects.Length==0?null:new(WarpPolicy,effects.Select(e=>e.Id).ToArray(),effects.Max(e=>e.ExpiresAtUs));
    }
    public const string Rule="disruptive-repair-receiver-experiment";
    // Explicit engine experiment identity, not a claim of native DBuff2201 binding.
    public const int ExperimentBuffId=1000002201;
    public static EffectPayload? Payload(WorldState world,string sourceId){
        var b=world.BeamDoomsdayBindings.GetValueOrDefault(sourceId);
        return b?.Experiment.ReceiverPolicy!=Policy?null:new(Rule,EffectChannel.CommandBurst,b.DisruptiveInput!.AppliedDbuffDurationUs,1,-50,null,false){
            CommandBurst=new(ExperimentBuffId,"Minimum",[new(2116,"ship")])};
    }
    public static IEnumerable<EffectRequest> Requests(WorldState world,BeamDoomsdayShot shot,long ordinal,long sequence,IReadOnlyList<BeamReceiverSample> receivers){
        var payload=Payload(world,shot.SourceId);if(payload is null)yield break;
        var ship=world.Ships.Single(s=>s.Id==shot.SourceId);var ability=ship.Abilities.Single(a=>a.Id==shot.ModuleId);
        foreach(var r in receivers.Where(r=>r.Inside&&r.Reason is null&&r.RequestedAmount is >0))
            yield return new(shot.SourceId,shot.ModuleId,r.EntityId,sequence.ToString(CultureInfo.InvariantCulture),ability.Activations,shot.Plan.Geometry.LengthMeters,payload,ship.CurrentModeId){
                PulsedReceiver=new(shot.Id,ordinal,sequence)};
    }
    public static void Validate(WorldState world,EffectState e,EffectPayload p){
        void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_PULSED_RECEIVER","Pulsed recipient source, rule or lifecycle differs.");}
        var origin=e.PulsedReceiver!;var shot=world.BeamDoomsdayShots.SingleOrDefault(s=>s.Id==origin.ShotId);
        Need(shot is not null);var s=shot!;
        Need(s.SourceId==e.SourceId&&s.ModuleId==e.AbilityId&&origin.PulseOrdinal>=0&&origin.PulseOrdinal<s.PulsesIssued
            &&origin.PulseSequence>s.ActivationSequence&&origin.PulseSequence<e.StartEventSequence
            &&e.CauseId==origin.PulseSequence.ToString(CultureInfo.InvariantCulture)
            &&e.StartedAtUs==checked(s.Plan.FirstAtUs+origin.PulseOrdinal*s.Plan.IntervalUs)
            &&e.StartedAtUs<s.Plan.EndExclusiveUs&&e.ExpiresAtUs-e.StartedAtUs==p.DurationUs
            &&e.Id==CommandBursts.EffectId(e.CauseId,p.RuleId,e.TargetId,true)
            &&e.TargetId!=s.SourceId&&e.RuleId==p.RuleId&&e.Channel==p.Channel&&e.Percent==p.Percent
            &&Wire.Hash(e.CommandBurst)==Wire.Hash(p.CommandBurst)&&e.Range==s.Plan.Geometry.LengthMeters
            &&e.ActivationOrdinal>0&&e.ActivationOrdinal<=world.Ships.Single(x=>x.Id==e.SourceId).Abilities.Single(a=>a.Id==e.AbilityId).Activations
            &&e.StackingGroup is null&&!e.MaintainRange&&e.NativeModeReceiver is null&&e.Propulsion is null&&e.FalloffMeters is null
            &&e.Scrambler is null&&e.ModuleBlock is null&&e.WarpStrength is null&&e.Emitter is null&&e.BubbleImmunity is null&&e.FocusedInterdiction is null
            &&!e.FighterInterception&&!e.FighterSupportControl);
        var target=world.Ships.Single(x=>x.Id==e.TargetId);
        Need(CommandBursts.TargetFailure(world,target,p,e.StartEventSequence) is null&&!target.EffectImmunities.Contains(e.Channel));
        Need(e.Status=="active"?e.EndEventSequence is null:e.EndEventSequence is >0&&e.EndEventSequence<=world.EventSequence
            &&e.EndReason is "TARGET_UNAVAILABLE" or "EXPIRED" or "REFRESHED");
        Need(e.EndReason!="EXPIRED"||e.EndedAtUs==e.ExpiresAtUs);
        // Complete production-world replay proves pulse identity, spatial eligibility, refresh ordering and physical termination.
    }
}
