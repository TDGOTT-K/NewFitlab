namespace NEngine.Core;

/// <summary>Administrative input transcript, not a team observation or a signature of player intent.</summary>
public sealed record WorldDecisionRecord(long TimeUs,string Team,string ObservationHash,string MemoryBeforeHash,Decision Decision);
public sealed record WorldReplayJournal
{
    public string Version {get;init;}=WorldReplay.Version;
    public List<WorldDecisionRecord> Decisions {get;init;}=[];
    public long EncodedCharacters {get;set;}
    public long EventCount {get;set;}
    public string EventDigest {get;set;}=WorldReplay.EmptyEventDigest;
}
internal sealed class RecordedDecisionReplay(WorldReplayJournal journal)
{
    readonly Dictionary<(long,string),WorldDecisionRecord> entries=journal.Decisions.ToDictionary(r=>(r.TimeUs,r.Team));
    public bool Has(long time,string team)=>entries.ContainsKey((time,team));
    public Decision Read(Observation observation,string memory){
        var entry=entries[(observation.TimeUs,observation.Team)];
        if(entry.ObservationHash!=Wire.Hash(observation)||entry.MemoryBeforeHash!=Wire.Hash(memory))throw new EngineException("CHECKPOINT_WORLD_REPLAY_INPUT","Recorded decision does not match the replayed scoped observation and preceding Memory.");
        return Wire.Clone(entry.Decision);
    }
}
public static class WorldReplay
{
    public const string Version="complete-world-decision-replay-v2";
    public const int MaximumDecisions=100_000;
    public const long MaximumCharacters=64L*1024*1024;
    public static bool BreacherRequired(WorldState world)=>world.FittingGraphs.Values.Any(b=>b.BreacherPods.Count!=0||b.BreachControl.Count!=0);
    public static bool AutoTargetingRequired(WorldState world)=>world.Ships.Any(s=>s.Abilities.Any(NativeAutoTargeting.Is));
    public static bool DefenderRequired(WorldState world)=>NativeDefender.Required(world);
    public static bool AncillaryRequired(WorldState world)=>world.FittingGraphs.Values.Any(b=>b.AncillaryRepairs.Count!=0);
    public static bool MutadaptiveRequired(WorldState world)=>world.FittingGraphs.Values.Any(b=>b.MutadaptiveRepairs.Count!=0);
    public static bool ReactiveArmorRequired(WorldState world)=>world.FittingGraphs.Values.Any(b=>b.ReactiveArmor.Count!=0);
    public static bool BurstProjectorRequired(WorldState world)=>world.FittingGraphs.Values.Any(b=>b.BurstProjectors.Count!=0);
    public static readonly string EmptyEventDigest=Wire.Hash(new{version=Version,kind="events"});
    public static bool Required(WorldState world)=>BurstProjectorRequired(world)||ReactiveArmorRequired(world)||MutadaptiveRequired(world)||AncillaryRequired(world)||DefenderRequired(world)||AutoTargetingRequired(world)||BreacherRequired(world)||world.FittingGraphs.Values.Any(b=>b.Phenomena.Count!=0||b.EmergencyHull.Count!=0||b.ShipJumps.Values.Any(j=>CapitalMicroJump.Type(j.TypeId)))||world.Ships.Any(s=>s.Abilities.Any(a=>a.BurstJammer is not null))||world.HackingEnvironment is not null||world.HackingModules.Count!=0||world.WarpEntry?.InterceptionPolicy is not null||world.StasisProbeLaunchers.Count!=0||world.WarpProbeLaunchers.Count!=0||world.ProbeLaunchers.Count!=0||world.DirectionalScanPolicy is not null||world.MiningSurveyPolicy is not null||world.MiningModules.Count!=0||world.SalvageModules.Count!=0||world.Ships.Any(s=>s.Drone is not null||s.Fighter is not null)||world.BattleFuelAccounts.Count!=0||world.FittingGraphs.Values.Any(b=>b.ScriptVariants.Keys.Any(id=>b.FocusedInterdiction.ContainsKey(id)||NativeHicModeVariants.Manages(b,id)))||CommandBursts.HasTypedOperations(world)||CommandBursts.HasCapacityModifiers(world)||world.FittingGraphs.Values.Any(b=>b.CommandBursts.Count>1||b.CommandBursts.Count>0&&b.AmmoCargo is not null)||world.TransportDoomsdayBindings.Count!=0||world.BeamDoomsdayBindings.Count!=0||world.DoomsdayBindings.Count!=0||world.NaniteBindings.Count!=0||world.NativeDrones.Values.Any(b=>b.Body.CollectionDrone is not null);
    public static void Record(WorldState world,Observation observation,string memory,Decision decision){
        if(world.ReplayJournal is not {} journal)return;
        var record=new WorldDecisionRecord(world.TimeUs,observation.Team,Wire.Hash(observation),Wire.Hash(memory),Wire.Clone(decision));
        var size=Wire.Encode(record).Length;
        if(journal.Decisions.Count>=MaximumDecisions||journal.EncodedCharacters+size>MaximumCharacters)throw new EngineException("WORLD_REPLAY_BUDGET","Complete decision evidence limit reached; discard partial world.");
        journal.Decisions.Add(record);journal.EncodedCharacters+=size;
    }
    public static void AppendEvents(WorldState world,IEnumerable<CombatEvent> events){
        if(world.ReplayJournal is not {} journal)return;
        foreach(var e in events){
            if(e.Sequence!=journal.EventCount+1)throw new EngineException("WORLD_REPLAY_EVENTS","Event digest requires every finalized event in order.");
            journal.EventDigest=Wire.Hash(new{previous=journal.EventDigest,eventData=e});journal.EventCount++;
        }
        if(journal.EventCount!=world.EventSequence)throw new EngineException("WORLD_REPLAY_EVENTS","Event digest does not reach current world.");
    }
    public static void ValidateShape(WorldState world,WorldState initial){
        bool Hash(string? s)=>s is{Length:64}&&s.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
        if(!Required(initial)){if(world.ReplayJournal is not null)throw new EngineException("CHECKPOINT_WORLD_REPLAY","Unexpected world replay transcript.");return;}
        var j=world.ReplayJournal;
        if(j is null||j.Version!=Version||j.Decisions is null||j.Decisions.Count>MaximumDecisions||j.EncodedCharacters is <0 or >MaximumCharacters||j.EventCount!=world.EventSequence||!Hash(j.EventDigest))throw new EngineException("CHECKPOINT_WORLD_REPLAY","Complete bounded decision transcript and event digest required.");
        var teams=initial.Ships.Select(s=>s.Team).ToHashSet(StringComparer.Ordinal);long time=-1;string? team=null;long size=0;
        foreach(var r in j.Decisions){
            if(r is null||r.Team is null||!teams.Contains(r.Team)||r.TimeUs<0||r.TimeUs>world.TimeUs||r.TimeUs%Simulation.DecisionIntervalUs!=0||r.TimeUs<time||r.TimeUs==time&&StringComparer.Ordinal.Compare(r.Team,team)<=0
                ||!Hash(r.ObservationHash)||!Hash(r.MemoryBeforeHash)||r.Decision is null||r.Decision.Memory is null||r.Decision.Intents is null)
                throw new EngineException("CHECKPOINT_WORLD_REPLAY","Invalid decision order, identity, clock or recorded output.");
            time=r.TimeUs;team=r.Team;size+=Wire.Encode(r).Length;
        }
        if(size!=j.EncodedCharacters)throw new EngineException("CHECKPOINT_WORLD_REPLAY","Decision transcript size differs.");
    }
    public static void Validate(WorldState initial,WorldState world){
        ValidateShape(world,initial);if(!Required(initial))return;
        // Reuses the production scheduler and rule implementations, never executes a player script.
        var replay=new Simulation(initial,new Dictionary<string,IController>()){DecisionReplay=new(world.ReplayJournal!)};
        replay.RunUntil(world.TimeUs);
        if(Wire.Hash(replay.World)!=Wire.Hash(world))throw new EngineException("CHECKPOINT_WORLD_REPLAY_STATE","World, inventory, lifecycle, Memory or event digest differs from a complete execution of the retained decisions.");
    }
}
