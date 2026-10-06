namespace NEngine.Core;

/// <summary>Intrinsic cost of a paid targeted activation, independent of target effect delivery.</summary>
public static class SourceCycleRestriction
{
    public const string RuleVersion="composite-source-paid-restriction-v1";
    public static void Validate(EffectPayload p)
    {
        if(!p.IntrinsicSourceRestriction)return;
        if(p.Channel!=EffectChannel.RemoteRepairInhibit||p.DurationMode!="paid_cycle"||p.MaintainRange
            ||p.Chance!=1||p.Percent!=0||p.StackingGroup is not null||p.FalloffMeters is not null
            ||p.FocusedInterdiction is not null||p.Propulsion is not null||p.Ecm is not null||p.Emitter is not null||p.BubbleImmunity is not null
            ||p.Scrambler is not null||p.ModuleBlock is not null||p.WarpStrength is not null
            ||p.LocalWeaponBoost||p.LocalSensorBoost||p.RemoteSensorBoost||p.SensorDampening
            ||p.FighterSupportControl||p.FighterInterception)
            throw new EngineException("SOURCE_RESTRICTION_DEFINITION","Intrinsic source restriction requires a certain paid-cycle assistance inhibit without remote modifiers.");
    }
}
