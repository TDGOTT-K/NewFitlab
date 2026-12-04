using NEngine.Rules.Eve.Combat;

namespace NEngine.Host.CombatReplay;

/// <summary>Explicit arena topology. Motion changes membership; no distance/sensor radius is inferred.</summary>
internal sealed class ScenarioGrids(IReadOnlyList<ScenarioGrid>? grids)
{
    internal static void Validate(IReadOnlyList<ScenarioGrid>? grids)
    {
        if (grids is null) return; // The original arena is a single shared grid.
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < grids.Count; i++)
        {
            var g = grids[i];
            if (g is null)
                throw new ScenarioFault("INVALID_INPUT", "grids/" + i);
            if (string.IsNullOrEmpty(g.Id) || !ids.Add(g.Id) || !Finite(g.Min) || !Finite(g.Max)
                || g.Min.X >= g.Max.X || g.Min.Y >= g.Max.Y || g.Min.Z >= g.Max.Z)
                throw new ScenarioFault("INVALID_INPUT", "grids/" + i);
            for (var j = 0; j < i; j++)
            {
                var other = grids[j];
                if (g.Min.X < other.Max.X && other.Min.X < g.Max.X
                    && g.Min.Y < other.Max.Y && other.Min.Y < g.Max.Y
                    && g.Min.Z < other.Max.Z && other.Min.Z < g.Max.Z)
                    throw new ScenarioFault("INVALID_INPUT", "grids/" + i, "Grids must not overlap");
            }
        }
    }

    internal int? At(Vec3 position)
    {
        if (grids is null) return 0;
        for (var i = 0; i < grids.Count; i++)
        {
            var g = grids[i];
            if (position.X >= g.Min.X && position.X < g.Max.X
                && position.Y >= g.Min.Y && position.Y < g.Max.Y
                && position.Z >= g.Min.Z && position.Z < g.Max.Z) return i;
        }
        return null;
    }

    private static bool Finite(Vec3 p) => double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z);
}
