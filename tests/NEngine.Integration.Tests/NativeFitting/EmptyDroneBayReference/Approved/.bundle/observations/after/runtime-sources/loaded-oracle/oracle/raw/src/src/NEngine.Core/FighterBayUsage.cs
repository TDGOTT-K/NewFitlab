namespace NEngine.Core;

public sealed record FighterBayUsage(double RegisteredVolumeCubicMeters,int OccupiedSlots,FighterClassLimits OccupiedClasses);

/// <summary>Shared runtime accounting. Registered volume reserves initial members and
/// reserves; deployed, returning and servicing squadrons occupy active slots.</summary>
public static class FighterBayAccounting
{
    public static FighterBayUsage Read(IEnumerable<ShipState> ships,string ownerId,string? excludeActiveSquadron=null){
        var roster=ships.Where(s=>s.Fighter?.Settings.OwnerId==ownerId).ToArray();
        var occupied=roster.Where(s=>s.Id!=excludeActiveSquadron&&FighterServiceSystem.OccupiesSlot(s)).ToArray();
        return new(roster.Sum(s=>(s.Fighter!.Settings.Members.Count+s.Fighter.Settings.ReserveMembers.Count)*s.Fighter.Settings.VolumePerMemberCubicMeters),
            occupied.Length,new(occupied.Count(s=>s.Fighter!.Settings.SquadronClass=="light"),
                occupied.Count(s=>s.Fighter!.Settings.SquadronClass=="support"),occupied.Count(s=>s.Fighter!.Settings.SquadronClass=="heavy")));
    }
}
