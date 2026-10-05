namespace NEngine.Core;

public sealed record CrystalExchangeReservation(string Id,long StartedAtUs,long DueAtUs,
    Dictionary<string,string?> Destinations,Dictionary<string,string?> OriginalMounts,
    Dictionary<string,CrystalStockItem> ReservedItems);
public sealed record CrystalExchangeScheduleState(long TimeUs,CrystalInventoryState Inventory,
    Dictionary<string,CrystalExchangeReservation> Pending)
{
    public string RuleVersion=>CrystalExchangeSchedule.RuleVersion;
}
public sealed record ScheduledCrystalShot(CrystalExchangeScheduleState State,CrystalWearSample Sample,string CrystalId);

/// <summary>
/// Experimental timing kernel: inhibit new shots immediately, finish paid cycles, then use sourced
/// per-module exchange delays. A batch commits at the latest member completion. The simulation caller
/// owns event ordering, graph installation, capability checks and reservation history authentication.
/// </summary>
public static class CrystalExchangeSchedule
{
    public const string RuleVersion="reserved-crystal-paid-boundary-experimental-v2";
    public static long CompletionFloorAtUs(long now,long paidReadyAtUs,long durationUs){
        if(now<0||paidReadyAtUs<0||durationUs is <1 or >3_600_000_000L)
            throw new EngineException("CRYSTAL_EXCHANGE_INPUT","Explicit legal cycle boundaries and sourced positive exchange delays required.");
        try{return checked(Math.Max(now,paidReadyAtUs)+durationUs);}
        catch(OverflowException){throw new EngineException("CRYSTAL_EXCHANGE_CLOCK","Completion exceeds supported time range.");}
    }
    public static CrystalExchangeScheduleState Create(CrystalInventoryState inventory)
    {
        CrystalInventory.Validate(inventory);
        return new(0,Wire.Clone(inventory),new(StringComparer.Ordinal));
    }
    public static decimal RequiredCargoVolume(CrystalExchangeScheduleState state)
    {
        Validate(state);
        var required=state.Inventory.CargoVolume;
        foreach(var pending in state.Pending.Values){
            var old=pending.OriginalMounts.Values.Where(v=>v is not null).Select(v=>v!).ToHashSet(StringComparer.Ordinal);
            var next=pending.Destinations.Values.Where(v=>v is not null).Select(v=>v!).ToHashSet(StringComparer.Ordinal);
            var returned=old.Except(next).Sum(id=>pending.ReservedItems[id].Volume);
            var installed=next.Except(old).Sum(id=>pending.ReservedItems[id].Volume);
            // Crystals remain physically in their current locations until completion. Reserve only the
            // positive delta, independently per disjoint transaction, so every cancel/complete subset fits.
            required+=Math.Max(0,returned-installed);
        }
        return required;
    }
    static void Clock(CrystalExchangeScheduleState state,long now)
    {
        Validate(state);
        if(now<state.TimeUs||state.Pending.Values.Any(p=>p.DueAtUs<now))
            throw new EngineException("CRYSTAL_EXCHANGE_CLOCK","Time cannot reverse or skip a pending completion boundary.");
    }
    public static void Validate(CrystalExchangeScheduleState state)
    {
        if(state is null||state.TimeUs<0||state.Pending is null||state.Pending.Count>128)
            throw new EngineException("CRYSTAL_EXCHANGE_STATE","Bounded reservation state required.");
        CrystalInventory.Validate(state.Inventory);
        var modules=new HashSet<string>(StringComparer.Ordinal);var crystals=new HashSet<string>(StringComparer.Ordinal);
        foreach(var (id,p) in state.Pending){
            if(p is null||id!=p.Id||p.StartedAtUs<0||p.StartedAtUs>state.TimeUs||p.DueAtUs<=p.StartedAtUs||p.DueAtUs<state.TimeUs
                ||p.Destinations is null||p.OriginalMounts is null||p.ReservedItems is null||p.Destinations.Count is <1 or >128
                ||!p.Destinations.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(p.OriginalMounts.Keys))
                throw new EngineException("CRYSTAL_EXCHANGE_STATE","Invalid reservation clocks or mounts.");
            Fitting.FittingCompiler.CheckId(id);
            var required=p.Destinations.Values.Concat(p.OriginalMounts.Values).Where(v=>v is not null).Select(v=>v!).ToHashSet(StringComparer.Ordinal);
            if(!required.SetEquals(p.ReservedItems.Keys))throw new EngineException("CRYSTAL_EXCHANGE_STATE","Incomplete physical reservation.");
            foreach(var module in p.Destinations.Keys){
                Fitting.FittingCompiler.CheckId(module);
                if(!modules.Add(module)||state.Inventory.Items.Values.SingleOrDefault(i=>i.ModuleId==module)?.Crystal.Id!=p.OriginalMounts[module])
                    throw new EngineException("CRYSTAL_EXCHANGE_RESERVATION","Reserved mount changed or overlaps another exchange.");
            }
            foreach(var (crystal,item) in p.ReservedItems)
                if(!crystals.Add(crystal)||!state.Inventory.Items.TryGetValue(crystal,out var actual)||actual!=item)
                    throw new EngineException("CRYSTAL_EXCHANGE_RESERVATION","Reserved physical crystal changed or overlaps another exchange.");
            var targets=p.Destinations.Values.Where(v=>v is not null).ToArray();
            if(targets.Distinct(StringComparer.Ordinal).Count()!=targets.Length||targets.Any(v=>p.ReservedItems[v!].Destroyed
                ||p.ReservedItems[v!].ModuleId is {} source&&!p.Destinations.ContainsKey(source)))
                throw new EngineException("CRYSTAL_EXCHANGE_RESERVATION","A live physical crystal can have only one destination.");
        }
    }
    public static CrystalExchangeScheduleState Start(CrystalExchangeScheduleState state,long now,string id,long expectedRevision,
        IReadOnlyDictionary<string,string?> destinations,IReadOnlyDictionary<string,long> readyAtUs,
        IReadOnlyDictionary<string,long> durationUs,Func<string,int,bool> compatible,decimal availableCargoVolume)
    {
        Clock(state,now);Fitting.FittingCompiler.CheckId(id);
        if(state.Pending.ContainsKey(id)||state.Pending.Count>=128)throw new EngineException("CRYSTAL_EXCHANGE_ID","Unique bounded pending exchange required.");
        if(destinations is null||destinations.Count is <1 or >128||destinations.Keys.Any(m=>!readyAtUs.ContainsKey(m)||!durationUs.ContainsKey(m)
            ||readyAtUs[m]<0||durationUs[m] is <1 or >3_600_000_000))
            throw new EngineException("CRYSTAL_EXCHANGE_INPUT","Explicit legal cycle boundaries and sourced positive exchange delays required.");
        var busy=state.Pending.Values.SelectMany(p=>p.Destinations.Keys).ToHashSet(StringComparer.Ordinal);
        var held=state.Pending.Values.SelectMany(p=>p.ReservedItems.Keys).ToHashSet(StringComparer.Ordinal);
        if(destinations.Values.Any(v=>v is not null&&held.Contains(v)))throw new EngineException("CRYSTAL_INSTANCE_RESERVED","Crystal is reserved by another exchange.");
        // Probe all physical/cargo constraints without committing. Inventory revision is checked only at admission;
        // unrelated crystals may wear while this reservation waits.
        CrystalInventory.Exchange(state.Inventory,expectedRevision,destinations,readyAtUs.Keys.ToHashSet(StringComparer.Ordinal),busy,compatible,availableCargoVolume);
        var due=destinations.Keys.Max(m=>CompletionFloorAtUs(now,readyAtUs[m],durationUs[m]));
        var originals=destinations.Keys.ToDictionary(m=>m,m=>state.Inventory.Items.Values.SingleOrDefault(i=>i.ModuleId==m)?.Crystal.Id,StringComparer.Ordinal);
        var reserved=destinations.Values.Concat(originals.Values).Where(v=>v is not null).Select(v=>v!).Distinct(StringComparer.Ordinal)
            .ToDictionary(v=>v,v=>state.Inventory.Items[v],StringComparer.Ordinal);
        var result=Wire.Clone(state) with{TimeUs=now};
        result.Pending.Add(id,new(id,now,due,new(destinations,StringComparer.Ordinal),originals,reserved));Validate(result);
        if(RequiredCargoVolume(result)>availableCargoVolume)throw new EngineException("CRYSTAL_CARGO_OVERFLOW","Concurrent exchange reservations exceed the available hold.");
        return result;
    }
    public static ScheduledCrystalShot Fire(CrystalExchangeScheduleState state,long now,string module,ulong seed)
    {
        Clock(state,now);
        if(state.Pending.Values.Any(p=>p.Destinations.ContainsKey(module)))throw new EngineException("CRYSTAL_MODULE_RESERVED","New shots are inhibited until exchange resolves.");
        var fired=CrystalInventory.Fire(state.Inventory,module,seed);
        var result=Wire.Clone(state) with{TimeUs=now,Inventory=fired.Inventory};Validate(result);
        return new(result,fired.Sample,fired.CrystalId);
    }
    public static CrystalExchangeScheduleState Finish(CrystalExchangeScheduleState state,long now,string id,bool cancelled,
        IReadOnlySet<string> modules,IReadOnlySet<string> unavailableModules,Func<string,int,bool> compatible,decimal availableCargoVolume)
    {
        Clock(state,now);
        if(!state.Pending.TryGetValue(id,out var pending))throw new EngineException("CRYSTAL_EXCHANGE_MISSING","Exchange is not pending.");
        if(!cancelled&&now!=pending.DueAtUs)throw new EngineException("CRYSTAL_EXCHANGE_NOT_DUE","Complete exactly at the scheduled event boundary.");
        var result=Wire.Clone(state) with{TimeUs=now};
        if(!cancelled)result=result with{Inventory=CrystalInventory.Exchange(state.Inventory,state.Inventory.Revision,pending.Destinations,
            modules,unavailableModules,compatible,availableCargoVolume).Inventory};
        // Cancellation never changes physical mounts, wear or cargo; the admitted shot remains paid.
        result.Pending.Remove(id);Validate(result);
        if(!cancelled&&RequiredCargoVolume(result)>availableCargoVolume)throw new EngineException("CRYSTAL_CARGO_OVERFLOW","Completion would consume space promised to another pending exchange.");
        return result;
    }
}
