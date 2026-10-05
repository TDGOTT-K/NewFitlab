using System.Text;
using System.Text.Json.Nodes;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;

public sealed class EmptyDroneHostOutputTests
{
    [Fact]
    public void Duplicate_real_count_definition_sources_survive_full_default_stage_projection_in_original_order()
    {
        var files = EmptyDroneFixture.Files("natural", []);
        var path = files.Content.Keys.Single(p => Path.GetFileNameWithoutExtension(p) == "dogmaAttributes"
            && StaticDataFixture.Lines(files.Content[p]).Any(l => JsonNode.Parse(l)!["_key"]!.GetValue<int>() == 352));
        var rows = StaticDataFixture.Lines(files.Content[path]);
        rows.Add(rows.Single(l => JsonNode.Parse(l)!["_key"]!.GetValue<int>() == 352));
        files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', rows) + "\n"); files.Seal();
        var input = MixedTailCases.Input(new("gun-missile"));
        using var fixture = new WeaponFixture(files, input);
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), input);
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            var read = result.Reads[^3]; Assert.Equal(352, read.Key.Attribute);
            Assert.Equal(2, read.Source.Definition.Record.Sources.Count);
            Assert.True(read.Source.Definition.Record.Sources[0].Line < read.Source.Definition.Record.Sources[1].Line);
            Assert.Same(read.Source.Definition.Record, read.Source.BaseSource);
            Assert.Same(read, Assert.Single(result.Resources.Single(r => r.Id == "activeDrones").Sources));
        }
        // OutputModelAssertions walks all Source records, including duplicate entries; no writer oracle.
        OutputModelAssertions.Check(run);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Real_default_consumer_nonfinite_attempt_keeps_bits_class_and_unread_suffix(bool reload)
    {
        var files = WeaponTailFixture.Files(capacity: reload ? 2 : 1, volume: 1, duration: reload ? 0 : 5000);
        WeaponSourceFixture.Value(files, 30, 116, reload ? double.MaxValue / 1.5 : 1e100);
        if (!reload) WeaponSourceFixture.Value(files, 20, 51, 1e-300);
        files.Seal();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request());
        var run = EmptyDroneHostChecks.Run(new(files.Admit()), input, [new("ship", 49), new("ship", 48)]);
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.Equal("NON_FINITE", result.Failure!.Code); Assert.Equal(5, result.Resources.Count);
            Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedWeaponTails);
            var attempted = reload ? result.Failure.ReloadContext!.Failure!.AttemptedValue
                : result.Failure.WeaponContext!.AttemptedValue;
            Assert.True(double.IsPositiveInfinity(attempted!.Value));
            Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
        }
    }
}
