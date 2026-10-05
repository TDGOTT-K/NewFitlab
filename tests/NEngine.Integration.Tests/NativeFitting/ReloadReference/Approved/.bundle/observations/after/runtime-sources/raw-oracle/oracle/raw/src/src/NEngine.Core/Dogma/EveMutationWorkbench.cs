using System.Security.Cryptography;
using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

public sealed record MutationCriterion(int AttributeId,string Mode="atLeastAsGood",double? Value=null,double? Minimum=null,double? Maximum=null);
public sealed record MutationWorkbenchRequest(int BaseTypeId,int MutaplasmidTypeId,string Operation,
 Dictionary<int,double>? Values=null,List<MutationCriterion>? Criteria=null,string? Seed=null,long StartAttempt=0,int Attempts=500);
public sealed record MutationEditRow(int AttributeId,double Value,EveMutationComparison Comparison);
public sealed record MutationEdit(EveMutationRule Rule,EveItemMutation Mutation,IReadOnlyList<MutationEditRow> Rows){
 public string Origin=>"manual_bounded_edit_not_random_or_authenticated_item";
}
public sealed record MutationChanceRow(int AttributeId,double Minimum,double Maximum,long AcceptedSamples,double Probability);
public sealed record MutationChance(IReadOnlyList<MutationChanceRow> Attributes,double? Probability,double? ExpectedAttempts,double? LogProbability,string State,string? Reason){
 public string ModelVersion=>EveMutationGenerator.ModelVersion;
 public string Convention=>"independent_uniform_53_bit_samples_inclusive_bounds_all_selected_attributes_geometric_first_success";
 public string Verification=>"community_model_not_verified_ccp_distribution";
}
public sealed record MutationTrial(string Seed,long StartAttempt,int Attempted,long NextAttempt,bool Found,string State,EveMutationGeneration? Match);
public sealed record MutationWorkbenchResult(EveMutationRule Rule,MutationEdit? Edit,MutationChance? Chance,MutationTrial? Trial){
 public string InterfaceVersion=>"mutation-workbench-v1";
}
public static class EveMutationWorkbench {
 const long Samples=9007199254740992L;
 static EngineException Bad(string message)=>new("EVE_MUTATION_WORKBENCH",message);
 public static MutationWorkbenchResult Run(SdeStore store,MutationWorkbenchRequest request){
  var rule=EveMutations.Inspect(store,request.BaseTypeId,request.MutaplasmidTypeId);
  if(request.Operation=="edit"){
   var values=request.Values;
   if(values is null||!values.Keys.Order().SequenceEqual(rule.Attributes.Select(a=>a.AttributeId).Order()))throw Bad("Supply every mutable attribute exactly once.");
   foreach(var a in rule.Attributes)if(!double.IsFinite(values[a.AttributeId])||values[a.AttributeId]<a.MinimumValue||values[a.AttributeId]>a.MaximumValue)throw Bad("Edited value is outside source bounds: "+a.AttributeId);
   return new(rule,new(rule,new(rule.BaseTypeId,rule.MutaplasmidTypeId,new(values)),rule.Attributes.Select(a=>new MutationEditRow(a.AttributeId,values[a.AttributeId],EveMutationComparison.Compare(a,values[a.AttributeId]))).ToArray()),null,null);
  }
  if(request.Operation is not ("estimate" or "trial"))throw Bad("Use edit, estimate or trial.");
  var criteria=request.Criteria??[];
  if(criteria.Count>rule.Attributes.Count||criteria.Select(c=>c.AttributeId).Distinct().Count()!=criteria.Count)throw Bad("Criteria must be unique known attributes.");
  var ranges=new List<MutationChanceRow>();
  foreach(var c in criteria){
   var a=rule.Attributes.SingleOrDefault(a=>a.AttributeId==c.AttributeId)??throw Bad("Unknown criterion attribute.");
   double lo,hi;
   if(c.Mode=="atLeastAsGood"){
    if(c.Value is not double v||!double.IsFinite(v)||a.HighIsGood is null)throw Bad("Threshold needs a finite value and a declared improvement direction; use explicit bounds otherwise.");
    lo=a.HighIsGood.Value?v:a.MinimumValue;hi=a.HighIsGood.Value?a.MaximumValue:v;
   }else if(c.Mode=="range"){
    lo=c.Minimum??a.MinimumValue;hi=c.Maximum??a.MaximumValue;
    if(!double.IsFinite(lo)||!double.IsFinite(hi)||lo>hi)throw Bad("Range requires finite ordered bounds.");
   }else throw Bad("Unknown criterion mode.");
   long Lower(bool strict){long l=0,r=Samples;while(l<r){long mid=l+(r-l)/2;var index=a.BaseValue*(a.SdeMaxMultiplier-a.SdeMinMultiplier)>=0?mid:Samples-1-mid;var value=Value(a,index);if(strict?value<=hi:value<lo)l=mid+1;else r=mid;}return l;}
   var count=Math.Max(0,Lower(true)-Lower(false));ranges.Add(new(a.AttributeId,lo,hi,count,(double)count/Samples));
  }
  var impossible=ranges.Any(a=>a.AcceptedSamples==0);var log=impossible?(double?)null:ranges.Sum(a=>Math.Log(a.Probability));
  var p=impossible?0:Math.Exp(log!.Value);var expected=p>0?1/p:(double?)null;
  var underflow=!impossible&&p==0;var reason=impossible?"NO_ACCEPTED_RANDOM_SAMPLES":underflow?"PROBABILITY_UNDERFLOW":expected is double e&&!double.IsFinite(e)?"EXPECTED_ATTEMPTS_OVERFLOW":null;
  var chance=new MutationChance(ranges,underflow?null:p,expected is double finite&&double.IsFinite(finite)?expected:null,log,impossible?"impossible":underflow?"partial":"available",reason);
  if(request.Operation=="estimate")return new(rule,null,chance,null);
  if(request.StartAttempt<0||request.StartAttempt>9007199254740000L||request.Attempts is <1 or >1000||request.StartAttempt>9007199254740991L-request.Attempts)throw Bad("Use a safe nonnegative offset and 1–1000 attempts per batch.");
  var seed=request.Seed??Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
  if(seed.Length is <1 or >256||seed.Any(c=>c<' '||c>'~'))throw Bad("Seed requires 1–256 printable ASCII characters.");
  if(impossible)return new(rule,null,chance,new(seed,request.StartAttempt,0,request.StartAttempt,false,"impossible",null));
  for(var i=0;i<request.Attempts;i++){
   var trialSeed=Wire.Hash(new{version="mutation-trial-stream-v1",seed,attempt=request.StartAttempt+i});
   var generation=EveMutationGenerator.Generate(rule,trialSeed);
   if(ranges.All(r=>generation.Mutation.Attributes[r.AttributeId]>=r.Minimum&&generation.Mutation.Attributes[r.AttributeId]<=r.Maximum))return new(rule,null,chance,new(seed,request.StartAttempt,i+1,request.StartAttempt+i+1,true,"found",generation));
  }
  return new(rule,null,chance,new(seed,request.StartAttempt,request.Attempts,request.StartAttempt+request.Attempts,false,"continue",null));
 }
 static double Value(EveMutationRange a,long sample)=>a.BaseValue*(a.SdeMinMultiplier+(a.SdeMaxMultiplier-a.SdeMinMultiplier)*((double)sample/Samples));
}
