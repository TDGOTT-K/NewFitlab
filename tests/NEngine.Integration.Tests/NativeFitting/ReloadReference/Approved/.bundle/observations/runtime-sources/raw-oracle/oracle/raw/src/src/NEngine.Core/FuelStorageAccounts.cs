using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record FuelStorageBay(Dictionary<int,long> OpeningFuel,decimal ExternalReservedCubicMeters);
public sealed record FuelStorageConsumer(string Bay,ModeResourceCost Cost);
public sealed record FuelStoragePlan(string Policy,string OwnerId,Dictionary<string,FuelStorageBay> Bays,Dictionary<string,FuelStorageConsumer> Consumers);
public sealed record FuelStoragePayment(long ActivationSequence,long TimeUs,string AbilityId,string Bay,ModeResourcePayment Resources,decimal UsedBeforeCubicMeters,decimal UsedAfterCubicMeters);
public sealed record FuelStorageBayView(string Bay,decimal CapacityCubicMeters,decimal ExternalReservedCubicMeters,decimal FuelCubicMeters,decimal FreeCubicMeters);
public sealed record FuelStorageAccount(EveFuelStorageInput Source,FuelStoragePlan Plan,Dictionary<string,Dictionary<int,long>> Balances,List<FuelStoragePayment> Payments)
{
 public string RuleVersion=>FuelStorageAccounts.RuleVersion;
 public bool BattleSchedulerSupported=>false;
 public string ValidationScope=>"declared_plan_stock_and_payment_arithmetic_not_full_world_or_native_cost_authentication";
}
public sealed record FuelStorageAttempt(long ActivationSequence,long TimeUs,string AbilityId);
public sealed record FuelStoragePreviewRequest(EveFuelStorageRequest Storage,FuelStoragePlan Plan,double InitialCapacitorGJ,IReadOnlyList<FuelStorageAttempt> Attempts);
public sealed record FuelStorageAttemptResult(FuelStorageAttempt Attempt,string? Failure,FuelStoragePayment? Payment);
public sealed record FuelStoragePreview(FuelStorageAccount Account,double RemainingCapacitorGJ,IReadOnlyList<FuelStorageAttemptResult> Results,IReadOnlyList<FuelStorageBayView> Bays)
{
 public string Scope=>"explicit_cost_transaction_probe_no_recharge_no_battle_activation";
}

/// <summary>One balance per physical bay. Fixed consumer routes; shared existing atomic payment arithmetic.</summary>
public static class FuelStorageAccounts
{
 public const string RuleVersion="explicit-fixed-bay-shared-fuel-account-v1";
 static void Need([DoesNotReturnIf(false)] bool ok,string code="FUEL_ACCOUNT_INPUT"){if(!ok)throw new EngineException(code,"Explicit source-bound bays, bounded stocks and fixed consumer costs required.");}
 public static FuelStorageAccount Create(SdeStore store,EveFuelStorageInput source,FuelStoragePlan plan){
  Need(source is not null);EveFuelStorageInputs.Verify(store,source);
  ValidatePlan(plan);
  var retained=Wire.Clone(plan!);var account=new FuelStorageAccount(Wire.Clone(source),retained,retained.Bays.ToDictionary(p=>p.Key,p=>new Dictionary<int,long>(p.Value.OpeningFuel)),[]);
  ValidateShape(account);return account;
 }
 static decimal Capacity(FuelStorageAccount a,string bay){
  var id=bay switch{"ordinaryCargo"=>38,"specialFuelBay"=>1549,_=>throw new EngineException("FUEL_ACCOUNT_HOLD_UNSUPPORTED","Legacy and arbitrary holds are not admitted.")};
  var row=a.Source.Attributes.SingleOrDefault(x=>x.AttributeId==id);
  if(row is null||row.NativeUnitId!=9||row.Value.State!=ScriptValueState.known||row.Value.Value is not double value||!double.IsFinite(value)||value is <0 or >1e9)
   throw new EngineException("FUEL_ACCOUNT_CAPACITY_UNKNOWN","Explicit finite fitted capacity in cubic meters required.");
  if(!decimal.TryParse(value.ToString("R",CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out var exact)||value>0&&exact==0)
   throw new EngineException("FUEL_ACCOUNT_CAPACITY_PRECISION","Capacity has no usable wire-decimal representation.");
  return exact;
 }
 static decimal Volume(FuelStorageAccount a,int type){
  var item=a.Source.Items.SingleOrDefault(i=>i.TypeId==type);
  if(item is not{VolumeState:ScriptValueState.known,UnitVolumeCubicMeters:>0 and <=1_000_000_000})throw new EngineException("FUEL_ACCOUNT_VOLUME_UNKNOWN","Positive native item volume required, including for zero inventory entries.");
  return item.UnitVolumeCubicMeters!.Value;
 }
 public static IReadOnlyList<FuelStorageBayView> Inspect(FuelStorageAccount a)=>a.Plan.Bays.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>{
  var capacity=Capacity(a,p.Key);var used=a.Balances[p.Key].Sum(s=>s.Value*Volume(a,s.Key));var reserved=p.Value.ExternalReservedCubicMeters;
  if(used+reserved>capacity)throw new EngineException("FUEL_ACCOUNT_OVERFLOW","Fuel and explicit external occupancy exceed this bay capacity.");
  return new FuelStorageBayView(p.Key,capacity,reserved,used,capacity-reserved-used);
 }).ToArray();
 internal static void ValidatePlan(FuelStoragePlan plan){
  Need(plan is not null&&plan.Policy==RuleVersion&&!string.IsNullOrWhiteSpace(plan.OwnerId)&&plan.OwnerId.Length<=80&&plan.Bays is not null&&plan.Consumers is not null&&plan.Bays.Count is >0 and <=2&&plan.Consumers.Count is >0 and <=128);
  foreach(var (bay,definition) in plan.Bays){
   Need(bay is "ordinaryCargo" or "specialFuelBay","FUEL_ACCOUNT_HOLD_UNSUPPORTED");
   Need(definition is not null&&definition.OpeningFuel is not null&&definition.OpeningFuel.Count<=128&&definition.ExternalReservedCubicMeters is >=0 and <=1_000_000_000);
   Need(definition.OpeningFuel.All(p=>p.Key>0&&p.Value is >=0 and <=1_000_000_000));
  }
  foreach(var (id,route) in plan.Consumers)
   Need(!string.IsNullOrWhiteSpace(id)&&id.Length<=80&&route is not null&&route.Bay is not null&&plan.Bays.ContainsKey(route.Bay)&&route.Cost is not null);
 }
 static void ValidateShape(FuelStorageAccount a){
  Need(a is not null&&a.Source is not null&&a.Balances is not null&&a.Payments is not null&&a.Payments.Count<=10000);
  ValidatePlan(a.Plan);
  Need(a.Source.Attributes is not null&&a.Source.Items is not null&&a.Source.Attributes.All(x=>x is not null&&x.Value is not null)&&a.Source.Items.All(x=>x is not null));
  Need(a.Source.Attributes.Select(x=>x.AttributeId).Distinct().Count()==a.Source.Attributes.Count&&a.Source.Items.Select(x=>x.TypeId).Distinct().Count()==a.Source.Items.Count);
  Need(a.Balances.Keys.Order(StringComparer.Ordinal).SequenceEqual(a.Plan.Bays.Keys.Order(StringComparer.Ordinal)));
  foreach(var (bay,definition) in a.Plan.Bays){
   Need(a.Balances[bay] is not null&&a.Balances[bay].Keys.Order().SequenceEqual(definition.OpeningFuel.Keys.Order())&&a.Balances[bay].Values.All(v=>v is >=0 and <=1_000_000_000));
  }
  foreach(var entry in a.Payments)Need(entry is not null&&entry.Resources is not null,"FUEL_ACCOUNT_HISTORY");
  foreach(var (id,route) in a.Plan.Consumers){
   Need(!string.IsNullOrWhiteSpace(id)&&id.Length<=80&&route is not null&&a.Plan.Bays.ContainsKey(route.Bay)&&route.Cost is not null);
   if(route!.Cost.FuelTypeId is int type)_=Volume(a,type);
   // Reuse the production cost validator against disposable ample resources; unknown costs remain unavailable.
   var probe=new ShipState{Id=a.Plan.OwnerId,Team="probe",Position=Vec3.Zero,Velocity=Vec3.Zero,Capacitor=1e9};
   var stock=route.Cost.FuelTypeId is int fuel?new Dictionary<int,long>{{fuel,1_000_000_000}}:new();
   _=ModeResources.TryPay(probe,stock,route.Cost,0,out _);
  }
  _=Inspect(a);
 }
 internal static void ValidateDefinition(FuelStorageAccount a)=>ValidateShape(a);
 public static string? TryPay(FuelStorageAccount a,ShipState ship,string ability,long sequence,long now,out FuelStoragePayment? payment)=>TryPaySampled(a,ship,ability,sequence,now,null,out payment);
 internal static string? TryPaySampled(FuelStorageAccount a,ShipState ship,string ability,long sequence,long now,ModeResourceCost? sampled,out FuelStoragePayment? payment){
  payment=null;ValidateShape(a);Need(ship is not null&&ship.Id==a.Plan.OwnerId,"FUEL_ACCOUNT_OWNER");
  Need(ability is not null&&a.Plan.Consumers.ContainsKey(ability),"FUEL_ACCOUNT_CONSUMER");
  Need(sequence>0&&now>=0&&a.Payments.Count<10000&&(a.Payments.Count==0||sequence>a.Payments[^1].ActivationSequence&&now>=a.Payments[^1].TimeUs),"FUEL_ACCOUNT_ORDER");
  var route=a.Plan.Consumers[ability];var cost=sampled??route.Cost;Need(cost.FuelTypeId==route.Cost.FuelTypeId&&cost.SourcedFuelQuantity==route.Cost.SourcedFuelQuantity&&cost.FuelPolicy==route.Cost.FuelPolicy);var before=Inspect(a).Single(b=>b.Bay==route.Bay).FuelCubicMeters;
  var volume=route.Cost.FuelTypeId is int fuelType?Volume(a,fuelType):0;
  var failure=ModeResources.TryPay(ship,a.Balances[route.Bay],cost,now,out var resources);
  if(failure is not null)return failure;
  var after=before-resources!.ChargedFuelUnits*volume;
  payment=new(sequence,now,ability,route.Bay,resources,before,after);a.Payments.Add(payment);return null;
 }
 public static void Validate(SdeStore store,FuelStorageAccount a){
  ValidateShape(a);var replay=Create(store,a.Source,a.Plan);
  foreach(var retained in a.Payments){
   Need(retained is not null,"FUEL_ACCOUNT_HISTORY");
   var probe=new ShipState{Id=a.Plan.OwnerId,Team="probe",Position=Vec3.Zero,Velocity=Vec3.Zero,Capacitor=retained!.Resources.CapacitorBefore};
   Need(TryPay(replay,probe,retained.AbilityId,retained.ActivationSequence,retained.TimeUs,out var actual) is null&&actual==retained,"FUEL_ACCOUNT_HISTORY");
  }
  Need(Wire.Hash(replay)==Wire.Hash(a),"FUEL_ACCOUNT_HISTORY");
 }
 public static FuelStoragePreview Preview(SdeStore store,FuelStoragePreviewRequest request){
  Need(request is not null&&double.IsFinite(request.InitialCapacitorGJ)&&request.InitialCapacitorGJ is >=0 and <=1e9&&request.Attempts is not null&&request.Attempts.Count<=1024);
  var account=Create(store,EveFuelStorageInputs.Compile(store,request!.Storage),request.Plan);
  var ship=new ShipState{Id=request.Plan.OwnerId,Team="probe",Position=Vec3.Zero,Velocity=Vec3.Zero,Capacitor=request.InitialCapacitorGJ};var results=new List<FuelStorageAttemptResult>();
  long sequence=0,time=0;
  foreach(var attempt in request.Attempts){Need(attempt is not null&&attempt.ActivationSequence>sequence&&attempt.TimeUs>=time,"FUEL_ACCOUNT_ORDER");sequence=attempt!.ActivationSequence;time=attempt.TimeUs;
   var failure=TryPay(account,ship,attempt.AbilityId,sequence,time,out var payment);results.Add(new(attempt,failure,payment));
  }
  Validate(store,account);return new(account,ship.Capacitor,results,Inspect(account));
 }
}
