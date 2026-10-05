namespace NEngine.Core.Dogma;

internal static class EveMotionReceiverReadouts
{
    public static void Add(EveFitAnalysis a,Dictionary<string,EveMetricReadout> rows,string missing)
    {
        void AddRow(string id,string path,double? value,string unit,string basis,string[] keys,string[] context,string? reason=null)
        {
            var present=value is not null;
            var excluded=present?[]:a.StaticDependencyIssues.Where(i=>i.UnresolvedAttributeKeys.Any(keys.Contains))
                .Select(i=>i.SourceId+"/"+i.EffectId+":"+i.Reason).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            rows.Add(id,new(present?path:null,value,unit,present?"available":reason=="ZERO_MAXIMUM_SPEED_NO_FROM_REST_THRESHOLD"?"not_applicable":"unavailable",
                present?null:reason??missing,basis,keys.Where(a.Attributes.ContainsKey).ToArray(),keys,
                context,"projection_and_attribute_references_not_complete_provenance",excluded));
        }
        var motion=a.Motion;
        string[] motionScope=motion is null?[]:["/motion/scope","/motion/velocityUnitBinding"];
        var motionReason=motion is null?a.MotionUnsupportedReason:null;
        AddRow("motion.massKilograms","/motion/massKilograms",motion?.MassKilograms,"kg","fitted_ship_mass",["ship/4"],motionScope,motionReason);
        AddRow("motion.inertiaModifier","/motion/inertiaModifier",motion?.InertiaModifier,"scalar","fitted_ship_inertia_modifier",["ship/70"],motionScope,motionReason);
        AddRow("motion.maximumSpeedMetersPerSecond","/motion/maximumSpeedMetersPerSecond",motion?.MaximumSpeedMetersPerSecond,"m/s","fitted_static_maximum_speed",["ship/37"],motionScope,motionReason);
        AddRow("motion.responseSeconds","/motion/responseSeconds",motion?.ResponseSeconds,"s","mass_times_inertia_divided_by_one_million",["ship/4","ship/70"],motionScope,motionReason);
        AddRow("motion.fromRestTo75PercentSeconds","/motion/fromRestTo75PercentSeconds",motion?.FromRestTo75PercentSeconds,"s",
            "constant_mass_inertia_from_rest_to_75_percent_of_static_maximum",["ship/4","ship/70","ship/37"],
            motion is null?[]:motionScope.Append("/motion/fromRestTo75PercentState").ToArray(),motion?.FromRestTo75PercentUnavailableReason??motionReason);
        AddRow("motion.initialAccelerationMetersPerSecondSquared","/motion/initialAccelerationMetersPerSecondSquared",motion?.InitialAccelerationMetersPerSecondSquared,"m/s2",
            "static_maximum_speed_over_response_seconds",["ship/4","ship/70","ship/37"],motionScope,motionReason);

        var receiver=a.EwarReceiver;
        string[] ewarContext=receiver is null?[]:["/ewarReceiver/offensiveModifiersAllowed","/ewarReceiver/attributeKeys"];
        AddRow("ewarReceiver.webStrengthMultiplier","/ewarReceiver/webStrengthMultiplier",receiver?.WebStrengthMultiplier,"scalar",
            "fitted_web_recipient_multiplier_not_source_strength",["ship/2115"],ewarContext);
        AddRow("ewarReceiver.painterStrengthMultiplier","/ewarReceiver/painterStrengthMultiplier",receiver?.PainterStrengthMultiplier,"scalar",
            "fitted_painter_recipient_multiplier_not_source_strength",["ship/2114"],ewarContext);
        var assistance=a.RemoteAssistance;
        AddRow("remoteAssistance.multiplier","/remoteAssistance/multiplier",assistance?.Multiplier,"scalar",
            "fitted_received_remote_assistance_multiplier_not_source_amount",["ship/2116"],
            assistance is null?[]:["/remoteAssistance/allowed","/attributes/ship~1854/value"]);

        var nanite=a.NaniteRepair;
        string[] naniteContext=nanite is null?[]:["/naniteRepair/pasteQuantityFormulaVerified"];
        AddRow("naniteRepair.ratePerMinute.value","/naniteRepair/ratePerMinute/value",nanite?.RatePerMinute.Value,"hp/min",
            "fitted_character_nanite_repair_rate_not_paste_consumption",["pilot/1267"],naniteContext);
        AddRow("naniteRepair.costMultiplier.value","/naniteRepair/costMultiplier/value",nanite?.CostMultiplier.Value,"scalar",
            "fitted_character_nanite_paste_cost_factor_quantity_unverified",["pilot/1277"],naniteContext);
        AddRow("naniteRepair.hitpointsPerSecond","/naniteRepair/hitpointsPerSecond",nanite?.HitpointsPerSecond,"hp/s",
            "nanite_rate_per_minute_divided_by_60_not_runtime_delivery",["pilot/1267"],naniteContext);
    }
}
