using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MutationTests
{
    private static readonly string Root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private static string EftOf(string id) => CaseFiles.ReadCase(Path.Combine(Root, "cases/fits", id + ".json")).Eft;
    private static Eft.Result Parse(string eft) => Eft.Parse(Shared.Data, eft, SkillProfile.AllFive);

    [Theory]
    [InlineData("mut-webifier-min")]
    [InlineData("mut-webifier-max")]
    [InlineData("mut-webifier-mixed")]
    [InlineData("mut-light-drone-max")]
    public void CompleteRollsSurviveNativeSyntaxAndResultNameAliases(string id)
    {
        var eft = EftOf(id);
        var parsed = Parse(eft);
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit!;
        var mutation = id.Contains("drone", StringComparison.Ordinal)
            ? Assert.Single(fit.Drones).Mutation! : Assert.Single(fit.Modules, m => m.Mutation is not null).Mutation!;
        var basis = Shared.Data.Name(Shared.Data.Type(mutation.BaseTypeId));
        var result = Shared.Data.Name(Shared.Data.Type(mutation.ResultTypeId));
        var header = eft.IndexOf("\n[1]", StringComparison.Ordinal);
        var alias = eft[..header].Replace(basis, result, StringComparison.Ordinal) + eft[header..];
        var first = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        var second = FitCompiler.Compile(Shared.Data, Parse(alias).Fit!).Evaluate();
        foreach (var (path, values) in first.Items) Assert.Equal(values, second.Items[path]);
    }

    [Theory]
    [InlineData("below")]
    [InlineData("above")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("unknown")]
    public void AdmissionRejectsInvalidRollsWithoutClamping(string invalid)
    {
        var parsed = Parse(EftOf("mut-webifier-min")).Fit!;
        var mutation = Assert.Single(parsed.Modules, m => m.Mutation is not null).Mutation!;
        var values = mutation.Values.Select(a => new TypeAttribute(a.Key, a.Value)).ToList();
        var index = values.FindIndex(a => a.AttributeId == 20); // negative web strength exercises reversed bounds
        var current = values[index].Value;
        if (invalid == "below") values[index] = new(20, Math.BitDecrement(current));
        else if (invalid == "above")
        {
            var max = Parse(EftOf("mut-webifier-max")).Fit!.Modules.Single(m => m.Mutation is not null).Mutation!;
            values[index] = new(20, Math.BitIncrement(max.Values[20]));
        }
        else if (invalid == "NaN") values[index] = new(20, double.NaN);
        else if (invalid == "Infinity") values[index] = new(20, double.PositiveInfinity);
        else if (invalid == "missing") values.RemoveAt(index);
        else if (invalid == "duplicate") values.Add(values[index]);
        else values[index] = new(999999, current);
        Assert.False(FitMutation.TryCreate(Shared.Data, mutation.BaseTypeId, mutation.MutaplasmidTypeId,
            values, out var rejected, out var error));
        Assert.Null(rejected);
        Assert.StartsWith("MUTATION_", error);
    }

    [Theory]
    [InlineData("block")]
    [InlineData("reference")]
    [InlineData("duplicate")]
    [InlineData("orphan")]
    [InlineData("pair")]
    [InlineData("item")]
    [InlineData("number")]
    public void MalformedBlocksAreInputErrors(string invalid)
    {
        var eft = EftOf("mut-webifier-min");
        var block = eft.IndexOf("\n[1]", StringComparison.Ordinal);
        var bad = invalid switch
        {
            "block" => eft[..eft.LastIndexOf('\n')],
            "reference" => eft[..block].Replace("[1]", "[2]", StringComparison.Ordinal) + eft[block..],
            "duplicate" => eft + eft[block..],
            "orphan" => eft[..block].Replace(" [1]", "", StringComparison.Ordinal) + eft[block..],
            "pair" => eft.Replace("Unstable Stasis Webifier", "Unstable Damage Control", StringComparison.Ordinal),
            "item" => eft[..block].Replace("Stasis Webifier II", "Warp Scrambler II", StringComparison.Ordinal)
                + eft[block..],
            _ => eft + ", cpu nope",
        };
        Assert.Contains(Parse(bad).Errors, e => e.Contains("MUTATION_", StringComparison.Ordinal));
    }

    [Fact]
    public void SameResultInstancesHaveIndependentRollsAndKeepOfflineState()
    {
        var min = EftOf("mut-webifier-min");
        var max = EftOf("mut-webifier-max");
        var block = min.IndexOf("\n[1]", StringComparison.Ordinal);
        var secondBlock = max[max.IndexOf("\n[1]", StringComparison.Ordinal)..]
            .Replace("[1]", "[2]", StringComparison.Ordinal);
        var eft = min[..block] + "\nStasis Webifier II /offline [2]" + min[block..] + secondBlock;
        var parsed = Parse(eft);
        Assert.Empty(parsed.Errors);
        var fit = FitCompiler.Compile(Shared.Data, parsed.Fit!);
        var items = fit.Evaluate().Items;
        Assert.NotEqual(items["med:0"][20], items["med:1"][20]);
        Assert.Equal(ModuleState.Offline, fit.Items.Single(i => i.Path == "med:1").State);
        var module = parsed.Fit!.Modules.First(m => m.Mutation is not null);
        var invalid = parsed.Fit with { Modules = [module with { TypeId = module.Mutation!.BaseTypeId }] };
        var rejected = FitCompiler.Compile(Shared.Data, invalid);
        Assert.Contains(rejected.Issues, i => i.Code == "MUTATION_PAIR");
        Assert.DoesNotContain(rejected.Items, i => i.Kind == ItemKind.Module);
    }
}
