using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;

internal static class FinalWeaponCases
{
    internal static readonly WeaponCase[] All =
    [
        new("rifter-original"), new("caracal-original", Caracal: true),
        new("caracal-skill-damage-negative", Caracal: true, Type: 3324, Attribute: 292, Value: -100),
        new("rifter-tracking-zero", Type: 484, Attribute: 160),
        new("caracal-explosion-radius-zero", Caracal: true, Type: 209, Attribute: 654),
    ];
}
