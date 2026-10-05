namespace NEngine.Kernel.Determinism;

// fdlibm 5.3 e_log.c and s_scalbn.c, ported line by line. Copyright (C) 1993 by Sun Microsystems, Inc.
// Permission to use, copy, modify, and distribute this software is freely granted, provided that this
// notice is preserved.
public static partial class DetMath
{
    private const double Ln2HiConst = 6.93147180369123816490e-01;
    private const double Ln2LoConst = 1.90821492927058770002e-10;
    private const double Two54 = 1.80143985094819840000e+16;
    private const double Twom54 = 5.55111512312578270212e-17;
    private const double Lg1 = 6.666666666666735130e-01;
    private const double Lg2 = 3.999999999940941908e-01;
    private const double Lg3 = 2.857142874366239149e-01;
    private const double Lg4 = 2.222219843214978396e-01;
    private const double Lg5 = 1.818357216161805012e-01;
    private const double Lg6 = 1.531383769920937332e-01;
    private const double Lg7 = 1.479819860511658591e-01;
    private const double ScaleHuge = 1.0e+300;
    private const double ScaleTiny = 1.0e-300;

    /// <summary>Natural logarithm, fdlibm algorithm; error &lt; 1 ulp.</summary>
    public static double Log(double x)
    {
        double hfsq, f, s, z, r, w, t1, t2, dk;
        int k, hx, i, j;
        uint lx;

        hx = High(x);
        lx = Low(x);
        k = 0;
        if (hx < 0x00100000)
        {
            if (((hx & 0x7fffffff) | (int)lx) == 0) return double.NegativeInfinity;
            if (hx < 0) return double.NaN;
            k -= 54;
            x *= Two54;
            hx = High(x);
        }
        if (hx >= 0x7ff00000) return x + x;
        k += (hx >> 20) - 1023;
        hx &= 0x000fffff;
        i = (hx + 0x95f64) & 0x100000;
        x = WithHigh(x, hx | (i ^ 0x3ff00000));
        k += i >> 20;
        f = x - 1.0;
        if ((0x000fffff & (2 + hx)) < 3)
        {
            if (f == 0.0)
            {
                if (k == 0) return 0.0;
                dk = k;
                return dk * Ln2HiConst + dk * Ln2LoConst;
            }
            r = f * f * (0.5 - 0.33333333333333333 * f);
            if (k == 0) return f - r;
            dk = k;
            return dk * Ln2HiConst - ((r - dk * Ln2LoConst) - f);
        }
        s = f / (2.0 + f);
        dk = k;
        z = s * s;
        i = hx - 0x6147a;
        w = z * z;
        j = 0x6b851 - hx;
        t1 = w * (Lg2 + w * (Lg4 + w * Lg6));
        t2 = z * (Lg1 + w * (Lg3 + w * (Lg5 + w * Lg7)));
        i |= j;
        r = t2 + t1;
        if (i > 0)
        {
            hfsq = 0.5 * f * f;
            if (k == 0) return f - (hfsq - s * (hfsq + r));
            return dk * Ln2HiConst - ((hfsq - (s * (hfsq + r) + dk * Ln2LoConst)) - f);
        }
        if (k == 0) return f - s * (f - r);
        return dk * Ln2HiConst - ((s * (f - r) - dk * Ln2LoConst) - f);
    }

    /// <summary>x * 2^n, exact except on overflow/underflow (fdlibm scalbn).</summary>
    public static double ScaleB(double x, int n)
    {
        int k, hx;
        uint lx;
        hx = High(x);
        lx = Low(x);
        k = (hx & 0x7ff00000) >> 20;
        if (k == 0)
        {
            if (((int)lx | (hx & 0x7fffffff)) == 0) return x;
            x *= Two54;
            hx = High(x);
            k = ((hx & 0x7ff00000) >> 20) - 54;
            if (n < -50000) return ScaleTiny * x;
        }
        if (k == 0x7ff) return x + x;
        k += n;
        if (k > 0x7fe) return ScaleHuge * CopySign(ScaleHuge, x);
        if (k > 0) return WithHigh(x, (int)((uint)hx & 0x800fffffu) | (k << 20));
        if (k <= -54)
        {
            if (n > 50000) return ScaleHuge * CopySign(ScaleHuge, x);
            return ScaleTiny * CopySign(ScaleTiny, x);
        }
        k += 54;
        x = WithHigh(x, (int)((uint)hx & 0x800fffffu) | (k << 20));
        return x * Twom54;
    }

    public static double CopySign(double magnitude, double sign) =>
        BitConverter.Int64BitsToDouble((BitConverter.DoubleToInt64Bits(magnitude) & long.MaxValue)
                                       | (BitConverter.DoubleToInt64Bits(sign) & long.MinValue));
}
