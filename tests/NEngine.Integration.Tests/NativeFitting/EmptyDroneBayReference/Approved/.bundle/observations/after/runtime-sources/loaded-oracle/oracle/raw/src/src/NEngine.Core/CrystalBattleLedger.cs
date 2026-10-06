namespace NEngine.Core;

public sealed record CrystalExchangeSlot(long DurationUs,HashSet<int> CompatibleTypes);
public sealed record CrystalBattleBinding(CrystalInventoryState InitialInventory,Dictionary<string,CrystalExchangeSlot> Slots);
public sealed record CrystalPaidShot(string ModuleId,long Activation,long CycleUs,string CrystalId,CrystalWearSample Sample);
public sealed record CrystalExchangeRequest(string Id,long ExpectedRevision,Dictionary<string,string?> Destinations,decimal AvailableCargoVolume);
public sealed record CrystalExchangeResolution(string Id,bool Cancelled,HashSet<string> UnavailableModules,decimal AvailableCargoVolume);
public sealed record CrystalLedgerEntry(long Sequence,long TimeUs,CrystalPaidShot? Shot=null,
    CrystalExchangeRequest? Request=null,CrystalExchangeResolution? Resolution=null);
public sealed record CrystalBattleLedgerState
{
    public required CrystalExchangeScheduleState Schedule { get; set; }
    public Dictionary<string,long> Activations { get; init; }=[];
    public Dictionary<string,long> ReadyAtUs { get; init; }=[];
    public List<CrystalLedgerEntry> Entries { get; init; }=[];
    public string RuleVersion=>CrystalBattleLedger.RuleVersion;
}

/// <summary>Physical shot and exchange history. Native callers must bind cycle samples and cargo budgets
/// to their authoritative event/attribute history; this ledger proves mounting, timing and wear continuity.</summary>
public static class CrystalBattleLedger
{
    public const string RuleVersion="physical-crystal-paid-history-v1";
    public const int MaximumEntries=200000;
    public static CrystalBattleLedgerState Create(CrystalBattleBinding binding)
    {
        if(binding is null||binding.Slots is null||binding.Slots.Count is <1 or >32)
            throw new EngineException("CRYSTAL_LEDGER_BINDING","A bounded explicit slot registry is required.");
        CrystalInventory.Validate(binding.InitialInventory);
        if(binding.InitialInventory.Revision!=0||binding.InitialInventory.Items.Values.Any(i=>i.Wear.Cycles!=0||i.Wear.DamageEvents!=0))
            throw new EngineException("CRYSTAL_LEDGER_ORIGIN","Initial physical damage is allowed, but simulation history must start at zero.");
        foreach(var (id,slot) in binding.Slots){
            Fitting.FittingCompiler.CheckId(id);
            if(slot is null||slot.DurationUs is <1 or >3_600_000_000L||slot.CompatibleTypes is null||slot.CompatibleTypes.Count is <1 or >64||slot.CompatibleTypes.Any(t=>t<=0))
                throw new EngineException("CRYSTAL_LEDGER_BINDING","Explicit bounded duration and compatible types are required for every slot.");
        }
        if(binding.InitialInventory.Items.Values.Any(i=>i.ModuleId is {} m&&(!binding.Slots.TryGetValue(m,out var s)||!s.CompatibleTypes.Contains(i.Crystal.TypeId))))
            throw new EngineException("CRYSTAL_LEDGER_BINDING","Initial mounting differs from the registered compatible slots.");
        return new(){Schedule=CrystalExchangeSchedule.Create(binding.InitialInventory),
            Activations=binding.Slots.Keys.ToDictionary(k=>k,_=>0L,StringComparer.Ordinal),ReadyAtUs=binding.Slots.Keys.ToDictionary(k=>k,_=>0L,StringComparer.Ordinal)};
    }
    static void Admit(CrystalBattleLedgerState state,long sequence,long now)
    {
        if(state.Entries.Count>=MaximumEntries)throw new EngineException("CRYSTAL_LEDGER_BUDGET","Physical crystal history budget exhausted.");
        if(sequence<=0||state.Entries.LastOrDefault() is {} last&&(sequence<=last.Sequence||now<last.TimeUs)||now<0||now>3_600_000_000L)
            throw new EngineException("CRYSTAL_LEDGER_ORDER","Unique increasing event sequences and nondecreasing bounded time required.");
    }
    public static CrystalPaidShot Fire(CrystalBattleLedgerState state,long sequence,long now,string module,long paidActivation,long cycleUs,ulong seed)
    {
        Admit(state,sequence,now);
        if(!state.Activations.TryGetValue(module,out var previous)||previous==long.MaxValue||paidActivation!=previous+1)
            throw new EngineException("CRYSTAL_LEDGER_PAYMENT","Each registered module's paid activation must advance exactly once.");
        if(cycleUs is <1 or >3_600_000_000L||now<state.ReadyAtUs[module])
            throw new EngineException("CRYSTAL_LEDGER_CYCLE","A new paid shot must follow the previous paid cycle boundary.");
        var due=checked(now+cycleUs);
        var fired=CrystalExchangeSchedule.Fire(state.Schedule,now,module,seed);
        var shot=new CrystalPaidShot(module,paidActivation,cycleUs,fired.CrystalId,fired.Sample);
        // Stage the fallible physical transition before mutating counters or appending history.
        state.Schedule=fired.State;state.Activations[module]=paidActivation;state.ReadyAtUs[module]=due;
        state.Entries.Add(new(sequence,now,Shot:shot));return shot;
    }
    public static CrystalExchangeReservation Start(CrystalBattleBinding binding,CrystalBattleLedgerState state,long sequence,long now,CrystalExchangeRequest request)
    {
        Admit(state,sequence,now);
        if(request is null)throw new EngineException("CRYSTAL_LEDGER_REQUEST","Explicit exchange request required.");
        if(state.Entries.Any(e=>e.Request?.Id==request.Id))throw new EngineException("CRYSTAL_EXCHANGE_ID","Exchange identities cannot be reused after resolution.");
        var result=CrystalExchangeSchedule.Start(state.Schedule,now,request.Id,request.ExpectedRevision,request.Destinations,state.ReadyAtUs,
            binding.Slots.ToDictionary(p=>p.Key,p=>p.Value.DurationUs,StringComparer.Ordinal),(m,t)=>binding.Slots[m].CompatibleTypes.Contains(t),request.AvailableCargoVolume);
        var retained=Wire.Clone(request);
        state.Schedule=result;state.Entries.Add(new(sequence,now,Request:retained));return Wire.Clone(result.Pending[request.Id]);
    }
    public static void Finish(CrystalBattleBinding binding,CrystalBattleLedgerState state,long sequence,long now,CrystalExchangeResolution resolution)
    {
        Admit(state,sequence,now);
        if(resolution is null||resolution.UnavailableModules is null||resolution.UnavailableModules.Any(m=>!binding.Slots.ContainsKey(m))
            ||resolution.AvailableCargoVolume is <0 or >1_000_000_000m)
            throw new EngineException("CRYSTAL_LEDGER_RESOLUTION","Explicit availability and cargo sample required.");
        var result=CrystalExchangeSchedule.Finish(state.Schedule,now,resolution.Id,resolution.Cancelled,binding.Slots.Keys.ToHashSet(StringComparer.Ordinal),
            resolution.UnavailableModules,(m,t)=>binding.Slots[m].CompatibleTypes.Contains(t),resolution.AvailableCargoVolume);
        var retained=Wire.Clone(resolution);
        state.Schedule=result;state.Entries.Add(new(sequence,now,Resolution:retained));
    }
    public static void Validate(CrystalBattleBinding binding,CrystalBattleLedgerState state,ulong seed,IReadOnlyDictionary<string,long> paidActivations)
    {
        if(state is null||state.Entries is null||state.Activations is null||state.ReadyAtUs is null||state.Entries.Count>MaximumEntries||paidActivations is null)
            throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Missing or excessive crystal ledger state.");
        var replay=ReplayBefore(binding,state,seed,long.MaxValue);
        if(Wire.Hash(replay)!=Wire.Hash(state)||!replay.Activations.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(paidActivations.Keys)
            ||replay.Activations.Any(p=>paidActivations[p.Key]!=p.Value))
            throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Inventory, pending exchange, paid counts or cycle boundaries differ from full replay.");
    }
    public static CrystalBattleLedgerState ReplayBefore(CrystalBattleBinding binding,CrystalBattleLedgerState state,ulong seed,long sequence)
    {
        if(state is null||state.Entries is null||state.Entries.Count>MaximumEntries||sequence<1)
            throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Bounded history and positive exclusive event boundary required.");
        var replay=Create(binding);long previous=0;
        foreach(var entry in state.Entries){
            if(entry is null||entry.Sequence<=previous||(entry.Shot is null?0:1)+(entry.Request is null?0:1)+(entry.Resolution is null?0:1)!=1)
                throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Each event must describe exactly one physical transition.");
            previous=entry.Sequence;if(entry.Sequence>=sequence)continue;
            if(entry.Shot is {} shot){
                var actual=Fire(replay,entry.Sequence,entry.TimeUs,shot.ModuleId,shot.Activation,shot.CycleUs,seed);
                if(actual!=shot)throw new EngineException("CHECKPOINT_CRYSTAL_LEDGER","Shot identity or independent wear draw differs from replay.");
            }else if(entry.Request is {} request)Start(binding,replay,entry.Sequence,entry.TimeUs,request);
            else Finish(binding,replay,entry.Sequence,entry.TimeUs,entry.Resolution!);
        }
        return replay;
    }
}
