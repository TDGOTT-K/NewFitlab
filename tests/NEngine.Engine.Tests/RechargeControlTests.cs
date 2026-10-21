using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RechargeControlTests
{
    [Theory, InlineData(0), InlineData(19400000), InlineData(21100000), InlineData(119700000)]
    public void Authentic_paid_schedule_matches_native_anchors_and_replays_without_thermal_adapters(long checkpoint)
    {
        var directory = Path.Combine(Path.GetFullPath("../../../../..", AppContext.BaseDirectory),
            "tests/fixtures/recharge-control/combat-heat-source-local-shield");
        using var provenance = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "provenance.json")));
        Assert.Equal("53ac75391ce1673a2fb591e676a351d10ef51c26",
            provenance.RootElement.GetProperty("sourceCommit").GetString());
        Assert.Equal("fe4672ada4a18d0cbbf041cda47791221e0dac99036bb777fdf157eea14204e1",
            provenance.RootElement.GetProperty("coreDllSha256").GetString());
        byte[] Read(string name)
        {
            using var stream = File.OpenRead(Path.Combine(directory, name + ".gz"));
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var bytes = new MemoryStream();
            gzip.CopyTo(bytes);
            return bytes.ToArray();
        }
        var raw = Read("raw.json");
        Assert.Equal("cdfaddcbd81ba72d64c9f4edd57bad3f5124d9e8e808745612c6d69b9090668d",
            Convert.ToHexStringLower(SHA256.HashData(raw)));
        foreach (var file in provenance.RootElement.GetProperty("sha256").EnumerateObject())
            Assert.Equal(file.Value.GetString(), Convert.ToHexStringLower(SHA256.HashData(file.Name == "raw.json"
                ? raw : Read(file.Name))));
        using var document = JsonDocument.Parse(raw);
        var data = document.RootElement;
        var frames = data.GetProperty("frames").EnumerateArray().ToArray();
        var initial = frames[0].GetProperty("ships")[0].GetProperty("hull").GetProperty("capacitorRecharge");
        var capacity = initial.GetProperty("capacity").GetDouble();
        var seconds = initial.GetProperty("rechargeSeconds").GetDouble();
        CombatLayerInput layer = new(1, 1, new(1, 1, 1, 1));
        var definition = CombatAdmission.Compile(new(17, [new("owner", "owner", Vec3.Zero, Vec3.Zero, 1, 1, 1,
            capacity, seconds, initial.GetProperty("anchorAmount").GetDouble(), 1, layer, layer, layer, [], [])]))
            .Value!.Definition;
        var paid = data.GetProperty("events").EnumerateArray()
            .Where(e => e.GetProperty("kind").GetString() == "Activated").ToArray();
        Assert.Equal(75, paid.Length);
        var admitted = SimulationAdmission.Compile(new(1, 1, EvePhases.Count, 128, 256,
            [new CapacitorFactory(definition), new Payments(paid)], [], EvePhases.Policies())).Value!;
        var sim = new Simulation(admitted);
        sim.AdvanceTo(checkpoint);
        sim.DrainEvents();
        var saved = sim.Capture();
        Verify(sim);
        var hash = sim.StateHash();
        var events = sim.DrainEvents();
        foreach (var replay in new[] { sim, new Simulation(admitted) })
        {
            replay.Restore(saved);
            Verify(replay);
            Assert.Equal(hash, replay.StateHash());
            Assert.Equal(events, replay.DrainEvents());
        }

        void Verify(Simulation simulation)
        {
            var cap = simulation.Api<CapacitorApi>(new(0));
            var probe = simulation.Api<Payments>(new(1));
            foreach (var frame in frames.Where(f => f.GetProperty("timeUs").GetInt64() >= checkpoint))
            {
                var time = frame.GetProperty("timeUs").GetInt64();
                simulation.AdvanceTo(time);
                var expected = frame.GetProperty("ships")[0].GetProperty("hull").GetProperty("capacitorRecharge");
                Assert.Equal(expected.GetProperty("anchorUs").GetInt64(), probe.Anchor.AnchorUs);
                Assert.Equal(expected.GetProperty("anchorAmount").GetDouble(), probe.Anchor.AnchorAmount);
                Assert.Equal(data.GetProperty("stats").GetProperty(time + "/ships/owner/capacitor").GetDouble(),
                    cap.Amount(new(0, 0), time));
                var before = simulation.StateHash();
                _ = cap.Amount(new(0, 0), time + 1);
                Assert.Equal(before, simulation.StateHash()); // Observations never re-anchor.
            }
        }
    }

    // Replay authentic paid inputs through the actual capacitor owner, not a simulated thermal source.
    private sealed class Payments(JsonElement[] paid) : IModuleFactory, ISimulationModule
    {
        private ITableView<CapacitorRow> rows = null!;
        private CapacitorApi api = null!;
        private CapacitorCommands commands = null!;
        public ModuleId Id => new(1);
        public ISimulationModule Create() => new Payments(paid);
        public CapacitorRow Anchor => rows.Read(new(0, 0));
        public void Initialize(ModuleContext context)
        {
            context.Publish(this);
            for (var i = 0; i < paid.Length; i++)
                context.Schedule(new(paid[i].GetProperty("timeUs").GetInt64(),
                    EvePhases.Id(EvePhase.OrdinaryActivation), 0, Id, i, new(0, 0), 0, 0));
        }
        public void Bind(ModuleContext context)
        {
            rows = context.ReadTable<CapacitorRow>(new(0), 0);
            api = context.Api<CapacitorApi>(new(0));
            commands = CapacitorCommands.Bind(context);
        }
        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            var cost = paid[item.Data.Code].GetProperty("amount").GetDouble();
            Assert.True(api.Amount(new(0, 0), context.TimeUs) >= cost);
            commands.Spend(new(0, 0), EntityId.None, cost);
            context.Emit(1, new(0, 0), new(0, 0), EntityId.None, cost);
        }
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
    }
}
