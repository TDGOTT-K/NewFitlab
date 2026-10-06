using System.Globalization;
using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record BreacherPodParameters(long CycleUs,double CapacitorCostGJ,double RangeMeters,
    double SpeedMetersPerSecond,long FlightLifetimeUs,double ProjectileHitpoints,double SignatureRadiusMeters,
    int MagazineCapacity,long ReloadUs,int PodTypeId,long DurationUs,double DamageCapPerSecond,double HpPercentagePerSecond)
{
    public double DetonationRangeMeters { get; init; }
    public string PercentageUnitBinding=>"sde_attribute5737_unit105_percent_divide_by_100";
    public string VelocityUnitBinding=>"sde_attribute37_legacy_unit11_display_m_per_s";
    public bool DisallowRepeatingActivation=>true;
}

public sealed record EveBreacherPodInput(EveDataBinding Source,string FitHash,EveFitRequest Request,
    string ModuleId,int ModuleTypeId,int ChargeTypeId,IReadOnlyDictionary<string,DogmaTrace> Inputs,
    BreacherPodParameters Parameters)
{
    public string RuleVersion { get; init; }=EveBreacherPod.RuleVersion;
}

/// <summary>Source parameters only; hit timing, HP sampling and DoT settlement require an explicit runtime policy.</summary>
public static class EveBreacherPod
{
    public const string RuleVersion="native-breacher-pod-source-v1";
    static readonly int[] ModuleAttributes=[6,38,51,56,128,604,1014,1795,5745];
    static readonly int[] ChargeAttributes=[9,37,108,128,137,161,281,552,5735,5736,5737];

    static void Id(string id)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Contains('/'))
            throw new EngineException("BREACHER_INPUT","A fitting module instance identity is required.");
    }
    static bool Pair(int module,int charge)=>module==85084&&charge==85088||module==85085&&charge==85089;
    static bool Number(JsonElement e,string key,int value)=>e.TryGetProperty(key,out var p)
        &&p.ValueKind==JsonValueKind.Number&&p.TryGetInt32(out var n)&&n==value;
    static bool Text(JsonElement e,string key,string value)=>e.TryGetProperty(key,out var p)
        &&p.ValueKind==JsonValueKind.String&&p.GetString()==value;
    static bool False(JsonElement e,string key)=>e.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.False;

    static void Metadata(SdeStore store,DogmaGraph graph,string id)
    {
        var module=graph.Items.Single(i=>i.Id=="module."+id);
        var charge=graph.Items.Single(i=>i.Id=="charge."+id);
        EveBreacherPodLoading.ValidatePair(store,module,charge);
        foreach(var (item,effect,category,name,package) in new[]{
            (module,101,1,"useMissiles",new[]{12,16,101}),
            (charge,12174,2,"dotMissileLaunching",new[]{12174})}){
            var type=store.Read("types",item.TypeId);
            var references=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects");
            var defaults=references.Where(r=>r.GetProperty("isDefault").GetBoolean()).ToArray();
            var source=store.Read("dogmaEffects",effect);
            if(!type.GetProperty("published").GetBoolean()||SdeCompiler.Integer(type,"groupID")!=item.GroupId
                ||SdeCompiler.Integer(store.Read("groups",item.GroupId),"categoryID")!=item.CategoryId
                ||!references.Select(r=>SdeCompiler.Integer(r,"effectID")).Order().SequenceEqual(package.Order())
                ||defaults.Length!=1||!Number(defaults[0],"effectID",effect)
                ||!Number(source,"_key",effect)||!Number(source,"effectCategoryID",category)||!Text(source,"name",name)
                ||new[]{"disallowAutoRepeat","electronicChance","isAssistance","isWarpSafe","propulsionChance","rangeChance"}.Any(k=>!False(source,k))
                ||!source.TryGetProperty("isOffensive",out var offensive)||offensive.ValueKind!=(effect==12174?JsonValueKind.True:JsonValueKind.False)
                ||source.TryGetProperty("modifierInfo",out _)
                ||new[]{"rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>source.TryGetProperty(k,out _))
                ||effect==101&&(!Number(source,"durationAttributeID",51)||!Number(source,"dischargeAttributeID",6)||!Text(source,"guid",""))
                ||effect==12174&&(!Text(source,"guid","effects.MissileDeployment")
                    ||source.TryGetProperty("durationAttributeID",out _)||source.TryGetProperty("dischargeAttributeID",out _)))
                throw new EngineException("BREACHER_METADATA","Complete source-declared native launcher and DoT deployment identities required.");
        }
    }

    static DogmaAttribute Definition(SdeStore store,int id)
    {
        var r=store.Read("dogmaAttributes",id);
        return new(id,r.GetProperty("name").GetString()!,r.TryGetProperty("unitID",out var u)?u.GetInt32():null,
            r.TryGetProperty("defaultValue",out var d)?d.GetDouble():null,r.GetProperty("stackable").GetBoolean()){
            MinAttributeId=r.TryGetProperty("minAttributeID",out var min)?min.GetInt32():null,
            MaxAttributeId=r.TryGetProperty("maxAttributeID",out var max)?max.GetInt32():null};
    }

    public static EveBreacherPodInput Compile(SdeStore store,EveFitRequest request,string id)
    {
        Id(id);
        if(request is null||request.Items is null||request.Boosters is null
            ||store.Manifest.Source.BuildNumber!=3503375||request.BuildNumber!=3503375)
            throw new EngineException("BREACHER_INPUT","Pinned3503375 native fitting required.");
        var fit=Wire.Clone(request);var candidates=fit.Items.Where(i=>i is not null&&i.Id==id).ToArray();
        if(candidates.Length!=1||fit.Items.Any(i=>i is null||i.Overheated)||fit.Boosters.Count!=0)
            throw new EngineException("BREACHER_INPUT","One fixed cold module and no timed boosters required.");
        var input=candidates[0];
        if(!input.Online||input.Active||input.ChargeTypeId is null||input.Mutation is not null)
            throw new EngineException("BREACHER_INPUT","Cold online inactive loaded native Breacher launcher required.");
        if(!Pair(input.TypeId,input.ChargeTypeId.Value))
            throw new EngineException("EVE_BREACHER_POD_PAIR","Only the source-declared small or medium SCARAB launcher pair is admitted.");
        var compiled=new EveFitting(store).Compile(fit);var graph=compiled.ExportGraph().Graph;
        // An inactive fitting can compact away activation-cost defaults. Restore definitions from SDE, never numeric substitutes.
        var pending=new Queue<int>(ModuleAttributes.Concat(ChargeAttributes));
        while(pending.TryDequeue(out var attribute)){
            if(graph.Definitions.ContainsKey(attribute))continue;
            var definition=Definition(store,attribute);graph.Definitions.Add(attribute,definition);
            foreach(var bound in new[]{definition.MinAttributeId,definition.MaxAttributeId})if(bound is int reference)pending.Enqueue(reference);
        }
        Metadata(store,graph,id);
        var parameters=Read(graph,id);var traces=Evaluate(id,new DogmaEvaluator(graph));
        return new(compiled.Source,compiled.FitHash,fit,id,input.TypeId,input.ChargeTypeId.Value,traces,parameters);
    }

    public static void Verify(SdeStore store,EveBreacherPodInput input)
    {
        if(input is null||input.RuleVersion!=RuleVersion||input.Request is null||input.Source is null
            ||input.Inputs is null||input.Parameters is null)
            throw new EngineException("BREACHER_BINDING","Complete versioned source receipt required.");
        EveBreacherPodInput rebuilt;
        try{rebuilt=Compile(store,input.Request,input.ModuleId);}
        catch(EngineException){throw new EngineException("BREACHER_BINDING","Receipt request does not reconstruct a valid native Breacher source.");}
        if(Wire.Hash(rebuilt)!=Wire.Hash(input))
            throw new EngineException("BREACHER_BINDING","Breacher source, fitting identity, dependencies or parameters differ from reconstruction.");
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

    public static BreacherPodParameters Read(DogmaGraph graph,string id)
    {
        Id(id);var evaluator=new DogmaEvaluator(graph);
        var module=graph.Items.SingleOrDefault(i=>i.Id=="module."+id);
        var charge=graph.Items.SingleOrDefault(i=>i.Id=="charge."+id);
        var hull=graph.Items.SingleOrDefault(i=>i.Id=="ship");
        if(module is null||charge is null||hull is null||!Pair(module.TypeId,charge.TypeId)
            ||module.CategoryId!=7||module.GroupId!=4807||charge.CategoryId!=8||charge.GroupId!=4808||hull.CategoryId!=6
            ||module.OtherId!=charge.Id||charge.OtherId!=module.Id||module.OwnerId!=charge.OwnerId
            ||module.ShipId!="ship"||charge.ShipId!="ship"||module.LocationId!="ship"||charge.LocationId!=module.Id
            ||!module.RequiredSkills.TryGetValue(86260,out var required)||required!=(module.TypeId==85084?1:2)
            ||charge.RequiredSkills.GetValueOrDefault(86260)!=required
            ||!module.Attributes.TryGetValue(1302,out var allowedHull)||allowedHull.Value!=hull.TypeId)
            throw new EngineException("EVE_BREACHER_POD_PAIR","Source-qualified reciprocal native SCARAB pair, hull and skill selectors required.");
        if(!module.Online||!charge.Online||module.Overheated||charge.Overheated)
            throw new EngineException("BREACHER_INPUT","Online cold Breacher graph required.");
        foreach(var (attribute,name,unit) in new (int,string,int?)[]{
            (6,"capacitorNeed",114),(9,"hp",113),(37,"maxVelocity",11),(38,"capacity",9),(51,"speed",101),
            (56,"chargeRate",null),(108,"detonationRange",1),(128,"chargeSize",117),(137,"launcherGroup",115),
            (161,"volume",9),(281,"explosionDelay",101),(552,"signatureRadius",1),(604,"chargeGroup1",115),
            (1014,"disallowRepeatingActivation",137),(1795,"reloadTime",101),(5735,"dotDuration",101),
            (5736,"dotMaxDamagePerTick",113),(5737,"dotMaxHPPercentagePerTick",105),(5745,"validTargetWhitelist",null)})
            if(!graph.Definitions.TryGetValue(attribute,out var definition)||definition.Name!=name||definition.UnitId!=unit)
                throw new EngineException("BREACHER_ATTRIBUTE","Reviewed native parameter names and units required: "+attribute);
        var traces=Evaluate(id,evaluator);
        double ReadValue(DogmaItem item,int attribute,bool positive=true){
            var trace=traces[item.Id+"/"+attribute];
            if(!item.Attributes.ContainsKey(attribute)||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)
                ||trace.Value<0||positive&&trace.Value==0)
                throw new EngineException("BREACHER_ATTRIBUTE","Explicit finite native Breacher parameter required: "+trace.Key);
            return trace.Value;
        }
        double Default(DogmaItem item,int attribute,double expected){
            var trace=traces[item.Id+"/"+attribute];
            if(item.Attributes.ContainsKey(attribute)||graph.Definitions[attribute].DefaultValue!=expected
                ||trace.Origin!="declared_dogma_default"||trace.BaseValue!=expected||!double.IsFinite(trace.Value)||trace.Value<0)
                throw new EngineException("BREACHER_DEFAULT","Exact source-declared default binding required: "+trace.Key);
            return trace.Value;
        }
        if(ReadValue(module,56)!=1||ReadValue(module,1014)!=1||ReadValue(module,604)!=4808
            ||ReadValue(charge,137)!=4807||ReadValue(module,128)!=required||ReadValue(charge,128)!=required
            ||ReadValue(module,5745)!=BreacherPodTargets.TypeListId)
            throw new EngineException("BREACHER_ATTRIBUTE","Single-charge manual activation, compatible size/group and pinned whitelist required.");
        long Microseconds(double milliseconds){
            var value=milliseconds*1000;
            if(!double.IsFinite(value)||value<1||value>3_600_000_000d)
                throw new EngineException("BREACHER_TIME","Positive native timing within the supported one-hour bound required.");
            return checked((long)Math.Round(value));
        }
        var cycle=Microseconds(ReadValue(module,51));var reload=Microseconds(ReadValue(module,1795));
        var flightMs=ReadValue(charge,281);var flight=Microseconds(flightMs);var duration=Microseconds(ReadValue(charge,5735));
        var speed=ReadValue(charge,37);var range=AttributeEvaluator.Finite(speed*flightMs/1000);
        var hp=ReadValue(charge,9);var signature=Default(charge,552,100);var cost=Default(module,6,0);
        var cap=ReadValue(charge,5736);var percent=ReadValue(charge,5737);
        if(range<=0||signature<=0||cost>1e9||hp>1e9||cap>1e9||percent>100)
            throw new EngineException("BREACHER_ATTRIBUTE","Bounded physical and DoT source parameters required.");
        BreacherPodTargets.VerifySource();
        return new(cycle,cost,range,speed,flight,hp,signature,
            EveReload.MagazineCharges(ReadValue(module,38),ReadValue(charge,161)),reload,charge.TypeId,duration,cap,percent){
            DetonationRangeMeters=ReadValue(charge,108)};
    }
}
