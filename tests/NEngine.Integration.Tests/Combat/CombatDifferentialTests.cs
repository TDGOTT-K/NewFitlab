using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Integration.Tests.Combat.Capture;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Turrets;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

/// <summary>
/// The combat slice's acceptance gate: the new engine, run from the committed admitted input, must
/// reproduce every frozen event and every recorded state field bit for bit at every whole second.
/// The expected side is the committed record (captured from the patched oracle); this test never
/// regenerates it, so it cannot pass by sharing the implementation under test.
/// </summary>
[Collection("Combat")]
public sealed class CombatDifferentialTests
{
    [Theory]
    [InlineData("rifter-duel-close")]
    [InlineData("rifter-duel-falloff")]
    [InlineData("rifter-long-range-low-capacitor")]
    [InlineData("rifter-empty-magazine")]
    public void New_engine_reproduces_the_frozen_record(string fixture)
    {
        var record = CombatRecord.Read(fixture);
        Assert.Equal("d45e7547f6daba2a9d94707ac30d85b2e60b59c8", record.SourceCommit);
        Assert.Equal("patched", record.Oracle);
        var admitted = CombatAdmission.Compile(record.Scenario());
        Assert.True(admitted.Accepted, admitted.Error + " at " + admitted.Location);
        var definition = admitted.Value!.Definition;
        var simulation = new Simulation(admitted.Value.Simulation);
        var events = new List<CapturedEvent>();
        foreach (var expected in record.Boundaries)
        {
            simulation.AdvanceTo(expected.TimeUs);
            foreach (var e in simulation.DrainEvents()) events.Add(CombatEventText.Of(e, definition));
            Assert.True(expected.Events == events.Count,
                $"{fixture}@{expected.TimeUs}: {events.Count} events, frozen {expected.Events}. "
                + FirstDifference(record.Events, events));
            var actual = Project(simulation, definition, expected.TimeUs, events.Count);
            Assert.Equal(expected.Ships, actual.Ships);
            Assert.Equal(expected.Modules, actual.Modules);
            Assert.Equal(expected.Repairs, actual.Repairs);
        }
        Assert.Equal(record.Events, events);
    }

    private static string FirstDifference(IReadOnlyList<CapturedEvent> expected, IReadOnlyList<CapturedEvent> actual)
    {
        for (var i = 0; i < Math.Min(expected.Count, actual.Count); i++)
            if (expected[i] != actual[i]) return $"First difference at #{i}: frozen {expected[i]}, new {actual[i]}";
        return actual.Count > expected.Count ? $"Extra: {actual[expected.Count]}"
            : actual.Count < expected.Count ? $"Missing: {expected[actual.Count]}" : "";
    }

    internal static CapturedBoundary Project(Simulation simulation, CombatDefinition definition, long timeUs,
        int events)
    {
        var capacitor = simulation.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var turrets = simulation.Api<TurretApi>(EveModules.Id(EveModule.Turrets));
        var repairs = simulation.Api<RepairApi>(EveModules.Id(EveModule.Repairs));
        var ships = new List<CapturedShipState>();
        var modules = new List<CapturedModuleState>();
        var pending = new List<CapturedRepair>();
        for (var s = 0; s < definition.Ships.Length; s++)
        {
            var ship = definition.Ship(s);
            var hp = defense.Hitpoints(ship, timeUs);
            ships.Add(new(definition.Ships[s].Id, Bits(hp.Shield), Bits(hp.Armor), Bits(hp.Hull),
                Bits(capacitor.Amount(ship, timeUs))));
        }
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            var module = definition.Modules[m];
            var entity = definition.Module(m);
            var id = definition.Ships[module.Ship].Id + "/" + module.Id;
            if (module.Kind == ModuleKind.Turret)
            {
                var t = turrets.Read(entity);
                modules.Add(new(id, t.Active, t.ReadyAtUs, Time(t.RetryAtUs), t.Activations, t.Ammo,
                    Time(t.ReloadDueUs), t.Reserved, t.Reserve));
                continue;
            }
            var r = repairs.Read(entity);
            modules.Add(new(id, r.Active, r.ReadyAtUs, Time(r.RetryAtUs), r.Activations, 0, null, 0, 0));
            if (r.PendingDueUs >= 0) pending.Add(new(id, r.PendingDueUs));
        }
        return new(timeUs, events, ships.ToArray(), modules.ToArray(), pending.ToArray());
    }

    private static long? Time(long value) => value < 0 ? null : value;
    private static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);
}
