using System.Collections;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullValidation;

public sealed class HullValidationTests
{
    public static IEnumerable<object[]> Cases => HullCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Original_eighteen_real_plans_match_complete_frozen_hull_projection(string id)
    {
        var c = HullCases.All.Single(c => c.Id == id);
        var files = HullCases.Files(c, []);
        var plan = HullValidationAssertions.Plan(files, HullCases.Request(c));
        var result = EveOrdinaryHullValidation.Validate(plan);
        HullValidationAssertions.Projection(HullValidationAssertions.Read("HullReference", "expected.json")[id]!,
            result);
        HullValidationAssertions.Identity(plan, result, files);
        var gyroIndex = plan.Instances.Select((m, i) => (m, i)).Single(p => p.m.Id == "module.gyro1").i;
        Assert.True(gyroIndex > 3); // Interleaved charges must not change the request module index.
        if (result.SourceFault is { } fault)
        { Assert.Equal(3, fault.ModuleIndex); Assert.Equal(gyroIndex, fault.InstanceIndex); }
        if (id == "reversed-mismatch")
        {
            Assert.Equal(new[] { 1302, 1298 }, result.CheckedModules[3].Rules.Select(r => r.AttributeId));
            Assert.Equal(new[] { "module.gyro1/1298", "module.gyro1/1302" },
                Assert.Single(result.Diagnostics).Details.Dependencies);
        }
        if (id == "offline-mismatch") Assert.False(Assert.Single(result.Diagnostics).Origin.Module.Online);
    }

    [Theory]
    [InlineData("mapped-match")]
    [InlineData("mapped-mismatch")]
    [InlineData("mapped-no-dogma")]
    public void Mapped_types_values_match_full_new_public_capture_and_hull_projection(string id)
    {
        var changes = new JsonArray();
        var files = HullMappingCases.Files(id, changes);
        var request = HullMappingCases.Request();
        var plan = HullValidationAssertions.Plan(files, request);
        var result = EveOrdinaryHullValidation.Validate(plan);
        var expected = HullValidationAssertions.Read("HullValidation", id + ".json");
        using var fixture = new EffectFixture(files, request);
        HullJson.Equal(expected, HullCapture.Observe(fixture, request), id + "/complete public result");
        if (id == "mapped-no-dogma")
        {
            Assert.Null(expected["Analysis"]);
            Assert.Equal("SDE_RECORD_MISSING", expected["AnalyzeFailure"]!["Code"]!.GetValue<string>());
            Assert.Equal("typeDogma:520", expected["AnalyzeFailure"]!["Message"]!.GetValue<string>());
            // The full public result is preserved above. Its earlier SDE fault supplies no hull projection.
            // The equal mapped rule has an independently observed hull projection in the preceding control.
            HullValidationAssertions.Projection(
                HullValidationAssertions.Read("HullValidation", "mapped-mismatch.json"), result);
            Assert.Equal(EveOrdinaryHullStatus.Rejected, result.Status); Assert.Null(result.SourceFault);
        }
        else HullValidationAssertions.Projection(expected, result);
        HullValidationAssertions.Identity(plan, result, files);
        var module = Assert.Single(result.CheckedModules);
        var rule = Assert.Single(module.Rules);
        Assert.Equal(161, rule.AttributeId); Assert.Equal("types:520:volume", rule.Value.Origin);
        Assert.Same(module.Module.TypeSource, rule.Value.Source);
        Assert.Equal(0, module.ModuleIndex); Assert.Equal(2, module.InstanceIndex);
        if (id == "mapped-no-dogma") Assert.Null(module.TypeDogma);
        Assert.NotEmpty(changes);
    }

    [Fact]
    public void Equal_explicit_161_stays_in_place_and_retains_its_dogma_origin()
    {
        var files = HullMappingCases.Files("mapped-match", [], explicitValue: true);
        var plan = HullValidationAssertions.Plan(files, HullMappingCases.Request());
        var result = EveOrdinaryHullValidation.Validate(plan);
        Assert.Equal(EveOrdinaryHullStatus.LimitedComplete, result.Status);
        HullValidationAssertions.Identity(plan, result, files);
        var module = Assert.Single(result.CheckedModules);
        Assert.Equal(161, module.Module.Attributes.Keys.ElementAt(1));
        var rule = Assert.Single(module.Rules);
        Assert.Equal("typeDogma:520:161", rule.Value.Origin);
        Assert.Same(module.TypeDogma!.Record, rule.Value.Source);
        Assert.Equal(1, module.Module.Attributes.Keys.Count(id => id == 161));
        Assert.Equal(BitConverter.DoubleToInt64Bits(25), BitConverter.DoubleToInt64Bits(rule.Value.Value));
    }

    [Fact]
    public void Published_results_cannot_be_constructed_or_mutated_by_consumers()
    {
        var plan = HullValidationAssertions.Plan(HullCases.Files(new("all-mismatch", Group: 26, Type: 621), []),
            HullCases.Request(new("all-mismatch")));
        var result = EveOrdinaryHullValidation.Validate(plan);
        foreach (var type in new[] { typeof(EveOrdinaryHullResult), typeof(EveOrdinaryHullModule),
            typeof(EveOrdinaryHullRule), typeof(EveOrdinaryHullDiagnostic), typeof(EveOrdinaryHullDetails),
            typeof(EveOrdinaryHullSourceFault) })
        {
            Assert.Empty(type.GetConstructors());
            Assert.All(type.GetProperties(), property => Assert.Null(property.SetMethod));
            Assert.True(type.IsSealed);
        }
        Closed(result.CheckedModules); Closed(result.Diagnostics); Closed(result.CheckedModules[3].Rules);
        Closed(Assert.Single(result.Diagnostics).Details.Dependencies);
        Assert.DoesNotContain(typeof(EveOrdinaryHullResult).GetProperties(), p => p.PropertyType == typeof(bool));
    }

    private static void Closed(object collection)
    {
        var list = Assert.IsAssignableFrom<IList>(collection);
        Assert.True(list.IsReadOnly); Assert.True(list.IsFixedSize);
        Assert.Throws<NotSupportedException>(() => list.Clear());
        Assert.Throws<NotSupportedException>(() => list.RemoveAt(0));
    }
}
