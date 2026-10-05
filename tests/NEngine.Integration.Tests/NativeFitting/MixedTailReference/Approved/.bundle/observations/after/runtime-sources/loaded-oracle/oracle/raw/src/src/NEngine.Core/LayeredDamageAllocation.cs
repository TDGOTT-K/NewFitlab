namespace NEngine.Core;

public sealed record LayeredDamageShare(int PacketIndex,double AppliedHitpoints);

/// <summary>Decompose already-resolved layer loss; never rerun resistance, overflow or damage rules.</summary>
public static class LayeredDamageAllocation
{
    public const string RuleVersion="layer-trace-component-share-hp-v1";
    public static IReadOnlyList<LayeredDamageShare> Allocate(LayeredDamageResult result,IReadOnlyList<DamageVector> packets){
        var incoming=DamageVector.Zero;foreach(var packet in packets){packet.Validate();incoming+=packet;}
        if(result.RuleVersion!=LayeredDamage.RuleVersion||incoming!=result.Incoming)
            throw new EngineException("DAMAGE_ALLOCATION_INPUT","Ordered packets must reproduce the resolved input exactly.");
        var credits=new double[packets.Count];
        foreach(var layer in result.Layers){
            var loss=layer.Before-layer.After;
            if(!double.IsFinite(loss)||loss<0)throw new EngineException("DAMAGE_ALLOCATION_INPUT","Finite nonnegative resolved layer loss required.");
            layer.Applied.Validate();if(loss==0)continue;
            double Weight(DamageVector p)=>
                (incoming.Em==0?0:layer.Applied.Em*(p.Em/incoming.Em))+
                (incoming.Explosive==0?0:layer.Applied.Explosive*(p.Explosive/incoming.Explosive))+
                (incoming.Kinetic==0?0:layer.Applied.Kinetic*(p.Kinetic/incoming.Kinetic))+
                (incoming.Thermal==0?0:layer.Applied.Thermal*(p.Thermal/incoming.Thermal));
            var weights=packets.Select(Weight).ToArray();var total=weights.Sum();
            if(!double.IsFinite(total)||total<=0)throw new EngineException("DAMAGE_ALLOCATION_INPUT","Positive resolved loss requires positive component weights.");
            var eligible=Enumerable.Range(0,weights.Length).Where(i=>weights[i]>0).ToArray();var remaining=loss;
            foreach(var i in eligible){
                // Keep finite rounding residue on the last positive packet; no new gameplay ordering.
                var share=i==eligible[^1]?remaining:Math.Min(remaining,loss*(weights[i]/total));
                credits[i]+=share;remaining-=share;
            }
        }
        return credits.Select((hp,i)=>new LayeredDamageShare(i,hp)).ToArray();
    }
}
