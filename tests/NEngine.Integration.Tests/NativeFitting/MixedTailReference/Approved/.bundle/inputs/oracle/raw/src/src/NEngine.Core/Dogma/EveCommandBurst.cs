using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCommandBurstInput(EveDataBinding Source,string ModuleId,int ModuleTypeId,int ChargeTypeId,int EffectId,
    JsonElement ModuleEffect,JsonElement ChargeEffect,NativeCommandBurstParameters Parameters)
{
    public string Policy {get;init;}=NativeCommandBurst.Policy;
    public int CompanionRevision {get;init;}=3542233;
    public string CompanionSha256 {get;init;}=NativeCommandBurst.CompanionSha256;
}

/// <summary>Fixed cold source admission; recipient definitions have separately pinned companion provenance.</summary>
public static class EveCommandBurst
{
    public const string StaticSourceRuleVersion="command-burst-static-source-v1";
    public const string RuleVersion="command-burst-native-source-v5";
    public static readonly int[] IdAttributes=[2468,2470,2472,2536];
    public static readonly int[] ValueAttributes=[2469,2471,2473,2537];
    public static int Effect(int type)=>type switch{
        42526 or 43552 or 88263=>6732,42529 or 43555 or 88261=>6733,
        42530 or 43556 or 92458=>6734,42527 or 43554 or 92455=>6735,
        42528 or 43551 or 92456=>6736,
        _=>throw new EngineException("COMMAND_BURST_MODULE_UNSUPPORTED","Only reviewed cold combat/mining sources are admitted; expedition consumers remain unsupported.")};
    public static int ChargeGroup(int charge)=>charge switch{
        42832 or 42833 or 42834=>1774,42694 or 42695 or 42696=>1769,42838 or 42839 or 42840=>1772,42835 or 42836 or 42837=>1773,
        42829 or 42830 or 42831 or 90733=>1771,
        _=>throw new EngineException("COMMAND_BURST_CHARGE_UNSUPPORTED","This complete charge package requires unimplemented recipient state or selectors, including expedition consumers.")};
    // Source inspection must not grant native combat admission. Runtime Effect/ChargeGroup remain restricted.
    public static int SourceEffect(int type)=>type switch{
        42528 or 43551 or 92456=>6736,89608 or 89615 or 89616=>6735,_=>Effect(type)};
    public static int SourceChargeGroup(int charge)=>charge switch{
        42829 or 42830 or 42831 or 90733=>1771,89612 or 89613 or 89614=>4905,_=>ChargeGroup(charge)};
    public static void ValidateEffect(JsonElement effect,int id){
        var name=id switch{6732=>"moduleBonusWarfareLinkArmor",6733=>"moduleBonusWarfareLinkShield",6734=>"moduleBonusWarfareLinkSkirmish",6735=>"moduleBonusWarfareLinkInfo",6736=>"moduleBonusWarfareLinkMining",_=>null};
        if(name is null||SdeCompiler.Integer(effect,"_key")!=id||effect.GetProperty("name").GetString()!=name
            ||SdeCompiler.Integer(effect,"effectCategoryID")!=1||SdeCompiler.Integer(effect,"durationAttributeID")!=73
            ||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6||SdeCompiler.Integer(effect,"rangeAttributeID")!=54
            ||effect.TryGetProperty("modifierInfo",out _)||!effect.GetProperty("isWarpSafe").GetBoolean()
            ||new[]{"disallowAutoRepeat","isAssistance","isOffensive","rangeChance","electronicChance","propulsionChance"}.Any(k=>effect.GetProperty(k).GetBoolean()))
            throw new EngineException("COMMAND_BURST_SOURCE","Command activation metadata differs.");
    }
    public static void ValidateChargeEffect(JsonElement effect){
        var expected=Enumerable.Range(0,4).SelectMany(i=>new[]{ $"otherID:ItemModifier:{IdAttributes[i]}:{IdAttributes[i]}:7",$"otherID:ItemModifier:{ValueAttributes[i]}:{2596+i}:4"}).Order(StringComparer.Ordinal);
        var modifiers=SdeCompiler.Array(effect,"modifierInfo").ToArray();
        if(SdeCompiler.Integer(effect,"_key")!=6737||effect.GetProperty("name").GetString()!="chargeBonusWarfareCharge"||SdeCompiler.Integer(effect,"effectCategoryID")!=0
            ||modifiers.Any(m=>m.EnumerateObject().Count()!=5)
            ||!modifiers.Select(m=>string.Join(":",new[]{"domain","func","modifiedAttributeID","modifyingAttributeID","operation"}.Select(k=>m.GetProperty(k).ToString()))).Order(StringComparer.Ordinal).SequenceEqual(expected))
            throw new EngineException("COMMAND_BURST_SOURCE","All four charge slots require exact assignment/multiplication selectors.");
    }
    public static void ValidateNodes(DogmaItem module,DogmaItem charge){
        var effect=Effect(module.TypeId);var group=effect switch{6732=>1774,6733=>1769,6734=>1772,6736=>1771,_=>1773};
        if(module.CategoryId!=7||module.GroupId!=1770||module.Overheated||charge.CategoryId!=8||ChargeGroup(charge.TypeId)!=group||charge.GroupId!=group
            ||module.OtherId!=charge.Id||charge.OtherId!=module.Id||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==group))
            throw new EngineException("COMMAND_BURST_CHARGE_UNSUPPORTED","Reviewed charge and module family must match; complete receiver policy required.");
    }
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        ValidateNodes(module,charge);
        ValidateSourcePair(store,module,charge);
    }
    public static void ValidateSourcePair(SdeStore store,DogmaItem module,DogmaItem charge){
        var effect=SourceEffect(module.TypeId);
        var group=module.TypeId is 89608 or 89615 or 89616?4905:effect switch{6732=>1774,6733=>1769,6734=>1772,6735=>1773,6736=>1771,_=>0};
        if(module.CategoryId!=7||module.GroupId!=1770||module.Overheated||charge.CategoryId!=8||SourceChargeGroup(charge.TypeId)!=group||charge.GroupId!=group
            ||module.OtherId!=charge.Id||charge.OtherId!=module.Id||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==group))
            throw new EngineException("COMMAND_BURST_CHARGE_UNSUPPORTED","Reviewed cold source and charge group must match; static inspection does not admit recipient behavior.");
        if(store.Manifest.Source.BuildNumber!=3503375)throw new EngineException("COMMAND_BURST_SOURCE","Pinned SDE 3503375 required.");
        foreach(var (type,defaultEffect) in new[]{(module.TypeId,effect),(charge.TypeId,6737)}){
            var defaults=SdeCompiler.Array(store.Read("typeDogma",type),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
            if(defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=defaultEffect||!store.Read("types",type).GetProperty("published").GetBoolean())throw new EngineException("COMMAND_BURST_SOURCE","Published source default effect required.");
        }
        ValidateEffect(store.Read("dogmaEffects",effect),effect);ValidateChargeEffect(store.Read("dogmaEffects",6737));
    }
    public static EveCommandBurstInput Compile(SdeStore store,EveFitRequest fit,string id){
        var item=fit.Items.Single(i=>i.Id==id);
        if(!item.Online||item.Active||item.Overheated||item.Mutation is not null||item.ChargeTypeId is null)throw new EngineException("COMMAND_BURST_SELECTION","Online inactive cold unmutated loaded source required.");
        var compiled=new EveFitting(store).Compile(fit);var graph=compiled.ExportGraph().Graph;
        ValidatePair(store,graph.Items.Single(i=>i.Id=="module."+id),graph.Items.Single(i=>i.Id=="charge."+id));
        var evaluator=new DogmaEvaluator(graph);NativeCommandBurst.Evaluate(id,evaluator);
        return new(compiled.Source,id,item.TypeId,item.ChargeTypeId.Value,Effect(item.TypeId),store.Read("dogmaEffects",Effect(item.TypeId)),store.Read("dogmaEffects",6737),NativeCommandBurst.Parameters(id,evaluator.Traces())){Policy=NativeCommandBurst.PolicyFor(item.ChargeTypeId.Value)};
    }
}
