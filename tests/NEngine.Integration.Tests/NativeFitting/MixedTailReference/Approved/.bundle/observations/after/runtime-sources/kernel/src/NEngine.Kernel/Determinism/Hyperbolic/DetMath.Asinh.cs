namespace NEngine.Kernel.Determinism;

// Netlib s_asinh.c 1.3 95/01/18, https://www.netlib.org/fdlibm/s_asinh.c
// SHA-256: cc132bc1e6aa37453adfaecd7d13600356f6a4d34d68301f8e3381e1efcf51f3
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
    private const double AsinhLn2 = 6.93147180559945286227e-01; // 3fe62e42 fefa39ef
    private const double AsinhHuge = 1.00000000000000000000e+300;

    /// <summary>Inverse hyperbolic sine, preserving fdlibm's high-word branches and operation order.</summary>
    internal static double Asinh(double x)
    {
        var hx = High(x);
        var ix = hx & 0x7fffffff;
        if (ix >= 0x7ff00000) return x + x;
        if (ix < 0x3e300000)
        {
            if (AsinhHuge + x > 1.0) return x;
        }

        double t, w;
        if (ix > 0x41b00000)
        {
            w = Log(Abs(x)) + AsinhLn2;
        }
        else if (ix > 0x40000000)
        {
            t = Abs(x);
            w = Log(2.0 * t + 1.0 / (Sqrt(x * x + 1.0) + t));
        }
        else
        {
            t = x * x;
            w = Log1p(Abs(x) + t / (1.0 + Sqrt(1.0 + t)));
        }

        return hx > 0 ? w : -w;
    }
}
