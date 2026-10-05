namespace NEngine.Core.Dogma;

internal static class EveDroneMetricReadouts
{
    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        foreach(var (instance,drone) in analysis.Drones.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var prefix="drones/"+Escape(instance)+"/";
            var pointer="/"+prefix;
            var source="drone."+instance+"/";
            var damage=new[]{114,116,117,118}.Select(id=>source+id).Append(source+"64").ToArray();
            var context=new[]{"/fitHash","/ruleVersion","/sourceSha256",pointer+"typeId",pointer+"deployed"};
            void AddRow(string field,double value,string unit,string basis,string[] keys,string exclusion)
            {
                var excluded=drone.Deployed?[exclusion]:new[]{"STOWED_DRONE_NOT_IN_DEPLOYED_AGGREGATE",exclusion};
                rows.Add(prefix+field,new(pointer+field,value,unit,"available",null,basis,
                    keys.Where(analysis.Attributes.ContainsKey).ToArray(),keys,context,
                    "fitted_combat_drone_static_projection_not_selected_target_or_runtime_delivery",excluded));
            }
            AddRow("cycleSeconds",drone.CycleSeconds,"s","fitted_duration_milliseconds_divided_by_1000",
                [source+"51"],"RUNTIME_ACTIVATION_NOT_INCLUDED");
            foreach(var (channel,id) in new[]{("em",114),("explosive",116),("kinetic",117),("thermal",118)})
                AddRow("components/"+channel,drone.Components[channel],"hp","fitted_channel_times_damage_multiplier",
                    [source+id,source+"64"],"TARGET_RESISTANCE_AND_APPLICATION_NOT_INCLUDED");
            AddRow("volleyDamage",drone.VolleyDamage,"hp","sum_of_fitted_raw_channels_per_activation",
                damage,"TARGET_RESISTANCE_AND_APPLICATION_NOT_INCLUDED");
            AddRow("nominalDps",drone.NominalDps,"hp/s","fitted_raw_volley_divided_by_initial_cycle",
                [..damage,source+"51"],"TARGET_RESISTANCE_APPLICATION_AND_RUNTIME_DELIVERY_NOT_INCLUDED");
            foreach(var (field,value,unit,key) in new[]{
                ("turret/optimalMeters",drone.Turret.OptimalMeters,"m",54),
                ("turret/settings/tracking",drone.Turret.Settings.Tracking,"scalar",160),
                ("turret/settings/signatureResolutionMeters",drone.Turret.Settings.SignatureResolutionMeters,"m",620),
                ("turret/settings/falloffMeters",drone.Turret.Settings.FalloffMeters,"m",158),
                ("volumeCubicMeters",drone.VolumeCubicMeters,"m3",161),
                ("bandwidthMegabitsPerSecond",drone.BandwidthMegabitsPerSecond,"Mbit/s",1272),
                ("signatureRadiusMeters",drone.SignatureRadiusMeters,"m",552),
                ("maximumSpeedMetersPerSecond",drone.MaximumSpeedMetersPerSecond,"m/s",37),
                ("cruiseSpeedMetersPerSecond",drone.CruiseSpeedMetersPerSecond,"m/s",508)})
                AddRow(field,value,unit,"fitted_combat_drone_attribute",[source+key],
                    "TARGET_APPLICATION_AND_RUNTIME_MOTION_NOT_INCLUDED");
        }
    }
}
