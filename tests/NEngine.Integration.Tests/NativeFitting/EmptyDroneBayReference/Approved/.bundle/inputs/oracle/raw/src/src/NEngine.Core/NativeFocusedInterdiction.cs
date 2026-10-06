using NEngine.Core.Dogma;

namespace NEngine.Core;

// The target packet is atomic: ordinary scramble rules plus the extra HIC gate/selector rules.
public sealed record FocusedInterdictionPayload(int EffectId,int GateStrength,double VelocityMultiplier,int ModuleBlockStrength);
public static class NativeFocusedInterdiction
{
    public const string Policy="focused-hic-fixed-script-paid-source-experiment-v1";
    public static bool Manages(NativeMotionBinding b,string id)=>b.FocusedInterdiction.ContainsKey(id);
    public static void ValidatePayload(EffectPayload p){
        if(p.FocusedInterdiction is not {} f)return;
        if(p.Channel!=EffectChannel.WarpScrambleStatus||f.EffectId is not (6848 or 6849)||f.GateStrength is <1 or >1000000000
            ||f.VelocityMultiplier!=1||f.ModuleBlockStrength is <1 or >1000000000||p.IntrinsicSourceRestriction
            ||(f.EffectId==6848?p.Scrambler!=WarpScrambler.Payload(f.ModuleBlockStrength,1):p.Scrambler is not null))
            throw new EngineException("HIC_TARGET_PAYLOAD","Complete focused warp/gate/velocity/selector bundle required.");
    }
    public static string? TargetFailure(WorldState w,ShipState target,EffectPayload p){
        if(p.FocusedInterdiction is not {} f)return null;
        if(target.Fighter is not null||target.Drone is not null||!w.FittingGraphs.TryGetValue(target.Id,out var binding))return "HIC_ORDINARY_NATIVE_RECEIVER_REQUIRED";
        if(!binding.Snapshot.Graph.Definitions.TryGetValue(1973,out var gate)||gate.UnitId is not null||gate.Name!="gateScrambleStatus"
            ||!binding.Snapshot.Graph.Definitions.TryGetValue(1470,out var velocity)||velocity.UnitId!=104||velocity.Name!="maxVelocityMultiplier")return "HIC_TARGET_ATTRIBUTES_REQUIRED";
        if(target.EffectImmunities.Contains(EffectChannel.WarpScrambleStatus)||target.EffectResistances.GetValueOrDefault(EffectChannel.WarpScrambleStatus)!=0)
            return "HIC_IMMUNE_RECEIVER_UNVERIFIED";
        if(f.EffectId==6849&&target.Abilities.Any(a=>a.ShipJump is not null))return "HIC_DISRUPT_IMPLICIT_MJD_RULE_UNVERIFIED";
        return f.EffectId==6848?ModuleActivationBlocks.ReceiverFailure(w,target):null;
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects){
        foreach(var e in effects.Where(e=>e.FocusedInterdiction is not null)){
            var f=e.FocusedInterdiction!;var id="external."+e.Id+".focused";
            graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=new(){[1974]=new(f.GateStrength,"runtime_focused_gate_strength"),[1470]=new(f.VelocityMultiplier,"runtime_focused_velocity_reset")}});
            graph.Modifiers.Add(new(id+".gate",id,1974,"ship",1973,2,false,0,"default"));
            // Scrambling already supplies this same reset through the ordinary atomic sub-bundle.
            if(e.Scrambler is null)graph.Modifiers.Add(new(id+".velocity",id,1470,"ship",1470,7,false,0,"default"));
        }
    }
    public static void Evaluate(NativeMotionBinding b,DogmaEvaluator evaluator){
        foreach(var id in b.FocusedInterdiction.Keys){
            foreach(var attribute in new[]{73,103,105,1350,1470,1974,554,854,6})evaluator.Evaluate("module."+id,attribute);
            evaluator.Evaluate("charge."+id,1319);
        }
        if(b.Snapshot.Graph.Definitions.ContainsKey(1973))evaluator.Evaluate("ship",1973);
    }
    public static NativeEffectOutput Read(NativeMotionBinding b,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(!b.FocusedInterdiction.TryGetValue(ability.Id,out var input))throw new EngineException("HIC_NATIVE_BINDING","Missing focused source registry.");
        var effectId=ability.Effects.Single(p=>p.FocusedInterdiction is not null).FocusedInterdiction!.EffectId;
        double R(int attribute,int? unit){if(!traces.TryGetValue("module."+ability.Id+"/"+attribute,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("HIC_NATIVE_BINDING","Missing focused source attribute.");return t.Value;}
        var duration=R(73,101);var range=R(103,1);
        if(duration is <1 or >3600000||range is <=0 or >1e9||R(554,124)!=0||R(854,137)!=1
            ||!traces.TryGetValue("charge."+ability.Id+"/1319",out var hidden)||hidden.Value!=0||hidden.UnitId is not null)
            throw new EngineException("HIC_NATIVE_BINDING","Focused source lifetime, self rules or hidden discharge differs.");
        var cycle=checked((long)Math.Round(duration*1000));var block=WarpDisruption.Strength(R(1350,null));
        var focused=new FocusedInterdictionPayload(effectId,WarpDisruption.Strength(R(1974,null)),R(1470,104),block);
        var target=new EffectPayload("focused",EffectChannel.WarpScrambleStatus,cycle,1,0,null,true){WarpStrength=WarpDisruption.Strength(R(105,null)),FocusedInterdiction=focused,
            Scrambler=effectId==6848?WarpScrambler.Payload(block,focused.VelocityMultiplier):null};
        ValidatePayload(target);WarpDisruption.ValidatePayload(target);
        return new(cycle,range,[target,new("source",EffectChannel.RemoteRepairInhibit,cycle,1,0,null,false,"paid_cycle"){IntrinsicSourceRestriction=true}]);
    }
    public static void Validate(NativeMotionBinding b,ShipState ship){
        var fitted=b.Snapshot.Graph.Items.Where(m=>m.Online&&m.CategoryId==7&&m.GroupId==899
            &&b.Snapshot.Graph.Items.Any(c=>c.CategoryId==8&&c.GroupId==908&&c.OtherId==m.Id)).Select(m=>m.Id).Order(StringComparer.Ordinal);
        if(b.FocusedInterdiction is null||!fitted.SequenceEqual(b.FocusedInterdiction.Keys.Select(id=>"module."+id).Order(StringComparer.Ordinal)))
            throw new EngineException("HIC_NATIVE_BINDING","Every fitted focused source requires its complete registry; omission cannot downgrade it to ordinary tackle.");
        var ids=ship.Abilities.Where(a=>a.Effects.Any(e=>e.FocusedInterdiction is not null)).Select(a=>a.Id).Order(StringComparer.Ordinal);
        if(!ids.SequenceEqual(b.FocusedInterdiction.Keys.Order(StringComparer.Ordinal)))throw new EngineException("HIC_NATIVE_BINDING","Focused registry must cover exactly the source abilities.");
        var evaluator=new DogmaEvaluator(b.Snapshot.Graph);Evaluate(b,evaluator);var traces=evaluator.Traces();
        foreach(var (id,input) in b.FocusedInterdiction)ValidateSource(b,ship,id,input,traces);
    }
    internal static void ValidateSource(NativeMotionBinding b,ShipState ship,string id,EveFocusedInterdictionInput input,IReadOnlyDictionary<string,DogmaTrace> traces){
            var a=ship.Abilities.Single(a=>a.Id==id);var module=b.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+id);var charge=b.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="charge."+id);
            if(module is null||module.GroupId!=899||module.TypeId!=input.ModuleTypeId||charge?.TypeId!=input.ScriptTypeId||id!=input.ModuleId
                ||input.TargetEffectId!=(input.ScriptTypeId==45010?6848:6849)||input.Source!=b.Snapshot.Source
                ||Wire.Hash(input.Inactive.Graph)!=Wire.Hash(b.Snapshot.Graph)||input.Payment.Policy!=EveFocusedInterdictionInputs.PaymentPolicy
                ||input.Payment.TotalCostGJ!=ScriptNumber.Known(a.CapacitorCost)||input.Payment.HiddenScriptCost!=0
                ||b.ActivationCosts.GetValueOrDefault(id)!=new NativeActivationCost(input.TargetEffectId,6)
                ||a.Mechanism!="effect"||a.AmmoPerActivation!=0||a.Effects.SingleOrDefault(p=>p.FocusedInterdiction is not null)?.FocusedInterdiction?.EffectId!=input.TargetEffectId)
                throw new EngineException("HIC_NATIVE_BINDING","Focused source graph, script and explicit payment registry differ.");
            EveFocusedInterdiction.ValidateTarget(input.ScriptEffect,input.TargetEffectId);
            EveInterdictionEmitter.Validate(b.Snapshot.Graph,module!,input.ModuleEffect,true);
            input.Inactive.EvaluateBase(input.Source);input.Active.EvaluateBase(input.Source);
            if(input.Inactive.FitHash!=Wire.Hash(input.Request)||input.Payment.ModuleCostGJ!=a.CapacitorCost
                ||!input.BlockedModuleSkillIds.SequenceEqual(input.TargetEffectId==6848?new[]{3454,4385}:Array.Empty<int>())
                ||!input.StoppedEffectIds.SequenceEqual(input.TargetEffectId==6848?new[]{6441,6442,4921,6208}:Array.Empty<int>())
                ||input.MicroJumpInterruption!=(input.TargetEffectId==6848?ScriptSupport.supported:ScriptSupport.unknown)
                ||input.MicroJumpReason!=(input.TargetEffectId==6848?null:"HIC_DISRUPT_IMPLICIT_MJD_RULE_UNVERIFIED"))
                throw new EngineException("HIC_NATIVE_BINDING","Source description or payment differs from fitted inputs.");
            var output=Read(b,a,traces);
            var packet=output.Effects[0];var focused=packet.FocusedInterdiction!;
            if(input.Parameters!=new FocusedInterdictionParameters(output.CycleUs,output.Range,packet.WarpStrength!.Value,focused.ModuleBlockStrength,focused.VelocityMultiplier,focused.GateStrength,0,true))
                throw new EngineException("HIC_NATIVE_BINDING","Composite parameters differ from fitted inputs.");
            if(a.CycleUs!=output.CycleUs||a.Range!=output.Range||Wire.Hash(a.Effects)!=Wire.Hash(output.Effects))throw new EngineException("HIC_NATIVE_BINDING","Incomplete or modified focused runtime packet.");
    }
}
