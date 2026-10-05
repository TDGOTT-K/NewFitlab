namespace NEngine.Core.Dogma;

internal static class EveRepairParameterReadouts
{
    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        foreach(var (instance,repair) in analysis.Repairs.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var segment=Escape(instance);
            var prefix="repairs/"+segment+"/";
            var pointer="/repairs/"+segment+"/";
            var module="module."+instance+"/";
            var amount=module+EveRepairs.AmountAttribute(repair.EffectId);
            var duration=module+"73";
            var discharge=module+"6";
            var context=new List<string>{pointer+"payload/layer",pointer+"payload/targeting",pointer+"payload/timing",
                pointer+"payload/amountSampling"};
            if(repair.Ancillary is not null)context.Add(pointer+"ancillary/scope");
            if(repair.Spool is not null)context.Add(pointer+"spool/scope");
            void AddRow(string field,string path,double? value,string unit,string basis,string[] dependencies,string? reason=null,string? statePath=null)
            {
                var present=value is not null;
                rows.Add(prefix+field,new(present?pointer+path:null,value,unit,
                    present?"available":"not_applicable",present?null:reason,basis,
                    dependencies.Where(analysis.Attributes.ContainsKey).ToArray(),dependencies,
                    statePath is null?context:context.Append(statePath).ToArray(),
                    "fitted_repair_source_parameters_not_delivered_effect_or_finite_supply",[]));
            }
            AddRow("payload.amount","payload/amount",repair.Payload.Amount,"hp",
                "fitted_initial_repair_amount_per_cycle",[amount]);
            AddRow("payload.falloffMeters","payload/falloffMeters",repair.Payload.FalloffMeters,"m",
                "remote_payload_falloff_self_repair_has_no_range",repair.RemoteRange is null?[]:[module+"2044"],
                "SELF_REPAIR_HAS_NO_RANGE_FALLOFF");
            AddRow("cycleSeconds","cycleSeconds",repair.CycleSeconds,"s",
                "fitted_duration_attribute_73_milliseconds_divided_by_1000",[duration]);
            AddRow("capacitorPerCycle","capacitorPerCycle",repair.CapacitorPerCycle,"gj",
                "fitted_discharge_attribute_6_per_cycle",[discharge]);
            AddRow("nominalHpPerSecond","nominalHpPerSecond",repair.NominalHpPerSecond,"hp/s",
                "initial_amount_over_cycle_not_range_receiver_or_spool_delivery",[amount,duration]);
            AddRow("activeHpPerSecond","activeHpPerSecond",repair.ActiveHpPerSecond,"hp/s",
                "nominal_rate_when_active_else_known_zero_for_retained_repair",[amount,duration],statePath:pointer+"active");
            AddRow("capacitorPerSecond","capacitorPerSecond",repair.CapacitorPerSecond,"gj/s",
                "fitted_discharge_over_cycle_not_actual_resource_payment",[discharge,duration]);
            AddRow("hitpointsPerCapacitor","hitpointsPerCapacitor",repair.HitpointsPerCapacitor,"hp/gj",
                "initial_amount_over_positive_discharge_not_delivered_efficiency",[amount,discharge],
                "ZERO_CAPACITOR_PER_CYCLE_NO_EFFICIENCY_RATIO");
            if(repair.RemoteRange is {} range)
            {
                AddRow("remoteRange.maximumMeters","remoteRange/maximumMeters",range.MaximumMeters,"m",
                    "existing_remote_repair_range_cutoff_not_actual_delivery",[module+"54",module+"2044"]);
                AddRow("remoteRange.optimalMeters","remoteRange/optimalMeters",range.OptimalMeters,"m",
                    "fitted_remote_optimal_not_target_distance_admission",[module+"54"]);
                AddRow("remoteRange.falloffMeters","remoteRange/falloffMeters",range.FalloffMeters,"m",
                    "fitted_remote_falloff_not_target_distance_admission",[module+"2044"]);
            }
        }
    }
}
