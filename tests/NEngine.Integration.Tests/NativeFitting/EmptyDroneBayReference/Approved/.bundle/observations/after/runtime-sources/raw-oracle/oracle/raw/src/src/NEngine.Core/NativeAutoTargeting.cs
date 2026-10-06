using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Prior paid targeted shots and nearest visible acquisition are an explicit experiment, not server AI.</summary>
public static class NativeAutoTargeting
{
    public const string Policy="experimental-fof-prior-paid-shot-nearest-visible-v1";
    public const int RangeAttribute=2700;
    public static bool Group(int group)=>group is 394 or 395 or 396;
    public static bool Is(AbilityState ability)=>ability.AutoTargetingPolicy==Policy;
    public static void ValidateSource(SdeStore store,int typeId)
    {
        var type=store.Read("types",typeId);var group=SdeCompiler.Integer(type,"groupID");
        var effects=SdeCompiler.Array(store.Read("typeDogma",typeId),"dogmaEffects");
        var source=store.Read("dogmaEffects",104);var range=store.Read("dogmaAttributes",RangeAttribute);
        if(!Group(group)||!type.GetProperty("published").GetBoolean()
            ||SdeCompiler.Integer(store.Read("groups",group),"categoryID")!=8
            ||effects.Count(e=>e.GetProperty("isDefault").GetBoolean())!=1
            ||!effects.Any(e=>SdeCompiler.Integer(e,"effectID")==104&&e.GetProperty("isDefault").GetBoolean())
            ||source.GetProperty("name").GetString()!="fofMissileLaunching"||SdeCompiler.Integer(source,"effectCategoryID")!=1
            ||!source.GetProperty("isOffensive").GetBoolean()||source.GetProperty("isAssistance").GetBoolean()
            ||source.GetProperty("guid").GetString()!="effects.MissileDeployment"||SdeCompiler.Integer(source,"distribution")!=2
            ||source.TryGetProperty("modifierInfo",out _)
            ||range.GetProperty("name").GetString()!="maxFOFTargetRange"||SdeCompiler.Integer(range,"unitID")!=1)
            throw new EngineException("AUTO_TARGETING_SOURCE","Published native automatic missile deployment and acquisition-distance source required.");
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        var charges=binding.Snapshot.Graph.Items.Where(i=>i.Online&&i.CategoryId==8&&Group(i.GroupId)).ToArray();
        var ids=charges.Select(i=>i.Id.StartsWith("charge.",StringComparison.Ordinal)?i.Id[7..]:"").Order(StringComparer.Ordinal).ToArray();
        var abilities=ship.Abilities.Where(a=>a.AutoTargetingPolicy is not null).ToArray();
        if(!ids.SequenceEqual(abilities.Select(a=>a.Id).Order(StringComparer.Ordinal))
            ||(ids.Length==0?binding.AutoTargetingPolicy is not null:binding.AutoTargetingPolicy!=Policy))
            throw new EngineException("AUTO_TARGETING_NATIVE_BINDING","Exact native automatic missile enrollment and explicit acquisition policy required.");
        var evaluator=new DogmaEvaluator(binding.Snapshot.Graph);
        foreach(var a in abilities){
            var charge=charges.Single(i=>i.Id=="charge."+a.Id);
            var module=binding.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+a.Id);
            var range=evaluator.Evaluate(charge.Id,RangeAttribute);
            if(a.AutoTargetingPolicy!=Policy||a.Mechanism!="missile"||a.MissileApplication is null||a.ReloadSettings is null
                ||module is null||module.CategoryId!=7||!module.Online||module.OtherId!=charge.Id||charge.OtherId!=module.Id
                ||module.OwnerId!=charge.OwnerId||module.ShipId!=charge.ShipId||module.Overheated||charge.Overheated
                ||range.UnitId!=1||!double.IsFinite(range.Value)||range.Value is <=0 or >1e9
                ||binding.ChargeVariants.ContainsKey(a.Id)||binding.ScriptVariants.ContainsKey(a.Id)||binding.WeaponHeat?.Variants.ContainsKey(a.Id)==true)
                throw new EngineException("AUTO_TARGETING_NATIVE_BINDING","Fixed cold reciprocal missile source and finite acquisition range required.");
        }
    }
    public static void Evaluate(ShipState ship,DogmaEvaluator evaluator)
    {
        foreach(var a in ship.Abilities.Where(Is))evaluator.Evaluate("charge."+a.Id,RangeAttribute);
    }
    public static double AcquisitionRange(ShipState ship,AbilityState ability,double flightRange)
    {
        var trace=ship.Capabilities?.NativeGraphTraces?.GetValueOrDefault("charge."+ability.Id+"/"+RangeAttribute);
        if(!Is(ability)||trace is null||trace.UnitId!=1||!double.IsFinite(trace.Value)||trace.Value is <=0 or >1e9)
            throw new EngineException("AUTO_TARGETING_RANGE","Native maximum automatic acquisition distance is unavailable.");
        return Math.Min(trace.Value,Math.Min(flightRange,ship.Capabilities!.LockRange));
    }
    public static ShipState? Select(WorldState world,ShipState ship,AbilityState ability,double flightRange)
    {
        var range=AcquisitionRange(ship,ability,flightRange);
        var history=world.ModeEventJournal??throw new EngineException("AUTO_TARGETING_HISTORY","Complete prior paid-shot evidence required.");
        var attackers=new HashSet<string>(StringComparer.Ordinal);
        // Earlier boundaries only: a same-time source sort order cannot create acquisition eligibility.
        foreach(var ev in history.Events.Where(e=>e.Kind=="Activated"&&e.TargetId==ship.Id&&e.TimeUs<world.TimeUs)){
            var source=world.Ships.SingleOrDefault(s=>s.Id==ev.SourceId);
            var weapon=source?.Abilities.SingleOrDefault(a=>a.Id==ev.EntityId);
            if(source is not null&&weapon?.Mechanism is "direct" or "spool" or "missile" or "vorton" or "doomsday" or "breacherPod")attackers.Add(source.Id);
        }
        return world.Ships.Where(s=>attackers.Contains(s.Id)&&s.Team!=ship.Team&&s.Fighter is null&&s.Observatory is null
                &&DroneSystem.InSpace(s)&&SensorSystem.Visible(world,ship.Team,s)&&!NativeJumpCloaking.Protected(s,world.TimeUs)
                &&!NativeCloaking.Hidden(s)&&(s.Position-ship.Position).Length()<=range)
            .OrderBy(s=>(s.Position-ship.Position).Length()).ThenBy(s=>s.Id,StringComparer.Ordinal).FirstOrDefault();
    }
}
