using System.Globalization;

namespace NEngine.Core;

/// <summary>Injective encoding of opaque team and command IDs, including separators and Unicode.</summary>
public static class CommandIdentity
{
    public static string Key(string team,string commandId)=>team.Length.ToString(CultureInfo.InvariantCulture)+":"+team+commandId;
}
