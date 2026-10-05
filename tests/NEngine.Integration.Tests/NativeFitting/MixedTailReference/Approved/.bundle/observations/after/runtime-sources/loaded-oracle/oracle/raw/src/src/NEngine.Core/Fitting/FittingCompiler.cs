using System.Text.RegularExpressions;

namespace NEngine.Core.Fitting;

/// <summary>Owns a catalog snapshot. Fitting and combat consume the same bound attribute graph.</summary>
public sealed class FittingCompiler
{
    private readonly FittingCatalog catalog;
    private readonly Dictionary<string, FittingType> types;
    public string CatalogHash { get; }
    private static readonly string[] SlotKinds = ["high", "mid", "low", "rig", "subsystem"];
    private static readonly (string Id, string Unit, string Capacity, string Usage)[] ResourceKinds =
    [ ("cpu", "cpu", "cpuCapacity", "cpuUsage"), ("powergrid", "pg", "powergridCapacity", "powergridUsage"),
      ("calibration", "scalar", "calibrationCapacity", "calibrationUsage") ];

    public FittingCompiler(FittingCatalog input)
    {
        if (input.SchemaVersion != 1 || input.Verification != "synthetic")
            throw new EngineException("CATALOG_UNSUPPORTED", "Only explicit synthetic catalog schema 1 is implemented.");
        catalog = Wire.Clone(input);
        CatalogHash = Wire.Hash(catalog);
        CheckId(catalog.Id); CheckId(catalog.Version);
        if (catalog.Types.Count is < 1 or > 5000 || catalog.Skills.Count > 2000
            || catalog.Types.Select(t => t.Id).Distinct().Count() != catalog.Types.Count
            || catalog.Skills.Select(s => s.Id).Distinct().Count() != catalog.Skills.Count)
            throw new EngineException("CATALOG_IDENTITIES", "Catalog type/skill identities must be unique and bounded.");
        types = catalog.Types.ToDictionary(t => t.Id, StringComparer.Ordinal);
        foreach (var type in catalog.Types)
        {
            CheckId(type.Id);
            if (type.Kind is not ("ship" or "module")) throw new EngineException("TYPE_KIND", type.Id);
            if (type.Kind == "module" && !SlotKinds.Contains(type.SlotKind)) throw new EngineException("SLOT_KIND", type.Id);
            if (type.Kind == "module" && (type.EffectImmunities.Count != 0 || type.EffectResistanceRefs.Count != 0))
                throw new EngineException("TEMPLATE_SCOPE", "Direct defense declarations belong to the hull; module defenses need attribute modifiers.");
            if (type.Kind == "module" && (type.Modes.Count != 0 || type.InitialModeId is not null || type.ModeSwitchCooldownRef is not null))
                throw new EngineException("TEMPLATE_SCOPE", "Tactical modes belong to the hull.");
            if (type.Slots.Any(s => !SlotKinds.Contains(s.Key) || s.Value is < 0 or > 32)
                || type.QuantityLimits.Any(l => string.IsNullOrWhiteSpace(l.Key) || l.Value is < 0 or > 1000))
                throw new EngineException("CATALOG_LIMIT", type.Id);
            foreach (var resource in ResourceKinds)
            {
                var name = type.Kind == "ship" ? resource.Capacity : resource.Usage;
                if (!type.Attributes.TryGetValue(name, out var def) || def.Unit != resource.Unit)
                    throw new EngineException("RESOURCE_DEFINITION", $"{type.Id}/{name} needs {resource.Unit}; explicit zero is required when unused.");
            }
            foreach (var (name, range) in type.MutableAttributes)
            {
                if (!type.Attributes.ContainsKey(name) || !double.IsFinite(range.Minimum) || !double.IsFinite(range.Maximum)
                    || range.Minimum > range.Maximum) throw new EngineException("MUTATION_DEFINITION", $"{type.Id}/{name}");
            }
        }
        foreach (var skill in catalog.Skills) CheckId(skill.Id);
    }

    public FittingAnalysis Analyze(FitBlueprint fit, string prefix = "fit")
    {
        var errors = ValidateStructure(fit);
        var analysis = new FittingAnalysis { BlueprintHash = Wire.Hash(fit), CatalogHash = CatalogHash,
            Verification = catalog.Verification, Errors = errors };
        if (errors.Count != 0) return analysis;
        var graph = Compile(fit, prefix);
        var values = new AttributeEvaluator(graph).EvaluateAll();
        double Read(string key, string unit)
        {
            if (!values.TryGetValue(key, out var trace)) throw new EngineException("UNKNOWN_ATTRIBUTE", key);
            if (trace.Final.Unit != unit) throw new EngineException("UNIT_MISMATCH", key);
            if (!double.IsFinite(trace.Final.Value) || trace.Final.Value < 0) throw new EngineException("RESOURCE_RANGE", key);
            return trace.Final.Value;
        }
        foreach (var resource in ResourceKinds)
        {
            // Offline modules occupy slots/hardpoints. Installed rigs still consume calibration.
            var usage = fit.Items.Where(i => i.Online || resource.Id == "calibration")
                .Sum(i => Read($"{prefix}.{i.Id}/{resource.Usage}", resource.Unit));
            var row = new ResourceUsage(resource.Id, resource.Unit, AttributeEvaluator.Finite(usage),
                Read($"{prefix}.ship/{resource.Capacity}", resource.Unit));
            analysis.Resources.Add(row);
            if (!row.WithinCapacity) analysis.Warnings.Add(new("RESOURCE_EXCEEDED", $"{row.Id}: {row.Used:R} > {row.Capacity:R}"));
        }
        var compiledShip = BuildShip(fit, prefix, "preview", Vec3.Zero, Vec3.Zero);
        var world = WorldFactory.Create(new() { Id = fit.Id + "-preview", Attributes = graph, Ships = [compiledShip] });
        return analysis with { Attributes = values, ModeId = compiledShip.InitialModeId,
            CombatCapabilities = world.Ships[0].Capabilities, Weapons = CombatMetrics.Weapons(world.Ships[0]) };
    }

    public List<FitIssue> ValidateStructure(FitBlueprint fit)
    {
        if (fit.SchemaVersion != 1) throw new EngineException("FIT_SCHEMA", "Unsupported blueprint version.");
        CheckId(fit.Id);
        if (string.IsNullOrWhiteSpace(fit.Name) || fit.Name.Length > 120 || fit.Tags.Count > 32
            || fit.Tags.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 80) || fit.Tags.Distinct().Count() != fit.Tags.Count)
            throw new EngineException("FIT_METADATA", "Invalid name or tags.");
        var ship = GetType(fit.ShipTypeId, "ship");
        if (fit.Items.Count > 128) throw new EngineException("FIT_SIZE", "Too many instances.");
        foreach (var (id, level) in fit.Skills)
            if (!catalog.Skills.Any(s => s.Id == id) || level is < 0 or > 5) throw new EngineException("SKILL_INVALID", id);
        var errors = new List<FitIssue>();
        var identities = new HashSet<string>(StringComparer.Ordinal);
        var slots = new HashSet<(string, int)>();
        var installed = new List<FittingType>();
        foreach (var item in fit.Items)
        {
            CheckId(item.Id);
            if (item.Id is "ship" or "pilot" || !identities.Add(item.Id)) throw new EngineException("INSTANCE_ID", item.Id);
            var type = GetType(item.TypeId, "module"); installed.Add(type);
            if (item.SlotKind != type.SlotKind || item.SlotIndex < 0 || item.SlotIndex >= ship.Slots.GetValueOrDefault(item.SlotKind))
                errors.Add(new("SLOT_UNAVAILABLE", $"{item.SlotKind}-{item.SlotIndex} cannot hold {type.Id}.", item.Id));
            if (!slots.Add((item.SlotKind, item.SlotIndex))) errors.Add(new("SLOT_OCCUPIED", "Two items occupy the same slot.", item.Id));
            foreach (var (name, value) in item.Mutations)
            {
                if (!type.MutableAttributes.TryGetValue(name, out var range)) throw new EngineException("MUTATION_NOT_ALLOWED", $"{item.Id}/{name}");
                if (!double.IsFinite(value) || value < range.Minimum || value > range.Maximum)
                    throw new EngineException("MUTATION_RANGE", $"{item.Id}/{name}");
            }
        }
        var limits = ship.QuantityLimits.Concat(installed.SelectMany(t => t.QuantityLimits))
            .GroupBy(l => l.Key).ToDictionary(g => g.Key, g => g.Min(l => l.Value));
        foreach (var (tag, limit) in limits.OrderBy(l => l.Key, StringComparer.Ordinal))
        {
            var count = installed.Count(t => t.Tags.Contains(tag));
            if (count > limit) errors.Add(new("QUANTITY_LIMIT", $"{tag}: {count} > {limit}."));
        }
        return errors;
    }

    public AttributeDocument Compile(FitBlueprint fit, string prefix = "fit")
    {
        CheckId(prefix);
        var errors = ValidateStructure(fit);
        if (errors.Count > 0) throw new EngineException("INSTALLATION_REJECTED", string.Join("; ", errors.Select(e => e.Message)));
        var ship = GetType(fit.ShipTypeId, "ship");
        var graph = new AttributeDocument { Id = fit.Id, Verification = catalog.Verification };
        AddObject(ship, "ship", [], true);
        graph.Objects.Add(new() { Id = prefix + ".pilot", Kind = "pilot", OwnerId = prefix + ".ship",
            Attributes = catalog.Skills.ToDictionary(s => s.Id, s => new AttributeDefinition("scalar",
                new Expression { Value = fit.Skills.GetValueOrDefault(s.Id) })) });
        foreach (var skill in catalog.Skills)
            AddModifiers(skill.Modifiers, "pilot", true, "skill-" + skill.Id);
        foreach (var item in fit.Items.OrderBy(i => i.Id, StringComparer.Ordinal))
            AddObject(GetType(item.TypeId, "module"), item.Id, item.Mutations, item.Online);
        return graph;

        void AddObject(FittingType type, string objectId, Dictionary<string, double> mutations, bool enabled)
        {
            var attrs = type.Attributes.ToDictionary(a => a.Key, a => new AttributeDefinition(a.Value.Unit,
                mutations.TryGetValue(a.Key, out var rolled) ? new() { Value = rolled, Unit = a.Value.Unit }
                    : Bind(a.Value.Base, prefix, objectId)));
            graph.Objects.Add(new() { Id = prefix + "." + objectId, Kind = type.Kind, OwnerId = prefix + ".ship", Tags = [.. type.Tags], Attributes = attrs });
            AddModifiers(type.Modifiers, objectId, enabled, "type");
        }
        void AddModifiers(IEnumerable<AttributeModifier> modifiers, string objectId, bool enabled, string origin)
        {
            foreach (var modifier in modifiers)
            {
                if (modifier.SourceId != "$self") throw new EngineException("TEMPLATE_SOURCE", "Template modifier source must be $self.");
                graph.Modifiers.Add(modifier with { Id = $"{prefix}.{objectId}.{origin}.{modifier.Id}",
                    SourceId = prefix + "." + objectId, Enabled = enabled && modifier.Enabled,
                    Target = modifier.Target with {
                        Ids = modifier.Target.Ids.Select(id => BindObject(id, prefix, objectId)).ToList(),
                        OwnerId = prefix + ".ship" // Never let a fitted effect leak into another participant's ship.
                    }, Value = Bind(modifier.Value, prefix, objectId) });
                if (modifier.Target.OwnerId is not (null or "$ship")) throw new EngineException("TEMPLATE_SCOPE", "Only local ship scope is supported by fitting templates.");
            }
        }
    }

    public static Scenario ToScenario(string id, IReadOnlyList<FittingParticipant> participants)
    {
        if (participants.Count is < 1 or > 32 || participants.Select(p => p.Id).Distinct().Count() != participants.Count)
            throw new EngineException("PARTICIPANTS", "Need unique participant identities.");
        var scenario = new Scenario { Id = id, Attributes = new() { Id = id + "-rules", Verification = "synthetic" } };
        foreach (var p in participants.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            var compiler = new FittingCompiler(p.Catalog);
            var analysis = compiler.Analyze(p.Blueprint, p.Id);
            if (!analysis.ResourcesValid) throw new EngineException("FIT_NOT_READY", "Installation and resource checks must pass before simulation.");
            var graph = compiler.Compile(p.Blueprint, p.Id);
            scenario.Attributes.Objects.AddRange(graph.Objects); scenario.Attributes.Modifiers.AddRange(graph.Modifiers);
            scenario.Ships.Add(compiler.BuildShip(p.Blueprint, p.Id, p.Team, p.Position, p.Velocity));
        }
        WorldFactory.Create(scenario); // Capability coverage and units are validated by the authoritative battle path.
        return scenario;
    }

    private ShipDefinition BuildShip(FitBlueprint fit, string prefix, string team, Vec3 position, Vec3 velocity)
    {
        var hull = GetType(fit.ShipTypeId, "ship");
        var ship = new ShipDefinition { Id = prefix, Team = team, Position = position, Velocity = velocity,
            HitpointsRef = prefix + ".ship/hitpoints", CapacitorRef = prefix + ".ship/capacitor", MaxSpeedRef = prefix + ".ship/maxSpeed",
            SignatureRadiusRef=hull.Attributes.ContainsKey("signatureRadius")?prefix+".ship/signatureRadius":null,
            InertiaTimeRef=hull.Attributes.ContainsKey("inertiaTime")?prefix+".ship/inertiaTime":null,
            PhysicalMotion=hull.Attributes.ContainsKey("mass")||hull.Attributes.ContainsKey("inertiaModifier")
                ?new(prefix+".ship/mass",prefix+".ship/inertiaModifier"):null,
            LockRangeRef = hull.Attributes.ContainsKey("lockRange") ? prefix + ".ship/lockRange" : null,
            LockDurationRef = hull.Attributes.ContainsKey("lockDuration") ? prefix + ".ship/lockDuration" : null,
            EffectImmunities = [.. hull.EffectImmunities],
            EffectResistanceRefs = hull.EffectResistanceRefs.ToDictionary(e => e.Key, e => BindReference(e.Value, prefix, "ship")),
            InitialModeId = fit.ModeId ?? hull.InitialModeId,
            ModeSwitchCooldownRef = hull.ModeSwitchCooldownRef is null ? null : BindReference(hull.ModeSwitchCooldownRef, prefix, "ship"),
            Modes = hull.Modes.Select(m => m with { Modifiers = m.Modifiers.Select(v => v with {
                PercentRef = BindReference(v.PercentRef, prefix, "ship") }).ToList() }).ToList() };
        foreach (var item in fit.Items.Where(i => i.Online).OrderBy(i => i.Id, StringComparer.Ordinal))
            foreach (var a in GetType(item.TypeId, "module").Abilities)
                ship.Abilities.Add(a with { Id = item.Id + "." + a.Id,
                    Stats = a.Stats.ToDictionary(s => s.Key, s => BindReference(s.Value, prefix, item.Id)),
                    Reload=a.Reload is null?null:a.Reload with{DurationRef=BindReference(a.Reload.DurationRef,prefix,item.Id)},
                    Vorton=a.Vorton is null?null:a.Vorton with{ArcRadiusRef=BindReference(a.Vorton.ArcRadiusRef,prefix,item.Id),
                        Application=new(BindReference(a.Vorton.Application.ExplosionRadiusRef,prefix,item.Id),BindReference(a.Vorton.Application.ExplosionVelocityRef,prefix,item.Id),BindReference(a.Vorton.Application.ReductionExponentRef,prefix,item.Id))},
                    Bomb=a.Bomb is null?null:a.Bomb with{SpeedRef=BindReference(a.Bomb.SpeedRef,prefix,item.Id),FuseRef=BindReference(a.Bomb.FuseRef,prefix,item.Id),HitpointsRef=BindReference(a.Bomb.HitpointsRef,prefix,item.Id)},
                    Turret=a.Turret is null?null:new(BindReference(a.Turret.TrackingRef,prefix,item.Id),BindReference(a.Turret.SignatureResolutionRef,prefix,item.Id),BindReference(a.Turret.FalloffRef,prefix,item.Id)),
                    MissileApplication=a.MissileApplication is null?null:new(BindReference(a.MissileApplication.ExplosionRadiusRef,prefix,item.Id),
                        BindReference(a.MissileApplication.ExplosionVelocityRef,prefix,item.Id),BindReference(a.MissileApplication.ReductionExponentRef,prefix,item.Id)),
                    Repair = a.Repair is null ? null : a.Repair with{AmountRef=BindReference(a.Repair.AmountRef,prefix,item.Id),FalloffRef=a.Repair.FalloffRef is null?null:BindReference(a.Repair.FalloffRef,prefix,item.Id)},
                    Energy = a.Energy is null ? null : a.Energy with{AmountRef=BindReference(a.Energy.AmountRef,prefix,item.Id),FalloffRef=a.Energy.FalloffRef is null?null:BindReference(a.Energy.FalloffRef,prefix,item.Id)},
                    Spool = a.Spool is null ? null : new(BindReference(a.Spool.StepPercentRef, prefix, item.Id), BindReference(a.Spool.MaximumBonusPercentRef, prefix, item.Id)),
                    Effects = a.Effects.Select(e => e with { DurationRef = e.DurationRef is null?null:BindReference(e.DurationRef, prefix, item.Id),
                        Propulsion=e.Propulsion is null?null:e.Propulsion with{MassAdditionRef=BindReference(e.Propulsion.MassAdditionRef,prefix,item.Id),
                            ThrustRef=BindReference(e.Propulsion.ThrustRef,prefix,item.Id),SpeedBonusPercentRef=BindReference(e.Propulsion.SpeedBonusPercentRef,prefix,item.Id),
                            SignatureBonusPercentRef=e.Propulsion.SignatureBonusPercentRef is null?null:BindReference(e.Propulsion.SignatureBonusPercentRef,prefix,item.Id)},
                        ChanceRef = BindReference(e.ChanceRef, prefix, item.Id),
                        PercentRef = e.PercentRef is null ? null : BindReference(e.PercentRef, prefix, item.Id) }).ToList() });
        return ship;
    }

    private FittingType GetType(string id, string kind) => types.TryGetValue(id, out var type) && type.Kind == kind ? type
        : throw new EngineException("TYPE_NOT_FOUND", $"{id} is not a supported {kind}.");
    private static string BindObject(string token, string prefix, string self) => token switch
    {
        "$self" => prefix + "." + self, "$ship" => prefix + ".ship", "$pilot" => prefix + ".pilot",
        _ => throw new EngineException("TEMPLATE_REFERENCE", "References must use $self, $ship or $pilot.")
    };
    private static string BindReference(string reference, string prefix, string self)
    {
        var parts = reference.Split('/');
        if (parts.Length != 2) throw new EngineException("TEMPLATE_REFERENCE", reference);
        return BindObject(parts[0], prefix, self) + "/" + parts[1];
    }
    private static Expression Bind(Expression expression, string prefix, string self) => expression with
    { Ref = expression.Ref is null ? null : BindReference(expression.Ref, prefix, self),
        Args = expression.Args.Select(a => Bind(a, prefix, self)).ToList() };
    internal static void CheckId(string id)
    {
        if (id is null || !Regex.IsMatch(id, "^[A-Za-z0-9][A-Za-z0-9_.-]{0,79}$", RegexOptions.CultureInvariant))
            throw new EngineException("INVALID_ID", "Identity must be 1..80 ASCII letters, digits, '.', '_' or '-'.");
    }
}
