namespace NEngine.Core.Dogma;

public static partial class OutputContributions
{
    // Presentation projection over the same typed packet operations used by layered
    // combat damage. Never advance target layers or simulate resource/time policies.
    static void ApplyLayer(OutputContribution row,OutputTarget? target){
        foreach(var (input,output) in new[]{("appliedPerMemberDamage","effectivePerMemberDamage"),("appliedVolley","effectiveVolley"),
            ("appliedCycleDps","effectiveCycleDps"),("appliedLoadedCycleDps","effectiveLoadedCycleDps")}){
            var before=row.Metrics[input];
            if(before.State!="available"||before.Value is null){row.Metrics[output]=Missing(before.State,before.Reason??"TARGET_APPLICATION_UNAVAILABLE",before.Unit);continue;}
            if(target?.Layer is not {} layer){row.Metrics[output]=Missing("requires_target","TARGET_LAYER_RESONANCES_REQUIRED",before.Unit);continue;}
            if(row.PerMemberComponents is not {} c){row.Metrics[output]=Missing("unsupported","TYPED_DAMAGE_COMPONENTS_REQUIRED",before.Unit);continue;}
            if(row.Application.VortonParameters is not null&&layer.VortonReceiverMultiplier is null){
                row.Metrics[output]=Missing("requires_target","VORTON_RECEIVER_MULTIPLIER_REQUIRED",before.Unit);continue;
            }
            if(row.Kind=="fighter_missile_primary"&&layer.FighterMissileReceiverMultiplier is null){
                row.Metrics[output]=Missing("requires_target","FIGHTER_MISSILE_RECEIVER_MULTIPLIER_REQUIRED",before.Unit);continue;
            }
            var packet=c.Total==0?DamageVector.Zero:DamageVector.From(before.Value.Value,new(c.Em,c.Explosive,c.Kinetic,c.Thermal));
            var after=packet.Multiply(layer.Resonances);
            if(row.Application.VortonParameters is not null)after=after.Scale(layer.VortonReceiverMultiplier!.Value);
            if(row.Kind=="fighter_missile_primary")after=after.Scale(layer.FighterMissileReceiverMultiplier!.Value);
            after.Validate();
            var key=before.AggregationKey is null?null:"fixed_layer_effective_v1:"+before.AggregationKey+":"+Wire.Hash(layer);
            row.Metrics[output]=Available(after.Total,before.Unit,key);
            row.LayerApplications[output]=new(input,packet,layer,after);
            row.Calculation.Add(new("reference_fixed_layer_typed_damage",[input,"perMemberComponents","metricContext.output.target.layer"],output,"DamageVector.From/Multiply/Scale"));
        }
    }
}
