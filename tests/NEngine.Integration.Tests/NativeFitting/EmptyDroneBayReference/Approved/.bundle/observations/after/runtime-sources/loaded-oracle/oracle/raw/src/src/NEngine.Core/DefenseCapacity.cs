namespace NEngine.Core;

public sealed record DefenseCapacityLayerChange(string Layer,double BeforeCapacity,double Capacity,double BeforeHitpoints,double Hitpoints);
public sealed record DefenseCapacityChange(string Policy,IReadOnlyList<DefenseCapacityLayerChange> Layers);

/// <summary>Explicit experiment matching the existing shield preserve-absolute/clamp policy; not an official game rule claim.</summary>
public static class DefenseCapacitySystem
{
    public const string Policy="preserve-absolute-clamp-v1";
    public static DefenseCapacityChange? Reconcile(WorldState world,ShipState ship){
        if(ship.Destroyed||!(world.NativeDrones.TryGetValue(ship.Id,out var binding)&&binding.Experiment.DefenseCapacityPolicy==Policy||CommandBursts.CapacityReceiver(world,ship.Id)))return null;
        var defense=ship.Defense!;var changes=new List<DefenseCapacityLayerChange>();
        // Validate all layer transitions before changing any live layer.
        foreach(var layer in defense.Layers.Where(l=>l.Name=="armor"||l.Name=="hull"&&world.NativeDrones.ContainsKey(ship.Id))){
            var capacity=ship.Capabilities!.Attributes["target/"+layer.Name+"Capacity"].Final.Value;
            if(capacity==layer.Capacity)continue;
            var after=RechargeTimingSystem.TransitionAmount(layer.Hitpoints,layer.Capacity,capacity);
            changes.Add(new(layer.Name,layer.Capacity,capacity,layer.Hitpoints,after));
        }
        if(changes.Count==0)return null;
        ship.Defense=defense with{Layers=defense.Layers.Select(l=>changes.FirstOrDefault(c=>c.Layer==l.Name) is {} c?l with{Capacity=c.Capacity,Hitpoints=c.Hitpoints}:l).ToList()};
        ship.Hitpoints=ship.Defense.TotalHitpoints;
        return new(Policy,changes);
    }
}
