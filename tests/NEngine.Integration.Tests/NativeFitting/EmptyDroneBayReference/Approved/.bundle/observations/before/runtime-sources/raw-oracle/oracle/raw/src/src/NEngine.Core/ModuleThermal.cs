using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ThermalDamagePlan
{
    public required string Policy { get; init; }
    public Dictionary<string,double> InitialModuleHitpoints { get; init; } = [];
}
public sealed record ThermalDamageBinding(ThermalDamagePlan Plan,Dictionary<string,Dictionary<string,EveOnlineGraphInput>> OfflineVariants);
public sealed record ModuleThermalState(double Capacity,double InitialHitpoints,double Hitpoints,long? BurnedAtUs=null,long? BurnSequence=null);
public sealed record ThermalDamageRoll(string ShipId,string SourceModuleId,string RecipientModuleId,long CycleActivationSequence,long ActivationOrdinal,long TimeUs,
    double RackFraction,int OnlineModules,int TotalSlots,int SourceSlot,int RecipientSlot,double Attenuation,double Probability,double Sample,double DamagePerRoll,
    double BeforeHitpoints,double AfterHitpoints)
{
    public long Sequence { get; init; }
    public string RuleVersion { get; init; }=ModuleThermal.RuleVersion;
    public bool Hit=>Sample<Probability;
    public double AppliedDamage=>BeforeHitpoints-AfterHitpoints;
}
public sealed record ModuleBurnout(string ShipId,string ModuleId,long TimeUs,long Sequence)
{
    public string RuleVersion { get; init; }=ModuleThermal.RuleVersion;
    public long? ActivationCount { get; init; }
    public long? PaidReadyAtUs { get; init; }
}
public static class ModuleThermal
{
    public const string RuleVersion="experimental-cycle-end-online-recipients-v1";
    public const string RandomRule="thermal-module-damage-v1";
    public static bool IsBurned(ShipState ship,string ability)=>ship.ModuleThermal.GetValueOrDefault(ability)?.BurnSequence is not null;
    public static string Key(AbilityState? a,EveFitItem item,ShipState? ship=null)=>ship?.ScriptSelections.GetValueOrDefault(item.Id)??a?.ReloadSettings?.CargoKey??WeaponOverload.VariantKey(CrystalSwitching.SelectedType(ship,item.Id,item.ChargeTypeId));
    public static void Initialize(NativeMotionBinding native,ShipState ship){
        if(native.WeaponHeat?.ThermalDamage is not {} d)return;var heat=native.WeaponHeat.Heat;
        if(d.Plan.Policy!=RuleVersion||d.Plan.InitialModuleHitpoints is null||d.OfflineVariants is null)throw new EngineException("THERMAL_DAMAGE_INPUT","Explicit supported experimental thermal damage policy required.");
        var modules=heat.Racks.SelectMany(r=>r.Slots).Where(s=>s.Module is not null).Select(s=>s.Module!).ToArray();
        if(d.Plan.InitialModuleHitpoints.Keys.Any(id=>!modules.Any(m=>m.Id==id)))throw new EngineException("THERMAL_DAMAGE_INPUT","Initial durability refers to an unknown module.");
        foreach(var m in modules){var hp=d.Plan.InitialModuleHitpoints.GetValueOrDefault(m.Id,m.StructureCapacity.Value);if(!double.IsFinite(hp)||hp<=0||hp>m.StructureCapacity.Value)throw new EngineException("THERMAL_DAMAGE_INPUT","Initial module hitpoints must be positive and within official capacity.");ship.ModuleThermal.Add(m.Id,new(m.StructureCapacity.Value,hp,hp));}
        var recipients=heat.Racks.Where(r=>r.Slots.Any(s=>s.Module is {} m&&native.WeaponHeat.Variants.ContainsKey(m.Id))).SelectMany(r=>r.Slots).Where(s=>s.Module?.Online==true).Select(s=>s.Module!.Id).ToHashSet(StringComparer.Ordinal);
        if(!recipients.SetEquals(d.OfflineVariants.Keys))throw new EngineException("THERMAL_DAMAGE_INPUT","Every online recipient in the heated rack needs an offline graph.");
        foreach(var (id,variants) in d.OfflineVariants){
            var item=heat.Request.Items.Single(i=>i.Id==id);var a=ship.Abilities.SingleOrDefault(a=>a.Id==id);var keys=WeaponOverload.VariantKeys(native,id,Key(a,item,ship));
            if(!keys.SetEquals(variants.Keys))throw new EngineException("THERMAL_DAMAGE_INPUT","Every registered ammunition or script choice needs an offline graph.");
            foreach(var (key,p) in variants){
                var expected=heat.Request with{Items=heat.Request.Items.Select(i=>i.Id==id?i with{ChargeTypeId=p.Request.Items.Single(x=>x.Id==id).ChargeTypeId}:i).ToList()};
                if(p.RuleVersion!=EveOnlineGraph.RuleVersion||p.Source!=native.Snapshot.Source||p.ModuleId!=id||p.Online||p.BaseFitHash!=Wire.Hash(expected)||Wire.Hash(p.Request)!=p.BaseFitHash||key!=Key(null,expected.Items.Single(i=>i.Id==id)))throw new EngineException("THERMAL_DAMAGE_INPUT","Offline transition source differs.");
                if(p.Before.TargetCountLimits!=p.After.TargetCountLimits)throw new EngineException("THERMAL_TARGET_COUNT_UNSUPPORTED","Burnout target slot shrink policy is not verified.");
                var graph=WeaponOverload.VariantGraph(native,id,key);var off=EveOnlineGraph.ApplyAll(graph,[p.Patch]);var e=new DogmaEvaluator(off);
                foreach(var t in p.After.Attributes.Values)if(!DogmaTraceComparison.Exact(e.Evaluate(t.Key[..t.Key.LastIndexOf('/')],t.AttributeId),t))throw new EngineException("THERMAL_DAMAGE_INPUT","Offline trace differs from native graph.");
            }
        }
    }
    public static DogmaGraph Overlay(ShipState ship,NativeMotionBinding native,DogmaGraph graph){
        var patches=new List<EveOnlineGraphPatch>();
        foreach(var id in ship.ModuleThermal.Where(p=>p.Value.BurnSequence is not null).Select(p=>p.Key).Order(StringComparer.Ordinal)){
            if(native.WeaponHeat?.ThermalDamage is {} d&&d.OfflineVariants.TryGetValue(id,out var variants))
                patches.Add(variants[Key(ship.Abilities.SingleOrDefault(a=>a.Id==id),native.WeaponHeat.Heat.Request.Items.Single(i=>i.Id==id),ship)].Patch);
            else if(native.EmergencyHull.TryGetValue(id,out var emergency))patches.Add(emergency.Offline.Patch);
            else if(native.BreachControl.TryGetValue(id,out var breach))patches.Add(breach.Offline.Patch);
            else throw new EngineException("THERMAL_DAMAGE_INPUT","Burned module requires a registered offline transition.");
        }
        return patches.Count==0?graph:EveOnlineGraph.ApplyAll(graph,patches);
    }
    public static IReadOnlyList<ThermalDamageRoll> Sample(WorldState w,IReadOnlyList<WeaponHeatCycle> due){
        var results=new List<ThermalDamageRoll>();var hp=w.Ships.ToDictionary(s=>s.Id,s=>s.ModuleThermal.ToDictionary(p=>p.Key,p=>p.Value.Hitpoints,StringComparer.Ordinal),StringComparer.Ordinal);
        foreach(var c in due.Where(c=>c.Overheated).OrderBy(c=>c.ShipId,StringComparer.Ordinal).ThenBy(c=>c.AbilityId,StringComparer.Ordinal)){
            var ship=w.Ships.Single(s=>s.Id==c.ShipId);if(w.FittingGraphs[ship.Id].WeaponHeat is not {ThermalDamage:not null} binding)continue;
            var input=binding.Heat;var rack=input.Racks.Single(r=>r.Slots.Any(s=>s.Module?.Id==c.AbilityId));var source=rack.Slots.Single(s=>s.Module?.Id==c.AbilityId);var fraction=ship.RackHeat[rack.Name].At(w.TimeUs);
            var online=input.Racks.Sum(r=>r.Slots.Count(s=>s.Module?.Online==true&&!IsBurned(ship,s.Module.Id)));var ordinal=w.WeaponHeatCycles.LongCount(x=>x.ShipId==ship.Id&&x.AbilityId==c.AbilityId&&x.ActivationSequence<=c.ActivationSequence);
            foreach(var target in rack.Slots.Where(s=>s.Module?.Online==true&&!IsBurned(ship,s.Module.Id))){
                var m=target.Module!;var chance=HeatMath.DamageChance(fraction,online,input.TotalHighMidLowAndRigSlots,rack.Attenuation.Value,rack.Slots.Count,source.Index,target.Index);
                var sample=DeterministicRandom.EffectSample(w.Seed,ship.Id,c.AbilityId,ordinal,RandomRule,m.Id);var damage=source.Module!.DamagePerSuccessfulRoll!.Value;var before=hp[ship.Id][m.Id];var after=sample<chance?Math.Max(0,before-damage):before;hp[ship.Id][m.Id]=after;
                results.Add(new(ship.Id,c.AbilityId,m.Id,c.ActivationSequence,ordinal,w.TimeUs,fraction,online,input.TotalHighMidLowAndRigSlots,source.Index,target.Index,rack.Attenuation.Value,chance,sample,damage,before,after));
            }
        }
        return results;
    }
    public static void Apply(WorldState w,ThermalDamageRoll roll){var ship=w.Ships.Single(s=>s.Id==roll.ShipId);var prior=ship.ModuleThermal[roll.RecipientModuleId];if(prior.Hitpoints!=roll.BeforeHitpoints)throw new EngineException("THERMAL_DAMAGE_STATE","Thermal roll no longer matches durability.");ship.ModuleThermal[roll.RecipientModuleId]=prior with{Hitpoints=roll.AfterHitpoints};w.ThermalDamageRolls.Add(roll);}
    public static IReadOnlyList<(ShipState Ship,string Module)> Burnouts(WorldState w)=>w.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal).SelectMany(s=>s.ModuleThermal.Where(p=>p.Value.Hitpoints==0&&p.Value.BurnSequence is null).OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>(s,p.Key))).ToArray();
    public static void Burn(WorldState w,ModuleBurnout b){var s=w.Ships.Single(s=>s.Id==b.ShipId);s.ModuleThermal[b.ModuleId]=s.ModuleThermal[b.ModuleId] with{BurnedAtUs=w.TimeUs,BurnSequence=b.Sequence};w.ModuleBurnouts.Add(b);}
    public static WorldState Historical(WorldState w,long sequence)=>w.ModuleBurnouts.Count==0?w:w with{Ships=w.Ships.Select(s=>s.ModuleThermal.Count==0?s:s with{ModuleThermal=s.ModuleThermal.ToDictionary(p=>p.Key,p=>p.Value.BurnSequence>=sequence?p.Value with{Hitpoints=p.Value.InitialHitpoints,BurnSequence=null,BurnedAtUs=null}:p.Value,StringComparer.Ordinal)}).ToList()};
    static Dictionary<string,HeatAnchor> HeatAt(WorldState w,ShipState s,long time){
        var heat=w.FittingGraphs[s.Id].WeaponHeat!.Heat;var cycles=w.WeaponHeatCycles.Where(c=>c.ShipId==s.Id).ToArray();var times=cycles.SelectMany(c=>c.EndedAtUs is long end?new[]{c.StartedAtUs,end}:new[]{c.StartedAtUs}).Where(t=>t<=time).Append(time).Distinct().Order();var result=heat.Racks.ToDictionary(r=>r.Name,r=>new HeatAnchor(0,0,false,0,r.Dissipation.Value));
        foreach(var t in times)foreach(var rack in heat.Racks){var rate=cycles.Where(c=>c.StartedAtUs<=t&&(c.EndedAtUs is null||c.EndedAtUs>t)&&rack.Slots.Any(x=>x.Module?.Id==c.AbilityId)).OrderBy(c=>c.AbilityId,StringComparer.Ordinal).Sum(c=>c.GenerationRate);result[rack.Name]=HeatMath.Change(result[rack.Name],t,rate>0,rate,rack.Dissipation.Value);}return result;
    }
    public static void Validate(WorldState w,WorldState initial){
        void Check([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool b){if(!b)throw new EngineException("CHECKPOINT_THERMAL_DAMAGE","Thermal damage, burnout or module durability differs from replay.");}
        Check(w.ThermalDamageRolls is not null&&w.ModuleBurnouts is not null&&w.ThermalDamageRolls.Count<=100000&&w.ModuleBurnouts.Count<=4096&&w.Ships.All(s=>s.ModuleThermal is not null));
        Check(w.ModuleBurnouts.Select(b=>(b.ShipId,b.ModuleId)).Distinct().Count()==w.ModuleBurnouts.Count);
        NativeEmergencyHull.ValidateHistory(w);
        NativeBreachControl.ValidateHistory(w);
        var sequences=w.OverloadRequests.Select(r=>r.Sequence).Concat(w.WeaponHeatCycles.SelectMany(c=>c.EndSequence is long end?new[]{c.ActivationSequence,c.ActivationSequence+1,end}:new[]{c.ActivationSequence,c.ActivationSequence+1})).Concat(w.ThermalDamageRolls.Select(r=>r.Sequence)).Concat(w.ModuleBurnouts.Select(b=>b.Sequence)).Concat(w.NaniteRepairs.SelectMany(j=>j.EndSequence is long end?new[]{j.StartSequence,end}:new[]{j.StartSequence})).ToArray();Check(sequences.Distinct().Count()==sequences.Length&&sequences.All(s=>s>0&&s<=w.EventSequence));
        var probe=w with{Ships=w.Ships.Select(s=>s with{ModuleThermal=Wire.Clone(initial.Ships.Single(x=>x.Id==s.Id).ModuleThermal),RackHeat=Wire.Clone(initial.Ships.Single(x=>x.Id==s.Id).RackHeat)}).ToList(),ThermalDamageRolls=[],ModuleBurnouts=[]};
        var count=0;var burnCount=0;var repairs=new NaniteRepairHistory.ThermalReplay(w);
        var heatGroups=w.WeaponHeatCycles.Where(c=>c.Status=="completed"&&c.Overheated&&w.FittingGraphs.GetValueOrDefault(c.ShipId)?.WeaponHeat?.ThermalDamage is not null).GroupBy(c=>c.DueAtUs).ToDictionary(g=>g.Key,g=>g.ToArray());
        bool SingleUse(ModuleBurnout b)=>b.RuleVersion==NativeEmergencyHull.Policy||b.RuleVersion==NativeBreachControl.Policy;
        var singleUseBurns=w.ModuleBurnouts.Where(SingleUse).ToArray();
        foreach(var time in heatGroups.Keys.Concat(singleUseBurns.Select(b=>b.TimeUs)).Distinct().Order()){
            probe.TimeUs=time;foreach(var s in probe.Ships.Where(s=>s.RackHeat.Count!=0)){var heat=HeatAt(w,s,time);s.RackHeat.Clear();foreach(var p in heat)s.RackHeat.Add(p.Key,p.Value);}
            repairs.ApplyBefore(probe,time,w.ThermalDamageRolls.Where(r=>r.TimeUs==time).Select(r=>r.Sequence).Concat(singleUseBurns.Where(b=>b.TimeUs==time).Select(b=>b.Sequence)).DefaultIfEmpty(0).Min());
            var expected=Sample(probe,heatGroups.GetValueOrDefault(time)??[]);var actual=w.ThermalDamageRolls.Where(r=>r.TimeUs==time).OrderBy(r=>r.Sequence).ToArray();Check(expected.Count==actual.Length);count+=actual.Length;
            var before=w.WeaponHeatCycles.Where(c=>c.Status=="completed"&&c.EndedAtUs==time).Select(c=>c.EndSequence!.Value).DefaultIfEmpty(0).Max();
            for(var i=0;i<actual.Length;i++){var r=actual[i];Check(r.Sequence>before&&Wire.Hash(r with{Sequence=0})==Wire.Hash(expected[i]));before=r.Sequence;Apply(probe,r);}
            var burned=Burnouts(probe);var records=w.ModuleBurnouts.Where(b=>b.TimeUs==time&&!SingleUse(b)).OrderBy(b=>b.Sequence).ToArray();Check(burned.Count==records.Length);burnCount+=records.Length;
            for(var i=0;i<records.Length;i++){var b=records[i];Check(b.RuleVersion==RuleVersion&&b.Sequence>before&&b.ShipId==burned[i].Ship.Id&&b.ModuleId==burned[i].Module);before=b.Sequence;Burn(probe,b);}
            foreach(var b in singleUseBurns.Where(b=>b.TimeUs==time).OrderBy(b=>b.Sequence)){
                var ship=probe.Ships.Single(s=>s.Id==b.ShipId);
                Check(b.Sequence>before&&!IsBurned(ship,b.ModuleId));before=b.Sequence;
                if(b.RuleVersion==NativeEmergencyHull.Policy)NativeEmergencyHull.ApplyBurnout(probe,b);else NativeBreachControl.ApplyBurnout(probe,b);
                burnCount++;
            }
            Check(w.WeaponHeatCycles.Where(c=>c.StartedAtUs==time).All(c=>c.ActivationSequence>before));
        }
        Check(count==w.ThermalDamageRolls.Count&&burnCount==w.ModuleBurnouts.Count);
        repairs.ApplyBefore(probe,w.TimeUs,long.MaxValue);
        foreach(var s in w.Ships){Check(Wire.Hash(s.ModuleThermal)==Wire.Hash(probe.Ships.Single(p=>p.Id==s.Id).ModuleThermal));foreach(var b in w.ModuleBurnouts.Where(b=>b.ShipId==s.Id)){
            var a=s.Abilities.SingleOrDefault(a=>a.Id==b.ModuleId);var expectedReady=b.PaidReadyAtUs;
            if(a?.ShipJump is not null&&w.ShipJumps?.LastOrDefault(j=>j.SourceId==s.Id&&j.AbilityId==a.Id) is {Status:"cancelled"} jump&&jump.EndedAtUs==b.TimeUs){
                // Burnout records the pre-termination clock; MJD then anchors cooldown at actual termination.
                Check(jump.ActivationSequence<b.Sequence&&b.PaidReadyAtUs==checked(jump.DueAtUs+jump.Settings.ReactivationDelayUs));
                expectedReady=jump.ReactivationReadyAtUs;
            }
            Check(a is null?b.ActivationCount is null&&b.PaidReadyAtUs is null:!a.Active&&a.Retry is null&&a.Reload.DueAtUs is null&&a.ChargeChangeId is null&&a.Activations==b.ActivationCount&&a.ReadyAtUs==expectedReady);
            Check(w.WeaponHeatCycles.Where(c=>c.ShipId==s.Id&&c.AbilityId==b.ModuleId).All(c=>c.ActivationSequence<b.Sequence&&c.StartedAtUs<=b.TimeUs&&(c.Status=="cancelled"?c.EndedAtUs<=b.TimeUs:c.DueAtUs<=b.TimeUs)));
        }}
    }
}
