using System.Text;
using System.Text.Json;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;

public sealed class DefaultBayHostTests
{
    [Theory]
    [InlineData("natural")] [InlineData("range-upper")] [InlineData("range-over")]
    [InlineData("count-intmax")] [InlineData("final-zero")] [InlineData("final-minus-zero")]
    [InlineData("final-negative")] [InlineData("count-over-final-negative")]
    [InlineData("count-negative")] [InlineData("bay-unit")] [InlineData("bandwidth-negative")]
    [InlineData("tail")] [InlineData("skip")] [InlineData("negative-zero")] [InlineData("context-negative")]
    public void Both_default_modes_obey_contract_bits_first_failure_sources_and_user_policy(string name)
    {
        var (files, input) = DefaultBayChecks.Input(name);
        var run = DefaultBayChecks.Run(files, input, name);
        if (name != "context-negative") return;
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.Contains(result.Diagnostics, d => d.Code == "SLOT_UNAVAILABLE");
            Assert.Contains(result.Warnings, d => d.Code == "RESOURCE_EXCEEDED" && d.Details!.ResourceId == "cpu");
            Assert.Equal(2, result.CompletedWeaponChecks.Count); Assert.Single(result.CompletedMissileFlights);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Both_default_host_modes_propagate_real_checked_overflow_without_a_result(bool explain)
    {
        var (files, input) = DefaultBayChecks.Input("count-intmax-plus-one");
        var service = new EveNativeStaticService(files.Admit());
        var error = explain ? Assert.Throws<OverflowException>(() =>
            service.ExplainOrdinaryInitialEvaluation(input, DefaultBayChecks.Users))
            : Assert.Throws<OverflowException>(() => service.EvaluateOrdinary(input, DefaultBayChecks.Users));
        Assert.Equal(EmptyDroneBayFixture.OverflowMessage, error.Message);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Zero_pairs_and_empty_modules_publish_bay_without_conditional_span_or_shared_result(bool empty)
    {
        var files = EmptyDroneBayFixture.Files("nonzero");
        var request = System.Text.Json.Nodes.JsonNode.Parse(EmptyDroneBayFixture.Input())!.AsObject();
        if (empty) request["items"] = new System.Text.Json.Nodes.JsonArray();
        else foreach (var item in request["items"]!.AsArray()) item!["chargeTypeId"] = null;
        var input = Encoding.UTF8.GetBytes(request.ToJsonString());
        var run = DefaultBayChecks.Run(files, input, "nonzero");
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.Empty(result.Plan.RootPlan.ReloadSpans); Assert.Empty(result.CompletedWeaponTails);
            Assert.Empty(result.CompletedWeaponChecks); Assert.All(result.Reads, r => Assert.Null(r.PlanOrdinal));
        }
        Assert.NotSame(run.Value.Qualification!.DroneBay, run.Explanation.Qualification!.DroneBay);
        Assert.NotSame(run.Value.Qualification.DroneBay!.Reads, run.Explanation.Qualification.DroneBay!.Reads);
    }

    [Theory]
    [InlineData("early-negative")] [InlineData("early-minus-zero")] [InlineData("early-unit")]
    public void Unreachable_range_controls_are_early_instance_errors_in_both_default_modes(string name)
    {
        var (files, input) = DefaultBayChecks.Input(name); var service = new EveNativeStaticService(files.Admit());
        var run = new OutputRun(service.EvaluateOrdinary(input, DefaultBayChecks.Users),
            service.ExplainOrdinaryInitialEvaluation(input, DefaultBayChecks.Users));
        Assert.Equal(EveNativeStaticState.InstanceRejected, run.Value.State);
        Assert.Equal(EveNativeStaticState.InstanceRejected, run.Explanation.State);
        Assert.Contains("458", run.Value.InstanceAdmission.Error!.Path);
        Assert.Contains("458", run.Explanation.InstanceAdmission.Error!.Path);
        Assert.Null(run.Value.Qualification); Assert.Null(run.Explanation.Qualification);
        Assert.Null(run.Value.Evaluation); Assert.Null(run.Explanation.Explanation); OutputModelAssertions.Check(run);
    }

    [Fact]
    public void Default_scope6_is_selected_while_explicit_scope4_helper_keeps_its_original_projection()
    {
        var (files, input) = DefaultBayChecks.Input("natural"); var data = files.Admit();
        var run = DefaultBayChecks.Run(files, input, "natural");
        var old = OutputPipeline.Run(data, input, DefaultBayChecks.Users);
        Assert.Equal(4, (int)old.Value.Qualification!.Scope);
        Assert.Equal(4, (int)old.Explanation.Qualification!.Scope);
        Assert.Null(old.Value.Qualification.DroneBay); Assert.Null(old.Explanation.Qualification.DroneBay);
        OutputModelAssertions.Check(old);
        using var json = JsonDocument.Parse(DefaultBayChecks.Bytes(old, false));
        Assert.False(json.RootElement.GetProperty("qualification").TryGetProperty("droneBay", out _));
        Assert.Equal(old.Value.Qualification.Reads.Select(r => (r.Key, r.ValueBits)),
            run.Value.Qualification!.Reads.Take(old.Value.Qualification.Reads.Count).Select(r => (r.Key, r.ValueBits)));
    }
}
