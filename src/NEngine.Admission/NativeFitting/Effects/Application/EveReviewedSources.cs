namespace NEngine.Admission.NativeFitting;

internal sealed record EveReviewedSource(int Type, int Group, int Category, int[] Effects);

internal static partial class EveOrdinarySignatures
{
    // Transcribed from the public dual admission over the sealed 31 source files; no runtime file reads.
    private static readonly EveReviewedSource[] Sources =
    [
        new(178, 83, 8, [596, 600, 1173]),
        new(209, 385, 8, [9]),
        new(484, 55, 7, [12, 16, 34, 42, 253, 254, 263, 3025]),
        new(501, 510, 7, [12, 16, 40, 101, 3001]),
        new(520, 59, 7, [11, 16, 89, 92]),
        new(587, 25, 6, [5779, 7248]),
        new(621, 26, 6, [1024, 2809, 5131]),
        new(3300, 255, 16, [132, 413, 414]),
        new(3302, 255, 16, [132, 152, 174]),
        new(3310, 255, 16, [132, 163, 582]),
        new(3315, 255, 16, [132, 152, 587, 588, 589, 7097]),
        new(3318, 1216, 16, [132, 211, 581, 672, 675, 677, 3519]),
        new(3319, 256, 16, [132, 163, 1763]),
        new(3321, 256, 16, [132, 152, 660, 661, 662, 668]),
        new(3324, 256, 16, [132, 152, 660, 661, 662, 668]),
        new(3327, 257, 16, [132, 232, 395]),
        new(3329, 257, 16, [132, 453, 762, 4601]),
        new(3330, 257, 16, [132, 460, 761, 4599]),
        new(3334, 257, 16, [132, 520, 927, 4357]),
        new(33092, 257, 16, [132, 5278, 5279, 11447, 12814]),
    ];
}

