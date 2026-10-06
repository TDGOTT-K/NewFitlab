using NEngine.Core.Data;
using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveItemMutation(int BaseTypeId,int MutaplasmidTypeId,Dictionary<int,double> Attributes)
{
    public string RuleVersion { get; init; }=EveMutations.RuleVersion;
}
public sealed record EveMutationAttribute(int AttributeId,string Name,int? UnitId,double BaseValue,string BaseOrigin,double SdeMinMultiplier,double SdeMaxMultiplier,
    double MinimumValue,double MaximumValue,double Value,bool? HighIsGood)
{
    public SdeRecordSource? DirectionSource { get; init; }
    public string DirectionPolicy=>"dynamic_explicit_then_dogma_explicit_else_unknown-v1";
}
public sealed record EveMutationProjection(string InstanceId,int BaseTypeId,int ResultTypeId,int MutaplasmidTypeId,SdeRecordSource Source,IReadOnlyList<EveMutationAttribute> Attributes)
{
    public string RuleVersion=>EveMutations.RuleVersion;
    public string Verification=>"author_supplied_absolute_roll_checked_against_official_eligibility_and_bounds_not_server_item_authentication";
}
public static class EveMutations
{
    public const string RuleVersion="native-mutated-instance-v2";
    // SDE exposes decimal source numbers. Multiply their round-trip decimal values
    // exactly, then round once to the public double boundary; never add an epsilon.
    internal static double SourceProduct(double a,double b){
        static (System.Numerics.BigInteger Coefficient,int Exponent) Parts(double value){
            var text=value.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
            var e=text.IndexOfAny(['E','e']);var exponent=e<0?0:int.Parse(text[(e+1)..],System.Globalization.CultureInfo.InvariantCulture);
            var mantissa=e<0?text:text[..e];var dot=mantissa.IndexOf('.');
            if(dot>=0){exponent-=mantissa.Length-dot-1;mantissa=mantissa.Remove(dot,1);}
            return (System.Numerics.BigInteger.Parse(mantissa,System.Globalization.CultureInfo.InvariantCulture),exponent);
        }
        if(!double.IsFinite(a)||!double.IsFinite(b))return a*b;
        var x=Parts(a);var y=Parts(b);
        return double.Parse((x.Coefficient*y.Coefficient).ToString(System.Globalization.CultureInfo.InvariantCulture)+"E"+(x.Exponent+y.Exponent).ToString(System.Globalization.CultureInfo.InvariantCulture),System.Globalization.CultureInfo.InvariantCulture);
    }
    static bool Known(JsonElement row,params string[] fields)=>row.EnumerateObject().All(p=>fields.Contains(p.Name));
    public static EveMutationProjection Apply(SdeStore store,DogmaItem result,EveFitItem input)=>Apply(store,result,input.Id,input.TypeId,input.Mutation!);
    public static EveMutationProjection Apply(SdeStore store,DogmaItem result,string instanceId,int resultTypeId,EveItemMutation mutation){
        if(mutation.RuleVersion!=RuleVersion||mutation.Attributes is null||mutation.Attributes.Count is <1 or >128||mutation.Attributes.Any(p=>!double.IsFinite(p.Value)))
            throw new EngineException("EVE_MUTATION_INPUT","Versioned finite absolute rolled attributes required.");
        var (rule,values)=Resolve(store,mutation.BaseTypeId,mutation.MutaplasmidTypeId);
        if(!rule.NativeInstanceSupported)
            throw new EngineException("EVE_MUTATION_FAMILY",rule.NativeInstanceAdmission);
        if(rule.ResultTypeId!=resultTypeId)
            throw new EngineException("EVE_MUTATION_ELIGIBILITY","The mutaplasmid must map the declared base to this resulting item type.");
        var group=store.Read("types",resultTypeId).GetProperty("groupID").GetInt32();
        if(result.GroupId!=group||result.CategoryId!=store.Read("groups",group).GetProperty("categoryID").GetInt32())
            throw new EngineException("EVE_MUTATION_FAMILY","The target instance must retain the source group and category.");
        if(!mutation.Attributes.Keys.Order().SequenceEqual(rule.Attributes.Select(a=>a.AttributeId).Order()))
            throw new EngineException("EVE_MUTATION_ATTRIBUTES","Every rolled attribute must be supplied exactly once; unrelated overrides are forbidden.");
        var receipt=new List<EveMutationAttribute>();
        foreach(var a in rule.Attributes){
            var rolled=mutation.Attributes[a.AttributeId];
            if(rolled<a.MinimumValue||rolled>a.MaximumValue)
                throw new EngineException("EVE_MUTATION_BOUNDS",$"Attribute {a.AttributeId} must lie in [{a.MinimumValue:R}, {a.MaximumValue:R}] before skills and effects.");
            receipt.Add(new(a.AttributeId,a.Name,a.UnitId,a.BaseValue,a.BaseOrigin,a.SdeMinMultiplier,a.SdeMaxMultiplier,a.MinimumValue,a.MaximumValue,rolled,a.HighIsGood){DirectionSource=a.DirectionSource});
        }
        // Result-type requirements and metadata override the original. Skill requirements must not stay at T1 levels.
        foreach(var id in new[]{182,183,184,1285,1289,1290,277,278,279,1286,1287,1288})values.Remove(id);
        foreach(var pair in result.Attributes)values[pair.Key]=pair.Value;
        foreach(var attribute in receipt)values[attribute.AttributeId]=new(attribute.Value,$"mutation:{instanceId}:{mutation.BaseTypeId}:{mutation.MutaplasmidTypeId}:{attribute.AttributeId}");
        result.Attributes.Clear();foreach(var pair in values)result.Attributes.Add(pair.Key,pair.Value);
        return new(instanceId,mutation.BaseTypeId,resultTypeId,mutation.MutaplasmidTypeId,store.Source("dynamicItemAttributes",mutation.MutaplasmidTypeId),receipt);
    }
    public static EveMutationRule Inspect(SdeStore store,int baseTypeId,int mutaplasmidTypeId)=>Resolve(store,baseTypeId,mutaplasmidTypeId).Rule;
    private static (EveMutationRule Rule,Dictionary<int,DogmaValue> Values) Resolve(SdeStore store,int baseTypeId,int mutaplasmidTypeId){
        if(!store.HasTable("dynamicItemAttributes"))throw new EngineException("EVE_MUTATION_DATA_MISSING","Reimport the pinned archive with the dynamic item attribute table; old ordinary fitting queries remain supported.");
        var raw=store.Read("dynamicItemAttributes",mutaplasmidTypeId);
        DynamicItemMetadata.Validate(raw,(table,id)=>{if(!store.Contains(table,id))throw new EngineException("SDE_REFERENCE",table+":"+id);});
        if(!Known(raw,"_key","attributeIDs","inputOutputMapping")||raw.GetProperty("attributeIDs").EnumerateArray().Any(a=>!Known(a,"_key","min","max","highIsGood"))
            ||raw.GetProperty("inputOutputMapping").EnumerateArray().Any(m=>!Known(m,"applicableTypes","resultingType")))
            throw new EngineException("EVE_MUTATION_METADATA_UNSUPPORTED","Uninterpreted mutation semantics must be adapted before calculation.");
        var mapping=raw.GetProperty("inputOutputMapping").EnumerateArray().SingleOrDefault(m=>m.GetProperty("applicableTypes").EnumerateArray().Any(t=>t.GetInt32()==baseTypeId));
        if(mapping.ValueKind==JsonValueKind.Undefined)
            throw new EngineException("EVE_MUTATION_ELIGIBILITY","The mutaplasmid must map the declared base to this resulting item type.");
        var resultTypeId=mapping.GetProperty("resultingType").GetInt32();
        var resultGroup=store.Read("types",resultTypeId).GetProperty("groupID").GetInt32();
        var resultCategory=store.Read("groups",resultGroup).GetProperty("categoryID").GetInt32();
        var basis=store.Read("types",baseTypeId);var group=basis.GetProperty("groupID").GetInt32();
        if(!(resultCategory==7||resultCategory==18)||group!=resultGroup||store.Read("groups",group).GetProperty("categoryID").GetInt32()!=resultCategory)
            throw new EngineException("EVE_MUTATION_FAMILY","Generation requires an official same-group module or drone conversion.");
        // Generation is source arithmetic; effect compatibility gates native fitting, not the roll.
        var originalEffects=store.Read("typeDogma",baseTypeId).GetProperty("dogmaEffects").EnumerateArray().ToArray();
        var outputEffects=store.Read("typeDogma",resultTypeId).GetProperty("dogmaEffects").EnumerateArray().ToArray();
        static string Identity(IEnumerable<JsonElement> effects)=>Wire.Hash(effects.OrderBy(e=>e.GetProperty("effectID").GetInt32()).ToArray());
        var sameEffects=Identity(originalEffects)==Identity(outputEffects);
        // These three official damage-upgrade outputs add a declarative drone/fighter damage effect.
        // Keep it on the output node: the ordinary Dogma modifier compiler evaluates it, including
        // sourced attribute 1255 defaults or an inherited nonzero bonus. Never discard the effect.
        var addedDroneBonus=resultCategory==7&&group is 205 or 302 or 367
            &&outputEffects.Count(e=>e.GetProperty("effectID").GetInt32()==6556&&!e.GetProperty("isDefault").GetBoolean())==1
            &&Identity(originalEffects)==Identity(outputEffects.Where(e=>e.GetProperty("effectID").GetInt32()!=6556));
        var native=(resultCategory==7||resultGroup is 100 or 101)&&(sameEffects||addedDroneBonus);
        var admission=native?resultGroup==101?"native_static_mining_drone_instance_admitted_runtime_role_unsupported":"native_instance_admitted_fitting_coverage_still_required":
            "generation_only_native_effect_family_not_adapted";
        var values=store.ExplicitAttributes(baseTypeId).ToDictionary(a=>a.Key,a=>new DogmaValue(a.Value,$"typeDogma:{baseTypeId}:{a.Key}"));
        foreach(var (field,attribute) in new[]{("capacity",38),("volume",161),("mass",4)})if(basis.TryGetProperty(field,out var property)){
            var n=property.GetDouble();if(!double.IsFinite(n)||n<0||values.TryGetValue(attribute,out var existing)&&existing.Value!=n)throw new EngineException("EVE_MUTATION_BASE","Invalid or conflicting original type property.");
            values.TryAdd(attribute,new(n,$"types:{baseTypeId}:{field}"));
        }
        var ranges=raw.GetProperty("attributeIDs").EnumerateArray().ToArray();
        var receipt=new List<EveMutationRange>();
        foreach(var range in ranges.OrderBy(a=>a.GetProperty("_key").GetInt32())){
            var id=range.GetProperty("_key").GetInt32();var definition=store.Read("dogmaAttributes",id);
            if(!values.TryGetValue(id,out var original)){
                var declared=store.Attribute(baseTypeId,id,true);original=new(declared.Value,declared.Origin=="declared_attribute_default"?$"dogmaAttributes:{id}:defaultValue":$"typeDogma:{baseTypeId}:{id}");values.Add(id,original);
            }
            var min=range.GetProperty("min").GetDouble();var max=range.GetProperty("max").GetDouble();var first=SourceProduct(original.Value,min);var second=SourceProduct(original.Value,max);var lower=Math.Min(first,second);var upper=Math.Max(first,second);
            if(!double.IsFinite(lower)||!double.IsFinite(upper))
                throw new EngineException("EVE_MUTATION_BOUNDS",$"Attribute {id} must lie in [{lower:R}, {upper:R}] before skills and effects.");
            bool? direction=null;SdeRecordSource? directionSource=null;
            if(range.TryGetProperty("highIsGood",out var high)&&high.ValueKind is JsonValueKind.True or JsonValueKind.False){
                direction=high.GetBoolean();directionSource=store.Source("dynamicItemAttributes",mutaplasmidTypeId);
            }else if(definition.TryGetProperty("highIsGood",out var fallback)&&fallback.ValueKind is JsonValueKind.True or JsonValueKind.False){
                direction=fallback.GetBoolean();directionSource=store.Source("dogmaAttributes",id);
            }
            receipt.Add(new(id,definition.GetProperty("name").GetString()!,definition.TryGetProperty("unitID",out var unit)?unit.GetInt32():null,original.Value,original.Origin,min,max,lower,upper,direction){DirectionSource=directionSource});
        }
        return (new(baseTypeId,resultTypeId,mutaplasmidTypeId,store.Source("dynamicItemAttributes",mutaplasmidTypeId),store.Manifest.IndexSha256,receipt){NativeInstanceSupported=native,NativeInstanceAdmission=admission},values);
    }

}
