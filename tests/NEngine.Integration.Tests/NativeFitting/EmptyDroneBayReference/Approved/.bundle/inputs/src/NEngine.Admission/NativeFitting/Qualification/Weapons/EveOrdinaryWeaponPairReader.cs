using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

internal sealed class EveOrdinaryWeaponPairReader(EveOrdinaryWeaponPairPlan pair,
    EveNativeQualificationSession session)
{
    internal EveOrdinaryQualificationFailure? Failure { get; private set; }

    internal EveNativeQualificationRead ReadNext(EveOrdinaryWeaponRoot expectedRoot)
    {
        var read = session.ReadNextQualificationRoot();
        var key = $"{read.Key.Item}/{read.Key.Attribute}";
        if (read.Status == EveNativeQualificationStatus.Faulted)
            Failure = new(EveOrdinaryQualificationFailureKind.ReadFault, "QUALIFICATION_READ_FAULT",
                key, read.ReadIndex, read);
        else if (read.Status == EveNativeQualificationStatus.Unsupported)
            Failure = new(EveOrdinaryQualificationFailureKind.Unsupported, "QUALIFICATION_UNSUPPORTED",
                key, read.ReadIndex, read, session.Capability);
        else if (read.Source.Definition.UnitId != expectedRoot.ExpectedUnit)
            Failure = new(EveOrdinaryQualificationFailureKind.Unit, "EVE_UNIT", key, read.ReadIndex, read);
        if (Failure is not null) Failure = Failure with
        { WeaponContext = new(pair, EveOrdinaryWeaponOperation.None, [read], [], null, AttributeFault.None) };
        return read;
    }
}
