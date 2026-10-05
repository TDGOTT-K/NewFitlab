using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record BattleFuelExperiment(string Policy,Dictionary<string,FuelStorageBay> Bays,Dictionary<string,string> ConsumerBays);
public sealed record BattleFuelBinding(EveFuelStorageInput Source,FuelStoragePlan Plan,Dictionary<string,decimal> PrivateAmmoUnitVolumes);
public sealed record BattleFuelPayment(FuelStoragePayment Transaction,ModeResourceCost SampledCost);
public sealed record BattleFuelAccount(BattleFuelBinding Binding,Dictionary<string,Dictionary<int,long>> Balances,List<BattleFuelPayment> Payments)
{
 public string RuleVersion=>BattleFuelAccounts.Policy;
}

/// <summary>Single authoritative physical inventory across registered native fuel consumers.</summary>
public static class BattleFuelAccounts
{
 public const string Policy="native-consumers-explicit-shared-physical-bays-development-v1";
 static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok,string code="BATTLE_FUEL_BINDING"){
  if(!ok)throw new EngineException(code,"Source-bound shared bays, native consumers and one physical balance required.");
 }
 public static bool Shared(WorldState w,string owner)=>w.BattleFuelAccounts.ContainsKey(owner);
 public static bool Consumer(AbilityState a)=>CycleModeRuntime.IsMode(a)||a.Mechanism is "burstProjector" or "phenomena" or "doomsday" or "beamDoomsday" or "transportDoomsday";
 public static ModeResourceCost Cost(WorldState w,ShipState ship,AbilityState a,double? sampledCapacitor=null){
  if(CycleModeRuntime.IsMode(a))return CycleModeRuntime.Cost(a);
  var cap=ScriptNumber.Known(sampledCapacitor??a.CapacitorCost);
  if(a.Mechanism=="burstProjector"){var p=w.FittingGraphs[ship.Id].BurstProjectors[a.Id].Parameters;return new(cap,p.FuelTypeId,p.FuelUnits,ModeResources.ExactFuel);}
  if(a.Mechanism=="phenomena"){var p=w.FittingGraphs[ship.Id].Phenomena[a.Id].Parameters;return new(cap,p.FuelTypeId,p.FuelUnits,ModeResources.ExactFuel);}
  if(a.Mechanism=="doomsday"){var p=w.DoomsdayBindings[ship.Id].Input.Parameters;return new(cap,p.FuelTypeId,p.FuelQuantity,ModeResources.ExactFuel);}
  if(a.Mechanism=="beamDoomsday"){var p=w.BeamDoomsdayBindings[ship.Id].Parameters;return new(cap,p.FuelTypeId,p.FuelQuantity,ModeResources.ExactFuel);}
  if(a.Mechanism=="transportDoomsday"){var p=w.TransportDoomsdayBindings[ship.Id].Input.Parameters;return new(cap,p.FuelTypeId,p.FuelQuantity,ModeResources.ExactFuel);}
  throw new EngineException("BATTLE_FUEL_CONSUMER","Only registered native paid modes, doomsdays, phenomena and burst projectors are admitted.");
 }
 static FuelStorageAccount Kernel(BattleFuelAccount a)=>new(a.Binding.Source,a.Binding.Plan,a.Balances,a.Payments.Select(p=>p.Transaction).ToList());
 public static IReadOnlyList<FuelStorageBayView> Inspect(WorldState w,string owner)=>FuelStorageAccounts.Inspect(Kernel(w.BattleFuelAccounts[owner]));
 public static decimal OtherCargoVolume(WorldState w,ShipState ship)=>ChargeSwitching.RequiredCargoVolume(w,ship)+(ship.CrystalLedger is {} ledger?CrystalExchangeSchedule.RequiredCargoVolume(ledger.Schedule):0)+CollectionCargo.CollectedVolume(w,ship.Id)+PrivateAmmoVolume(w,ship);
 public static decimal OrdinaryFuelVolume(WorldState w,string owner)=>Shared(w,owner)?FuelStorageAccounts.Inspect(Kernel(w.BattleFuelAccounts[owner])).SingleOrDefault(b=>b.Bay=="ordinaryCargo")?.FuelCubicMeters??0:0;
 public static decimal PrivateAmmoVolume(WorldState w,ShipState ship)=>Shared(w,ship.Id)?ship.Abilities.Where(a=>a.ReloadSettings is not null&&a.ReloadSettings.CargoKey is null).Sum(a=>((decimal)a.Reload.Reserve+a.Reload.Reserved)*w.BattleFuelAccounts[ship.Id].Binding.PrivateAmmoUnitVolumes[a.Id]):0;
 public static IReadOnlyDictionary<int,long> Balance(WorldState w,string owner,string ability,IReadOnlyDictionary<int,long> legacy)=>Shared(w,owner)?w.BattleFuelAccounts[owner].Balances[w.BattleFuelAccounts[owner].Binding.Plan.Consumers[ability].Bay]:legacy;
 public static void Capacity(WorldState w,ShipState ship){
  if(!w.BattleFuelAccounts.TryGetValue(ship.Id,out var account))return;
  var kernel=Kernel(account);FuelStorageAccounts.ValidateDefinition(kernel);
  var graph=NativeModeRuntime.Graph(w,ship,w.FittingGraphs[ship.Id]);
  foreach(var view in FuelStorageAccounts.Inspect(kernel)){
   var id=view.Bay=="ordinaryCargo"?38:1549;
   var trace=new DogmaEvaluator(graph).Evaluate("ship",id);
   Need(trace.UnitId==9&&trace.Value==account.Binding.Source.Attributes.Single(x=>x.AttributeId==id).Value.Value,"BATTLE_FUEL_CAPACITY_TRANSITION");
   var extra=view.Bay=="ordinaryCargo"?OtherCargoVolume(w,ship):0;
   Need(view.FuelCubicMeters+extra<=view.CapacityCubicMeters,"BATTLE_FUEL_CARGO_OVERFLOW");
  }
  // An ordinary hold is always represented, even when all consumers route to the special bay.
  Need(account.Binding.Plan.Bays.ContainsKey("ordinaryCargo"));
 }
 public static void Initialize(WorldState w,Scenario scene){
  foreach(var def in scene.Ships.Where(s=>s.BattleFuel is not null)){
   var ship=w.Ships.Single(s=>s.Id==def.Id);var declared=def.BattleFuel!;
   Need(declared.Source is not null&&declared.Plan is not null&&declared.Plan.Bays is not null&&declared.Plan.Consumers is not null&&declared.PrivateAmmoUnitVolumes is not null&&declared.PrivateAmmoUnitVolumes.Values.All(v=>v is >0 and <=1_000_000_000)&&declared.Plan.Bays.Values.All(v=>v is not null&&v.OpeningFuel is not null));
   // Validate routes before reading native costs: raw JSON can contain null consumer entries.
   FuelStorageAccounts.ValidatePlan(declared.Plan);
   var b=Wire.Clone(declared);
   Need(w.FittingGraphs.ContainsKey(ship.Id)&&b.Plan.OwnerId==ship.Id&&b.Plan.Bays.Values.All(v=>v.ExternalReservedCubicMeters==0));
   var consumers=ship.Abilities.Where(Consumer).ToDictionary(a=>a.Id,a=>Cost(w,ship,a),StringComparer.Ordinal);
   Need(consumers.Count>0&&consumers.Keys.Order(StringComparer.Ordinal).SequenceEqual(b.Plan.Consumers.Keys.Order(StringComparer.Ordinal))&&consumers.All(p=>b.Plan.Consumers[p.Key].Cost==p.Value));
   Need(def.ModeFuel.Count==0&&(def.Doomsday?.Experiment.Fuel.Count??0)==0&&(def.BeamDoomsday?.Experiment.Fuel.Count??0)==0&&(def.TransportDoomsday?.Experiment.Fuel.Count??0)==0,"BATTLE_FUEL_DUPLICATE_POOL");
   Need(ship.Abilities.Where(a=>a.ReloadSettings is not null&&a.ReloadSettings.CargoKey is null).Select(a=>a.Id).Order(StringComparer.Ordinal).SequenceEqual(b.PrivateAmmoUnitVolumes.Keys.Order(StringComparer.Ordinal)));
   w.BattleFuelAccounts.Add(ship.Id,new(b,b.Plan.Bays.ToDictionary(p=>p.Key,p=>new Dictionary<int,long>(p.Value.OpeningFuel)),[]));
   w.DoomsdayFuel.Remove(ship.Id);w.BeamDoomsdayFuel.Remove(ship.Id);w.TransportDoomsdayFuel.Remove(ship.Id);
   Capacity(w,ship);
  }
 }
 public static string? TryPay(WorldState w,ShipState ship,AbilityState ability,ModeResourceCost cost,Dictionary<int,long> legacy,out ModeResourcePayment? payment){
  if(!Shared(w,ship.Id))return ModeResources.TryPay(ship,legacy,cost,w.TimeUs,out payment);
  payment=null;var account=w.BattleFuelAccounts[ship.Id];
  Need(w.Ships.Any(s=>ReferenceEquals(s,ship))&&ship.Abilities.Any(a=>ReferenceEquals(a,ability))&&Consumer(ability));
  var original=Cost(w,ship,ability);Need(cost.FuelTypeId==original.FuelTypeId&&cost.SourcedFuelQuantity==original.SourcedFuelQuantity&&cost.FuelPolicy==original.FuelPolicy&&(!CycleModeRuntime.IsMode(ability)||cost==original));
  Capacity(w,ship);var kernel=Kernel(account);
  var failure=FuelStorageAccounts.TryPaySampled(kernel,ship,ability.Id,checked(w.EventSequence+1),w.TimeUs,cost,out var paid);
  if(failure is not null)return failure;
  account.Payments.Add(new(paid!,cost));payment=paid!.Resources;return null;
 }
 public static long HistoryStock(WorldState w,string owner,string ability,long sequence,ModeResourcePayment payment,int type,Dictionary<string,Dictionary<int,long>> legacy){
  if(!Shared(w,owner))return legacy[owner].GetValueOrDefault(type);
  var rows=w.BattleFuelAccounts[owner].Payments.Where(p=>p.Transaction.ActivationSequence==sequence).ToArray();
  Need(rows.Length==1&&rows[0].Transaction.AbilityId==ability&&rows[0].Transaction.Resources==payment,"CHECKPOINT_BATTLE_FUEL_HISTORY");
  return rows[0].Transaction.Resources.FuelBefore;
 }
 public static void Validate(WorldState w,WorldState initial){
  Need(w.BattleFuelAccounts is not null&&w.BattleFuelAccounts.Keys.Order(StringComparer.Ordinal).SequenceEqual(initial.BattleFuelAccounts.Keys.Order(StringComparer.Ordinal)),"CHECKPOINT_BATTLE_FUEL_ORIGIN");
  foreach(var (owner,account) in w.BattleFuelAccounts){
   Need(account is not null&&account.Payments is not null&&account.Payments.Count<=10000&&Wire.Hash(account.Binding)==Wire.Hash(initial.BattleFuelAccounts[owner].Binding),"CHECKPOINT_BATTLE_FUEL_ORIGIN");
   var replay=Wire.Clone(initial.BattleFuelAccounts[owner]);var ship=w.Ships.Single(s=>s.Id==owner);
   var evidence=(w.ModeResourceAccounts.GetValueOrDefault(owner)?.Payments.Select(p=>(Sequence:p.ActivationSequence,Ability:p.AbilityId,Time:p.TimeUs,Resources:p.Resources))??[])
    .Concat(w.DoomsdayShots.Where(s=>s.SourceId==owner).Select(s=>(Sequence:s.ActivationSequence,Ability:s.ModuleId,Time:s.StartedAtUs,Resources:s.Payment)))
    .Concat(w.BeamDoomsdayShots.Where(s=>s.SourceId==owner).Select(s=>(Sequence:s.ActivationSequence,Ability:s.ModuleId,Time:s.Plan.StartedAtUs,Resources:s.Payment)))
    .Concat(w.TransportDoomsdayShots.Where(s=>s.SourceId==owner).Select(s=>(Sequence:s.ActivationSequence,Ability:s.ModuleId,Time:s.Plan.StartedAtUs,Resources:s.Payment)))
    .Concat(w.PhenomenaEmissions.Where(s=>s.SourceId==owner).Select(s=>(Sequence:s.ActivationSequence,Ability:s.AbilityId,Time:s.StartedAtUs,Resources:s.Payment)))
    .Concat(w.BurstProjectorShots.Where(s=>s.SourceId==owner).Select(s=>(Sequence:s.ActivationSequence,Ability:s.AbilityId,Time:s.StartedAtUs,Resources:s.Payment))).OrderBy(p=>p.Sequence).ToArray();
   Need(evidence.Length==account.Payments.Count,"CHECKPOINT_BATTLE_FUEL_HISTORY");
   for(var i=0;i<account.Payments.Count;i++){
    var row=account.Payments[i];Need(row is not null&&row.Transaction is not null&&row.Transaction.Resources is not null&&row.SampledCost is not null,"CHECKPOINT_BATTLE_FUEL_HISTORY");var t=row.Transaction;var e=evidence[i];
    Need(t.ActivationSequence==e.Sequence&&t.AbilityId==e.Ability&&t.TimeUs==e.Time&&t.Resources==e.Resources&&t.TimeUs<=w.TimeUs&&t.ActivationSequence<=w.EventSequence,"CHECKPOINT_BATTLE_FUEL_HISTORY");
    Need(w.ScriptExecutionOrigins.TryGetValue(t.ActivationSequence,out var origin)&&origin.EntityId==owner&&origin.AbilityId==t.AbilityId&&origin.TimeUs==t.TimeUs&&origin.Team==ship.Team,"CHECKPOINT_BATTLE_FUEL_HISTORY");
    var native=Cost(w,ship,ship.Abilities.Single(a=>a.Id==t.AbilityId));
    Need(row.SampledCost.FuelTypeId==native.FuelTypeId&&row.SampledCost.SourcedFuelQuantity==native.SourcedFuelQuantity&&row.SampledCost.FuelPolicy==native.FuelPolicy&&(!CycleModeRuntime.IsMode(ship.Abilities.Single(a=>a.Id==t.AbilityId))||row.SampledCost==native),"CHECKPOINT_BATTLE_FUEL_HISTORY");
    var probe=new ShipState{Id=owner,Team=ship.Team,Position=Vec3.Zero,Velocity=Vec3.Zero,Capacitor=t.Resources.CapacitorBefore};
    var kernel=Kernel(replay);Need(FuelStorageAccounts.TryPaySampled(kernel,probe,t.AbilityId,t.ActivationSequence,t.TimeUs,row.SampledCost,out var actual) is null&&actual==t,"CHECKPOINT_BATTLE_FUEL_HISTORY");replay.Payments.Add(new(actual!,row.SampledCost));
   }
   Need(Wire.Hash(replay)==Wire.Hash(account)&&!w.DoomsdayFuel.ContainsKey(owner)&&!w.BeamDoomsdayFuel.ContainsKey(owner)&&!w.TransportDoomsdayFuel.ContainsKey(owner),"CHECKPOINT_BATTLE_FUEL_HISTORY");Capacity(w,ship);
  }
 }
}
