namespace NEngine.Core;

// Preparation component. Production command admission, space geometry, cargo routing and replay
// must bind this ledger before it can be exposed as an executable player capability.
public sealed record ProbeLifetimeSettings(int TypeId,int MagazineCapacity,long LaunchIntervalUs,long LifetimeUs)
{
    public string Policy {get;init;}=ProbeLifecycle.Policy;
}
public sealed record ProbeLife(string Id,string LaunchCommandId,long LaunchSequence,long LaunchedAtUs,long ExpiresAtUs)
{
    public long? ReturnedAtUs {get;init;}
    public long? ReturnSequence {get;init;}
    public string? ReturnCommandId {get;init;}
    public string? ReturnReason {get;init;}
}
public sealed record ProbeStock(string OwnerId,string ModuleId,ProbeLifetimeSettings Settings,int OpeningUnits,int Loaded,int Cargo,
    long AtUs,long LastSequence,long ReadyAtUs,IReadOnlyList<ProbeLife> History);
public sealed record ProbeStockResult(ProbeStock Stock,string? Failure,int MagazineDebited,int CargoCredited)
{
    public bool Applied=>Failure is null;
}

/// <summary>
/// Immutable count/lifetime transactions. Caller owns cargo-volume admission, native resource
/// payment, spatial entities and complete event/command authentication. No callbacks or partial
/// writes occur: failures return the original stock. Time is absolute simulation microseconds.
/// </summary>
public static class ProbeLifecycle
{
    public const string Policy="probe-all-loaded-eight-space-instant-return-odyssey-experiment-v1";
    public const int SpaceLimit=8;
    public const int HistoryLimit=4096;
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool value,string code,string message){if(!value)throw new EngineException(code,message);}
    static void RuntimeToken(string token){if(string.IsNullOrWhiteSpace(token)||token.Length>128)throw new EngineException("PROBE_RUNTIME_TOKEN","Nonempty bounded opaque runtime identity or command required.");}
    public static void ValidateSettings(ProbeLifetimeSettings s){
        Need(s is not null&&s.Policy==Policy&&s.TypeId>0&&s.MagazineCapacity is >=1 and <=100000
            &&s.LaunchIntervalUs is >=1 and <=3_600_000_000L&&s.LifetimeUs is >=1 and <=86_400_000_000L,
            "PROBE_LIFETIME_SETTINGS","Explicit bounded type, magazine, launch interval and lifetime required.");
    }
    public static ProbeStock Open(string owner,string module,ProbeLifetimeSettings settings,int loaded,int cargo){
        ValidateSettings(settings);Fitting.FittingCompiler.CheckId(owner);Fitting.FittingCompiler.CheckId(module);
        Need(loaded>=0&&loaded<=settings.MagazineCapacity&&cargo>=0&&(long)loaded+cargo<=100000,
            "PROBE_STOCK_INPUT","Explicit nonnegative bounded magazine and cargo counts required.");
        return new(owner,module,settings,loaded+cargo,loaded,cargo,0,0,0,Array.Empty<ProbeLife>());
    }
    public static void Validate(ProbeStock s){
        Need(s is not null,"PROBE_STOCK_STATE","Stock required.");ValidateSettings(s.Settings);
        Fitting.FittingCompiler.CheckId(s.OwnerId);Fitting.FittingCompiler.CheckId(s.ModuleId);
        Need(s.OpeningUnits is >=0 and <=100000&&s.Loaded>=0&&s.Loaded<=s.Settings.MagazineCapacity&&s.Cargo>=0
            &&s.AtUs>=0&&s.LastSequence>=0&&s.ReadyAtUs>=0&&s.History is not null&&s.History.Count<=HistoryLimit,
            "PROBE_STOCK_STATE","Bounded explicit stock, clock and complete lifecycle history required.");
        var ids=new HashSet<string>(StringComparer.Ordinal);var live=0;long ready=0;long maxSequence=0;
        long lastLaunchSequence=0;long lastLaunchUs=-1;string? lastLaunchCommand=null;var batchCount=0;
        foreach(var p in s.History){
            Need(p is not null,"PROBE_STOCK_STATE","Null probe history entry.");RuntimeToken(p.Id);RuntimeToken(p.LaunchCommandId);
            Need(ids.Add(p.Id)&&p.LaunchSequence>0&&p.LaunchSequence<=s.LastSequence&&p.LaunchedAtUs>=0&&p.LaunchedAtUs<=s.AtUs
                &&p.LaunchedAtUs<=long.MaxValue-s.Settings.LifetimeUs&&p.ExpiresAtUs==p.LaunchedAtUs+s.Settings.LifetimeUs,
                "PROBE_STOCK_STATE","Unique probe identity and valid launch/time origin required.");
            if(p.LaunchSequence!=lastLaunchSequence){
                Need(p.LaunchSequence>lastLaunchSequence&&p.LaunchedAtUs>=ready,"PROBE_STOCK_STATE","Ordered launch batches must respect launcher cooldown.");
                lastLaunchSequence=p.LaunchSequence;lastLaunchUs=p.LaunchedAtUs;lastLaunchCommand=p.LaunchCommandId;batchCount=0;
                Need(p.LaunchedAtUs<=long.MaxValue-s.Settings.LaunchIntervalUs,"PROBE_STOCK_STATE","Launch cooldown overflow.");
                ready=p.LaunchedAtUs+s.Settings.LaunchIntervalUs;
            }
            Need(++batchCount<=SpaceLimit&&p.LaunchedAtUs==lastLaunchUs&&p.LaunchCommandId==lastLaunchCommand,"PROBE_STOCK_STATE","One origin and bounded size per launch batch required.");
            maxSequence=Math.Max(maxSequence,p.LaunchSequence);
            if(p.ReturnedAtUs is null){
                Need(p.ReturnSequence is null&&p.ReturnCommandId is null&&p.ReturnReason is null&&p.ExpiresAtUs>=s.AtUs,"PROBE_STOCK_STATE","Live probe cannot carry return data or pass its expiry boundary.");live++;continue;
            }
            Need(p.ReturnSequence is long seq&&seq>p.LaunchSequence&&seq<=s.LastSequence&&p.ReturnedAtUs>=p.LaunchedAtUs&&p.ReturnedAtUs<=p.ExpiresAtUs&&p.ReturnedAtUs<=s.AtUs
                &&p.ReturnReason is "manual" or "expired" or "system_jump" or "dock",
                "PROBE_STOCK_STATE","Return time and later event origin required.");
            if(p.ReturnReason=="manual"){
                Need(p.ReturnCommandId is not null,"PROBE_STOCK_STATE","Manual return requires its command origin.");RuntimeToken(p.ReturnCommandId!);
            }else Need(p.ReturnCommandId is null,"PROBE_STOCK_STATE","Automatic return cannot invent a player command.");
            Need(p.ReturnReason!="expired"||p.ReturnedAtUs==p.ExpiresAtUs,"PROBE_STOCK_STATE","Expiry returns at its exact boundary.");
            maxSequence=Math.Max(maxSequence,p.ReturnSequence!.Value);
        }
        Need(live<=SpaceLimit&&(long)s.Loaded+s.Cargo+live==s.OpeningUnits&&s.ReadyAtUs==ready&&s.LastSequence>=maxSequence,
            "PROBE_STOCK_STATE","Loaded, cargo and deployed probes must conserve opening stock and launcher clock.");
        var origins=s.History.Select(p=>(sequence:p.LaunchSequence,time:p.LaunchedAtUs,kind:"launch",command:(string?)p.LaunchCommandId))
            .Concat(s.History.Where(p=>p.ReturnedAtUs is not null).Select(p=>(sequence:p.ReturnSequence!.Value,time:p.ReturnedAtUs!.Value,kind:p.ReturnReason!,command:p.ReturnCommandId)));
        long lastTime=-1;
        foreach(var origin in origins.GroupBy(x=>x.sequence).OrderBy(x=>x.Key)){
            Need(origin.Distinct().Count()==1&&origin.First().time>=lastTime,"PROBE_STOCK_STATE","Event sequence must identify one origin and preserve chronological order.");
            lastTime=origin.First().time;
        }
        // Historical simultaneous occupancy matters even after every probe has returned.
        foreach(var batch in s.History.GroupBy(p=>p.LaunchSequence)){
            var time=batch.First().LaunchedAtUs;var sequence=batch.Key;
            Need(s.History.Count(p=>p.LaunchSequence<=sequence&&(p.ReturnSequence is null||p.ReturnSequence>sequence)
                &&p.LaunchedAtUs<=time)<=SpaceLimit,"PROBE_STOCK_STATE","Historical deployed count exceeds the space limit.");
        }
    }
    static void Clock(ProbeStock s,long now,long sequence){
        Validate(s);Need(now>=s.AtUs&&sequence>s.LastSequence,"PROBE_LIFETIME_CLOCK","Nondecreasing simulation time and a later event sequence required.");
        Need(!s.History.Any(p=>p.ReturnedAtUs is null&&p.ExpiresAtUs<now),"PROBE_EXPIRY_BOUNDARY","Resolve due automatic returns at their exact simulation boundary first.");
    }
    public static long? NextExpiry(ProbeStock s){Validate(s);return s.History.Where(p=>p.ReturnedAtUs is null).Select(p=>(long?)p.ExpiresAtUs).Min();}
    public static ProbeStockResult Launch(ProbeStock s,long now,long sequence,string command,IReadOnlyList<string> newIds){
        Clock(s,now,sequence);RuntimeToken(command);
        ProbeStockResult Fail(string reason)=>new(s,reason,0,0);
        if(s.History.Any(p=>p.ReturnedAtUs is null&&p.ExpiresAtUs==now))return Fail("PROBE_EXPIRY_DUE");
        if(now<s.ReadyAtUs)return Fail("PROBE_LAUNCH_COOLDOWN");
        if(s.Loaded==0)return Fail("PROBE_MAGAZINE_EMPTY");
        // No undocumented partial launch when the entire loaded batch does not fit.
        if(s.History.Count(p=>p.ReturnedAtUs is null)+s.Loaded>SpaceLimit)return Fail("PROBE_PARTIAL_LAUNCH_UNVERIFIED");
        if(s.History.Count+s.Loaded>HistoryLimit)return Fail("PROBE_HISTORY_BUDGET");
        Need(newIds is not null&&newIds.Count==s.Loaded&&newIds.Distinct(StringComparer.Ordinal).Count()==newIds.Count
            &&!newIds.Any(id=>s.History.Any(p=>p.Id==id)),"PROBE_ENTITY_IDENTITIES","One new stable unique identity per loaded physical probe required.");
        foreach(var id in newIds)RuntimeToken(id);
        Need(now<=long.MaxValue-Math.Max(s.Settings.LifetimeUs,s.Settings.LaunchIntervalUs),"PROBE_LIFETIME_CLOCK","Lifetime/cooldown exceeds supported time.");
        var born=newIds.Select(id=>new ProbeLife(id,command,sequence,now,now+s.Settings.LifetimeUs));
        var next=s with{Loaded=0,AtUs=now,LastSequence=sequence,ReadyAtUs=now+s.Settings.LaunchIntervalUs,History=s.History.Concat(born).ToArray()};Validate(next);
        return new(next,null,s.Loaded,0);
    }
    public static ProbeStockResult Return(ProbeStock s,long now,long sequence,IReadOnlyList<string> ids,string reason,string? command,int availableCargoSlots){
        Clock(s,now,sequence);Need(availableCargoSlots>=0&&reason is "manual" or "expired" or "system_jump" or "dock",
            "PROBE_RETURN_INPUT","Explicit cargo admission and return cause required.");
        Need(reason=="manual"?command is not null:command is null,"PROBE_RETURN_INPUT","Only manual return has a player command origin.");
        if(command is not null)RuntimeToken(command);
        Need(ids is not null&&ids.Count>0&&ids.Count<=SpaceLimit&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Count,
            "PROBE_RETURN_INPUT","Nonempty unique bounded probe selection required.");
        var selected=new List<ProbeLife>();
        foreach(var id in ids){
            var p=s.History.SingleOrDefault(p=>p.Id==id);
            if(p is null)return new(s,"PROBE_NOT_OWNED",0,0);
            if(p.ReturnedAtUs is not null)return new(s,"PROBE_ALREADY_RETURNED",0,0);
            if(reason=="expired"&&p.ExpiresAtUs!=now)return new(s,"PROBE_NOT_DUE",0,0);
            selected.Add(p);
        }
        if(reason!="expired"&&s.History.Any(p=>p.ReturnedAtUs is null&&p.ExpiresAtUs==now))return new(s,"PROBE_EXPIRY_DUE",0,0);
        // Caller must resolve native full-hold behavior. Never lose stock or force over-capacity.
        if(availableCargoSlots<selected.Count)return new(s,"PROBE_RETURN_CAPACITY_POLICY_UNVERIFIED",0,0);
        var set=ids.ToHashSet(StringComparer.Ordinal);
        var next=s with{Cargo=s.Cargo+ids.Count,AtUs=now,LastSequence=sequence,History=s.History.Select(p=>set.Contains(p.Id)?p with{
            ReturnedAtUs=now,ReturnSequence=sequence,ReturnCommandId=command,ReturnReason=reason}:p).ToArray()};Validate(next);
        return new(next,null,0,ids.Count);
    }
}
