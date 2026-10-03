using NEngine.Integration.Tests.Combat.Fixtures;

namespace NEngine.Integration.Tests.Combat;

/// <summary>The fixture declares the required run; captured output cannot choose a shorter acceptance run.</summary>
internal static class CombatRecordContract
{
    internal static void Validate(string fixture, CombatRecord record)
    {
        var spec = CombatFixtureCases.All.Single(c => c.Id == fixture);
        if (record.Fixture != spec.Id || record.Scope != spec.Scope
            || record.SourceCommit != "d45e7547f6daba2a9d94707ac30d85b2e60b59c8" || record.Oracle != "patched")
            throw new InvalidDataException("Combat fixture identity differs from its fixed case.");
        if (record.Boundaries.Length != spec.HorizonSeconds + 1 || record.Events.Length == 0)
            throw new InvalidDataException("Combat capture must cover every second of the fixed horizon.");
        var ships = record.Input.Ships.Select(s => s.Id).Order(StringComparer.Ordinal).ToArray();
        var modules = record.Input.Ships.SelectMany(s => s.Modules.Select(m => s.Id + "/" + m.Id))
            .Order(StringComparer.Ordinal).ToArray();
        if (ships.Length != 2 || ships.Distinct(StringComparer.Ordinal).Count() != ships.Length
            || modules.Length == 0 || modules.Distinct(StringComparer.Ordinal).Count() != modules.Length)
            throw new InvalidDataException("The fixed duel requires two ships and distinct fitted modules.");
        var lastTime = -1L;
        foreach (var item in record.Events)
        {
            if (item is null || item.TimeUs < 0 || item.TimeUs < lastTime
                || item.TimeUs > spec.HorizonSeconds * 1_000_000L)
                throw new InvalidDataException("Event time lies outside the ordered capture.");
            lastTime = item.TimeUs;
        }
        var eventCount = 0;
        for (var second = 0; second <= spec.HorizonSeconds; second++)
        {
            var boundary = record.Boundaries[second];
            var time = second * 1_000_000L;
            while (eventCount < record.Events.Length && record.Events[eventCount].TimeUs <= time) eventCount++;
            if (boundary is null || boundary.TimeUs != time || boundary.Events != eventCount
                || !boundary.Ships.Select(s => s.Id).SequenceEqual(ships)
                || !boundary.Modules.Select(m => m.Id).SequenceEqual(modules))
                throw new InvalidDataException("Boundary time, event prefix or entity coverage is incomplete.");
        }
    }
}
