using NEngine.Data;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>6063's active self projection; target capture and cycle lifecycle are separate runtime work.</summary>
internal static class EntosisLink
{
    internal const int EffectId = 6063;

    // Sensor mappings agree in pinned Pyfa and frozen legacy (ARCHITECTURE12.1(2)).
    // Impedance is the explicit owner ruling #549 / 6172070366, not either reference's answer.
    internal static void Apply(StaticData data, EdgeSink sink)
    {
        sink.Add(FitItems.Hull, 211, ModifierOperation.PostPercent, 1027, penalized: true);
        sink.Add(FitItems.Hull, 209, ModifierOperation.PostPercent, 1028, penalized: true);
        sink.Add(FitItems.Hull, 210, ModifierOperation.PostPercent, 1029, penalized: true);
        sink.Add(FitItems.Hull, 208, ModifierOperation.PostPercent, 1030, penalized: true);
        // Consume the final module value: independent generic6104 assigns capital hull2754 to it.
        // No permission flag write: 854 remains unchanged; both repairs and energy use receiver2116.
        sink.Add(FitItems.Hull, 2116, ModifierOperation.PostMultiply, 2754, penalized: false);
    }

    internal const string CoverageReason =
        "SDE3503375 entosisLink has no modifierInfo or expressions; Target binds6/73/54; "
        + "seven category7/group1313 default6063 bearers retain all six published references "
        + "34593/34595/40307/40308/40309/40310; unpublished QA34826 is audit-only; "
        + "admitted active self projection applies stacking-penalized sensor percentages "
        + "1027/1028/1029/1030 to hull211/209/210/208, agreed by unchanged Pyfa075d5c45 "
        + "Effect6063 and frozen legacy53ac7539 EveStaticEntosis under ARCHITECTURE12.1(2); "
        + "owner ruling #549 / 6172070366 authorizes hull2116 *= final module2754 without854 write; "
        + "independent generic6104 transfers capital2754=0.00001, subcapital default1 is unchanged; "
        + "offline/online has no6063 self edges and unsupported overload is still rejected; "
        + "genuine unchanged Pyfa captures compare subcapital "
        + "sensors only within full native fitting outputs, not reference-certified impedance; "
        + "neither reference implements impedance: owner-ruling regressions cover capitals/subcapitals "
        + "without altering any existing comparison, reference or gate; full static6063 coverage only; "
        + "follow-up #613 supports current2116 at delivery for bounded remote shield/armor modules "
        + "and capacitor transmission; remote hull repair and repair drones remain unsupported; "
        + "this is not an Entosis action: live scenario activation is rejected; the compiled receiver "
        + "experiment excludes target capture, warmup, payment/fuel and cycle lifecycle; movement/warp/"
        + "cloak/dock restrictions remain unimplemented runtime behavior";
}
