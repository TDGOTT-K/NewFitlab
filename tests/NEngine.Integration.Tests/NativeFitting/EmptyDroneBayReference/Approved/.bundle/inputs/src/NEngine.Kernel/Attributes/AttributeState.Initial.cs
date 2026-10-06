using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Attributes;

public sealed partial class AttributeState
{
    private readonly bool[]? initialized;

    internal int InitializedSlotCount { get; private set; }

    // Owned only by the initial-query backend; never attached as a mutable runtime table row.
    internal static AttributeState CreateDeferredInitial(AttributeProgram program, AttributeReplayRecorder? recorder)
        => new(program, recorder, true);

    // The compiler/cursor supplies a trusted complete dependency closure, dependencies before consumers.
    // Physical initialization is not proof that a logical qualification root has succeeded.
    internal void InitializeInitialSlots(ReadOnlySpan<int> dependencyPostOrderSlots)
    {
        Invariant.Check(initialized is not null, "initialization requires deferred initial state");
        for (var i = 0; i < dependencyPostOrderSlots.Length; i++)
        {
            var slot = dependencyPostOrderSlots[i];
            if (initialized![slot]) continue;
            Recompute(slot);
            initialized[slot] = true;
            InitializedSlotCount++;
        }
    }

    internal bool IsInitialSlotInitialized(int slot) => initialized![slot];
}
