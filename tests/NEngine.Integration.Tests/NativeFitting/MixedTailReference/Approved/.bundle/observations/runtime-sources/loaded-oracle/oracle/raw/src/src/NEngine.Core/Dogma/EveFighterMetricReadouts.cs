namespace NEngine.Core.Dogma;

internal static class EveFighterMetricReadouts
{
    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        void Project(string id,string path,string entityPath,string field,double value,string unit,string basis,string[] keys,bool deployed,
            string detail="fitted_fighter_primary_before_target_application_and_ability_selection",
            string exclusion="TARGET_APPLICATION_OPTIONAL_ABILITIES_AND_RUNTIME_DELIVERY_NOT_INCLUDED")
        {
            rows.Add(id+field,new(path+field,value,unit,"available",null,basis,
                keys.Where(analysis.Attributes.ContainsKey).ToArray(),keys,
                ["/fitHash","/ruleVersion","/sourceSha256",path+"typeId",entityPath+"memberIds",entityPath+"deployed"],
                detail,deployed?[exclusion]:["STOWED_FIGHTER_NOT_IN_DEPLOYED_AGGREGATE",exclusion]));
        }
        foreach(var (instance,entity) in analysis.FighterEntities.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var prefix="fighterEntities/"+Escape(instance)+"/";
            var pointer="/"+prefix;
            var source="fighter."+instance+"/";
            foreach(var (field,value,unit,basis,key) in new[]{
                ("maximumMembers",(double)entity.MaximumMembers,"count","fitted_squadron_member_limit",source+"2215"),
                ("volumePerMemberCubicMeters",entity.VolumePerMemberCubicMeters,"m3","fitted_fighter_member_volume",source+"161"),
                ("maximumSpeedMetersPerSecond",entity.MaximumSpeedMetersPerSecond,"m/s","fitted_fighter_maximum_speed",source+"37"),
                ("signatureRadiusMeters",entity.SignatureRadiusMeters,"m","fitted_fighter_signature_radius",source+"552")})
                Project(prefix,pointer,pointer,field,value,unit,basis,[key],entity.Deployed,
                    "fitted_static_fighter_body_not_runtime_admission",
                    "RUNTIME_FIGHTER_MOTION_AND_ABILITY_EFFECTS_NOT_INCLUDED");
        }
        foreach(var (instance,fighter) in analysis.Fighters.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var prefix="fighters/"+Escape(instance)+"/";
            var pointer="/"+prefix;
            var entity="/fighterEntities/"+Escape(instance)+"/";
            var source="fighter."+instance+"/";
            var damage=new[]{2227,2230,2229,2228}.Select(id=>source+id).Append(source+"2226").ToArray();
            foreach(var (channel,attribute) in new[]{("em",2227),("explosive",2230),("kinetic",2229),("thermal",2228)})
                Project(prefix,pointer,entity,"perMemberDamageComponents/"+channel,fighter.PerMemberDamageComponents[channel],"hp",
                    "fitted_primary_channel_times_damage_multiplier",[source+attribute,source+"2226"],fighter.Deployed);
            Project(prefix,pointer,entity,"perMemberVolleyDamage",fighter.PerMemberVolleyDamage,"hp",
                "sum_of_fitted_per_member_primary_channels",damage,fighter.Deployed);
            Project(prefix,pointer,entity,"cycleSeconds",fighter.CycleSeconds,"s",
                "fitted_primary_duration_milliseconds_divided_by_1000",[source+"2233"],fighter.Deployed);
            Project(prefix,pointer,entity,"primaryNominalDps",fighter.PrimaryNominalDps,"hp/s",
                "per_member_volley_times_fitted_members_divided_by_cycle",
                [..damage,source+"2233"],fighter.Deployed);
            Project(prefix,pointer,entity,"maximumMembers",fighter.MaximumMembers,"count",
                "fitted_squadron_member_limit",[source+"2215"],fighter.Deployed);
            Project(prefix,pointer,entity,"optimalMeters",fighter.OptimalMeters,"m",
                "fitted_primary_optimal_range",[source+"2236"],fighter.Deployed);
            Project(prefix,pointer,entity,"primaryApplication/falloffMeters",fighter.PrimaryApplication.FalloffMeters,"m",
                "fitted_primary_range_falloff",[source+"2237"],fighter.Deployed);
            Project(prefix,pointer,entity,"primaryApplication/application/explosionRadiusMeters",
                fighter.PrimaryApplication.Application.ExplosionRadiusMeters,"m",
                "fitted_primary_explosion_radius",[source+"2234"],fighter.Deployed);
            Project(prefix,pointer,entity,"primaryApplication/application/explosionVelocityMetersPerSecond",
                fighter.PrimaryApplication.Application.ExplosionVelocityMetersPerSecond,"m/s",
                "fitted_primary_explosion_velocity",[source+"2235"],fighter.Deployed);
            Project(prefix,pointer,entity,"primaryApplication/application/reductionExponent",
                fighter.PrimaryApplication.Application.ReductionExponent,"scalar",
                "log_fitted_reduction_divided_by_log_fitted_sensitivity",
                [source+"2231",source+"2232"],fighter.Deployed);
            Project(prefix,pointer,entity,"maximumSpeedMetersPerSecond",fighter.MaximumSpeedMetersPerSecond,"m/s",
                "fitted_fighter_maximum_speed",[source+"37"],fighter.Deployed);
            Project(prefix,pointer,entity,"signatureRadiusMeters",fighter.SignatureRadiusMeters,"m",
                "fitted_fighter_signature_radius",[source+"552"],fighter.Deployed);
        }
        foreach(var (instance,primary) in analysis.FighterMissilePrimaries.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var prefix="fighterMissilePrimaries/"+Escape(instance)+"/";
            var pointer="/"+prefix;
            var entity="/fighterEntities/"+Escape(instance)+"/";
            var source="fighter."+instance+"/";
            var damage=new[]{2131,2134,2133,2132}.Select(id=>source+id).Append(source+"2130").ToArray();
            var deployed=analysis.FighterEntities[instance].Deployed;
            foreach(var (channel,attribute,value) in new[]{
                ("em",2131,primary.Parameters.PerMemberDamage.Em),
                ("explosive",2134,primary.Parameters.PerMemberDamage.Explosive),
                ("kinetic",2133,primary.Parameters.PerMemberDamage.Kinetic),
                ("thermal",2132,primary.Parameters.PerMemberDamage.Thermal)})
                Project(prefix,pointer,entity,"parameters/perMemberDamage/"+channel,value,"hp",
                    "fitted_missile_primary_channel_times_damage_multiplier",[source+attribute,source+"2130"],deployed);
            Project(prefix,pointer,entity,"parameters/cycleSeconds",primary.Parameters.CycleSeconds,"s",
                "fitted_missile_primary_duration_milliseconds_divided_by_1000",[source+"2182"],deployed);
            Project(prefix,pointer,entity,"volleyDamage",primary.VolleyDamage,"hp",
                "fitted_missile_primary_per_member_damage_times_members",damage,deployed);
            Project(prefix,pointer,entity,"nominalDps",primary.NominalDps,"hp/s",
                "fitted_missile_primary_volley_divided_by_cycle",
                [..damage,source+"2182"],deployed);
            Project(prefix,pointer,entity,"parameters/maximumMembers",primary.Parameters.MaximumMembers,"count",
                "fitted_missile_primary_member_limit",[source+"2215"],deployed);
            Project(prefix,pointer,entity,"parameters/perMemberDamage/total",primary.Parameters.PerMemberDamage.Total,"hp",
                "sum_of_fitted_missile_primary_channels",damage,deployed);
            Project(prefix,pointer,entity,"parameters/rangeMeters",primary.Parameters.RangeMeters,"m",
                "fitted_missile_primary_range",[source+"2149"],deployed);
            Project(prefix,pointer,entity,"parameters/application/explosionRadiusMeters",
                primary.Parameters.Application.ExplosionRadiusMeters,"m",
                "fitted_missile_primary_explosion_radius",[source+"2125"],deployed);
            Project(prefix,pointer,entity,"parameters/application/explosionVelocityMetersPerSecond",
                primary.Parameters.Application.ExplosionVelocityMetersPerSecond,"m/s",
                "fitted_missile_primary_explosion_velocity",[source+"2126"],deployed);
            Project(prefix,pointer,entity,"parameters/application/reductionExponent",
                primary.Parameters.Application.ReductionExponent,"scalar",
                "log_fitted_reduction_divided_by_log_fitted_sensitivity",
                [source+"2127",source+"2128"],deployed);
        }
    }
}
