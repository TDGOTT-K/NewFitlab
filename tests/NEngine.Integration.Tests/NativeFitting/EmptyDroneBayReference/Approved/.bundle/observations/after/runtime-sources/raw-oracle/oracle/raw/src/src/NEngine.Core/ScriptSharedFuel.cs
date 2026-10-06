namespace NEngine.Core;

public sealed record ScriptFuelStock(int TypeId,long AvailableUnits,decimal UnitVolumeCubicMeters);
public sealed record ScriptFuelBay(string Id,decimal CapacityCubicMeters,decimal FuelCubicMeters,decimal OtherCargoAndReservationsCubicMeters,decimal FreeCubicMeters,IReadOnlyList<ScriptFuelStock> Stock);
public sealed record ScriptFuelConsumer(string AbilityId,string BayId,int? FuelTypeId,ScriptNumber FuelUnitsPerActivation,string FuelPolicy);
public sealed record ScriptFuelPayment(long ActivationEventSequence,long TimeUs,string AbilityId,string BayId,string? CommandId,long? SubmissionId,double PaidCapacitorGJ,int? FuelTypeId,long PaidFuelUnits,long FuelBeforeUnits,long FuelAfterUnits,decimal FuelVolumeBeforeCubicMeters,decimal FuelVolumeAfterCubicMeters);
public sealed record ScriptSharedFuel(ScriptSupport Support,string ReasonCode,string? Policy,ScriptFeatureState NativeBayAdmission,ScriptFeatureState NativeConsumptionPriority,int PaymentRetentionLimit,int OmittedPayments,IReadOnlyList<ScriptFuelBay> Bays,IReadOnlyList<ScriptFuelConsumer> Consumers,IReadOnlyList<ScriptFuelPayment> Payments);
public sealed record SharedFuelView(string EntityId,ScriptSharedFuel State);

/// <summary>Team-scoped physical inventory projection; never expose source graphs or the global replay journal.</summary>
public static class ScriptSharedFuelViews
{
 public const int PaymentRetentionLimit=64;
 public static ScriptSharedFuel Missing(ScriptSupport support=ScriptSupport.unknown)=>new(support,support==ScriptSupport.unsupported?"SHARED_FUEL_NOT_REGISTERED":"SHARED_FUEL_NOT_PROJECTED",null,
  new(ScriptSupport.unknown,"NATIVE_BAY_FILTER_UNVERIFIED"),new(ScriptSupport.unknown,"NATIVE_CONSUMPTION_PRIORITY_UNVERIFIED"),PaymentRetentionLimit,0,[],[],[]);
 public static ScriptSharedFuel Describe(string id,Observation o)=>o.SharedFuel.SingleOrDefault(v=>v.EntityId==id) is {} v?Wire.Clone(v.State):Missing();
 public static IReadOnlyList<SharedFuelView> Observe(WorldState w,string team)=>w.Ships.Where(s=>s.Team==team).OrderBy(s=>s.Id,StringComparer.Ordinal).Select(ship=>{
  if(!w.BattleFuelAccounts.TryGetValue(ship.Id,out var a))return new SharedFuelView(ship.Id,Missing(ScriptSupport.unsupported));
  var bays=new List<ScriptFuelBay>();
  foreach(var view in BattleFuelAccounts.Inspect(w,ship.Id)){
   var id=view.Bay;var stock=a.Balances[id];
   var types=stock.Keys.Concat(a.Binding.Plan.Consumers.Values.Where(c=>c.Bay==id&&c.Cost.FuelTypeId is not null).Select(c=>c.Cost.FuelTypeId!.Value)).Distinct().Order();
   var entries=types.Select(t=>new ScriptFuelStock(t,stock.GetValueOrDefault(t),a.Binding.Source.Items.Single(i=>i.TypeId==t).UnitVolumeCubicMeters!.Value)).ToArray();
   var other=id=="ordinaryCargo"?BattleFuelAccounts.OtherCargoVolume(w,ship):0;
   bays.Add(new(id,view.CapacityCubicMeters,view.FuelCubicMeters,other,view.FreeCubicMeters-other,entries));
  }
  var consumers=a.Binding.Plan.Consumers.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new ScriptFuelConsumer(p.Key,p.Value.Bay,p.Value.Cost.FuelTypeId,p.Value.Cost.FuelTypeId is null?new(ScriptValueState.notApplicable,null,"NO_MODE_FUEL"):ScriptNumber.Known(p.Value.Cost.SourcedFuelQuantity),p.Value.Cost.FuelPolicy)).ToArray();
  var payments=a.Payments.TakeLast(PaymentRetentionLimit).Select(row=>{
   var p=row.Transaction;var resources=p.Resources;var origin=w.ScriptExecutionOrigins.GetValueOrDefault(p.ActivationSequence);
   return new ScriptFuelPayment(p.ActivationSequence,p.TimeUs,p.AbilityId,p.Bay,origin?.CommandId,origin?.SubmissionId,resources.CapacitorBefore-resources.CapacitorAfter,resources.FuelTypeId,resources.ChargedFuelUnits,resources.FuelBefore,resources.FuelAfter,p.UsedBeforeCubicMeters,p.UsedAfterCubicMeters);
  }).ToArray();
  return new SharedFuelView(ship.Id,new(ScriptSupport.supported,"REGISTERED_SHARED_FUEL_NOT_ACTIVATION_READINESS",BattleFuelAccounts.Policy,
   new(ScriptSupport.unknown,"NATIVE_BAY_FILTER_UNVERIFIED"),new(ScriptSupport.unknown,"NATIVE_CONSUMPTION_PRIORITY_UNVERIFIED"),PaymentRetentionLimit,Math.Max(0,a.Payments.Count-PaymentRetentionLimit),bays,consumers,payments));
 }).ToArray();
}
