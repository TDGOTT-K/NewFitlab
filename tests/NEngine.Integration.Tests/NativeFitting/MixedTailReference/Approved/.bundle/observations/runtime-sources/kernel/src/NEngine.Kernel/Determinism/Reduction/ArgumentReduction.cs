namespace NEngine.Kernel.Determinism.Reduction;

// fdlibm e_rem_pio2.c, @(#)e_rem_pio2.c 1.4 95/01/18, adapted to an internal binary64 interface.
// Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
// Developed at SunSoft, a Sun Microsystems, Inc. business.
// Permission to use, copy, modify, and distribute this software is freely granted,
// provided that this notice is preserved.
internal static partial class ArgumentReduction
{
    /// <summary>
    /// Returns fdlibm's signed multiple of pi/2 (modulo 8 for large inputs).
    /// The reduced angle is high + low; use the return value &amp; 3 for the quadrant.
    /// Every binary64 input is supported, including signed zero, infinity and NaN.
    /// </summary>
    internal static int Reduce(double x, out double high, out double low)
    {
        var hx = DetMath.High(x);
        var ix = hx & 0x7fffffff;
        if (ix <= 0x3fe921fb)
        {
            high = x;
            low = 0.0;
            return 0;
        }

        if (ix < 0x4002d97c)
        {
            if (hx > 0)
            {
                var z = x - Pio2_1;
                if (ix != 0x3ff921fb)
                {
                    high = z - Pio2_1Tail;
                    low = (z - high) - Pio2_1Tail;
                }
                else
                {
                    z -= Pio2_2;
                    high = z - Pio2_2Tail;
                    low = (z - high) - Pio2_2Tail;
                }
                return 1;
            }
            else
            {
                var z = x + Pio2_1;
                if (ix != 0x3ff921fb)
                {
                    high = z + Pio2_1Tail;
                    low = (z - high) + Pio2_1Tail;
                }
                else
                {
                    z += Pio2_2;
                    high = z + Pio2_2Tail;
                    low = (z - high) + Pio2_2Tail;
                }
                return -1;
            }
        }

        if (ix <= 0x413921fb)
            return ReduceMedium(x, hx, ix, out high, out low);

        if (ix >= 0x7ff00000)
        {
            high = x - x;
            low = high;
            return 0;
        }

        // Split |x| into at most three 24-bit limbs without rounding away its low bits.
        var e0 = (ix >> 20) - 1046;
        var scaled = DetMath.FromWords(ix - (e0 << 20), DetMath.Low(x));
        Span<double> limbs = stackalloc double[3];
        for (var i = 0; i < 2; i++)
        {
            limbs[i] = (int)scaled;
            scaled = (scaled - limbs[i]) * Two24;
        }
        limbs[2] = scaled;
        var count = 3;
        while (limbs[count - 1] == 0.0) count--;
        var n = ReduceLarge(limbs, e0, count, out high, out low);
        if (hx < 0)
        {
            high = -high;
            low = -low;
            return -n;
        }
        return n;
    }

    private static int ReduceMedium(double x, int hx, int ix, out double high, out double low)
    {
        var t = DetMath.Abs(x);
        var n = (int)(t * InvPio2 + 0.5);
        double fn = n;
        var r = t - fn * Pio2_1;
        var w = fn * Pio2_1Tail;
        high = r - w;
        if (n >= 32 || ix == Npio2HighWords[n - 1])
        {
            var j = ix >> 20;
            var cancellation = j - ((DetMath.High(high) >> 20) & 0x7ff);
            if (cancellation > 16)
            {
                t = r;
                w = fn * Pio2_2;
                r = t - w;
                w = fn * Pio2_2Tail - ((t - r) - w);
                high = r - w;
                cancellation = j - ((DetMath.High(high) >> 20) & 0x7ff);
                if (cancellation > 49)
                {
                    t = r;
                    w = fn * Pio2_3;
                    r = t - w;
                    w = fn * Pio2_3Tail - ((t - r) - w);
                    high = r - w;
                }
            }
        }
        low = (r - high) - w;
        if (hx < 0)
        {
            high = -high;
            low = -low;
            return -n;
        }
        return n;
    }
}
