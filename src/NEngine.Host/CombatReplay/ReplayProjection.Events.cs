using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private long nextEvent, nextEffect, nextEntity;
    private readonly HashSet<string> allocated = new(StringComparer.Ordinal);

    private IReadOnlyList<ReplayEvent> Events(DomainEvent[] raw, IReadOnlyList<RecordedCommand> commands,
        IReadOnlyList<(RecordedCommand Command, string? Reason)> rejections)
    {
        var positions = new Dictionary<(long Sequence, int Role), double[]>();
        var applied = new Dictionary<(long Cause, EntityId Source, EntityId Target), double[]>();
        var sampledDamage = new Dictionary<long, double>();
        var commandIds = new Dictionary<long, long>();
        foreach (var e in raw)
        {
            if (e.Code == (int)EveEvent.WeaponSampled) sampledDamage.Add(e.CauseSequence, e.Value);
            if (e.Code == (int)ProjectionFact.CommandIdentity)
                commandIds.Add(e.CauseSequence, ((long)e.Reason << 32) | (uint)e.Value);
            if (e.Code is >= (int)ProjectionFact.PositionX and <= (int)ProjectionFact.PositionZ)
            {
                var key = (e.CauseSequence, e.Reason);
                if (!positions.TryGetValue(key, out var vector)) positions.Add(key, vector = new double[3]);
                vector[e.Code - (int)ProjectionFact.PositionX] = e.Value;
            }
            if (e.Code is >= (int)ProjectionFact.AppliedShield and <= (int)ProjectionFact.AppliedHull)
            {
                var key = (e.CauseSequence, e.Source, e.Target);
                if (!applied.TryGetValue(key, out var layers)) applied.Add(key, layers = new double[3]);
                layers[e.Code - (int)ProjectionFact.AppliedShield] += e.Value;
            }
        }
        var result = new List<ReplayEvent>();
        var submittedCommands = commands.ToDictionary(c => c.CommandSeq);
        foreach (var rejection in rejections)
        {
            var c = rejection.Command;
            result.Add(Event(runtime.World.TimeUs - CombatRuleSet.TickUs + 1, "commandRejected", c.Command.Ship,
                c.Command.Target, c.Command.Module, new() { ["commandSeq"] = c.CommandSeq,
                    ["reason"] = rejection.Reason }));
        }
        foreach (var e in raw)
        {
            if (e.Code == (int)ProjectionFact.ProjectileSpawned)
            { SpawnProjectile(e, positions, result); continue; }
            if (e.Code == (int)ProjectionFact.ProjectileRemoved)
            { RemoveProjectile(e, positions, result); continue; }
            if (e.Code == (int)ProjectionFact.DisplacementCompleted)
            {
                result.Add(Event(e.TimeUs, "displacementCompleted", Name(e.Source), null, null,
                    new() { ["commandSeq"] = commandIds[e.Sequence] }));
                continue;
            }
            if (e.Code == (int)ProjectionFact.PositionX && e.Reason == 3)
            {
                var body = projectiles[e.Subject.Index];
                projectiles[e.Subject.Index] = body with { Position = Point(positions[(e.CauseSequence, 3)]),
                    Velocity = Point(positions[(e.CauseSequence, 4)]),
                    Heading = Point(positions[(e.CauseSequence, 5)]) };
            }
            if (e.Code == (int)ProjectionFact.RadialPulseResolved)
            {
                result.Add(Event(e.TimeUs, "radialPulseResolved", Name(e.Source), null, null,
                    new() { ["commandSeq"] = commandIds[e.Sequence] }));
                continue;
            }
            if (e.Code >= 10000 && e.Code is not ((int)ProjectionFact.Deactivated
                or (int)ProjectionFact.LockStarted or (int)ProjectionFact.LockCompleted
                or (int)ProjectionFact.RadialPulseHit)) continue;
            if (e.Code == (int)EveEvent.DroneStateChanged)
            { DroneEvent(e, positions, result); continue; }
            if (e.Code is (int)EveEvent.ThermalRoll or (int)EveEvent.ThermalChance
                or (int)EveEvent.ModuleHeatDamaged or (int)EveEvent.ModuleBurnedOut)
            {
                var recipient = runtime.Definition.Ships[runtime.Definition.ShipOrdinal(e.Target)]
                    .Fitted!.Thermal!.Members[e.Reason].Path;
                var thermalKind = (EveEvent)e.Code switch
                {
                    EveEvent.ThermalRoll => "thermalRoll", EveEvent.ThermalChance => "thermalChance",
                    EveEvent.ModuleHeatDamaged => "moduleHeatDamaged", _ => "moduleBurnedOut",
                };
                result.Add(Event(e.TimeUs, thermalKind, Name(e.Source), Name(e.Target),
                    recipient, new() { ["value"] = e.Value,
                        ["sourceModule"] = ModulePath(runtime.Definition.ModuleOf(e.Subject)) }));
                continue;
            }
            var kind = Kind(e);
            if (kind is null) continue;
            var source = Name(e.Source);
            var target = Name(e.Target);
            var module = e.Subject != EntityId.None ? ModulePath(runtime.Definition.ModuleOf(e.Subject)) : null;
            // Pulse hits carry the damage channel in the numerical reason slot.
            var isPulse = e.Code == (int)ProjectionFact.RadialPulseHit;
            var details = new Dictionary<string, object?>
                { ["reason"] = EveReasonText.Of(isPulse ? EveReason.None : (EveReason)e.Reason) };
            if (e.Code is (int)EveEvent.StationDocked or (int)EveEvent.StationUndocked
                or (int)EveEvent.StationResupplied)
            {
                target = runtime.StationName;
                if (e.Code == (int)EveEvent.StationResupplied)
                {
                    details["chargeTypeId"] = runtime.Definition.Ships[
                        runtime.Definition.ShipOrdinal(e.Source)].Station!.ChargeTypeId;
                    details["quantity"] = e.Value;
                }
            }
            if (e.Code == (int)ProjectionFact.LockStarted)
            {
                details["startUs"] = e.TimeUs;
                details["completeUs"] = checked(e.TimeUs + (long)e.Value);
            }
            if (e.Code is (int)EveEvent.TurretResolved or (int)EveEvent.MissileImpacted)
            {
                var weapon = runtime.Definition.ModuleOf(e.Subject);
                details["damage"] = new { em = e.Value * weapon.Profile.Em, th = e.Value * weapon.Profile.Thermal,
                    ki = e.Value * weapon.Profile.Kinetic, ex = e.Value * weapon.Profile.Explosive };
                var loss = applied.GetValueOrDefault((e.CauseSequence, e.Source, e.Target)) ?? new double[3];
                details["applied"] = new { shield = loss[0], armor = loss[1], hull = loss[2] };
                if (e.Code == (int)EveEvent.TurretResolved)
                {
                    details["origin"] = Array.AsReadOnly(positions[(e.Sequence, 1)]);
                    details["impact"] = Array.AsReadOnly(positions[(e.Sequence, 2)]);
                    details["wrecking"] = e.Reason == (int)EveReason.Wrecking;
                    details["miss"] = e.Reason == (int)EveReason.Miss;
                    var damage = sampledDamage[e.CauseSequence];
                    details["hitQuality"] = damage == 0 ? null : e.Value / damage;
                }
                else
                {
                    details["pos"] = Array.AsReadOnly(positions[(e.Sequence, 2)]);
                    details["projectileId"] = launches[e.CauseSequence];
                }
            }
            if (isPulse)
            {
                if (commandIds.TryGetValue(e.Sequence, out var pulseCommandSeq))
                    details["commandSeq"] = pulseCommandSeq;
                var loss = applied.GetValueOrDefault((e.Sequence, e.Source, e.Target)) ?? new double[3];
                var channel = (PulseDamageChannel)e.Reason;
                details["damage"] = new
                {
                    em = channel == PulseDamageChannel.Em ? e.Value : 0d,
                    th = channel == PulseDamageChannel.Thermal ? e.Value : 0d,
                    ki = channel == PulseDamageChannel.Kinetic ? e.Value : 0d,
                    ex = channel == PulseDamageChannel.Explosive ? e.Value : 0d,
                };
                details["applied"] = new { shield = loss[0], armor = loss[1], hull = loss[2] };
            }
            if (e.Code == (int)EveEvent.MissileLaunched)
            {
                var spawn = raw.First(x => x.Code == (int)ProjectionFact.ProjectileSpawned
                    && x.CauseSequence == e.Sequence);
                var id = Allocate("missile");
                launches[e.CauseSequence] = id;
                launchIds[e.Sequence] = id;
                details["projectileId"] = id;
                details["origin"] = Array.AsReadOnly(positions[(spawn.Sequence, 1)]);
            }
            if (e.Code is (int)EveEvent.RepairApplied or (int)EveEvent.EnergyResolved)
            {
                details["amount"] = e.Value;
                details["origin"] = Array.AsReadOnly(positions[(e.Sequence, 1)]);
                details["impact"] = Array.AsReadOnly(positions[(e.Sequence, 2)]);
                var weapon = runtime.Definition.ModuleOf(e.Subject);
                if (e.Code == (int)EveEvent.RepairApplied)
                    details["layer"] = weapon.RepairLayer.ToString().ToLowerInvariant();
                else details["channel"] = Channel(weapon.Kind);
            }
            if (e.Code is (int)EveEvent.EffectStarted or (int)EveEvent.EffectEnded)
            {
                if (!EffectEvent(e, details)) continue;
            }
            if (e.Code == (int)EveEvent.WarpPaid) details["capacitorSpent"] = e.Value;
            if (e.Code == (int)EveEvent.WarpDeparted)
            { details["durationUs"] = (long)e.Value; details["arriveAtUs"] = e.TimeUs + (long)e.Value; }
            if (e.Code is (int)EveEvent.CommandAccepted or (int)EveEvent.CommandRejected)
            {
                if (!commandIds.TryGetValue(e.Sequence, out var commandId)) continue;
                var command = submittedCommands[commandId];
                details["commandSeq"] = command.CommandSeq;
                module = command.Command.Module;
                if (e.Subject != EntityId.None && runtime.Definition.ModuleOf(e.Subject).IsDroneWeapon)
                    details["memberId"] = droneInfos[runtime.Definition.ModuleOf(e.Subject).Drone].Id;
            }
            if (e.Code is (int)EveEvent.AmmunitionConsumed or (int)EveEvent.ReloadStarted
                or (int)EveEvent.ReloadCompleted)
            {
                var weapon = runtime.Definition.ModuleOf(e.Subject);
                details["chargeTypeId"] = weapon.Injection?.ChargeTypeId ?? weapon.ReloadChargeTypeId;
                details["quantity"] = e.Value;
            }
            if (e.Code == (int)EveEvent.ActivationFailed) blocked[source + "/" + module] = (string?)details["reason"];
            if (e.Code == (int)EveEvent.Activated) blocked[source + "/" + module] = null;
            if (e.Code == (int)EveEvent.ShipDestroyed)
            { details["killerId"] = source; details["pos"] = Array.AsReadOnly(positions[(e.Sequence, 2)]); }
            result.Add(Event(e.TimeUs, kind, source, target, module, details));
        }
        return result.AsReadOnly();
    }

    private ReplayEvent Event(long time, string kind, string? source, string? target, string? module,
        Dictionary<string, object?> fields) => new(nextEvent++, time, kind, source, target, module)
        { Details = Frozen(fields) };
    private string? Name(EntityId entity) => entity == EntityId.None ? null
        : runtime.Definition.IsDrone(entity) ? droneInfos[runtime.Definition.DroneOrdinal(entity)].Id
        : runtime.Definition.Name(entity);
    private string Allocate(string kind)
    {
        string id;
        do id = kind + "-" + ++nextEntity;
        while (infos.ContainsKey(id) || !allocated.Add(id));
        return id;
    }
    private static Vec3 Point(double[] v) => new(v[0], v[1], v[2]);
    private string? Kind(DomainEvent e) => (EveEvent)e.Code switch
    {
        (EveEvent)ProjectionFact.Deactivated => "deactivated",
        (EveEvent)ProjectionFact.LockStarted => "lockStarted",
        (EveEvent)ProjectionFact.LockCompleted => "lockCompleted",
        (EveEvent)ProjectionFact.RadialPulseHit => "radialPulseHit",
        EveEvent.TurretResolved => runtime.Definition.IsDrone(e.Source) ? "droneHit" : "turretShot",
        EveEvent.MissileLaunched => "missileLaunched", EveEvent.MissileImpacted => "missileImpact",
        EveEvent.EnergyResolved => "energy", EveEvent.RepairApplied => "repair", EveEvent.LockLost => "lockLost",
        EveEvent.EffectStarted => "effectStarted", EveEvent.EffectEnded => "effectEnded",
        EveEvent.Activated => "activated", EveEvent.ActivationFailed => "activationFailed",
        EveEvent.ReloadStarted => "reloadStarted", EveEvent.ReloadCompleted => "reloadCompleted",
        EveEvent.AmmunitionConsumed => "ammoConsumed", EveEvent.ShipDestroyed => "destroyed",
        EveEvent.CommandAccepted => "commandApplied", EveEvent.CommandRejected => "commandRejected",
        EveEvent.StationDocked => "docked", EveEvent.StationUndocked => "undocked",
        EveEvent.StationResupplied => "resupplied",
        EveEvent.WarpRequested => "warpRequested", EveEvent.WarpPaid => "warpPaid",
        EveEvent.WarpDeparted => "warpDeparted", EveEvent.WarpArrived => "warpArrived",
        EveEvent.WarpFailed => "warpFailed", EveEvent.WarpCancelled => "warpCancelled",
        EveEvent.DroneStateChanged => "droneState", _ => null,
    };
    private static string Channel(ModuleKind kind) => kind switch
    {
        ModuleKind.Neutralizer => "neut", ModuleKind.Nos => "nos", ModuleKind.RemoteCapacitor => "transfer",
        ModuleKind.Injection => "injection", ModuleKind.StasisWeb => "web", ModuleKind.TargetPainter => "paint",
        ModuleKind.WarpDisruption => "scram", ModuleKind.SensorDamp => "damp", ModuleKind.Ecm => "ecm",
        ModuleKind.TrackingDisruption => "disrupt", _ => "remoteRepair",
    };
}
