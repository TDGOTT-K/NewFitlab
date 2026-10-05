namespace NEngine.Core.Dogma;

public sealed record EveMetricReadout(string? ValuePath,double? Value,string Unit,string State,string? Reason,
    string Basis,IReadOnlyList<string> SourceAttributeKeys,IReadOnlyList<string> DependencyAttributeKeys,
    IReadOnlyList<string> SourcePaths,string SourceDetail,IReadOnlyList<string> ExcludedSources);

public sealed record EveMetricReadoutSet(string RuleVersion,string Scope,string Detail,
    IReadOnlyList<string> CoveredMetricIds,IReadOnlyDictionary<string,EveMetricReadout> Readings);

public static class EveMetricReadouts
{
    public const string RuleVersion="fit-metric-readouts-v21";
    public static EveMetricReadoutSet Empty=>new(RuleVersion,"named_ship_resource_sensor_receiver_motion_nanite_repair_injector_weapon_smartbomb_drone_and_drone_defense_fighter_primary_and_body_parameters_legacy_dps_defense_recharge_average_cap_and_per_instance_capacitor_contributions_not_all_public_metrics",
        "attribute_key_references_resolve_in_analysis_attributes",[],new Dictionary<string,EveMetricReadout>());
    private static readonly (string Id,string Unit,string UsedBasis,string CapacityKey)[] Resources = [
        ("cpu","cpu","fitted_module_cpu_usage","ship/48"),
        ("powergrid","pg","fitted_module_powergrid_usage","ship/11"),
        ("calibration","scalar","fitted_rig_upgrade_cost_sum","ship/1132"),
        ("droneBay","m3","all_fitted_drone_entity_volume_sum","ship/283"),
        ("droneBandwidth","Mbit/s","deployed_drone_entity_bandwidth_sum","ship/1271"),
        ("activeDrones","count","deployed_drone_entity_count","pilot/352"),
        ("fighterBay","m3","all_fitted_fighter_members_times_member_volume","ship/2055"),
        ("fighterTubes","count","deployed_fighter_squadron_count","ship/2216"),
        ("fighterClass.light","count","deployed_light_fighter_squadron_count","ship/2217"),
        ("fighterClass.support","count","deployed_support_fighter_squadron_count","ship/2218"),
        ("fighterClass.heavy","count","deployed_heavy_fighter_squadron_count","ship/2219"),
        ("cargo","m3","declared_cargo_stacks_plus_unmounted_physical_crystal_volume","ship/38"),
        ("launcherHardpoints","count","fitted_module_effect_40_signature_count","ship/101"),
        ("turretHardpoints","count","fitted_module_effect_42_signature_count","ship/102")];

    public static EveMetricReadoutSet Build(EveFitAnalysis analysis)
    {
        var rows=new Dictionary<string,EveMetricReadout>(StringComparer.Ordinal);
        var missing=analysis.ValidationState=="partial_static_dependencies"
            ?"READOUT_NOT_RETAINED_WITH_PARTIAL_STATIC_DEPENDENCIES":"READOUT_NOT_PROJECTED";
        static string Pointer(string key)=>key.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        void Add(string id,string? path,double? value,string unit,string basis,string[] keys,string[]? sources=null)
        {
            var present=value is not null;
            var excluded=present?[]:analysis.StaticDependencyIssues.Where(i=>i.UnresolvedAttributeKeys.Any(keys.Contains))
                .Select(i=>i.SourceId+"/"+i.EffectId+":"+i.Reason).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            var resolvable=keys.Where(analysis.Attributes.ContainsKey).ToArray();
            var sourceProjectionRetained=analysis.ValidationState!="partial_static_dependencies"||
                sources?.All(s=>s switch{"/droneEntities"=>analysis.DroneEntities.Count>0,
                    "/fighterEntities"=>analysis.FighterEntities.Count>0,"/inventory"=>analysis.Inventory is not null,_=>false})!=false;
            var paths=present&&sourceProjectionRetained?sources??[]:[];
            var sourceDetail=paths.Length>0?"projection_reference_available":
                sources is {Length:>0}&&present?"aggregate_basis_projection_not_retained":
                keys.Length>0?"attribute_trace_key_references":"declared_input_aggregate_basis";
            rows.Add(id,new(present?path:null,value,unit,present?"available":"unavailable",present?null:missing,basis,
                resolvable,keys,paths,sourceDetail,excluded));
        }
        foreach(var (id,unit,usedBasis,capacityKey) in Resources)
        {
            var index=analysis.Resources.FindIndex(r=>r.Id==id);
            var row=index<0?null:analysis.Resources[index];
            string[] usedKeys=id switch{"cpu"=>["ship/49"],"powergrid"=>["ship/15"],
                "calibration"=>analysis.MetricResourceSourceKeys.GetValueOrDefault("calibration")??[],_=>Array.Empty<string>()};
            string[] sourcePaths=id switch{
                "droneBay" or "droneBandwidth" or "activeDrones"=>["/droneEntities"],
                "fighterBay" or "fighterTubes" or "fighterClass.light" or "fighterClass.support" or "fighterClass.heavy"=>["/fighterEntities"],
                "cargo"=>["/inventory"],_=>[]};
            Add("resources."+id+".used",index<0?null:$"/resources/{index}/used",row?.Used,unit,usedBasis,usedKeys,sourcePaths);
            Add("resources."+id+".capacity",index<0?null:$"/resources/{index}/capacity",row?.Capacity,unit,
                "fitted_capacity_attribute",[capacityKey]);
        }
        Add("signatureRadiusMeters","/signatureRadiusMeters",analysis.SignatureRadiusMeters,"m","fitted_ship_signature_radius",["ship/552"]);
        var limits=analysis.TargetCountLimits;
        Add("targetCountLimits.pilotLimit","/targetCountLimits/pilotLimit",limits?.PilotLimit,"count","pilot_skill_target_limit",["pilot/192"]);
        Add("targetCountLimits.shipLimit","/targetCountLimits/shipLimit",limits?.ShipLimit,"count","fitted_ship_target_limit",["ship/192"]);
        Add("targetCountLimits.maximum","/targetCountLimits/maximum",limits?.Maximum,"count","minimum_of_pilot_and_ship_limits",["pilot/192","ship/192"]);
        var strengths=analysis.SensorStrengths;
        foreach(var (name,value,key) in new[]{("radar",strengths?.Radar,"ship/208"),("ladar",strengths?.Ladar,"ship/209"),
            ("magnetometric",strengths?.Magnetometric,"ship/210"),("gravimetric",strengths?.Gravimetric,"ship/211")})
            Add("sensorStrengths."+name,"/sensorStrengths/"+name,value,"native_sensor_strength",
                "fitted_ship_sensor_strength",[key]);
        foreach(var (id,key,unit,basis) in new[]{("lockingRangeMeters","ship/76","m","fitted_ship_max_target_range"),
            ("scanResolution","ship/564","native_unit_102","fitted_ship_scan_resolution")})
            Add(id,"/attributes/"+Pointer(key)+"/value",analysis.Attributes.GetValueOrDefault(key)?.Value,unit,basis,[key]);
        foreach(var (id,value,key,basis) in new[]{
            ("ecmStrengthMultiplier",analysis.EcmStrengthMultiplier,"ship/2253","fitted_ecm_receiver_strength_multiplier"),
            ("sensorBoostStrengthMultiplier",analysis.SensorBoostStrengthMultiplier,"ship/2135","fitted_sensor_assistance_receiver_strength_multiplier"),
            ("weaponDisruptionStrengthMultiplier",analysis.WeaponDisruptionStrengthMultiplier,"ship/2113","fitted_weapon_disruption_receiver_strength_multiplier"),
            ("sensorDampeningStrengthMultiplier",analysis.SensorDampeningStrengthMultiplier,"ship/2112","fitted_sensor_dampening_receiver_strength_multiplier"),
            ("energyWarfareMultiplier",analysis.EnergyWarfareMultiplier,"ship/2045","fitted_capacitor_warfare_receiver_strength_multiplier")})
            Add(id,"/"+id,value,"scalar",basis,[key]);
        EveMotionReceiverReadouts.Add(analysis,rows,missing);
        EveRepairParameterReadouts.Add(analysis,rows);
        EveCapacitorInjectorReadouts.Add(analysis,rows);
        EveCapacitorContributionReadouts.Add(analysis,rows);
        EveWeaponMetricReadouts.Add(analysis,rows);
        EveSmartbombMetricReadouts.Add(analysis,rows);
        EveDroneMetricReadouts.Add(analysis,rows);
        EveDroneDefenseReadouts.Add(analysis,rows);
        EveFighterMetricReadouts.Add(analysis,rows);
        string[] Paths(string name,IEnumerable<string> ids)=>ids.Order(StringComparer.Ordinal).Select(id=>"/"+name+"/"+Pointer(id)).ToArray();
        var weapons=Paths("weapons",analysis.Weapons.Keys);
        var smartbombs=Paths("smartbombs",analysis.Smartbombs.Keys);
        var drones=Paths("drones",analysis.Drones.Where(p=>p.Value.Deployed).Select(p=>p.Key));
        var stowedDrones=Paths("drones",analysis.Drones.Where(p=>!p.Value.Deployed).Select(p=>p.Key))
            .Select(p=>p+":STOWED_NOT_IN_LEGACY_DPS").ToArray();
        var utilityDrones=Paths("utilityDrones",analysis.UtilityDrones.Keys)
            .Select(p=>p+":UTILITY_DRONE_NOT_IN_LEGACY_DPS").ToArray();
        var fighters=Paths("fighters",analysis.Fighters.Where(p=>p.Value.Deployed).Select(p=>p.Key));
        var fighterMissiles=Paths("fighterMissilePrimaries",analysis.FighterMissilePrimaries
            .Where(p=>analysis.FighterEntities[p.Value.InstanceId].Deployed).Select(p=>p.Key));
        var deployedFighterEntities=Paths("fighterEntities",analysis.FighterEntities.Where(p=>p.Value.Deployed).Select(p=>p.Key));
        var stowedFighters=Paths("fighterEntities",analysis.FighterEntities.Where(p=>!p.Value.Deployed).Select(p=>p.Key))
            .Select(p=>p+":STOWED_NOT_IN_FIGHTER_PRIMARY_DPS").ToArray();
        var bombs=Paths("bombLaunchers",analysis.BombLaunchers.Keys)
            .Select(p=>p+":BOMB_REACTIVATION_POLICY_REQUIRED").ToArray();
        var defenders=analysis.Coverage.Select((c,index)=>(c,index)).Where(x=>x.c.EffectId==103&&x.c.Status=="outside_static_projection"&&x.c.Reason==EveDefenderStock.InterceptionScope)
            .Select(x=>"/coverage/"+x.index+":"+EveDefenderStock.InterceptionScope)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var breachers=analysis.Coverage.Select((c,index)=>(c,index)).Where(x=>x.c.Status=="outside_static_projection"&&x.c.Reason==EveBreacherPodLoading.OutputUnavailable)
            .Select(x=>"/coverage/"+x.index+":"+EveBreacherPodLoading.OutputUnavailable).ToArray();
        var staticBlockers=analysis.Coverage.Where(c=>c.Status=="unsupported_static")
            .Select(c=>c.SourceId+"/"+c.EffectId+":UNSUPPORTED_STATIC")
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var weaponSources=weapons.Concat(smartbombs).ToArray();
        var totalSources=weaponSources.Concat(drones).ToArray();
        void Legacy(string id,double? value,string? reason,string basis,string[] included,IEnumerable<string> excluded)
        {
            var present=value is not null;
            var blockers=excluded.Concat(reason=="STATIC_COVERAGE_INCOMPLETE"?staticBlockers:[])
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            rows.Add(id,new(present?"/"+id:null,value,"hp/s",present?"available":"unavailable",present?null:reason,
                basis,[],[],present?included:[],present?
                    (included.Length==0?"empty_included_source_set_available_zero":"projection_references_basis_only_not_exhaustive_attribute_provenance"):
                    reason=="STATIC_COVERAGE_INCOMPLETE"?"static_coverage_incomplete_known_blockers_only":"policy_blocker_known_sources_only",blockers));
        }
        var weaponReason=analysis.WeaponNominalDpsUnavailableReason;
        var droneReason=analysis.StaticCoverageComplete?null:"STATIC_COVERAGE_INCOMPLETE";
        var primaryReason=analysis.FighterPrimaryNominalDpsUnavailableReason;
        var totalReason=analysis.NominalDpsUnavailableReason;
        var coldReason=totalReason??(analysis.ColdSustainedDps is null?"COLD_RELOAD_OR_FIXED_CRYSTAL_REFERENCE_UNAVAILABLE":null);
        var fighterBlockers=deployedFighterEntities.Select(p=>p+":FIGHTER_TOTAL_DPS_POLICY_REQUIRED");
        var coldBlockers=Paths("weapons",analysis.Weapons.Where(p=>p.Value.Reload is null&&p.Value.Crystal?.FixedRuntimeSupported!=true).Select(p=>p.Key))
            .Select(p=>p+":COLD_RELOAD_OR_FIXED_CRYSTAL_REFERENCE_UNAVAILABLE");
        Legacy("weaponNominalDps",analysis.WeaponNominalDps,weaponReason,"fitted_initial_cycle_weapon_and_smartbomb_raw_per_target",
            weaponSources,weaponReason=="BOMB_REACTIVATION_POLICY_REQUIRED"?bombs:weaponReason==EveDefenderStock.InterceptionScope?defenders:weaponReason==EveBreacherPodLoading.OutputUnavailable?breachers:[]);
        Legacy("droneNominalDps",analysis.DroneNominalDps,droneReason,"deployed_combat_drone_initial_cycle_raw_per_target",
            drones,stowedDrones.Concat(utilityDrones));
        Legacy("fighterPrimaryNominalDps",analysis.FighterPrimaryNominalDps,primaryReason,"deployed_fighter_primary_and_missile_primary_raw_per_target",
            fighters.Concat(fighterMissiles).Concat(deployedFighterEntities).ToArray(),stowedFighters.Concat(
                Paths("fighterEntities",analysis.FighterReadoutIssues.Keys.Where(id=>analysis.FighterEntities[id].Deployed))
                    .Select(p=>p+":FIGHTER_PRIMARY_PROJECTION_INCOMPLETE")));
        Legacy("nominalDps",analysis.NominalDps,totalReason,"legacy_weapon_plus_deployed_drone_nominal_excludes_fighters",
            totalSources,stowedDrones.Concat(utilityDrones).Concat(totalReason=="FIGHTER_TOTAL_DPS_POLICY_REQUIRED"?fighterBlockers:
                totalReason=="BOMB_REACTIVATION_POLICY_REQUIRED"?bombs:totalReason==EveDefenderStock.InterceptionScope?defenders:totalReason==EveBreacherPodLoading.OutputUnavailable?breachers:[]));
        Legacy("maximumNominalDps",analysis.MaximumNominalDps,totalReason,"legacy_entropic_maximum_reference_plus_smartbomb_and_deployed_drone",
            totalSources,stowedDrones.Concat(utilityDrones).Concat(totalReason=="FIGHTER_TOTAL_DPS_POLICY_REQUIRED"?fighterBlockers:
                totalReason=="BOMB_REACTIVATION_POLICY_REQUIRED"?bombs:totalReason==EveDefenderStock.InterceptionScope?defenders:totalReason==EveBreacherPodLoading.OutputUnavailable?breachers:[]));
        Legacy("coldSustainedDps",analysis.ColdSustainedDps,coldReason,"legacy_cold_full_magazine_reload_or_fixed_crystal_reference_not_finite_supply",
            totalSources,stowedDrones.Concat(utilityDrones).Concat(totalReason=="FIGHTER_TOTAL_DPS_POLICY_REQUIRED"?fighterBlockers:
                totalReason=="BOMB_REACTIVATION_POLICY_REQUIRED"?bombs:totalReason==EveDefenderStock.InterceptionScope?defenders:totalReason==EveBreacherPodLoading.OutputUnavailable?breachers:
                coldReason=="COLD_RELOAD_OR_FIXED_CRYSTAL_REFERENCE_UNAVAILABLE"?coldBlockers:[]));
        EveDefenseRechargeReadouts.Add(analysis,rows,missing);
        return new(RuleVersion,"named_ship_resource_sensor_receiver_motion_nanite_repair_injector_weapon_smartbomb_drone_and_drone_defense_fighter_primary_and_body_parameters_legacy_dps_defense_recharge_average_cap_and_per_instance_capacitor_contributions_not_all_public_metrics",
            "attribute_key_references_resolve_in_analysis_attributes",rows.Keys.ToArray(),rows);
    }
}
