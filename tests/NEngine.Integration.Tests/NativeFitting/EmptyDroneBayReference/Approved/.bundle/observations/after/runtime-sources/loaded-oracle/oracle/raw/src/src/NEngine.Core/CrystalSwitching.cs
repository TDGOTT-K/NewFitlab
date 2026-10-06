using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CrystalInventoryView(string ShipId,CrystalInventoryState Inventory,IReadOnlyList<CrystalExchangeReservation> Pending,
    Dictionary<string,int> SelectedTypes,Dictionary<string,List<int>> CompatibleTypes)
{ public Dictionary<string,CrystalSlotTiming> SlotTiming {get;init;}=[]; }
public sealed record CrystalSlotTiming(long ExchangeDurationUs,long PaidCycleReadyAtUs,long CompletionFloorAtUs,string RuleVersion);

public static class CrystalSwitching
{
    public static IReadOnlyList<CrystalInventoryView> Observe(WorldState w,string team)=>w.Ships.Where(s=>s.Team==team&&s.CrystalLedger is not null).Select(s=>{
        var source=Source(w,s)!;var ledger=s.CrystalLedger!;
        return new CrystalInventoryView(s.Id,Wire.Clone(ledger.Schedule.Inventory),ledger.Schedule.Pending.Values.OrderBy(p=>p.Id,StringComparer.Ordinal).Select(Wire.Clone).ToArray(),
            Selections(source,ledger),source.Binding.Slots.ToDictionary(p=>p.Key,p=>p.Value.CompatibleTypes.Order().ToList())){
                SlotTiming=source.Binding.Slots.ToDictionary(p=>p.Key,p=>new CrystalSlotTiming(p.Value.DurationUs,ledger.ReadyAtUs[p.Key],
                    CrystalExchangeSchedule.CompletionFloorAtUs(w.TimeUs,ledger.ReadyAtUs[p.Key],p.Value.DurationUs),CrystalExchangeSchedule.RuleVersion))};
    }).ToArray();
    public static int? SelectedType(ShipState? ship,string module,int? initial,long sequence=long.MaxValue)
    {
        if(ship?.CrystalLedger is not {} ledger||!Manages(ship,module))return initial;
        var selected=initial;var requests=new Dictionary<string,CrystalExchangeRequest>();
        foreach(var entry in ledger.Entries.Where(e=>e.Sequence<sequence)){
            if(entry.Request is {} request)requests.Add(request.Id,request);
            if(entry.Resolution is {Cancelled:false} resolution&&requests[resolution.Id].Destinations.TryGetValue(module,out var id)&&id is not null)
                selected=ledger.Schedule.Inventory.Items[id].Crystal.TypeId;
        }
        return selected;
    }
    public static EveCrystalBattleInventoryInput? Source(WorldState world,ShipState ship)=>world.FittingGraphs.GetValueOrDefault(ship.Id)?.CrystalInventory;
    public static bool Manages(ShipState ship,string module)=>ship.CrystalLedger?.Activations.ContainsKey(module)==true;
    public static void Initialize(WorldState world,ShipState ship)
    {
        if(Source(world,ship) is not {} source)return;
        var native=world.FittingGraphs[ship.Id];
        if(ship.Abilities.Any(a=>a.ReloadSettings is not null&&(a.ReloadSettings.CargoKey is null||a.Reload.Reserve!=0)))
            throw new EngineException("NATIVE_CRYSTAL_SHARED_CARGO","Consumable weapons sharing a physical crystal hold require explicit typed shared ammunition pools.");
        if(source.Source!=native.Snapshot.Source||source.FitHash!=native.Snapshot.FitHash)
            throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Physical stock differs from native fitting source.");
        foreach(var (module,slot) in source.Binding.Slots){
            var mounted=source.Binding.InitialInventory.Items.Values.SingleOrDefault(i=>i.ModuleId==module);
            var a=ship.Abilities.SingleOrDefault(a=>a.Id==module);
            if(a?.Crystal is null||mounted is null||a.Crystal!=mounted.Crystal||a.CrystalWear!=mounted.Wear
                ||native.ChargeVariants.ContainsKey(module)||native.ScriptVariants.ContainsKey(module))
                throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Mounted crystal and actual weapon must match the physical roster.");
            foreach(var type in slot.CompatibleTypes){
                var variant=source.Variants[module][type];
                if(variant.ExchangeDurationUs[module]!=slot.DurationUs||variant.Source!=source.Source||variant.BaseFitHash!=source.FitHash)
                    throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Crystal variant source or timing changed.");
                var graph=EveChargeGraph.ApplyAll(native.Snapshot.Graph,variant.Patches);var eval=new DogmaEvaluator(graph);
                foreach(var key in variant.SelectedEvaluationKeys){var split=key.LastIndexOf('/');eval.Evaluate(key[..split],int.Parse(key[(split+1)..],System.Globalization.CultureInfo.InvariantCulture));}
                if(Wire.Hash(eval.Traces())!=variant.SelectedTracesHash)throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Crystal variant no longer reproduces its source graph.");
            }
        }
        if(!source.Stock.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(source.Binding.InitialInventory.Items.Keys))throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Physical source roster changed.");
        foreach(var (id,item) in source.Binding.InitialInventory.Items){
            if(!source.Stock.TryGetValue(id,out var stock)||stock.Item!=item||stock.WearInput.Source!=source.Source with{RuleVersion=EveCrystalWearExperiment.InputRule})
                throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Physical crystal origin differs from registered stock.");
            var variant=source.Variants.Values.SelectMany(v=>v).First(p=>p.Key==item.Crystal.TypeId).Value;
            var charge=variant.Patches.Single().After;var evaluator=new DogmaEvaluator(EveChargeGraph.ApplyAll(native.Snapshot.Graph,variant.Patches));
            double Read(int attribute,int unit){var trace=evaluator.Evaluate(charge.Id,attribute);if(trace.UnitId!=unit||!charge.Attributes.ContainsKey(attribute))throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Explicit crystal attributes required.");return trace.Value;}
            var settings=new CrystalWearSettings(Read(786,137)==1,(decimal)Read(9,113),Read(783,127),(decimal)Read(784,113));
            if(settings!=item.Crystal.Settings||Read(786,137) is not(0 or 1)||(decimal)Read(161,9)!=item.Volume)
                throw new EngineException("NATIVE_CRYSTAL_REGISTRY","Crystal volume or durability differs from its selected native graph.");
        }
        ship.CrystalLedger=CrystalBattleLedger.Create(source.Binding);
        if(!CrystalBattleCargo.Inspect(source,world,ship,ship.CrystalLedger).Fits)throw new EngineException("CRYSTAL_CARGO_OVERFLOW","Initial ammunition and physical crystals exceed shared hold capacity.");
    }
    public static Dictionary<string,int> Selections(EveCrystalBattleInventoryInput source,CrystalBattleLedgerState ledger)
    {
        var selected=source.Binding.InitialInventory.Items.Values.Where(i=>i.ModuleId is not null).ToDictionary(i=>i.ModuleId!,i=>i.Crystal.TypeId,StringComparer.Ordinal);
        var requests=new Dictionary<string,CrystalExchangeRequest>(StringComparer.Ordinal);
        foreach(var row in ledger.Entries){
            if(row.Request is {} request)requests.Add(request.Id,request);
            if(row.Resolution is {Cancelled:false} resolution)foreach(var (module,id) in requests[resolution.Id].Destinations)
                if(id is not null)selected[module]=source.Binding.InitialInventory.Items[id].Crystal.TypeId;
        }
        return selected;
    }
    public static DogmaGraph Graph(WorldState world,ShipState ship,DogmaGraph graph)
    {
        if(Source(world,ship) is not {} source)return graph;
        return EveChargeGraph.ApplyAll(graph,Selections(source,ship.CrystalLedger!).OrderBy(p=>p.Key,StringComparer.Ordinal).SelectMany(p=>source.Variants[p.Key][p.Value].Patches));
    }
    public static string? Failure(ShipState ship,AbilityState a)
    {
        if(!Manages(ship,a.Id))return CrystalRuntime.Failure(a);
        var ledger=ship.CrystalLedger!;
        if(ledger.Schedule.Pending.Values.Any(p=>p.Destinations.ContainsKey(a.Id)))return "CRYSTAL_EXCHANGE_IN_PROGRESS";
        var item=ledger.Schedule.Inventory.Items.Values.SingleOrDefault(i=>i.ModuleId==a.Id);
        return item is null?"CRYSTAL_NOT_MOUNTED":item.Wear.Cycles>=CrystalWear.MaximumCycles?"CRYSTAL_CYCLE_BUDGET":null;
    }
    public static CrystalWearSample? Fired(WorldState world,ShipState ship,AbilityState a,long activation)
    {
        if(!Manages(ship,a.Id))return CrystalRuntime.Fired(a,world.Seed);
        var shot=CrystalBattleLedger.Fire(ship.CrystalLedger!,activation,world.TimeUs,a.Id,a.Activations,a.ReadyAtUs-world.TimeUs,world.Seed);
        a.CrystalWear=ship.CrystalLedger!.Schedule.Inventory.Items[shot.CrystalId].Wear;
        if(shot.Sample.Destroyed){a.Active=false;a.Retry=null;}
        return shot.Sample;
    }
    public static string? Start(WorldState world,ShipState ship,Intent intent,ScriptSubmission submission)
    {
        var source=Source(world,ship);
        if(source is null||ship.CrystalLedger is null)return "CRYSTAL_EXCHANGE_NOT_REGISTERED";
        if(intent.CrystalDestinations is null||intent.CrystalInventoryRevision is null)return "CRYSTAL_EXCHANGE_INPUT";
        if(intent.CrystalDestinations.Keys.Any(m=>ModuleThermal.IsBurned(ship,m)))return "MODULE_BURNED_OUT";
        CrystalExchangeReservation reservation;
        try{reservation=CrystalBattleCargo.Start(source,world,ship,ship.CrystalLedger,world.EventSequence+1,"crystal."+(world.EventSequence+1),intent.CrystalInventoryRevision.Value,intent.CrystalDestinations);}
        catch(EngineException e){return e.Code;}
        CrystalLifecycles.Start(world,ship,reservation,submission,intent);
        foreach(var a in ship.Abilities.Where(a=>intent.CrystalDestinations.ContainsKey(a.Id))){a.Active=false;a.Retry=null;}
        return null;
    }
    public static void Finish(WorldState world,ShipState ship,string id,bool cancel,string? reason=null,ScriptSubmission? trigger=null,Intent? intent=null)
    {
        var source=Source(world,ship)!;var candidate=Wire.Clone(ship.CrystalLedger!);
        var affected=candidate.Schedule.Pending[id].Destinations.Keys.ToHashSet(StringComparer.Ordinal);
        CrystalBattleCargo.Finish(source,world,ship,candidate,world.EventSequence+1,id,cancel,
            source.Binding.Slots.Keys.Where(m=>!DroneSystem.InSpace(ship)||ModuleThermal.IsBurned(ship,m)).ToHashSet(StringComparer.Ordinal));
        var selected=CrystalSelectedGraph.Before(source,world.FittingGraphs[ship.Id].Snapshot,candidate,world.Seed);
        var abilities=ship.Abilities.Select(a=>!cancel&&affected.Contains(a.Id)?CrystalSelectedGraph.Template(a,selected):a).ToList();
        // Stage graph/template work before publishing physical mounting and inventory together.
        ship.CrystalLedger=candidate;
        CrystalLifecycles.End(world,id,cancel,reason,trigger,intent);
        for(var i=0;i<abilities.Count;i++)ship.Abilities[i]=abilities[i];
    }
    public static ShipState Historical(WorldState world,ShipState ship,long sequence)
    {
        if(Source(world,ship) is not {} source)return ship;
        var selected=CrystalSelectedGraph.Before(source,world.FittingGraphs[ship.Id].Snapshot,ship.CrystalLedger!,world.Seed,sequence);
        return ship with{CrystalLedger=selected.History,Abilities=ship.Abilities.Select(a=>Manages(ship,a.Id)?CrystalSelectedGraph.Template(a,selected):a).ToList()};
    }
    public static void Validate(WorldState world,ShipState ship)
    {
        if(Source(world,ship) is not {} source){if(ship.CrystalLedger is not null)throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Unbound physical ledger.");return;}
        if(ship.CrystalLedger is not {} ledger)throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Missing physical ledger.");
        CrystalBattleLedger.Validate(source.Binding,ledger,world.Seed,ship.Abilities.Where(a=>source.Binding.Slots.ContainsKey(a.Id)).ToDictionary(a=>a.Id,a=>a.Activations));
        if(ledger.Entries.Any(e=>e.Sequence>world.EventSequence||e.TimeUs>world.TimeUs)||ledger.Schedule.Pending.Values.Any(p=>p.DueAtUs<=world.TimeUs||!DroneSystem.InSpace(ship)||p.Destinations.Keys.Any(m=>ModuleThermal.IsBurned(ship,m))))
            throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Physical history or pending exchange exceeds current world state.");
        if(!CrystalBattleCargo.Inspect(source,world,ship,ledger).Fits)throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Joint cargo reservations exceed capacity.");
        foreach(var entry in ledger.Entries.Where(e=>e.Shot is not null)){
            var shot=entry.Shot!;
            var historical=NativeDroneRuntime.Historical(world,entry.Sequence);
            historical=WeaponOverload.PaidContext(historical,ship.Id,shot.ModuleId,entry.Sequence);
            var stats=EffectSystem.Query(historical,ship.Id,false).Abilities[shot.ModuleId];
            if(stats.CycleUs!=shot.CycleUs)throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Paid cycle differs from its historical native crystal/heat graph.");
        }
        foreach(var a in ship.Abilities.Where(a=>source.Binding.Slots.ContainsKey(a.Id))){
            var item=ledger.Schedule.Inventory.Items.Values.SingleOrDefault(i=>i.ModuleId==a.Id);
            // A shattered crystal remains as the last-shot status until replacement or unload.
            if(item is null&&a.Crystal is {} last&&ledger.Schedule.Inventory.Items.TryGetValue(last.Id,out var tombstone)&&tombstone.Destroyed)item=tombstone;
            if(a.Crystal!=item?.Crystal||a.CrystalWear!=item?.Wear||a.ReadyAtUs!=ledger.ReadyAtUs[a.Id]||a.Active&&Failure(ship,a) is not null)
                throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Current weapon differs from its physical ledger.");
        }
    }
}
