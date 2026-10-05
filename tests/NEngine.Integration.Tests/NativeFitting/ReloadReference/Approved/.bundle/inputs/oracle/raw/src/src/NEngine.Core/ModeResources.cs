namespace NEngine.Core;

public sealed record ModeResourceCost(ScriptNumber CapacitorGJ,int? FuelTypeId,double SourcedFuelQuantity,string FuelPolicy);
public sealed record ModeResourcePayment(double CapacitorBefore,double CapacitorAfter,int? FuelTypeId,long FuelBefore,long FuelAfter,
    double SourcedFuelQuantity,long ChargedFuelUnits,string FuelPolicy);

/// <summary>
/// Single-threaded resource transaction: capacitor in GJ, fuel in item units, time in microseconds.
/// The caller must materialize capacitor at now, and owns inventory persistence and payment identity.
/// A missing fuel key means known zero stock. No external callbacks may intervene in this transaction.
/// </summary>
public static class ModeResources
{
    public const string ExactFuel="mode-fuel-exact-integer-v1";
    public const string ExperimentalCeilingFuel="mode-fuel-ceiling-experiment-v1";
    public const string RuleVersion="atomic-mode-capacitor-fuel-v1";
    public static string? TryPay(ShipState ship,Dictionary<int,long> fuel,ModeResourceCost cost,long now,out ModeResourcePayment? payment){
        payment=null;
        if(cost is null||cost.CapacitorGJ is null||fuel is null||fuel.Count>4096||fuel.Any(p=>p.Key<=0||p.Value<0||p.Value>1_000_000_000)
            ||!double.IsFinite(cost.SourcedFuelQuantity)||cost.SourcedFuelQuantity is <0 or >1e9
            ||cost.FuelTypeId is <=0||cost.FuelTypeId is null&&cost.SourcedFuelQuantity!=0
            ||cost.FuelPolicy is not(ExactFuel or ExperimentalCeilingFuel))
            throw new EngineException("MODE_RESOURCE_INPUT","Explicit valid cost, fuel identity, bounded inventory and fuel policy required.");
        if(!double.IsFinite(ship.Capacitor)||ship.Capacitor<0||now<0||ship.CapacitorRecharge is {} recharge&&now<recharge.AnchorUs)
            throw new EngineException("MODE_RESOURCE_TIME","Settled finite capacitor and nondecreasing resource time required.");
        if(cost.CapacitorGJ.State==ScriptValueState.unknown){
            if(cost.CapacitorGJ.Value is not null||string.IsNullOrWhiteSpace(cost.CapacitorGJ.ReasonCode))throw new EngineException("MODE_RESOURCE_INPUT","Unknown cost requires null and a reason.");
            return "MODE_CAPACITOR_COST_UNKNOWN";
        }
        if(cost.CapacitorGJ.State!=ScriptValueState.known||cost.CapacitorGJ.Value is not double capacitor||!double.IsFinite(capacitor)||capacitor is <0 or >1e9||cost.CapacitorGJ.ReasonCode is not null)
            throw new EngineException("MODE_RESOURCE_INPUT","Known finite nonnegative capacitor cost required.");
        if(cost.FuelPolicy==ExactFuel&&cost.SourcedFuelQuantity!=Math.Truncate(cost.SourcedFuelQuantity))return "MODE_FUEL_ROUNDING_UNRESOLVED";
        var units=checked((long)Math.Ceiling(cost.SourcedFuelQuantity));
        var stock=cost.FuelTypeId is int type?fuel.GetValueOrDefault(type):0;
        if(ship.Destroyed)return "SOURCE_DESTROYED";
        if(ship.Capacitor<capacitor)return "INSUFFICIENT_CAPACITOR";
        if(stock<units)return "INSUFFICIENT_MODE_FUEL";
        // All deterministic validation precedes either mutation. No external callbacks,
        // reservations or delayed quote are allowed between preflight and commit.
        var result=new ModeResourcePayment(ship.Capacitor,ship.Capacitor-capacitor,cost.FuelTypeId,stock,stock-units,cost.SourcedFuelQuantity,units,cost.FuelPolicy);
        ResourceSystem.SpendCapacitor(ship,capacitor,now);
        if(units>0)fuel[cost.FuelTypeId!.Value]=stock-units;
        payment=result;return null;
    }
}
