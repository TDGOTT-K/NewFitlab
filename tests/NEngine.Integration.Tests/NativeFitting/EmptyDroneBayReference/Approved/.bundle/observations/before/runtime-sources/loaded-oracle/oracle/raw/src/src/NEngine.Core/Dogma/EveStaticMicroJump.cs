using System.Text.Json;

namespace NEngine.Core.Dogma;

public static class EveStaticMicroJump
{
    public const string TimingPolicy="completed_preparation_then_reactivation_average_v1";
    public static bool Recognized(int id)=>id is 4921 or 6208 or 12126;
    public static DogmaModifier Signature(string id,string source,int effect)=>new(id,source,973,"ship",552,6,effect is 6208 or 12126,effect);
    public static void Validate(DogmaGraph graph,DogmaItem node,JsonElement effect,bool isDefault){
        try{
            var id=effect.GetProperty("_key").GetInt32();var group=id is 6208 or 12126;var capital=node.GroupId==4769;
            var correctGroup=id switch{4921=>node.GroupId is 1189 or 4769,6208=>node.GroupId==1533,12126=>node.GroupId==4769,_=>false};
            if(!Recognized(id)||!isDefault||node.CategoryId!=7||!correctGroup
                ||!node.RequiredSkills.ContainsKey(capital?83464:4385)||id==4921&&!node.RequiredSkills.ContainsKey(4385)
                ||effect.GetProperty("name").GetString()!=(id==12126?"microJumpPortalDriveCapital":group?"microJumpPortalDrive":"microJumpDrive")
                ||effect.GetProperty("guid").GetString()!=(id==12126?"effects.MicroJumpFieldEngageCapital":group?"effects.MicroJumpFieldEngage":"effects.MicroJumpDriveEngage")
                ||effect.GetProperty("effectCategoryID").GetInt32()!=1||effect.GetProperty("durationAttributeID").GetInt32()!=73
                ||effect.GetProperty("dischargeAttributeID").GetInt32()!=6||effect.TryGetProperty("modifierInfo",out _)
                ||effect.GetProperty("isOffensive").GetBoolean()!=group
                ||new[]{"isAssistance","isWarpSafe","rangeChance","electronicChance","propulsionChance","disallowAutoRepeat"}.Any(k=>effect.GetProperty(k).GetBoolean()))
                throw new EngineException("STATIC_MJD_METADATA","Reviewed default microjump effect, skill, group and flags required.");
            foreach(var (attribute,unit) in new[]{(73,101),(6,114),(669,101),(973,105)})
                if(!node.Attributes.TryGetValue(attribute,out var value)||!double.IsFinite(value.Value)||value.Value<0
                    ||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=unit)
                    throw new EngineException("STATIC_MJD_ATTRIBUTE","Explicit finite dimensioned microjump input required: "+attribute);
        }catch(Exception e)when(e is KeyNotFoundException or InvalidOperationException or FormatException){
            throw new EngineException("STATIC_MJD_METADATA","Incomplete or malformed microjump source metadata.");
        }
    }
    public static CapacitorConsumer Consumer(string id,int effect,double cost,double preparationSeconds,double delaySeconds){
        if(!double.IsFinite(cost)||!double.IsFinite(preparationSeconds)||!double.IsFinite(delaySeconds)||cost<0||preparationSeconds<=0||delaySeconds<0)
            throw new EngineException("STATIC_MJD_TIMING","Finite fee, positive preparation and nonnegative reactivation required.");
        var period=AttributeEvaluator.Finite(preparationSeconds+delaySeconds);
        return new(id,effect,cost,period,AttributeEvaluator.Finite(cost/period)){
            EffectDurationSeconds=preparationSeconds,ReactivationDelaySeconds=delaySeconds,TimingPolicy=TimingPolicy};
    }
}
