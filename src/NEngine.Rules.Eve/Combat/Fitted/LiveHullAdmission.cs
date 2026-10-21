using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal static class LiveHullAdmission
{
    internal static LiveSourceSlots Build(CompiledFit fit)
    {
        int[] attributes = [263, 265, 9, 479, 482, 55, 271, 272, 273, 274, 267, 268, 269, 270,
            113, 111, 109, 110, 2045, 2253, 208, 209, 210, 211, 2112];
        var slots = new int[attributes.Length];
        for (var i = 0; i < slots.Length; i++) slots[i] = fit.Slots[new(1, attributes[i])];
        return new(attributes, slots);
    }
}
