using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class RocketApplicationTests
{
    private static void AssertCompatibleDamage(MissileApplicationResponse old, MissileApplicationResponse latest)
    {
        var introduced = old.Source switch
        {
            { ModuleTypeId: 13320, ChargeTypeId: 1826, State: ModuleState.Active }
                => MissileApplication.AutoTargetingCruiseVersion,
            { ModuleTypeId: 1875, ChargeTypeId: 1810, State: ModuleState.Active }
                => MissileApplication.RapidAutoTargetingLightVersion,
            { ModuleTypeId: 33448, ChargeTypeId: 1818, State: ModuleState.Active }
                => MissileApplication.RapidAutoTargetingHeavyVersion,
            _ => null,
        };
        if (introduced is not null && Array.IndexOf(versions, old.SchemaVersion) < Array.IndexOf(versions, introduced))
        {
            Assert.Equal("unsupported", old.Status); Assert.Equal("unsupportedSourceFamily", old.Reason);
            Assert.Null(old.Values);
            Assert.Equal("available", latest.Status); Assert.Null(latest.Reason); Assert.NotNull(latest.Values);
            latest = latest with { Status = old.Status, Reason = old.Reason, Values = old.Values };
        }
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(old, FitEvalContract.Json),
            JsonSerializer.SerializeToNode(latest with { SchemaVersion = old.SchemaVersion, Scope = old.Scope },
                FitEvalContract.Json)));
    }
}
