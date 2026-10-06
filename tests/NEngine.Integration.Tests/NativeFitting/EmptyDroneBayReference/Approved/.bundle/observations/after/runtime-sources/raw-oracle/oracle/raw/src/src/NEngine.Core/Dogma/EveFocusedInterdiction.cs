using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>Fixed focused-script loading and static source graph; no targeted combat admission.</summary>
public static class EveFocusedInterdiction
{
    public const string RuleVersion="focused-hic-script-input-v1";
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        if(module.CategoryId!=7||module.GroupId!=899||charge.CategoryId!=8||charge.GroupId!=908||charge.TypeId is not (29003 or 45010)
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==908)
            ||!charge.Attributes.TryGetValue(137,out var target)||target.Value!=899)
            throw new EngineException("HIC_SCRIPT_PAIR","Field generator and explicitly compatible focused script required.");
        var expected=charge.TypeId==45010?6848:6849;
        var refs=SdeCompiler.Array(store.Read("typeDogma",charge.TypeId),"dogmaEffects").ToArray();
        if(!refs.Select(r=>SdeCompiler.Integer(r,"effectID")).Order().SequenceEqual(new[]{804,3601,3602,3617,3648,expected}.Order())
            ||refs.Count(r=>r.GetProperty("isDefault").GetBoolean())!=1
            ||!refs.Single(r=>SdeCompiler.Integer(r,"effectID")==expected).GetProperty("isDefault").GetBoolean())
            throw new EngineException("HIC_SCRIPT_METADATA","Focused script default and passive source effects differ.");
        ValidateTarget(store.Read("dogmaEffects",expected),expected);
        if(!module.Attributes.TryGetValue(38,out var capacity)||!charge.Attributes.TryGetValue(161,out var volume))
            throw new EngineException("HIC_SCRIPT_CAPACITY","Explicit script volume and module capacity required.");
        _=EveReload.MagazineCharges(capacity.Value,volume.Value);
    }
    public static void ValidateTarget(JsonElement effect,int id){
        var expected=id==6848?"shipModuleFocusedWarpScramblingScript":id==6849?"shipModuleFocusedWarpDisruptionScript":null;
        bool N(string key,int value)=>effect.TryGetProperty(key,out var v)&&v.TryGetInt32(out var n)&&n==value;
        if(expected is null||effect.GetProperty("name").GetString()!=expected||!N("_key",id)||!N("effectCategoryID",2)
            ||!N("dischargeAttributeID",1319)||!N("durationAttributeID",73)||!N("rangeAttributeID",103)
            ||!effect.TryGetProperty("guid",out var guid)||guid.GetString()!=(id==6848?"effects.WarpScramble":"effects.WarpDisrupt")
            ||new[]{"isWarpSafe","isAssistance","disallowAutoRepeat","rangeChance","electronicChance","propulsionChance"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||!effect.TryGetProperty("isOffensive",out var offensive)||offensive.ValueKind!=JsonValueKind.True)
            throw new EngineException("HIC_SCRIPT_METADATA","Focused target activation source differs.");
        var signatures=new List<string>{"targetID:ItemModifier:104:105:2::","targetID:ItemModifier:1470:1470:7::","targetID:ItemModifier:1973:1974:2::"};
        if(id==6848){signatures.AddRange(new[]{"targetID:LocationRequiredSkillModifier:1349:1350:2:3454:","targetID:LocationRequiredSkillModifier:1349:1350:2:4385:"});
            signatures.AddRange(new[]{6441,6442,4921,6208}.Select(i=>"target:EffectStopper:::::"+i));}
        string Signature(JsonElement m)=>string.Join(":",new[]{"domain","func","modifiedAttributeID","modifyingAttributeID","operation","skillTypeID","effectID"}.Select(k=>m.TryGetProperty(k,out var v)?v.ToString():""));
        if(!SdeCompiler.Array(effect,"modifierInfo").Select(Signature).Order(StringComparer.Ordinal).SequenceEqual(signatures.Order(StringComparer.Ordinal)))
            throw new EngineException("HIC_SCRIPT_METADATA","Focused target selectors or stoppers differ.");
    }
}
