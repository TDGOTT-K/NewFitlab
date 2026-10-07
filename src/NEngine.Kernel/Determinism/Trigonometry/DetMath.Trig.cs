using NEngine.Kernel.Determinism.Reduction;

namespace NEngine.Kernel.Determinism;

// fdlibm k_sin.c, k_cos.c, s_sin.c and s_cos.c, each @(#) version 1.3 95/01/18.
// Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
// Developed at SunSoft, a Sun Microsystems, Inc. business.
// Permission to use, copy, modify, and distribute this software is freely granted,
// provided that this notice is preserved.
public static partial class DetMath
{
    private const double SinS1 = -1.66666666666666324348e-01;
    private const double SinS2 = 8.33333333332248946124e-03;
    private const double SinS3 = -1.98412698298579493134e-04;
    private const double SinS4 = 2.75573137070700676789e-06;
    private const double SinS5 = -2.50507602534068634195e-08;
    private const double SinS6 = 1.58969099521155010221e-10;
    private const double CosC1 = 4.16666666666666019037e-02;
    private const double CosC2 = -1.38888888888741095749e-03;
    private const double CosC3 = 2.48015872894767294178e-05;
    private const double CosC4 = -2.75573143513906633035e-07;
    private const double CosC5 = 2.08757232129817482790e-09;
    private const double CosC6 = -1.13596475577881948265e-11;

    /// <summary>Internal fdlibm sine; retains both parts of the pi/2 reduction.</summary>
    internal static double Sin(double x)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb) return TrigKernelSin(x, 0.0, false);
        if (ix >= 0x7ff00000) return x - x;

        var n = ArgumentReduction.Reduce(x, out var high, out var low);
        return (n & 3) switch
        {
            0 => TrigKernelSin(high, low, true),
            1 => TrigKernelCos(high, low),
            2 => -TrigKernelSin(high, low, true),
            _ => -TrigKernelCos(high, low),
        };
    }

    /// <summary>Internal fdlibm cosine; retains both parts of the pi/2 reduction.</summary>
    internal static double Cos(double x)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb) return TrigKernelCos(x, 0.0);
        if (ix >= 0x7ff00000) return x - x;

        var n = ArgumentReduction.Reduce(x, out var high, out var low);
        return (n & 3) switch
        {
            0 => TrigKernelCos(high, low),
            1 => -TrigKernelSin(high, low, true),
            2 => -TrigKernelCos(high, low),
            _ => TrigKernelSin(high, low, true),
        };
    }

    private static double TrigKernelSin(double x, double y, bool hasTail)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix < 0x3e400000 && (int)x == 0) return x;
        var z = x * x;
        var v = z * x;
        var r = SinS2 + z * (SinS3 + z * (SinS4 + z * (SinS5 + z * SinS6)));
        if (!hasTail) return x + v * (SinS1 + z * r);
        return x - ((z * (0.5 * y - v * r) - y) - v * SinS1);
    }

    private static double TrigKernelCos(double x, double y)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix < 0x3e400000 && (int)x == 0) return 1.0;
        var z = x * x;
        var r = z * (CosC1 + z * (CosC2 + z * (CosC3 + z * (CosC4 + z * (CosC5 + z * CosC6)))));
        if (ix < 0x3fd33333) return 1.0 - (0.5 * z - (z * r - x * y));

        var qx = ix > 0x3fe90000 ? 0.28125 : FromWords(ix - 0x00200000, 0);
        var hz = 0.5 * z - qx;
        var a = 1.0 - qx;
        return a - (hz - (z * r - x * y));
    }
}
