using System.Text.Json;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativePhenomenaParameters(long CycleUs,long DurationUs,double RangeMeters,double CapacitorCostGJ,
    int FuelTypeId,long FuelUnits,IReadOnlyList<EffectPayload> Effects);
public sealed record NativePhenomenaBinding(string Policy,EvePhenomenaReceipt Source,NativePhenomenaParameters Parameters);
public sealed record PhenomenaEmission(long ActivationSequence,string SourceId,string AbilityId,long ActivationOrdinal,
    long StartedAtUs,long CycleEndsAtUs,long ExpiresAtUs,Vec3 Center,NativePhenomenaParameters Parameters,
    ModeResourcePayment Payment,IReadOnlyList<string> Recipients)
{
    public string RuleVersion=>NativePhenomena.Policy;
}

/// <summary>Native inputs with explicit all-team snapshot/detached reception, not server lifecycle certification.</summary>
public static class NativePhenomena
{
    public const int EffectId=6753;
    public const string Policy="experimental-phenomena-native-ships-snapshot-detached-v1";
    public const string RecipientPolicy="all_teams_including_source_uncloaked_native_in_space_ships_no_drones_fighters_observatories_or_jump_cloak";
    public const string LifetimePolicy="payment_time_sphere_snapshot_fixed_2535_duration_no_late_entry_or_range_maintenance_source_stop_loss_or_motion_does_not_remove_target_loss_ends_no_return_reapplication";
    static readonly int[] Attributes=[6,73,54,2535,713,714,..EveCommandBurst.IdAttributes,..EveCommandBurst.ValueAttributes];

    public static bool Manages(NativeMotionBinding b,string id)=>b.Phenomena.ContainsKey(id);
    public static bool Is(WorldState w,ShipState s,AbilityState a)=>w.FittingGraphs.GetValueOrDefault(s.Id) is {} b&&Manages(b,a.Id);
    public static void Evaluate(string id,DogmaEvaluator e){foreach(var attribute in Attributes)e.Evaluate("module."+id,attribute);}
    public static void Evaluate(NativeMotionBinding b,DogmaEvaluator e){foreach(var id in b.Phenomena.Keys)Evaluate(id,e);}
    public static CommandBurstPayload Definition(int id){
        if(id is <39 or >54)throw new EngineException("NATIVE_PHENOMENA_BUFF","Only the complete reviewed phenomena DBuff39..54 definitions are admitted.");
        var d=EveCommandBurstSourceInputs.Definition(EveStaticCommandBurst.SourceDefinitions,id);
        return new(id,d.AggregateMode,d.Selectors.Select(s=>new CommandBurstSelector(s.AttributeId,s.Domain=="item"?"ship":s.Domain,s.GroupId,s.RequiredSkillId)).ToArray()){
            Operation=d.Operation,Policy=Policy,CapacityPolicy=d.Selectors.Any(s=>s.Domain=="item"&&s.AttributeId is 263 or 265)?DefenseCapacitySystem.Policy:null};
    }
    public static NativePhenomenaParameters Parameters(string id,IReadOnlyDictionary<string,DogmaTrace> traces){
        double Read(int attribute,int? unit){
            if(!traces.TryGetValue("module."+id+"/"+attribute,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Origin=="declared_dogma_default")
                throw new EngineException("NATIVE_PHENOMENA_INPUT","Explicit finite unit-correct phenomena inputs required: "+attribute);
            return t.Value;
        }
        long Time(int attribute){var v=Read(attribute,101)*1000;if(v is <1000 or >3_600_000_000||v!=Math.Truncate(v))throw new EngineException("NATIVE_PHENOMENA_INPUT","Bounded integral microsecond cycle and effect duration required.");return (long)v;}
        var cycle=Time(73);var duration=Time(2535);var range=Read(54,1);var cap=Read(6,114);var type=Read(713,116);var units=Read(714,138);
        if(range is <=0 or >1e9||cap is <0 or >1e9||type is <=0 or >int.MaxValue||type!=Math.Truncate(type)||units is <=0 or >1e9||units!=Math.Truncate(units))
            throw new EngineException("NATIVE_PHENOMENA_INPUT","Positive range and exact fuel identity/units plus nonnegative discharge required.");
        var effects=new List<EffectPayload>();
        for(int i=0;i<4;i++){
            var buff=Read(EveCommandBurst.IdAttributes[i],null);var value=Read(EveCommandBurst.ValueAttributes[i],null);
            if(buff is <39 or >54||buff!=Math.Truncate(buff))throw new EngineException("NATIVE_PHENOMENA_BUFF","Four reviewed native phenomena slots required.");
            var p=new EffectPayload("buff"+(i+1),EffectChannel.CommandBurst,duration,1,value,null,false){CommandBurst=Definition((int)buff)};
            CommandBursts.Validate(p);effects.Add(p);
        }
        if(effects.Select(e=>e.CommandBurst!.BuffId).Distinct().Count()!=4)throw new EngineException("NATIVE_PHENOMENA_BUFF","Four distinct complete phenomena buffs required.");
        return new(cycle,duration,range,cap,(int)type,(long)units,effects);
    }
    public static NativePhenomenaBinding Compile(SdeStore store,EveFitRequest fit,string id,string policy){
        if(policy!=Policy)throw new EngineException("NATIVE_PHENOMENA_POLICY","Explicit native phenomena snapshot/detached experiment required.");
        var graph=new EveFitting(store).Compile(fit).ExportGraph().Graph;
        var source=EveStaticPhenomena.Apply(store,Wire.Clone(graph),[new("native."+id,fit,id)]).Sources.Single();
        var e=new DogmaEvaluator(graph);Evaluate(id,e);
        return new(policy,source,Parameters(id,e.Traces()));
    }
    public static NativeEffectOutput Read(AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces){var p=Parameters(a.Id,traces);return new(p.CycleUs,p.RangeMeters,p.Effects);}
    public static void Validate(NativeMotionBinding b,ShipState s){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("NATIVE_PHENOMENA_BINDING","Every native phenomena source requires its exact policy, parameters and four complete buff bindings.");}
        Need(b.Phenomena is not null&&b.Snapshot.Graph.Items.Where(i=>i.CategoryId==7&&i.Online&&i.GroupId==1815).Select(i=>i.Id).Order(StringComparer.Ordinal)
            .SequenceEqual(b.Phenomena.Keys.Select(id=>"module."+id).Order(StringComparer.Ordinal)));
        Need(s.Abilities.Where(a=>a.Mechanism=="phenomena").Select(a=>a.Id).Order(StringComparer.Ordinal).SequenceEqual(b.Phenomena.Keys.Order(StringComparer.Ordinal)));
        foreach(var (id,binding) in b.Phenomena){
            var a=s.Abilities.SingleOrDefault(a=>a.Id==id);var node=b.Snapshot.Graph.Items.Single(i=>i.Id=="module."+id);
            Need(binding is not null&&binding.Source is not null&&binding.Parameters is not null&&a is not null);
            Need(binding.Policy==Policy&&node.TypeId is 43658 or 43660 or 43662 or 43664&&node.OtherId is null&&!node.Overheated
                &&binding.Source.Data==b.Snapshot.Source&&binding.Source.FitHash==b.Snapshot.FitHash&&binding.Source.ModuleId==id&&binding.Source.TypeId==node.TypeId
                &&b.ActivationCosts.GetValueOrDefault(id)==new NativeActivationCost(EffectId,6)&&a.Mechanism=="phenomena"&&a.AmmoPerActivation==0&&a.ReloadSettings is null
                &&!b.ChargeVariants.ContainsKey(id)&&!b.ScriptVariants.ContainsKey(id));
            var e=new DogmaEvaluator(b.Snapshot.Graph);Evaluate(id,e);var p=Parameters(id,e.Traces());
            Need(Wire.Hash(binding!.Parameters)==Wire.Hash(p)&&a!.CycleUs==p.CycleUs&&a.Range==p.RangeMeters&&a.CapacitorCost==p.CapacitorCostGJ&&Wire.Hash(a.Effects)==Wire.Hash(p.Effects));
            Need(binding.Source.SourceId=="native."+id&&binding.Source.Slots is {Count:4}&&binding.Source.Inputs is not null);
            // Reproduce the receipt's reads, which omit the separately bound fuel attributes.
            var receiptEvaluator=new DogmaEvaluator(b.Snapshot.Graph);
            for(int i=0;i<4;i++){
                var idAttribute=EveCommandBurst.IdAttributes[i];var valueAttribute=EveCommandBurst.ValueAttributes[i];
                var buff=(int)receiptEvaluator.Evaluate(node.Id,idAttribute).Value;var value=receiptEvaluator.Evaluate(node.Id,valueAttribute).Value;
                var slot=binding.Source.Slots[i];
                Need(slot is not null&&slot.Slot==i+1&&slot.IdAttributeId==idAttribute&&slot.ValueAttributeId==valueAttribute
                    &&slot.BuffId==buff&&slot.Value==value&&slot.Definition is not null&&slot.Definition.Metadata.ValueKind==JsonValueKind.Object
                    &&Wire.Hash(slot.Definition)==Wire.Hash(EveCommandBurstSourceInputs.Definition(EveStaticCommandBurst.SourceDefinitions,buff)));
            }
            foreach(var attribute in new[]{6,73,54,2535})receiptEvaluator.Evaluate(node.Id,attribute);
            var expectedInputs=receiptEvaluator.Traces();
            Need(binding.Source.Inputs.Keys.Order(StringComparer.Ordinal).SequenceEqual(expectedInputs.Keys.Order(StringComparer.Ordinal)));
            foreach(var (key,expected) in expectedInputs)Need(DogmaTraceComparison.Exact(expected,binding.Source.Inputs[key]));
        }
    }
    static IEnumerable<ShipState> Recipients(ShipState source,IEnumerable<ShipState> ships,long time,double range)=>ships.Where(s=>s.Drone is null&&s.Fighter is null&&s.Observatory is null
        &&DroneSystem.InSpace(s)&&!NativeCloaking.Hidden(s)&&!NativeJumpCloaking.Protected(s,time)&&(s.Position-source.Position).Length()<=range).OrderBy(s=>s.Id,StringComparer.Ordinal);
    public static string? ActivationFailure(WorldState w,ShipState s,AbilityState a,AbilityCapabilities sample){
        if(a.Mechanism!="phenomena")return null;
        if(!Is(w,s,a))return "PHENOMENA_NATIVE_SOURCE_REQUIRED";
        if(!BattleFuelAccounts.Shared(w,s.Id))return "PHENOMENA_SHARED_FUEL_REQUIRED";
        if(s.Abilities.Any(other=>other.Id!=a.Id&&Is(w,s,other)&&other.Activations>0&&other.ReadyAtUs>w.TimeUs))return "PHENOMENA_ACTIVE_LIMIT";
        if(w.PhenomenaEmissions.Count>=10000||w.Effects.Count+w.Ships.Count*4>50000)return "PHENOMENA_HISTORY_BUDGET";
        foreach(var target in Recipients(s,w.Ships.Where(target=>w.FittingGraphs.ContainsKey(target.Id)),w.TimeUs,sample.Range))
            foreach(var p in sample.NativeEffects??a.Effects)
                if(CommandBursts.TargetFailure(w,target,p) is string failure)return failure;
        return null;
    }
    public static ActivationPlan Activate(ActivationContext c)=>new(){Effects=Recipients(c.Source,c.Ships??throw new EngineException("PHENOMENA_RECIPIENTS","Paid area recipient snapshot required."),c.TimeUs,c.Ability.Range)
        .SelectMany(s=>c.Ability.Effects.Select(p=>new EffectRequest(c.Source.Id,c.Ability.Id,s.Id,c.ActivationId,c.Ability.Activations,c.Ability.Range,p,c.Source.CurrentModeId))).ToList()};
    public static PhenomenaEmission Record(WorldState w,ShipState s,AbilityState a,long sequence,ModeResourcePayment payment,AbilityCapabilities sample,ActivationPlan plan){
        var p=sample.Phenomena??throw new EngineException("PHENOMENA_SAMPLE","Live native phenomena sample required.");
        var emission=new PhenomenaEmission(sequence,s.Id,a.Id,a.Activations,w.TimeUs,checked(w.TimeUs+p.CycleUs),checked(w.TimeUs+p.DurationUs),s.Position with{},p,payment,
            plan.Effects.Select(e=>e.TargetId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
        w.PhenomenaEmissions.Add(emission);return emission;
    }
    public static void ValidateHistory(WorldState w){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_PHENOMENA","Source-bound paid emission and recipient effects differ from retained history.");}
        Need(w.PhenomenaEmissions is not null&&w.PhenomenaEmissions.Count<=10000&&w.PhenomenaEmissions.All(e=>e is not null)
            &&w.PhenomenaEmissions.Select(e=>e.ActivationSequence).Distinct().Count()==w.PhenomenaEmissions.Count);
        foreach(var s in w.Ships)foreach(var a in s.Abilities.Where(a=>a.Mechanism=="phenomena")){
            Need(Is(w,s,a));var emissions=w.PhenomenaEmissions.Where(e=>e.SourceId==s.Id&&e.AbilityId==a.Id).OrderBy(e=>e.ActivationSequence).ToArray();
            Need(emissions.LongLength==a.Activations);
            for(int i=0;i<emissions.Length;i++){
                var e=emissions[i];Need(e is not null&&e.Parameters is not null&&e.Payment is not null&&e.Recipients is not null&&e.ActivationOrdinal==i+1
                    &&e.StartedAtUs>=0&&e.StartedAtUs<=w.TimeUs&&e.CycleEndsAtUs==e.StartedAtUs+e.Parameters.CycleUs&&e.ExpiresAtUs==e.StartedAtUs+e.Parameters.DurationUs
                    &&e.Center is not null&&new[]{e.Center.X,e.Center.Y,e.Center.Z}.All(double.IsFinite)&&e.Recipients.Count<=w.Ships.Count
                    &&e.Recipients.SequenceEqual(e.Recipients.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
                    &&e.Recipients.All(id=>w.FittingGraphs.ContainsKey(id))&&w.ScriptExecutionOrigins.TryGetValue(e.ActivationSequence,out var origin)
                    &&origin.EntityId==s.Id&&origin.AbilityId==a.Id&&origin.TimeUs==e.StartedAtUs&&origin.Team==s.Team);
                Need(i==0||emissions[i-1].CycleEndsAtUs<=e.StartedAtUs);
                Need(BattleFuelAccounts.Shared(w,s.Id)&&w.BattleFuelAccounts[s.Id].Payments.Any(p=>p.Transaction.ActivationSequence==e.ActivationSequence&&p.Transaction.Resources==e.Payment));
                Need(e.Payment.FuelTypeId==e.Parameters.FuelTypeId&&e.Payment.ChargedFuelUnits==e.Parameters.FuelUnits&&e.Payment.CapacitorAfter==e.Payment.CapacitorBefore-e.Parameters.CapacitorCostGJ);
            }
            Need(emissions.Length==0?a.ReadyAtUs==0:a.ReadyAtUs==emissions[^1].CycleEndsAtUs);
        }
        foreach(var e in w.PhenomenaEmissions)Need(w.Ships.Any(s=>s.Id==e.SourceId&&s.Abilities.Any(a=>a.Id==e.AbilityId&&Is(w,s,a))));
        foreach(var effect in w.Effects.Where(e=>e.CommandBurst?.Policy==Policy))Need(long.TryParse(effect.CauseId,out var cause)&&w.PhenomenaEmissions.Any(e=>e.ActivationSequence==cause&&e.SourceId==effect.SourceId
            &&e.AbilityId==effect.AbilityId&&e.ActivationOrdinal==effect.ActivationOrdinal&&e.StartedAtUs==effect.StartedAtUs&&e.ExpiresAtUs==effect.ExpiresAtUs&&e.Recipients.Contains(effect.TargetId)));
    }
}
