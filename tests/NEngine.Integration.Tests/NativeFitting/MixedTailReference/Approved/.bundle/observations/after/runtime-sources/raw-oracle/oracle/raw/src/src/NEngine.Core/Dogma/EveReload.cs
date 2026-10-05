namespace NEngine.Core.Dogma;

public sealed record EveReloadProjection(double MagazineCubicMeters,double ChargeCubicMeters,int MagazineCharges,
    double ReloadSeconds,double ColdSustainedDps,IReadOnlyList<string> AttributeKeys,
    string Scope="one_consumed_charge_per_activation_full_magazines_unlimited_reserve_no_target_application",
    string RuleVersion=EveReload.RuleVersion);

public static class EveReload
{
    public const string RuleVersion="eve-static-reload-v1";
    public static int MagazineCharges(double capacity,double chargeVolume)
    {
        if(!double.IsFinite(capacity)||capacity<=0||capacity>1e9||!double.IsFinite(chargeVolume)||chargeVolume<=0||chargeVolume>1e9)
            throw new EngineException("EVE_RELOAD_VOLUME","Explicit finite positive magazine and charge volumes required.");
        // Convert projected quantities to decimal before division: binary 0.3 / 0.1 must not lose a charge.
        var divisor=(decimal)chargeVolume;
        if(divisor==0)throw new EngineException("EVE_RELOAD_VOLUME","Charge volume is below decimal representation precision.");
        if(capacity/chargeVolume>100001)throw new EngineException("EVE_RELOAD_CAPACITY","Magazine exceeds supported capacity.");
        var count=decimal.Floor((decimal)capacity/divisor);
        if(count<1||count>100000)throw new EngineException("EVE_RELOAD_CAPACITY","Magazine must contain 1..100000 charges.");
        return (int)count;
    }
    public static EveReloadProjection Project(double capacity,double chargeVolume,double reloadSeconds,double damage,double cycle,IReadOnlyList<string> keys)
    {
        var count=MagazineCharges(capacity,chargeVolume);
        return new(capacity,chargeVolume,count,reloadSeconds,ReloadSystem.ColdSustainedDps(count,reloadSeconds,damage,cycle),keys);
    }
}
