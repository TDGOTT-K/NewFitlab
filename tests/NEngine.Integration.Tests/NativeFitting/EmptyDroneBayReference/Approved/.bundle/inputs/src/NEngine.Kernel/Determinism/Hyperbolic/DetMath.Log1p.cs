namespace NEngine.Kernel.Determinism;

// Netlib s_log1p.c 1.3 95/01/18, https://www.netlib.org/fdlibm/s_log1p.c
// SHA-256: f72f255a022fad06c3fe222ad90f961ac5624958373a4fbdae9df3f344135373
/*
 * ====================================================
 * Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
 *
 * Developed at SunSoft, a Sun Microsystems, Inc. business.
 * Permission to use, copy, modify, and distribute this
 * software is freely granted, provided that this notice
 * is preserved.
 * ====================================================
 */
public static partial class DetMath
{
    private const double Log1pLn2Hi = 6.93147180369123816490e-01; // 3fe62e42 fee00000
    private const double Log1pLn2Lo = 1.90821492927058770002e-10; // 3dea39ef 35793c76
    private const double Log1pTwo54 = 1.80143985094819840000e+16; // 43500000 00000000
    private const double Log1pLp1 = 6.666666666666735130e-01; // 3fe55555 55555593
    private const double Log1pLp2 = 3.999999999940941908e-01; // 3fd99999 9997fa04
    private const double Log1pLp3 = 2.857142874366239149e-01; // 3fd24924 94229359
    private const double Log1pLp4 = 2.222219843214978396e-01; // 3fcc71c5 1d8e78af
    private const double Log1pLp5 = 1.818357216161805012e-01; // 3fc74664 96cb03de
    private const double Log1pLp6 = 1.531383769920937332e-01; // 3fc39a09 d078c69f
    private const double Log1pLp7 = 1.479819860511658591e-01; // 3fc2f112 df3e5244

    /// <summary>Compensated log(1+x), used by Asinh without rounding away small inputs.</summary>
    internal static double Log1p(double x)
    {
        const double zero = 0.0;
        var hx = High(x);
        var ax = hx & 0x7fffffff;
        var k = 1;
        // C# definite assignment; fdlibm assigns each value before its applicable branch reads it.
        double f = 0.0, c = 0.0;
        var hu = 0;
        if (hx < 0x3fda827a)
        {
            if (ax >= 0x3ff00000)
            {
                if (x == -1.0) return -Log1pTwo54 / zero;
                return (x - x) / (x - x);
            }
            if (ax < 0x3e200000)
            {
                if (Log1pTwo54 + x > zero && ax < 0x3c900000) return x;
                return x - x * x * 0.5;
            }
            if (hx > 0 || hx <= unchecked((int)0xbfd2bec3))
            {
                k = 0;
                f = x;
                hu = 1;
            }
        }
        if (hx >= 0x7ff00000) return x + x;
        if (k != 0)
        {
            double u;
            if (hx < 0x43400000)
            {
                u = 1.0 + x;
                hu = High(u);
                k = (hu >> 20) - 1023;
                c = k > 0 ? 1.0 - (u - x) : x - (u - 1.0);
                c /= u;
            }
            else
            {
                u = x;
                hu = High(u);
                k = (hu >> 20) - 1023;
                c = 0.0;
            }
            hu &= 0x000fffff;
            if (hu < 0x6a09e)
            {
                u = WithHigh(u, hu | 0x3ff00000);
            }
            else
            {
                k += 1;
                u = WithHigh(u, hu | 0x3fe00000);
                hu = (0x00100000 - hu) >> 2;
            }
            f = u - 1.0;
        }

        var hfsq = 0.5 * f * f;
        double r;
        if (hu == 0)
        {
            if (f == zero)
            {
                if (k == 0) return zero;
                c += k * Log1pLn2Lo;
                return k * Log1pLn2Hi + c;
            }
            r = hfsq * (1.0 - 0.66666666666666666 * f);
            if (k == 0) return f - r;
            return k * Log1pLn2Hi - ((r - (k * Log1pLn2Lo + c)) - f);
        }

        var s = f / (2.0 + f);
        var z = s * s;
        r = z * (Log1pLp1 + z * (Log1pLp2 + z * (Log1pLp3 + z * (Log1pLp4 +
            z * (Log1pLp5 + z * (Log1pLp6 + z * Log1pLp7))))));
        if (k == 0) return f - (hfsq - s * (hfsq + r));
        return k * Log1pLn2Hi - ((hfsq - (s * (hfsq + r) + (k * Log1pLn2Lo + c))) - f);
    }
}
