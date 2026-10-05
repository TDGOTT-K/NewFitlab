using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output.EmptyDroneBay;

public sealed class EmptyDroneBayLegacyBytesTests
{
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void Original_scope_full_bytes_match_independently_recorded_main_baseline(int scope)
    {
        var data = EmptyDroneFixture.Files("natural", new System.Text.Json.Nodes.JsonArray()).Admit();
        var input = MixedTailCases.Input(new("gun-missile"));
        var instances = EveFitInstanceAdmission.Compile(input, data); Assert.True(instances.Succeeded);
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances.Plan!);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(instances.Plan!, data);
        Assert.True(app.Succeeded);
        var planning = scope switch
        {
            0 => EveOrdinaryQualificationPlanning.Create(app),
            1 => EveOrdinaryQualificationPlanning.CreateWithGroups(app),
            2 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, charge),
            3 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(app, charge),
            4 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(app, charge),
            _ => EveOrdinaryQualificationPlanning.CreateWithGroupsWeaponTailsAndEmptyDroneResources(app, charge),
        };
        Assert.True(planning.Succeeded);
        var graph = EveNativeGraphAdmission.CompileExpandedQualified(instances.Plan!, data, app.Plan!.Expansions,
            [new NEngine.Admission.Static.StaticAttributeQuery("ship", 49), new("ship", 48)], planning.Plan!.RootPlan);
        Assert.True(graph.Succeeded);
        var plain = graph.Query!.BeginQualifiedEvaluation(); var explaining = graph.Query.BeginQualifiedExplanation();
        var qualification = EveOrdinaryQualification.Consume(planning.Plan, plain);
        var explainedQualification = EveOrdinaryQualification.Consume(planning.Plan, explaining);
        Assert.Equal(scope, (int)qualification.Scope); Assert.Equal(scope, (int)explainedQualification.Scope);
        Assert.True(qualification.PermitsUserReads); Assert.True(explainedQualification.PermitsUserReads);
        var value = (EveNativeStaticResult)Container(false, plain.CompleteUserEvaluation(true), qualification);
        var explanation = (EveNativeStaticExplanationResult)Container(true,
            explaining.CompleteUserExplanation(true), explainedQualification);
        OutputModelAssertions.Check(new(value, explanation));
        byte[][] outputs = [EveOrdinaryStaticOutput.Serialize(value),
            EveOrdinaryStaticExplanationOutput.Serialize(explanation),
            EveNativeStaticOutput.Serialize(value), EveNativeStaticExplanationOutput.Serialize(explanation)];
        var directory = Path.Combine(StaticDataFixture.Root, "docs/requests/T175/legacy-bytes", scope.ToString(),
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        for (var i = 0; i < outputs.Length; i++) File.WriteAllBytes(Path.Combine(directory, i + ".json"), outputs[i]);
        File.WriteAllText(Path.Combine(directory, "hashes.json"),
            JsonSerializer.Serialize(outputs.Select(StaticDataFixture.Hash)));
        // Complete original bytes recorded on 27983caa before consuming any Scope6 implementation.
        var path = Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Output/EmptyDroneBay/LegacyBytes.zip");
        Assert.Equal("65f935ac862ec009ab4f6ab8be31b56d41581796b0189cd49e67173d14142a3d",
            StaticDataFixture.Hash(File.ReadAllBytes(path)));
        using var archive = ZipFile.OpenRead(path);
        for (var i = 0; i < outputs.Length; i++)
        {
            var prefix = "legacy-bytes/" + scope + "/";
            var entry = archive.Entries.Single(e => e.FullName.Replace('\\', '/').StartsWith(prefix,
                StringComparison.Ordinal) && Path.GetFileName(e.FullName) == i + ".json");
            using var stream = entry.Open(); using var expected = new MemoryStream(); stream.CopyTo(expected);
            Assert.Equal(expected.ToArray(), outputs[i]);
        }

        object Container(bool explain, object completed, EveOrdinaryQualificationResult result)
        {
            var type = explain ? typeof(EveNativeStaticExplanationResult) : typeof(EveNativeStaticResult);
            Type[] signature = [typeof(EveFitInstanceResult), typeof(EveNativeGraphAdmissionResult),
                explain ? typeof(EveNativeQueryExplanation) : typeof(EveNativeQueryEvaluation),
                typeof(EveOrdinaryEffectResult), typeof(EveOrdinaryQualificationPlanningResult),
                typeof(EveOrdinaryQualificationResult), typeof(EveOrdinaryChargeResult)];
            return type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, signature, null)!
                .Invoke([instances, graph, completed, app, planning, result, charge]);
        }
    }
}
