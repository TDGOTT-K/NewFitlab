using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeMutadaptiveRepairBinding(double BonusPerCycle,double MaximumBonus);
public sealed record MutadaptiveRepairProgress
{
    public long Generation {get;set;}
    public string? TargetId {get;set;}
    public long CompletedCycles {get;set;}
    public long? LastCompletedAtUs {get;set;}
}
public sealed record MutadaptiveRepairPayment(long Generation,string TargetId,long PriorCompletedCycles,long ActivationSequence)
{
    public string RuleVersion=>NativeMutadaptiveRepair.Policy;
}
public sealed record MutadaptiveRepairTransition(string ShipId,string AbilityId,string Kind,string TargetId,long Generation,
    long PriorCompletedCycles,long TimeUs,long Sequence,long ActivationSequence,bool Awarded=false,string? Reason=null);
internal sealed record MutadaptivePaidContext(string ShipId,string AbilityId,MutadaptiveRepairPayment Payment);

public static class NativeMutadaptiveRepair
{
    public const string Policy="remote_mutadaptive_completed_cycle_experiment_v1";
    public static bool Is(AbilityState ability)=>ability.MutadaptiveRepair is not null;
    public static NativeMutadaptiveRepairBinding Compile(DogmaGraph graph,string id)
    {
        var module=graph.Items.SingleOrDefault(i=>i.Id=="module."+id);
        if(module is null||module.CategoryId!=7||module.GroupId!=2018||!module.Online)
            throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","An online source-bound mutadaptive repair module is required.");
        var evaluator=new DogmaEvaluator(graph);
        double Read(int attribute,int unit)
        {
            if(!module.Attributes.ContainsKey(attribute))throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","Explicit native spool attributes are required.");
            var trace=evaluator.Evaluate(module.Id,attribute);
            if(trace.UnitId!=unit||!double.IsFinite(trace.Value)||trace.Value<0)
                throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","Valid native spool units and values are required.");
            return trace.Value;
        }
        var step=Read(2796,127);var maximum=Read(2797,127);
        if(step<=0||maximum<=0||step>100||maximum>100||maximum/step>1000||Read(2044,1)!=0)
            throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","Positive bounded ramp ratios and zero native falloff are required.");
        return new(step,maximum);
    }
    public static double Multiplier(NativeMutadaptiveRepairBinding binding,long cycles)
    {
        if(cycles<0||cycles>50000)throw new EngineException("NATIVE_MUTADAPTIVE_PROGRESS","Bounded completed-cycle progress is required.");
        decimal Exact(double value)=>decimal.Parse(value.ToString("R",System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture);
        return (double)(1+Math.Min(Exact(binding.MaximumBonus),cycles*Exact(binding.BonusPerCycle)));
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        var runtimeIds=ship.Abilities.Select(a=>a.Id).ToHashSet(StringComparer.Ordinal);
        var expected=binding.Snapshot.Graph.Items.Where(i=>i.CategoryId==7&&i.GroupId==2018
            &&i.Id.StartsWith("module.",StringComparison.Ordinal)&&(i.Online||runtimeIds.Contains(i.Id[7..])))
            .Select(i=>i.Id[7..]).Order(StringComparer.Ordinal).ToArray();
        if(binding.MutadaptiveRepairs is null||!expected.SequenceEqual(binding.MutadaptiveRepairs.Keys.Order(StringComparer.Ordinal))
            ||!expected.SequenceEqual(binding.ActivationCosts.Where(p=>p.Value.EffectId==7166).Select(p=>p.Key).Order(StringComparer.Ordinal))
            ||!expected.SequenceEqual(ship.Abilities.Where(Is).Select(a=>a.Id).Order(StringComparer.Ordinal))
            ||(expected.Length==0?binding.MutadaptiveRepairPolicy is not null:binding.MutadaptiveRepairPolicy!=Policy))
            throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","The policy, native sources and runtime abilities must cover exactly the mutadaptive modules.");
        foreach(var (id,input) in binding.MutadaptiveRepairs)
        {
            var ability=ship.Abilities.Single(a=>a.Id==id);
            if(input is null||input!=ability.MutadaptiveRepair||input!=Compile(binding.Snapshot.Graph,id)
                ||binding.ActivationCosts[id]!=new NativeActivationCost(7166,6)||ability.MutadaptiveProgress is null
                ||ability.Mechanism!="repair"||ability.Repair is not {Layer:"armor",Targeting:"remote",Timing:"end",AmountSampling:"completion",FalloffMeters:0}
                ||ability.AncillaryRepair is not null||ability.SpoolSettings is not null||ability.AmmoPerActivation!=0||ability.ReloadSettings is not null)
                throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","Mutadaptive repair must retain its independent native completed-cycle lifecycle.");
        }
        if(ship.Abilities.Any(a=>!Is(a)&&a.MutadaptiveProgress is not null))
            throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","Completed-cycle progress belongs only to a mutadaptive source.");
    }
    public static void Overlay(WorldState world,DogmaGraph graph,ShipState ship)
    {
        foreach(var ability in ship.Abilities.Where(Is))
        {
            var paid=world.MutadaptivePaidContext;
            var cycles=paid is not null&&paid.ShipId==ship.Id&&paid.AbilityId==ability.Id
                ?paid.Payment.PriorCompletedCycles:ability.MutadaptiveProgress!.CompletedCycles;
            var id="runtime.mutadaptive."+ability.Id;
            graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=new(){
                [2797]=new(Multiplier(ability.MutadaptiveRepair!,cycles),"paid_mutadaptive_completed_cycles")}});
            graph.Modifiers.Add(new(id,id,2797,"module."+ability.Id,84,4,false,7166));
        }
    }
    public static void ValidateParameters(NativeMotionBinding binding,ShipState ship,DogmaEvaluator evaluator)
    {
        foreach(var ability in ship.Abilities.Where(Is))
        {
            var input=binding.MutadaptiveRepairs[ability.Id];var module="module."+ability.Id;
            if(evaluator.Evaluate(module,2796).Value!=input.BonusPerCycle||evaluator.Evaluate(module,2797).Value!=input.MaximumBonus
                ||evaluator.Evaluate(module,2044).Value!=0)
                throw new EngineException("NATIVE_MUTADAPTIVE_TRANSITION","Dynamic ramp parameters require a separate accumulated-progress policy.");
        }
    }
    private static void Add(WorldState world,MutadaptiveRepairTransition entry)
    {
        if(world.MutadaptiveRepairHistory.Count>=100000)throw new EngineException("NATIVE_MUTADAPTIVE_BUDGET","Completed-cycle history budget reached.");
        world.MutadaptiveRepairHistory.Add(entry);
    }
    public static MutadaptiveRepairPayment? Paid(WorldState world,ShipState ship,AbilityState ability,string target,long activation)
    {
        if(!Is(ability))return null;
        var state=ability.MutadaptiveProgress!;
        if(state.TargetId is not null&&state.TargetId!=target)
            throw new EngineException("NATIVE_MUTADAPTIVE_PROGRESS","A target change must reset its previous chain before payment.");
        state.TargetId=target;
        var payment=new MutadaptiveRepairPayment(state.Generation,target,state.CompletedCycles,activation);
        Add(world,new(ship.Id,ability.Id,"paid",target,state.Generation,state.CompletedCycles,world.TimeUs,activation,activation));
        return payment;
    }
    public static MutadaptiveRepairProgress? Reset(AbilityState ability)
    {
        if(!Is(ability)||ability.MutadaptiveProgress!.TargetId is null)return null;
        var prior=ability.MutadaptiveProgress with{};
        ability.MutadaptiveProgress.Generation=checked(prior.Generation+1);
        ability.MutadaptiveProgress.TargetId=null;ability.MutadaptiveProgress.CompletedCycles=0;ability.MutadaptiveProgress.LastCompletedAtUs=null;
        return prior;
    }
    public static void RecordReset(WorldState world,ShipState ship,AbilityState ability,MutadaptiveRepairProgress prior,string reason)=>
        Add(world,new(ship.Id,ability.Id,"reset",prior.TargetId!,ability.MutadaptiveProgress!.Generation,
            prior.CompletedCycles,world.TimeUs,world.EventSequence,0,Reason:reason));
    public static void Resolved(WorldState world,RepairOutcome outcome)
    {
        if(outcome.MutadaptivePayment is not {} payment)return;
        var ship=world.Ships.Single(s=>s.Id==outcome.SourceId);var ability=ship.Abilities.Single(a=>a.Id==outcome.AbilityId);
        var state=ability.MutadaptiveProgress!;
        var awarded=outcome.Status=="applied"&&state.Generation==payment.Generation&&state.TargetId==payment.TargetId
            &&ability.Active&&ability.TargetId==payment.TargetId;
        Add(world,new(ship.Id,ability.Id,outcome.Status,payment.TargetId,payment.Generation,payment.PriorCompletedCycles,
            world.TimeUs,world.EventSequence,payment.ActivationSequence,awarded,outcome.Reason));
        if(awarded){state.CompletedCycles=checked(state.CompletedCycles+1);state.LastCompletedAtUs=world.TimeUs;}
    }
    public static WorldState PaidContext(WorldState world,string ship,string ability,long activation)
    {
        if(!Is(world.Ships.Single(s=>s.Id==ship).Abilities.Single(a=>a.Id==ability)))return world;
        var repair=world.Repairs.SingleOrDefault(r=>r.SourceId==ship&&r.AbilityId==ability&&r.CauseId==activation.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var payment=repair?.MutadaptivePayment??throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","An immutable paid mutadaptive sample is required.");
        return world with{MutadaptivePaidContext=new(ship,ability,payment)};
    }
    public static void ValidateHistory(WorldState world)
    {
        if(world.MutadaptiveRepairHistory is null||world.MutadaptiveRepairHistory.Count>100000||world.MutadaptiveRepairHistory.Any(e=>e is null)
            ||world.MutadaptiveRepairHistory.Select(e=>e.Sequence).Distinct().Count()!=world.MutadaptiveRepairHistory.Count)
            throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Invalid completed-cycle history.");
        foreach(var repair in world.Repairs)
        {
            var ability=world.Ships.FirstOrDefault(s=>s.Id==repair.SourceId)?.Abilities.FirstOrDefault(a=>a.Id==repair.AbilityId);
            if(ability is null||!Is(ability))
            {
                if(repair.MutadaptivePayment is not null)throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Paid progress belongs only to an admitted source.");
                continue;
            }
            if(repair.MutadaptivePayment is not {} payment||payment.Generation<0||payment.PriorCompletedCycles<0||payment.PriorCompletedCycles>50000
                ||payment.TargetId!=repair.TargetId||payment.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)!=repair.CauseId)
                throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Invalid immutable paid completed-cycle sample.");
        }
        var remaining=world.MutadaptiveRepairHistory.ToList();
        foreach(var ship in world.Ships)foreach(var ability in ship.Abilities)
        {
            if(!Is(ability))
            {
                if(ability.MutadaptiveProgress is not null)throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Unexpected completed-cycle progress.");
                continue;
            }
            long generation=0,cycles=0,sequence=0,time=0;string? target=null;long? lastCompleted=null;
            var paid=new HashSet<long>();var resolved=new HashSet<long>();
            var repairs=world.Repairs.Where(r=>r.SourceId==ship.Id&&r.AbilityId==ability.Id).ToArray();
            foreach(var entry in world.MutadaptiveRepairHistory.Where(e=>e.ShipId==ship.Id&&e.AbilityId==ability.Id))
            {
                remaining.Remove(entry);
                if(entry.Sequence<=sequence||entry.Sequence>world.EventSequence||entry.TimeUs<time||entry.TimeUs>world.TimeUs
                    ||!world.Ships.Any(s=>s.Id==entry.TargetId))throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Invalid completed-cycle clock or target.");
                if(entry.Kind=="reset")
                {
                    if(target is null||entry.TargetId!=target||entry.Generation!=generation+1||entry.PriorCompletedCycles!=cycles
                        ||entry.ActivationSequence!=0||entry.Awarded||string.IsNullOrWhiteSpace(entry.Reason)||entry.Reason.Length>128)
                        throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Invalid target-chain reset.");
                    generation++;cycles=0;target=null;lastCompleted=null;
                }
                else
                {
                    var repair=repairs.SingleOrDefault(r=>r.CauseId==entry.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if(repair?.MutadaptivePayment is not {} payment||payment.Generation!=entry.Generation
                        ||payment.PriorCompletedCycles!=entry.PriorCompletedCycles||payment.TargetId!=entry.TargetId)
                        throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Progress history differs from the paid repair.");
                    if(entry.Kind=="paid")
                    {
                        if(!paid.Add(entry.ActivationSequence)||entry.Sequence!=entry.ActivationSequence||entry.TimeUs!=repair.StartedAtUs
                            ||entry.Generation!=generation||entry.PriorCompletedCycles!=cycles||target is not null&&target!=entry.TargetId
                            ||entry.Awarded||entry.Reason is not null)
                            throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Invalid paid target-chain sample.");
                        target=entry.TargetId;
                    }
                    else if(entry.Kind is "applied" or "cancelled")
                    {
                        var awarded=entry.Kind=="applied"&&generation==payment.Generation&&target==payment.TargetId;
                        if(!paid.Contains(entry.ActivationSequence)||!resolved.Add(entry.ActivationSequence)||repair.Status!=entry.Kind
                            ||repair.ResolvedAtUs!=entry.TimeUs||entry.Reason!=repair.Reason||entry.Awarded!=awarded)
                            throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Invalid completed or cancelled target-chain sample.");
                        if(awarded){cycles++;lastCompleted=entry.TimeUs;}
                    }
                    else throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Unknown completed-cycle transition.");
                }
                time=entry.TimeUs;sequence=entry.Sequence;
            }
            var state=ability.MutadaptiveProgress;
            if(state is null||state.Generation!=generation||state.TargetId!=target||state.CompletedCycles!=cycles||state.LastCompletedAtUs!=lastCompleted
                ||ability.Activations!=paid.Count||repairs.Length!=paid.Count||repairs.Count(r=>r.Status!="pending")!=resolved.Count
                ||target is not null&&(!ability.Active||ability.TargetId!=target))
                throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","Saved progress differs from the completed-cycle history.");
        }
        if(remaining.Count!=0)throw new EngineException("CHECKPOINT_MUTADAPTIVE_REPAIR","History belongs to an unregistered repair source.");
    }
}
