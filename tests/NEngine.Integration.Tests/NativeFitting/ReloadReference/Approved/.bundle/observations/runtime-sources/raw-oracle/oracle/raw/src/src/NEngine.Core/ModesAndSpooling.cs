using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ModeStat>))]
public enum ModeStat { MaxSpeed, LockRange, LockDuration, DamageTaken, WeaponDamage, WeaponCycle, WeaponRange, CapacitorCost,RepairAmount }
public sealed record ModeModifierDefinition
{
    public required string Id { get; init; }
    public required ModeStat Stat { get; init; }
    public required string PercentRef { get; init; }
    public List<string> Mechanisms { get; init; } = [];
    public string? StackingGroup { get; init; }
}
public sealed record ModeDefinition
{
    public required string Id { get; init; }
    public List<ModeModifierDefinition> Modifiers { get; init; } = [];
}
public sealed record ModeModifier(string Id, ModeStat Stat, double Percent, IReadOnlyList<string> Mechanisms, string? StackingGroup);
public sealed record ModeState(string Id, IReadOnlyList<ModeModifier> Modifiers);
public sealed record ModeTransition(string? Previous, string Current, long ReadyAtUs);
public sealed record ModeHistoryEntry(string ShipId,long Revision,long TimeUs,long EffectSequence,string? Previous,string Current);
public sealed record AbilityCapabilities(double Damage, long CycleUs, double Range, double CapacitorCost)
{
    public Dogma.DefenderParameters? Defender { get; init; }
    public Dogma.BreacherPodParameters? Breacher { get; init; }
    public string? BreachControlPolicy { get; init; }
    public EcmSettings? BurstJammer { get; init; }
    public string? FighterEcmPolicy { get; init; }
    public string? EmergencyHullPolicy { get; init; }
    public NativePhenomenaParameters? Phenomena { get; init; }
    public double? FighterPerMemberDamage { get; init; }
    public bool Available { get; init; }=true;
    public EnergyPayload? Energy { get; init; }
    public PropulsionSettings? Propulsion { get; init; }
    public IReadOnlyList<EffectPayload>? NativeEffects { get; init; }
    public FighterAttackSettings? FighterAttack { get; init; }
    public double? RepairAmount { get; init; }
    public VortonSettings? Vorton { get; init; }
    public TurretSettings? Turret { get; init; }
    public MissileApplicationSettings? MissileApplication { get; init; }
    public double MissileSpeed { get; init; }
    public long FlightLifetimeUs { get; init; }
}
public sealed record SpoolDefinition(string StepPercentRef, string MaximumBonusPercentRef);
public sealed record SpoolSettings(double StepPercent, double MaximumBonusPercent);
public sealed record SpoolState
{
    public string? TargetId { get; set; }
    public long CompletedCycles { get; set; }
    public long? LastShotAtUs { get; set; }
}
public sealed record WeaponSample(double BaseDamage, double ModeDamage, double SpoolMultiplier, double FinalDamage,
    long CycleUs, string? ModeId, long PriorSpoolCycles);

public static class ModeSystem
{
    public static bool IsAbilityStat(ModeStat stat) => stat is ModeStat.WeaponDamage or ModeStat.WeaponCycle or ModeStat.WeaponRange or ModeStat.CapacitorCost or ModeStat.RepairAmount;
    public static List<ModeState> Compile(IReadOnlyList<ModeDefinition> modes, Func<string, Quantity> read)
    {
        if (modes.Count > 8 || modes.Select(m => m.Id).Distinct().Count() != modes.Count)
            throw new EngineException("MODE_DEFINITION", "Modes must be unique and bounded.");
        return modes.Select(mode => {
            if (string.IsNullOrWhiteSpace(mode.Id) || mode.Id.Length > 80 || mode.Modifiers.Count > 32
                || mode.Modifiers.Select(m => m.Id).Distinct().Count() != mode.Modifiers.Count)
                throw new EngineException("MODE_DEFINITION", mode.Id);
            return new ModeState(mode.Id, mode.Modifiers.Select(m => {
                var q = read(m.PercentRef);
                if (q.Unit != "scalar") throw new EngineException("UNIT_MISMATCH", m.PercentRef);
                if (!Enum.IsDefined(m.Stat) || string.IsNullOrWhiteSpace(m.Id) || m.Id.Length > 80
                    || !double.IsFinite(q.Value) || q.Value < -100 || q.Value > 1000
                    || (m.Stat is ModeStat.WeaponCycle or ModeStat.LockDuration && q.Value <= -100)
                    || (!IsAbilityStat(m.Stat) && m.Mechanisms.Count != 0)
                    || m.Mechanisms.Any(x => !Mechanisms.Known.Contains(x))
                    || m.Mechanisms.Distinct().Count() != m.Mechanisms.Count
                    || (m.StackingGroup is not null && (m.StackingGroup.Length > 80 || string.IsNullOrWhiteSpace(m.StackingGroup))))
                    throw new EngineException("MODE_DEFINITION", m.Id);
                return new ModeModifier(m.Id, m.Stat, q.Value, m.Mechanisms.ToArray(), m.StackingGroup);
            }).ToArray());
        }).ToList();
    }

    public static void AddModifiers(AttributeDocument graph, ShipState ship,ModeStat? onlyStat=null)
    {
        if (ship.CurrentModeId is null) return;
        var mode = ship.Modes.Single(m => m.Id == ship.CurrentModeId);
        graph.Objects.Add(new() { Id = "mode", Kind = "mode" });
        foreach (var m in mode.Modifiers.Where(m=>onlyStat is null||m.Stat==onlyStat))
        {
            var name = m.Stat switch { ModeStat.MaxSpeed => "maxSpeed", ModeStat.LockRange => "lockRange", ModeStat.LockDuration => ship.Targeting is null?"lockDuration":"lockDurationMultiplier",
                ModeStat.DamageTaken => "damageTaken", ModeStat.WeaponDamage => "damage", ModeStat.WeaponCycle => "cycle",
                ModeStat.WeaponRange => "range", ModeStat.CapacitorCost => "capacitorCost", ModeStat.RepairAmount=>"repairAmount", _ => throw new EngineException("MODE_DEFINITION", m.Stat.ToString()) };
            var targets = IsAbilityStat(m.Stat) ? ship.Abilities.Where(a => (m.Mechanisms.Count == 0 || m.Mechanisms.Contains(a.Mechanism))&&(m.Stat!=ModeStat.RepairAmount||a.Repair is not null))
                .Select(a => "ability." + a.Id).ToArray() : ["target"];
            // An empty mechanism selection result is a no-op, never a selector meaning all objects.
            if (targets.Length == 0) continue;
            graph.Modifiers.Add(new() { Id = "mode." + mode.Id + "." + m.Id, SourceId = "mode", Target = new() { Ids = targets.ToList() },
                Attribute = name, Operation = "percent", Value = new() { Value = m.Percent }, StackingGroup = m.StackingGroup });
        }
    }

    public static string? Switch(WorldState world, ShipState ship, string? modeId, out ModeTransition? transition)
    {
        transition = null;
        if (modeId is null || !ship.Modes.Any(m => m.Id == modeId)) return "MODE_UNAVAILABLE";
        if (modeId == ship.CurrentModeId) return null;
        var now = world.TimeUs;
        if (now < ship.ModeReadyAtUs) return "MODE_COOLDOWN";
        try { EffectSystem.Query(world with { Ships = world.Ships.Select(s => s.Id == ship.Id ? s with { CurrentModeId = modeId } : s).ToList() }, ship.Id); }
        catch (EngineException e) { return e.Code; }
        var next = checked(now + ship.ModeSwitchCooldownUs);
        transition = new(ship.CurrentModeId, modeId, next);
        world.ModeHistory.Add(new(ship.Id,ship.ModeSwitches+1,now,world.EventSequence,ship.CurrentModeId,modeId));
        ship.CurrentModeId = modeId; ship.ModeReadyAtUs = next; ship.ModeChangedAtUs = now; ship.ModeSwitches++;
        return null;
    }

    internal static void ValidateInitial(ShipState ship)=>ValidateShip(ship,0,[]);
    public static void Validate(WorldState world)
    {
        if(world.ModeHistory is null||world.ModeHistory.Count>100000||world.ModeHistory.Any(h=>h is null||!world.Ships.Any(s=>s.Id==h.ShipId)))
            throw new EngineException("MODE_STATE","Mode history is unbounded or names an unknown ship.");
        var histories=world.ModeHistory.GroupBy(h=>h.ShipId).ToDictionary(g=>g.Key,g=>g.ToArray());
        foreach(var ship in world.Ships)ValidateShip(ship,world.TimeUs,histories.GetValueOrDefault(ship.Id,[]),world.EventSequence);
    }
    private static void ValidateShip(ShipState ship,long now,IReadOnlyList<ModeHistoryEntry> history,long eventSequence=0)
    {
        if(history.Count!=ship.ModeSwitches)throw new EngineException("MODE_STATE","Mode history count differs.");
        var previous=ship.InitialModeId;long previousTime=-ship.ModeSwitchCooldownUs;long previousSequence=0;
        for(var i=0;i<history.Count;i++){
            var entry=history[i];
            if(entry.Revision!=i+1||entry.TimeUs<0||entry.TimeUs>now||entry.TimeUs<previousTime+ship.ModeSwitchCooldownUs
                ||entry.EffectSequence<previousSequence||entry.EffectSequence>eventSequence
                ||entry.Previous!=previous||entry.Current==previous||!ship.Modes.Any(m=>m.Id==entry.Current))
                throw new EngineException("MODE_STATE","Mode history transition differs.");
            previous=entry.Current;previousTime=entry.TimeUs;previousSequence=entry.EffectSequence;
        }
        if(previous!=ship.CurrentModeId||history.Count>0&&previousTime!=ship.ModeChangedAtUs)
            throw new EngineException("MODE_STATE","Current mode differs from its history.");
        if (ship.Modes.Count == 0 ? ship.CurrentModeId is not null || ship.ModeSwitchCooldownUs != 0 || ship.ModeSwitches != 0
            : ship.CurrentModeId is null || !ship.Modes.Any(m => m.Id == ship.CurrentModeId) || ship.ModeSwitchCooldownUs < 1000 || ship.ModeSwitchCooldownUs > 3600_000_000L)
            throw new EngineException("MODE_STATE", ship.Id);
        if (ship.ModeChangedAtUs < 0 || ship.ModeChangedAtUs > now || ship.ModeSwitches < 0
            || (ship.ModeSwitches == 0 ? ship.ModeChangedAtUs != 0 || ship.ModeReadyAtUs != 0 : ship.ModeReadyAtUs != ship.ModeChangedAtUs + ship.ModeSwitchCooldownUs))
            throw new EngineException("MODE_STATE", "Invalid mode cooldown.");
    }
}

public static class Spooling
{
    public static double Multiplier(AbilityState ability) => ability.SpoolSettings is null ? 1
        : 1 + Math.Min(ability.Spool.CompletedCycles * ability.SpoolSettings.StepPercent, ability.SpoolSettings.MaximumBonusPercent) / 100;
    public static void Fired(AbilityState ability, string targetId, long now)
    { ability.Spool.TargetId = targetId; ability.Spool.CompletedCycles++; ability.Spool.LastShotAtUs = now; }
    public static bool Reset(AbilityState ability)
    {
        if (ability.Spool.CompletedCycles == 0 && ability.Spool.TargetId is null) return false;
        ability.Spool.TargetId = null; ability.Spool.CompletedCycles = 0; ability.Spool.LastShotAtUs = null; return true;
    }
    public static void Validate(AbilityState a, ShipState ship, WorldState world)
    {
        var p = a.Spool;
        if (p.CompletedCycles < 0 || p.CompletedCycles > a.Activations
            || (p.CompletedCycles == 0 ? p.TargetId is not null || p.LastShotAtUs is not null
                : a.SpoolSettings is null || !a.Active || ship.Destroyed || p.TargetId != a.TargetId
                    || !world.Ships.Any(s => s.Id == p.TargetId && DroneSystem.InSpace(s))
                    || !ship.CompletedLocks.Contains(p.TargetId!) || p.LastShotAtUs is null || p.LastShotAtUs < 0 || p.LastShotAtUs > world.TimeUs))
            throw new EngineException("SPOOL_STATE", a.Id);
    }
}
