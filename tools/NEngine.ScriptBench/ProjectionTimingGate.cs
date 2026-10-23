// The finite comparison must gate every recorded Step, including warmup and recharge ticks.
internal static class ProjectionTimingGate
{
    internal static bool Passes(double wallMs, double scriptMs) =>
        wallMs <= ScenarioTickDiagnostics.TickGateMs && scriptMs <= ScenarioTickDiagnostics.ScriptGateMs;
}
