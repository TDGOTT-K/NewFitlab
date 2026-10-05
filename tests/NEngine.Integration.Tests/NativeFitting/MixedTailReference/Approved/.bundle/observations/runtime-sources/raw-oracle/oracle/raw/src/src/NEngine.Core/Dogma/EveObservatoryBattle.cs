using NEngine.Core.Data;
namespace NEngine.Core.Dogma;
public static class EveObservatoryBattle
{
    public static void Add(SdeStore store,EveBattleRequest request,Scenario scenario){
        if(request.Observatories is not {} experiment)return;
        NativeObservatories.Environment(experiment.Environment);
        if(experiment.Policy!=NativeObservatories.Policy||experiment.Cargo is null||experiment.Cargo.Count is <1 or >16||experiment.Cargo.Any(c=>c is null)
            ||experiment.Cargo.Select(c=>c.Id).Distinct().Count()!=experiment.Cargo.Count)
            throw new EngineException("EVE_OBSERVATORY_CARGO","Bounded unique finite cargo instances and explicit deployment policy required.");
        foreach(var group in experiment.Cargo.GroupBy(c=>c.OwnerId)){
            var participant=request.Participants.SingleOrDefault(p=>p.Id==group.Key)??throw new EngineException("EVE_OBSERVATORY_OWNER","Known fitted ship owner required.");
            var owner=scenario.Ships.Single(s=>s.Id==group.Key);var analysis=new EveFitting(store).Analyze(participant.Fit);
            var volume=EveObservatory.Compile(store,58904,group.First().LifetimePolicy).VolumeCubicMeters;
            if(!analysis.Attributes.TryGetValue("ship/38",out var cap)||cap.UnitId!=9||cap.Origin=="declared_dogma_default"||(decimal)cap.Value<group.Count()*(decimal)volume+(owner.FittingGraph?.AmmoCargo?.UsedCubicMeters??0))
                throw new EngineException("EVE_OBSERVATORY_CAPACITY","Initial observatory and declared ammunition cargo exceed fitted capacity.");
            foreach(var cargo in group){
                Fitting.FittingCompiler.CheckId(cargo.Id);if(scenario.Ships.Any(s=>s.Id==cargo.Id))throw new EngineException("EVE_OBSERVATORY_ID","Entity identity already exists.");
                var input=EveObservatory.Compile(store,58904,cargo.LifetimePolicy);var attrs=new AttributeObject{Id=cargo.Id,Kind="observatory"};
                string Value(string name,double value,string unit){attrs.Attributes.Add(name,new(unit,new(){Value=value,Unit=unit}));return cargo.Id+"/"+name;}
                scenario.Attributes.Objects.Add(attrs);
                scenario.Ships.Add(new(){Id=cargo.Id,Team=owner.Team,Position=owner.Position,Velocity=Vec3.Zero,Defense=Wire.Clone(input.Defense),
                    Observatory=new(owner.Id,input,Wire.Clone(experiment.Environment),cargo.Omega,participant.Fit.Skills.GetValueOrDefault(11584)),
                    CapacitorRef=Value("noCapacitor",0,"gj"),MaxSpeedRef=Value("immobile",0,"m/s"),SignatureRadiusRef=Value("signature",input.SignatureRadiusMeters,"m"),
                    ShieldRecharge=new(input.Defense.Layers[0].Capacity,input.ShieldRechargeSeconds)});
            }
        }
    }
}
