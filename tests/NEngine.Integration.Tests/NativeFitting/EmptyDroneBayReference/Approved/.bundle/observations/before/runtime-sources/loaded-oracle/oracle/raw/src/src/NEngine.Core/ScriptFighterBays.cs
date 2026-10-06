namespace NEngine.Core;

public sealed record ScriptFighterClassBudget(string SquadronClass,int Limit,int Occupied,int Remaining);
public sealed record ScriptFighterBay(ScriptValueState State,string? ReasonCode,double? CapacityCubicMeters,
    double? RegisteredVolumeCubicMeters,int? MaximumOccupiedSlots,int? OccupiedSlots,int? RemainingSlots,
    ScriptValueState ClassificationState,IReadOnlyList<ScriptFighterClassBudget> Classes,
    double? ControlRangeMeters,double? DockRangeMeters,double? DockRelativeSpeedMetersPerSecond);

public static class ScriptFighterBays
{
    public static ScriptFighterBay Missing(ScriptValueState state,string reason)=>new(state,reason,null,null,null,null,null,state==ScriptValueState.unknown?ScriptValueState.unknown:ScriptValueState.notApplicable,[],null,null,null);
    public static ScriptFighterBay Describe(ShipState owner,Observation observation){
        if(owner.FighterBay is not {} bay)return Missing(ScriptValueState.notApplicable,"NO_FIGHTER_BAY");
        var usage=FighterBayAccounting.Read(observation.OwnedShips,owner.Id);
        var classes=bay.ClassLimits is {} limits?new[]{"light","support","heavy"}.Select(c=>new ScriptFighterClassBudget(c,limits.For(c),usage.OccupiedClasses.For(c),limits.For(c)-usage.OccupiedClasses.For(c))).ToArray():[];
        return new(ScriptValueState.known,null,bay.CapacityCubicMeters,usage.RegisteredVolumeCubicMeters,bay.MaximumSquadrons,
            usage.OccupiedSlots,bay.MaximumSquadrons-usage.OccupiedSlots,bay.ClassLimits is null?ScriptValueState.notApplicable:ScriptValueState.known,
            classes,bay.ControlRangeMeters,bay.DockRangeMeters,bay.DockRelativeSpeedMetersPerSecond);
    }
}
