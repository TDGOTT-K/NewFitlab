using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public static class EveOrdinaryChargeValidation
{
    public static EveOrdinaryChargeResult Validate(EveFitInstancePlan plan)
        => Validate(plan, EveOrdinaryChargeScope.RawConventionalWeaponChargePair);

    public static EveOrdinaryChargeResult ValidateWithWeaponSources(EveFitInstancePlan plan)
        => Validate(plan, EveOrdinaryChargeScope.RawConventionalWeaponChargePairAndWeaponSources);

    private static EveOrdinaryChargeResult Validate(EveFitInstancePlan plan, EveOrdinaryChargeScope scope)
    {
        var completed = new List<EveOrdinaryChargeCompletedPair>();
        var attempts = new List<EveOrdinaryChargeAttempt>();
        var validated = new List<EveOrdinaryChargeAttempt>();
        var instanceIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < plan.Instances.Count; i++) instanceIndex.Add(plan.Instances[i].Id, i);
        var dogma = plan.Data.TypeDogma.ToDictionary(d => d.Record.Id);
        var definitions = plan.Data.Attributes.ToDictionary(d => d.Record.Id);
        var moduleIndex = -1;
        for (var i = 0; i < plan.Instances.Count; i++)
        {
            var module = plan.Instances[i];
            if (module.CategoryId != 7) continue;
            moduleIndex++;
            if (module.OtherId is null) continue;
            var chargeIndex = instanceIndex[module.OtherId];
            var charge = plan.Instances[chargeIndex];
            dogma.TryGetValue(module.TypeId, out var moduleDogma);
            dogma.TryGetValue(charge.TypeId, out var chargeDogma);
            var pair = new EveOrdinaryChargePair(completed.Count, moduleIndex, i, chargeIndex,
                module, charge, moduleDogma, chargeDogma);
            var barrier = EveOrdinaryChargeClassification.Classify(pair, out var family);
            if (barrier.HasValue)
                return Finish(new(EveOrdinaryChargeFailureKind.Capability,
                    "ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", "Loaded pair is outside ordinary charge capability.",
                    null, null, pair, null, barrier));
            var allowed = new List<double>();
            foreach (var key in new[] { 604, 605, 606, 609, 610 })
            {
                if (!moduleDogma!.Attributes.Any(a => a.AttributeId == key)) continue;
                var error = Read(pair, module, i, key, 115, out var value);
                if (error is not null) return Finish(error);
                allowed.Add(value);
            }
            if (!allowed.Contains(charge.GroupId))
                return Finish(new(EveOrdinaryChargeFailureKind.Group, "EVE_CHARGE_INCOMPATIBLE",
                    "Charge group is not admitted by the module.", null, null, pair, null));
            if (family == EveOrdinaryChargeFamily.ConventionalTurret)
            {
                var error = Read(pair, module, i, 128, 117, out var moduleSize);
                if (error is not null) return Finish(error);
                error = Read(pair, charge, chargeIndex, 128, 117, out var chargeSize);
                if (error is not null) return Finish(error);
                if (moduleSize != chargeSize)
                    return Finish(new(EveOrdinaryChargeFailureKind.Size, "EVE_CHARGE_SIZE",
                        "Charge size does not match the weapon.", null, null, pair, attempts[^1]));
            }
            if (scope == EveOrdinaryChargeScope.RawConventionalWeaponChargePairAndWeaponSources)
            {
                var error = Read(pair, module, i, 51, 101, out var milliseconds);
                if (error is not null) return Finish(error);
                if (milliseconds / 1000 <= 0)
                    return Finish(new(EveOrdinaryChargeFailureKind.Value, "EVE_CYCLE", "Cycle must be positive.",
                        null, null, pair, attempts[^1]));
                if (family == EveOrdinaryChargeFamily.ConventionalTurret)
                {
                    error = Read(pair, module, i, 64, 104, out _);
                    if (error is not null) return Finish(error);
                }
                foreach (var key in new[] { 114, 116, 117, 118 })
                {
                    error = Read(pair, charge, chargeIndex, key, 113, out _);
                    if (error is not null) return Finish(error);
                }
            }
            completed.Add(new(pair, family));
        }
        return Finish(null);

        EveOrdinaryChargeResult Finish(EveOrdinaryChargeFailure? error)
            => new(plan, completed, attempts, validated, error, scope);

        EveOrdinaryChargeFailure? Read(EveOrdinaryChargePair pair, EveFitInstance instance,
            int index, int attribute, int unit, out double number)
        {
            var raw = plan.Data.Attribute(instance.TypeId, attribute);
            definitions.TryGetValue(attribute, out var definition);
            var attempt = new EveOrdinaryChargeAttempt(pair, instance, index, attribute, unit, raw, definition);
            attempts.Add(attempt);
            number = default;
            if (raw.Status == EveAttributeValueStatus.AttributeMissing)
                return new(EveOrdinaryChargeFailureKind.Data, "SDE_RECORD_MISSING", $"dogmaAttributes:{attribute}",
                    new(ResourceId: "dogmaAttributes",
                        Dependencies: Array.AsReadOnly(new[] { $"dogmaAttributes/{attribute}" })),
                    null, pair, attempt);
            if (raw.Status == EveAttributeValueStatus.ValueMissing)
                return new(EveOrdinaryChargeFailureKind.Data, "SDE_ATTRIBUTE_MISSING",
                    $"type {instance.TypeId} has no explicit attribute {attribute}.", null, null, pair, attempt);
            if (raw.UnitId != unit)
                return new(EveOrdinaryChargeFailureKind.Unit, "EVE_UNIT",
                    $"attribute {attribute} expected SDE unit {unit}.", null, null, pair, attempt);
            if (raw.Value < 0)
                return new(EveOrdinaryChargeFailureKind.Value, "EVE_VALUE",
                    $"attribute {attribute} must be nonnegative.", null, null, pair, attempt);
            number = raw.Value!.Value;
            validated.Add(attempt);
            return null;
        }
    }
}
