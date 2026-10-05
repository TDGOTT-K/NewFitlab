using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveMiningModules
{
    public static void Add(SdeStore store,EveBattleRequest request,Scenario scenario){
        foreach(var participant in request.Participants.Where(p=>p.MiningModuleExperiment is not null)){
            if(!MiningModules.SupportsPolicy(participant.MiningModuleExperiment)||request.Collection is null||participant.CollectionDeliveryPolicy!=CollectionCargo.Policy||store.Manifest.Source.BuildNumber!=3503375)
                throw new EngineException("MINING_MODULE_POLICY","Explicit paid cycle experiment, finite sites, ordinary hold and pinned source required.");
            var ship=scenario.Ships.Single(s=>s.Id==participant.Id);var graph=ship.FittingGraph!.Snapshot.Graph;var modules=new List<MiningModuleDefinition>();
            foreach(var item in participant.Fit.Items.Where(i=>i.Online)){
                var effects=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects");
                var native=effects.Where(e=>SdeCompiler.Integer(e,"effectID") is 67 or 2726&&e.GetProperty("isDefault").GetBoolean()).ToArray();if(native.Length==0)continue;
                if(native.Length!=1)throw new EngineException("MINING_MODULE_SOURCE","Exactly one native collection effect required.");
                if(item.Active||item.Overheated||item.Mutation is not null||participant.ModuleOverloadExperiment.Contains(item.Id)||participant.WeaponOverloadExperiment.Contains(item.Id)||participant.ChargeOptions.ContainsKey(item.Id)||participant.ScriptOptions.ContainsKey(item.Id))
                    throw new EngineException("MINING_MODULE_SELECTION","Initially inactive, cold unmutated native miners; loaded crystals need their explicit physical policy.");
                if(!store.Read("types",item.TypeId).GetProperty("published").GetBoolean())throw new EngineException("MINING_MODULE_SOURCE","Published module required.");
                var node=graph.Items.Single(n=>n.Id=="module."+item.Id);var effect=store.Read("dogmaEffects",SdeCompiler.Integer(native[0],"effectID"));MiningModules.ValidateEffect(effect);_=MiningModules.Sample(graph,item.Id,MiningModules.HasCritical(participant.MiningModuleExperiment!),participant.MiningModuleExperiment==MiningContinuation.DeclaredDefaultsPolicy);
                MiningCrystalBinding? crystal=null;
                if(item.ChargeTypeId is not null){
                    if(participant.MiningCrystalExperiment is not {Policy:MiningCrystals.Policy} experiment||experiment.Instances is null||!experiment.Instances.TryGetValue(item.Id,out var instance))throw new EngineException("MINING_CRYSTAL_POLICY","Loaded miners require explicit fixed physical crystal and paid-start wear policy.");
                    crystal=MiningCrystals.Compile(graph,item.Id,instance);
                }
                modules.Add(new(item.Id,item.TypeId,MiningModules.Role(node),effect.Clone()){Policy=participant.MiningModuleExperiment!,Crystal=crystal});
            }
            if(modules.Count==0)throw new EngineException("MINING_MODULE_SOURCE","At least one eligible native mining module required.");
            if(participant.MiningCrystalExperiment is {} declared&&(declared.Policy!=MiningCrystals.Policy||declared.Instances is null||!declared.Instances.Keys.Order().SequenceEqual(modules.Where(m=>m.Crystal is not null).Select(m=>m.ModuleId).Order())||modules.Where(m=>m.Crystal is not null).Select(m=>m.Crystal!.Crystal.Id).Distinct().Count()!=declared.Instances.Count))throw new EngineException("MINING_CRYSTAL_POLICY","Exactly one distinct physical instance per loaded mining module required.");
            scenario.MiningModules.Add(ship.Id,modules);
        }
    }
}
