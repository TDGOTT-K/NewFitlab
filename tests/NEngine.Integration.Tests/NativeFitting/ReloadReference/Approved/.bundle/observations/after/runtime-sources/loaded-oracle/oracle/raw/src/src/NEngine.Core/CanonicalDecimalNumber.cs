using System.Globalization;

namespace NEngine.Core;

// Opt-in for numeric inputs whose decimal scale is not part of their identity.
// Keep the standard decimal JSON converter and its public number schema.
internal static class CanonicalDecimalNumber
{
    public static decimal Normalize(decimal value)=>decimal.Parse(value.ToString("G29",CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture);
}
