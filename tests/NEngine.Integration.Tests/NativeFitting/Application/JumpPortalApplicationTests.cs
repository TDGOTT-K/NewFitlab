using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public sealed class JumpPortalApplicationTests
{
    [Theory]
    [InlineData(2152, 590, "valid")]
    [InlineData(2152, 4184, "valid")]
    [InlineData(3674, 4127, "valid")]
    [InlineData(2152, 20, "valid")]
    [InlineData(2152, 590, "name")]
    [InlineData(2152, 590, "flag")]
    [InlineData(2152, 590, "extraModifierField")]
    [InlineData(2152, 590, "unit")]
    [InlineData(2152, 590, "duration")]
    [InlineData(2152, 590, "anotherActivation")]
    public void NonDefaultExceptionRequiresTheExactFrozenSignature(int id, int group, string mutation)
    {
        var modifiers = new[]
        {
            EffectFixture.Modifier("shipID", "ItemModifier", 2, 852, 104),
            EffectFixture.Modifier("shipID", "ItemModifier", 6, 20, 37),
        };
        if (mutation == "extraModifierField") modifiers[0]["extra"] = 1;
        var files = ApplicationFixture.Files(id, 1, modifiers, false);
        ApplicationFixture.Group(files, 20, group, 7);
        var types = ApplicationFixture.Rows(files, "types");
        types.Add(InstanceFixture.Type(24562, 100)); InstanceFixture.Rows(files, "types", types.ToArray());
        var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
        foreach (var (attribute, unit) in new (int, int?)[] { (6, 114), (1002, 101), (20, 124), (852, null),
            (104, null) })
            attributes.Add(InstanceFixture.Attribute(attribute, mutation == "unit" && attribute == 6 ? null : unit));
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        foreach (var unit in new[] { 114, 101, 124 })
            units.Add(new JsonObject { ["_key"] = unit, ["name"] = "unit" + unit });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        var module = dogma.Single(d => d["_key"]!.GetValue<int>() == 20);
        module["dogmaAttributes"] = InstanceFixture.Dogma(20, (182, 24562), (277, 1),
            (6, 10), (1002, mutation == "duration" ? 0 : 100), (20, 5), (852, 10))["dogmaAttributes"]!.DeepClone();
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        var effect = effects.Single(e => e["_key"]!.GetValue<int>() == id);
        effect["name"] = mutation == "name" ? "unknown"
            : id == 2152 ? "jumpPortalGeneration" : "jumpPortalGenerationBO";
        effect["guid"] = id == 2152 ? "effects.JumpPortal" : "effects.JumpPortalBO";
        effect["dischargeAttributeID"] = 6; effect["durationAttributeID"] = 1002;
        foreach (var flag in new[] { "disallowAutoRepeat", "electronicChance", "isAssistance", "isOffensive",
            "isWarpSafe", "propulsionChance", "rangeChance" }) effect[flag] = false;
        if (mutation == "flag") effect["isWarpSafe"] = true;
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        if (mutation == "anotherActivation")
        {
            ApplicationFixture.AddEffect(files, 9002, 1, EffectFixture.Modifier());
            ApplicationFixture.SetEffects(files, 20, (id, false), (9002, false));
        }
        using var fixture = new EffectFixture(files, ApplicationFixture.Request(active: true));
        var type = typeof(DogmaGraph).Assembly.GetType("NEngine.Core.Dogma.EveStaticJumpPortal", true)!;
        var method = type.GetMethod("ReviewedEffect", BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic)!;
        var expected = (int?)method.Invoke(null, [fixture.Store, 20, group]);
        Assert.Equal(mutation == "valid" && group != 20 ? id : (int?)null, expected);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        StateAssertions.Discovery(NEngine.Core.Data.EveModuleConfigurations.Describe(fixture.Store, 20, group),
            true, false, result.StateDiagnostics);
        StateAssertions.Origins(fixture.Plan, result.StateDiagnostics);
        Assert.Equal(expected.HasValue, result.Succeeded);
        Assert.Equal(expected.HasValue ? EveOrdinaryEffectState.AppliedStatic : EveOrdinaryEffectState.InactiveState,
            result.Coverage[0].State);
        if (expected.HasValue)
        {
            Assert.Null(result.Error); Assert.Empty(result.StateDiagnostics);
            MechanismApplicationTests.Compare(fixture, Assert.Single(ApplicationFixture.Declarations(result.Plan!)));
        }
        else
        {
            Assert.Null(result.Plan); Assert.Equal(EveOrdinaryEffectFailure.State, result.Error!.Category);
            Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", Assert.Single(result.StateDiagnostics).Code);
            Assert.Equal(result.StateDiagnostics[0].Code, result.Error.Code); Assert.Null(result.Error.CoverageIndex);
            Assert.All(result.Coverage.Where(c => c.EffectCategoryId == 1),
                c => Assert.Equal(EveOrdinaryEffectState.InactiveState, c.State));
        }
    }
}
