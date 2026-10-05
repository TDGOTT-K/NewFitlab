using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponReloadProjection;

// Local rule fixture. Final and tail use separate queries over the same admitted instance plan.
// This is not a conditional Host trace or evidence of the final->flight->reload session bridge.
internal sealed class ReloadNumericFixture : IDisposable
{
    private readonly EffectFixture fixture;
    internal EveOrdinaryCompletedWeaponCheck Final { get; }
    internal EveNativeQualificationSession Tail { get; }
    internal EveNativeQualificationRead[] Reads { get; }
    internal EveOrdinaryWeaponReloadInputs Inputs { get; }

    internal ReloadNumericFixture(double capacity = 0.3, double volume = 0.1, double reloadMs = 5000,
        bool explain = false, bool missile = false)
    {
        var files = FinalWeaponFixture.Files(missile);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        foreach (var (id, unit) in new[] { (38, 9), (161, 9), (1795, 101) })
        {
            var row = definitions.SingleOrDefault(a => a["_key"]!.GetValue<int>() == id);
            if (row is null) { row = InstanceFixture.Attribute(id, unit); definitions.Add(row); }
            else row["unitID"] = unit;
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        if (units.All(u => u["_key"]!.GetValue<int>() != 9))
            units.Add(new JsonObject { ["_key"] = 9, ["name"] = "m3" });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        Value(files, 20, 38, capacity); Value(files, 30, 161, volume); Value(files, 20, 1795, reloadMs);
        fixture = new(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(fixture);
        var query = Query(plan);
        var finalSession = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, finalSession);
        Assert.True(result.IsComplete); Final = Assert.Single(result.CompletedWeaponChecks);
        var module = Final.Pair.Module.Id; var charge = Final.Pair.Charge.Id;
        var rootAdmission = EveNativeQualificationRootAdmission.Admit(fixture.Plan,
            [new(module, 38), new(charge, 161), new(module, 1795), new(module, 51)]);
        Assert.Null(rootAdmission.Error);
        var tailQuery = Query(plan, roots: rootAdmission.Plan);
        Tail = explain ? tailQuery.BeginQualifiedExplanation() : tailQuery.BeginQualifiedEvaluation();
        Reads = [Tail.ReadNextQualificationRoot(), Tail.ReadNextQualificationRoot(), Tail.ReadNextQualificationRoot()];
        for (var i = 0; i < Reads.Length; i++)
        {
            var read = Reads[i];
            Assert.Equal(EveNativeQualificationStatus.Completed, read.Status);
            Assert.Equal(i, read.ReadIndex); Assert.NotNull(read.Slot); Assert.NotNull(read.Value);
            Assert.Equal(i == 2 ? 101 : 9, read.Source.Unit!.Record.Id);
            Assert.Same(fixture.Plan.Instances.Single(item => item.Id == read.Key.Item), read.Source.Item);
            Assert.Same(fixture.Plan.Definitions.Single(d => d.Record.Id == read.Key.Attribute),
                read.Source.Definition);
            Assert.Same(read.Source.Item.Attributes[read.Key.Attribute], read.Source.ExplicitValue);
            Assert.Same(read.Source.ExplicitValue!.Source, read.Source.BaseSource);
            Assert.Equal(read.Source.ExplicitValue.Origin, read.Source.Origin);
        }
        Inputs = Bind(Final, Reads);
    }

    internal static EveOrdinaryWeaponReloadInputs Bind(EveOrdinaryCompletedWeaponCheck final,
        EveNativeQualificationRead[] reads)
        => (EveOrdinaryWeaponReloadInputs)Constructor(typeof(EveOrdinaryWeaponReloadInputs))
            .Invoke([final, reads[0], reads[1], reads[2]]);

    // Scalar boundary controls only: retain the real pair/reads, substitute final numeric fields explicitly.
    // These synthetic final rows do not assert that the ordinary producer admits negative/nonfinite finals.
    internal EveOrdinaryWeaponReloadInputs Scalars(double damage, double cycle)
    {
        var final = (EveOrdinaryCompletedWeaponCheck)Constructor(typeof(EveOrdinaryCompletedWeaponCheck))
            .Invoke([Final.PairPlan, Final.Components.ToArray(), cycle, damage, Final.Turret, Final.Missile,
                Final.Reads.ToList()]);
        return Bind(final, Reads);
    }

    private static ConstructorInfo Constructor(Type type)
        => Assert.Single(type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic));

    public void Dispose() => fixture.Dispose();
}
