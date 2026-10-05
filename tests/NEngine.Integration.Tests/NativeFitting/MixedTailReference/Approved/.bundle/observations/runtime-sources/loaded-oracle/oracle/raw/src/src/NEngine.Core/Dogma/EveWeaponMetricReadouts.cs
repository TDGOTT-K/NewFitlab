namespace NEngine.Core.Dogma;

internal static class EveWeaponMetricReadouts
{
    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        foreach(var (instance,weapon) in analysis.Weapons.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var segment=Escape(instance);
            var prefix="weapons/"+segment+"/";
            var pointer="/"+prefix;
            var module="module."+instance+"/";
            var charge="charge."+instance+"/";
            var cycleKey=module+"51";
            string[] multiplier=weapon.Turret is not null||weapon.Vorton is not null?[module+"64"]:[];
            var damageKeys=new[]{114,116,117,118}.Select(id=>charge+id).Concat(multiplier).ToArray();
            var context=new[]{"/fitHash","/ruleVersion","/sourceSha256",pointer+"mechanism",pointer+"typeId",pointer+"chargeTypeId"};
            void AddRow(string field,double value,string unit,string basis,string[] keys,string[] exclusions,string[]? extraPaths=null)
            {
                rows.Add(prefix+field,new(pointer+field,value,unit,"available",null,basis,
                    keys.Where(analysis.Attributes.ContainsKey).ToArray(),keys,extraPaths is null?context:[..context,..extraPaths],
                    "fitted_raw_weapon_projection_not_selected_target_or_runtime_delivery",exclusions));
            }
            AddRow("cycleSeconds",weapon.CycleSeconds,"s","fitted_duration_milliseconds_divided_by_1000",
                [cycleKey],["RELOAD_AND_RUNTIME_ACTIVATION_NOT_INCLUDED"]);
            foreach(var (channel,id) in new[]{("em",114),("explosive",116),("kinetic",117),("thermal",118)})
                AddRow("components/"+channel,weapon.Components[channel],"hp","fitted_charge_channel_damage_per_activation",
                    [charge+id,..multiplier],["TARGET_RESISTANCE_AND_APPLICATION_NOT_INCLUDED"]);
            AddRow("volleyDamage",weapon.VolleyDamage,"hp","sum_of_fitted_raw_charge_channels_per_activation",
                damageKeys,["TARGET_RESISTANCE_AND_APPLICATION_NOT_INCLUDED"]);
            AddRow("nominalDps",weapon.NominalDps,"hp/s","fitted_raw_volley_divided_by_initial_cycle",
                [..damageKeys,cycleKey],["TARGET_RESISTANCE_AND_APPLICATION_NOT_INCLUDED",
                    "RELOAD_FINITE_AMMO_CAPACITOR_AND_RUNTIME_DELIVERY_NOT_INCLUDED"]);
            if(weapon.Turret is { } turret)
            {
                AddRow("turret/optimalMeters",turret.OptimalMeters,"m","fitted_turret_optimal_range",
                    [module+"54"],["SELECTED_TARGET_GEOMETRY_AND_HIT_CHANCE_NOT_INCLUDED"]);
                AddRow("turret/settings/tracking",turret.Settings.Tracking,"scalar","fitted_turret_tracking_native_attribute_unit",
                    [module+"160"],["SELECTED_TARGET_ANGULAR_VELOCITY_AND_HIT_CHANCE_NOT_INCLUDED"]);
                AddRow("turret/settings/signatureResolutionMeters",turret.Settings.SignatureResolutionMeters,"m","fitted_turret_signature_resolution",
                    [module+"620"],["SELECTED_TARGET_SIGNATURE_AND_HIT_CHANCE_NOT_INCLUDED"]);
                AddRow("turret/settings/falloffMeters",turret.Settings.FalloffMeters,"m","fitted_turret_accuracy_falloff",
                    [module+"158"],["SELECTED_TARGET_DISTANCE_AND_HIT_CHANCE_NOT_INCLUDED"]);
            }
            if(weapon.MissileApplication is { } application)
            {
                AddRow("missileApplication/explosionRadiusMeters",application.ExplosionRadiusMeters,"m","fitted_charge_explosion_radius",
                    [charge+"654"],["SELECTED_TARGET_SIGNATURE_SPEED_AND_RESISTANCE_NOT_INCLUDED"]);
                AddRow("missileApplication/explosionVelocityMetersPerSecond",application.ExplosionVelocityMetersPerSecond,"m/s","fitted_charge_explosion_velocity",
                    [charge+"653"],["SELECTED_TARGET_SIGNATURE_SPEED_AND_RESISTANCE_NOT_INCLUDED"]);
                AddRow("missileApplication/reductionExponent",application.ReductionExponent,"scalar","fitted_charge_direct_reduction_exponent",
                    [charge+"1353"],["SELECTED_TARGET_SIGNATURE_SPEED_AND_RESISTANCE_NOT_INCLUDED"]);
            }
            if(weapon.MissileFlight is { } flight)
            {
                var flightContext=new[]{pointer+"missileFlight/velocityUnitBinding",pointer+"missileFlight/scope"};
                string[] flightExclusions=["ACCELERATION_TARGET_MOTION_INTERCEPTION_AND_RUNTIME_DELIVERY_NOT_INCLUDED"];
                AddRow("missileFlight/speedMetersPerSecond",flight.SpeedMetersPerSecond,"m/s","fitted_charge_legacy_max_velocity_display_m_per_second",
                    [charge+"37"],flightExclusions,flightContext);
                AddRow("missileFlight/lifetimeSeconds",flight.LifetimeSeconds,"s","fitted_charge_explosion_delay_milliseconds_divided_by_1000",
                    [charge+"281"],flightExclusions,flightContext);
                AddRow("missileFlight/hitpoints",flight.Hitpoints,"hp","fitted_charge_flight_hitpoints",
                    [charge+"9"],flightExclusions,flightContext);
                if(flight.SignatureRadiusMeters is double signature)
                    AddRow("missileFlight/signatureRadiusMeters",signature,"m","fitted_charge_flight_signature_radius",
                        [charge+"552"],flightExclusions,flightContext);
                AddRow("missileFlight/nominalPathMeters",flight.NominalPathMeters,"m","straight_path_speed_times_lifetime_without_acceleration_or_target_motion",
                    [charge+"37",charge+"281"],flightExclusions,flightContext);
            }
            if(weapon.Reload is { } reload)
            {
                var reloadContext=new[]{pointer+"reload/ruleVersion",pointer+"reload/scope",pointer+"reload/attributeKeys"};
                string[] stockExclusions=["AUTHORED_STOCK_TRANSFER_AND_RUNTIME_CONSUMPTION_NOT_INCLUDED"];
                AddRow("reload/magazineCubicMeters",reload.MagazineCubicMeters,"m3","explicit_fitted_module_magazine_capacity",
                    [module+"38"],stockExclusions,reloadContext);
                AddRow("reload/chargeCubicMeters",reload.ChargeCubicMeters,"m3","explicit_fitted_charge_volume",
                    [charge+"161"],stockExclusions,reloadContext);
                AddRow("reload/magazineCharges",reload.MagazineCharges,"count","floor_decimal_magazine_capacity_divided_by_charge_volume",
                    [module+"38",charge+"161"],stockExclusions,reloadContext);
                AddRow("reload/reloadSeconds",reload.ReloadSeconds,"s","fitted_reload_milliseconds_divided_by_1000",
                    [module+"1795"],["RUNTIME_RELOAD_SCHEDULING_NOT_INCLUDED"],reloadContext);
                AddRow("reload/coldSustainedDps",reload.ColdSustainedDps,"hp/s","raw_volley_times_full_magazine_activations_divided_by_cycles_plus_reload",
                    [..damageKeys,cycleKey,module+"38",charge+"161",module+"1795",module+"56"],
                    ["UNLIMITED_RESERVE_ASSUMED","FINITE_AMMO_TARGET_APPLICATION_CAPACITOR_AND_RUNTIME_DELIVERY_NOT_INCLUDED"],reloadContext);
            }
            if(weapon.Vorton is { } vorton)
            {
                var vortonContext=new[]{pointer+"vorton/ruleVersion",pointer+"vorton/scope",pointer+"vorton/topology",
                    pointer+"vorton/requiredBattlePolicy"};
                string[] exclusions=["SELECTED_PRIMARY_SECONDARIES_RECEIVER_AND_RUNTIME_CHAIN_DAMAGE_NOT_INCLUDED"];
                AddRow("vorton/optimalMeters",vorton.OptimalMeters,"m","fitted_vorton_primary_optimal_range",
                    [module+"54"],exclusions,vortonContext);
                AddRow("vorton/arcRadiusMeters",vorton.ArcRadiusMeters,"m","fitted_vorton_primary_centered_secondary_radius",
                    [module+"3036"],exclusions,vortonContext);
                AddRow("vorton/maximumTargets",vorton.MaximumTargets,"count","fitted_vorton_total_target_limit_not_selected_targets",
                    [module+"3037"],exclusions,vortonContext);
                AddRow("vorton/maximumSecondaryTargets",vorton.MaximumSecondaryTargets,"count","total_limit_minus_one_primary",
                    [module+"3037"],exclusions,vortonContext);
                AddRow("vorton/application/explosionRadiusMeters",vorton.Application.ExplosionRadiusMeters,"m","fitted_vorton_primary_explosion_radius",
                    [module+"654"],exclusions,vortonContext);
                AddRow("vorton/application/explosionVelocityMetersPerSecond",vorton.Application.ExplosionVelocityMetersPerSecond,"m/s","fitted_vorton_primary_explosion_velocity",
                    [module+"653"],exclusions,vortonContext);
                AddRow("vorton/application/reductionExponent",vorton.Application.ReductionExponent,"scalar","fitted_vorton_primary_direct_reduction_exponent",
                    [module+"1353"],exclusions,vortonContext);
            }
            if(weapon.Entropic is { } entropic)
            {
                var rampContext=new[]{pointer+"entropic/ruleVersion",pointer+"entropic/scope",pointer+"entropic/attributeKeys"};
                string[] exclusions=["TARGET_APPLICATION_CAPACITOR_INTERRUPTION_AND_RUNTIME_SPOOL_NOT_INCLUDED"];
                AddRow("entropic/stepPercent",entropic.StepPercent,"%","fitted_entropic_absolute_step_fraction_times_100",
                    [module+"2733"],exclusions,rampContext);
                AddRow("entropic/maximumBonusPercent",entropic.MaximumBonusPercent,"%","fitted_entropic_absolute_maximum_fraction_times_100",
                    [module+"2734"],exclusions,rampContext);
                AddRow("entropic/coldDps",entropic.ColdDps,"hp/s","fitted_entropic_raw_cold_volley_divided_by_cycle",
                    [..damageKeys,cycleKey],exclusions,rampContext);
                AddRow("entropic/maximumDps",entropic.MaximumDps,"hp/s","fitted_entropic_raw_cold_volley_times_maximum_multiplier_divided_by_cycle",
                    [..damageKeys,cycleKey,module+"2734"],exclusions,rampContext);
                AddRow("entropic/rampSteps",entropic.RampSteps,"count","ceiling_maximum_bonus_divided_by_step",
                    [module+"2733",module+"2734"],exclusions,rampContext);
                AddRow("entropic/rampTimeSeconds",entropic.RampTimeSeconds,"s","ramp_steps_times_initial_fitted_cycle",
                    [module+"2733",module+"2734",cycleKey],exclusions,rampContext);
            }
        }
    }
}
