using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;

public sealed class FinalWeaponPrefixTests
{
    [Theory]
    [InlineData("rule", false)] [InlineData("rule", true)]
    [InlineData("fault", false)] [InlineData("fault", true)]
    [InlineData("unsupported", false)] [InlineData("unsupported", true)]
    public void Later_pair_failure_preserves_complete_weapons_resources_warnings_and_stops_before_next_pair(
        string kind, bool explain)
    {
        var files = FinalWeaponFixture.Files();
        var module = ApplicationFixture.Rows(files, "typeDogma").Single(r => r["_key"]!.GetValue<int>() == 20);
        WeaponSourceFixture.Edit(files, "typeDogma", 21, r =>
        {
            r["dogmaAttributes"] = module["dogmaAttributes"]!.DeepClone();
            r["dogmaEffects"] = module["dogmaEffects"]!.DeepClone();
        });
        if (kind == "rule") WeaponSourceFixture.Value(files, 21, 160, 0);
        else if (kind == "fault") WeaponSourceFixture.DropValue(files, 21, 160);
        else
        {
            ApplicationFixture.AddEffect(files, 990002, 0,
                EffectFixture.Modifier("itemID", "ItemModifier", operation: 2, from: 160, target: 160));
            WeaponSourceFixture.Edit(files, "typeDogma", 21, r => r["dogmaEffects"]!.AsArray().Add(
                new JsonObject { ["effectID"] = 990002, ["isDefault"] = false }));
        }
        Value(files, 20, 50, 10); Value(files, 10, 48, 1);
        var request = InstanceFixture.BasicRequest();
        request["items"] = new JsonArray(new[] { "z.9", "a.1", "m.10" }.Select((id, i) =>
            (JsonNode?)new JsonObject { ["id"] = id, ["typeId"] = i == 1 ? 21 : 20,
                ["chargeTypeId"] = 30, ["online"] = true, ["slotIndex"] = i }).ToArray());
        using var f = new EffectFixture(files, request);
        var plan = FinalWeaponFixture.Plan(f);
        FinalWeaponAssertions.Plan(plan, plan.WeaponPlan!.ChargeValidation, request);
        var old = EveOrdinaryQualificationPlanning.CreateWithGroups(plan.Application).Plan!;
        var before = EveOrdinaryQualification.Consume(old, Query(old).BeginQualifiedEvaluation());
        Assert.True(before.IsComplete); Assert.Single(before.Warnings);
        var query = Query(plan); var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads); Assert.False(s.IsCompleted);
        Equal(Serialize(before.Resources.Select(r => new { r.Id, r.Unit, r.Used, r.Capacity })),
            Serialize(result.Resources.Select(r => new { r.Id, r.Unit, r.Used, r.Capacity })));
        Equal(Serialize(before.Warnings.Select(w => new { w.Code, w.Message, w.InstanceId, w.Details })),
            Serialize(result.Warnings.Select(w => new { w.Code, w.Message, w.InstanceId, w.Details })));
        Assert.Equal(before.Diagnostics, result.Diagnostics);
        var complete = Assert.Single(result.CompletedWeaponChecks);
        Assert.Same(plan.WeaponPlan!.Pairs[0], complete.PairPlan);
        Assert.Equal("z.9", complete.Installation.InstanceId);
        var later = plan.WeaponPlan.Pairs[1];
        Assert.Same(later.Pair, result.Failure!.WeaponContext!.Pair);
        Assert.Equal(later.RootOffset + (kind == "rule" ? 13 : kind == "fault" ? 11 : 10), result.Reads.Count);
        Assert.Equal(kind == "rule" ? EveOrdinaryQualificationFailureKind.WeaponParameters
            : kind == "fault" ? EveOrdinaryQualificationFailureKind.ReadFault
            : EveOrdinaryQualificationFailureKind.Unsupported, result.Failure.Kind);
        Assert.DoesNotContain(result.Reads.Where(r => r.ReadIndex >= plan.WeaponPlan.Pairs[0].RootOffset),
            r => r.Key.Item is "module.m.10" or "charge.m.10");
        foreach (var row in result.Resources)
            foreach (var read in row.Sources) Assert.Same(result.Reads[read.ReadIndex], read);
        foreach (var warning in result.Warnings)
            foreach (var read in warning.Sources) Assert.Same(result.Reads[read.ReadIndex], read);
        if (kind == "fault") Assert.Equal(AttributeFault.DefaultMissing, result.Failure.Attempt!.Fault);
        var replay = explain ? s.CompleteUserExplanation(false) : null;
        var evaluation = replay?.Evaluation ?? s.CompleteUserEvaluation(false);
        Assert.Empty(evaluation.CompletedRootIndices); if (replay is not null) Assert.Empty(replay.Reads);
        for (var i = 0; i < complete.Reads.Count; i++)
            Assert.Same(result.Reads[complete.PairPlan.RootOffset + i], complete.Reads[i]);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Turret_optimal_has_no_added_nonnegative_rule_and_zero_falloff_is_valid(bool explain)
    {
        var files = FinalWeaponFixture.Files();
        WeaponSourceFixture.Value(files, 20, 54, -1); WeaponSourceFixture.Value(files, 20, 158, -0.0);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f); var query = Query(plan);
        var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.True(result.IsComplete); Assert.Null(result.Failure);
        var row = Assert.Single(result.CompletedWeaponChecks);
        Assert.Equal(-1, row.Turret!.OptimalRange);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(row.Turret.Falloff));
        Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
        if (explain) s.CompleteUserExplanation(result.PermitsUserReads);
        else s.CompleteUserEvaluation(result.PermitsUserReads);
    }
}
