namespace NEngine.Core;

/// <summary>Administrative replay evidence, never a team observation or proof of authenticity.</summary>
public sealed record ModeEventJournal
{
    public string Version { get; init; } = ModeEventHistory.Version;
    public List<CombatEvent> Events { get; init; } = [];
    public long EncodedCharacters { get; set; }
}

public static class ModeEventHistory
{
    public const string Version = "mode-complete-event-journal-v1";
    public const int MaximumEvents = 200_000;
    public const long MaximumCharacters = 64L * 1024 * 1024;
    public static bool Required(WorldState world) => NativeDefender.Required(world)||world.Ships.Any(s=>s.Abilities.Any(a=>NativeAutoTargeting.Is(a)||CycleModeRuntime.IsMode(a)||a.ShipJump?.Group is not null))
        ||world.NativeDrones.Values.Any(b=>b.Experiment.DefenseCapacityPolicy==DefenseCapacitySystem.Policy);
    public static void Append(WorldState world,IEnumerable<CombatEvent> events)
    {
        if(world.ModeEventJournal is not {} journal)return;
        var added=Wire.Clone(events.ToArray());
        long next=journal.Events.Count;
        long characters=journal.EncodedCharacters;
        foreach(var e in added){
            if(e.Sequence!=++next)throw new EngineException("MODE_EVENT_HISTORY","Mode event journal must retain every event in order.");
            characters+=Wire.Encode(e).Length;
        }
        if(next>MaximumEvents||characters>MaximumCharacters)
            throw new EngineException("MODE_EVENT_HISTORY_BUDGET","Mode event evidence limit reached; discard the partial simulation world.");
        if(next!=world.EventSequence)throw new EngineException("MODE_EVENT_HISTORY","Mode event journal does not reach the current world.");
        journal.Events.AddRange(added);journal.EncodedCharacters=characters;
    }
    public static ModePaymentAccountingReport? Validate(WorldState initial,WorldState final)
    {
        if(!Required(initial)){
            if(final.ModeEventJournal is not null)throw new EngineException("MODE_EVENT_HISTORY","Unexpected mode event journal.");
            return null;
        }
        var j=final.ModeEventJournal;
        if(j is null||j.Version!=Version||j.Events is null||j.Events.Count>MaximumEvents
            ||j.Events.Count!=final.EventSequence||j.EncodedCharacters<0||j.EncodedCharacters>MaximumCharacters)
            throw new EngineException("MODE_EVENT_HISTORY","Missing, incompatible or incomplete mode event journal.");
        if(j.Events.Any(e=>e is null)||j.EncodedCharacters!=j.Events.Sum(e=>(long)Wire.Encode(e).Length))
            throw new EngineException("MODE_EVENT_HISTORY","Mode event journal size differs from retained evidence.");
        return ModePaymentAccounting.Analyze(initial,final,j.Events);
    }
}
