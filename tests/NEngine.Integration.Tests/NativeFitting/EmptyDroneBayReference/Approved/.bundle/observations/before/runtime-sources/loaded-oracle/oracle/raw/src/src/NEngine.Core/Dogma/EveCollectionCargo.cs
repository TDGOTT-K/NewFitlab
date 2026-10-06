using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveCollectionCargo
{
    public static void Add(SdeStore store,EveBattleRequest request,Scenario scenario){
        foreach(var participant in request.Participants.Where(p=>p.CollectionDeliveryPolicy is not null)){
            if(participant.CollectionDeliveryPolicy!=CollectionCargo.Policy||(participant.DroneExperiment?.CollectionExperiment is null&&!scenario.MiningModules.ContainsKey(participant.Id)&&!scenario.SalvageModules.ContainsKey(participant.Id))||participant.Fit.Fighters.Count!=0||request.Observatories is not null)
                throw new EngineException("COLLECTION_DELIVERY_POLICY","Native collector ordinary cargo experiment required; fighter-service and observatory cargo mapping remain unsupported.");
            var ship=scenario.Ships.Single(s=>s.Id==participant.Id);var eval=new DogmaEvaluator(ship.FittingGraph!.Snapshot.Graph);var capacity=eval.Evaluate("ship",38);
            decimal Volume(int typeId){var type=store.Read("types",typeId);if(!type.TryGetProperty("volume",out var v)||!v.TryGetDecimal(out var volume)||volume is <=0 or >1_000_000_000)throw new EngineException("COLLECTION_CARGO_SOURCE_VOLUME","Explicit positive native volume required.");return volume;}
            var fuel=participant.CycleModeFuel.Keys.ToDictionary(type=>type,Volume);
            var privateAmmo=ship.Abilities.Where(a=>a.Reload?.CargoKey is null&&a.Reload is not null).ToDictionary(a=>a.Id,a=>Volume(participant.Fit.Items.Single(i=>i.Id==a.Id).ChargeTypeId??throw new EngineException("COLLECTION_CARGO_SOURCE_VOLUME","Private reserve requires a fixed native charge type.")),StringComparer.Ordinal);
            scenario.CollectionHolds.Add(ship.Id,new(capacity,fuel,privateAmmo));
        }
    }
}
