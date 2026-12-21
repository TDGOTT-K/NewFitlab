using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class WeaponOutputKindTests
{
    [Theory]
    [InlineData("Rifter", "200mm AutoCannon II,EMP S", WeaponOutputKind.Turret)]
    [InlineData("Rifter", "125mm Railgun I,Antimatter Charge S", WeaponOutputKind.Turret)]
    [InlineData("Rifter", "Gatling Pulse Laser I,Multifrequency S", WeaponOutputKind.Turret)]
    [InlineData("Rifter", "200mm AutoCannon II", WeaponOutputKind.Turret)]
    [InlineData("Rifter", "Light Missile Launcher I,Scourge Light Missile", WeaponOutputKind.Missile)]
    [InlineData("Rifter", "Rocket Launcher I,Scourge Rocket", WeaponOutputKind.Missile)]
    [InlineData("Rifter", "Light Missile Launcher I", WeaponOutputKind.None)]
    [InlineData("Rifter", "Light Missile Launcher I,EMP S", WeaponOutputKind.None)]
    [InlineData("Rifter", "Miner II", WeaponOutputKind.None)]
    [InlineData("Rifter", "Modulated Deep Core Miner II,Veldspar Mining Crystal II", WeaponOutputKind.None)]
    [InlineData("Damavik", "Light Entropic Disintegrator I,Baryon Exotic Plasma S", WeaponOutputKind.None)]
    [InlineData("Skybreaker", "Small Vorton Projector I,GalvaSurge Condenser Pack S", WeaponOutputKind.None)]
    [InlineData("Rifter", "Small EMP Smartbomb I", WeaponOutputKind.None)]
    [InlineData("Manticore", "Bomb Launcher I,Scorch Bomb", WeaponOutputKind.None)]
    [InlineData("Corax", "Defender Launcher I,Defender Missile I", WeaponOutputKind.None)]
    public void CompiledKindsRespectAttackDataChargeAdmissionAndState(string hull, string weapon,
        WeaponOutputKind expected)
    {
        var parsed = Eft.Parse(Shared.Data, $"[{hull}, output]\n{weapon}", SkillProfile.AllFive);
        Assert.Empty(parsed.Errors);
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            var fit = parsed.Fit! with { Modules = [parsed.Fit!.Modules[0] with { State = state }] };
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            if (!FitModuleStates.Accepts(Shared.Data, Shared.Data.Type(fit.Modules[0].TypeId), state))
            {
                Assert.Contains(compiled.Issues, i => i.Code == "MODULE_STATE_UNSUPPORTED");
                Assert.DoesNotContain(compiled.Items, i => i.Kind is ItemKind.Module or ItemKind.Charge);
                Assert.Equal(0, compiled.Evaluate().Stats["dps.total"]);
                continue;
            }
            var module = Assert.Single(compiled.Items, i => i.Kind == ItemKind.Module);
            Assert.Equal(expected, module.OutputKind);
            var result = compiled.Evaluate();
            Assert.Equal(expected != WeaponOutputKind.None && module.Other >= 0 && state >= ModuleState.Active,
                result.Stats["dps.total"] > 0);
            var regrouped = new CompiledFit(compiled.Data,
                compiled.Items.Select(i => i with { GroupId = -1 }).ToArray(), compiled.Edges,
                (Dictionary<ItemAttribute, int>)compiled.Slots, compiled.Program, compiled.Issues, compiled.Layout);
            Assert.Equal(result.Stats, regrouped.Evaluate().Stats);
        }
    }
}
