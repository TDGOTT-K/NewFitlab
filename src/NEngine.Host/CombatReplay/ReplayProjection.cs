using System.Collections.ObjectModel;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private readonly ReplayWorld runtime;
    private readonly ScenarioSetup setup;
    private readonly DefenseApi defense;
    private readonly CapacitorApi capacitor;
    private readonly SpaceApi space;
    private readonly FittedApi fitted;
    private readonly TargetingApi targeting;
    private readonly ThermalApi thermal;
    private readonly ModuleProjectionSlot[][] moduleSlots;
    internal Action<double, long, int>? MeasureModules { get; set; }
    private readonly Dictionary<string, EntityInfo> infos = new(StringComparer.Ordinal);
    private readonly List<MissingField> missing = [];
    internal ReplayManifest Manifest { get; }
    internal EntityInfo Info(string id) => infos[id];
    internal int MaxLockedTargets(string id)
    {
        var ordinal = -1;
        for (var s = 0; s < runtime.Definition.Ships.Length; s++)
            if (runtime.Definition.Ships[s].Id == id) ordinal = s;
        return targeting.Maximum(runtime.Definition.Ship(ordinal));
    }

    internal ReplayProjection(ReplayWorld runtime, ScenarioSetup setup, CombatRuleSet rules)
    {
        this.runtime = runtime; this.setup = setup;
        defense = Api<DefenseApi>(EveModule.Defense); capacitor = Api<CapacitorApi>(EveModule.Capacitor);
        space = Api<SpaceApi>(EveModule.Space); fitted = Api<FittedApi>(EveModule.Fitted);
        targeting = Api<TargetingApi>(EveModule.Targeting); thermal = Api<ThermalApi>(EveModule.Fitted);
        moduleSlots = BuildModuleSlots();
        // Generated child identities must also stay disjoint from the public Station identity.
        if (runtime.HasStation) allocated.Add(runtime.StationName);

        var initial = new List<EntityInfo>();
        foreach (var ship in runtime.Definition.Ships)
        {
            var input = setup.Input.Ships.First(s => s.Id == ship.Id);
            var fit = setup.Fits[ship.Id];
            var a = setup.Baselines[ship.Id];
            var values = new Dictionary<string, double?>(StringComparer.Ordinal);
            foreach (var (name, attr) in BaseAttributes) values.Add(name, a.GetValueOrDefault(attr));
            var modules = fit.Items.Where(i => i.Kind == ItemKind.Module)
                .Select(i => new ReplayModuleInfo(i.Path!, i.TypeId, i.Path!.Split(':')[0])).ToArray();
            var info = new EntityInfo(ship.Id, "ship", ship.Team, null, null, input.Fit.HullTypeId,
                fit.Data.Type(input.Fit.HullTypeId).GroupId, input.Name, a[162], Frozen(values),
                Array.AsReadOnly(modules));
            infos.Add(info.Id, info); initial.Add(info);
            if (ship.Fitted?.Thermal is null)
            {
                missing.Add(new("heat", ship.Id, "no admitted runtime heat source"));
                missing.Add(new("modules.damaged", ship.Id, "no admitted thermal mechanism"));
            }
            missing.Add(new("modules.heat", ship.Id, "the thermal mechanism has no module temperature"));
            missing.Add(new("destroyed.killerId", ship.Id, "simultaneous damage batch has no killer attribution"));
            foreach (var item in fit.Items.Where(i => i.Other >= 0 && i.OutputKind == WeaponOutputKind.Missile))
                if (!fit.Data.TryGetTypeAttribute(fit.Data.Type(fit.Items[item.Other].TypeId), 162, out _))
                    missing.Add(new("radius", ship.Id + "/" + item.Path + "/missile", "charge has no SDE radius"));
        }
        for (var d = 0; d < runtime.Definition.Drones.Length; d++) DroneInfo(d);
        Manifest = new("combat-replay-v1", FitEvalContract.EngineVersion, setup.Fits.First().Value.Data.Build,
            rules.Id, setup.Input.Seed, CombatRuleSet.TickUs, Array.AsReadOnly(setup.Input.Teams.ToArray()),
            initial.AsReadOnly(), missing.AsReadOnly(), setup.Degraded, setup.SetupSourceHash);
    }

    internal ReplayFrame Frame(int tick, DomainEvent[] raw, IReadOnlyList<RecordedCommand> commands,
        IReadOnlyList<(RecordedCommand Command, string? Reason)> rejections)
    {
        var events = Events(raw, commands, rejections);
        var entities = new List<ReplayEntity>();
        for (var s = 0; s < runtime.Definition.Ships.Length; s++)
        {
            var entity = runtime.Definition.Ship(s);
            var ship = runtime.Definition.Ships[s];
            var info = infos[ship.Id];
            var body = space.Read(entity);
            var hp = defense.Hitpoints(entity, runtime.World.TimeUs);
            var cur = new Dictionary<string, double?>(StringComparer.Ordinal);
            var current = CurrentAttributes(entity, ship);
            foreach (var (name, value) in current) if (value != info.Base[name]) cur.Add(name, value);
            var locks = new List<ReplayLock>();
            for (var t = 0; t < runtime.Definition.Ships.Length; t++)
                if (targeting.Contains(entity, runtime.Definition.Ship(t)))
                    locks.Add(new(runtime.Definition.Ships[t].Id, "locked"));
            if (runtime.Definition.ReplayProjection)
                for (var slot = 0; slot < targeting.AcquisitionSlots; slot++)
                    if (targeting.Pending(entity, slot) is { Target.Index: >= 0 } pending)
                        locks.Add(new(runtime.Definition.Name(pending.Target), "locking",
                            pending.StartUs, pending.CompleteUs));
            var state = hp.Hull == 0 ? "destroyed" : Api<WarpTravelApi>(EveModule.Space).InTransit(entity)
                ? "warping" : runtime.HasStation && runtime.StationState(entity).Docked
                ? "docked" : "alive";
            var nav = Api<NavigationApi>(EveModule.Space).Read(entity);
            var heading = nav.Mode == NavigationMode.Align ? Vector(nav.Heading) : Heading(body.Velocity);
            entities.Add(new(ship.Id, Vector(body.Position), Vector(body.Velocity), heading,
                Array.AsReadOnly(new[] { hp.Shield, hp.Armor, hp.Hull }),
                capacitor.Amount(entity, runtime.World.TimeUs),
                state, Navigation(ship), locks.AsReadOnly(),
                Modules(s), RackHeat(entity), Frozen(cur), DroneGroups(s)));
        }
        ProjectChildren(entities);
        return new(tick, runtime.World.TimeUs, runtime.World.StateHash(), entities.AsReadOnly(),
            Effects(), events, Stations());
    }

    private ReplayHeat RackHeat(EntityId ship)
    {
        var thermal = Api<ThermalApi>(EveModule.Fitted);
        return thermal.Supported(ship) ? new(thermal.Rack(ship, 0).At(runtime.World.TimeUs),
            thermal.Rack(ship, 1).At(runtime.World.TimeUs), thermal.Rack(ship, 2).At(runtime.World.TimeUs))
            : new(null, null, null);
    }

    private IReadOnlyList<ReplayStation>? Stations()
    {
        if (!runtime.HasStation) return null;
        var states = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var s = 0; s < runtime.Definition.Ships.Length; s++)
            states[runtime.Definition.Ships[s].Id] = runtime.StationState(runtime.Definition.Ship(s)).Docked
                ? "docked" : "undocked";
        return [new(runtime.StationName, states)];
    }

    private ReplayNav Navigation(ShipDefinition ship)
    {
        if (runtime.Definition.ReplayProjection)
        {
            var ordinal = -1;
            for (var s = 0; s < runtime.Definition.Ships.Length; s++)
                if (runtime.Definition.Ships[s].Id == ship.Id) ordinal = s;
            var row = Api<NavigationApi>(EveModule.Space).Read(runtime.Definition.Ship(ordinal));
            if (row.Mode != NavigationMode.Stop)
                return new(row.Mode switch
                {
                    NavigationMode.Orbit => "orbit",
                    NavigationMode.KeepAtRange => "keepAtRange",
                    NavigationMode.Align => "alignTo",
                    NavigationMode.Warp => "warpTo",
                    _ => "approach",
                }, runtime.Definition.Name(row.Target), row.Mode == NavigationMode.Warp || row.Range > 0
                    ? row.Range : null, 1);
        }
        var thrust = ship.Motion?.Thrust ?? Vec3.Zero;
        return new(thrust == Vec3.Zero ? "stop" : "thrust", null, null, thrust.Length());
    }

    private T Api<T>(EveModule module) where T : class => runtime.Kernel.Api<T>(EveModules.Id(module));
    private static string ModulePath(FittedModule module) => module.Id;
    private static IReadOnlyList<double> Vector(Vec3 v) => Array.AsReadOnly(new[] { v.X, v.Y, v.Z });
    private static IReadOnlyList<double> Heading(Vec3 v)
    {
        if (v == Vec3.Zero) return Vector(new(1, 0, 0));

        // Preserve the ordered sum of squares and reciprocal multiplication for ordinary velocities.
        var squaredLength = v.X * v.X + v.Y * v.Y + v.Z * v.Z;
        if (double.IsNormal(squaredLength)) return Vector(v * (1 / Math.Sqrt(squaredLength)));

        // Scale first so a finite nonzero velocity has a squared length between 1 and 3.
        var largest = Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z)));
        var scaled = new Vec3(v.X / largest, v.Y / largest, v.Z / largest);
        return Vector(scaled * (1 / scaled.Length()));
    }
    private static ReadOnlyDictionary<string, T> Frozen<T>(Dictionary<string, T> values) => new(values);
    private static readonly (string Name, int Attribute)[] BaseAttributes =
    [
        ("shield", 263), ("armor", 265), ("hull", 9), ("capacitor", 482), ("maxSpeed", 37),
        ("signatureRadius", 552), ("lockRange", 76), ("scanResolution", 564),
        ("shieldEmResonance", 271), ("shieldExResonance", 272), ("shieldKiResonance", 273),
        ("shieldThResonance", 274), ("armorEmResonance", 267), ("armorExResonance", 268),
        ("armorKiResonance", 269), ("armorThResonance", 270), ("hullEmResonance", 113),
        ("hullExResonance", 111), ("hullKiResonance", 109), ("hullThResonance", 110),
    ];
}
