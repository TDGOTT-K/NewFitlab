using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

public static class EveBattleFuel
{
 public static void Add(SdeStore store,EveBattleRequest request,Scenario scenario){
  if(!request.Participants.Any(p=>p.SharedFuelExperiment is not null))return;
  var initial=WorldFactory.Create(scenario);
  foreach(var participant in request.Participants.Where(p=>p.SharedFuelExperiment is not null)){
   var experiment=participant.SharedFuelExperiment!;
   if(experiment.Policy!=BattleFuelAccounts.Policy||experiment.Bays is null||experiment.ConsumerBays is null||experiment.Bays.Values.Any(b=>b is null||b.OpeningFuel is null||b.ExternalReservedCubicMeters!=0))throw new EngineException("BATTLE_FUEL_POLICY","Explicit bays and routes required; external occupancy is computed by the engine.");
   var ship=initial.Ships.Single(s=>s.Id==participant.Id);var costs=ship.Abilities.Where(BattleFuelAccounts.Consumer).ToDictionary(a=>a.Id,a=>BattleFuelAccounts.Cost(initial,ship,a));
   if(!costs.Keys.Order(StringComparer.Ordinal).SequenceEqual(experiment.ConsumerBays.Keys.Order(StringComparer.Ordinal)))throw new EngineException("BATTLE_FUEL_CONSUMER","Routes must exactly cover all registered paid modes, doomsdays and phenomena.");
   var privateAmmo=ship.Abilities.Where(a=>a.ReloadSettings is not null&&a.ReloadSettings.CargoKey is null).ToDictionary(a=>a.Id,a=>participant.Fit.Items.Single(i=>i.Id==a.Id).ChargeTypeId??throw new EngineException("BATTLE_FUEL_PRIVATE_AMMO","Explicit native private ammunition volume required."));
   var types=experiment.Bays.Values.SelectMany(b=>b.OpeningFuel.Keys).Concat(costs.Values.Where(c=>c.FuelTypeId is not null).Select(c=>c.FuelTypeId!.Value)).Concat(privateAmmo.Values).Distinct().ToArray();
   var source=EveFuelStorageInputs.Compile(store,new(participant.Fit with{Items=participant.Fit.Items.Select(i=>i with{Active=false,Overheated=false}).ToList()},types));
   var plan=new FuelStoragePlan(FuelStorageAccounts.RuleVersion,ship.Id,Wire.Clone(experiment.Bays),costs.ToDictionary(p=>p.Key,p=>new FuelStorageConsumer(experiment.ConsumerBays[p.Key],p.Value)));
   _=FuelStorageAccounts.Create(store,source,plan);
   var binding=new BattleFuelBinding(source,plan,privateAmmo.ToDictionary(p=>p.Key,p=>source.Items.Single(i=>i.TypeId==p.Value).UnitVolumeCubicMeters is >0 and <=1_000_000_000?source.Items.Single(i=>i.TypeId==p.Value).UnitVolumeCubicMeters!.Value:throw new EngineException("BATTLE_FUEL_PRIVATE_AMMO","Known positive ammo volume required.")));
   var index=scenario.Ships.FindIndex(s=>s.Id==ship.Id);scenario.Ships[index]=scenario.Ships[index] with{BattleFuel=binding};
  }
 }
}
