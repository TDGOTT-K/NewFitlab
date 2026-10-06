using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveHackingModules
{
    public static void Add(SdeStore store,EveBattleRequest request,Scenario scene){
        Hacking.ValidateEnvironment(request.Hacking);
        foreach(var participant in request.Participants.Where(p=>p.HackingExperiment is not null)){
            if(!HackingAdvanced.KnownPolicy(participant.HackingExperiment)||request.Hacking is null||participant.HackingExperiment!=request.Hacking.Policy||store.Manifest.Source.BuildNumber!=3503375)throw new EngineException("HACKING_POLICY","Explicit native analyzer with finite authored basic boards required.");
            var graph=scene.Ships.Single(s=>s.Id==participant.Id).FittingGraph!.Snapshot.Graph;var modules=new List<HackingModuleDefinition>();
            foreach(var item in participant.Fit.Items.Where(i=>i.Online)){
                if(SdeCompiler.Integer(store.Read("types",item.TypeId),"groupID")!=538)continue;
                var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
                if(defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=1738||item.Active||item.Overheated||item.Mutation is not null||item.ChargeTypeId is not null||participant.ModuleOverloadExperiment.Contains(item.Id)||participant.WeaponOverloadExperiment.Contains(item.Id)||participant.ChargeOptions.ContainsKey(item.Id)||participant.ScriptOptions.ContainsKey(item.Id)||!store.Read("types",item.TypeId).GetProperty("published").GetBoolean())throw new EngineException("HACKING_MODULE_SELECTION","Published cold inactive unmutated uncharged analyzer required.");
                var effect=store.Read("dogmaEffects",1738);Hacking.ValidateEffect(effect);_=Hacking.Sample(graph,item.Id);modules.Add(new(item.Id,item.TypeId,effect.Clone()));
            }
            if(modules.Count==0)throw new EngineException("HACKING_MODULE_SOURCE","Native analyzer required.");scene.HackingModules.Add(participant.Id,modules);
        }
    }
}
