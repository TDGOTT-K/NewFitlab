namespace NEngine.Admission.NativeFitting;

internal static class EveLocalSensorBoostExpansion
{
    internal static IReadOnlyList<(int Source, int Target)> Mappings { get; } = Array.AsReadOnly(new[]
    {
        (566, 564), (309, 76), (1027, 211), (1029, 210), (1030, 208), (1028, 209)
    });

    internal static List<EveDeclarativeEdge> Edges(EveFitInstance module)
        => Mappings.Select((mapping, index) => new EveDeclarativeEdge(
            $"{module.Id}.2670.{index}.{module.ShipId}", module.Id, mapping.Source,
            module.ShipId, mapping.Target, 6, true, 2670, "default")).ToList();
}
