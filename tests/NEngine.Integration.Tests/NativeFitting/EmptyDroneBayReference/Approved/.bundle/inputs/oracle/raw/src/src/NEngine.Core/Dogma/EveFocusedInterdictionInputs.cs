using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record FocusedInterdictionParameters(long CycleUs,double RangeMeters,int WarpStrength,
    int ModuleBlockStrength,double TargetVelocityMultiplier,int GateStrength,double SignatureBonusPercent,bool DisallowRemoteAssistance);
public sealed record FocusedInterdictionPayment(string Policy,double ModuleCostGJ,double HiddenScriptCost,
    ScriptNumber TotalCostGJ,string Scope);
public sealed record EveFocusedInterdictionInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,int ModuleTypeId,
    int ScriptTypeId,int TargetEffectId,FocusedInterdictionParameters Parameters,FocusedInterdictionPayment Payment,
    IReadOnlyList<int> BlockedModuleSkillIds,IReadOnlyList<int> StoppedEffectIds,ScriptSupport MicroJumpInterruption,
    string? MicroJumpReason,JsonElement ModuleEffect,JsonElement ScriptEffect,IReadOnlyDictionary<string,DogmaTrace> Inputs,
    EveFittingGraphSnapshot Inactive,EveFittingGraphSnapshot Active)
{
    public string RuleVersion=>EveFocusedInterdictionInputs.RuleVersion;
    public bool NativeBattleSupported=>Payment.Policy==EveFocusedInterdictionInputs.PaymentPolicy;
    public string? NativeBattlePolicy=>NativeBattleSupported?NativeFocusedInterdiction.Policy:null;
    public string NativeBattleScope=>"fixed_script_ordinary_native_receivers_explicit_payment_experiment_not_full_hic_certification";
}

/// <summary>Source-bound inputs. A supported source still requires explicit participant policy and receiver admission.</summary>
public static class EveFocusedInterdictionInputs
{
    public const string RuleVersion="focused-hic-composite-input-v2";
    public const string PaymentPolicy="focused-hic-module-cost-zero-hidden-script-experiment-v1";
    public static EveFocusedInterdictionInput Compile(SdeStore store,EveFitRequest request,string moduleId,string? paymentPolicy=null){
        if(paymentPolicy is not null&&paymentPolicy!=PaymentPolicy)
            throw new EngineException("HIC_PAYMENT_POLICY","Unknown focused HIC payment policy.");
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not {Online:true,Active:false,Overheated:false,Mutation:null,ChargeTypeId:29003 or 45010})
            throw new EngineException("HIC_INPUT_SELECTION","Select one cold inactive online unmutated generator with a supported focused script.");
        if(store.Manifest.Source.BuildNumber!=3503375)throw new EngineException("HIC_INPUT_SOURCE","Pinned source build required.");
        var item=selected[0];var targetEffect=item.ChargeTypeId==45010?6848:6849;
        var moduleEffect=store.Read("dogmaEffects",3380);var scriptEffect=store.Read("dogmaEffects",targetEffect);
        EveFocusedInterdiction.ValidateTarget(scriptEffect,targetEffect);
        var calculator=new EveFitting(store);
        EveCompiledFit State(EveFitRequest f){
            var analysis=calculator.Analyze(f);
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
                throw new EngineException("HIC_INPUT_FIT","Covered resource-valid fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
            return calculator.Compile(f);
        }
        var cold=State(fit);var hot=State(fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{Active=true}:i).ToList()});
        var inactive=cold.ExportGraph();var active=hot.ExportGraph();var evaluator=new DogmaEvaluator(inactive.Graph);
        var module=inactive.Graph.Items.Single(n=>n.Id=="module."+moduleId);var charge=inactive.Graph.Items.Single(n=>n.Id=="charge."+moduleId);
        EveFocusedInterdiction.ValidatePair(store,module,charge);
        EveInterdictionEmitter.Validate(inactive.Graph,module,moduleEffect,true);
        var inputs=new Dictionary<string,DogmaTrace>(StringComparer.Ordinal);
        double Read(DogmaItem node,int attribute,int? unit,bool requireExplicit=true){
            var t=evaluator.Evaluate(node.Id,attribute);inputs.Add(t.Key,t);
            if((requireExplicit&&!node.Attributes.ContainsKey(attribute))||t.UnitId!=unit||!double.IsFinite(t.Value))
                throw new EngineException("HIC_INPUT_ATTRIBUTE","Explicit finite source with expected unit required: "+t.Key);
            return t.Value;
        }
        var duration=Read(module,73,101);var range=Read(module,103,1);var strength=WarpDisruption.Strength(Read(module,105,null));
        var block=WarpDisruption.Strength(Read(module,1350,null));var velocity=Read(module,1470,104);
        // SDE declares gate strength as a default. Preserve that trace origin instead of fabricating an explicit type value.
        var gate=WarpDisruption.Strength(Read(module,1974,null,false));var signature=Read(module,554,124);var assistance=Read(module,854,137);
        var cost=Read(module,6,114);var hidden=Read(charge,1319,null);
        if(duration is <1 or >3600000||range is <=0 or >1e9||velocity!=1||signature!=0||assistance!=1||cost is <0 or >1e9||hidden!=0)
            throw new EngineException("HIC_INPUT_PARAMETERS","Bounded focused timing/range, explicit self restrictions and zero hidden script cost required.");
        var cycle=checked((long)Math.Round(duration*1000));
        if(Wire.Hash(inactive.Graph.Items)!=Wire.Hash(active.Graph.Items)
            ||Wire.Hash(inactive.Graph.Modifiers)!=Wire.Hash(active.Graph.Modifiers.Where(m=>m.SourceId!=module.Id||m.EffectId!=3380).ToList()))
            throw new EngineException("HIC_INPUT_GRAPH_PAIR","Activation changed unrelated native fitting inputs.");
        var stop=SdeCompiler.Array(scriptEffect,"modifierInfo").Where(m=>m.GetProperty("func").GetString()=="EffectStopper").Select(m=>SdeCompiler.Integer(m,"effectID")).ToArray();
        var skills=SdeCompiler.Array(scriptEffect,"modifierInfo").Where(m=>m.GetProperty("func").GetString()=="LocationRequiredSkillModifier").Select(m=>SdeCompiler.Integer(m,"skillTypeID")).ToArray();
        var payment=new FocusedInterdictionPayment(paymentPolicy??"unselected",cost,hidden,
            paymentPolicy is null?new(ScriptValueState.unknown,null,"HIC_PAYMENT_POLICY_REQUIRED"):ScriptNumber.Known(cost),
            "explicit_experiment_module_payment_zero_hidden_charge_not_official_server_activation_certification");
        return new(cold.Source,fit,moduleId,item.TypeId,item.ChargeTypeId!.Value,targetEffect,
            new(cycle,range,strength,block,velocity,gate,signature,true),payment,skills,stop,
            targetEffect==6848?ScriptSupport.supported:ScriptSupport.unknown,targetEffect==6848?null:"HIC_DISRUPT_IMPLICIT_MJD_RULE_UNVERIFIED",
            moduleEffect.Clone(),scriptEffect.Clone(),inputs,inactive,active);
    }
    public static void Verify(SdeStore store,EveFocusedInterdictionInput input){
        var policy=input.Payment.Policy=="unselected"?null:input.Payment.Policy;
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId,policy))!=Wire.Hash(input))
            throw new EngineException("HIC_INPUT_BINDING","Focused composite inputs differ from original fitting and source.");
    }
}
