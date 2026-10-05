using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponReloadPreconditions;

public sealed class ReloadPreconditionPublicTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Real_admitted_pairs_match_both_public_frozen_entry_points(bool missile, bool missingCapacity)
    {
        var c = WeaponCases.All.Single(c => c.Id == (missile ? "caracal-original" : "rifter-original"));
        var files = WeaponCases.Files(c, new JsonArray());
        var type = missile ? 501 : 484;
        if (missingCapacity) ReloadPreconditionFixture.RemovePublicCapacity(files, type);
        using var f = new WeaponFixture(files, WeaponCases.Input(c));
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(f.Plan);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        Assert.True(app.Succeeded, app.Error?.ToString());
        var planning = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, charge);
        Assert.Null(planning.Error); var plan = planning.Plan!;
        Assert.NotEmpty(plan.WeaponPlan!.Pairs);
        var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(WeaponCases.Input(c)));
        var engine = new EveFitting(f.Store, useAnalysisCache: false);
        var analysis = engine.Analyze(request);
        var compiled = engine.Compile(request);
        foreach (var pair in plan.WeaponPlan.Pairs)
        {
            var result = EveOrdinaryWeaponReloadPreconditions.Classify(pair);
            var missing = !pair.Pair.Module.Attributes.ContainsKey(38);
            Assert.Equal(missingCapacity && pair.Pair.Module.TypeId == type, missing);
            Assert.Same(charge.CompletedPairs[pair.Pair.PairIndex], pair.CompletedPair);
            if (missing) Assert.DoesNotContain(pair.Pair.ModuleDogma!.Attributes, a => a.AttributeId == 38);
            WeaponReloadPreconditionTests.Check(result, pair, missing
                ? EveOrdinaryWeaponReloadPreconditionKind.ExplicitVolumeRequired
                : EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector,
                missing ? "EXPLICIT_VOLUME_REQUIRED" : null);
            var id = pair.Pair.Module.Id["module.".Length..];
            foreach (var old in new[] { analysis.Weapons[id], compiled.Analysis.Weapons[id] })
            {
                Assert.Equal(result.Reason, old.ReloadUnsupportedReason);
                if (missing) Assert.Null(old.Reload);
                else Assert.NotNull(old.Reload);
                Assert.Null(old.Crystal);
            }
        }
        // Success belongs to these public samples; RequiresSelector itself does not grant reload success.
        Assert.Equal(analysis.Weapons.Keys, compiled.Analysis.Weapons.Keys);
    }
}
