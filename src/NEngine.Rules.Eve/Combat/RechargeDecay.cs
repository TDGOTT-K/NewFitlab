using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Deterministic decay for analytic recharge, without changing the shared DetMath contract.</summary>
internal static class RechargeDecay
{
    internal static double Exp(double x)
    {
        if (!(x >= -0.125 && x <= 0)) return DetMath.Exp(x);

        // Small recharge intervals are repeatedly fed back through near-empty payments. A one-ulp
        // decay error can then grow beyond the native comparison tolerance (#727). Evaluate exp on
        // [-1/8, 0] with error-free sums/products and a two-double Taylor recurrence; round the decay
        // once, before the unchanged double recharge formula. The degree-16 remainder is < 2e-30
        // throughout this interval. Larger intervals retain fdlibm; no platform transcendental or FMA.
        double hi = 1, lo = 0, termHi = 1, termLo = 0;
        for (var n = 1; n <= 16; n++)
        {
            var product = Product(termHi, x);
            var term = Sum(product.Hi, product.Lo + termLo * x);
            var quotient = term.Hi / n;
            var back = Product(quotient, n);
            var remainder = ((term.Hi - back.Hi) - back.Lo) + term.Lo;
            term = Sum(quotient, remainder / n);
            termHi = term.Hi;
            termLo = term.Lo;
            var total = Sum(hi, termHi);
            var result = Sum(total.Hi, (total.Lo + lo) + termLo);
            hi = result.Hi;
            lo = result.Lo;
        }
        return hi + lo;
    }

    // Knuth TwoSum: the exact sum is Hi + Lo, without requiring |a| >= |b|.
    private static (double Hi, double Lo) Sum(double a, double b)
    {
        var hi = a + b;
        var v = hi - a;
        return (hi, (a - (hi - v)) + (b - v));
    }

    // Dekker's binary64 split (2^27 + 1); operands in this recurrence have magnitude <= 16,
    // so splitting cannot overflow. Keep explicit operations: implicit or explicit FMA is not used.
    private static (double Hi, double Lo) Product(double a, double b)
    {
        const double split = 134217729;
        var sa = split * a;
        var ah = sa - (sa - a);
        var al = a - ah;
        var sb = split * b;
        var bh = sb - (sb - b);
        var bl = b - bh;
        var hi = a * b;
        return (hi, ((ah * bh - hi) + ah * bl + al * bh) + al * bl);
    }
}
