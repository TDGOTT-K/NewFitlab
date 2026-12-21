using NEngine.Rules.Eve.Combat;

namespace NEngine.Admission.Combat;

/// <summary>
/// The one way combat admission reads an untrusted field. Every check is phrased positively ("value lies in
/// [low, high]"), so NaN, infinities and undefined enum values fail by construction instead of slipping past a
/// pair of comparisons. The first failure wins and is kept with its field path; later reads become no-ops, so
/// admission code reads straight down without branching on each field. Bounds are the frozen engine's own
/// (Model.cs Read: values in [0, 1e9]; CYCLE_RANGE; RELOAD_DEFINITION; AMMUNITION_DEFINITION), never invented.
/// </summary>
internal sealed class AdmissionReader
{
    public const double Limit = 1e9;
    public const long MinCycleUs = 1000;
    public const long MaxDurationUs = 3_600_000_000L;
    public const int MaxCharges = 100_000;

    private string scope = "";

    public CombatAdmissionError Error { get; private set; }
    public string Location { get; private set; } = "";
    public bool Failed => Error != CombatAdmissionError.None;

    /// <summary>Prefix for subsequent field paths, for example "ships[alpha].modules[gun1]".</summary>
    public void Scope(string path) => scope = path;

    public void Fail(CombatAdmissionError error, string field)
    {
        if (Failed) return;
        Error = error;
        Location = scope.Length == 0 ? field : scope + "." + field;
    }

    public void Require(bool condition, CombatAdmissionError error, string field)
    {
        if (!condition) Fail(error, field);
    }

    /// <summary>A finite value in [low, high]; the frozen non-negative bounded quantity by default.</summary>
    public double Number(double value, string field, double low = 0, double high = Limit)
    {
        Require(value >= low && value <= high, CombatAdmissionError.Value, field);
        return value;
    }

    /// <summary>A finite value in (0, high]: the frozen <c>Read(..., positive: true)</c>.</summary>
    public double Positive(double value, string field, double high = Limit)
    {
        Require(value > 0 && value <= high, CombatAdmissionError.Value, field);
        return value;
    }

    public long Integer(long value, string field, long low, long high, CombatAdmissionError error)
    {
        Require(value >= low && value <= high, error, field);
        return value;
    }

    public Vec3 Point(Vec3 v, string field) =>
        new(Number(v.X, field + ".x", -Limit), Number(v.Y, field + ".y", -Limit), Number(v.Z, field + ".z", -Limit));

    /// <summary>Damage resonances: each multiplier finite in [0, 1e9] (frozen DamageVector.Validate).</summary>
    public DamageVector Resonances(DamageVector v, string field) => new(Number(v.Em, field + ".em"),
        Number(v.Explosive, field + ".explosive"), Number(v.Kinetic, field + ".kinetic"),
        Number(v.Thermal, field + ".thermal"));

    /// <summary>Raw weights normalized by the frozen rule into a <see cref="DamageProfile"/>.</summary>
    public DamageProfile Profile(DamageVector raw, string field)
    {
        Require(DamageProfile.Normalize(raw, out var profile), CombatAdmissionError.Value, field);
        return profile;
    }

    public TEnum Defined<TEnum>(TEnum value, string field) where TEnum : struct, System.Enum
    {
        Require(System.Enum.IsDefined(value), CombatAdmissionError.Unsupported, field);
        return value;
    }
}
