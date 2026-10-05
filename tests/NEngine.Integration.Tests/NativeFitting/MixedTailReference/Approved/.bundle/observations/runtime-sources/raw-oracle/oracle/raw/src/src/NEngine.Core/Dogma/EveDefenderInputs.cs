using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record DefenderParameters([property:JsonRequired] long CycleUs,[property:JsonRequired] long ReactivationDelayUs,
    [property:JsonRequired] double CapacitorCostGJ,[property:JsonRequired] DamageProfile Damage,
    [property:JsonRequired] double ProjectileHitpoints,[property:JsonRequired] double SpeedMetersPerSecond,
    [property:JsonRequired] long FlightLifetimeUs,[property:JsonRequired] double SignatureRadiusMeters,
    [property:JsonRequired] double DetonationRangeMeters,[property:JsonRequired] int MagazineCapacity,
    [property:JsonRequired] long ReloadUs,[property:JsonRequired] int DefenderTypeId)
{
    public double VolleyDamageHP=>AttributeEvaluator.Finite((Damage
        ??throw new EngineException("DEFENDER_PARAMETERS","Explicit Defender damage profile required.")).Components().Values.Sum());
    public double NominalFlightRangeMeters=>AttributeEvaluator.Finite(SpeedMetersPerSecond*FlightLifetimeUs/1e6);
    public string VelocityUnitBinding=>"sde_attribute37_legacy_unit11_display_m_per_s";
    public bool DisallowRepeatingActivation=>true;
}

public sealed record EveDefenderInput([property:JsonRequired] EveDataBinding Source,[property:JsonRequired] string FitHash,
    [property:JsonRequired] EveFitRequest Request,[property:JsonRequired] string ModuleId,[property:JsonRequired] int ModuleTypeId,
    [property:JsonRequired] int ChargeTypeId,[property:JsonRequired] IReadOnlyDictionary<string,DogmaTrace> Inputs,
    [property:JsonRequired] DefenderParameters Parameters)
{
    [JsonRequired] public string RuleVersion {get;init;}=EveDefenderInputs.RuleVersion;
}

/// <summary>Fixed native source inputs only; acquisition and interception require a separate explicit experiment.</summary>
public static class EveDefenderInputs
{
    public const string RuleVersion="native-defender-source-v1";
    const string ArchiveSha256="ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2";
    static readonly int[] ModuleAttributes=[6,38,51,56,604,669,1014,1298,1299,1300,1301,1544,1795];
    static readonly int[] ChargeAttributes=[9,37,108,114,116,117,118,137,161,281,552];

    static void Id(string id)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Contains('/'))throw new EngineException("DEFENDER_INPUT","A fitting module instance identity is required.");
    }
    static bool Number(JsonElement e,string key,int value)=>e.TryGetProperty(key,out var p)
        &&p.ValueKind==JsonValueKind.Number&&p.TryGetInt32(out var n)&&n==value;
    static bool Text(JsonElement e,string key,string value)=>e.TryGetProperty(key,out var p)
        &&p.ValueKind==JsonValueKind.String&&p.GetString()==value;
    static bool False(JsonElement e,string key)=>e.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.False;

    static void Metadata(SdeStore store,DogmaGraph graph,string id)
    {
        var module=graph.Items.Single(i=>i.Id=="module."+id);var charge=graph.Items.Single(i=>i.Id=="charge."+id);
        EveDefenderStock.ValidatePair(store,module,charge);
        foreach(var (item,effect,name,package) in new[]{(module,101,"useMissiles",new[]{12,16,101}),
            (charge,103,"defenderMissileLaunching",new[]{103})}){
            var type=store.Read("types",item.TypeId);var source=store.Read("dogmaEffects",effect);
            var references=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects");
            var defaults=references.Where(r=>r.GetProperty("isDefault").GetBoolean()).ToArray();
            if(!type.GetProperty("published").GetBoolean()||SdeCompiler.Integer(type,"groupID")!=item.GroupId
                ||SdeCompiler.Integer(store.Read("groups",item.GroupId),"categoryID")!=item.CategoryId
                ||!references.Select(r=>SdeCompiler.Integer(r,"effectID")).Order().SequenceEqual(package.Order())
                ||defaults.Length!=1||!Number(defaults[0],"effectID",effect)||!Number(source,"_key",effect)
                ||!Number(source,"effectCategoryID",1)||!Text(source,"name",name)||!Text(source,"guid","")
                ||new[]{"disallowAutoRepeat","electronicChance","isAssistance","isOffensive","isWarpSafe","propulsionChance","rangeChance"}.Any(k=>!False(source,k))
                ||source.TryGetProperty("modifierInfo",out _)
                ||new[]{"rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>source.TryGetProperty(k,out _))
                ||effect==101&&(!Number(source,"durationAttributeID",51)||!Number(source,"dischargeAttributeID",6))
                ||effect==103&&(source.TryGetProperty("durationAttributeID",out _)||source.TryGetProperty("dischargeAttributeID",out _)))
                throw new EngineException("DEFENDER_METADATA","Complete native launcher and defensive deployment identities required.");
        }
        var skill=store.Read("types",3323);var skillDogma=store.Read("typeDogma",3323);
        var skillEffects=SdeCompiler.Array(skillDogma,"dogmaEffects");
        var skillDefaults=skillEffects.Where(r=>r.GetProperty("isDefault").GetBoolean()).ToArray();
        if(!skill.GetProperty("published").GetBoolean()||SdeCompiler.Integer(store.Read("groups",SdeCompiler.Integer(skill,"groupID")),"categoryID")!=16
            ||!skillEffects.Select(r=>SdeCompiler.Integer(r,"effectID")).Order().SequenceEqual(new[]{132,6843,6844})
            ||skillDefaults.Length!=1||!Number(skillDefaults[0],"effectID",132)||store.ExplicitAttributes(3323).GetValueOrDefault(547)!=10)
            throw new EngineException("DEFENDER_METADATA","Pinned Defender skill and complete source effect package required.");
        foreach(var (effect,domain,function,from,target,operation) in new[]{
            (6843,"itemID","ItemModifier",280,547,0),(6844,"charID","OwnerRequiredSkillModifier",547,37,6)}){
            var source=store.Read("dogmaEffects",effect);var modifiers=SdeCompiler.Array(source,"modifierInfo").ToArray();
            if(!Number(source,"_key",effect)||!Number(source,"effectCategoryID",0)||modifiers.Length!=1
                ||!Text(modifiers[0],"domain",domain)||!Text(modifiers[0],"func",function)
                ||!Number(modifiers[0],"modifyingAttributeID",from)||!Number(modifiers[0],"modifiedAttributeID",target)
                ||!Number(modifiers[0],"operation",operation)||modifiers[0].TryGetProperty("groupID",out _)
                ||(effect==6844?!Number(modifiers[0],"skillTypeID",3323):modifiers[0].TryGetProperty("skillTypeID",out _)))
                throw new EngineException("DEFENDER_METADATA","Exact native skill-level and required-skill velocity modifier signatures required.");
        }
    }

    public static EveDefenderInput Compile(SdeStore store,EveFitRequest request,string id)
    {
        Id(id);
        if(store is null||request is null||request.Items is null||request.Boosters is null
            ||store.Manifest.Source.BuildNumber!=3503375||store.Manifest.Source.Sha256!=ArchiveSha256||request.BuildNumber!=3503375)
            throw new EngineException("DEFENDER_INPUT","Pinned3503375 native fitting required.");
        var fit=Wire.Clone(request);var candidates=fit.Items.Where(i=>i is not null&&i.Id==id).ToArray();
        if(candidates.Length!=1||fit.Items.Any(i=>i is null||i.Overheated)||fit.Boosters.Count!=0)
            throw new EngineException("DEFENDER_INPUT","One fixed cold module and no timed boosters required.");
        var item=candidates[0];
        if(!item.Online||item.Active||item.ChargeTypeId is null||item.Mutation is not null)
            throw new EngineException("DEFENDER_INPUT","Cold online inactive loaded native Defender required.");
        if(!EveDefenderStock.Pair(item.TypeId,item.ChargeTypeId.Value))
            throw new EngineException("EVE_DEFENDER_CHARGE","Only the pinned Defender launcher and charge pair is admitted.");
        var compiled=new EveFitting(store).Compile(fit);var graph=compiled.ExportGraph().Graph;
        Metadata(store,graph,id);var parameters=Read(graph,id);var traces=Evaluate(id,new DogmaEvaluator(graph));
        return new(compiled.Source,compiled.FitHash,fit,id,item.TypeId,item.ChargeTypeId.Value,traces,parameters);
    }

    public static void Verify(SdeStore store,EveDefenderInput input)
    {
        if(input is null||input.RuleVersion!=RuleVersion||input.Request is null||input.Source is null
            ||input.Inputs is null||input.Inputs.Any(p=>p.Value is null)||input.Parameters is null||input.Parameters.Damage is null)
            throw new EngineException("DEFENDER_BINDING","Complete versioned source receipt required.");
        string expected,actual;
        try{
            expected=Wire.Hash(Compile(store,input.Request,input.ModuleId));
            actual=Wire.Hash(input);
        }
        catch(EngineException){throw new EngineException("DEFENDER_BINDING","Receipt does not reconstruct a valid native Defender source.");}
        catch(JsonException){throw new EngineException("DEFENDER_BINDING","Receipt must have a serializable bounded source structure.");}
        catch(ArgumentException){throw new EngineException("DEFENDER_BINDING","Receipt must contain only serializable finite source values.");}
        if(expected!=actual)
            throw new EngineException("DEFENDER_BINDING","Defender source, fitting identity, dependencies or parameters differ from reconstruction.");
    }

    public static IReadOnlyDictionary<string,DogmaTrace> Evaluate(string id,DogmaEvaluator evaluator)
    {
        Id(id);var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);
        var pending=new Queue<string>(ModuleAttributes.Select(a=>"module."+id+"/"+a)
            .Concat(ChargeAttributes.Select(a=>"charge."+id+"/"+a)));
        while(pending.TryDequeue(out var key)){
            if(traces.ContainsKey(key))continue;
            var slash=key.LastIndexOf('/');var trace=evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],CultureInfo.InvariantCulture));
            traces.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
        }
        return traces;
    }

    public static DefenderParameters Read(DogmaGraph graph,string id)
    {
        Id(id);var module=graph.Items.SingleOrDefault(i=>i.Id=="module."+id);var charge=graph.Items.SingleOrDefault(i=>i.Id=="charge."+id);
        var hull=graph.Items.SingleOrDefault(i=>i.Id=="ship");
        if(module is null||charge is null||hull is null||!EveDefenderStock.Pair(module.TypeId,charge.TypeId)
            ||module.CategoryId!=7||module.GroupId!=512||charge.CategoryId!=8||charge.GroupId!=88||hull.CategoryId!=6
            ||module.OtherId!=charge.Id||charge.OtherId!=module.Id||module.OwnerId!=charge.OwnerId||module.OwnerId!=hull.OwnerId
            ||module.ShipId!="ship"||charge.ShipId!="ship"||module.LocationId!="ship"||charge.LocationId!=module.Id
            ||module.RequiredSkills.GetValueOrDefault(3323)!=1||charge.RequiredSkills.GetValueOrDefault(3323)!=1)
            throw new EngineException("EVE_DEFENDER_CHARGE","Source-qualified reciprocal native Defender pair, hull and required-skill selectors required.");
        if(!module.Online||!charge.Online||module.Overheated||charge.Overheated)
            throw new EngineException("DEFENDER_INPUT","Online cold Defender graph required.");
        foreach(var (attribute,name,unit) in new (int,string,int?)[]{
            (6,"capacitorNeed",114),(9,"hp",113),(37,"maxVelocity",11),(38,"capacity",9),(51,"speed",101),
            (56,"chargeRate",null),(108,"detonationRange",1),(114,"emDamage",113),(116,"explosiveDamage",113),
            (117,"kineticDamage",113),(118,"thermalDamage",113),(137,"launcherGroup",115),(161,"volume",9),
            (281,"explosionDelay",101),(552,"signatureRadius",1),(604,"chargeGroup1",115),(669,"moduleReactivationDelay",101),
            (1014,"disallowRepeatingActivation",137),(1298,"canFitShipGroup01",115),(1299,"canFitShipGroup02",115),
            (1300,"canFitShipGroup03",115),(1301,"canFitShipGroup04",115),(1544,"maxGroupFitted",null),(1795,"reloadTime",101)})
            if(!graph.Definitions.TryGetValue(attribute,out var definition)||definition.Name!=name||definition.UnitId!=unit)
                throw new EngineException("DEFENDER_ATTRIBUTE","Reviewed native parameter names and units required: "+attribute);
        var evaluator=new DogmaEvaluator(graph);var traces=Evaluate(id,evaluator);
        double Value(DogmaItem item,int attribute,bool positive=true){
            var trace=traces[item.Id+"/"+attribute];
            if(!item.Attributes.ContainsKey(attribute)||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)
                ||trace.Value<0||trace.Value>1e9||positive&&trace.Value==0)
                throw new EngineException("DEFENDER_ATTRIBUTE","Explicit finite bounded native Defender parameter required: "+trace.Key);
            return trace.Value;
        }
        double Default(int attribute,double expected,bool stackable){
            var trace=traces[charge.Id+"/"+attribute];var definition=graph.Definitions[attribute];
            if(charge.Attributes.ContainsKey(attribute)||definition.DefaultValue!=expected||definition.Stackable!=stackable
                ||definition.MinAttributeId is not null||definition.MaxAttributeId is not null
                ||trace.Origin!="declared_dogma_default"||trace.BaseValue!=expected||trace.Value!=expected
                ||trace.Dependencies.Count!=0||trace.Steps.Count!=0)
                throw new EngineException("DEFENDER_DEFAULT","Exact source-declared absent attribute default required: "+trace.Key);
            return trace.Value;
        }
        if(Value(module,56)!=1||Value(module,1014)!=1||Value(module,1544)!=1||Value(module,604)!=88||Value(charge,137)!=512
            ||Value(module,1298)!=420||Value(module,1299)!=541||Value(module,1300)!=1534||Value(module,1301)!=1305
            ||!new[]{420,541,1534,1305}.Contains(hull.GroupId))
            throw new EngineException("DEFENDER_ATTRIBUTE","Fixed one-charge nonrepeating native pair and source-declared hull classes required.");
        long Us(double milliseconds){
            var value=milliseconds*1000;
            if(!double.IsFinite(value)||value<1000||value>3_600_000_000d)
                throw new EngineException("DEFENDER_TIME","Native timing within the supported millisecond-to-hour bounds required.");
            return checked((long)Math.Round(value));
        }
        var damage=new DamageProfile(Value(charge,114,false),Value(charge,116,false),Value(charge,117,false),Value(charge,118,false));
        var volley=AttributeEvaluator.Finite(damage.Components().Values.Sum());
        if(volley<=0||volley>1e9)throw new EngineException("DEFENDER_ATTRIBUTE","Positive bounded defensive payload required.");
        // The five-second cycle and post-deactivation delay remain separate source clocks.
        var parameters=new DefenderParameters(Us(Value(module,51)),Us(Value(module,669)),Value(module,6,false),damage,
            Value(charge,9),Value(charge,37),Us(Value(charge,281)),Default(552,100,false),Default(108,0,true),
            EveReload.MagazineCharges(Value(module,38),Value(charge,161)),Us(Value(module,1795)),charge.TypeId);
        if(parameters.MagazineCapacity!=10||parameters.NominalFlightRangeMeters<=0||parameters.NominalFlightRangeMeters>1e9)
            throw new EngineException("DEFENDER_ATTRIBUTE","Pinned ten-round magazine and bounded source flight distance required.");
        return parameters;
    }
}
