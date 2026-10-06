namespace NEngine.Core.Dogma;

internal static class EveDefenseRechargeReadouts
{
    static readonly string[] Channels=["em","explosive","kinetic","thermal"];
    public static void Add(EveFitAnalysis a,Dictionary<string,EveMetricReadout> rows,string missing)
    {
        void AddRow(string id,string? path,double? value,string unit,string basis,string[] keys,string[] sources,string? reason=null,bool retainSourcesWhenMissing=false)
        {
            var present=value is not null; var excluded=present?[]:a.StaticDependencyIssues.Where(i=>i.UnresolvedAttributeKeys.Any(keys.Contains)).Select(i=>i.SourceId+"/"+i.EffectId+":"+i.Reason).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            if(!present&&id.StartsWith("capacitor.",StringComparison.Ordinal))
                excluded=excluded.Concat(a.CapacitorContributions.Where(c=>c.State!="available")
                    .Select(c=>c.InstanceId+"/"+c.EffectId+":"+c.Reason))
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            var resolved=keys.Where(a.Attributes.ContainsKey).ToArray();
            var sourceDetail=present?"projection_and_attribute_references_not_complete_provenance":
                reason is "IMMUNE_TO_INCOMING_DAMAGE_PROFILE" or "NO_AVERAGE_MODEL_EQUILIBRIUM" or "ZERO_CAPACITY_NO_EQUILIBRIUM"
                    ?"known_projection_basis_value_unavailable":"attribute_or_context_dependencies_not_available";
            rows.Add(id,new(present?path:null,value,unit,present?"available":"unavailable",present?null:reason??missing,basis,resolved,keys,
                present||retainSourcesWhenMissing?sources:[],sourceDetail,excluded));
        }
        var layers=a.Defense?.Layers;
        var layerKeys=new Dictionary<string,string[]>(StringComparer.Ordinal){["shield"]=["ship/263","ship/271","ship/272","ship/273","ship/274"],["armor"]=["ship/265","ship/267","ship/268","ship/269","ship/270"],["hull"]=["ship/9","ship/113","ship/111","ship/109","ship/110"]};
        var layerIndex=new Dictionary<string,int>(StringComparer.Ordinal);
        if(layers is not null) foreach(var (name,_,_,_,_,_) in ShipMetrics.DefenseAttributes){var index=layers.ToList().FindIndex(x=>x.Layer==name);if(index>=0)layerIndex[name]=index;}
        var incoming="/metricContext/incomingDamage";
        static double? Channel(Dictionary<string,double>? values,string channel)
            => values is not null&&values.TryGetValue(channel,out var value)?value:null;
        var defenseScope=a.Defense is null?Array.Empty<string>():new[]{"/defense/scope"};
        var defenseContext=defenseScope.Append(incoming).ToArray();
        var defenseScopeAndImmunity=defenseContext.Append("/defense/immuneToProfile").ToArray();
        AddRow("defense.rawHitpoints","/defense/rawHitpoints",a.Defense?.RawHitpoints,"hp","paper_defense_raw_hitpoints",layerKeys.Values.SelectMany(x=>x.Take(1)).ToArray(),defenseScope,null,true);
        AddRow("defense.effectiveHitpoints","/defense/effectiveHitpoints",a.Defense?.EffectiveHitpoints,"hp","damage_profile_weighted_paper_ehp",layerKeys.Values.SelectMany(x=>x).ToArray(),
            a.Defense is {ImmuneToProfile:true}?defenseScopeAndImmunity:defenseContext,a.Defense is {ImmuneToProfile:true}?"IMMUNE_TO_INCOMING_DAMAGE_PROFILE":null,true);
        foreach(var name in new[]{"shield","armor","hull"})
        {
            var index=layerIndex.GetValueOrDefault(name,-1);var layer=index>=0?layers![index]:null;var keys=layerKeys[name];var path=$"/defense/layers/{Math.Max(index,0)}";
            var immune=layer is {ImmuneToProfile:true};
            AddRow($"defense.layers.{name}.hitpoints",layer is null?null:path+"/hitpoints",layer?.Hitpoints,"hp","paper_defense_layer_hitpoints",[keys[0]],defenseScope,null,true);
            AddRow($"defense.layers.{name}.weightedResonance",layer is null?null:path+"/weightedResonance",layer?.WeightedResonance,"scalar","damage_profile_weighted_resonance",keys.Skip(1).ToArray(),defenseContext,null,true);
            AddRow($"defense.layers.{name}.effectiveHitpoints",layer is null?null:path+"/effectiveHitpoints",layer?.EffectiveHitpoints,"hp","damage_profile_weighted_paper_ehp",keys,
                immune?defenseContext.Append(path+"/immuneToProfile").ToArray():defenseContext,immune?"IMMUNE_TO_INCOMING_DAMAGE_PROFILE":null,true);
            foreach(var channel in Channels)
            {
                var resonance=Channel(layer?.Resonances,channel);var resistance=Channel(layer?.ResistancesPercent,channel);var chIndex=Array.IndexOf(Channels,channel)+1;
                AddRow($"defense.layers.{name}.resonances.{channel}",layer is null?null:path+"/resonances/"+channel,resonance,"scalar","native_resonance",[keys[chIndex]],defenseScope,null,true);
                AddRow($"defense.layers.{name}.resistancesPercent.{channel}",layer is null?null:path+"/resistancesPercent/"+channel,resistance,"%","derived_resistance_percent",[keys[chIndex]],defenseScope,null,true);
            }
        }
        var shield=a.ShieldRecharge;var capRecharge=a.CapacitorRecharge;var cap=a.Capacitor;
        void Recharge(string prefix,RechargeMetrics? r)
        {
            var keys=prefix=="shieldRecharge"?new[]{"ship/263","ship/479"}:new[]{"ship/482","ship/55"};var unit=prefix=="shieldRecharge"?"hp":"gj";
            var fractionSource=prefix=="shieldRecharge"?new[]{"/metricContext/shieldFraction"}:new[]{"/metricContext/capacitorFraction"};
            AddRow(prefix+".capacity",r is null?null:"/"+prefix+"/capacity",r?.Capacity,unit,"recharge_capacity",[keys[0]],[],null);
            AddRow(prefix+".nominalRechargeSeconds",r is null?null:"/"+prefix+"/nominalRechargeSeconds",r?.NominalRechargeSeconds,"s","recharge_nominal_seconds",[keys[1]],[],null);
            AddRow(prefix+".queryFraction",r is null?null:"/"+prefix+"/queryFraction",r?.QueryFraction,"scalar","recharge_query_fraction",[],fractionSource,null);
            AddRow(prefix+".instantaneousRecharge",r is null?null:"/"+prefix+"/instantaneousRecharge",r?.InstantaneousRecharge,unit+"/s","recharge_at_query_fraction",keys,fractionSource,null);
            AddRow(prefix+".peakRecharge",r is null?null:"/"+prefix+"/peakRecharge",r?.PeakRecharge,unit+"/s","recharge_peak_at_quarter_fraction",keys,[],null);
            AddRow(prefix+".peakFraction",r is null?null:"/"+prefix+"/peakFraction",r?.PeakFraction,"scalar","recharge_peak_fraction",[],[],null);
        }
        Recharge("shieldRecharge",shield);Recharge("capacitorRecharge",capRecharge);
        var capReason=a.CapacitorUnavailableReason??missing;
        var rechargeKeys=new[]{"ship/482","ship/55"};
        var consumerKeys=a.CapacitorContributions.SelectMany(c=>c.AttributeKeys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var capacitorKeys=rechargeKeys.Concat(consumerKeys).Distinct(StringComparer.Ordinal).ToArray();
        var capacitorSources=cap is null
            ?(a.CapacitorUnavailableReason is null?new[]{"/capacitorContributions"}:new[]{"/capacitorContributions","/capacitorUnavailableReason"})
            :new[]{"/capacitor/scope","/capacitorContributions"};
        var capacitorNetSources=capacitorSources.Append("/metricContext/capacitorFraction").ToArray();
        AddRow("capacitor.averageActiveDrain","/capacitor/averageActiveDrain",cap?.AverageActiveDrain,"gj/s","capacitor_average_active_drain",consumerKeys,capacitorSources,cap is null?capReason:null,true);
        AddRow("capacitor.peakSurplus","/capacitor/peakSurplus",cap?.PeakSurplus,"gj/s","capacitor_peak_surplus",capacitorKeys,capacitorSources,cap is null?capReason:null,true);
        AddRow("capacitor.netRechargeAtQueryFraction","/capacitor/netRechargeAtQueryFraction",cap?.NetRechargeAtQueryFraction,"gj/s","capacitor_net_recharge_at_query_fraction",capacitorKeys,capacitorNetSources,cap is null?capReason:null,true);
        var noEquilibriumReason=cap is null?capReason:cap.Recharge.Capacity==0?"ZERO_CAPACITY_NO_EQUILIBRIUM":"NO_AVERAGE_MODEL_EQUILIBRIUM";
        var stableReason=cap is null?capReason:cap.StableFraction is null?noEquilibriumReason:null;AddRow("capacitor.stableFraction","/capacitor/stableFraction",cap?.StableFraction,"scalar","capacitor_average_model_stable_fraction",capacitorKeys,capacitorSources,stableReason,true);
        var unstableReason=cap is null?capReason:cap.UnstableFraction is null?noEquilibriumReason:null;AddRow("capacitor.unstableFraction","/capacitor/unstableFraction",cap?.UnstableFraction,"scalar","capacitor_average_model_unstable_fraction",capacitorKeys,capacitorSources,unstableReason,true);
    }
}
