using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeReactiveArmorBinding(DamageVector InitialResistances,double ShiftPerCyclePercent,long CycleUs,double CapacitorCostGJ);
public sealed record ReactiveArmorProgress
{
    public DamageVector Resistances {get;set;}=DamageVector.Zero;
}
public sealed record ReactiveArmorCycle(string ShipId,string AbilityId,long ActivationSequence,long StartedAtUs,long DueAtUs,
    long CycleUs,double CapacitorCostGJ,DamageVector Resistances)
{
    public string RuleVersion=>NativeReactiveArmor.Policy;
    public long StartSequence {get;set;}
    public long? EndSequence {get;set;}
    public DamageVector ArmorDamage {get;set;}=DamageVector.Zero;
    public long LastDamageSequence {get;set;}
    public string Status {get;set;}="pending";
    public long? EndedAtUs {get;set;}
    public string? Reason {get;set;}
}

/// <summary>Source-bound paid armor adaptation under an explicit, non-certified redistribution experiment.</summary>
public static class NativeReactiveArmor
{
    public const string Policy="armor_applied_equal_transfer_paid_cycle_experiment_v1";
    public static bool Is(AbilityState ability)=>ability.ReactiveArmor is not null;
    public static bool Manages(NativeMotionBinding native,string id)=>native.ReactiveArmor.ContainsKey(id);
    static double[] Values(DamageVector vector)=>[vector.Em,vector.Explosive,vector.Kinetic,vector.Thermal];
    static DamageVector Vector(IReadOnlyList<double> values)=>new(values[0],values[1],values[2],values[3]);
    static bool Near(double a,double b)=>Math.Abs(a-b)<=1e-12*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    static bool Same(DamageVector a,DamageVector b)=>Values(a).Zip(Values(b)).All(p=>Near(p.First,p.Second));
    static void Resistance(DamageVector? vector,double total,string code)
    {
        if(vector is null||Values(vector).Any(v=>!double.IsFinite(v)||v is <0 or >1)||!Near(vector.Total,total))
            throw new EngineException(code,"Four bounded resistances with the conserved source total are required.");
    }
    static double Read(DogmaTrace trace,int? unit,bool positive=false)
    {
        if(trace.UnitId!=unit||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)
            ||trace.Value<0||positive&&trace.Value==0)
            throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","An explicit finite native attribute with its retained unit is required: "+trace.Key);
        return trace.Value;
    }
    static long Cycle(double milliseconds)
    {
        if(milliseconds is <1 or >3600000)throw new EngineException("NATIVE_REACTIVE_ARMOR_CYCLE","A bounded positive native paid cycle is required.");
        return checked((long)Math.Round(milliseconds*1000));
    }
    static NativeReactiveArmorBinding Compile(DogmaGraph graph,string id)
    {
        var module=graph.Items.SingleOrDefault(i=>i.Id=="module."+id);
        if(module is null||module.CategoryId!=7||module.GroupId!=1150||module.TypeId is not (4403 or 88709)
            ||!module.Online||module.Overheated||module.OtherId is not null||!module.RequiredSkills.ContainsKey(3394)
            ||graph.Modifiers.Any(m=>m.SourceId==module.Id&&m.EffectId==EveReactiveArmor.EffectId))
            throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","An inactive cold reviewed reactive armor source is required.");
        if(new[]{267,268,269,270}.Any(a=>!graph.Definitions.TryGetValue(a,out var definition)||definition.Stackable))
            throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","The retained resonance definitions must use the reviewed damage-control penalty group.");
        var evaluator=new DogmaEvaluator(graph);
        var resistances=Vector(new[]{267,268,269,270}.Select(attribute=>1-Read(evaluator.Evaluate(module.Id,attribute),108)).ToArray());
        Resistance(resistances,module.TypeId==4403?.6:.64,"NATIVE_REACTIVE_ARMOR_BINDING");
        var shift=Read(evaluator.Evaluate(module.Id,1849),null,true);
        if(shift!=6)throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","The reviewed native source requires its six-percentage-point redistribution step.");
        return new(resistances,shift,Cycle(Read(evaluator.Evaluate(module.Id,73),101,true)),Read(evaluator.Evaluate(module.Id,6),114));
    }
    public static NativeReactiveArmorBinding Compile(SdeStore store,EveFitRequest fit,string id)
    {
        var item=fit.Items.SingleOrDefault(i=>i.Id==id);
        if(item is not {Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null})
            throw new EngineException("NATIVE_REACTIVE_ARMOR_SELECTION","An inactive cold uncharged reviewed reactive armor module is required.");
        var graph=new EveFitting(store).Compile(fit).ExportGraph().Graph;
        EveReactiveArmor.Validate(graph,graph.Items.Single(i=>i.Id=="module."+id),store.Read("dogmaEffects",EveReactiveArmor.EffectId),true);
        return Compile(graph,id);
    }
    public static void Evaluate(NativeMotionBinding native,DogmaEvaluator evaluator)
    {
        foreach(var (id,input) in native.ReactiveArmor)
        {
            foreach(var attribute in new[]{6,73,267,268,269,270,1849})evaluator.Evaluate("module."+id,attribute);
            if(Read(evaluator.Evaluate("module."+id,1849),null,true)!=input.ShiftPerCyclePercent
                ||!Same(Vector(new[]{267,268,269,270}.Select(a=>1-Read(evaluator.Evaluate("module."+id,a),108)).ToArray()),input.InitialResistances))
                throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","Dynamic initial resistances and redistribution steps require a separate policy.");
        }
    }
    public static NativeEffectOutput Read(NativeMotionBinding native,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        if(!Manages(native,ability.Id)||!Is(ability)||ability.Mechanism!="reactiveArmor"||ability.Effects.Count!=0)
            throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","An independent native reactive armor lifecycle is required.");
        if(!traces.TryGetValue("module."+ability.Id+"/73",out var duration))
            throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","The current native paid duration must be evaluated.");
        return new(Cycle(Read(duration,101,true)),0,[]);
    }
    public static void Validate(NativeMotionBinding native,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        var runtime=ship.Abilities.Select(a=>a.Id).ToHashSet(StringComparer.Ordinal);
        var expected=native.Snapshot.Graph.Items.Where(i=>i.CategoryId==7&&i.GroupId==1150&&i.Id.StartsWith("module.",StringComparison.Ordinal)
            &&(i.Online||runtime.Contains(i.Id[7..]))).Select(i=>i.Id[7..]).Order(StringComparer.Ordinal).ToArray();
        if(native.ReactiveArmor is null||!expected.SequenceEqual(native.ReactiveArmor.Keys.Order(StringComparer.Ordinal))
            ||!expected.SequenceEqual(native.ActivationCosts.Where(p=>p.Value.EffectId==EveReactiveArmor.EffectId).Select(p=>p.Key).Order(StringComparer.Ordinal))
            ||!expected.SequenceEqual(ship.Abilities.Where(Is).Select(a=>a.Id).Order(StringComparer.Ordinal))
            ||(expected.Length==0?native.ReactiveArmorPolicy is not null:native.ReactiveArmorPolicy!=Policy))
            throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","The policy, native sources and abilities must cover exactly the reviewed reactive armor modules.");
        foreach(var (id,input) in native.ReactiveArmor)
        {
            var ability=ship.Abilities.Single(a=>a.Id==id);
            if(input is null||input!=ability.ReactiveArmor||input!=Compile(native.Snapshot.Graph,id)
                ||native.ActivationCosts[id]!=new NativeActivationCost(EveReactiveArmor.EffectId,6)
                ||ability.ReactiveArmorProgress is null||ability.Mechanism!="reactiveArmor"||Read(native,ability,traces).CycleUs!=ability.CycleUs
                ||input.CycleUs!=ability.CycleUs||!Near(input.CapacitorCostGJ,ability.CapacitorCost)||ability.Range!=0||ability.Damage!=0
                ||ability.Repair is not null||ability.AncillaryRepair is not null||ability.MutadaptiveRepair is not null
                ||ability.AmmoPerActivation!=0||ability.ReloadSettings is not null||ability.SpoolSettings is not null
                ||native.ChargeVariants.ContainsKey(id)||native.ScriptVariants.ContainsKey(id))
                throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","Independent baseline timing, payment and conserved adaptation progress must match the retained source.");
            Resistance(ability.ReactiveArmorProgress.Resistances,input.InitialResistances.Total,"NATIVE_REACTIVE_ARMOR_BINDING");
        }
        if(ship.Abilities.Any(a=>!Is(a)&&a.ReactiveArmorProgress is not null))
            throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","Adaptation progress belongs only to a reviewed reactive armor source.");
    }
    public static WorldState Historical(WorldState world,long beforeSequence)=>world with{ReactiveArmorBeforeSequence=beforeSequence};
    public static void Overlay(WorldState world,DogmaGraph graph,ShipState ship)
    {
        foreach(var ability in ship.Abilities.Where(Is))
        {
            var cycles=world.ReactiveArmorCycles.Where(c=>c.ShipId==ship.Id&&c.AbilityId==ability.Id
                &&(world.ReactiveArmorBeforeSequence is {} cursor?c.StartSequence<cursor&&(c.EndSequence is null||c.EndSequence>=cursor)
                    :c.Status=="pending"&&c.StartedAtUs<=world.TimeUs&&world.TimeUs<c.DueAtUs)).ToArray();
            if(cycles.Length>1)throw new EngineException("NATIVE_REACTIVE_ARMOR_HISTORY","Paid reactive armor windows cannot overlap.");
            if(cycles.Length==0)continue;
            var module=graph.Items.Single(i=>i.Id=="module."+ability.Id);var source="runtime.reactiveArmor."+ability.Id;
            var resistances=Values(cycles[0].Resistances);
            graph.Items.Add(module with{Id=source,OtherId=null,Attributes=new[]{267,268,269,270}.Select((a,i)=>(a,i))
                .ToDictionary(p=>p.a,p=>new DogmaValue(1-resistances[p.i],"paid_reactive_armor_resonance"))});
            graph.Modifiers.AddRange(EveReactiveArmor.Modifiers(source));
        }
    }
    public static DamageVector Shift(DamageVector resistance,DamageVector damage,double shiftPercent)
    {
        Resistance(resistance,resistance.Total,"NATIVE_REACTIVE_ARMOR_PROGRESS");damage.Validate();
        if(!double.IsFinite(shiftPercent)||shiftPercent is <=0 or >100)
            throw new EngineException("NATIVE_REACTIVE_ARMOR_PROGRESS","A bounded positive redistribution step is required.");
        var hits=Values(damage);var minimum=hits.Min();var maximum=hits.Max();
        if(maximum==0||minimum==maximum)return resistance;
        var donors=Enumerable.Range(0,4).Where(i=>hits[i]==minimum).ToArray();
        var receivers=Enumerable.Range(0,4).Where(i=>hits[i]==maximum).ToArray();
        decimal Exact(double value)=>decimal.Parse(value.ToString("R",System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture);
        var result=Values(resistance).Select(Exact).ToArray();
        var transfer=Math.Min(Exact(shiftPercent)/100,Math.Min(donors.Min(i=>result[i])*donors.Length,
            receivers.Min(i=>1-result[i])*receivers.Length));
        foreach(var i in donors)result[i]-=transfer/donors.Length;
        foreach(var i in receivers)result[i]+=transfer/receivers.Length;
        var shifted=Vector(result.Select(v=>(double)v).ToArray());
        Resistance(shifted,resistance.Total,"NATIVE_REACTIVE_ARMOR_PROGRESS");return shifted;
    }
    public static ReactiveArmorCycle Paid(WorldState world,ShipState ship,AbilityState ability,long activation,long cycleUs,double capacitorCost)
    {
        if(!Is(ability)||ability.ReactiveArmorProgress is null||cycleUs is <1 or >3600000000L
            ||!double.IsFinite(capacitorCost)||capacitorCost<0||activation<=0||activation>world.EventSequence
            ||world.ReactiveArmorCycles.Any(c=>c.ShipId==ship.Id&&c.AbilityId==ability.Id&&c.Status=="pending"))
            throw new EngineException("NATIVE_REACTIVE_ARMOR_PROGRESS","A new nonoverlapping native paid cycle is required.");
        if(world.ReactiveArmorCycles.Count>=100000)throw new EngineException("NATIVE_REACTIVE_ARMOR_BUDGET","Paid adaptation history budget reached.");
        Resistance(ability.ReactiveArmorProgress.Resistances,ability.ReactiveArmor!.InitialResistances.Total,"NATIVE_REACTIVE_ARMOR_PROGRESS");
        var cycle=new ReactiveArmorCycle(ship.Id,ability.Id,activation,world.TimeUs,checked(world.TimeUs+cycleUs),cycleUs,
            capacitorCost,ability.ReactiveArmorProgress.Resistances);
        world.ReactiveArmorCycles.Add(cycle);return cycle;
    }
    public static void Accumulate(WorldState world,ShipState ship,LayeredDamageResult damage,long sequence)
    {
        var armor=damage.Layers.SingleOrDefault(l=>l.Layer=="armor");if(armor is null)return;
        armor.Applied.Validate();
        foreach(var cycle in world.ReactiveArmorCycles.Where(c=>c.ShipId==ship.Id&&c.Status=="pending"
            &&c.StartedAtUs<=world.TimeUs&&world.TimeUs<c.DueAtUs))
        {
            if(sequence==cycle.LastDamageSequence)continue;
            if(sequence<=cycle.StartSequence||sequence<=cycle.LastDamageSequence||sequence>world.EventSequence)
                throw new EngineException("NATIVE_REACTIVE_ARMOR_HISTORY","Damage must be sampled exactly once after the paid cycle starts.");
            cycle.ArmorDamage+=armor.Applied;cycle.LastDamageSequence=sequence;
        }
    }
    public static void Reset(AbilityState ability)
    {
        if(Is(ability))ability.ReactiveArmorProgress!.Resistances=ability.ReactiveArmor!.InitialResistances;
    }
    public static void End(WorldState world,ReactiveArmorCycle cycle,bool physical,string reason,long sequence)
    {
        var ability=world.Ships.Single(s=>s.Id==cycle.ShipId).Abilities.Single(a=>a.Id==cycle.AbilityId);
        if(!Is(ability)||cycle.Status!="pending"||world.TimeUs<cycle.StartedAtUs||world.TimeUs>cycle.DueAtUs
            ||!physical&&world.TimeUs!=cycle.DueAtUs||sequence<=cycle.StartSequence||sequence>world.EventSequence+1
            ||string.IsNullOrWhiteSpace(reason)||reason.Length>128)
            throw new EngineException("NATIVE_REACTIVE_ARMOR_HISTORY","A paid cycle must complete at its exact boundary or end physically before it.");
        cycle.Status=physical?"cancelled":"completed";cycle.EndedAtUs=world.TimeUs;cycle.EndSequence=sequence;cycle.Reason=reason;
        if(!physical&&ability.Active)ability.ReactiveArmorProgress!.Resistances=Shift(cycle.Resistances,cycle.ArmorDamage,ability.ReactiveArmor!.ShiftPerCyclePercent);
        else Reset(ability);
    }
    public static void ValidateHistory(WorldState world)
    {
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition){if(!condition)throw new EngineException("CHECKPOINT_REACTIVE_ARMOR","Native payment, clocks, damage samples and conserved adaptation history must agree.");}
        Need(world.ReactiveArmorCycles is not null&&world.ReactiveArmorCycles.Count<=100000&&world.ReactiveArmorCycles.All(c=>c is not null));
        Need(world.ReactiveArmorCycles.Select(c=>c.ActivationSequence).Distinct().Count()==world.ReactiveArmorCycles.Count);
        var remaining=world.ReactiveArmorCycles.ToList();
        foreach(var ship in world.Ships)foreach(var ability in ship.Abilities)
        {
            if(!Is(ability)){Need(ability.ReactiveArmorProgress is null);continue;}
            Need(world.FittingGraphs.TryGetValue(ship.Id,out var native)&&Manages(native,ability.Id)&&native.ReactiveArmorPolicy==Policy);
            var input=native.ReactiveArmor[ability.Id];Need(input is not null&&input==ability.ReactiveArmor&&input.InitialResistances is not null);
            var cycles=world.ReactiveArmorCycles.Where(c=>c.ShipId==ship.Id&&c.AbilityId==ability.Id).ToArray();
            Need(cycles.LongLength==ability.Activations&&ability.ReactiveArmorProgress is not null);
            ReactiveArmorCycle? previous=null;
            foreach(var cycle in cycles)
            {
                remaining.Remove(cycle);Resistance(cycle.Resistances,input.InitialResistances.Total,"CHECKPOINT_REACTIVE_ARMOR");
                Need(cycle.ArmorDamage is not null&&Values(cycle.ArmorDamage).All(v=>double.IsFinite(v)&&v>=0));_=cycle.ArmorDamage.Total;
                Need(cycle.CycleUs is >=1 and <=3600000000L&&cycle.StartedAtUs>=0&&cycle.StartedAtUs<=world.TimeUs
                    &&cycle.DueAtUs>=cycle.StartedAtUs&&cycle.DueAtUs-cycle.StartedAtUs==cycle.CycleUs
                    &&double.IsFinite(cycle.CapacitorCostGJ)&&cycle.CapacitorCostGJ>=0
                    &&cycle.ActivationSequence>0&&cycle.StartSequence>cycle.ActivationSequence&&cycle.StartSequence<=world.EventSequence
                    &&world.ScriptExecutionOrigins.TryGetValue(cycle.ActivationSequence,out var origin)&&origin.EntityId==ship.Id
                    &&origin.AbilityId==ability.Id&&origin.Team==ship.Team&&origin.TimeUs==cycle.StartedAtUs
                    &&(cycle.LastDamageSequence==0?cycle.ArmorDamage.Total==0:cycle.LastDamageSequence>cycle.StartSequence
                        &&cycle.LastDamageSequence<=world.EventSequence&&(cycle.EndSequence is null||cycle.LastDamageSequence<cycle.EndSequence)));
                if(previous is null)Need(Same(cycle.Resistances,input.InitialResistances));
                else
                {
                    Need(previous.Status!="pending"&&cycle.StartedAtUs>=previous.EndedAtUs&&cycle.StartSequence>previous.EndSequence);
                    Need(Same(cycle.Resistances,input.InitialResistances)||previous.Status=="completed"&&cycle.StartedAtUs==previous.DueAtUs
                        &&Same(cycle.Resistances,Shift(previous.Resistances,previous.ArmorDamage,input.ShiftPerCyclePercent)));
                }
                if(cycle.Status=="pending")Need(cycle.EndedAtUs is null&&cycle.EndSequence is null&&cycle.Reason is null&&cycle.DueAtUs>world.TimeUs);
                else Need(cycle.Status is "completed" or "cancelled"&&cycle.EndedAtUs>=cycle.StartedAtUs&&cycle.EndedAtUs<=world.TimeUs
                    &&cycle.EndSequence>cycle.StartSequence&&cycle.EndSequence<=world.EventSequence&&!string.IsNullOrWhiteSpace(cycle.Reason)
                    &&cycle.Reason.Length<=128&&(cycle.Status=="completed"?cycle.EndedAtUs==cycle.DueAtUs:cycle.EndedAtUs<=cycle.DueAtUs));
                previous=cycle;
            }
            Resistance(ability.ReactiveArmorProgress!.Resistances,input.InitialResistances.Total,"CHECKPOINT_REACTIVE_ARMOR");
            var pending=cycles.Where(c=>c.Status=="pending").ToArray();Need(pending.Length<=1);
            if(pending.Length==1)Need(Same(ability.ReactiveArmorProgress.Resistances,pending[0].Resistances)&&ability.ReadyAtUs==pending[0].DueAtUs);
            else Need(Same(ability.ReactiveArmorProgress.Resistances,input.InitialResistances)&&!ability.Active);
        }
        Need(remaining.Count==0);
    }
}
