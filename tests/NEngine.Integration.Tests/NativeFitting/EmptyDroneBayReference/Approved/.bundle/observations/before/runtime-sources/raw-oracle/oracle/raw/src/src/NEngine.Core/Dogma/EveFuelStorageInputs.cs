using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFuelStorageRequest(EveFitRequest Fit,IReadOnlyList<int> ItemTypeIds);
public sealed record FuelStorageAttribute(string Purpose,int AttributeId,ScriptNumber Value,int? NativeUnitId,DogmaTrace? Trace,JsonElement Metadata);
public sealed record FuelStorageItem(int TypeId,int GroupId,int CategoryId,bool? Published,ScriptValueState VolumeState,decimal? UnitVolumeCubicMeters,string? VolumeReasonCode)
{
 public bool PositiveVolumeSupported=>VolumeState==ScriptValueState.known&&UnitVolumeCubicMeters>0;
 public ScriptSupport FuelBayAdmission=>ScriptSupport.unknown;
 public string FuelBayAdmissionReason=>"FUEL_BAY_ITEM_FILTER_NOT_VERIFIED";
}
public sealed record EveFuelStorageInput(EveDataBinding Source,EveFuelStorageRequest Request,string FitHash,
 IReadOnlyList<FuelStorageAttribute> Attributes,IReadOnlyList<FuelStorageItem> Items,EveFittingGraphSnapshot Fitting)
{
 public string RuleVersion=>EveFuelStorageInputs.RuleVersion;
 public string Scope=>"fixed_fitting_storage_sources_not_inventory_admission_or_consumption_order";
 public bool RuntimeSupported=>false;
 public ScriptSupport NativeFuelSelection=>ScriptSupport.unknown;
 public string NativeFuelSelectionReason=>"BAY_AND_STACK_CONSUMPTION_ORDER_NOT_VERIFIED";
}

/// <summary>Independent capacity attributes and exact item volumes; no assumed hold routing or missing-as-zero.</summary>
public static class EveFuelStorageInputs
{
 public const string RuleVersion="fuel-storage-native-sources-v1";
 public static EveFuelStorageInput Compile(SdeStore store,EveFuelStorageRequest request){
  if(request is null||request.Fit is null||request.ItemTypeIds is null||request.ItemTypeIds.Count>128
    ||request.ItemTypeIds.Any(i=>i<=0)||request.ItemTypeIds.Distinct().Count()!=request.ItemTypeIds.Count)
   throw new EngineException("FUEL_STORAGE_INPUT","One native fit and at most128 distinct positive item identities required.");
  var retained=Wire.Clone(request);
  if(retained.Fit.Items.Any(i=>i.Active||i.Overheated)||retained.Fit.Boosters.Count!=0)
   throw new EngineException("FUEL_STORAGE_FIT","Fixed cold inactive modules required; live capacity transition is a separate runtime policy.");
  var calculator=new EveFitting(store);var analysis=calculator.Analyze(retained.Fit);
  if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
   throw new EngineException("FUEL_STORAGE_FIT","Covered resource-valid fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
  var compiled=calculator.Compile(retained.Fit);var snapshot=compiled.ExportGraph();var graph=DogmaGraphCopy.Copy(snapshot.Graph);
  var ship=graph.Items.Single(i=>i.Id=="ship");var attributes=new List<FuelStorageAttribute>();
  foreach(var (id,purpose,name,unit) in new (int,string,string,int?)[]{(38,"ordinaryCargo","capacity",9),(1549,"specialFuelBay","specialFuelBayCapacity",9),(1085,"legacyFuelCargoFlag","hasFuelCargo",null),(1086,"legacyFuelCargoCapacityRaw","fuelCargoCapacity",null)}){
   var metadata=store.Read("dogmaAttributes",id);int? nativeUnit=metadata.TryGetProperty("unitID",out var u)?u.GetInt32():null;
   if(metadata.GetProperty("name").GetString()!=name||nativeUnit!=unit)throw new EngineException("FUEL_STORAGE_METADATA","Storage attribute name or unit differs: "+id);
   if(!ship.Attributes.ContainsKey(id)){
    attributes.Add(new(purpose,id,new(ScriptValueState.unknown,null,"STORAGE_ATTRIBUTE_NOT_EXPLICIT"),nativeUnit,null,metadata.Clone()));continue;
   }
   if(!graph.Definitions.ContainsKey(id))graph.Definitions[id]=new(id,name,nativeUnit,metadata.TryGetProperty("defaultValue",out var v)?v.GetDouble():null,metadata.GetProperty("stackable").GetBoolean());
   var trace=new DogmaEvaluator(graph).Evaluate("ship",id);
   if(trace.UnitId!=nativeUnit||!double.IsFinite(trace.Value)||trace.Value is <0 or >1e9||id==1085&&trace.Value is not(0 or 1))
    throw new EngineException("FUEL_STORAGE_ATTRIBUTE","Invalid sourced capacity or flag: "+id);
   attributes.Add(new(purpose,id,ScriptNumber.Known(trace.Value),nativeUnit,trace,metadata.Clone()));
  }
  var items=new List<FuelStorageItem>();
  foreach(var id in retained.ItemTypeIds.Order()){
   var type=store.Read("types",id);var group=type.GetProperty("groupID").GetInt32();var category=store.Read("groups",group).GetProperty("categoryID").GetInt32();
   bool? published=type.TryGetProperty("published",out var p)?p.GetBoolean():null;
   var known=type.TryGetProperty("volume",out var raw)&&raw.TryGetDecimal(out _);
   decimal? volume=known?raw.GetDecimal():null;
   if(volume is <0 or >1_000_000_000)throw new EngineException("FUEL_STORAGE_VOLUME","Bounded nonnegative native volume required.");
   items.Add(new(id,group,category,published,known?ScriptValueState.known:ScriptValueState.unknown,volume,known?null:"ITEM_VOLUME_NOT_SOURCED"));
  }
  return new(compiled.Source,retained,compiled.FitHash,attributes,items,snapshot);
 }
 public static void Verify(SdeStore store,EveFuelStorageInput input){
  if(input is null||Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))throw new EngineException("FUEL_STORAGE_BINDING","Storage capacities, volume metadata or source graph differ from reconstructed native fitting.");
 }
}
