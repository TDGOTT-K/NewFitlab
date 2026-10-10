namespace NEngine.Scripting;

/// <summary>A V8 selection spike exists; the game script API and production sandbox are not available.</summary>
public static class Capabilities
{
    public static bool ExecutionAvailable => false;
}
