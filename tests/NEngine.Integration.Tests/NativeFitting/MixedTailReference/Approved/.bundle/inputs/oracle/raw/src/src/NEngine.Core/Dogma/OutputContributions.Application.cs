namespace NEngine.Core.Dogma;

public static partial class OutputContributions
{
    static void ApplyTarget(OutputContribution row,OutputTarget? target,EveFighterRocketInput? rockets=null){
        void Unavailable(string reason){
            row.Application=row.Application with{State="requires_target",Reason=reason};
            foreach(var metric in new[]{"appliedPerMemberDamage","appliedVolley","appliedCycleDps","appliedLoadedCycleDps"})row.Metrics[metric]=Missing("requires_target",reason,Unit(metric));
        }
        if(target is null){Unavailable("COMMON_TARGET_GEOMETRY_REQUIRED");return;}
        var p=row.Application;double applied;var volley=row.Metrics["volleyDamage"].Value;
        if(p.BombParameters is {} bomb){
            if(target.SignatureMeters is not double signature||target.BombDetonationDistanceMeters is not double distance){Unavailable("TARGET_SIGNATURE_AND_DISTANCE_FROM_DETONATION_REQUIRED");return;}
            var process=BombApplication.Apply(bomb.VolleyDamage,signature,bomb.ExplosionRadiusMeters);var inside=distance<=bomb.BlastRadiusMeters;
            row.Application=p with{State="available_per_payload",BombProcess=process,InRange=inside};
            row.Metrics["appliedPerMemberDamage"]=Available(inside?process.AppliedBeforeResistances:0,"hp");
            row.Metrics["appliedVolley"]=row.Kind=="fighter_bomb"?Missing("requires_policy","BOMB_COUNT_PER_MEMBER_AND_LIVING_MEMBER_POLICY_REQUIRED","hp"):
                Available(inside?process.AppliedBeforeResistances:0,"hp","single_activation_applied_before_resistances_v1:"+Wire.Hash(target));
            foreach(var metric in new[]{"appliedCycleDps","appliedLoadedCycleDps"})row.Metrics[metric]=Missing("requires_policy","BOMB_LAUNCH_RATE_AND_SUPPLY_POLICY_REQUIRED","hp/s");
            if(row.Kind=="fighter_bomb"&&row.FighterBombReferencePolicy is not null){
                var salvo=AttributeEvaluator.Finite((inside?process.AppliedBeforeResistances:0)*row.Source.MemberCount!.Value);
                row.Metrics["appliedVolley"]=Available(salvo,"hp","single_activation_applied_before_resistances_v1:"+Wire.Hash(target));
                row.Metrics["appliedLoadedCycleDps"]=Available(AttributeEvaluator.Finite(salvo/row.Metrics["cycleSeconds"].Value!.Value),"hp/s","loaded_cycle_target_before_resistances_v1:"+Wire.Hash(target));
                row.Application=row.Application with{State="available_loaded_cycle_reference"};
                row.Calculation.Add(new("one_linked_payload_per_fitted_member_same_geometry",["perMemberDamage","source.memberCount","application.bombParameters","metricContext.output.target"],"appliedVolley","BombApplication.Apply"));
            }
            row.Assumptions.Add("target_geometry_at_detonation_assumes_payload_survives_and_reaches_that_point");return;
        }
        if(volley is null)return;
        if(p.TurretParameters is {} turret){
            if(target.SignatureMeters is not double signature||target.DistanceMeters is not double distance||target.AngularRadiansPerSecond is not double angular){Unavailable("TARGET_SIGNATURE_DISTANCE_AND_ANGULAR_VELOCITY_REQUIRED");return;}
            var process=TurretMath.Chance(distance,angular,signature,turret.OptimalMeters,turret.Settings);
            applied=AttributeEvaluator.Finite(volley.Value*process.ExpectedMultiplier);row.Application=p with{State="available_expectation",TurretProcess=process};
            row.Assumptions.Add("turret_expected_hit_quality_not_a_sampled_battle_hit");
        }else if(p.FighterParameters is {} fighter){
            if(target.SignatureMeters is not double signature||target.DistanceMeters is not double distance||target.SpeedMetersPerSecond is not double speed){Unavailable("TARGET_SIGNATURE_DISTANCE_AND_SPEED_REQUIRED");return;}
            var process=FighterAttackMath.Apply(fighter,row.Metrics["perMemberDamage"].Value!.Value,p.RangeMeters!.Value,new(row.Source.MemberCount!.Value,distance,signature,speed));
            applied=process.AppliedBeforeResistances;row.Application=p with{State="available",FighterProcess=process};
        }else if(rockets is not null){
            if(target.SignatureMeters is not double signature||target.DistanceMeters is not double distance||target.SpeedMetersPerSecond is not double speed){Unavailable("TARGET_SIGNATURE_DISTANCE_AND_SPEED_REQUIRED");return;}
            var process=EveFighterRockets.Apply(rockets,new(rockets.FittedMembers,distance,signature,speed));applied=process.AppliedBeforeResistances;
            row.Application=p with{State="available_loaded_cycle",RocketProcess=process,InRange=process.InRange};
        }else if(p.MissileParameters is {} missile){
            if(target.SignatureMeters is not double signature||target.SpeedMetersPerSecond is not double speed){Unavailable("TARGET_SIGNATURE_AND_SPEED_REQUIRED");return;}
            var process=MissileMath.Apply(missile,signature,speed,volley.Value);applied=process.AppliedBeforeResistances;
            row.Application=p with{State="available_assuming_delivery",MissileProcess=process};
            if(p.MissileFlight is {} flight){
                if(target.DistanceMeters is not double distance){Unavailable("MISSILE_TARGET_DISTANCE_REQUIRED");return;}
                var inside=distance<=flight.NominalPathMeters;
                if(!inside)applied=0;
                row.Application=row.Application with{InRange=inside};
                row.Assumptions.Add("nominal_straight_path_range_gate_no_acceleration_or_target_pursuit");
            }
            if(row.Kind=="fighter_missile_primary"){
                row.Assumptions.Add("geometry_application_before_special_receiver_2189_requires_explicit_multiplier_for_effective_output");
                if(target.DistanceMeters is not double distance){Unavailable("FIGHTER_MISSILE_TARGET_DISTANCE_REQUIRED");return;}
                var inside=distance<=p.RangeMeters;if(!inside)applied=0;row.Application=row.Application with{InRange=inside};
            }
            row.Assumptions.Add("delivery_assumed_no_flight_delay_or_interception_loss");
            if(p.VortonParameters is {} vorton){
                if(target.DistanceMeters is not double distance){Unavailable("VORTON_TARGET_DISTANCE_REQUIRED");return;}
                var inside=distance<=vorton.OptimalMeters;if(!inside)applied=0;row.Application=row.Application with{InRange=inside};
                row.Assumptions.Add("vorton_single_target_before_receiver_6186_no_secondary_target_count");
            }
        }else if(row.Kind=="smartbomb"){
            if(target.DistanceMeters is not double distance){Unavailable("TARGET_DISTANCE_REQUIRED");return;}
            var inside=distance<=p.RangeMeters;applied=inside?volley.Value:0;row.Application=p with{State="available",InRange=inside};
        }else{Unavailable("NO_SUPPORTED_TARGET_APPLICATION_PROJECTOR");return;}
        var key=Wire.Hash(target);row.Metrics["appliedVolley"]=Available(applied,"hp","single_activation_applied_before_resistances_v1:"+key);
        row.Metrics["appliedPerMemberDamage"]=Available(applied/row.Source.MemberCount!.Value,"hp");
        var rate=AttributeEvaluator.Finite(applied/row.Metrics["cycleSeconds"].Value!.Value);
        row.Metrics["appliedLoadedCycleDps"]=Available(rate,"hp/s","loaded_cycle_target_before_resistances_v1:"+key);
        row.Metrics["appliedCycleDps"]=row.Kind=="fighter_rockets"?Missing("requires_policy","FINITE_ABILITY_USE_APPLIED_LOADED_CYCLE_BASIS","hp/s"):
            Available(rate,"hp/s","fitted_initial_spool_cycle_target_before_resistances_v1:"+key);
        row.Calculation.Add(new("reference_target_application_projector",["volleyDamage","application.parameters","metricContext.output.target"],"appliedVolley",row.Application.FighterProcess?.RuleVersion??row.Application.MissileProcess?.RuleVersion??row.Application.RocketProcess?.Application.RuleVersion??(row.Application.TurretProcess is not null?TurretMath.RuleVersion:"radius_membership")));
    }
}
