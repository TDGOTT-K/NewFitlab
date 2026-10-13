using Microsoft.ClearScript;

namespace NEngine.Scripting;

/// <summary>Compile CommonJS module bodies without running player source or resolving exports.</summary>
internal static class ScriptBundle
{
    internal static bool IsValid(string bundleJson)
    {
        using var validator = new ScriptOwner("", new());
        try
        {
            validator.Prepare($"for (const source of Object.values({bundleJson})) "
                + "new Function('module','exports','require',source);");
            return true;
        }
        catch (ScriptEngineException) { return false; }
    }
}
