using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveSalvageModules
{
    public static void Add(SdeStore store,EveBattleRequest request,Scenario scene){
        foreach(var p in request.Participants.Where(p=>p.SalvageModuleExperiment is not null)){
            if(!SalvageModules.SupportsPolicy(p.SalvageModuleExperiment)||request.Collection is null||p.CollectionDeliveryPolicy!=CollectionCargo.Policy||store.Manifest.Source.BuildNumber!=3503375)throw new EngineException("SALVAGE_MODULE_POLICY","Explicit native salvage and ordinary cargo experiment with authored finite wrecks required.");
            var graph=scene.Ships.Single(s=>s.Id==p.Id).FittingGraph!.Snapshot.Graph;var modules=new List<SalvageModuleDefinition>();
            foreach(var i in p.Fit.Items.Where(i=>i.Online)){
                if(!SdeCompiler.Array(store.Read("typeDogma",i.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==2757&&e.GetProperty("isDefault").GetBoolean()))continue;
                if(i.Active||i.Overheated||i.Mutation is not null||i.ChargeTypeId is not null||p.ModuleOverloadExperiment.Contains(i.Id)||p.WeaponOverloadExperiment.Contains(i.Id)||p.ChargeOptions.ContainsKey(i.Id)||p.ScriptOptions.ContainsKey(i.Id)||!store.Read("types",i.TypeId).GetProperty("published").GetBoolean())throw new EngineException("SALVAGE_MODULE_SELECTION","Published initially inactive cold unmutated uncharged salvager required.");
                var effect=store.Read("dogmaEffects",2757);SalvageModules.ValidateEffect(effect);_=SalvageModules.Sample(graph,i.Id);modules.Add(new(i.Id,i.TypeId,effect.Clone()){Policy=p.SalvageModuleExperiment!});
            }
            if(modules.Count==0)throw new EngineException("SALVAGE_MODULE_SOURCE","At least one native salvager required.");scene.SalvageModules.Add(p.Id,modules);
        }
    }
}
