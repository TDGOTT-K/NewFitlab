using NEngine.Admission.Combat;
using NEngine.Integration.Tests.Combat.Capture;
using NEngine.Integration.Tests.Combat.Fixtures;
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
/// The expec
...[4881 chars omitted]...
(r.PendingDueUs >= 0) pending.Add(new(id, r.PendingDueUs));
        }
        return new(timeUs, events, ships.ToArray(), modules.ToArray(), pending.ToArray());
    }

    private static long? Time(long value) => value < 0 ? null : value;
    private static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);
    private static string Fixture(CombatFixtureCase c) => c.Id;
}
