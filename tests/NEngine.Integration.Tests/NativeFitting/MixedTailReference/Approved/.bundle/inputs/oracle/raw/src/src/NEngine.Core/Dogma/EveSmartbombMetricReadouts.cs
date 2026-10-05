namespace NEngine.Core.Dogma;

internal static class EveSmartbombMetricReadouts
{
    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        foreach(var (instance,pulse) in analysis.Smartbombs.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var prefix="smartbombs/"+Escape(instance)+"/";
            var pointer="/"+prefix;
            var module="module."+instance+"/";
            var channels=new[]{114,116,117,118}.Select(id=>module+id).ToArray();
            string[] exclusions=["TARGET_COUNT_RELATION_RESISTANCES_CAPACITOR_PAYMENT_AND_RUNTIME_PULSES_NOT_INCLUDED"];
            var context=new[]{"/fitHash","/ruleVersion","/sourceSha256",pointer+"instanceId",pointer+"typeId",
                pointer+"ruleVersion",pointer+"scope",pointer+"attributeKeys"};
            void AddRow(string field,double value,string unit,string basis,string[] keys)
            {
                rows.Add(prefix+field,new(pointer+field,value,unit,"available",null,basis,
                    keys.Where(analysis.Attributes.ContainsKey).ToArray(),keys,context,
                    "fitted_per_target_area_pulse_before_resistances_not_target_count_or_runtime_delivery",exclusions));
            }
            AddRow("cycleSeconds",pulse.CycleSeconds,"s","fitted_smartbomb_duration_milliseconds_divided_by_1000",[module+"73"]);
            AddRow("capacitorPerCycle",pulse.CapacitorPerCycle,"gj","fitted_smartbomb_capacitor_cost_per_pulse",[module+"6"]);
            AddRow("radiusMeters",pulse.RadiusMeters,"m","fitted_smartbomb_untargeted_pulse_radius",[module+"99"]);
            foreach(var (channel,id,value) in new[]{("em",114,pulse.Components.Em),("explosive",116,pulse.Components.Explosive),
                ("kinetic",117,pulse.Components.Kinetic),("thermal",118,pulse.Components.Thermal)})
                AddRow("components/"+channel,value,"hp","fitted_smartbomb_channel_per_target_per_pulse",[module+id]);
            AddRow("components/total",pulse.Components.Total,"hp","sum_of_fitted_smartbomb_channels_per_target",channels);
            AddRow("volleyDamage",pulse.VolleyDamage,"hp","sum_of_fitted_smartbomb_channels_per_target",channels);
            AddRow("nominalDps",pulse.NominalDps,"hp/s","per_target_raw_pulse_damage_divided_by_cycle",
                [..channels,module+"73"]);
        }
    }
}
