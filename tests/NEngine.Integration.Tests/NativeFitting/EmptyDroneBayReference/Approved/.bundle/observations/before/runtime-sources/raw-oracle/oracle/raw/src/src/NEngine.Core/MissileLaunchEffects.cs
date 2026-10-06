namespace NEngine.Core;

/// <summary>Freeze ranged source effects at launch. Recorded geometry is consistency evidence, not an authenticated motion history.</summary>
public static class MissileLaunchEffects
{
    public static IReadOnlyDictionary<string,RangedEffectApplication> Capture(ShipState source,AbilityState ability)=>
        source.Capabilities!.Contributions.Where(e=>EffectSystem.WeaponEligible(e.Channel,ability)&&e.RangeApplication is not null)
            .ToDictionary(e=>e.EffectId,e=>e.RangeApplication!,StringComparer.Ordinal);

    public static IReadOnlyList<EffectState> Restore(MissileState missile,IReadOnlyList<EffectState> effects)
    {
        var expected=effects.Where(e=>e.FalloffMeters is not null).Select(e=>e.Id).Order(StringComparer.Ordinal);
        if(missile.LaunchRangeSamples is null||!expected.SequenceEqual(missile.LaunchRangeSamples.Keys.Order(StringComparer.Ordinal)))
            throw new EngineException("CHECKPOINT_MISSILE_RANGE","Launch range samples do not cover exactly the ranged launch effects.");
        var sourcePositions=new Dictionary<string,Vec3>(StringComparer.Ordinal);var restored=new List<EffectState>();
        foreach(var effect in effects){
            if(effect.FalloffMeters is null){restored.Add(effect with{Status="active",NativeModeReceiver=null});continue;}
            var sample=missile.LaunchRangeSamples[effect.Id];
            if(sample is null||sample.SourcePosition is null||sample.TargetPosition is null||missile.LaunchPosition is null||sample.TargetPosition!=missile.LaunchPosition||sample.TimeUs!=missile.LaunchedAtUs
                ||effect.StartedAtUs>missile.LaunchedAtUs||effect.EndedAtUs<missile.LaunchedAtUs)
                throw new EngineException("CHECKPOINT_MISSILE_RANGE","Invalid launch geometry or effect timing.");
            var calculation=RangedEffects.Apply(missile.LaunchedAtUs,sample.SourcePosition,sample.TargetPosition,effect.Range,effect.FalloffMeters.Value,effect.Percent);
            if(calculation!=sample||sourcePositions.TryGetValue(effect.SourceId,out var position)&&position!=sample.SourcePosition)
                throw new EngineException("CHECKPOINT_MISSILE_RANGE","Range result or shared-source geometry differs from the launch sample.");
            sourcePositions[effect.SourceId]=sample.SourcePosition;
            // Historical evaluation must use the sampled effective percent, never today's geometry.
            restored.Add(effect with{Status="active",Percent=sample.EffectivePercent,FalloffMeters=null,NativeModeReceiver=null});
        }
        return restored;
    }
}
