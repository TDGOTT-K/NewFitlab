using System.Text.Json;
using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class EftCargoTests
{
    private static Eft.Result Parse(string text) => Eft.Parse(Shared.Data, text, SkillProfile.AllFive);
    private static int Type(string name)
    {
        Assert.True(Shared.Data.TryFindType(name, out var id));
        return id;
    }

    [Fact]
    public void MixedCargoPreservesStacksWithoutFittingDronesBoostersChargesOrSpares()
    {
        var parsed = Parse("[Tristan, mixed]\nDamage Control II\n\nHobgoblin II x2\n\n" +
            "Standard Drop Booster\n\nHobgoblin II x3\nImproved Drop Booster x1\nEMP S x40\n" +
            "Damage Control II x2\nHobgoblin II x1\nFirbolg I x4\nCybernetic Subprocessor - Basic x1");
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit!;
        Assert.Single(fit.Modules);
        Assert.Equal(2, Assert.Single(fit.Drones).Count);
        Assert.Equal(Type("Standard Drop Booster"), Assert.Single(fit.Boosters));
        Assert.Empty(fit.Implants);
        Assert.Equal(new[] { ("Hobgoblin II", 3), ("Improved Drop Booster", 1), ("EMP S", 40),
            ("Damage Control II", 2), ("Hobgoblin II", 1), ("Firbolg I", 4),
            ("Cybernetic Subprocessor - Basic", 1) }.Select(s => new FitCargo(Type(s.Item1), s.Item2)), fit.Cargo);
        var withCargo = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        var without = FitCompiler.Compile(Shared.Data, fit with { Cargo = [] }).Evaluate();
        Assert.Equal(without.Stats, withCargo.Stats);
        Assert.Equal(without.Issues, withCargo.Issues);
        Assert.Equal(without.Items.Keys, withCargo.Items.Keys);
        foreach (var (path, values) in without.Items) Assert.Equal(values, withCargo.Items[path]);
        var exported = Eft.Export(Shared.Data, fit);
        var again = Parse(exported);
        Assert.Empty(again.Errors);
        Assert.Equal(fit.Cargo, again.Fit!.Cargo);
        Assert.Equal(fit.Modules, again.Fit.Modules);
        Assert.Equal(fit.Drones, again.Fit.Drones);
        Assert.Equal(fit.Boosters, again.Fit.Boosters);
        Assert.Equal(exported, Eft.Export(Shared.Data, again.Fit));
    }

    public static IEnumerable<object?[]> ImportCases() => JsonSerializer.Deserialize<string?[][]>(File.ReadAllText(
        Path.Combine(Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "tests/fixtures/eft-import.json")))!;

    [Theory, MemberData(nameof(ImportCases))]
    public void CargoAndInstalledEntitiesRoundTrip(string lines, string hull, string? modulePath)
    {
        var parsed = Parse($"[{hull}, cargo]\n{lines}");
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit!;
        Assert.Equal(modulePath is null ? [] : new[] { modulePath }, fit.Modules.Select(FitInput.Path));
        Assert.Empty(fit.Drones);
        Assert.Equal(lines.Contains("Cybernetic Subprocessor - Basic\n") ? 1 : 0, fit.Implants.Count);
        Assert.Equal(lines.StartsWith("Standard", StringComparison.Ordinal) ? 1 : 0, fit.Boosters.Count);
        Assert.NotEmpty(fit.Cargo);
        Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, fit).Issues, i => i.Severity == IssueSeverity.Error);
        Assert.All(fit.Modules, m => Assert.Equal(lines.Contains("/offline", StringComparison.Ordinal)
            ? ModuleState.Offline : ModuleState.Online, m.State));
        var again = Parse(Eft.Export(Shared.Data, fit));
        Assert.Empty(again.Errors);
        Assert.Equal(fit.Modules, again.Fit!.Modules);
        Assert.Equal(fit.Implants, again.Fit.Implants);
        Assert.Equal(fit.Cargo, again.Fit.Cargo);
    }

    [Theory]
    [InlineData("Hobgoblin II")]
    [InlineData("Firbolg I")]
    public void LaterHomogeneousSectionIsCargoButFirstBayKeepsItsQuantity(string item)
    {
        var parsed = Parse($"[Ragnarok, bays]\n{item} x5\n\n{item} x2");
        Assert.Empty(parsed.Errors);
        Assert.Equal(5, Assert.Single(parsed.Fit!.Drones).Count);
        Assert.Equal(new FitCargo(Type(item), 2), Assert.Single(parsed.Fit.Cargo));
    }

    [Fact]
    public void UnknownCargoNamesRemainLineErrors()
        => Assert.Contains(Parse("[Rifter, error]\n[Cargo]\nNo such cargo item x1").Errors,
            e => e == "line 3: unknown item 'No such cargo item'");

    [Theory]
    [InlineData("mut-webifier-min")]
    [InlineData("mut-light-drone-max")]
    public void ExportRetainsInstalledMutationRollsBesideCargo(string id)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var fit = Parse(CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json")).Eft).Fit!
            with { Cargo = [new FitCargo(Type("Hobgoblin II"), 2)] };
        var roundTrip = Parse(Eft.Export(Shared.Data, fit));
        Assert.Empty(roundTrip.Errors);
        Assert.Equal(fit.Cargo, roundTrip.Fit!.Cargo);
        var first = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        var second = FitCompiler.Compile(Shared.Data, roundTrip.Fit).Evaluate();
        Assert.Equal(first.Stats, second.Stats);
        foreach (var (path, values) in first.Items) Assert.Equal(values, second.Items[path]);
    }
}
