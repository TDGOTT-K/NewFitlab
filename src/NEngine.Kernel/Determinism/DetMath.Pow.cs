namespace NEngine.Kernel.Determinism;

// fdlibm 5.3 e_pow.c, ported line by line. Copyright (C) 1993-2004 by Sun Microsystems, Inc.
// Permission to use, copy, modify, and distribute this software is freely granted, provided that this
// notice is preserved.
public static partial class DetMath
{
    private static readonly double[] PowBp = [1.0, 1.5];
    private static readonly double[] PowDpH = [0.0, 5.84962487220764160156e-01];
    private static readonly double[] PowDpL = [0.0, 1.35003920212974897128e-08];
    private const double Two53 = 9007199254740992.0;
    private const double PowHuge = 1.0e300;
    private const double PowTiny = 1.0e-300;
    private const double L1 = 5.99999999999994648725e-01;
    private const double L2 = 4.28571428578550184252e-01;
    private const double L3 = 3.33333329818377432918e-01;
    private const double L4 = 2.72728123808534006489e-01;
    private const double L5 = 2.30660745775561754067e-01;
    private const double L6 = 2.06975017800338417784e-01;
    private const double Lg2Full = 6.93147180559945286227e-01;
    private const double Lg2H = 6.93147182464599609375e-01;
    private const double Lg2L = -1.90465429995776804525e-09;
    private const double Ovt = 8.0085662595372944372e-17;
    private const double Cp = 9.61796693925975554329e-01;
    private const double CpH = 9.61796700954437255859e-01;
    private const double CpL = -7.02846165095275826516e-09;
    private const double Ivln2 = 1.44269504088896338700e+00;
    private const double Ivln2H = 1.44269502162933349609e+00;
    private const double Ivln2L = 1.92596299112661746887e-08;

    /// <summary>x^y, fdlibm algorithm with IEEE 754-2008 special cases; error &lt; 1 ulp.
    /// Underflow rounds per fdlibm (pow(2, -1075) = 0, the exact tie rounded to even).</summary>
    public static double Pow(double x, double y)
    {
        double z, ax, zH, zL, pH, pL, y1, t1, t2, r, s, t, u, v, w;
        int i, j, k, yisint, n, hx, hy, ix, iy;
        uint lx, ly;

        hx = High(x); lx = Low(x);
        hy = High(y); ly = Low(y);
        ix = hx & 0x7fffffff; iy = hy & 0x7fffffff;

        if ((iy | (int)ly) == 0) return 1.0;
        // IEEE 754-2008 (and C99): pow(+1, y) = 1 for every y, including NaN. fdlibm 5.3 returned NaN.
        if (hx == 0x3ff00000 && lx == 0) return 1.0;
        if (ix > 0x7ff00000 || (ix == 0x7ff00000 && lx != 0) || iy > 0x7ff00000 || (iy == 0x7ff00000 && ly != 0))
            return x + y;

        yisint = 0;
        if (hx < 0)
        {
            if (iy >= 0x43400000) yisint = 2;
            else if (iy >= 0x3ff00000)
            {
                k = (iy >> 20) - 0x3ff;
                if (k > 20)
                {
                    j = (int)(ly >> (52 - k));
                    if (((uint)j << (52 - k)) == ly) yisint = 2 - (j & 1);
                }
                else if (ly == 0)
                {
                    j = iy >> (20 - k);
                    if ((j << (20 - k)) == iy) yisint = 2 - (j & 1);
                }
            }
        }

        if (ly == 0)
        {
            if (iy == 0x7ff00000)
            {
                // IEEE 754-2008: pow(-1, +-inf) = 1. fdlibm 5.3 returned NaN.
                if (((ix - 0x3ff00000) | (int)lx) == 0) return 1.0;
                if (ix >= 0x3ff00000) return hy >= 0 ? y : 0.0;
                return hy < 0 ? -y : 0.0;
            }
            if (iy == 0x3ff00000) return hy < 0 ? 1.0 / x : x;
            if (hy == 0x40000000) return x * x;
            if (hy == 0x3fe00000 && hx >= 0) return Sqrt(x);
        }

        ax = Abs(x);
        if (lx == 0 && (ix == 0x7ff00000 || ix == 0 || ix == 0x3ff00000))
        {
            z = ax;
            if (hy < 0) z = 1.0 / z;
            if (hx < 0)
            {
                if (((ix - 0x3ff00000) | yisint) == 0) z = (z - z) / (z - z);
                else if (yisint == 1) z = -z;
            }
            return z;
        }

        n = (hx >> 31) + 1;
        if ((n | yisint) == 0) return (x - x) / (x - x);

        s = 1.0;
        if ((n | (yisint - 1)) == 0) s = -1.0;

        if (iy > 0x41e00000)
        {
            if (iy > 0x43f00000)
            {
                if (ix <= 0x3fefffff) return hy < 0 ? PowHuge * PowHuge : PowTiny * PowTiny;
                if (ix >= 0x3ff00000) return hy > 0 ? PowHuge * PowHuge : PowTiny * PowTiny;
            }
            if (ix < 0x3fefffff) return hy < 0 ? s * PowHuge * PowHuge : s * PowTiny * PowTiny;
            if (ix > 0x3ff00000) return hy > 0 ? s * PowHuge * PowHuge : s * PowTiny * PowTiny;
            t = ax - 1.0;
            w = (t * t) * (0.5 - t * (0.3333333333333333333333 - t * 0.25));
            u = Ivln2H * t;
            v = t * Ivln2L - w * Ivln2;
            t1 = WithLow(u + v, 0);
            t2 = v - (t1 - u);
        }
        else
        {
            double ss, s2, sH, sL, tH, tL;
            n = 0;
            if (ix < 0x00100000) { ax *= Two53; n -= 53; ix = High(ax); }
            n += (ix >> 20) - 0x3ff;
            j = ix & 0x000fffff;
            ix = j | 0x3ff00000;
            if (j <= 0x3988E) k = 0;
            else if (j < 0xBB67A) k = 1;
            else { k = 0; n += 1; ix -= 0x00100000; }
            ax = WithHigh(ax, ix);

            u = ax - PowBp[k];
            v = 1.0 / (ax + PowBp[k]);
            ss = u * v;
            sH = WithLow(ss, 0);
            tH = FromWords(((ix >> 1) | 0x20000000) + 0x00080000 + (k << 18), 0);
            tL = ax - (tH - PowBp[k]);
            sL = v * ((u - sH * tH) - sH * tL);
            s2 = ss * ss;
            r = s2 * s2 * (L1 + s2 * (L2 + s2 * (L3 + s2 * (L4 + s2 * (L5 + s2 * L6)))));
            r += sL * (sH + ss);
            s2 = sH * sH;
            tH = WithLow(3.0 + s2 + r, 0);
            tL = r - ((tH - 3.0) - s2);
            u = sH * tH;
            v = sL * tH + tL * ss;
            pH = WithLow(u + v, 0);
            pL = v - (pH - u);
            zH = CpH * pH;
            zL = CpL * pH + pL * Cp + PowDpL[k];
            t = n;
            t1 = WithLow(((zH + zL) + PowDpH[k]) + t, 0);
            t2 = zL - (((t1 - t) - PowDpH[k]) - zH);
        }

        y1 = WithLow(y, 0);
        pL = (y - y1) * t1 + y * t2;
        pH = y1 * t1;
        z = pL + pH;
        j = High(z);
        i = (int)Low(z);
        if (j >= 0x40900000)
        {
            if (((j - 0x40900000) | i) != 0) return s * PowHuge * PowHuge;
            if (pL + Ovt > z - pH) return s * PowHuge * PowHuge;
        }
        else if ((j & 0x7fffffff) >= 0x4090cc00)
        {
            if ((((uint)j - 0xc090cc00u) | (uint)i) != 0) return s * PowTiny * PowTiny;
            if (pL <= z - pH) return s * PowTiny * PowTiny;
        }

        i = j & 0x7fffffff;
        k = (i >> 20) - 0x3ff;
        n = 0;
        if (i > 0x3fe00000)
        {
            n = j + (0x00100000 >> (k + 1));
            k = ((n & 0x7fffffff) >> 20) - 0x3ff;
            t = FromWords(n & ~(0x000fffff >> k), 0);
            n = ((n & 0x000fffff) | 0x00100000) >> (20 - k);
            if (j < 0) n = -n;
            pH -= t;
        }
        t = WithLow(pL + pH, 0);
        u = t * Lg2H;
        v = (pL - (t - pH)) * Lg2Full + t * Lg2L;
        z = u + v;
        w = v - (z - u);
        t = z * z;
        t1 = z - t * (ExpP1 + t * (ExpP2 + t * (ExpP3 + t * (ExpP4 + t * ExpP5))));
        r = (z * t1) / (t1 - 2.0) - (w + z * w);
        z = 1.0 - (r - z);
        j = High(z);
        j += n << 20;
        if ((j >> 20) <= 0) z = ScaleB(z, n);
        else z = WithHigh(z, High(z) + (n << 20));
        return s * z;
    }
}
