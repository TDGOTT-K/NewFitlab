namespace NEngine.Rules.Eve.Combat.Ecm;

public enum SensorChannel : byte { Radar, Ladar, Magnetometric, Gravimetric }

/// <summary>Final fitted jammer attributes 241/239/240/238 and 2044.</summary>
public sealed record EcmParameters(double Radar, double Ladar, double Magnetometric, double Gravimetric,
    double Falloff)
{
    public double Strength(SensorChannel channel) => channel switch
    {
        SensorChannel.Radar => Radar,
        SensorChannel.Ladar => Ladar,
        SensorChannel.Magnetometric => Magnetometric,
        SensorChannel.Gravimetric => Gravimetric,
        _ => throw new System.ArgumentOutOfRangeException(nameof(channel)),
    };
}

/// <summary>Single positive fitted hull sensor (208..211), receiver 2253 multiplier and 872 immunity.</summary>
public sealed record EcmReceiverParameters(SensorChannel Channel, double Strength, double Multiplier, bool Allowed);
