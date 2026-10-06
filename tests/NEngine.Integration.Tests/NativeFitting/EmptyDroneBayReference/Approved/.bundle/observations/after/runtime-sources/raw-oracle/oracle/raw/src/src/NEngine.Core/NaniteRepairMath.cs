using System.Globalization;
using System.Numerics;

namespace NEngine.Core;

/// <summary>Exact arithmetic on round-trip wire decimal values; round only time and whole paste units.</summary>
public static class NaniteRepairMath
{
    public const string RuleVersion="nanite-wire-decimal-rational-v1";
    readonly record struct Ratio(BigInteger Numerator,BigInteger Denominator)
    {
        public static Ratio Parse(string text){
            var exponentAt=text.IndexOfAny(['e','E']);var exponent=exponentAt<0?0:int.Parse(text[(exponentAt+1)..],CultureInfo.InvariantCulture);
            var number=exponentAt<0?text:text[..exponentAt];var point=number.IndexOf('.');var scale=(point<0?0:number.Length-point-1)-exponent;
            var numerator=BigInteger.Parse(number.Replace(".",""),CultureInfo.InvariantCulture);
            return scale>=0?new(numerator,BigInteger.Pow(10,scale)):new(numerator*BigInteger.Pow(10,-scale),BigInteger.One);
        }
        public static Ratio From(double value){
            if(!double.IsFinite(value))throw new EngineException("NANITE_NUMBER","Finite wire number required.");
            return Parse(value.ToString("R",CultureInfo.InvariantCulture));
        }
        public static Ratio operator -(Ratio a,Ratio b)=>new(a.Numerator*b.Denominator-b.Numerator*a.Denominator,a.Denominator*b.Denominator);
        public static Ratio operator *(Ratio a,Ratio b)=>new(a.Numerator*b.Numerator,a.Denominator*b.Denominator);
        public static Ratio operator /(Ratio a,Ratio b)=>new(a.Numerator*b.Denominator,a.Denominator*b.Numerator);
        public static Ratio Scale(Ratio a,long numerator,long denominator=1)=>new(a.Numerator*numerator,a.Denominator*denominator);
        public static Ratio Min(Ratio a,Ratio b)=>a.Numerator*b.Denominator<=b.Numerator*a.Denominator?a:b;
        public BigInteger Ceiling()=>Numerator.IsZero?BigInteger.Zero:(Numerator+Denominator-1)/Denominator;
        public double Number(){
            if(Numerator.IsZero)return 0;
            var n=(double)Numerator;var d=(double)Denominator;if(double.IsFinite(n)&&double.IsFinite(d))return n/d;
            // Preserve subnormal wire values without overflowing an intermediate double denominator.
            var ns=Numerator.ToString(CultureInfo.InvariantCulture);var ds=Denominator.ToString(CultureInfo.InvariantCulture);
            double Mantissa(string s)=>double.Parse(s[..1]+"."+s.Substring(1,Math.Min(16,s.Length-1)),CultureInfo.InvariantCulture);
            return double.Parse((Mantissa(ns)/Mantissa(ds)).ToString("R",CultureInfo.InvariantCulture)+"e"+(ns.Length-ds.Length).ToString(CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
        }
    }
    static Ratio Delta(double current,double target){
        if(!double.IsFinite(current)||!double.IsFinite(target)||current<0||target<current)throw new EngineException("NANITE_NUMBER","Nonnegative increasing finite HP values required.");
        return Ratio.From(target)-Ratio.From(current);
    }
    static Ratio Rate(double rate){
        if(!double.IsFinite(rate)||rate<=0)throw new EngineException("NANITE_NUMBER","Positive finite repair rate required.");return Ratio.From(rate);
    }
    public static (double RestoredHitpoints,double Seconds,long DurationUs) Timing(double current,double target,double rate){
        var delta=Delta(current,target);var seconds=Ratio.Scale(delta,60)/Rate(rate);var duration=Ratio.Scale(seconds,1_000_000).Ceiling();
        if(duration>3_600_000_000)throw new EngineException("NANITE_REPAIR_BUDGET","Repair duration exceeds one hour.");
        return (delta.Number(),seconds.Number(),(long)duration);
    }
    static Ratio Progress(double current,double target,double rate,long elapsedUs,bool completed)=>completed?Delta(current,target):
        Ratio.Min(Delta(current,target),Ratio.Scale(Rate(rate),Math.Max(0,elapsedUs),60_000_000));
    public static double Restored(double current,double target,double rate,long elapsedUs,bool completed)=>Progress(current,target,rate,elapsedUs,completed).Number();
    public static int Paste(double current,double target,double rate,long elapsedUs,bool completed,decimal units){
        if(units<=0)throw new EngineException("NANITE_PASTE_PRECISION_UNSUPPORTED","Effective paste units must remain positive in their declared decimal representation.");
        var amount=(Progress(current,target,rate,elapsedUs,completed)*Ratio.Parse(units.ToString(CultureInfo.InvariantCulture))).Ceiling();
        if(amount>100000)throw new EngineException("NANITE_REPAIR_BUDGET","Repair paste exceeds bounded inventory budget.");return (int)amount;
    }
}
