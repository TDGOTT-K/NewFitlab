namespace NEngine.Kernel.Determinism;

// fdlibm 5.3 e_exp.c, ported line by line. Copyright (C) 1993 by Sun Microsystems, Inc.
// Developed at SunSoft. Permission to use, copy, modify, and distribute this software is freely granted,
// provided that this notice is preserved.
public static partial class DetMath
{
    private const double ExpOne = 1.0;
    private const double ExpHuge = 1.0e+300;
    private const double ExpTwom1000 = 9.33263618503218878990e-302;
    private const double ExpOThreshold = 7.09782712893383973096e+02;
    private const double ExpUThreshold = -7.45133219101941108420e+02;
    private const double Invln2 = 1.44269504088896338700e+00;
    private const double ExpP1 = 1.66666666666666019037e-01;
    private const double ExpP2 = -2.77777777770155933842e-03;
    private const double ExpP3 = 6.61375632143793436117e-05;
    private const double ExpP4 = -1.65339022054652515390e-06;
    private const double ExpP5 = 4.13813679705723846039e-08;

    private static readonly double[] ExpHalf = [0.5, -0.5];
    private static readonly double[] Ln2Hi = [6.93147180369123816490e-01, -6.93147180369123816490e-01];
    private static readonly double[] Ln2Lo = [1.90821492927058770002e-10, -1.90821492927058770002e-10];

    /// <summary>e^x, fdlibm algorithm; error &lt; 1 ulp. NaN in, NaN out.</summary>
    public static double Exp(double x)
    {
        double y, hi = 0.0, lo = 0.0, c, t;
        int k = 0, xsb;
        uint hx;

        hx = (uint)High(x);
        xsb = (int)((hx >> 31) & 1);
        hx &= 0x7fffffff;

        if (hx >= 0x40862E42)
        {
            if (hx >= 0x7ff00000)
            {
                if (((hx & 0xfffff) | Low(x)) != 0) return x + x;
                return xsb == 0 ? x : 0.0;
            }
            if (x > ExpOThreshold) return ExpHuge * ExpHuge;
            if (x < ExpUThreshold) return ExpTwom1000 * ExpTwom1000;
        }

        if (hx > 0x3fd62e42)
        {
            if (hx < 0x3FF0A2B2)
            {
                hi = x - Ln2Hi[xsb];
                lo = Ln2Lo[xsb];
                k = 1 - xsb - xsb;
            }
            else
            {
                k = (int)(Invln2 * x + ExpHalf[xsb]);
                t = k;
                hi = x - t * Ln2Hi[0];
                lo = t * Ln2Lo[0];
            }
            x = hi - lo;
        }
        else if (hx < 0x3e300000)
        {
            if (ExpHuge + x > ExpOne) return ExpOne + x;
        }
        else
        {
            k = 0;
        }

        t = x * x;
        c = x - t * (ExpP1 + t * (ExpP2 + t * (ExpP3 + t * (ExpP4 + t * ExpP5))));
        if (k == 0) return ExpOne - ((x * c) / (c - 2.0) - x);
        y = ExpOne - ((lo - (x * c) / (2.0 - c)) - hi);
        if (k >= -1021)
        {
            return WithHigh(y, High(y) + (k << 20));
        }
        y = WithHigh(y, High(y) + ((k + 1000) << 20));
        return y * ExpTwom1000;
    }
}
