namespace NEngine.Core.Dogma;

/// <summary>Common pulsed-source facts; geometry-specific values remain on their native source variants.</summary>
public interface IPulsedDoomsdayParameters
{
    DamageProfile DamageAttributesHP {get;}
    long CycleUs {get;}
    long WarningDurationUs {get;}
    long DamageDurationUs {get;}
    long DamageCycleTimeUs {get;}
    long ReactivationDelayUs {get;}
    double CapacitorCostGJ {get;}
    int FuelTypeId {get;}
    double FuelQuantity {get;}
    double SourceRangeMeters {get;}
    double DamageSignatureRadiusMeters {get;}
    int PointTargetingCode {get;}
    int AoeShapeCode {get;}
    bool RangeIsFixed {get;}
    double EnergyNeutralizationRadiusMeters {get;}
    double EnergyNeutralizationAmountGJ {get;}
    double EnergyNeutralizationSignatureRadiusMeters {get;}
    int EnergyNeutralizationResistanceAttributeId {get;}
    long ImmobilityDurationUs {get;}
    long NoJumpOrCloakDurationUs {get;}
    bool DisallowEarlyDeactivation {get;}
    bool DisallowRepeatingActivation {get;}
    bool EffectDisallowAutoRepeat {get;}
    bool DisallowDocking {get;}
    bool DisallowTethering {get;}
    double SpeedFactorPercent {get;}
    double SpeedFactorFloorPercent {get;}
    double SiegeModeWarpStatus {get;}
}
