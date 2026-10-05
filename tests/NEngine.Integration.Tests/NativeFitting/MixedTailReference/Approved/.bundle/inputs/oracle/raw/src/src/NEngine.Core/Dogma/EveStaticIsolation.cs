using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveStaticDependencyIssue(string SourceId,int EffectId,string Reason,IReadOnlyList<string> UnresolvedAttributeKeys);
public sealed record EveCapacitorContribution(string InstanceId,int? EffectId,string State,string? Reason,
    CapacitorConsumer? Consumer,IReadOnlyList<string> AttributeKeys);

/// <summary>Bounded static footprints only. Does not admit an unsupported action into native combat.</summary>
internal static class EveStaticIsolation
{
    // These installation quantities are not changed by the named MJD/Entosis/Shield Burst or pinned targeted doomsday actions.
    // Other self/receiver attributes remain conservatively unresolved, including derived dependencies.
    static readonly HashSet<int> FittingAttributes=[11,12,13,14,15,30,47,48,49,50,101,102,128,161,283,352,1132,1153,1271,1272,1544,1547,763,1882,2041];
    internal static HashSet<string>? Footprint(DogmaGraph graph,DogmaItem source,JsonElement effect)
    {
        var id=effect.GetProperty("_key").GetInt32();
        if(id==6063){
            try{EveStaticEntosis.Validate(graph,source,effect);}catch(EngineException){return null;}
            // The reviewed imperative handler changes self sensors and assistance, not every
            // fitted attribute. Sensors are adapted; capital assistance remains unresolved.
            // Native 6104 also assigns entosisAssistanceImpedanceMultiplier (2754)
            // onto the link. Its imperative receiver policy is not yet verified;
            // hiding only the permission flag would falsely certify impedance.
            try{EveStaticEntosis.ValidateSensors(graph,source,effect);return ["ship/854","ship/2116"];}
            catch(EngineException){} // Incomplete sensor inputs retain the older conservative footprint.
        }
        if(EveStaticCommandBurst.Recognized(id))return null; // Rejected source signatures cannot certify a receiver footprint.
        var expected=id switch{67=>"miningLaser",2726=>"miningClouds",1738=>"doHacking",2757=>"salvaging",4921=>"microJumpDrive",6208=>"microJumpPortalDrive",6063=>"entosisLink",6733=>"moduleBonusWarfareLinkShield",6734=>"moduleBonusWarfareLinkSkirmish",4489=>"superWeaponAmarr",4490=>"superWeaponCaldari",4491=>"superWeaponGallente",4492=>"superWeaponMinmatar",_=>null};
        if(expected is null||source.CategoryId!=7||effect.GetProperty("name").GetString()!=expected
            ||effect.GetProperty("effectCategoryID").GetInt32()!=(id is 4921 or 6208 or 6733 or 6734?1:2)
            ||!effect.TryGetProperty("durationAttributeID",out var duration)||duration.GetInt32()!=73
            ||!effect.TryGetProperty("dischargeAttributeID",out var cost)||cost.GetInt32()!=6)return null;
        if(id is >=4489 and <=4492){
            // Pinned type/effect pairs only. Descriptions explicitly declare post-fire self restrictions.
            // Keep all non-installation attributes unresolved; this does not adapt superweapon damage.
            var type=id switch{4489=>24550,4490=>24552,4491=>24554,_=>23674};
            if(source.GroupId!=588||source.TypeId!=type||effect.TryGetProperty("modifierInfo",out _)
                ||!effect.TryGetProperty("isOffensive",out var offensive)||!offensive.GetBoolean()
                ||effect.GetProperty("isAssistance").GetBoolean())return null;
        }
        if(id is 67 or 2726 or 1738 or 2757)return null; // Rejected utility signatures cannot certify target-only behavior.
        return graph.Items.Where(i=>i.Id=="ship"||i.CategoryId is 7 or 8 or 18 or 87)
            .SelectMany(i=>graph.Definitions.Keys.Where(a=>!FittingAttributes.Contains(a)
                &&!(id==6063&&i.Id==source.Id&&EveStaticEntosis.LocalAttributes.Contains(a))).Select(a=>i.Id+"/"+a))
            .ToHashSet(StringComparer.Ordinal);
    }
}
