using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static partial class OutputContributions
{
    static DamageVector Components(IReadOnlyDictionary<string,double> c)=>new(c["em"],c["explosive"],c["kinetic"],c["thermal"]);
    public static OutputContributionAnalysis Build(SdeStore store,EveFitRequest fit,EveFitAnalysis result,DogmaGraph graph,DogmaEvaluator evaluator){
        var single=BuildSingle(store,fit,result,graph,evaluator);
        var targets=result.MetricContext.Output?.Targets??[];
        if((long)single.Items.Count*(targets.Count+1)>16384)
            throw new EngineException("OUTPUT_SAMPLE_BUDGET","At most 16384 contribution rows per static analysis including target samples.");
        foreach(var target in targets){
            var query=result.MetricContext.Output! with{Target=target,Targets=[]};
            var sample=BuildSingle(store,fit,result with{MetricContext=result.MetricContext with{Output=query}},graph,evaluator);
            single.Samples.Add(new(target,sample.Items,sample.Selection));
        }
        return single;
    }
    static OutputContributionAnalysis BuildSingle(SdeStore store,EveFitRequest fit,EveFitAnalysis result,DogmaGraph graph,DogmaEvaluator evaluator){
        var rows=new List<OutputContribution>();var source=new EveDataBinding(result.BuildNumber,result.SourceSha256,store.Manifest.IndexSha256,EveFitting.RuleVersion);
        foreach(var w in result.Weapons.Values){
            var input=fit.Items.Single(i=>i.Id==w.InstanceId);var row=Row(fit,result,"module."+w.InstanceId+"/attack","ship_weapon",w.InstanceId,w.TypeId,"attack",online:input.Online,charge:w.ChargeTypeId);
            Cycle(row,w.VolleyDamage,w.CycleSeconds,w.NominalDps,w.VolleyDamage);row.PerMemberComponents=Components(w.Components);
            row.Entropic=w.Entropic;row.Crystal=w.Crystal;
            var node=graph.Items.Single(n=>n.Id=="module."+w.InstanceId);
            if(node.Attributes.ContainsKey(6)){
                var cost=evaluator.Evaluate(node.Id,6);
                row.Constraints["capacitorPerActivation"]=cost.UnitId==114&&cost.Value>=0?Available(cost.Value,"gj"):Missing("unsupported","CAPACITOR_ATTRIBUTE_UNIT_OR_VALUE","gj");
            }
            row.Application=new(){TurretParameters=w.Turret,MissileParameters=w.MissileApplication??w.Vorton?.Application,MissileFlight=w.MissileFlight,VortonParameters=w.Vorton,RangeMeters=w.Turret?.OptimalMeters??w.Vorton?.OptimalMeters};
            if(w.Reload is {} reload){
                row.Constraints["magazineCapacity"]=Available(reload.MagazineCharges,"count");row.Constraints["reloadSeconds"]=Available(reload.ReloadSeconds,"s");
                row.Constraints["chargesPerActivation"]=Available(1,"count");
                row.Metrics["reloadCycleDps"]=Available(reload.ColdSustainedDps,"hp/s",Reload);
                row.Assumptions.Add(reload.Scope);row.Calculation.Add(new("reference_reload_cycle_projection",reload.AttributeKeys.ToList(),"reloadCycleDps",reload.RuleVersion));
            }else row.Metrics["reloadCycleDps"]=Missing(w.Crystal is null?"unsupported":"requires_policy",w.ReloadUnsupportedReason??"RELOAD_MODEL_UNAVAILABLE","hp/s");
            if(w.Entropic is not null)row.Assumptions.Add("cold_entropic_output_spooling_requires_target_history_see_analysis.weapons.entropic");
            if(w.Crystal is not null)row.Assumptions.Add("installed_crystal_consumption_and_breakage_are_not_a_finite_magazine");
            Trace(row,store,evaluator,"module."+w.InstanceId,"charge."+w.InstanceId);ApplyTarget(row,result.MetricContext.Output?.Target);rows.Add(row);
        }
        foreach(var s in result.Smartbombs.Values){
            var input=fit.Items.Single(i=>i.Id==s.InstanceId);var row=Row(fit,result,"module."+s.InstanceId+"/pulse","smartbomb",s.InstanceId,s.TypeId,"pulse",online:input.Online);
            Cycle(row,s.VolleyDamage,s.CycleSeconds,s.NominalDps,s.VolleyDamage);row.PerMemberComponents=s.Components;row.Application=new(){RangeMeters=s.RadiusMeters};
            row.Constraints["loadedCharges"]=Missing("not_applicable","NO_AMMUNITION_CONSUMPTION","count");row.Constraints["capacitorPerActivation"]=Available(s.CapacitorPerCycle,"gj");
            Trace(row,store,evaluator,"module."+s.InstanceId);ApplyTarget(row,result.MetricContext.Output?.Target);rows.Add(row);
        }
        foreach(var b in result.BombLaunchers.Values){
            var row=Row(fit,result,"module."+b.InstanceId+"/bomb","ship_bomb",b.InstanceId,b.TypeId,"bomb",charge:b.ChargeTypeId);
            Bomb(row,b.Payload,b.CycleSeconds);row.Constraints["reactivationDelaySeconds"]=Available(b.ReactivationDelaySeconds,"s");row.Constraints["reloadSeconds"]=Available(b.ReloadSeconds,"s");
            row.Constraints["capacitorPerActivation"]=Available(b.CapacitorPerActivation,"gj");
            row.Constraints["magazineCapacity"]=Available(b.MagazineCharges,"count");row.Constraints["minimumLaunchSpeed"]=Available(b.MinimumLaunchSpeedMetersPerSecond,"m/s");
            row.Assumptions.Add("manual_launch_reactivation_reload_and_fuse_are_distinct_no_inferred_launch_rate");
            Trace(row,store,evaluator,"module."+b.InstanceId,"charge."+b.InstanceId);ApplyTarget(row,result.MetricContext.Output?.Target);rows.Add(row);
        }
        foreach(var input in fit.Items.Where(i=>i.TypeId==EveDefenderStock.LauncherTypeId&&i.ChargeTypeId==EveDefenderStock.ChargeTypeId)){
            var row=Row(fit,result,"module."+input.Id+"/interception","defender_interception",input.Id,input.TypeId,"interception",online:input.Online,charge:input.ChargeTypeId);
            row.Status=input.Online?"not_applicable":"unavailable";
            row.Reason=input.Online?EveDefenderStock.ShipDamageReason:"MODULE_OFFLINE";
            row.Application=new(){State="unsupported",Reason=EveDefenderStock.InterceptionScope};
            foreach(var key in MetricNames)row.Metrics[key]=Missing(row.Status,row.Reason,Unit(key));
            row.Sources.Add(store.Source("dogmaEffects",101));row.Sources.Add(store.Source("dogmaEffects",103));
            row.Assumptions.Add("defensive_incoming_bomb_interception_not_ship_target_damage_or_runtime_execution");
            Trace(row,store,evaluator,"module."+input.Id,"charge."+input.Id);rows.Add(row);
        }
        foreach(var input in fit.Items.Where(i=>SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==4807)){
            var row=Row(fit,result,"module."+input.Id+"/breacher","breacher_pod",input.Id,input.TypeId,"breacher",online:input.Online,charge:input.ChargeTypeId);
            row.Status=input.Online?"unsupported":"unavailable";
            row.Reason=input.Online?EveBreacherPodLoading.OutputUnavailable:"MODULE_OFFLINE";
            row.Application=new(){State="unsupported",Reason=EveBreacherPodLoading.OutputUnavailable};
            foreach(var key in MetricNames)row.Metrics[key]=Missing(row.Status,row.Reason,Unit(key));
            row.Sources.Add(store.Source("dogmaEffects",101));
            if(input.ChargeTypeId is not null)row.Sources.Add(store.Source("dogmaEffects",12174));
            row.Assumptions.Add("static_loading_only_target_hp_damage_cap_duration_and_lifecycle_require_dedicated_projection");
            Trace(row,store,evaluator,input.ChargeTypeId is null?["module."+input.Id]:["module."+input.Id,"charge."+input.Id]);rows.Add(row);
        }
        foreach(var d in result.Drones.Values){
            var row=Row(fit,result,"drone."+d.InstanceId+"/attack","drone",d.InstanceId,d.TypeId,"attack",deployed:d.Deployed);
            Cycle(row,d.VolleyDamage,d.CycleSeconds,d.NominalDps,d.VolleyDamage);row.PerMemberComponents=Components(d.Components);row.Application=new(){TurretParameters=d.Turret,RangeMeters=d.Turret.OptimalMeters};
            row.Constraints["loadedCharges"]=Missing("not_applicable","NO_AMMUNITION_CONSUMPTION","count");
            row.Assumptions.Add("one_drone_instance_no_travel_or_survival_assumption");Trace(row,store,evaluator,"drone."+d.InstanceId);ApplyTarget(row,result.MetricContext.Output?.Target);rows.Add(row);
        }
        foreach(var d in result.UtilityDrones.Values){
            var input=fit.Drones.Single(i=>i.Id==d.InstanceId);
            var row=Row(fit,result,"drone."+d.InstanceId+"/utility","drone_utility",d.InstanceId,d.TypeId,d.Role,deployed:input.Deployed);
            row.Status="not_applicable";row.Reason="NON_DAMAGE_DRONE_ROLE";row.UtilityDrone=d;
            foreach(var metric in MetricNames)row.Metrics[metric]=Missing("not_applicable",row.Reason,Unit(metric));
            row.Metrics["cycleSeconds"]=Available(d.CycleSeconds,"s");
            row.Application=new(){State="not_applicable",Reason="NON_DAMAGE_DRONE_ROLE",RangeMeters=d.RangeMeters};
            row.Sources.Add(d.EffectSource);row.Assumptions.Add(d.Scope);
            Trace(row,store,evaluator,"drone."+d.InstanceId);rows.Add(row);
        }
        foreach(var f in result.Fighters.Values){
            var roster=fit.Fighters.Single(r=>r.Id==f.InstanceId);var prefix="fighter."+f.InstanceId;
            foreach(var ability in f.AbilityMetadata.Abilities){
                var primary=ability.Duration?.EffectId==6465;var rocket=ability.Duration?.EffectId==6431;var bomb=ability.Duration?.EffectId==6485;
                var id=primary?"primary":rocket?"rockets":bomb?"bombs":"ability-"+ability.AbilityId;
                var nonDamage=ability.AbilityId is 2 or 4 or 5 or 9 or 10 or 11 or 12;
                var kind=primary?"fighter_primary":rocket?"fighter_rockets":bomb?"fighter_bomb":ability.AbilityId==38?"fighter_sacrifice":nonDamage?"fighter_utility":"fighter_unmodeled";
                var row=Row(fit,result,prefix+"/"+id,kind,f.InstanceId,f.TypeId,id,ability.AbilityId,roster,deployed:f.Deployed);
                row.Sources.Add(ability.AbilitySource);row.Sources.Add(ability.AssignmentSource);
                row.Constraints["independentCooldownSeconds"]=ability.CooldownSeconds is double cooldown?Available(cooldown,"s"):Missing("not_applicable","NO_SEPARATE_COOLDOWN_DECLARED","s");
                if(ability.Charges is {} charges){row.Constraints["sourceChargeCapacity"]=Available(charges.ChargeCount,"count");row.Constraints["sourceRearmTimeSeconds"]=Available(charges.RearmTimeSeconds,"s");}
                else row.Constraints["sourceChargeCapacity"]=Missing("not_applicable","NO_CHARGES_DECLARED_FOR_ABILITY","count");
                row.Constraints["refuelingSeconds"]=f.AbilityMetadata.RefuelingSeconds is double refuel?Available(refuel,"s"):Missing("unknown","NO_REFUEL_TIME_DECLARED","s");
                row.Constraints["serviceDuration"]=Missing("requires_policy","REARM_SCALING_AND_DOCKING_POLICY_REQUIRED","s");
                row.Assumptions.Add("fitted_roster_members_assumed_alive_no_current_deployment_or_resource_changes");
                EveFighterRocketInput? rocketInput=null;
                try{
                    if(primary){Cycle(row,AttributeEvaluator.Finite(f.PerMemberVolleyDamage*f.MemberIds.Count),f.CycleSeconds,f.PrimaryNominalDps,f.PerMemberVolleyDamage);
                        row.PerMemberComponents=Components(f.PerMemberDamageComponents);row.Application=new(){FighterParameters=f.PrimaryApplication,RangeMeters=f.OptimalMeters};}
                    else if(rocket){
                        rocketInput=EveFighterRockets.Project(source,result.FitHash,graph,roster,f.AbilityMetadata,store.Read("dogmaEffects",6431),evaluator,staticHeavyTorpedoes:true);
                        Cycle(row,rocketInput.FittedSquadronVolley,rocketInput.CycleSeconds,rocketInput.LoadedCycleDps,rocketInput.PerMemberDamage.Total,true);
                        row.PerMemberComponents=rocketInput.PerMemberDamage;row.Application=new(){MissileParameters=rocketInput.Application,RangeMeters=rocketInput.RangeMeters};
                        row.Assumptions.Add(rocketInput.Scope);
                    }else if(bomb&&result.FighterBombs.TryGetValue(f.InstanceId,out var b)){
                        Bomb(row,b.Payload,b.AbilityCycleSeconds);row.Metrics["volleyDamage"]=Missing("requires_policy","BOMB_COUNT_PER_MEMBER_AND_LIVING_MEMBER_POLICY_REQUIRED","hp");
                        row.Assumptions.Add(b.Scope);
                        if(result.MetricContext.Output?.FighterBombReferencePolicy is {} policy){
                            row.FighterBombReferencePolicy=policy;
                            var salvo=AttributeEvaluator.Finite(b.Payload.VolleyDamage*f.MemberIds.Count);
                            Cycle(row,salvo,b.AbilityCycleSeconds,AttributeEvaluator.Finite(salvo/b.AbilityCycleSeconds),b.Payload.VolleyDamage,true);
                            row.Constraints["referenceBombsPerActivation"]=Available(f.MemberIds.Count,"count");
                            row.Assumptions.Add(policy);
                            row.Assumptions.Add("all_fitted_members_alive_one_payload_each_same_target_geometry_no_bomb_mutual_destruction_or_supply_timeline");
                        }else row.Assumptions.Add("perMemberDamage_is_one_linked_payload_not_an_assumed_squadron_salvo");
                    }else if(ability.AbilityId==38){
                        if(f.AbilityMetadata.UninterpretedAssignmentFields.Count!=0)throw new EngineException("EVE_FIGHTER_SACRIFICE_METADATA","Uninterpreted assignment fields.");
                        var s=EveFighterSacrifice.Project(store,evaluator,prefix,roster,ability);row.Sacrifice=s;row.PerMemberComponents=s.PerMemberDamage;
                        row.Metrics["perMemberDamage"]=Available(s.PerMemberDamage.Total,"hp");
                        row.Metrics["volleyDamage"]=Available(s.SquadronDamage,"hp","single_activation_raw_per_target_v1");
                        row.Metrics["cycleSeconds"]=Missing("not_applicable","SACRIFICE_HAS_NO_REPEATING_CYCLE","s");
                        foreach(var metric in new[]{"nominalCycleDps","loadedCycleDps","reloadCycleDps","sustainedDps"})
                            row.Metrics[metric]=Missing("not_applicable","SQUADRON_DESTROYED_BY_ONE_SHOT_ABILITY","hp/s");
                        foreach(var metric in new[]{"appliedPerMemberDamage","appliedVolley","appliedCycleDps","appliedLoadedCycleDps"})
                            row.Metrics[metric]=Missing("unsupported",s.TargetApplicationReason,Unit(metric));
                        row.Constraints["membersDestroyed"]=Available(s.Members,"count");row.Constraints["activationDurationSeconds"]=Available(s.ActivationDurationSeconds,"s");
                        row.Application=new(){State="unsupported",Reason=s.TargetApplicationReason};row.Sources.Add(s.EffectSource);row.Assumptions.Add(s.Scope);
                        row.Calculation.Add(new("sum_sourced_per_fighter_damage_for_fitted_roster",s.Attributes.Values.Select(t=>t.Key).ToList(),"volleyDamage",s.RuleVersion));
                    }else if(nonDamage){
                        row.Status="not_applicable";row.Reason="NON_DAMAGE_ABILITY";
                        row.Application=new(){State="not_applicable",Reason=row.Reason};
                        foreach(var key in MetricNames)row.Metrics[key]=Missing("not_applicable",row.Reason,Unit(key));
                        if(ability.Duration is {} duration){
                            var t=evaluator.Evaluate(prefix,duration.Source.AttributeId);
                            if(t.UnitId!=101||t.Value<=0)throw new EngineException("EVE_FIGHTER_DURATION",t.Key);
                            row.Metrics["cycleSeconds"]=Available(t.Value/1000,"s");
                        }
                    }else throw new EngineException("OUTPUT_ABILITY_UNSUPPORTED","Damage semantics for this declared ability are not projected.");
                }catch(EngineException error){
                    row.Status="unsupported";row.Reason=error.Code;
                    row.Application=new(){State="unsupported",Reason=error.Code};
                    foreach(var key in MetricNames)row.Metrics[key]=Missing("unsupported",error.Code,Unit(key));
                }
                Trace(row,store,evaluator,prefix,bomb?"fighterBomb."+f.InstanceId:prefix);
                if(row.Status=="available"&&row.Sacrifice is null)ApplyTarget(row,result.MetricContext.Output?.Target,rocketInput);
                rows.Add(row);
            }
        }
        foreach(var entity in result.FighterEntities.Values.Where(f=>f.PrimaryRole!="attack_m")){
            var roster=fit.Fighters.Single(f=>f.Id==entity.InstanceId);var prefix="fighter."+entity.InstanceId;
            foreach(var ability in entity.AbilityMetadata.Abilities){
                var primary=entity.PrimaryRole=="missile"&&ability.Slot==0;
                var id=primary?"primary":"ability-"+ability.AbilityId;
                var row=Row(fit,result,prefix+"/"+id,primary?"fighter_missile_primary":"fighter_utility",entity.InstanceId,entity.TypeId,id,ability.AbilityId,roster,deployed:entity.Deployed);
                row.FighterSourceAttributes=entity.Attributes;row.Sources.Add(ability.AbilitySource);row.Sources.Add(ability.AssignmentSource);
                row.Constraints["independentCooldownSeconds"]=ability.CooldownSeconds is double cooldown?Available(cooldown,"s"):Missing("not_applicable","NO_SEPARATE_COOLDOWN_DECLARED","s");
                if(primary){
                    if(result.FighterMissilePrimaries.TryGetValue(entity.InstanceId,out var weapon)){
                        var p=weapon.Parameters;Cycle(row,weapon.VolleyDamage,p.CycleSeconds,weapon.NominalDps,p.PerMemberDamage.Total);row.PerMemberComponents=p.PerMemberDamage;
                        row.Application=new(){MissileParameters=p.Application,RangeMeters=p.RangeMeters};
                        row.Assumptions.Add(weapon.Scope);row.Constraints["sourceChargeCapacity"]=Missing("not_applicable","NO_CHARGES_DECLARED_FOR_PRIMARY","count");
                        ApplyTarget(row,result.MetricContext.Output?.Target);
                    }else{
                        row.Status="unsupported";row.Reason=result.FighterReadoutIssues[entity.InstanceId].Code;
                        foreach(var metric in MetricNames)row.Metrics[metric]=Missing(row.Status,row.Reason,Unit(metric));
                        row.Application=new(){State=row.Status,Reason=row.Reason};
                    }
                }else{
                    var known=ability.AbilityId is 2 or 4 or 5 or 9 or 10 or 11 or 12 or 13 or 16;
                    row.Status=known?"not_applicable":"unsupported";row.Reason=known?"NON_DAMAGE_ABILITY":"OUTPUT_ABILITY_UNSUPPORTED";
                    foreach(var metric in MetricNames)row.Metrics[metric]=Missing(row.Status,row.Reason,Unit(metric));
                    row.Application=new(){State=known?"not_applicable":"unsupported",Reason=row.Reason};
                    if(known&&ability.Duration is {} duration){var t=evaluator.Evaluate(prefix,duration.Source.AttributeId);if(t.UnitId!=101||t.Value<=0)throw new EngineException("EVE_FIGHTER_DURATION",t.Key);row.Metrics["cycleSeconds"]=Available(t.Value/1000,"s");}
                    row.Assumptions.Add("fitted_utility_source_only_target_eligibility_application_and_runtime_are_not_admitted");
                }
                Trace(row,store,evaluator,prefix);rows.Add(row);
            }
        }
        // Unloaded/offline installed weapons remain visible, without invented zero damage.
        foreach(var input in fit.Items.Where(i=>!rows.Any(r=>r.Source.InstanceId==i.Id&&r.Id.StartsWith("module.",StringComparison.Ordinal)))){
            var effects=SdeCompiler.Array(store.Read("typeDogma",input.TypeId),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
            if(effects.Any(e=>e is >=4489 and <=4492)){
                var unresolved=Row(fit,result,"module."+input.Id+"/attack","unresolved_module",input.Id,input.TypeId,"attack",online:input.Online);
                unresolved.Status=input.Online?"unsupported":"unavailable";
                unresolved.Reason=input.Online?"TARGETED_DOOMSDAY_STATIC_DAMAGE_POLICY_UNSUPPORTED":"MODULE_OFFLINE";
                unresolved.Application=new(){State=unresolved.Status,Reason=unresolved.Reason};
                foreach(var key in MetricNames)unresolved.Metrics[key]=Missing(unresolved.Status,unresolved.Reason,Unit(key));
                unresolved.Assumptions.Add("target_eligibility_fuel_activation_self_restrictions_and_delivery_not_adapted_no_infinite_cycle_dps");
                foreach(var effectId in effects.Where(e=>e is >=4489 and <=4492))unresolved.Sources.Add(store.Source("dogmaEffects",effectId));
                Trace(unresolved,store,evaluator,"module."+input.Id);rows.Add(unresolved);continue;
            }
            if(input.TypeId==EveDefenderStock.LauncherTypeId||!effects.Any(e=>e is 40 or 42 or 38))continue;
            var row=Row(fit,result,"module."+input.Id+"/attack","ship_weapon",input.Id,input.TypeId,"attack",online:input.Online,charge:input.ChargeTypeId);
            row.Status="unavailable";row.Reason=input.Online?"WEAPON_CHARGE_REQUIRED":"MODULE_OFFLINE";
            row.Application=new(){State=row.Status,Reason=row.Reason};
            foreach(var key in MetricNames)row.Metrics[key]=Missing("unavailable",row.Reason,Unit(key));
            var node=graph.Items.Single(n=>n.Id=="module."+input.Id);
            if(node.Attributes.ContainsKey(51)){
                var cycle=evaluator.Evaluate(node.Id,51);
                if(cycle.UnitId==101&&cycle.Value>0)row.Metrics["cycleSeconds"]=Available(cycle.Value/1000,"s");
            }
            Trace(row,store,evaluator,"module."+input.Id);rows.Add(row);
        }
        foreach(var row in rows){
            if(result.Inventory is {} inventory&&row.Id.StartsWith("module.",StringComparison.Ordinal)){
                var magazine=inventory.Magazines.SingleOrDefault(m=>m.ModuleId==row.Source.InstanceId);
                if(magazine is not null){row.Constraints["loadedCharges"]=Available(magazine.Loaded,"count");row.Assumptions.Add("declared_static_loaded_count_not_live_or_consumed_by_analysis");}
                row.Assumptions.Add("declared_finite_inventory_does_not_certify_unlimited_reserve_reload_projection_or_sustained_output");
            }
            ApplyLayer(row,result.MetricContext.Output?.Target);
        }
        return new(source,result.FitHash,rows,result.MetricContext.Output?.Selection is {} selection?Aggregate(rows,selection):null,[]);
    }
    static void Bomb(OutputContribution row,EveBombPayload payload,double cycle){
        row.PerMemberComponents=payload.Components;row.Application=new(){BombParameters=payload,RangeMeters=payload.BlastRadiusMeters};
        row.Metrics["perMemberDamage"]=Available(payload.VolleyDamage,"hp");
        row.Metrics["volleyDamage"]=Available(payload.VolleyDamage,"hp","single_activation_raw_per_target_v1");
        if(payload.Kind!="damage")row.Assumptions.Add("physical_payload_only_utility_effect_is_separate_not_hp_damage");
        row.Metrics["cycleSeconds"]=Available(cycle,"s");
        foreach(var metric in new[]{"nominalCycleDps","loadedCycleDps","reloadCycleDps"})row.Metrics[metric]=Missing("requires_policy","BOMB_LAUNCH_RATE_AND_SUPPLY_POLICY_REQUIRED","hp/s");
        row.Constraints["flightSeconds"]=Available(payload.FlightSeconds,"s");row.Constraints["flightSpeed"]=Available(payload.SpeedMetersPerSecond,"m/s");
        row.Calculation.Add(new("reference_linked_bomb_payload",["damage_components"],"perMemberDamage",row.Kind=="ship_bomb"?EveBombInputs.RuleVersion:EveFighterBombs.RuleVersion));
    }
}
