using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeShipMicroJumpExperiment(string Policy,ShipFacing Facing);
public static class NativeShipMicroJump
{
    public const string Policy="native-ship-mjd-completion-heading-termination-cooldown-experiment-v1";
    public static readonly int[] GroupAttributes=[73,6,669,973,2066,2067,2832,1970];
    public static int[] Attributes(bool group,bool capital=false)=>capital?group?[..GroupAttributes,5686,5687]:[73,6,669,973,2066]:group?GroupAttributes:[73,6,669,973];
    public static ShipMicroJumpSettings Settings(string id,IReadOnlyDictionary<string,DogmaTrace> traces,bool group=false,bool capital=false){
        double Read(int attribute,int? unit){
            if(!traces.TryGetValue("module."+id+"/"+attribute,out var trace)||trace.UnitId!=unit||!double.IsFinite(trace.Value))
                throw new EngineException("NATIVE_SHIP_MJD_BINDING","Explicit native microjump input and unit required.");
            return trace.Value;
        }
        var value=new ShipMicroJumpSettings(group||capital?Read(2066,1):100000,checked((long)Math.Round(Read(73,101)*1000)),Read(6,114),checked((long)Math.Round(Read(669,101)*1000)),Read(973,105));
        if(group){
            var cap=Read(2832,null);if(cap!=Math.Truncate(cap)||cap is <1 or >1000)throw new EngineException("MJFG_SETTINGS","Integral sourced passenger limit required.");
            value=value with{Group=new(Read(2067,1),(int)cap)};
            if(capital){
                var capitals=Read(5686,null);var scram=Read(5687,101)*1000;
                if(capitals!=Math.Truncate(capitals)||capitals is <1 or >1000||scram!=Math.Truncate(scram)||scram is <=0 or >3600_000_000L||Read(1970,137)!=1)
                    throw new EngineException("MJFG_SETTINGS","Separate sourced capital quota, post-jump warp lifetime and region restriction required.");
                value=value with{Group=value.Group! with{Policy=CapitalMicroJump.FieldPolicy,AdditionalCapitalShipLimit=(int)capitals,PostJumpScrambleUs=(long)scram}};
            }
        }
        ShipMicroJump.ValidateSettings(value);return value;
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(binding.ShipJumps is null)throw new EngineException("NATIVE_SHIP_MJD_BINDING","Native jump registry required.");
        var fitted=binding.Snapshot.Graph.Items.Where(i=>i.Online&&i.CategoryId==7&&i.GroupId is 1189 or 1533 or 4769).Select(i=>i.Id).Order(StringComparer.Ordinal);
        if(!fitted.SequenceEqual(binding.ShipJumps.Select(p=>"module."+p.Key).Order(StringComparer.Ordinal)))
            throw new EngineException("NATIVE_SHIP_MJD_BINDING","Every native drive or generator requires its complete source registry.");
        var abilities=ship.Abilities.Where(a=>a.ShipJump is not null).ToArray();
        if(binding.ShipJumps is null||!abilities.Select(a=>a.Id).Order(StringComparer.Ordinal).SequenceEqual(binding.ShipJumps.Keys.Order(StringComparer.Ordinal)))
            throw new EngineException("NATIVE_SHIP_MJD_BINDING","Native jump registry must exactly cover fitted jump abilities.");
        foreach(var a in abilities){
            var input=binding.ShipJumps[a.Id];var item=binding.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+a.Id);
            if(input is null||input.Settings is null||input.Request is null||input.Inputs is null)throw new EngineException("NATIVE_SHIP_MJD_BINDING","Complete native source receipt required.");
            var capital=CapitalMicroJump.Type(input.TypeId);var group=input.Settings.Group is not null;
            if(item is not {CategoryId:7,Online:true}||item.GroupId!=(capital?4769:group?1533:1189)||item.TypeId!=input.TypeId||input.ModuleId!=a.Id||input.Source!=binding.Snapshot.Source
                ||input.FitHash!=binding.Snapshot.FitHash||Wire.Hash(input.Request)!=input.FitHash||capital&&(group!=(input.TypeId==83485)||!item.RequiredSkills.ContainsKey(83464)||!group&&!item.RequiredSkills.ContainsKey(4385))
                ||GroupMicroJump.WithPolicy(input.Settings,a.ShipJump!.Group?.Policy)!=a.ShipJump||GroupMicroJump.WithPolicy(Settings(a.Id,traces,group,capital),a.ShipJump.Group?.Policy)!=a.ShipJump||a.CycleUs!=input.Settings.PreparationUs||ship.Facing is null
                ||!binding.ActivationCosts.TryGetValue(a.Id,out var cost)||cost!=new NativeActivationCost(input.EffectId,6))
                throw new EngineException("NATIVE_SHIP_MJD_BINDING","Native source graph, ability and microjump inputs differ.");
            var evaluator=new DogmaEvaluator(binding.Snapshot.Graph);
            foreach(var attribute in Attributes(group,capital))evaluator.Evaluate(item.Id,attribute);
            var expected=evaluator.Traces();
            if(!capital&&!group)expected=expected.Where(p=>Attributes(false).Any(attribute=>p.Key==item.Id+"/"+attribute)).ToDictionary(p=>p.Key,p=>p.Value);
            if(!expected.Keys.Order(StringComparer.Ordinal).SequenceEqual(input.Inputs.Keys.Order(StringComparer.Ordinal))
                ||expected.Any(p=>!DogmaTraceComparison.Exact(p.Value,input.Inputs[p.Key])))
                throw new EngineException("NATIVE_SHIP_MJD_BINDING","Complete typed source trace receipt differs from its original graph.");
        }
    }
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator){
        foreach(var (id,input) in binding.ShipJumps){
            var capital=CapitalMicroJump.Type(input.TypeId);var group=input.Settings.Group is not null;
            foreach(var attribute in Attributes(group,capital))evaluator.Evaluate("module."+id,attribute);
            var live=Settings(id,evaluator.Traces(),group,capital);
            // Payment cost may change through the common native cost authority. Other live lifecycle changes need their own sampling contract.
            if(live with{CapacitorCostGJ=input.Settings.CapacitorCostGJ}!=input.Settings)
                throw new EngineException("NATIVE_SHIP_MJD_DYNAMIC_UNSUPPORTED","Live preparation, cooldown or signature input changed outside the admitted fixed-input experiment.");
        }
    }
    public static void Overlay(DogmaGraph graph,WorldState world,ShipState ship){
        if(ship.Destroyed)return;
        foreach(var jump in world.ShipJumps.Where(j=>j.SourceId==ship.Id&&j.Status=="preparing")){
            var id="shipMicrojump.signature."+jump.ActivationSequence;
            graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=new(){[973]=new(jump.Settings.SignatureBonusPercent,"native_ship_mjd_preparation_signature")}});
            graph.Modifiers.Add(EveStaticMicroJump.Signature(id,id,CapitalMicroJump.Field(jump.Settings)?12126:jump.Settings.Group is null?4921:6208));
        }
    }
}
