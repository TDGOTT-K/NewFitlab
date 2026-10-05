using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public static partial class NativeBurstProjector
{
    public const string Policy="native_burst_projector_warning_end_ship_snapshot_detached_manual_cycle_experiment_v1";
    public static bool ReviewedType(int typeId)=>typeId is 40635 or 40636 or 40698 or 40699 or 40697 or 40696 or 27678;
    public static int EffectId(int typeId)=>typeId switch{
        40635=>6476,40636=>6477,40698=>6478,40699=>6479,40697=>6481,40696=>6482,27678=>6513,
        _=>throw new EngineException("NATIVE_BURST_PROJECTOR_SELECTION","Only the seven reviewed native burst projector types are admitted.")};
    public static bool Manages(NativeMotionBinding native,string id)=>native.BurstProjectors.ContainsKey(id);
    public static bool Is(WorldState world,ShipState ship,AbilityState ability)=>ability.Mechanism=="burstProjector"
        &&world.FittingGraphs.GetValueOrDefault(ship.Id) is {} native&&Manages(native,ability.Id);

    static void SourceNeed([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok,string message)
    {
        if(!ok)throw new EngineException("NATIVE_BURST_PROJECTOR_BINDING",message);
    }
    static (EffectChannel Channel,int Attribute,int? Unit)[] SourceChannels(int effectId)=>effectId switch{
        6476=>[(EffectChannel.MaxSpeed,20,124)],
        6478=>[(EffectChannel.SignatureRadius,554,124)],
        6479=>[(EffectChannel.TurretFalloff,349,105),(EffectChannel.TurretOptimal,351,105),(EffectChannel.TurretTracking,767,105),
            (EffectChannel.MissileFlightSpeed,547,105),(EffectChannel.MissileFlightTime,596,121),
            (EffectChannel.MissileExplosionVelocity,847,105),(EffectChannel.MissileExplosionRadius,848,105)],
        6481=>[(EffectChannel.LockRange,309,105),(EffectChannel.ScanResolution,566,105)],
        6513=>[(EffectChannel.RadarStrength,241,null),(EffectChannel.LadarStrength,239,null),
            (EffectChannel.MagnetometricStrength,240,null),(EffectChannel.GravimetricStrength,238,null)],
        6477 or 6482=>[],
        _=>throw new EngineException("NATIVE_BURST_PROJECTOR_SELECTION","Unreviewed burst projector source effect.")};
    static int SourceResistance(int effectId)=>effectId switch{6476=>2115,6477=>2045,6478=>2114,6479=>2113,6481=>2112,6513=>2253,_=>0};
    static IEnumerable<int> SourceAttributes(int effectId)=>new[]{6,EveBurstProjector.DurationAttribute(effectId),54,713,714,2262,2279,2281,1014,2269,2429,2430}
        .Concat(effectId==6477?new[]{97}:new[]{2280}).Concat(SourceResistance(effectId)==0?Array.Empty<int>():[2138])
        .Concat(SourceChannels(effectId).Select(c=>c.Attribute));
    static void SourceEvaluate(string id,int effectId,DogmaEvaluator evaluator)
    {
        foreach(var attribute in SourceAttributes(effectId))evaluator.Evaluate("module."+id,attribute);
    }
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator)
    {
        foreach(var (id,input) in binding.BurstProjectors)SourceEvaluate(id,input.EffectId,evaluator);
    }
    public static NativeBurstProjectorParameters Parameters(string id,int effectId,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        double Read(int attribute,int? unit)
        {
            if(!traces.TryGetValue("module."+id+"/"+attribute,out var trace)||trace.UnitId!=unit
                ||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value))
                throw new EngineException("NATIVE_BURST_PROJECTOR_INPUT","An explicit finite unit-correct projector source is required: "+id+"/"+attribute);
            return trace.Value;
        }
        long Time(int attribute,bool positive)
        {
            var milliseconds=Read(attribute,101);
            if(milliseconds is <0 or >3600000||positive&&milliseconds<1)
                throw new EngineException("NATIVE_BURST_PROJECTOR_INPUT","Bounded projector cycle, warning and duration inputs are required.");
            return checked((long)Math.Round(milliseconds*1000));
        }
        var cycle=Time(EveBurstProjector.DurationAttribute(effectId),true);var warning=Time(2262,false);
        long? duration=effectId==6477?null:Time(2280,true);
        var range=Read(54,1);var radius=Read(2279,1);var capacitor=Read(6,114);var fuelType=Read(713,116);var fuelUnits=Read(714,138);
        var signatureReference=Read(2281,1);
        if(new[]{range,radius,capacitor,signatureReference}.Any(v=>v is <0 or >1e9)
            ||fuelType is <1 or >int.MaxValue||fuelType!=Math.Truncate(fuelType)||fuelUnits is <1 or >1e9||fuelUnits!=Math.Truncate(fuelUnits)
            ||(effectId==6477?signatureReference<=0:signatureReference!=0))
            throw new EngineException("NATIVE_BURST_PROJECTOR_INPUT","Native projector geometry, discharge, integral physical fuel and separate signature reference must be explicit and bounded.");
        if(Read(1014,137)!=1||Read(2269,null)!=1||Read(2429,null)!=4||Read(2430,null)!=0)
            throw new EngineException("NATIVE_BURST_PROJECTOR_INPUT","A nonrepeating point-targeted sphere with the reviewed native geometry flags is required.");
        var resistance=SourceResistance(effectId);
        if(resistance!=0&&Read(2138,119)!=resistance)
            throw new EngineException("NATIVE_BURST_PROJECTOR_INPUT","The reviewed receiver reference must not be used as a source strength multiplier.");
        double? neutralization=effectId==6477?Read(97,114):null;
        if(neutralization is <0 or >1e9)throw new EngineException("NATIVE_BURST_PROJECTOR_INPUT","Bounded nonnegative native neutralization is required.");
        var strengths=SourceChannels(effectId).ToDictionary(c=>c.Channel,c=>Read(c.Attribute,c.Unit));
        var effects=new List<EffectPayload>();
        if(effectId==6513){
            var ecm=new EcmSettings(new(strengths[EffectChannel.RadarStrength],strengths[EffectChannel.LadarStrength],
                strengths[EffectChannel.MagnetometricStrength],strengths[EffectChannel.GravimetricStrength]),0);
            EcmSystem.Validate(ecm);
            effects.Add(new("ecm",EffectChannel.Ecm,duration!.Value,1,0,null,false){Ecm=ecm});
        }else foreach(var (channel,strength) in strengths){
            var positive=channel is EffectChannel.SignatureRadius or EffectChannel.MissileExplosionRadius;
            if(positive?strength is <0 or >1000:strength is < -100 or >0)
                throw new EngineException("NATIVE_BURST_PROJECTOR_INPUT","The native projector percentage must retain its reviewed sign and bounded magnitude.");
            effects.Add(new(channel.ToString(),channel,duration!.Value,1,strength,
                channel==EffectChannel.MaxSpeed?"webifier":channel==EffectChannel.SignatureRadius?"signature":"default",false){SensorDampening=effectId==6481});
        }
        return new(cycle,warning,duration,range,radius,capacitor,(int)fuelType,(long)fuelUnits,neutralization,
            effectId==6477?signatureReference:null,effects);
    }
    public static NativeBurstProjectorBinding Compile(SdeStore store,EveFitRequest fit,string id,string policy)
    {
        if(policy!=Policy)throw new EngineException("NATIVE_BURST_PROJECTOR_POLICY","The native warning-end detached ship-snapshot experiment is required.");
        var item=fit.Items.SingleOrDefault(i=>i.Id==id);
        if(item is not {Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null}||!ReviewedType(item.TypeId))
            throw new EngineException("NATIVE_BURST_PROJECTOR_SELECTION","A reviewed inactive cold unmutated uncharged native projector source is required.");
        var effect=EffectId(item.TypeId);
        var sourceEffects=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects")
            .Select(e=>SdeCompiler.Integer(e,"effectID")).Where(EveBurstProjector.Recognized).ToArray();
        SourceNeed(sourceEffects.Length==1&&sourceEffects[0]==effect,"The reviewed source type must declare exactly its corresponding burst projector effect.");
        var graph=new EveFitting(store).Compile(fit).ExportGraph().Graph;
        var module=graph.Items.Single(i=>i.Id=="module."+id);
        EveBurstProjector.Validate(graph,module,store.Read("dogmaEffects",effect));
        var evaluator=new DogmaEvaluator(graph);SourceEvaluate(id,effect,evaluator);
        return new(policy,item.TypeId,effect,Parameters(id,effect,evaluator.Traces()));
    }
    public static NativeEffectOutput Read(NativeMotionBinding native,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        SourceNeed(Manages(native,ability.Id)&&ability.Mechanism=="burstProjector"&&ability.Effects.Count==0,
            "A separate native delayed projector lifecycle with no ordinary activation effects is required.");
        var parameters=Parameters(ability.Id,native.BurstProjectors[ability.Id].EffectId,traces);
        return new(parameters.CycleUs,parameters.RangeMeters,[]);
    }
    public static void Validate(NativeMotionBinding native,ShipState ship)
    {
        SourceNeed(native.BurstProjectors is not null,"The native projector registry must be present.");
        var modules=native.Snapshot.Graph.Items.Where(i=>i.Online&&i.CategoryId==7&&(i.GroupId==842||ReviewedType(i.TypeId))).ToArray();
        SourceNeed(modules.All(i=>i.Id.StartsWith("module.",StringComparison.Ordinal)&&ReviewedType(i.TypeId)),"Only reviewed module source identities are admitted.");
        var expected=modules.Select(i=>i.Id[7..]).Order(StringComparer.Ordinal).ToArray();
        SourceNeed(expected.SequenceEqual(native.BurstProjectors.Keys.Order(StringComparer.Ordinal))
            &&expected.SequenceEqual(native.ActivationCosts.Where(p=>EveBurstProjector.Recognized(p.Value.EffectId)).Select(p=>p.Key).Order(StringComparer.Ordinal))
            &&expected.SequenceEqual(ship.Abilities.Where(a=>a.Mechanism=="burstProjector").Select(a=>a.Id).Order(StringComparer.Ordinal))
            &&(expected.Length==0?native.BurstProjectorPolicy is null:native.BurstProjectorPolicy==Policy),
            "Projector policy, native sources, discharge bindings and delayed abilities must have exactly the same enrollment.");
        foreach(var (id,binding) in native.BurstProjectors){
            var module=modules.Single(i=>i.Id=="module."+id);var ability=ship.Abilities.Single(a=>a.Id==id);
            SourceNeed(binding is not null&&binding.Parameters is not null&&binding.Policy==Policy&&binding.TypeId==module.TypeId
                &&binding.EffectId==EffectId(module.TypeId)&&module.GroupId==842&&module.OtherId is null&&!module.Overheated
                &&module.RequiredSkills.ContainsKey(27911)
                &&!native.Snapshot.Graph.Modifiers.Any(m=>m.SourceId==module.Id&&EveBurstProjector.Recognized(m.EffectId))
                &&native.ActivationCosts.GetValueOrDefault(id)==new NativeActivationCost(binding.EffectId,6)
                &&!native.ChargeVariants.ContainsKey(id)&&!native.ScriptVariants.ContainsKey(id)&&!native.Propulsion.ContainsKey(id)
                &&native.WeaponHeat?.Variants.ContainsKey(id)!=true,
                "Every projector must retain its exact reviewed cold source, experiment and effect-specific discharge binding.");
            var evaluator=new DogmaEvaluator(native.Snapshot.Graph);SourceEvaluate(id,binding.EffectId,evaluator);
            var parameters=Parameters(id,binding.EffectId,evaluator.Traces());
            SourceNeed(Wire.Hash(parameters)==Wire.Hash(binding.Parameters)&&ability.CycleUs==parameters.CycleUs
                &&ability.Range==parameters.RangeMeters&&ability.CapacitorCost==parameters.CapacitorCostGJ
                &&ability.Effects.Count==0&&ability.Ammo==0&&ability.AmmoPerActivation==0&&ability.ReloadSettings is null
                &&ability.SpoolSettings is null&&ability.Damage==0&&ability.DamageProfile is null&&ability.Repair is null&&ability.Energy is null
                &&ability.AncillaryRepair is null&&ability.MutadaptiveRepair is null&&ability.ReactiveArmor is null
                &&ability.Defender is null&&ability.Breacher is null&&ability.BurstJammer is null&&ability.CycleMode is null&&ability.Bastion is null
                &&ability.ShipJump is null&&ability.FighterJump is null&&ability.FighterAttack is null&&ability.FighterAbility is null
                &&ability.Vorton is null&&ability.Bomb is null&&ability.MissileApplication is null&&ability.Turret is null&&ability.Crystal is null,
                "The baseline projector timing, geometry, physical resource cost and delayed payload must match its retained native graph.");
        }
    }
}
