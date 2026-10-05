using System.Reflection;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification;

internal static class ConditionalFixture
{
    internal static StaticDataFixture Files(double raw = 0, double final = 0, string tail = "normal")
    {
        var files = NativeGraphFixture.Files(modifiers:
            [EffectFixture.Modifier("itemID", "ItemModifier", 7, 114, 56)]);
        NativeGraphFixture.Definitions(files, rows =>
        {
            rows.Add(InstanceFixture.Attribute(56)); rows.Add(InstanceFixture.Attribute(1795));
            if (tail == "fault") rows.Single(r => r["_key"]!.GetValue<int>() == 38)["minAttributeID"] = 596;
            if (tail == "cycle") rows.Single(r => r["_key"]!.GetValue<int>() == 38)["minAttributeID"] = 38;
            if (tail == "depth")
            {
                rows.Single(r => r["_key"]!.GetValue<int>() == 38)["minAttributeID"] = 9000;
                for (var i = 0; i < 128; i++)
                {
                    var row = InstanceFixture.Attribute(9000 + i); row["defaultValue"] = 1.0;
                    if (i < 127) row["minAttributeID"] = 9001 + i;
                    rows.Add(row);
                }
            }
        });
        NativeGraphFixture.SetAttributes(files, 20, (56, raw), (114, final), (38, 10), (1795, 2000));
        NativeGraphFixture.SetAttributes(files, 30, (161, 1));
        return files;
    }

    internal static EveNativeQualificationRoot[] Roots(string module = "module.gun2", string charge = "charge.gun2")
        => [new(module, 56), new(module, 38), new(charge, 161), new(module, 1795)];

    internal static AdmittedEveNativeQuery Query(EffectFixture f, EveNativeQualificationRoot[]? roots = null,
        StaticAttributeQuery[]? users = null, EveNativeReloadRootSpan[]? spans = null)
    {
        var admitted = EveNativeQualificationRootAdmission.AdmitWithReloadSpans(f.Plan,
            roots ?? [.. Roots(), new("ship", 37)], spans ?? [new(0, "module.gun2", "charge.gun2")]);
        Assert.Null(admitted.Error);
        var expansion = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.gun2", 9000);
        Assert.Null(expansion.Error);
        var result = EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data, [expansion.Expansion!],
            users ?? [new("ship", 37)], admitted.Plan!);
        Assert.Null(result.Error);
        Assert.Same(expansion.Expansion, result.Query!.Expansions[0]);
        Assert.Same(admitted.Plan, result.Query.QualificationRootPlan);
        return result.Query;
    }

    internal static void Resolve(EveNativeQualificationSession s, EveNativeQualificationRead selector)
    {
        try
        {
            typeof(EveNativeQualificationSession).GetMethod("ResolveReloadSpan",
                BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(s, [selector]);
        }
        catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException)
        { throw error.InnerException; }
    }

    internal static object Backend(EveNativeQualificationSession s) => typeof(EveNativeQualificationSession)
        .GetField("conditional", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(s)!;

    internal static AttributeState State(EveNativeQualificationSession s)
    {
        var backend = Backend(s);
        return (AttributeState)backend.GetType().GetField("state",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(backend)!;
    }

    internal static void Drain(EveNativeQualificationSession s)
    {
        while (s.HasNextQualificationRoot)
        {
            var read = s.ReadNextQualificationRoot();
            if (read.Key.Attribute == 56 && read.Status == EveNativeQualificationStatus.Completed) Resolve(s, read);
        }
    }

    internal static void Bits(double? expected, double? actual) => Assert.Equal(
        expected is double e ? BitConverter.DoubleToInt64Bits(e) : (long?)null,
        actual is double a ? BitConverter.DoubleToInt64Bits(a) : (long?)null);
}
