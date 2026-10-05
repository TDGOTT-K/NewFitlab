using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeCommandBurstParameters(long CycleUs,long DurationUs,double RangeMeters,double CapacitorCostGJ,int MagazineCapacity,long ReloadUs,IReadOnlyList<EffectPayload> Effects)
{
    public int MaximumOnline {get;init;}
    public int MaximumActive {get;init;}
}
public static class NativeCommandBurst
{
    public const string Policy="native-command-burst-sde3503375-dbuff3542233-fixed-charge-team-experiment-v1";
    public const string CapacityPolicy="native-command-burst-capacity-preserve-absolute-clamp-experiment-v1";
    public const string MiningPolicy="native-mining-burst-complete-package-survey-experiment-v1";
    public static bool MiningCharge(int charge)=>charge is 42829 or 42830 or 42831 or 90733;
    public static string PolicyFor(int charge)=>MiningCharge(charge)?MiningPolicy:charge is 42696 or 42834?CapacityPolicy:Policy;
    public static string SelectionPolicy(IEnumerable<int> charges){var values=charges.ToArray();return values.Any(MiningCharge)?MiningPolicy:values.Any(c=>c is 42696 or 42834)?CapacityPolicy:Policy;}
    public static void ValidateWorld(WorldState world){
        if(world.FittingGraphs.Values.SelectMany(b=>b.CommandBursts.Values).Any(i=>i.Policy==MiningPolicy)&&world.MiningSurveyPolicy!=MiningSurvey.Policy)
            throw new EngineException("COMMAND_BURST_MINING_SURVEY_POLICY","Complete mining packages require the explicit integrated scanner consumer experiment; secondary scanner effects cannot be dropped.");
    }
    public const string CompanionSha256="9fc6a93769a824962ddf1a21ab1575d04d4bd7193ec3b703b2bb20e414ce92cf";
    // Source selectors audited against the independently versioned companion fixture. No runtime network dependency.
    public static CommandBurstPayload Definition(int id)=>id switch{
        10=>new(10,"Minimum",[new(271,"ship"),new(272,"ship"),new(273,"ship"),new(274,"ship")]),
        11=>new(11,"Minimum",[new(6,"module_skill",RequiredSkillId:3416),new(6,"module_skill",RequiredSkillId:3422),new(6,"module_skill",RequiredSkillId:24571),new(73,"module_skill",RequiredSkillId:3416),new(73,"module_skill",RequiredSkillId:3422),new(73,"module_skill",RequiredSkillId:24571)]),
        12=>new(12,"Maximum",[new(263,"ship")]){CapacityPolicy=DefenseCapacitySystem.Policy},
        15=>new(15,"Maximum",[new(265,"ship")]){CapacityPolicy=DefenseCapacitySystem.Policy},
        13=>new(13,"Minimum",[new(267,"ship"),new(268,"ship"),new(269,"ship"),new(270,"ship")]),
        14=>new(14,"Minimum",[new(6,"module_skill",RequiredSkillId:3393),new(6,"module_skill",RequiredSkillId:16069),new(6,"module_skill",RequiredSkillId:24568),new(73,"module_skill",RequiredSkillId:3393),new(73,"module_skill",RequiredSkillId:16069),new(73,"module_skill",RequiredSkillId:24568)]),
        16=>new(16,"Maximum",[new(564,"ship")]),
        17=>new(17,"Maximum",[new(54,"module_group",GroupId:201),new(54,"module_group",GroupId:208),new(54,"module_group",GroupId:291),new(54,"module_group",GroupId:379),new(238,"module_group",GroupId:201),new(239,"module_group",GroupId:201),new(240,"module_group",GroupId:201),new(241,"module_group",GroupId:201),new(309,"module_group",GroupId:208),new(349,"module_group",GroupId:291),new(351,"module_group",GroupId:291),new(547,"module_group",GroupId:291),new(554,"module_group",GroupId:379),new(566,"module_group",GroupId:208),new(596,"module_group",GroupId:291),new(767,"module_group",GroupId:291),new(847,"module_group",GroupId:291),new(848,"module_group",GroupId:291),new(2044,"module_group",GroupId:201),new(2044,"module_group",GroupId:208),new(2044,"module_group",GroupId:291),new(2044,"module_group",GroupId:379)]),
        18=>new(18,"Maximum",[new(208,"ship"),new(209,"ship"),new(210,"ship"),new(211,"ship")]),
        19=>new(19,"Minimum",[new(2112,"ship"),new(2113,"ship")]),
        20=>new(20,"Minimum",[new(552,"ship")]),
        21=>new(21,"Maximum",[new(54,"module_skill",RequiredSkillId:3435)]),
        22=>new(22,"Maximum",[new(20,"module_skill",RequiredSkillId:3450),new(20,"module_skill",RequiredSkillId:3454)]),
        23=>new(23,"Maximum",new[]{3386,16281,25544}.Select(s=>new CommandBurstSelector(54,"location_required_skill",RequiredSkillId:s)).ToArray()),
        24=>new(24,"Minimum",new[]{6,73}.SelectMany(a=>new[]{3386,16281,25544}.Select(s=>new CommandBurstSelector(a,"location_required_skill",RequiredSkillId:s))).ToArray()),
        25=>new(25,"Minimum",[new(783,"location_required_skill",RequiredSkillId:3386)]),
        2474=>new(2474,"Maximum",[new(5979,"ship")]){Operation="PostAssignment",Policy=CommandBursts.OperationPolicy},
        2516=>new(2516,"Maximum",new[]{3386,16281}.Select(s=>new CommandBurstSelector(5967,"location_required_skill",RequiredSkillId:s)).ToArray()),
        2517=>new(2517,"Minimum",new[]{3386,16281,25544}.Select(s=>new CommandBurstSelector(3154,"location_required_skill",RequiredSkillId:s)).ToArray()),
        26=>new(26,"Maximum",[new(76,"ship")]),
        60=>new(60,"Minimum",[new(70,"ship")]),
        _=>throw new EngineException("COMMAND_BURST_BUFF_UNSUPPORTED","Recipient behavior has not been verified for this buff.")};
    public static void Evaluate(string id,DogmaEvaluator e){
        foreach(var a in new[]{6,38,54,73,763,978,1795,2535}.Concat(EveCommandBurst.IdAttributes).Concat(EveCommandBurst.ValueAttributes))e.Evaluate("module."+id,a);
        e.Evaluate("charge."+id,161);
    }
    public static void Evaluate(NativeMotionBinding b,DogmaEvaluator e){foreach(var id in b.CommandBursts.Keys)Evaluate(id,e);}
    public static NativeCommandBurstParameters Parameters(string id,IReadOnlyDictionary<string,DogmaTrace> traces){
        double R(int attribute,int? unit,bool charge=false){
            if(!traces.TryGetValue((charge?"charge.":"module.")+id+"/"+attribute,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Explicit unit-correct fitted source parameters required.");
            return t.Value;
        }
        long Time(int a){var v=R(a,101);if(v is <1 or >3600000)throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Bounded positive source duration required.");return checked((long)Math.Round(v*1000));}
        var cycle=Time(73);var duration=Time(2535);var reload=Time(1795);var range=R(54,1);var cost=R(6,114);
        if(range is <=0 or >1e9||cost<0)throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Positive range and nonnegative discharge required.");
        var effects=new List<EffectPayload>();
        for(var i=0;i<4;i++){
            var buff=R(EveCommandBurst.IdAttributes[i],null);var value=R(EveCommandBurst.ValueAttributes[i],null);
            if(buff==0){if(value!=0)throw new EngineException("COMMAND_BURST_NATIVE_BINDING","An empty native slot must have explicit zero strength.");continue;}
            if(buff<0||buff!=Math.Truncate(buff)||buff>int.MaxValue)throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Integer native buff identity required.");
            var p=new EffectPayload("buff"+(i+1),EffectChannel.CommandBurst,duration,1,value,null,false){CommandBurst=Definition((int)buff)};
            CommandBursts.Validate(p);effects.Add(p);
        }
        if(effects.Count==0||effects.Select(e=>e.CommandBurst!.BuffId).Distinct().Count()!=effects.Count)throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Nonempty unique buff slots required.");
        int Limit(int attribute){var v=R(attribute,null);if(v<0||v>1024||v!=Math.Truncate(v))throw new EngineException("COMMAND_BURST_LIMIT_SOURCE","Nonnegative integer group limit required; zero means unlimited.");return (int)v;}
        return new(cycle,duration,range,cost,EveReload.MagazineCharges(R(38,9),R(161,9,true)),reload,effects){MaximumOnline=Limit(978),MaximumActive=Limit(763)};
    }
    public static NativeEffectOutput Read(NativeMotionBinding b,AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces){
        var p=Parameters(a.Id,traces);return new(p.CycleUs,p.RangeMeters,p.Effects);
    }
    public static void ValidateOnlineLimits(IReadOnlyDictionary<string,EveCommandBurstInput> inputs){
        if(inputs.Values.Any(i=>i?.Parameters is null))throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Complete native source parameters required.");
        if(inputs.Values.Any(i=>i.Parameters.MaximumOnline>0&&inputs.Count>i.Parameters.MaximumOnline))
            throw new EngineException("COMMAND_BURST_ONLINE_LIMIT","Online command module count exceeds a fitted native group limit.");
    }
    // Paid cycles hold the slot until their boundary, even after auto-repeat is stopped.
    // Detached recipient buffs and reload reservations do not hold an activation slot.
    public static string? ActivationFailure(WorldState world,ShipState ship,AbilityState ability){
        if(!world.FittingGraphs.TryGetValue(ship.Id,out var binding)||!binding.CommandBursts.TryGetValue(ability.Id,out var input))return null;
        var occupied=ship.Abilities.Where(a=>a.Id!=ability.Id&&binding.CommandBursts.ContainsKey(a.Id)&&a.Activations>0&&a.ReadyAtUs>world.TimeUs).ToArray();
        var limits=occupied.Select(a=>binding.CommandBursts[a.Id].Parameters.MaximumActive).Append(input.Parameters.MaximumActive);
        return limits.Any(limit=>limit>0&&occupied.Length+1>limit)?"COMMAND_BURST_ACTIVE_LIMIT":null;
    }
    public static void Validate(NativeMotionBinding b,ShipState ship){
        var sources=b.Snapshot.Graph.Items.Where(i=>i.CategoryId==7&&i.GroupId==1770&&i.Online).Select(i=>i.Id).Order(StringComparer.Ordinal);
        if(b.CommandBursts is null||!sources.SequenceEqual(b.CommandBursts.Keys.Select(id=>"module."+id).Order(StringComparer.Ordinal)))throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Every online native burst requires its complete registry.");
        ValidateOnlineLimits(b.CommandBursts);
        foreach(var (id,input) in b.CommandBursts){
            var module=b.Snapshot.Graph.Items.Single(i=>i.Id=="module."+id);var charge=b.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="charge."+id);
            var a=ship.Abilities.SingleOrDefault(a=>a.Id==id);
            if(charge is null||a is null||input is null||input.ModuleId!=id||input.ModuleTypeId!=module.TypeId||input.ChargeTypeId!=charge.TypeId
                ||input.Source!=b.Snapshot.Source||input.Source.BuildNumber!=3503375||input.Policy!=PolicyFor(charge.TypeId)||input.CompanionRevision!=3542233||input.CompanionSha256!=CompanionSha256
                ||input.EffectId!=EveCommandBurst.Effect(module.TypeId)||b.ActivationCosts.GetValueOrDefault(id)!=new NativeActivationCost(input.EffectId,6)
                ||a.Mechanism!="commandBurst"||a.AmmoPerActivation!=1||b.ScriptVariants.ContainsKey(id))
                throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Native source, charge, provenance, registry or ability differs.");
            EveCommandBurst.ValidateNodes(module,charge);EveCommandBurst.ValidateEffect(input.ModuleEffect,input.EffectId);EveCommandBurst.ValidateChargeEffect(input.ChargeEffect);
            var evaluator=new DogmaEvaluator(b.Snapshot.Graph);Evaluate(id,evaluator);var p=Parameters(id,evaluator.Traces());
            if(Wire.Hash(p)!=Wire.Hash(input.Parameters)||a.CycleUs!=p.CycleUs||a.Range!=p.RangeMeters||a.CapacitorCost!=p.CapacitorCostGJ||Wire.Hash(a.Effects)!=Wire.Hash(p.Effects)
                ||a.ReloadSettings is not {} r||r.Capacity!=p.MagazineCapacity||r.DurationUs!=p.ReloadUs||r.CargoKey!=(b.AmmoCargo is null?null:EveAmmoCargo.PoolKey(charge.TypeId)))
                throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Paid baseline or finite reload settings differ from fitted graph.");
            if(b.AmmoCargo is {} cargo){
                if(cargo.Entries is null||cargo.Entries.Any(e=>e is null)||cargo.Entries.Count(e=>e.PoolKey==r.CargoKey)!=1)
                    throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Exactly one nonnull native cargo entry must bind each shared burst charge.");
                var entry=cargo.Entries.Single(e=>e.PoolKey==r.CargoKey);
                var volume=evaluator.Evaluate(charge.Id,161);
                if(volume.UnitId!=9||volume.Value!=entry.UnitCubicMeters||a.Reload.Reserve!=0||!ship.AmmoCargo.ContainsKey(entry.PoolKey))
                    throw new EngineException("COMMAND_BURST_NATIVE_BINDING","Shared burst charge pool, native volume or private reserve differs.");
            }
        }
    }
}
