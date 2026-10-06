using System.Text.Json;
using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

public static class EveStaticJumpPortal
{
    public const string RuleVersion="static-jump-portal-self-v1";
    public static bool Recognized(int id)=>id is 2152 or 3674;
    // These sources deliberately have no default marker. Do not generalize this
    // exception to arbitrary nondefault activation effects.
    public static int? ReviewedEffect(SdeStore store,int typeId,int groupId){
        if(groupId is not(590 or 4184 or 4127))return null;
        var refs=SdeCompiler.Array(store.Read("typeDogma",typeId),"dogmaEffects").ToArray();
        if(refs.Any(r=>r.GetProperty("isDefault").GetBoolean()))return null;
        var activations=refs.Select(r=>SdeCompiler.Integer(r,"effectID")).Where(id=>id!=16&&SdeCompiler.Integer(store.Read("dogmaEffects",id),"effectCategoryID") is 1 or 2).ToArray();
        if(activations.Length!=1||!Recognized(activations[0]))return null;
        int id=activations[0];if(id==2152?groupId is not(590 or 4184):groupId!=4127)return null;
        var e=store.Read("dogmaEffects",id);
        bool Number(string key,int n)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var actual)&&actual==n;
        if(e.GetProperty("name").GetString()!=(id==2152?"jumpPortalGeneration":"jumpPortalGenerationBO")
            ||e.GetProperty("guid").GetString()!=(id==2152?"effects.JumpPortal":"effects.JumpPortalBO")
            ||!Number("effectCategoryID",1)||!Number("dischargeAttributeID",6)||!Number("durationAttributeID",1002)
            ||new[]{"disallowAutoRepeat","electronicChance","isAssistance","isOffensive","isWarpSafe","propulsionChance","rangeChance"}.Any(k=>!e.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"rangeAttributeID","falloffAttributeID","resistanceAttributeID","distribution","fittingUsageChanceAttributeID"}.Any(k=>e.TryGetProperty(k,out _)))return null;
        var mods=SdeCompiler.Array(e,"modifierInfo").ToArray();
        if(mods.Length!=2||!mods.Any(m=>Modifier(m,104,852,2))||!mods.Any(m=>Modifier(m,37,20,6)))return null;
        var a=store.ExplicitAttributes(typeId);
        if(!a.TryGetValue(182,out var skill)||skill!=24562||!a.TryGetValue(6,out var cost)||!double.IsFinite(cost)||cost<0
            ||!a.TryGetValue(1002,out var duration)||!double.IsFinite(duration)||duration<=0
            ||!a.TryGetValue(20,out var speed)||!double.IsFinite(speed)||!a.TryGetValue(852,out var warp)||!double.IsFinite(warp))return null;
        foreach(var (attribute,unit) in new (int,int?)[]{(6,114),(1002,101),(20,124),(852,null)})
            if(store.Attribute(typeId,attribute).UnitId!=unit)return null;
        return id;
    }
    static bool Modifier(JsonElement m,int target,int source,int operation)=>m.EnumerateObject().Count()==5
        &&m.GetProperty("domain").GetString()=="shipID"&&m.GetProperty("func").GetString()=="ItemModifier"
        &&m.GetProperty("modifiedAttributeID").GetInt32()==target&&m.GetProperty("modifyingAttributeID").GetInt32()==source&&m.GetProperty("operation").GetInt32()==operation;
}
