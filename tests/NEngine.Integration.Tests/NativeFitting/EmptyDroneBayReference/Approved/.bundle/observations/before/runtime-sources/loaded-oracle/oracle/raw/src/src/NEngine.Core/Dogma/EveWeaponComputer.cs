using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveWeaponComputerInput(string ModuleId,int TypeId,int EffectId,CapacitorConsumer Activation,Dictionary<EffectChannel,double> Bonuses);
public static class EveWeaponComputer
{
    public static bool Recognized(int effect)=>effect is 4559 or 6135;
    public static (EffectChannel Channel,int Source,int Target,int Unit)[] Mappings(int effect)=>effect switch{
        4559=>[(EffectChannel.TurretFalloff,349,158,105),(EffectChannel.TurretOptimal,351,54,105),(EffectChannel.TurretTracking,767,160,105)],
        6135=>[(EffectChannel.MissileFlightSpeed,547,37,105),(EffectChannel.MissileFlightTime,596,281,121),(EffectChannel.MissileExplosionVelocity,847,653,105),(EffectChannel.MissileExplosionRadius,848,654,105)],
        _=>throw new EngineException("WEAPON_COMPUTER_EFFECT","Admitted weapon computer effect required.")};
    public static bool GuidanceMappingMatches(int effect,int source,int target)=>effect switch{
        6135=>Mappings(6135).Any(m=>m.Source==source&&m.Target==target),
        6110=>(source,target)==(547,37),6111=>(source,target)==(596,281),
        6112=>(source,target)==(848,654),6113=>(source,target)==(847,653),_=>false};
    // Loaded charges are nested below launchers, but participate in ship-location guidance modifiers.
    public static DogmaItem[] Targets(DogmaGraph graph,string shipId,int effect){
        var skill=effect==4559?3300:effect==6135?3319:throw new EngineException("WEAPON_COMPUTER_EFFECT","Admitted weapon computer effect required.");
        return effect==6135?EveSemanticTargets.MountedMissiles(graph,shipId,skill):graph.Items.Where(i=>i.LocationId==shipId&&i.RequiredSkills.ContainsKey(skill)).ToArray();
    }
    public static bool IsModule(SdeStore store,int type)=>SdeCompiler.Array(store.Read("typeDogma",type),"dogmaEffects").Any(e=>Recognized(SdeCompiler.Integer(e,"effectID")));
    public static EveWeaponComputerInput Compile(SdeStore store,EveFitItem item,EveFitAnalysis baseline,EveFitAnalysis active,DogmaGraph graph){
        var consumer=active.Capacitor?.Consumers.SingleOrDefault(c=>c.InstanceId==item.Id);
        if(consumer is null||!Recognized(consumer.EffectId)||!item.Online||item.Overheated)throw new EngineException("WEAPON_COMPUTER_SELECTION","Online cold weapon computer required.");
        foreach(var fit in new[]{baseline,active})if(!fit.StaticCoverageComplete||fit.Errors.Count!=0||fit.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))throw new EngineException("WEAPON_COMPUTER_FIT","Covered resource-valid fitting required.");
        var effect=store.Read("dogmaEffects",consumer.EffectId);var mappings=Mappings(consumer.EffectId);var skill=consumer.EffectId==4559?3300:3319;
        if(SdeCompiler.Integer(effect,"effectCategoryID")!=1||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isOffensive","isAssistance"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=System.Text.Json.JsonValueKind.False))throw new EngineException("WEAPON_COMPUTER_METADATA","Weapon computer activation metadata differs.");
        var modifiers=SdeCompiler.Array(effect,"modifierInfo").ToArray();
        if(modifiers.Length!=mappings.Length||mappings.Any(m=>modifiers.Count(v=>v.GetProperty("domain").GetString()=="shipID"&&v.GetProperty("func").GetString()=="LocationRequiredSkillModifier"&&SdeCompiler.Integer(v,"operation")==6&&SdeCompiler.Integer(v,"skillTypeID")==skill&&SdeCompiler.Integer(v,"modifyingAttributeID")==m.Source&&SdeCompiler.Integer(v,"modifiedAttributeID")==m.Target)!=1))throw new EngineException("WEAPON_COMPUTER_METADATA","Weapon computer receiver modifiers differ.");
        var allowed=Targets(graph,"ship",consumer.EffectId).SelectMany(i=>mappings.Select(m=>i.Id+"/"+m.Target)).ToHashSet();
        // Include sourced derived attributes (for example turret barrageFalloff aliases falloff).
        bool expanded;do{expanded=false;foreach(var (key,trace) in active.Attributes)if(!allowed.Contains(key)&&trace.Dependencies.Any(allowed.Contains)){allowed.Add(key);expanded=true;}}while(expanded);
        EveWeaponBatteryAdapter.RequireFixedAttributes(baseline,active,"WEAPON_COMPUTER_SCOPE",allowed);
        var bonuses=mappings.ToDictionary(m=>m.Channel,m=>{var t=active.Attributes["module."+item.Id+"/"+m.Source];if(t.UnitId!=m.Unit||!double.IsFinite(t.Value)||t.Value is < -100 or >1000||m.Channel!=EffectChannel.MissileExplosionRadius&&t.Value<0)throw new EngineException("WEAPON_COMPUTER_VALUE","Bounded native computer percentage required.");return t.Value;});
        if(consumer.CycleSeconds is <.001 or >3600||consumer.CapacitorPerCycle is <0 or >1e9)throw new EngineException("WEAPON_COMPUTER_ACTIVATION","Bounded native activation required.");
        return new(item.Id,item.TypeId,consumer.EffectId,consumer,bonuses);
    }
}
