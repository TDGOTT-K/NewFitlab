using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class TorpedoApplicationTests
{
    [Theory]
    [InlineData("Torpedo Launcher I,Scourge Torpedo", ModuleState.Online, "unavailable", "inactiveSource")]
    [InlineData("Torpedo Launcher I,Scourge Torpedo", ModuleState.Offline, "unavailable", "inactiveSource")]
    [InlineData("Torpedo Launcher I", ModuleState.Active, "unavailable", "unloadedSource")]
    [InlineData("Rapid Light Missile Launcher I,Scourge Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", 621)]
    [InlineData("Rapid Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily")]
    [InlineData("Bomb Launcher I,Concussion Bomb", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", 12032)]
    [InlineData("Cruise Missile Launcher I,Scourge Auto-Targeting Cruise Missile I", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily")]
    [InlineData("Light Missile Launcher II,Scourge Fury Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily")]
    [InlineData("XL Torpedo Launcher I,Scourge XL Torpedo", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", 19726)]
    [InlineData("XL Cruise Missile Launcher I,Scourge XL Cruise Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", 19726)]
    public void PhysicalAdmissionReachesNullUnavailableOrUnsupportedProducer(string weapon, ModuleState state,
        string status, string reason, int hullTypeId = 638)
        => new RocketApplicationTests().InactiveUnloadedAndExcludedFamiliesKeepNullValues(weapon, state,
            status, reason, MissileApplication.TorpedoVersion, hullTypeId);
}
