using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputNumericTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Real_consumer_overflow_preserves_original_context_bits_and_class(bool reloadOverflow)
    {
        var files = WeaponTailFixture.Files(capacity: reloadOverflow ? 2 : 1, volume: 1,
            duration: reloadOverflow ? 0 : 5000);
        WeaponSourceFixture.Value(files, 30, 116, reloadOverflow ? double.MaxValue / 1.5 : 1e100);
        if (!reloadOverflow) WeaponSourceFixture.Value(files, 20, 51, 1e-300);
        files.Seal(); var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request()));
        OutputModelAssertions.Check(run); var f = run.Value.Qualification!.Failure!;
        Assert.Equal(EveOrdinaryQualificationFailureKind.ConsumerArithmetic, f.Kind);
        Assert.Equal("NON_FINITE", f.Code);
        Assert.Null(f.Attempt); Assert.Null(f.ReadIndex); Assert.Single(run.Value.Qualification.CompletedWeaponChecks);
        Assert.Empty(run.Value.Qualification.CompletedWeaponTails);
        var attempted = reloadOverflow ? f.ReloadContext!.Failure!.AttemptedValue : f.WeaponContext!.AttemptedValue;
        Assert.True(double.IsPositiveInfinity(attempted!.Value));
        using var json = JsonDocument.Parse(EveOrdinaryStaticOutput.Serialize(run.Value));
        var failure = json.RootElement.GetProperty("qualification").GetProperty("failure");
        var context = reloadOverflow ? failure.GetProperty("reloadContext").GetProperty("failure")
            : failure.GetProperty("weaponContext");
        Assert.Equal(JsonValueKind.Null, context.GetProperty("attemptedValue").ValueKind);
        Assert.Equal("7ff0000000000000", context.GetProperty("attemptedValueBits").GetString());
        Assert.Equal("positiveInfinity", context.GetProperty("attemptedValueClass").GetString());
        if (reloadOverflow) Assert.Null(f.WeaponContext);
        else Assert.Equal(EveOrdinaryWeaponOperation.FiniteDivide, f.WeaponContext!.Operation);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Raw_reload_zero_sign_and_default_flight_zero_are_preserved(bool negative)
    {
        var duration = negative ? BitConverter.Int64BitsToDouble(long.MinValue) : 0.0;
        var files = WeaponTailFixture.Files(duration: duration, missile: true);
        WeaponSourceFixture.Edit(files, "dogmaAttributes", 552, r => r["defaultValue"] = -0.0);
        files.Seal(); var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request(1)));
        OutputModelAssertions.Check(run); var q = run.Value.Qualification!; Assert.True(q.IsComplete);
        Assert.Equal(BitConverter.DoubleToInt64Bits(duration),
            BitConverter.DoubleToInt64Bits(q.CompletedWeaponTails[0].Reload!.Projection!.ReloadSeconds));
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(q.CompletedMissileFlights[0].SignatureRadiusMeters));
        Assert.Null(q.CompletedMissileFlights[0].Reads[3].Source.ExplicitValue);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Actual_user_nonfinite_events_preserve_positive_and_negative_infinity(bool negative)
    {
        var files = WeaponTailFixture.Files(); var value = negative ? -double.MaxValue : double.MaxValue;
        AddUserEffect(files, value, value, operation: 2);
        files.Seal(); var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request(1)),
            [new("bad", 990030), new("ship", 990030), new("ship", 48)]);
        OutputModelAssertions.Check(run); Assert.Equal(EveNativeStaticState.Evaluated, run.Value.State);
        Assert.Contains(run.Value.Application!.Plan!.Expansions, p => p.Edges.Any(e =>
            e.TargetId == "ship" && e.TargetAttribute == 990030));
        Assert.Equal(1, run.Value.Evaluation!.FirstFaultIndex);
        Assert.Equal(StaticQueryStatus.ArithmeticFault, run.Value.Evaluation.Results[1].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, run.Value.Evaluation.Results[2].Status);
        Assert.Equal(1, Assert.Single(run.Explanation.Explanation!.Reads).RequestIndex);
        var action = Assert.Single(run.Explanation.Explanation.Events, e => e.Key.Attribute == 990030
            && e.ReplayEvent.Kind == AttributeReplayKind.Apply);
        Assert.Equal(AttributeFault.NonFinite, action.ReplayEvent.Fault);
        Assert.Equal(BitConverter.DoubleToInt64Bits(negative ? double.NegativeInfinity : double.PositiveInfinity),
            BitConverter.DoubleToInt64Bits(action.ReplayEvent.Result!.Value));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_default_unit_zero_and_duplicate_record_sources_preserve_full_order(bool hasDefault)
    {
        var files = WeaponTailFixture.Files();
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        var target = InstanceFixture.Attribute(990030, 0);
        if (hasDefault) target["defaultValue"] = -0.0;
        definitions.Add(target); definitions.Add((System.Text.Json.Nodes.JsonObject)target.DeepClone());
        definitions.Add(InstanceFixture.Attribute(990031));
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        units.Add(new System.Text.Json.Nodes.JsonObject { ["_key"] = 0, ["name"] = "Identity zero" });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray()); files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request(1)),
            [new("ship", 990030, true), new("ship", 990031)]);
        OutputModelAssertions.Check(run);
        var result = run.Value.Evaluation!.Results[0]; Assert.Equal(0, result.Definition!.UnitId);
        Assert.Equal(2, result.Definition.Record.Sources.Count);
        Assert.NotEqual(result.Definition.Record.Sources[0].Line, result.Definition.Record.Sources[1].Line);
        Assert.Equal(hasDefault ? long.MinValue : (long?)null, result.ValueBits);
        Assert.Equal(hasDefault ? StaticQueryStatus.Success : StaticQueryStatus.MissingValue, result.Status);
    }

    internal static void AddUserEffect(EveStaticData.StaticDataFixture files, double target, double source,
        int operation)
    {
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        definitions.Add(InstanceFixture.Attribute(990030)); definitions.Add(InstanceFixture.Attribute(990031));
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 10, 990030, target);
        NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 20, 990031, source);
        ApplicationFixture.AddEffect(files, 990032, 0,
            EffectFixture.Modifier("shipID", "ItemModifier", operation, 990031, 990030));
        WeaponSourceFixture.Edit(files, "typeDogma", 20, r => r["dogmaEffects"]!.AsArray().Add(
            new System.Text.Json.Nodes.JsonObject { ["effectID"] = 990032, ["isDefault"] = false }));
    }
}
