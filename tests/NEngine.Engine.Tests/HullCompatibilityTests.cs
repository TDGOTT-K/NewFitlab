using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class HullCompatibilityTests
{
    [Theory]
    [InlineData("Hulk", "Strip Miner I")]
    [InlineData("Procurer", "Strip Miner I")]
    [InlineData("Helios", "Covert Ops Cloaking Device II")]
    [InlineData("Prospect", "Covert Ops Cloaking Device II")]
    [InlineData("Virtuoso", "Covert Ops Cloaking Device II")]
    [InlineData("Odysseus", "Covert Ops Cloaking Device II")]
    [InlineData("Loki", "Loki Offensive - Projectile Scoping Array")]
    [InlineData("Rifter", "Festival Launcher")]
    public void AdmitsExplicitGroupOrTypeAlternativesAndUnrestrictedModules(string hull, string module)
    {
        var compiled = Compile($"[{hull}, test]\n{module}/offline");
        Assert.DoesNotContain(compiled.Issues, i => i.Severity == IssueSeverity.Error);
        Assert.Contains(compiled.Items, i => i.Kind == ItemKind.Module && i.State == ModuleState.Offline);
    }

    [Theory]
    [InlineData("Rifter", "Covert Ops Cloaking Device II", "Covert Cynosural Field Generator I")]
    [InlineData("Rifter", "Bastion Module I", "Strip Miner I")]
    [InlineData("Rifter", "Bastion Module I", "Light Entropic Disintegrator I,Meson Exotic Plasma S")]
    [InlineData("Rifter", "Light Entropic Disintegrator I,Meson Exotic Plasma S", "Bastion Module I")]
    public void RejectsEachPathOfflineOrActiveAndExcludesChargesAndAllContributions(string hull,
        string first, string second)
    {
        var fit = Eft.Parse(Shared.Data, $"[{hull}, test]\n{first}/offline\n{second}\n"
            + "200mm AutoCannon II,EMP S", SkillProfile.AllFive);
        Assert.Empty(fit.Errors);
        var input = fit.Fit! with { Modules = fit.Fit!.Modules.Select(m => m.Index == 0 ? m
            : m with { State = ModuleState.Active }).ToArray() };
        var actual = FitCompiler.Compile(Shared.Data, input);
        var errors = actual.Issues.Where(i => i.Code == "HULL_RESTRICTION").ToArray();
        Assert.Equal(input.Modules.Take(2).Select(FitInput.Path), errors.Select(i => i.Path));
        Assert.All(errors, i => Assert.Equal(IssueSeverity.Error, i.Severity));
        Assert.Equal(actual.Issues, FitCompiler.Compile(Shared.Data, input).Issues);
        Same(FitCompiler.Compile(Shared.Data, input with { Modules = input.Modules.Skip(2).ToArray() }), actual);
    }

    [Theory]
    [InlineData("", "SLOT_OVERFLOW")]
    [InlineData("\nLoki Offensive - Support Processor/offline", "LAUNCHER_OVERFLOW")]
    public void IncompatibleSubsystemCannotSupplySlotsOrHardpointsEvenWhenItFollowsWeapons(string valid,
        string code)
    {
        var fit = Eft.Parse(Shared.Data, "[Loki, test]\nLight Missile Launcher I,Inferno Light Missile\n"
            + "Tengu Offensive - Accelerated Ejection Bay/offline" + valid, SkillProfile.AllFive).Fit!;
        var actual = FitCompiler.Compile(Shared.Data, fit);
        Assert.Contains(actual.Issues, i => i.Code == "HULL_RESTRICTION" && i.Path == "sub:0");
        Assert.Contains(actual.Issues, i => i.Code == code && i.Path == "high:0");
        Same(FitCompiler.Compile(Shared.Data, fit with { Modules = fit.Modules.Skip(2).ToArray() }), actual);
    }

    private static CompiledFit Compile(string eft) =>
        FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, eft, SkillProfile.AllFive).Fit!);
    private static void Same(CompiledFit expected, CompiledFit actual)
    {
        Assert.Equal(expected.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)),
            actual.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)));
        Assert.Equal(expected.Slots, actual.Slots);
        Assert.Equal(expected.Edges, actual.Edges);
        var baseline = expected.Evaluate();
        var result = actual.Evaluate();
        foreach (var (path, attributes) in baseline.Items) Assert.Equal(attributes, result.Items[path]);
        Assert.Equal(baseline.Stats, result.Stats);
    }
}
