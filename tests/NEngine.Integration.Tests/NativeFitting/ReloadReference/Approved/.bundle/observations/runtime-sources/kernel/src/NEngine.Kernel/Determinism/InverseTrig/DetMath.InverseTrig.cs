namespace NEngine.Kernel.Determinism;

// fdlibm 5.3 e_atan2.c, e_acos.c and s_atan.c.
// Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
// Developed at SunSoft, a Sun Microsystems, Inc. business.
// Permission to use, copy, modify, and distribute this
// software is freely granted, provided that this notice
// is preserved.
public static partial class DetMath
{
    private const double InversePi = 3.14159265358979311600e+00;
    private const double InversePiLo = 1.22464679914735317720e-16;
    private const double InverseHalfPi = 1.57079632679489655800e+00;
    private const double InverseHalfPiLo = 6.12323399573676603587e-17;
    private const double InverseQuarterPi = 7.85398163397448279000e-01;
    private const double InverseTiny = 1.0e-300;
    private const double InverseHuge = 1.0e300;

    private const double AcosP0 = 1.66666666666666657415e-01;
    private const double AcosP1 = -3.25565818622400915405e-01;
    private const double AcosP2 = 2.01212532134862925881e-01;
    private const double AcosP3 = -4.00555345006794114027e-02;
    private const double AcosP4 = 7.91534994289814532176e-04;
    private const double AcosP5 = 3.47933107596021167570e-05;
    private const double AcosQ1 = -2.40339491173441421878e+00;
    private const double AcosQ2 = 2.02094576023350569471e+00;
    private const double AcosQ3 = -6.88283971605453293030e-01;
    private const double AcosQ4 = 7.70381505559019352791e-02;

    private const double AtanA0 = 3.33333333333329318027e-01;
    private const double AtanA1 = -1.99999999998764832476e-01;
    private const double AtanA2 = 1.42857142725034663711e-01;
    private const double AtanA3 = -1.11111104054623557880e-01;
    private const double AtanA4 = 9.09088713343650656196e-02;
    private const double AtanA5 = -7.69187620504482999495e-02;
    private const double AtanA6 = 6.66107313738753120669e-02;
    private const double AtanA7 = -5.83357013379057348645e-02;
    private const double AtanA8 = 4.97687799461593236017e-02;
    private const double AtanA9 = -3.65315727442169155270e-02;
    private const double AtanA10 = 1.62858201153657823623e-02;

    private static readonly double[] InverseAtanHi =
    [
        4.63647609000806093515e-01, 7.85398163397448278999e-01,
        9.82793723247329054082e-01, 1.57079632679489655800e+00,
    ];

    private static readonly double[] InverseAtanLo =
    [
        2.26987774529616870924e-17, 3.06161699786838301793e-17,
        1.39033110312309984516e-17, 6.12323399573676603587e-17,
    ];

    /// <summary>fdlibm atan2(y, x), including signed zeros and all four quadrants.</summary>
    internal static double Atan2(double y, double x)
    {
        var hx = High(x);
        var hy = High(y);
        var ix = hx & 0x7fffffff;
        var iy = hy & 0x7fffffff;
        var lx = Low(x);
        var ly = Low(y);
        if (ix > 0x7ff00000 || (ix == 0x7ff00000 && lx != 0) ||
            iy > 0x7ff00000 || (iy == 0x7ff00000 && ly != 0)) return x + y;
        if (hx == 0x3ff00000 && lx == 0) return Atan(y);

        var quadrant = ((hy >> 31) & 1) | ((hx >> 30) & 2);
        if ((iy | (int)ly) == 0)
        {
            return quadrant switch
            {
                0 or 1 => y,
                2 => InversePi + InverseTiny,
                _ => -InversePi - InverseTiny,
            };
        }
        if ((ix | (int)lx) == 0)
            return hy < 0 ? -InverseHalfPi - InverseTiny : InverseHalfPi + InverseTiny;
        if (ix == 0x7ff00000)
        {
            if (iy == 0x7ff00000)
            {
                return quadrant switch
                {
                    0 => InverseQuarterPi + InverseTiny,
                    1 => -InverseQuarterPi - InverseTiny,
                    2 => 3.0 * InverseQuarterPi + InverseTiny,
                    _ => -3.0 * InverseQuarterPi - InverseTiny,
                };
            }
            return quadrant switch
            {
                0 => 0.0,
                1 => -0.0,
                2 => InversePi + InverseTiny,
                _ => -InversePi - InverseTiny,
            };
        }
        if (iy == 0x7ff00000)
            return hy < 0 ? -InverseHalfPi - InverseTiny : InverseHalfPi + InverseTiny;

        var exponentGap = (iy - ix) >> 20;
        double z;
        if (exponentGap > 60) z = InverseHalfPi + 0.5 * InversePiLo;
        else if (hx < 0 && exponentGap < -60) z = 0.0;
        else z = Atan(Abs(y / x));
        return quadrant switch
        {
            0 => z,
            1 => -z,
            2 => InversePi - (z - InversePiLo),
            _ => (z - InversePiLo) - InversePi,
        };
    }

    /// <summary>fdlibm acos on [-1, 1]; out-of-domain inputs produce IEEE NaN.</summary>
    internal static double Acos(double x)
    {
        var hx = High(x);
        var ix = hx & 0x7fffffff;
        if (ix >= 0x3ff00000)
        {
            if (ix == 0x3ff00000 && Low(x) == 0)
                return hx > 0 ? 0.0 : InversePi + 2.0 * InverseHalfPiLo;
            return (x - x) / (x - x);
        }
        if (ix < 0x3fe00000)
        {
            if (ix <= 0x3c600000) return InverseHalfPi + InverseHalfPiLo;
            AcosPolynomial(x * x, out var p, out var q);
            var correction = p / q;
            return InverseHalfPi - (x - (InverseHalfPiLo - x * correction));
        }
        if (hx < 0)
        {
            var z = (1.0 + x) * 0.5;
            AcosPolynomial(z, out var p, out var q);
            var s = Sqrt(z);
            var correction = p / q;
            var w = correction * s - InverseHalfPiLo;
            return InversePi - 2.0 * (s + w);
        }
        else
        {
            var z = (1.0 - x) * 0.5;
            var s = Sqrt(z);
            var truncated = WithLow(s, 0);
            var residual = (z - truncated * truncated) / (s + truncated);
            AcosPolynomial(z, out var p, out var q);
            var correction = p / q;
            var w = correction * s + residual;
            return 2.0 * (truncated + w);
        }
    }

    private static void AcosPolynomial(double z, out double p, out double q)
    {
        p = z * (AcosP0 + z * (AcosP1 + z * (AcosP2 + z * (AcosP3 + z * (AcosP4 + z * AcosP5)))));
        q = 1.0 + z * (AcosQ1 + z * (AcosQ2 + z * (AcosQ3 + z * AcosQ4)));
    }

    /// <summary>fdlibm atan helper, retained internally for independent reduction-boundary tests.</summary>
    internal static double Atan(double x)
    {
        var hx = High(x);
        var ix = hx & 0x7fffffff;
        if (ix >= 0x44100000)
        {
            if (ix > 0x7ff00000 || (ix == 0x7ff00000 && Low(x) != 0)) return x + x;
            return hx > 0 ? InverseAtanHi[3] + InverseAtanLo[3] : -InverseAtanHi[3] - InverseAtanLo[3];
        }

        var interval = -1;
        if (ix < 0x3fdc0000)
        {
            if (ix < 0x3e200000 && InverseHuge + x > 1.0) return x;
        }
        else
        {
            x = Abs(x);
            if (ix < 0x3ff30000)
            {
                if (ix < 0x3fe60000)
                {
                    interval = 0;
                    x = (2.0 * x - 1.0) / (2.0 + x);
                }
                else
                {
                    interval = 1;
                    x = (x - 1.0) / (x + 1.0);
                }
            }
            else if (ix < 0x40038000)
            {
                interval = 2;
                x = (x - 1.5) / (1.0 + 1.5 * x);
            }
            else
            {
                interval = 3;
                x = -1.0 / x;
            }
        }

        var z = x * x;
        var w = z * z;
        var s1 = z * (AtanA0 + w * (AtanA2 + w * (AtanA4 + w * (AtanA6 + w * (AtanA8 + w * AtanA10)))));
        var s2 = w * (AtanA1 + w * (AtanA3 + w * (AtanA5 + w * (AtanA7 + w * AtanA9))));
        if (interval < 0) return x - x * (s1 + s2);
        z = InverseAtanHi[interval] - ((x * (s1 + s2) - InverseAtanLo[interval]) - x);
        return hx < 0 ? -z : z;
    }
}
