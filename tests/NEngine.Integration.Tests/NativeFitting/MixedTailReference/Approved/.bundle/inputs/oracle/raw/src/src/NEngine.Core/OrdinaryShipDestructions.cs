namespace NEngine.Core;

// Ordinary hulls only. Fighter/drone abandonment retains its dedicated lifecycle.
public sealed record OrdinaryShipDestruction(string ShipId,long TimeUs,long Sequence);
public static class OrdinaryShipDestructions
{
    public static void Validate(WorldState w){
        void Need(bool valid){if(!valid)throw new EngineException("CHECKPOINT_SHIP_DESTRUCTION","Ordinary ship destruction time, identity or sequence differs.");}
        if(w.ShipDestructions is null||w.ShipDestructions.Any(d=>d is null))throw new EngineException("CHECKPOINT_SHIP_DESTRUCTION","Missing ordinary ship destruction history.");
        Need(w.ShipDestructions.Count<=w.Ships.Count&&w.ShipDestructions.Select(d=>d.ShipId).Distinct().Count()==w.ShipDestructions.Count
            &&w.ShipDestructions.Select(d=>d.Sequence).Distinct().Count()==w.ShipDestructions.Count);
        var ordinary=w.Ships.Where(s=>s.Fighter is null&&s.Drone is null).ToArray();
        Need(ordinary.Where(s=>s.Destroyed).Select(s=>s.Id).Order(StringComparer.Ordinal).SequenceEqual(w.ShipDestructions.Select(d=>d.ShipId).Order(StringComparer.Ordinal)));
        foreach(var d in w.ShipDestructions){
            var ship=ordinary.Single(s=>s.Id==d.ShipId);
            Need(d.TimeUs>=0&&d.TimeUs<=w.TimeUs&&d.Sequence>0&&d.Sequence<=w.EventSequence&&(ship.Defense?.Destroyed??ship.Hitpoints==0));
            if(ship.CapacitorRecharge is {} capacitor)Need(capacitor.StoppedAtUs==d.TimeUs);
            if(ship.ShieldRecharge is {} shield)Need(shield.StoppedAtUs==d.TimeUs);
        }
    }
}
