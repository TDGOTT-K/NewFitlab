using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

internal static class MixedTailShape
{
    internal static void WeaponOrder(JsonObject result, string[] expected)
    {
        foreach (var analysis in new[] { result["Analysis"], result["Compile"]?["Analysis"] })
            if (analysis is not null)
                Assert.Equal(expected, analysis["Weapons"]!.AsObject().Select(p => p.Key));
    }

    internal static void Verify(MixedTailCase c, JsonObject result)
    {
        Assert.False(result["NoPlan"]!.GetValue<bool>());
        Assert.True(result["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(result["PublicCompileExecuted"]!.GetValue<bool>());
        Assert.Null(result["ProjectionFailure"]);
        var code = c.Id switch
        {
            "first-flight-later-final" => "EVE_MISSILE_FLIGHT",
            "first-reload-later-final" => "EVE_RELOAD_VOLUME",
            _ => null,
        };
        if (code is not null)
        {
            Assert.Null(result["Analysis"]); Assert.Null(result["Compile"]);
            foreach (var name in new[] { "AnalyzeFailure", "CompileFailure" })
            {
                Assert.Equal(new[] { "Code", "Message", "Details", "Issues" },
                    result[name]!.AsObject().Select(p => p.Key));
                Assert.Equal(code, result[name]!["Code"]!.GetValue<string>());
                Assert.Equal(c.Flight.HasValue ? "Positive flight speed, lifetime and HP required."
                    : "Explicit finite positive magazine and charge volumes required.",
                    result[name]!["Message"]!.GetValue<string>());
                Assert.Null(result[name]!["Details"]); Assert.Null(result[name]!["Issues"]);
            }
            foreach (var pair in result["SelectedSourceInventory"]!.AsArray())
                foreach (var side in new[] { "Module", "Charge" })
                    Assert.All(pair![side]!["Attributes"]!.AsArray(), a => Assert.Null(a!["FinalAnalysisTrace"]));
            return;
        }
        Assert.Null(result["AnalyzeFailure"]); Assert.Null(result["CompileFailure"]);
        Assert.Equal(80, result["Analysis"]!.AsObject().Count);
        Assert.Equal(new[] { "Source", "GraphHash", "FitHash", "Analysis", "ExportGraph", "EvaluateBase" },
            result["Compile"]!.AsObject().Select(p => p.Key));
        foreach (var analysis in new[] { result["Analysis"]!, result["Compile"]!["Analysis"]! })
        {
            Assert.Equal(80, analysis.AsObject().Count);
            Assert.Empty(analysis["Errors"]!.AsArray()); Assert.Empty(analysis["Warnings"]!.AsArray());
        }
        var order = c.MissileFirst ? new[] { "a.missile.3", "z.gun.20" }
            : new[] { "z.gun.20", "a.missile.3" };
        WeaponOrder(result, order);
        var weapons = result["Analysis"]!["Weapons"]!.AsObject();
        var gun = weapons["z.gun.20"]!;
        var missile = weapons["a.missile.3"]!;
        Assert.Equal(40, missile["Reload"]!["MagazineCharges"]!.GetValue<int>());
        Assert.Null(missile["ReloadUnsupportedReason"]);
        if (c.Id == "final56-skip-raw1")
        {
            Assert.Null(gun["Reload"]);
            Assert.Equal("ONE_CHARGE_PER_ACTIVATION_REQUIRED", gun["ReloadUnsupportedReason"]!.GetValue<string>());
        }
        else
        {
            Assert.Equal(8, gun["Reload"]!.AsObject().Count);
            Assert.Equal(200, gun["Reload"]!["MagazineCharges"]!.GetValue<int>());
            Assert.Equal("4024000000000000", gun["Reload"]!["ReloadSeconds"]!.GetValue<string>());
            Assert.Null(gun["ReloadUnsupportedReason"]);
        }
        if (!c.Target56) return;
        var trace = result["Analysis"]!["Attributes"]!["module.z.gun.20/56"]!;
        Assert.Equal(c.Raw56.HasValue ? "4000000000000000" : "3ff0000000000000",
            trace["BaseValue"]!.GetValue<string>());
        Assert.Equal(c.Raw56.HasValue ? "3ff0000000000000" : "3feccccccccccccd",
            trace["Value"]!.GetValue<string>());
        Assert.Equal("typeDogma:484:56", trace["Origin"]!.GetValue<string>());
        var step = Assert.Single(trace["Steps"]!.AsArray(), s => s!["ModifierId"]!.GetValue<string>()
            == "skill.3300.414.0.module.z.gun.20")!;
        Assert.Equal("skill.3300", step["SourceId"]!.GetValue<string>());
        Assert.Equal(6, step["Operation"]!.GetValue<int>());
        Assert.Equal("3ff0000000000000", step["Penalty"]!.GetValue<string>());
        Assert.Contains("skill.3300/441", trace["Dependencies"]!.AsArray().Select(n => n!.GetValue<string>()));
        var skill = result["Analysis"]!["Attributes"]!["skill.3300/441"]!;
        Assert.Equal(c.Raw56.HasValue ? "c049000000000000" : "c024000000000000",
            skill["Value"]!.GetValue<string>());
        var coverage = Assert.Single(result["Analysis"]!["Coverage"]!.AsArray(), e =>
            e!["SourceId"]!.GetValue<string>() == "skill.3300" && e["EffectId"]!.GetValue<int>() == 414)!;
        Assert.Equal("applied_static", coverage["Status"]!.GetValue<string>());
        Assert.Equal(1, coverage["MatchedTargets"]!.GetValue<int>()); Assert.Null(coverage["Reason"]);
        if (c.Raw56.HasValue)
            Assert.Equal("402320c6318c6318", gun["Reload"]!["ColdSustainedDps"]!.GetValue<string>());
    }
}
