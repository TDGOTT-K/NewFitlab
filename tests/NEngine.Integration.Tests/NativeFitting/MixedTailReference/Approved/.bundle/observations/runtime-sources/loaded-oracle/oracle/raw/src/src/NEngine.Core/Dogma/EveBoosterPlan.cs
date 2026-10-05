using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveBoosterPlan
{
    public int SchemaVersion { get; init; } = 1;
    public int BuildNumber { get; init; }
    public string OmittedSkills { get; init; } = "untrained";
    public Dictionary<int,int> Skills { get; init; } = [];
    public List<EveFitImplant> Implants { get; init; } = [];
    public List<EveFitBooster> Boosters { get; init; } = [];
}
public sealed record EveBoosterPlanAnalysis(EveDataBinding Source,string PlanHash,List<EveBoosterProjection> Boosters,
    List<FitIssue> Issues,List<EveEffectStatus> Coverage,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string RuleVersion=>EveBoosterPlans.RuleVersion;
    public bool ProjectionComplete=>!Coverage.Any(c=>c.Status=="unsupported_static");
    public bool PilotPrerequisitesSatisfied=>ProjectionComplete&&Issues.Count==0;
    public string Scope=>"pilot_only_booster_source_parameters_no_ship_fitting_or_live_consumption_admission";
}
public sealed record EveBoosterPlanReceipt(EveDataBinding Source,string PlanHash,EveBoosterPlan Plan,ulong Seed,List<EveBoosterDose> Doses)
{
    public string RuleVersion { get; init; } = EveBoosterPlans.RuleVersion;
    public string RandomVersion { get; init; } = DeterministicRandom.Version;
}
public sealed record EveBoosterPlanRoll(EveBoosterPlanReceipt Receipt,EveBoosterPlanAnalysis Analysis);

/// <summary>Real pilot-only graph. No placeholder hull and no separate probability formula.</summary>
public sealed class EveBoosterPlans(SdeStore store)
{
    public const string RuleVersion="booster-pilot-plan-v2";
    EveDataBinding Binding=>new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion);
    public EveBoosterPlanAnalysis Analyze(EveBoosterPlan input,bool includeAffixSources=false){
        var plan=Wire.Clone(input);
        if(plan.SchemaVersion!=1||plan.BuildNumber!=store.Manifest.Source.BuildNumber||plan.OmittedSkills!="untrained"
            ||plan.Skills is null||plan.Implants is null||plan.Boosters is null||plan.Skills.Count>1000||plan.Implants.Count>32||plan.Boosters.Count>32
            ||plan.Skills.Values.Any(v=>v is <0 or >5)||plan.Implants.Any(i=>i is null)||plan.Boosters.Any(b=>b is null))
            throw new EngineException("BOOSTER_PLAN_INPUT","Pinned pilot plan, bounded instances and explicit omitted-skill policy required.");
        EveBoosters.ValidateInput(plan.Boosters);
        var ids=plan.Implants.Select(i=>i.Id).Concat(plan.Boosters.Select(b=>b.Id)).ToArray();
        if(ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)throw new EngineException("INSTANCE_ID","Repeated pilot instance.");
        foreach(var id in ids)FittingCompiler.CheckId(id);
        var graph=new DogmaGraph{Definitions=EveDogmaAttributes.Load(store)};
        // Null means an intentionally absent ship scope, not an unresolved hull.
        graph.Items.Add(new(){Id="pilot",OwnerId="pilot",ShipId=null!});
        var issues=new List<FitIssue>();var coverage=new List<EveEffectStatus>();
        var boosterNodes=new List<(EveFitBooster Input,DogmaItem Node,int Slot,Dictionary<int,int> Chances)>();
        var slots=new HashSet<int>();
        foreach(var implant in plan.Implants){var node=Add("implant."+implant.Id,implant.TypeId);var slot=EveImplants.Slot(graph,node);
            if(!slots.Add(slot))issues.Add(new("IMPLANT_SLOT_OCCUPIED","Repeated implant slot.",implant.Id));}
        slots.Clear();
        foreach(var booster in plan.Boosters){
            var node=Add("booster."+booster.Id,booster.TypeId);var slot=EveBoosters.Slot(graph,node);var chances=new Dictionary<int,int>();
            foreach(var e in SdeCompiler.Array(store.Read("typeDogma",node.TypeId),"dogmaEffects")){
                var id=SdeCompiler.Integer(e,"effectID");if(EveBoosters.ChanceAttribute(store.Read("dogmaEffects",id)) is int chance)chances.Add(id,chance);
            }
            EveBoosters.ValidateSelection(booster,plan.Boosters.IndexOf(booster),chances);
            if(!slots.Add(slot))issues.Add(new("BOOSTER_SLOT_OCCUPIED","Repeated booster slot.",booster.Id));
            boosterNodes.Add((booster,node,slot,chances));
        }
        var pending=new Queue<int>(plan.Skills.Keys.Concat(graph.Items.SelectMany(i=>i.RequiredSkills.Keys)));var seen=new HashSet<int>();
        while(pending.TryDequeue(out var id)){
            if(!seen.Add(id))continue;if(seen.Count>1000)throw new EngineException("EVE_SKILL_GRAPH","Skill dependency budget exceeded.");
            var node=Add("skill."+id,id);if(node.CategoryId!=16)throw new EngineException("EVE_SKILL_CATEGORY",id.ToString());
            node.Attributes[280]=new(plan.Skills.GetValueOrDefault(id),plan.Skills.ContainsKey(id)?"pilot_skill_level":"omitted_skill_policy_untrained");
            foreach(var required in node.RequiredSkills.Keys)pending.Enqueue(required);
        }
        foreach(var node in graph.Items.Where(n=>n.TypeId!=0)){
            if(node.CategoryId!=16||plan.Skills.GetValueOrDefault(node.TypeId)>0)
                foreach(var (skill,level) in node.RequiredSkills)if(plan.Skills.GetValueOrDefault(skill)<level)issues.Add(new("SKILL_REQUIRED",$"{node.Id} requires {skill} level {level}.",node.Id));
            foreach(var reference in SdeCompiler.Array(store.Read("typeDogma",node.TypeId),"dogmaEffects")){
                var id=SdeCompiler.Integer(reference,"effectID");var effect=store.Read("dogmaEffects",id);var name=effect.GetProperty("name").GetString()!;
                void Status(string status,string? reason=null)=>coverage.Add(new(node.Id,id,name,status,reason));
                if(id==132&&node.CategoryId==16){Status("external_skill_state");continue;}
                if(node.CategoryId==20&&node.Id.StartsWith("implant.",StringComparison.Ordinal)&&(id is 1244 or 1262)
                    &&EveImplants.NonCombatEffect(effect) is {} noncombat){
                    Status(noncombat.Status,noncombat.Reason);continue;
                }
                try{
                    if(SdeCompiler.Integer(effect,"effectCategoryID")!=0)throw new EngineException("BOOSTER_PLAN_EFFECT_CATEGORY","Only passive pilot projection is supported.");
                    var modifiers=SdeCompiler.Array(effect,"modifierInfo").ToArray();
                    if(modifiers.Length==0){
                        if(PilotOnlyNoTargets(node,id,name)){Status("resolved_no_targets","Known module/ammunition/drone-only skill adapter has no targets in a pilot-only plan.");continue;}
                        throw new EngineException("BOOSTER_PLAN_IMPERATIVE_EFFECT","Effect lacks a declarative pilot projection.");
                    }
                    var additions=new List<DogmaModifier>();
                    for(var i=0;i<modifiers.Length;i++){
                        var m=modifiers[i];var op=DogmaDeclarativeModifiers.Operation(m);var domain=m.GetProperty("domain").GetString()!;var function=m.GetProperty("func").GetString()!;
                        // This context explicitly owns neither a hull nor a structure.
                        // Still use the selector to validate function/filter semantics.
                        if(domain=="structureID")domain="shipID";
                        var targets=DogmaScope.Select(graph.Items,node,domain,function,m.TryGetProperty("groupID",out var group)?group.GetInt32():null,m.TryGetProperty("skillTypeID",out var skill)?skill.GetInt32():null);
                        foreach(var target in targets)additions.Add(DogmaDeclarativeModifiers.Bind(node,id,i,m,target,op,false));
                    }
                    var booster=boosterNodes.FirstOrDefault(b=>b.Node.Id==node.Id);
                    var selected=booster.Node is null||!booster.Chances.ContainsKey(id)||booster.Input.EnabledSideEffects.Contains(id);
                    if(selected){graph.Modifiers.AddRange(additions);Status(additions.Count==0?"resolved_no_targets":"applied_static");}
                    else Status("inactive_side_effect");
                }catch(EngineException e){Status("unsupported_static",e.Code);}
            }
        }
        if(coverage.Any(c=>c.Status=="unsupported_static"))return new(Binding,Wire.Hash(plan),[],issues,coverage,new Dictionary<string,DogmaTrace>());
        var evaluator=new DogmaEvaluator(graph);var projections=boosterNodes.Select(b=>EveBoosters.Project(evaluator,b.Node,b.Input,b.Slot,b.Chances)).ToList();
        var traces=new Dictionary<string,DogmaTrace>();
        void Trace(DogmaTrace t){if(!traces.TryAdd(t.Key,t))return;foreach(var dep in t.Dependencies){var slash=dep.LastIndexOf('/');Trace(evaluator.Evaluate(dep[..slash],int.Parse(dep[(slash+1)..])));}}
        // Expose existing pilot-equipment nodes, including implant-only plans.
        // This is query enumeration; the graph, modifiers and evaluator are unchanged.
        foreach(var node in graph.Items.Where(n=>n.Id.StartsWith("implant.",StringComparison.Ordinal)||n.Id.StartsWith("booster.",StringComparison.Ordinal)))
            foreach(var attr in node.Attributes.Keys)Trace(evaluator.Evaluate(node.Id,attr));
        if(includeAffixSources){
            foreach(var node in graph.Items.Where(n=>n.Id.StartsWith("implant.",StringComparison.Ordinal)||n.Id.StartsWith("booster.",StringComparison.Ordinal)))
                foreach(var effect in SdeCompiler.Array(store.Read("typeDogma",node.TypeId),"dogmaEffects"))
                    foreach(var modifier in SdeCompiler.Array(store.Read("dogmaEffects",SdeCompiler.Integer(effect,"effectID")),"modifierInfo"))
                        if(modifier.TryGetProperty("modifyingAttributeID",out var attr)){
                            try{Trace(evaluator.Evaluate(node.Id,attr.GetInt32()));}
                            catch(EngineException){/* The summary emits SOURCE_ATTRIBUTE_UNAVAILABLE for missing source traces. */}
                        }
        }
        return new(Binding,Wire.Hash(plan),projections,issues,coverage,traces);
        DogmaItem Add(string id,int typeId){
            var type=store.Read("types",typeId);var group=SdeCompiler.Integer(type,"groupID");var values=store.ExplicitAttributes(typeId);var required=EveRequiredSkills.Read(values,typeId);
            var node=new DogmaItem{Id=id,TypeId=typeId,GroupId=group,CategoryId=SdeCompiler.Integer(store.Read("groups",group),"categoryID"),OwnerId="pilot",ShipId=null!,LocationId="pilot",RequiredSkills=required,
                Attributes=values.ToDictionary(p=>p.Key,p=>new DogmaValue(p.Value,$"typeDogma:{typeId}:{p.Key}"))};graph.Items.Add(node);return node;
        }
    }
    public EveBoosterPlanRoll Roll(EveBoosterPlan plan,ulong seed){
        var frozen=Wire.Clone(plan);
        var analysis=Analyze(frozen);
        if(frozen.Boosters.Count==0||frozen.Boosters.Any(b=>b.EnabledSideEffects.Count!=0))throw new EngineException("BOOSTER_CONSUMPTION_INPUT","Unselected nonempty booster roster required.");
        if(!analysis.ProjectionComplete)throw new EngineException("BOOSTER_ROLL_COVERAGE","Complete pilot probability projection required.");
        return new(new(Binding,analysis.PlanHash,frozen,seed,EveBoosterConsumptionLab.RollDoses(analysis.Boosters,seed)),analysis);
    }
    public EveBoosterPlanRoll Verify(EveBoosterPlanReceipt receipt){
        if(receipt.Source!=Binding||receipt.RuleVersion!=RuleVersion||receipt.RandomVersion!=DeterministicRandom.Version)throw new EngineException("BOOSTER_PLAN_SOURCE","Receipt source or rule mismatch.");
        var expected=Roll(receipt.Plan,receipt.Seed);
        if(Wire.Hash(receipt)!=Wire.Hash(expected.Receipt))throw new EngineException("BOOSTER_CONSUMPTION_RECEIPT","Plan, seed or outcomes differ from replay.");
        return expected;
    }
    static bool PilotOnlyNoTargets(DogmaItem node,int effect,string name){
        if(node.CategoryId!=16)return false;
        return effect switch{
            660 or 661 or 662 or 668=>node.TypeId is 3320 or 3321 or 3322 or 3324 or 3325 or 3326 or 25719
                &&name==(effect switch{660=>"missileEMDmgBonus",661=>"missileExplosiveDmgBonus",662=>"missileThermalDmgBonus",_=>"missileKineticDmgBonus2"}),
            1730=>node.TypeId is 3441 or 12484 or 12485 or 12486 or 12487 or 23594 or 24241 or 33699 or 60515&&name=="droneDmgBonus",
            848=>node.TypeId==11579&&name=="cloakingTargetingDelayBonusPostPercentCloakingTargetingDelayBonusForShipModulesRequiringCloaking",
            1851=>node.TypeId is 20209 or 20210 or 20211 or 20212 or 20213 or 25718&&name=="selfRof",_=>false};
    }
}
