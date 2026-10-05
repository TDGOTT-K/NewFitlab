namespace NEngine.Core.Dogma;

internal static class EveCapacitorContributionReadouts
{
    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        for(var index=0;index<analysis.CapacitorContributions.Count;index++)
        {
            var contribution=analysis.CapacitorContributions[index];
            var prefix="capacitorContributions/"+Escape(contribution.InstanceId)+"/";
            var pointer="/capacitorContributions/"+index;
            var keys=contribution.AttributeKeys.Distinct(StringComparer.Ordinal).ToArray();
            var retained=keys.Where(analysis.Attributes.ContainsKey).ToArray();
            var consumer=contribution.Consumer;
            var paths=new[]{pointer+"/state",pointer+"/effectId",pointer+"/attributeKeys"};
            void AddRow(string field,double? value,string unit,string basis)
            {
                var present=contribution.State=="available"&&value is not null;
                rows.Add(prefix+field,new(present?pointer+"/consumer/"+field:null,present?value:null,unit,
                    present?"available":"unavailable",present?null:contribution.Reason??"CAPACITOR_CONTRIBUTION_UNAVAILABLE",
                    basis,retained,keys,present&&consumer?.TimingPolicy is not null?paths.Append(pointer+"/consumer/timingPolicy").ToArray():paths,
                    present?"fitted_source_keys_and_declared_timing_policy_not_discrete_payment":"source_keys_retained_but_payment_policy_unavailable",
                    present?["RUNTIME_ACTIVATION_AND_DISCRETE_PAYMENT_NOT_INCLUDED"]:
                        [contribution.InstanceId+"/"+(contribution.EffectId?.ToString()??"unknown")+":"+(contribution.Reason??"CAPACITOR_CONTRIBUTION_UNAVAILABLE")]));
            }
            AddRow("capacitorPerCycle",consumer?.CapacitorPerCycle,"gj","fitted_activation_discharge");
            AddRow("cycleSeconds",consumer?.CycleSeconds,"s","declared_average_cycle_or_natural_repeat");
            AddRow("averageDrain",consumer?.AverageDrain,"gj/s","cost_per_declared_average_cycle");
            if(consumer?.EffectDurationSeconds is not null)
                AddRow("effectDurationSeconds",consumer.EffectDurationSeconds,"s","declared_effect_duration_before_reactivation");
            if(consumer?.ReactivationDelaySeconds is not null)
                AddRow("reactivationDelaySeconds",consumer.ReactivationDelaySeconds,"s","declared_delay_after_effect_duration");
        }
    }
}
