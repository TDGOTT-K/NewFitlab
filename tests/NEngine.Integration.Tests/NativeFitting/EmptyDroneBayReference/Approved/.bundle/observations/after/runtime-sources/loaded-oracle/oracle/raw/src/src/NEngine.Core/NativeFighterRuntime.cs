using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeFighterExperiment(string Policy,double LockDurationSeconds,double AcquisitionRangeMeters,
    double ControlRangeMeters,double DockRangeMeters,double DockRelativeSpeedMetersPerSecond,
    string OtherAbilities,string MemberRecharge,string Service)
{
    public string? EvasionCooldownAnchor { get; init; }
    public string? MwdCooldownAnchor { get; init; }
    public NativeFighterRocketExperiment? Rockets { get; init; }
    public string? JumpCooldownAnchor { get; init; }
    public NativeFighterBombExperiment? Bombs { get; init; }
    public string CarrierUpdates { get; init; }="fixed";
    public string SensorUpdates { get; init; }="fixed";
    public NativeFighterReplacementExperiment? Replacements { get; init; }
}
public sealed record NativeFighterBinding(string OwnerId,EveFitFighter Roster,EveFittingGraphSnapshot Snapshot,
    EveFighterAbilityCatalog AbilityMetadata,FighterTackleBinding Tackle,NativeFighterExperiment Experiment)
{
    public NativeFighterBombSource? BombSource { get; init; }
}

public static class NativeFighterRuntime
{
    public const string Policy="scripted-fitted-primary-fixed-inputs-v1";
    public const string MissilePrimaryPolicy="scripted-fitted-missile-primary-instant-delivery-v6";
    public const string CombinedPolicy="scripted-fitted-fighter-abilities-v2";
    public const string RocketPolicy="scripted-fitted-fighter-rockets-v3";
    public const string JumpPolicy="scripted-fitted-fighter-microjump-v4";
    public const string BombPolicy="scripted-fitted-fighter-bombs-v5";
    public static bool MissilePrimary(string policy)=>policy is MissilePrimaryPolicy or NativeFighterEvasion.Policy or NativeFighterInterception.Policy;
    public static void ValidatePolicy(NativeFighterExperiment p){
        if(p is not null&&p.SensorUpdates is not("fixed" or NativeFighterSensors.Policy))
            throw new EngineException("NATIVE_FIGHTER_SENSOR_POLICY","Explicit supported carrier sensor update policy required.");
        if(p is not null&&p.Policy==NativeFighterEcm.Policy){
            if(p.CarrierUpdates!="fixed"||p.SensorUpdates!="fixed"||p.MemberRecharge!="disabled")
                throw new EngineException("FIGHTER_ECM_POLICY","ECM experiment requires fixed carrier inputs and disabled member recharge.");
            ValidatePolicy(p with{Policy=Policy});return;
        }
        if(p is not null&&p.Policy is NativeFighterNeutralization.Policy or NativeFighterSupportControl.Policy){
            if(p.CarrierUpdates!="fixed")throw new EngineException("FIGHTER_NEUTRALIZATION_POLICY","Support source parameters currently require fixed carrier inputs.");
            ValidatePolicy(p with{Policy=Policy});return;
        }
        if(p is not null&&p.Policy==NativeFighterInterception.Policy){
            if(p.OtherAbilities is not("interception" or "evasion_and_interception"))throw new EngineException("NATIVE_FIGHTER_INTERCEPTION_POLICY","Explicit interception ability selection required.");
            ValidatePolicy(p with{Policy=p.OtherAbilities=="interception"?MissilePrimaryPolicy:NativeFighterEvasion.Policy,OtherAbilities=p.OtherAbilities=="interception"?"disabled":"evasion"});return;
        }

        if(p is not null&&p.Policy==NativeFighterEvasion.Policy){
            if(p.OtherAbilities!="evasion"||p.EvasionCooldownAnchor is not("activation" or "planned_effect_end"))
                throw new EngineException("NATIVE_FIGHTER_EVASION_POLICY","Explicit evasion-only policy and cooldown anchor required.");
            ValidatePolicy(p with{Policy=MissilePrimaryPolicy,OtherAbilities="disabled",EvasionCooldownAnchor=null});return;
        }
        if(p?.EvasionCooldownAnchor is not null)throw new EngineException("NATIVE_FIGHTER_EVASION_POLICY","Evasion timing requires its explicit policy.");
        if(p is null||p.CarrierUpdates is not("fixed" or NativeFighterDamage.Policy or NativeFighterDamage.WeaponPolicy or NativeFighterMotion.Policy or FighterShieldSystem.CarrierPolicy)
            ||p.CarrierUpdates==FighterShieldSystem.CarrierPolicy&&p.MemberRecharge!=FighterShieldSystem.Policy)throw new EngineException("NATIVE_FIGHTER_POLICY","Explicit supported carrier update and matching member resource policy required.");
        if(p.Replacements is {} replacement&&(replacement.Policy!=FighterReplacementSystem.Policy||replacement.ReserveMemberIds is null
            ||replacement.ReserveMemberIds.Count is <1 or >1000||replacement.TimePerMemberUs is <1000 or >3600_000_000L||p.Service=="disabled"
            ||replacement.ReserveMemberIds.Any(id=>string.IsNullOrWhiteSpace(id)||id.Length>80)||replacement.ReserveMemberIds.Distinct().Count()!=replacement.ReserveMemberIds.Count))
            throw new EngineException("NATIVE_FIGHTER_REPLACEMENT_POLICY","Finite named reserves and explicit per-member service duration required.");
        if(p?.Policy==BombPolicy){
            if(p.OtherAbilities!="microjump_and_bombs"||p.Service!="flat_refuel_shields_and_finite_bomb_rearm_experiment"||!NativeFighterBombs.Valid(p.Bombs))
                throw new EngineException("NATIVE_FIGHTER_BOMB_POLICY","Explicit per-member salvo, squadron charge, direction and finite nullsec bomb rearm experiment required.");
            ValidatePolicy(p with{Policy=JumpPolicy,OtherAbilities="microjump",Service="disabled",Bombs=null,Replacements=null});return;
        }
        if(p is null||p.Bombs is not null||p.MemberRecharge is not("disabled" or FighterShieldSystem.Policy)||p.Policy!=JumpPolicy&&p.JumpCooldownAnchor is not null
            ||(p.Policy is Policy or MissilePrimaryPolicy?p.OtherAbilities!="disabled"||p.Service!="disabled"||p.MwdCooldownAnchor is not null||p.Rockets is not null:
                p.Policy==CombinedPolicy?p.OtherAbilities!="mwd"||p.Service is not ("disabled" or "flat_refuel_shields_experiment")||p.MwdCooldownAnchor is not ("activation" or "planned_effect_end")||p.Rockets is not null:
                p.Policy==RocketPolicy?p.OtherAbilities!="mwd_and_rockets"||p.Service!="flat_refuel_shields_and_finite_rocket_rearm_experiment"||p.MwdCooldownAnchor is not ("activation" or "planned_effect_end")||!NativeFighterRockets.Valid(p.Rockets):
                p.Policy!=JumpPolicy||p.OtherAbilities!="microjump"||p.Service!="disabled"||p.MwdCooldownAnchor is not null||p.Rockets is not null||p.JumpCooldownAnchor is not ("activation" or "planned_effect_end"))
            ||!double.IsFinite(p.LockDurationSeconds)||p.LockDurationSeconds is <.001 or >3600
            ||new[]{p.AcquisitionRangeMeters,p.ControlRangeMeters,p.DockRangeMeters,p.DockRelativeSpeedMetersPerSecond}.Any(n=>!double.IsFinite(n)||n<=0||n>1e9))
            throw new EngineException("NATIVE_FIGHTER_POLICY","Choose a supported ability policy and matching cooldown anchor. Member recharge must be disabled or explicitly opt into continuous shield recharge; control, delivery and service timing remain experimental.");
    }
    public static (ShipDefinition Ship,AttributeObject Attributes) Build(NativeFighterBinding binding,ShipDefinition owner)
    {
        ValidatePolicy(binding.Experiment);EveFighters.ValidateInput(binding.Roster);
        var snapshot=binding.Snapshot;snapshot.EvaluateBase(snapshot.Source);var roster=binding.Roster;var item="fighter."+roster.Id;
        var node=snapshot.Graph.Items.SingleOrDefault(n=>n.Id==item);
        if(node is null||node.TypeId!=roster.TypeId||node.CategoryId!=87||node.GroupId is not (1537 or 1652 or 1653)||((node.GroupId==1537)!=(binding.Experiment.Policy is NativeFighterNeutralization.Policy or NativeFighterSupportControl.Policy or NativeFighterEcm.Policy))||roster.Deployed
            ||binding.OwnerId!=owner.Id||owner.FittingGraph is null||Wire.Hash(snapshot)!=Wire.Hash(owner.FittingGraph.Snapshot)
            ||binding.AbilityMetadata.TypeId!=roster.TypeId||binding.AbilityMetadata.BuildNumber!=snapshot.Source.BuildNumber
            ||binding.AbilityMetadata.SourceSha256!=snapshot.Source.ArchiveSha256||binding.Tackle.TypeId!=roster.TypeId
            ||binding.Tackle.Source.ArchiveSha256!=snapshot.Source.ArchiveSha256||binding.Tackle.Source.IndexSha256!=snapshot.Source.IndexSha256)
            throw new EngineException("NATIVE_FIGHTER_BINDING","Fighter identity, official metadata and complete carrier snapshot must agree; roster starts in bay.");
        EveFighterTackle.Validate(binding.Tackle);
        var evaluator=new DogmaEvaluator(snapshot.Graph);var body=EveFighterBody.Project(evaluator,node);
        double Read(int id,int? unit){var t=evaluator.Evaluate(item,id);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("NATIVE_FIGHTER_INPUT",t.Key);return t.Value;}
        var provenance=new DefenseProvenance(snapshot.Source.BuildNumber,snapshot.Source.ArchiveSha256,snapshot.FitHash,EveFitting.RuleVersion);
        var defense=new LayeredDefense(LayeredDamage.RuleVersion,ShipMetrics.DefenseAttributes.Select(l=>new DefenseLayer(l.Name,Read(l.Hp,113),Read(l.Hp,113),new(Read(l.Em,108),Read(l.Explosive,108),Read(l.Kinetic,108),Read(l.Thermal,108)))).ToList(),provenance);
        LayeredDamage.Validate(defense);
        if(roster.MemberIds.Count>body.MaximumMembers)throw new EngineException("NATIVE_FIGHTER_MEMBERS","Roster exceeds source maximum.");
        var id=owner.Id+".fighter."+roster.Id;Fitting.FittingCompiler.CheckId(id);var attrs=new AttributeObject{Id=id,Kind="fighterSquadron"};
        string Value(string name,double n,string unit){attrs.Attributes.Add(name,new(unit,new(){Value=n,Unit=unit}));return id+"/"+name;}
        var offensive=Read(872,null)==0;var resistances=new Dictionary<EffectChannel,string>{
            [EffectChannel.MaxSpeed]=Value("webResistance",1-Read(2115,108),"scalar"),[EffectChannel.SignatureRadius]=Value("paintResistance",1-Read(2114,108),"scalar")};
        var immunities=new List<EffectChannel>();if(!offensive)immunities.AddRange([EffectChannel.MaxSpeed,EffectChannel.SignatureRadius]);
        var policy=binding.Experiment;
        if((policy.Policy==BombPolicy)!=(binding.BombSource is not null))throw new EngineException("NATIVE_FIGHTER_BOMB_BINDING","Bomb source must match the selected capability policy.");
        if(policy.Policy==NativeFighterNeutralization.Policy&&Read(482,114)!=0)throw new EngineException("FIGHTER_NEUTRALIZATION_RESOURCE","Capacitorless support policy cannot admit a nonzero source capacitor.");
        if(policy.Policy==NativeFighterEcm.Policy&&Read(482,114)!=0)throw new EngineException("FIGHTER_ECM_RESOURCE","Unknown-cost zero-payment experiment requires a capacitorless support entity.");
        var attack=policy.Policy==NativeFighterNeutralization.Policy?NativeFighterNeutralization.Build(binding,Value):policy.Policy==NativeFighterSupportControl.Policy?NativeFighterSupportControl.Build(binding,Value):policy.Policy==NativeFighterEcm.Policy?NativeFighterEcm.Build(binding,Value):BuildPrimary(binding,evaluator,Value);
        // This receiver is retained separately by the existing tackle model. Reject
        // fitted changes until that receiver can also consume the carrier graph.
        var tackle=new DogmaEvaluator(binding.Tackle.Graph);
        foreach(var attribute in binding.Tackle.Graph.Definitions.Keys)
            if(evaluator.Evaluate(item,attribute).Value!=tackle.Evaluate("ship",attribute).Value)
                throw new EngineException("NATIVE_FIGHTER_RECEIVER","Fitted tackle/Vorton receiver changes require a live receiver adapter.");
        var abilities=new List<AbilityDefinition>{attack};FighterServiceSettings? service=null;
        if(policy.Policy==NativeFighterEvasion.Policy||policy.Policy==NativeFighterInterception.Policy&&policy.OtherAbilities=="evasion_and_interception")abilities.Add(NativeFighterEvasion.Build(binding,Value));
        if(policy.Policy==NativeFighterInterception.Policy)abilities.Add(NativeFighterInterception.Build(binding,Value));
        if(policy.Policy is JumpPolicy or BombPolicy)abilities.Add(NativeFighterAbilities.Jump(binding,Read,Value));
        if(policy.Policy==BombPolicy){
            var bomb=NativeFighterBombs.Build(binding,Value);abilities.Add(bomb.Ability);
            var refuel=Read(2426,101)/1000;
            if(refuel<=0||binding.AbilityMetadata.RefuelingDuration is not {AttributeId:2426,UnitId:101})throw new EngineException("NATIVE_FIGHTER_SERVICE","Sourced refuel duration required.");
            service=new(checked((long)Math.Round(refuel*1e6)),0,true,new(){{"bombs",bomb.Rearm}});
        }
        if(policy.Policy is CombinedPolicy or RocketPolicy){
            abilities.Add(NativeFighterAbilities.Mwd(binding,Read,Value));
            if(policy.Service is "flat_refuel_shields_experiment" or "flat_refuel_shields_and_finite_rocket_rearm_experiment"){
                var seconds=Read(2426,101)/1000;
                var source=binding.AbilityMetadata.RefuelingDuration;
                if(seconds<=0||seconds>3600||source is null||source.TypeId!=roster.TypeId||source.AttributeId!=2426||source.UnitId!=101)
                    throw new EngineException("NATIVE_FIGHTER_SERVICE","Positive sourced refueling duration required by the flat-duration experiment.");
                service=new(checked((long)Math.Round(seconds*1e6)),0,true,[]);
            }
            if(policy.Policy==RocketPolicy){
                var rocket=NativeFighterRockets.Build(binding,Value);abilities.Add(rocket.Ability);
                service=service! with{Rearm=new(){{"rockets",rocket.Rearm}}};
            }
        }
        if(policy.Replacements is {} reserves){
            if(service is null)throw new EngineException("NATIVE_FIGHTER_REPLACEMENT_POLICY","Replacement requires an enabled service lifecycle.");
            service=service with{ReplacementTimePerMemberUs=reserves.TimePerMemberUs};
        }
        var ship=new ShipDefinition{Id=id,Team=owner.Team,Position=owner.Position,Velocity=Vec3.Zero,NativeFighter=Wire.Clone(binding),
            Fighter=new(owner.Id,body.VolumePerMemberCubicMeters,roster.MemberIds.Select(m=>new FighterMember(m,Wire.Clone(defense))).ToList()){
                MemberShieldRecharge=policy.MemberRecharge==FighterShieldSystem.Policy?new(Read(263,113),Read(479,101)/1000,provenance):null,
                ReserveMembers=policy.Replacements?.ReserveMemberIds.Select(m=>new FighterMember(m,Wire.Clone(defense))).ToList()??[],
                SquadronClass=body.SquadronClass,TackleReceiver=Wire.Clone(binding.Tackle),Service=service},
            CapacitorRef=Value("capacitor",Read(482,114),"gj"),MaxSpeedRef=Value("speed",body.MaximumSpeedMetersPerSecond,"m/s"),
            PhysicalMotion=new(Value("mass",Read(4,2),"kg"),Value("inertia",Read(70,104),"scalar")),SignatureRadiusRef=Value("signature",body.SignatureRadiusMeters,"m"),
            LockRangeRef=Value("acquisition",policy.AcquisitionRangeMeters,"m"),LockDurationRef=Value("lockDuration",policy.LockDurationSeconds,"s"),
            SensorStrengths=SensorStrength.Read(a=>Read(a,120)),EcmReceiver=new(offensive,Read(2253,108)),SensorBoostReceiver=new(offensive,Read(2135,108)),SensorDampeningReceiver=new(offensive,Read(2112,108)),
            RemoteAssistance=new(Read(854,137)==0,Read(2116,108)),EnergyWarfareMultiplier=Read(2045,108),EffectResistanceRefs=resistances,EffectImmunities=immunities,Abilities=abilities};
        return(ship,attrs);
    }
    private static AbilityDefinition BuildPrimary(NativeFighterBinding binding,DogmaEvaluator evaluator,Func<string,double,string,string> value){
        var primaries=binding.AbilityMetadata.Abilities.Where(a=>a.Duration?.EffectId==(MissilePrimary(binding.Experiment.Policy)?6431:6465)).ToArray();
        if(primaries.Length!=1||primaries[0].TargetMode!="itemTargeted"||primaries[0].Charges is not null||primaries[0].CooldownSeconds is not null
            ||primaries[0].UninterpretedFields.Count!=0||binding.AbilityMetadata.UninterpretedAssignmentFields.Count!=0)
            throw new EngineException("NATIVE_FIGHTER_PRIMARY","One known target-based primary without independent charges or cooldown required.");
        var p=ProjectPrimary(binding,evaluator);
        return new AbilityDefinition{Id="primary",Mechanism="fighterAttack",Ammo=0,AmmoPerActivation=0,FighterAbility=new(0),
            DamageProfile=new(p.PerMemberDamageComponents["em"],p.PerMemberDamageComponents["explosive"],p.PerMemberDamageComponents["kinetic"],p.PerMemberDamageComponents["thermal"]),
            Stats=new(){["damage"]=value("damage",p.PerMemberVolleyDamage,"hp"),["cycle"]=value("cycle",p.CycleSeconds,"s"),["range"]=value("optimal",p.OptimalMeters,"m"),["capacitorCost"]=value("cost",0,"gj")},
            FighterAttack=new(new(value("explosionRadius",p.PrimaryApplication.Application.ExplosionRadiusMeters,"m"),value("explosionVelocity",p.PrimaryApplication.Application.ExplosionVelocityMetersPerSecond,"m/s"),
                value("reductionExponent",p.PrimaryApplication.Application.ReductionExponent,"scalar")),value("falloff",p.PrimaryApplication.FalloffMeters,"m")){ReceiverAttributeId=p.PrimaryApplication.ReceiverAttributeId}};
    }
    internal static EveFighterProjection ProjectPrimary(NativeFighterBinding binding,DogmaEvaluator evaluator){
        var roster=binding.Roster;var node=binding.Snapshot.Graph.Items.Single(n=>n.Id=="fighter."+roster.Id);
        if(!MissilePrimary(binding.Experiment.Policy))return EveFighters.Project(evaluator,node,roster,binding.AbilityMetadata);
        var slot=binding.AbilityMetadata.Abilities.SingleOrDefault(a=>a.Slot==0);
        if(node.GroupId!=1652||slot is null||slot.AbilityId is not(29 or 30 or 31 or 32)||slot.Duration?.EffectId!=6431)
            throw new EngineException("NATIVE_FIGHTER_PRIMARY","Missile primary policy requires a sourced anti-fighter primary.");
        var effect=binding.Tackle.Records.Single(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6431).Row;
        var p=EveFighterRockets.Parameters(node,roster,effect,evaluator);
        FighterMissileReceiver.ValidateSource(evaluator,node.Id);
        var body=EveFighterBody.Project(evaluator,node);
        if(body.SquadronClass!="light")throw new EngineException("NATIVE_FIGHTER_PRIMARY","Light anti-fighter class required.");
        if(body.MaximumSpeedMetersPerSecond<=0)throw new EngineException("NATIVE_FIGHTER_INPUT","Missile primary fighter requires positive sourced speed.");
        return new(roster.Id,roster.TypeId,[..roster.MemberIds],roster.Deployed,"light",body.MaximumMembers,body.VolumePerMemberCubicMeters,p.PerMemberDamage.Total,p.CycleSeconds,
            p.PerMemberDamage.Total*roster.MemberIds.Count/p.CycleSeconds,new(){{"em",p.PerMemberDamage.Em},{"explosive",p.PerMemberDamage.Explosive},{"kinetic",p.PerMemberDamage.Kinetic},{"thermal",p.PerMemberDamage.Thermal}},
            p.RangeMeters,new(p.Application,0){ReceiverAttributeId=FighterMissileReceiver.AttributeId},body.MaximumSpeedMetersPerSecond,body.SignatureRadiusMeters,binding.AbilityMetadata);
    }
    public static void ValidateDefinition(Scenario scenario,ShipDefinition ship){
        if(ship.NativeFighter is not {} binding)return;
        var owner=scenario.Ships.SingleOrDefault(s=>s.Id==binding.OwnerId)??throw new EngineException("NATIVE_FIGHTER_BINDING","Carrier missing.");
        var expected=Build(binding,owner);
        if(Wire.Hash(expected.Ship)!=Wire.Hash(ship)||Wire.Hash(expected.Attributes)!=Wire.Hash(scenario.Attributes.Objects.SingleOrDefault(o=>o.Id==ship.Id)))
            throw new EngineException("NATIVE_FIGHTER_BINDING","Fighter definition differs from the retained source graph and policy.");
        var bay=EveFighters.Bay(new DogmaEvaluator(binding.Snapshot.Graph));var p=binding.Experiment;
        if(owner.FighterBay!=new FighterBaySettings(bay.CapacityCubicMeters,bay.MaximumSquadrons,p.ControlRangeMeters,p.DockRangeMeters,p.DockRelativeSpeedMetersPerSecond){ClassLimits=bay.ClassLimits})
            throw new EngineException("NATIVE_FIGHTER_BINDING","Carrier bay differs from fitted capacity and explicit experiment.");
    }
    public static void ValidateCurrent(WorldState world,ShipState ship){
        if(!world.NativeFighters.TryGetValue(ship.Id,out var binding))return;
        var owner=world.Ships.Single(s=>s.Id==binding.OwnerId);var before=new DogmaEvaluator(binding.Snapshot.Graph);
        var after=new DogmaEvaluator(NativeDroneRuntime.CarrierGraph(world,owner));var item="fighter."+binding.Roster.Id;
        var attributes=binding.Snapshot.Graph.Items.Single(n=>n.Id==item).Attributes.Keys
            .Concat(binding.Snapshot.Graph.Modifiers.Where(m=>m.TargetId==item).Select(m=>m.TargetAttribute))
            .Concat(binding.Snapshot.EvaluationKeys.Where(k=>k.StartsWith(item+"/",StringComparison.Ordinal)).Select(k=>int.Parse(k[(item.Length+1)..])))
            .Concat(ShipMetrics.DefenseAttributes.SelectMany(l=>new[]{l.Hp,l.Em,l.Explosive,l.Kinetic,l.Thermal}))
            .Concat(SensorStrength.Bindings.Select(s=>s.Attribute))
            .Concat(new[]{482,4,70,872,2115,2114,2253,2135,2112,854,2116,2045})
            .Concat(binding.Tackle.Graph.Definitions.Keys).Distinct();
        foreach(var attribute in attributes)if(!NativeFighterDamage.Allows(binding.Experiment.CarrierUpdates,attribute)&&!NativeFighterSensors.Allows(binding.Experiment,attribute)&&before.Evaluate(item,attribute).Value!=after.Evaluate(item,attribute).Value)
            throw new EngineException("NATIVE_FIGHTER_TRANSITION_UNSUPPORTED","Fixed-input fighter experiment cannot continue after carrier changes "+item+"/"+attribute);
        if(EveFighters.Bay(before)!=EveFighters.Bay(after))throw new EngineException("NATIVE_FIGHTER_TRANSITION_UNSUPPORTED","Fighter bay changed during the fixed-input experiment.");
        NativeFighterBombs.ValidateCurrent(binding,before,after);
    }
}
