using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public static class EveCollectionStorage
{
    public static void Add(EveBattleRequest request,Scenario scenario){
        foreach(var p in request.Participants.Where(p=>p.CollectionStorageExperiment is not null)){
            var plan=p.CollectionStorageExperiment!;
            if(!CollectionStorage.Supports(plan.Policy)||plan.Holds is null||plan.ModuleRoutes is null||plan.DroneRoutes is null||plan.Holds.Count is <1 or >16||plan.Holds.Values.Distinct().Count()!=plan.Holds.Count||!scenario.CollectionHolds.TryGetValue(p.Id,out var hold))
                throw new EngineException("COLLECTION_STORAGE_POLICY","Explicit distinct physical resource holds, per-consumer routes and collection registration required.");
            if(plan.Holds.Values.Contains("gas")&&plan.Policy!=CollectionStorage.GasPolicy)throw new EngineException("COLLECTION_STORAGE_POLICY","Gas holds require the explicit gas storage policy.");
            hold=hold with{ResourcePolicy=plan.Policy};scenario.CollectionHolds[p.Id]=hold;
            var graph=scenario.Ships.Single(s=>s.Id==p.Id).FittingGraph!.Snapshot.Graph;var ship=graph.Items.Single(n=>n.Id=="ship");var eval=new DogmaEvaluator(graph);
            foreach(var (id,kind) in plan.Holds){
                FittingCompiler.CheckId(id);var attr=CollectionStorage.Attribute(kind);
                if(!ship.Attributes.ContainsKey(attr))throw new EngineException("COLLECTION_STORAGE_SOURCE","This hull has no explicit native capacity for the requested resource hold.");
                var capacity=eval.Evaluate("ship",attr);
                if(capacity.UnitId!=9||!double.IsFinite(capacity.Value)||capacity.Value is <=0 or >1e9)throw new EngineException("COLLECTION_STORAGE_SOURCE","Positive bounded fitted native hold volume required.");
                hold.ResourceHolds.Add(id,new(id,kind,capacity));
            }
            foreach(var (id,destination) in plan.ModuleRoutes){
                if(scenario.MiningModules.GetValueOrDefault(p.Id)?.Any(m=>m.ModuleId==id)!=true||!plan.Holds.ContainsKey(destination))throw new EngineException("COLLECTION_STORAGE_ROUTE","Unknown module or destination.");
                hold.ModuleRoutes.Add(id,destination);
            }
            foreach(var (id,destination) in plan.DroneRoutes){
                var drone=scenario.Ships.SingleOrDefault(s=>s.Drone?.OwnerId==p.Id&&s.NativeDrone?.Body.InstanceId==id);
                if(drone?.NativeDrone?.Body.CollectionDrone is null||!plan.Holds.ContainsKey(destination))throw new EngineException("COLLECTION_STORAGE_ROUTE","Unknown collector or destination.");
                hold.DroneRoutes.Add(drone.Id,destination);
            }
        }
    }
}
