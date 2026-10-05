namespace NEngine.Core.Dogma;

internal static class EveDroneDefenseReadouts
{
    static readonly string[] Channels=["em","explosive","kinetic","thermal"];

    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        foreach(var (instance,drone) in analysis.Drones.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var prefix="drones/"+Escape(instance)+"/defense/";
            var pointer="/"+prefix;
            var source="drone."+instance+"/";
            var defense=drone.Defense;
            var baseContext=new[]{"/fitHash","/ruleVersion","/sourceSha256",
                "/drones/"+Escape(instance)+"/typeId","/drones/"+Escape(instance)+"/deployed",pointer+"scope"};
            var profileContext=baseContext.Append("/metricContext/incomingDamage").ToArray();
            var exclusions=drone.Deployed
                ?new[]{"REPAIRS_REGENERATION_BLEEDTHROUGH_AND_RUNTIME_DAMAGE_NOT_INCLUDED"}
                :new[]{"STOWED_DRONE_NOT_IN_DEPLOYED_AGGREGATE",
                    "REPAIRS_REGENERATION_BLEEDTHROUGH_AND_RUNTIME_DAMAGE_NOT_INCLUDED"};
            void AddRow(string field,double? value,string unit,string basis,string[] keys,string[] context,
                string? reason=null,string? valuePath=null)
            {
                var present=value is not null;
                rows.Add(prefix+field,new(present?valuePath??pointer+field:null,value,unit,
                    present?"available":"unavailable",present?null:reason??"READOUT_NOT_PROJECTED",basis,
                    keys.Where(analysis.Attributes.ContainsKey).ToArray(),keys,context,
                    present?"fitted_drone_defense_and_profile_attribute_references":
                        reason=="IMMUNE_TO_INCOMING_DAMAGE_PROFILE"?"known_profile_immunity_no_finite_ehp":
                        "defense_projection_field_not_retained",exclusions));
            }
            var layerKeys=ShipMetrics.DefenseAttributes.ToDictionary(row=>row.Name,row=>new[]{row.Hp,row.Em,row.Explosive,row.Kinetic,row.Thermal}
                .Select(id=>source+id).ToArray(),StringComparer.Ordinal);
            var layerNames=new[]{"shield","armor","hull"};
            AddRow("rawHitpoints",defense.RawHitpoints,"hp","paper_drone_defense_raw_hitpoints",
                layerNames.Select(name=>layerKeys[name][0]).ToArray(),baseContext);
            AddRow("effectiveHitpoints",defense.EffectiveHitpoints,"hp","damage_profile_weighted_paper_drone_ehp",
                layerNames.SelectMany(name=>layerKeys[name]).ToArray(),defense.ImmuneToProfile
                    ?profileContext.Append(pointer+"immuneToProfile").ToArray():profileContext,
                defense.ImmuneToProfile?"IMMUNE_TO_INCOMING_DAMAGE_PROFILE":null);
            foreach(var name in layerNames)
            {
                var index=defense.Layers.ToList().FindIndex(layer=>layer.Layer==name);
                var layer=index<0?null:defense.Layers[index];
                var path=index<0?null:pointer+"layers/"+index+"/";
                var keys=layerKeys[name];
                AddRow("layers."+name+".hitpoints",layer?.Hitpoints,"hp","paper_drone_defense_layer_hitpoints",
                    [keys[0]],baseContext,valuePath:path+"hitpoints");
                AddRow("layers."+name+".weightedResonance",layer?.WeightedResonance,"scalar",
                    "incoming_profile_weighted_drone_resonance",keys.Skip(1).ToArray(),profileContext,
                    valuePath:path+"weightedResonance");
                var effectiveContext=layer is {ImmuneToProfile:true}
                    ?profileContext.Append(path+"immuneToProfile").ToArray():profileContext;
                AddRow("layers."+name+".effectiveHitpoints",layer?.EffectiveHitpoints,"hp",
                    "incoming_profile_weighted_drone_layer_ehp",keys,effectiveContext,
                    layer is {ImmuneToProfile:true}?"IMMUNE_TO_INCOMING_DAMAGE_PROFILE":null,
                    path+"effectiveHitpoints");
                for(var i=0;i<Channels.Length;i++)
                {
                    var channel=Channels[i];
                    double? resonance=layer?.Resonances.TryGetValue(channel,out var r)==true?r:null;
                    double? resistance=layer?.ResistancesPercent.TryGetValue(channel,out var p)==true?p:null;
                    AddRow("layers."+name+".resonances."+channel,resonance,"scalar","fitted_drone_resonance",
                        [keys[i+1]],baseContext,valuePath:path+"resonances/"+channel);
                    AddRow("layers."+name+".resistancesPercent."+channel,resistance,"%",
                        "derived_drone_resistance_percent",[keys[i+1]],baseContext,
                        valuePath:path+"resistancesPercent/"+channel);
                }
            }
        }
    }
}
