namespace NEngine.Kernel.Determinism.Reduction;

// fdlibm k_rem_pio2.c, @(#)k_rem_pio2.c 1.3 95/01/18, specialized to prec=2 as e_rem_pio2.c uses.
// Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
// Developed at SunSoft, a Sun Microsystems, Inc. business.
// Permission to use, copy, modify, and distribute this software is freely granted,
// provided that this notice is preserved.
internal static partial class ArgumentReduction
{
    private static int ReduceLarge(ReadOnlySpan<double> x, int e0, int count, out double high, out double low)
    {
        const int jk = 4;
        Span<int> iq = stackalloc int[20];
        Span<double> f = stackalloc double[20];
        Span<double> fq = stackalloc double[20];
        Span<double> q = stackalloc double[20];
        var jx = count - 1;
        var jv = (e0 - 3) / 24;
        if (jv < 0) jv = 0;
        var q0 = e0 - 24 * (jv + 1);
        var j = jv - jx;
        for (var i = 0; i <= jx + jk; i++, j++) f[i] = j < 0 ? 0.0 : TwoOverPi[j];
        for (var i = 0; i <= jk; i++)
        {
            var fw = 0.0;
            for (j = 0; j <= jx; j++) fw += x[j] * f[jx + i - j];
            q[i] = fw;
        }

        var jz = jk;
        double z;
        int n, ih;
        while (true)
        {
            // Distill the product into reversed 24-bit integer limbs.
            z = q[jz];
            for (int i = 0, remaining = jz; remaining > 0; i++, remaining--)
            {
                double fw = (int)(TwoMinus24 * z);
                iq[i] = (int)(z - Two24 * fw);
                z = q[remaining - 1] + fw;
            }
            z = DetMath.ScaleB(z, q0);
            z -= 8.0 * DetMath.Floor(z * 0.125);
            n = (int)z;
            z -= n;
            ih = 0;
            if (q0 > 0)
            {
                var i = iq[jz - 1] >> (24 - q0);
                n += i;
                iq[jz - 1] -= i << (24 - q0);
                ih = iq[jz - 1] >> (23 - q0);
            }
            else if (q0 == 0) ih = iq[jz - 1] >> 23;
            else if (z >= 0.5) ih = 2;

            if (ih > 0)
            {
                n++;
                var carry = 0;
                for (var i = 0; i < jz; i++)
                {
                    j = iq[i];
                    if (carry == 0)
                    {
                        if (j != 0)
                        {
                            carry = 1;
                            iq[i] = 0x1000000 - j;
                        }
                    }
                    else iq[i] = 0xffffff - j;
                }
                if (q0 == 1) iq[jz - 1] &= 0x7fffff;
                else if (q0 == 2) iq[jz - 1] &= 0x3fffff;
                if (ih == 2)
                {
                    z = 1.0 - z;
                    if (carry != 0) z -= DetMath.ScaleB(1.0, q0);
                }
            }

            if (z != 0.0) break;
            j = 0;
            for (var i = jz - 1; i >= jk; i--) j |= iq[i];
            if (j != 0) break;
            var k = 1;
            while (iq[jk - k] == 0) k++;
            for (var i = jz + 1; i <= jz + k; i++)
            {
                f[jx + i] = TwoOverPi[jv + i];
                var fw = 0.0;
                for (j = 0; j <= jx; j++) fw += x[j] * f[jx + i - j];
                q[i] = fw;
            }
            jz += k;
        }

        if (z == 0.0)
        {
            jz--;
            q0 -= 24;
            while (iq[jz] == 0)
            {
                jz--;
                q0 -= 24;
            }
        }
        else
        {
            z = DetMath.ScaleB(z, -q0);
            if (z >= Two24)
            {
                double fw = (int)(TwoMinus24 * z);
                iq[jz] = (int)(z - Two24 * fw);
                jz++;
                q0 += 24;
                iq[jz] = (int)fw;
            }
            else iq[jz] = (int)z;
        }

        var weight = DetMath.ScaleB(1.0, q0);
        for (var i = jz; i >= 0; i--)
        {
            q[i] = weight * iq[i];
            weight *= TwoMinus24;
        }
        for (var i = jz; i >= 0; i--)
        {
            var fw = 0.0;
            for (var k = 0; k <= jk && k <= jz - i; k++) fw += Pio2Limbs[k] * q[i + k];
            fq[jz - i] = fw;
        }

        var sum = 0.0;
        for (var i = jz; i >= 0; i--) sum += fq[i];
        high = ih == 0 ? sum : -sum;
        sum = fq[0] - sum;
        for (var i = 1; i <= jz; i++) sum += fq[i];
        low = ih == 0 ? sum : -sum;
        return n & 7;
    }
}
