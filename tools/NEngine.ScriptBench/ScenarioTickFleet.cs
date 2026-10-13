using System.Text;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using NEngine.Scripting;

internal static class ScenarioTickFleet
{
    internal const int WarmupTicks = 10;
    internal const int SampleTicks = 30;
    // Recharge includes normal observation/serialization CPU, not a free 20 ms credit per idle tick.
    internal const int BurstInterval = 20;

    internal static ScenarioInput Input(StaticData data, bool burst)
    {
        // Scenario admission requires integral microsecond cycles; omit the rail fit's ROF stabilizer.
        var eft = CombatBenchmarkScenario.Eft.Replace("Magnetic Field Stabilizer II", "Capacitor Power Relay II",
            StringComparison.Ordinal);
        var parsed = Eft.Parse(data, eft, SkillProfile.AllFive).Fit
            ?? throw new InvalidOperationException("Benchmark EFT did not parse.");
        var fit = new FitEvalRequest(FitEvalContract.Version, parsed.HullTypeId,
            parsed.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, m.State,
                m.ChargeTypeId)).ToArray(), [], parsed.Implants, parsed.Boosters, parsed.Skills);
        var teams = Enumerable.Range(0, 10).Select(i => new ScenarioTeam(Owner(i), Owner(i), "#888")).ToArray();
        var ships = Enumerable.Range(0, 100).Select(i =>
            new ScenarioShip(Id(i), Owner(i % 10), Id(i), fit)).ToArray();
        var setup = new StringBuilder();
        for (var i = 0; i < ships.Length; i++)
        {
            var id = Id(i);
            var target = Id(i ^ 1);
            var side = i % 2 == 0 ? -1 : 1;
            setup.Append(FormattableString.Invariant(
                $"setup.place('{id}',[{side * 15000},{i / 2 * 100000},0],[0,0,{side * 10}]);"));
            setup.Append($"setup.setFractions('{id}',{{armor:0.8}});setup.lock('{id}','{target}');");
            setup.Append($"setup.setModuleState('{id}','low:0','active');");
            foreach (var module in parsed.Modules.Where(m => m.Rack == Rack.High))
            {
                var path = FitInput.Path(module);
                setup.Append($"setup.setModuleState('{id}','{path}','active');");
                setup.Append($"setup.setModuleTarget('{id}','{path}','{target}');");
            }
        }
        var scripts = teams.ToDictionary(t => t.Id, t => (IReadOnlyDictionary<string, string>)
            new Dictionary<string, string> { ["main.js"] = Source(burst && t.Id == Owner(9)) });
        var duration = WarmupTicks + SampleTicks * (burst ? BurstInterval : 1);
        return new(CombatBenchmarkScenario.Seed, duration, teams, ships, Scripts: scripts, Setup: setup.ToString());
    }

    private static string Source(bool burst) => CpuCalibration.Workload + $$"""
        module.exports.loop = () => {
          {{(burst ? $"if(Game.time<{WarmupTicks}||(Game.time-{WarmupTicks})%{BurstInterval}!==0)return;" : "")}}
          if (Object.keys(Game.ships).length !== 10 || Game.systems['0'].find(FIND_SHIPS).length !== 100)
            throw new Error('Fleet observation mismatch');
          Memory.checksum = checksum;
          for (const ship of Object.values(Game.ships)) ship.stop();
          {{(burst ? "if(Game.cpu.tickLimit!==100)throw new Error('Burst bucket not charged');" : "")}}
          while (true) work(10000); // Consume the entire quota; only the production watchdog ends this tick.
        };
        """;

    private static string Id(int i) => "ship-" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
    private static string Owner(int i) => "owner-" + i;
}
