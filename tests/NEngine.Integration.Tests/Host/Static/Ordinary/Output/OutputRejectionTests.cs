using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputRejectionTests
{
    [Theory]
    [InlineData("charge", EveNativeStaticState.ChargeRejected)]
    [InlineData("application", EveNativeStaticState.ApplicationRejected)]
    [InlineData("planning", EveNativeStaticState.QualificationRejected)]
    [InlineData("consumer", EveNativeStaticState.QualificationRejected)]
    public void Legacy_explanation_preserves_real_ordinary_rejection(string stage, EveNativeStaticState expected)
    {
        var files = WeaponTailFixture.Files(capacity: stage == "consumer" ? 0 : 1, volume: 1);
        var request = WeaponTailFixture.Request(1);
        if (stage == "charge") WeaponSourceFixture.Value(files, 20, 51, 0);
        if (stage == "application") request["items"]![0]!["overheated"] = true;
        if (stage == "planning")
        {
            // A reachable definition is absent; application still succeeds, cold roots reject.
            var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
            definitions.Remove(definitions.Single(a => a["_key"]!.GetValue<int>() == 102));
            InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        }
        files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(request));
        Assert.Equal(expected, run.Value.State); Assert.Equal(expected, run.Explanation.State);
        OutputModelAssertions.Check(run);
        using var document = JsonDocument.Parse(EveNativeStaticExplanationOutput.Serialize(run.Explanation));
        Assert.Equal(expected.ToString(), document.RootElement.GetProperty("result").GetProperty("state").GetString());
    }

    [Theory]
    [InlineData(0, EveNativeStaticState.InstanceRejected)]
    [InlineData(1, EveNativeStaticState.GraphRejected)]
    [InlineData(2, EveNativeStaticState.Evaluated)]
    public void Remaining_states_preserve_null_and_pending_boundaries(int state, EveNativeStaticState expected)
    {
        var files = WeaponTailFixture.Files(); files.Seal();
        var input = state == 0 ? System.Text.Encoding.UTF8.GetBytes("{}")
            : InstanceFixture.Bytes(WeaponTailFixture.Request(1));
        var run = OutputPipeline.Run(files.Admit(), input, state == 1 ? [] : null);
        Assert.Equal(expected, run.Value.State); Assert.Equal(expected, run.Explanation.State);
        OutputModelAssertions.Check(run);
        if (state == 0) Assert.Null(run.Value.ChargeValidation);
        else
        {
            var p = run.Value.InstanceAdmission.Plan!;
            Assert.Equal(EveFitPendingStatus.Pending, p.Effects);
            Assert.Equal(EveFitPendingStatus.Pending, p.ChargeCompatibility);
            Assert.Equal(EveFitPendingStatus.Pending, p.ActivationApplicability);
            Assert.Equal(EveFitPendingStatus.Pending, p.Installation);
            Assert.Equal(EveFitPendingStatus.Pending, p.Resources);
            if (state == 1) { Assert.Null(run.Value.Evaluation); Assert.Null(run.Value.Qualification); }
        }
    }
}
