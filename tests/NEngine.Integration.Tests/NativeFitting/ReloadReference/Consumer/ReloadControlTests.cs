using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ReloadReference;

public sealed class ReloadControlTests
{
    [Fact]
    public void NineControlsKeepOriginalInputAndOnlyDeclaredSourceChanges()
    {
        Assert.Equal(9, ReloadCases.All.Length);
        foreach (var c in ReloadCases.All)
        {
            var changes = new JsonArray();
            var files = ReloadCases.Files(c, changes);
            var original = new StaticDataFixture();
            Assert.Equal(31, files.Content.Count);
            var changed = files.Content.Keys.Where(p => !files.Content[p].SequenceEqual(original.Content[p]))
                .Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(changes.Select(n => n!["File"]!.GetValue<string>()).Distinct()
                .Order(StringComparer.Ordinal), changed);
            if (c.Id.EndsWith("original", StringComparison.Ordinal))
            {
                Assert.Empty(changes); Assert.Equal(original.ManifestBytes, files.ManifestBytes);
            }
            else Assert.NotEmpty(changes);
            Assert.Equal(ReloadCases.Input(c), ReloadCases.Input(ReloadCases.All[c.Caracal ? 1 : 0]));
            if (!c.RemoveCapacity) continue;
            var result = files.Admit();
            Assert.Null(result.Types.Single(t => t.Record.Id == 501).Capacity);
            Assert.DoesNotContain(result.TypeDogma.Single(t => t.Record.Id == 501).Attributes,
                a => a.AttributeId == 38);
            var originalDefinition = original.Admit().Attributes.Single(a => a.Record.Id == 38);
            HullJson.Equal(ReloadObservation.Node(new { Definition = originalDefinition }),
                ReloadObservation.Node(new { Definition = result.Attributes.Single(a => a.Record.Id == 38) }),
                "absence-does-not-replace-definition-default");
        }
    }
}
