using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record WeaponHeatBinding(EveHeatInput Heat,Dictionary<string,Dictionary<string,EveOverloadGraphInput>> Variants)
{
    public string RuleVersion { get; init; }=WeaponOverload.RuleVersion;
    public ThermalDamageBinding? ThermalDamage { get; init; }
    public bool ThermalDamageSupported=>ThermalDamage is not null;
}
public sealed record WeaponOverloadState(bool Requested,bool Applied);
public sealed record OverloadRequest(string ShipId,string AbilityId,bool Requested,long TimeUs,long Sequence);
public sealed record WeaponHeatCycle(string ShipId,string AbilityId,string ChargeKey,long ActivationSequence,long StartedAtUs,long DueAtUs,bool Overheated,double GenerationRate)
{
    public string RuleVersion { get; init; }=WeaponOverload.RuleVersion;
    public string Status { get; set; }="pending";
    public long? EndedAtUs { get; set; }
    public long? EndSequence { get; set; }
}
public sealed record WeaponHeatView(string ShipId,Dictionary<string,double> RackFractions,bool ThermalDamageSupported=false);
public static class WeaponOverload
{
    public const string RuleVersion="paid-module-overload-experiment-v7";
    public static string VariantKey(int? type)=>type is int id?EveAmmoCargo.PoolKey(id):"none";
    public static string Rack(AbilityState a)=>a.Effects.Any(p=>p.Emitter is not null||p.FocusedInterdiction is not null)||a.Turret is not null||NativeVorton.Is(a)||a.Mechanism is "missile" or "pulse"||a.Energy is not null||a.Repair?.Targeting=="remote"?"high":PropulsionSystem.IsPropulsion(a)||a.Mechanism=="effect"||a.Effects.Any(p=>p.LocalSensorBoost||p.LocalWeaponBoost||p.Channel is EffectChannel.ShieldEm or EffectChannel.ShieldExplosive or EffectChannel.ShieldKinetic or EffectChannel.ShieldThermal)?"mid":NativeReactiveArmor.Is(a)||a.Effects.Any(p=>p.Channel is EffectChannel.ArmorEm or EffectChannel.ArmorExplosive or EffectChannel.ArmorKinetic or EffectChannel.ArmorThermal)?"low":a.Repair?.Layer switch{"shield"=>"mid","armor"=>"low",_=>throw new EngineException("WEAPON_HEAT_BINDING","Module heat rack is not supported.")};
    public static string Key(AbilityState a,WeaponHeatBinding binding,ShipState? ship=null)=>ship?.ScriptSelections.GetValueOrDefault(a.Id)??a.ReloadSettings?.CargoKey??VariantKey(CrystalSwitching.SelectedType(ship,a.Id,binding.Heat.Request.Items.Single(i=>i.Id==a.Id).ChargeTypeId));
    public static HashSet<string> VariantKeys(NativeMotionBinding native,string id,string fallback)=>native.CrystalInventory?.Variants.TryGetValue(id,out var crystals)==true?crystals.Keys.Select(t=>EveAmmoCargo.PoolKey(t)).ToHashSet(StringComparer.Ordinal):native.ChargeVariants.TryGetValue(id,out var charges)?charges.Variants.Keys.ToHashSet(StringComparer.Ordinal):native.ScriptVariants.TryGetValue(id,out var scripts)?scripts.Variants.Keys.ToHashSet(StringComparer.Ordinal):new HashSet<string>{fallback};
    public static DogmaGraph VariantGraph(NativeMotionBinding native,string id,string key)=>native.CrystalInventory?.Variants.TryGetValue(id,out var crystals)==true?EveChargeGraph.ApplyAll(native.Snapshot.Graph,crystals.Single(p=>EveAmmoCargo.PoolKey(p.Key)==key).Value.Patches):native.ChargeVariants.TryGetValue(id,out var charges)?EveChargeGraph.Apply(native.Snapshot.Graph,charges.Variants[key].Patch):native.ScriptVariants.TryGetValue(id,out var scripts)?scripts.Variants[key].Apply(native.Snapshot.Graph):native.Snapshot.Graph;
    static WeaponHeatBinding? Binding(WorldState w,string ship)=>w.FittingGraphs.GetValueOrDefault(ship)?.WeaponHeat;
    public static void Initialize(NativeMotionBinding native,ShipState ship){
        if(native.WeaponHeat is not {} b)return;
        var h=b.Heat;
        if(b.RuleVersion!=RuleVersion||h.RuleVersion!=EveHeat.RuleVersion||h.Source!=native.Snapshot.Source||h.FitHash!=native.Snapshot.FitHash||Wire.Hash(h.Request)!=h.FitHash||h.ThermodynamicsLevel!=h.Request.Skills.GetValueOrDefault(28164)||h.ThermodynamicsLevel<1||b.Variants.Count is <1 or >32||h.Racks.Count!=3)
            throw new EngineException("WEAPON_HEAT_BINDING","Fixed trained heat input and bounded weapon registry required.");
        var eval=new DogmaEvaluator(native.Snapshot.Graph);
        void Trace(DogmaTrace t){if(!DogmaTraceComparison.Exact(eval.Evaluate(t.Key[..t.Key.LastIndexOf('/' )],t.AttributeId),t))throw new EngineException("WEAPON_HEAT_BINDING","Heat trace differs from native graph.");}
        Trace(h.GenerationMultiplier);Trace(h.RigSlots);if(h.GenerationMultiplier.Key!="ship/1224"||h.RigSlots.Key!="ship/1137")throw new EngineException("WEAPON_HEAT_BINDING","Heat source attribute identities required.");
        foreach(var (name,count,cap,loss,atten) in new[]{("high",14,1178,1179,1259),("mid",13,1199,1196,1261),("low",12,1200,1198,1262)}){
            var rack=h.Racks.Single(r=>r.Name==name);foreach(var t in new[]{rack.SlotCount,rack.Capacity,rack.Dissipation,rack.Attenuation})Trace(t);
            if(rack.SlotCount.Key!="ship/"+count||rack.Capacity.Key!="ship/"+cap||rack.Dissipation.Key!="ship/"+loss||rack.Attenuation.Key!="ship/"+atten||rack.Capacity.Value!=100||rack.Slots.Count!=rack.SlotCount.Value||!rack.Slots.Select(s=>s.Index).SequenceEqual(Enumerable.Range(0,rack.Slots.Count)))throw new EngineException("WEAPON_HEAT_BINDING","Normalized official rack topology required.");
            foreach(var slot in rack.Slots.Where(s=>s.Module is not null)){var m=slot.Module!;var item=h.Request.Items.Single(i=>i.Id==m.Id);if(item.TypeId!=m.TypeId||item.SlotIndex!=slot.Index||m.Online!=item.Online||m.Active!=item.Active||m.Overheated!=item.Overheated||m.StructureCapacity.Key!="module."+m.Id+"/9"||m.GenerationCoefficient is {} generation&&generation.Key!="module."+m.Id+"/1180"||m.DamagePerSuccessfulRoll is {} damage&&damage.Key!="module."+m.Id+"/1211")throw new EngineException("WEAPON_HEAT_BINDING","Module topology or heat attribute identity differs.");Trace(m.StructureCapacity);if(m.GenerationCoefficient is {} g)Trace(g);if(m.DamagePerSuccessfulRoll is {} d)Trace(d);}
            ship.RackHeat.Add(name,new(0,0,false,0,rack.Dissipation.Value));
        }
        foreach(var (id,variants) in b.Variants){
            var a=ship.Abilities.SingleOrDefault(a=>a.Id==id);var module=a is null?null:h.Racks.Single(r=>r.Name==Rack(a)).Slots.SingleOrDefault(s=>s.Module?.Id==id)?.Module;
            if(a is null||a.Turret is null&&a.Mechanism!="missile"&&!NativeVorton.Is(a)&&a.Energy is null&&a.Repair is null&&!PropulsionSystem.IsPropulsion(a)&&!NativeModuleEffects.Manages(native,a.Id)&&!NativeSmartbomb.Manages(native,a.Id)||module is null||!module.Online||module.GenerationCoefficient is null||module.OverloadEffectIds.Count==0||variants.Count is <1 or >16||!variants.ContainsKey(Key(a,b,ship)))throw new EngineException("WEAPON_HEAT_BINDING","Online overload-capable weapon, repair, capacitor, propulsion, targeted EWAR or intrinsic local module required.");
            var keys=VariantKeys(native,id,Key(a,b,ship));
            if(!keys.SetEquals(variants.Keys))throw new EngineException("WEAPON_HEAT_BINDING","Every registered ammunition or script choice requires its overload variant.");
            foreach(var (key,p) in variants){
                var expected=h.Request with{Items=h.Request.Items.Select(i=>i.Id==id?i with{ChargeTypeId=p.Request.Items.Single(x=>x.Id==id).ChargeTypeId}:i).ToList()};
                if(p.RuleVersion!=EveOverloadGraph.RuleVersion||p.Source!=h.Source||p.ModuleId!=id||!p.Overheated||p.BaseFitHash!=Wire.Hash(expected)||Wire.Hash(p.Request)!=p.BaseFitHash||VariantKey(expected.Items.Single(i=>i.Id==id).ChargeTypeId)!=key)throw new EngineException("WEAPON_HEAT_BINDING","Overload variant identity differs.");
                var graph=VariantGraph(native,id,key);
                var hot=EveOverloadGraph.ApplyAll(graph,[p.Patch]);var e=new DogmaEvaluator(hot);foreach(var t in p.After.Attributes.Values){if(!DogmaTraceComparison.Exact(e.Evaluate(t.Key[..t.Key.LastIndexOf('/' )],t.AttributeId),t))throw new EngineException("WEAPON_HEAT_BINDING","Overload projection differs from native graph.");}
                if(p.ChangedAttributes.Any(k=>!k.StartsWith("module."+id+"/",StringComparison.Ordinal)&&!k.StartsWith("charge."+id+"/",StringComparison.Ordinal)))throw new EngineException("WEAPON_HEAT_BINDING","Weapon overload must not change another item.");
            }
            ship.WeaponOverload.Add(id,new(false,false));
        }
        ModuleThermal.Initialize(native,ship);
    }
    public static DogmaGraph Overlay(ShipState ship,NativeMotionBinding native,DogmaGraph graph)=>native.WeaponHeat is not {} b?graph:EveOverloadGraph.ApplyAll(graph,ship.WeaponOverload.Where(p=>p.Value.Applied&&!ModuleThermal.IsBurned(ship,p.Key)).OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>b.Variants[p.Key][Key(ship.Abilities.Single(a=>a.Id==p.Key),b,ship)].Patch));
    public static void Select(WorldState w){foreach(var s in w.Ships)foreach(var (id,state) in s.WeaponOverload.ToArray())if(!DroneSystem.InSpace(s)||ModuleThermal.IsBurned(s,id)||s.Abilities.Single(a=>a.Id==id).ReadyAtUs<=w.TimeUs||w.WeaponHeatCycles.LastOrDefault(c=>c.ShipId==s.Id&&c.AbilityId==id)?.Status!="pending")s.WeaponOverload[id]=state with{Applied=DroneSystem.InSpace(s)&&!ModuleThermal.IsBurned(s,id)&&state.Requested};}
    public static string? Request(WorldState w,ShipState s,AbilityState? a,bool? requested,out OverloadRequest? change){
        change=null;if(requested==true&&NaniteRepairSystem.Pending(w,s.Id))return "NANITE_REPAIR_BLOCKS_OVERHEAT";if(a is not null&&ModuleThermal.IsBurned(s,a.Id))return "MODULE_BURNED_OUT";if(a is null||!s.WeaponOverload.TryGetValue(a.Id,out var state))return "WEAPON_OVERLOAD_NOT_REGISTERED";if(requested is null)return "OVERLOAD_STATE_REQUIRED";
        if(w.OverloadRequests.Count>=10000)return "OVERLOAD_HISTORY_LIMIT";
        change=new(s.Id,a.Id,requested.Value,w.TimeUs,w.EventSequence+1);w.OverloadRequests.Add(change);s.WeaponOverload[a.Id]=state with{Requested=requested.Value};return null;
    }
    public static WeaponHeatCycle? Start(WorldState w,ShipState s,AbilityState a,long sequence){
        if(Binding(w,s.Id) is not {} b||!s.WeaponOverload.TryGetValue(a.Id,out var state))return null;
        if(w.WeaponHeatCycles.Count>=50000)throw new EngineException("WEAPON_HEAT_BUDGET","Weapon heat history limit reached.");
        var m=b.Heat.Racks.SelectMany(r=>r.Slots).Single(x=>x.Module?.Id==a.Id).Module!;
        var c=new WeaponHeatCycle(s.Id,a.Id,Key(a,b,s),sequence,w.TimeUs,a.ReadyAtUs,state.Applied,state.Applied?b.Heat.GenerationMultiplier.Value*m.GenerationCoefficient!.Value:0);w.WeaponHeatCycles.Add(c);return c;
    }
    public static IEnumerable<WeaponHeatCycle> Due(WorldState w)=>w.WeaponHeatCycles.Where(c=>c.Status=="pending"&&c.DueAtUs<=w.TimeUs).OrderBy(c=>c.ActivationSequence).ToArray();
    static EffectState? Inhibition(WorldState w,WeaponHeatCycle c)=>w.Effects.SingleOrDefault(e=>e.SourceId==c.ShipId&&e.AbilityId==c.AbilityId&&e.Channel==EffectChannel.Propulsion&&e.CauseId==c.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)&&e.Status=="ended"&&e.EndReason=="PROPULSION_INHIBITED");
    static long AvailableAt(WorldState w,WeaponHeatCycle c)=>c.Status=="cancelled"&&Inhibition(w,c) is {} e?e.EndedAtUs!.Value:c.DueAtUs;
    public static IEnumerable<WeaponHeatCycle> Cancelled(WorldState w)=>w.WeaponHeatCycles.Where(c=>c.Status=="pending"&&(!DroneSystem.InSpace(w.Ships.Single(s=>s.Id==c.ShipId))||ModuleThermal.IsBurned(w.Ships.Single(s=>s.Id==c.ShipId),c.AbilityId)||Inhibition(w,c) is not null)).OrderBy(c=>c.ActivationSequence).ToArray();
    public static void Finish(WorldState w,WeaponHeatCycle c,long sequence,bool cancel){c.Status=cancel?"cancelled":"completed";c.EndedAtUs=w.TimeUs;c.EndSequence=sequence;}
    static double Rate(WorldState w,string ship,EveHeatRack rack)=>w.WeaponHeatCycles.Where(c=>c.ShipId==ship&&c.Status=="pending"&&rack.Slots.Any(s=>s.Module?.Id==c.AbilityId)).OrderBy(c=>c.AbilityId,StringComparer.Ordinal).Sum(c=>c.GenerationRate);
    public static void Reconcile(WorldState w){foreach(var s in w.Ships)if(Binding(w,s.Id) is {} b)foreach(var r in b.Heat.Racks){var rate=Rate(w,s.Id,r);s.RackHeat[r.Name]=HeatMath.Change(s.RackHeat[r.Name],w.TimeUs,rate>0,rate,r.Dissipation.Value);}Select(w);}
    public static IReadOnlyList<WeaponHeatView> View(WorldState w,string team)=>w.Ships.Where(s=>s.Team==team&&s.RackHeat.Count!=0).Select(s=>new WeaponHeatView(s.Id,s.RackHeat.ToDictionary(p=>p.Key,p=>p.Value.At(w.TimeUs),StringComparer.Ordinal),Binding(w,s.Id)?.ThermalDamage is not null)).ToArray();
    public static WorldState Historical(WorldState w,long sequence)=>w.WeaponHeatCycles.Count==0&&w.OverloadRequests.Count==0?w:w with{Ships=w.Ships.Select(s=>s.WeaponOverload.Count==0?s:s with{WeaponOverload=s.WeaponOverload.ToDictionary(p=>p.Key,p=>{
        var c=w.WeaponHeatCycles.Where(c=>c.ShipId==s.Id&&c.AbilityId==p.Key&&c.ActivationSequence<=sequence).OrderBy(c=>c.ActivationSequence).LastOrDefault();var requested=w.OverloadRequests.Where(r=>r.ShipId==s.Id&&r.AbilityId==p.Key&&r.Sequence<sequence).OrderBy(r=>r.Sequence).LastOrDefault()?.Requested??false;var hot=c is not null&&(c.EndSequence is null||c.EndSequence>=sequence)?c.Overheated:requested;return new WeaponOverloadState(requested,hot);
    },StringComparer.Ordinal)}).ToList()};
    public static WorldState PaidContext(WorldState w,string shipId,string abilityId,long activation){
        var ship=w.Ships.Single(s=>s.Id==shipId);if(!ship.WeaponOverload.ContainsKey(abilityId))return w;
        var cycle=w.WeaponHeatCycles.SingleOrDefault(c=>c.ShipId==shipId&&c.AbilityId==abilityId&&c.ActivationSequence==activation)??throw new EngineException("REPAIR_HEAT_SAMPLE","Paid module heat sample required.");
        var states=new Dictionary<string,WeaponOverloadState>(ship.WeaponOverload,StringComparer.Ordinal){[abilityId]=ship.WeaponOverload[abilityId] with{Applied=cycle.Overheated}};
        return w with{Ships=w.Ships.Select(s=>s.Id==shipId?s with{WeaponOverload=states}:s).ToList()};
    }
    public static void Validate(WorldState w){
        void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool valid){if(!valid)throw new EngineException("CHECKPOINT_WEAPON_HEAT","Invalid overload request, paid cycle or heat anchor history.");}
        Require(w.OverloadRequests is not null&&w.WeaponHeatCycles is not null&&w.OverloadRequests.Count<=10000&&w.WeaponHeatCycles.Count<=50000);
        var sequences=w.OverloadRequests!.Select(r=>r.Sequence).Concat(w.WeaponHeatCycles!.SelectMany(c=>c.EndSequence is long end?new[]{c.ActivationSequence,c.ActivationSequence+1,end}:new[]{c.ActivationSequence,c.ActivationSequence+1})).ToArray();
        Require(sequences.All(s=>s>0&&s<=w.EventSequence)&&sequences.Distinct().Count()==sequences.Length);
        foreach(var r in w.OverloadRequests)Require(Binding(w,r.ShipId)?.Variants.ContainsKey(r.AbilityId)==true&&r.TimeUs>=0&&r.TimeUs<=w.TimeUs);
        foreach(var c in w.WeaponHeatCycles)Require(Binding(w,c.ShipId)?.Variants.ContainsKey(c.AbilityId)==true);
        foreach(var s in w.Ships){
            var b=Binding(w,s.Id);Require(s.WeaponOverload is not null&&s.RackHeat is not null);
            if(b is null){Require(s.WeaponOverload!.Count==0&&s.RackHeat!.Count==0);continue;}
            Require(s.WeaponOverload!.Keys.Order().SequenceEqual(b.Variants.Keys.Order())&&s.RackHeat!.Keys.Order().SequenceEqual(b.Heat.Racks.Select(r=>r.Name).Order()));
            foreach(var (id,state) in s.WeaponOverload){
                var requests=w.OverloadRequests.Where(r=>r.ShipId==s.Id&&r.AbilityId==id).OrderBy(r=>r.Sequence).ToArray();
                Require(requests.Select(r=>r.TimeUs).SequenceEqual(requests.Select(r=>r.TimeUs).Order()));
                var cycles=w.WeaponHeatCycles.Where(c=>c.ShipId==s.Id&&c.AbilityId==id).OrderBy(c=>c.ActivationSequence).ToArray();var a=s.Abilities.Single(a=>a.Id==id);
                Require(cycles.LongLength==a.Activations&&a.ReadyAtUs==(cycles.LastOrDefault() is {} last?AvailableAt(w,last):0));long available=0;long priorEnd=0;
                foreach(var c in cycles){
                    var request=requests.LastOrDefault(r=>r.Sequence<c.ActivationSequence);var module=b.Heat.Racks.SelectMany(r=>r.Slots).Single(x=>x.Module?.Id==id).Module!;
                    Require(c.RuleVersion==RuleVersion&&b.Variants[id].ContainsKey(c.ChargeKey)&&c.ActivationSequence>priorEnd&&c.StartedAtUs>=available&&c.StartedAtUs<=w.TimeUs&&c.DueAtUs-c.StartedAtUs is >=1000 and <=3600_000_000L&&c.Overheated==(request?.Requested??false)&&(request is null||request.TimeUs<=c.StartedAtUs));
                    Require(c.GenerationRate==(c.Overheated?b.Heat.GenerationMultiplier.Value*module.GenerationCoefficient!.Value:0));
                    var historical=ChargeSwitching.Template(w,s,a,c.ActivationSequence);Require(c.ChargeKey==(CrystalSwitching.Manages(s,id)?VariantKey(CrystalSwitching.SelectedType(s,id,b.Heat.Request.Items.Single(i=>i.Id==id).ChargeTypeId,c.ActivationSequence)):ScriptSwitching.SelectedAt(w,s,id,c.ActivationSequence)??Key(historical,b)));
                    var inhibition=Inhibition(w,c);
                    if(inhibition is not null)Require(c.Status=="cancelled"&&inhibition.EndedAtUs==c.EndedAtUs&&inhibition.EndEventSequence<c.EndSequence&&inhibition.ExpiresAtUs==c.DueAtUs);
                    if(c.Status=="pending"){Require(c.EndedAtUs is null&&c.EndSequence is null&&c.DueAtUs>w.TimeUs&&DroneSystem.InSpace(s)&&!ModuleThermal.IsBurned(s,id));priorEnd=long.MaxValue;}
                    else{Require(c.EndSequence>c.ActivationSequence+1&&c.EndedAtUs>=c.StartedAtUs&&c.EndedAtUs<=w.TimeUs&&(c.Status=="completed"?c.EndedAtUs==c.DueAtUs:c.Status=="cancelled"&&c.EndedAtUs<c.DueAtUs&&(!DroneSystem.InSpace(s)&&s.SpatialPresence=="local"||ModuleThermal.IsBurned(s,id)||inhibition is not null||SpatialTransit.DepartedAt(w,s.Id,c.EndedAtUs,c.EndSequence))));priorEnd=c.EndSequence!.Value;}
                    available=AvailableAt(w,c);
                }
                var pending=cycles.LastOrDefault(c=>c.Status=="pending");Require(state.Requested==(requests.LastOrDefault()?.Requested??false)&&state.Applied==(DroneSystem.InSpace(s)&&!ModuleThermal.IsBurned(s,id)&&(pending?.Overheated??state.Requested)));
            }
            var shipCycles=w.WeaponHeatCycles.Where(c=>c.ShipId==s.Id).ToArray();
            var times=shipCycles.SelectMany(c=>c.EndedAtUs is long end?new[]{c.StartedAtUs,end}:new[]{c.StartedAtUs}).Append(w.TimeUs).Distinct().Order().ToArray();
            foreach(var rack in b.Heat.Racks){
                var anchor=new HeatAnchor(0,0,false,0,rack.Dissipation.Value);
                foreach(var time in times){var rate=shipCycles.Where(c=>c.StartedAtUs<=time&&(c.EndedAtUs is null||c.EndedAtUs>time)&&rack.Slots.Any(x=>x.Module?.Id==c.AbilityId)).OrderBy(c=>c.AbilityId,StringComparer.Ordinal).Sum(c=>c.GenerationRate);anchor=HeatMath.Change(anchor,time,rate>0,rate,rack.Dissipation.Value);}
                Require(Wire.Hash(anchor)==Wire.Hash(s.RackHeat![rack.Name]));
            }
        }
    }
}
