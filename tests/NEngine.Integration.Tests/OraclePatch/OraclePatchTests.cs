using System.Reflection;
using System.Text.Json;
using Xunit;
using static NEngine.Integration.Tests.OraclePatch.OraclePatchFixture;

namespace NEngine.Integration.Tests.OraclePatch;

[Collection("OraclePatch")]
public sealed class OraclePatchTests(OraclePatchFixture fixture)
{
    [Fact]
    public void IndependentIdentitiesPreserveApprovedBytesLicensesAndInternalMath()
    {
        var original = fixture.RawManifest.RootElement;
        var patched = fixture.PatchedManifest.RootElement;
        Assert.False(original.GetProperty("detMathPatched").GetBoolean());
        Assert.True(patched.GetProperty("detMathPatched").GetBoolean());
        Assert.Equal("d45e7547f6daba2a9d94707ac30d85b2e60b59c8", patched.GetProperty("commit").GetString());
        Assert.Equal(fixture.OriginalManifestHash, patched.GetProperty("raw_manifest_sha256").GetString());
        Assert.NotEqual(fixture.Raw.Location, fixture.Patched.Location);
        Assert.NotSame(fixture.Raw, fixture.Patched);
        Assert.Null(fixture.Raw.GetType("NEngine.Kernel.Determinism.DetMath"));
        Assert.Null(fixture.Patched.GetType("NEngine.Kernel.Determinism.CompiledSampleKey"));
        Assert.DoesNotContain(fixture.Patched.GetReferencedAssemblies(), a => a.Name == "NEngine.Kernel");
        var type = fixture.Patched.GetType("NEngine.Kernel.Determinism.DetMath")!;
        foreach (var method in new[] { "Sin", "Cos", "Atan2", "Acos", "Atan" })
            Assert.True(type.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.IsAssembly);
        var copied = patched.GetProperty("copied_math");
        Assert.Equal(10, copied.GetArrayLength());
        foreach (var entry in copied.EnumerateArray())
        {
            var source = Path.Combine(fixture.Root, entry.GetProperty("source").GetString()!);
            var target = Path.Combine(fixture.PatchedDirectory, entry.GetProperty("destination").GetString()!);
            Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(target));
            Assert.Equal(entry.GetProperty("sha256").GetString(), Hash(target));
            Assert.Equal(new FileInfo(target).Length, entry.GetProperty("bytes").GetInt64());
            Assert.Equal(40, entry.GetProperty("source_commit").GetString()!.Length);
            Assert.Equal(40, entry.GetProperty("source_blob").GetString()!.Length);
            var text = File.ReadAllText(source);
            if (text.Contains("Copyright (C)", StringComparison.Ordinal))
            {
                var copiedText = File.ReadAllText(target);
                Assert.Contains("Permission to use, copy, modify, and distribute", copiedText,
                    StringComparison.Ordinal);
                Assert.Contains("provided that this", copiedText, StringComparison.Ordinal);
                Assert.Contains("notice", copiedText, StringComparison.Ordinal);
            }
        }
        fixture.AssertRawUnchanged();
    }

    [Fact]
    public void RepeatedPatchAndBuildCheckTheWholeSetAndKeepIdenticalManifest()
    {
        var manifest = Path.Combine(fixture.PatchedDirectory, "ORACLE.json");
        var before = File.ReadAllBytes(manifest);
        RequireSuccess(fixture.Run("tools/oracle-patch.ps1"));
        RequireSuccess(fixture.Run("tools/oracle-patch.ps1"));
        Assert.Equal(before, File.ReadAllBytes(manifest));
        RequireSuccess(fixture.Run("tools/build-patched-oracle.ps1"));
        Assert.Equal(before, File.ReadAllBytes(manifest));
        RequireSuccess(fixture.Run("tools/oracle-patch.ps1", "-Action", "check", "-RequireOutputs"));
        fixture.AssertRawUnchanged();
    }

    [Theory]
    [InlineData("modified", "Patched identity/source set/hash changed")]
    [InlineData("mixed", "Patched identity/source set/hash changed")]
    [InlineData("extra", "Patched identity/source set/hash changed")]
    [InlineData("output", "Patched output set/hash changed")]
    public void ExistingPollutedOrMixedPatchIsRejectedAndNeverRepairedSilently(string kind, string error)
    {
        var candidate = CopyArtifact(fixture.PatchedDirectory, "patched-" + kind);
        var file = kind == "output" ? "bin/NEngine.Core.dll" : "src/src/NEngine.Core/Turrets.cs";
        var target = Path.Combine(candidate, file);
        if (kind == "mixed") File.Copy(Path.Combine(fixture.RawDirectory, file), target, overwrite: true);
        else if (kind == "extra") File.WriteAllText(Path.Combine(candidate, "src", "Unexpected.cs"), "class Extra;");
        else File.AppendAllText(target, "\nT105 pollution\n");
        var before = Hash(target);
        var result = fixture.Run("tools/oracle-patch.ps1", "-Destination", candidate);
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(error, result.Output, StringComparison.Ordinal);
        Assert.Equal(before, Hash(target));
        fixture.AssertRawUnchanged();
    }

    [Theory]
    [InlineData("source", "Raw sources differ from pinned frozen archive")]
    [InlineData("archive", "Wrong frozen archive SHA256")]
    [InlineData("identity", "Wrong raw oracle identity")]
    public void WrongRawSourceCannotProduceAPatch(string kind, string error)
    {
        var candidate = CopyArtifact(fixture.RawDirectory, "raw-" + kind);
        if (kind == "identity")
        {
            var file = Path.Combine(candidate, "ORACLE.json");
            File.WriteAllText(file, File.ReadAllText(file).Replace("\"detMathPatched\": false",
                "\"detMathPatched\": true", StringComparison.Ordinal));
        }
        else File.AppendAllText(Path.Combine(candidate, kind == "archive" ? "export.tar" :
            "src/src/NEngine.Core/Attributes.cs"), "\nT105 corruption\n");
        var destination = Path.Combine(fixture.Root, ".tools", "T105-rejections", "never-created-" + kind);
        var result = fixture.Run("tools/oracle-patch.ps1", "-Raw", candidate, "-Destination", destination);
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(error, result.Output, StringComparison.Ordinal);
        Assert.False(Directory.Exists(destination));
        fixture.AssertRawUnchanged();
    }

    [Fact]
    public void OriginalDestinationIsRejectedBeforeAnyWrites()
    {
        var result = fixture.Run("tools/oracle-patch.ps1", "-Destination", fixture.RawDirectory);
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Destination overlaps original/broad asset directory", result.Output, StringComparison.Ordinal);
        fixture.AssertRawUnchanged();
    }

    [Fact]
    public void UnimplementedAsinhRemainsExplicitAndPatchIsNotADifferentialReference()
    {
        var manifest = fixture.PatchedManifest.RootElement;
        Assert.False(manifest.GetProperty("usableAsDifferentialReference").GetBoolean());
        var remaining = manifest.GetProperty("blocking_remaining");
        Assert.Equal(1, remaining.GetArrayLength());
        Assert.Equal("TargetLocking.cs", remaining[0].GetProperty("path").GetString());
        Assert.Equal(19, remaining[0].GetProperty("line").GetInt32());
        Assert.Equal("Asinh", remaining[0].GetProperty("method").GetString());
        Assert.Equal(1, remaining[0].GetProperty("arity").GetInt32());
        var path = "src/src/NEngine.Core/TargetLocking.cs";
        var original = File.ReadAllBytes(Path.Combine(fixture.RawDirectory, path));
        var patched = File.ReadAllBytes(Path.Combine(fixture.PatchedDirectory, path));
        var start = remaining[0].GetProperty("start").GetInt32();
        var length = remaining[0].GetProperty("length").GetInt32();
        Assert.Equal("Math.Asinh", System.Text.Encoding.UTF8.GetString(original, start, length));
        Assert.Contains("Math.Asinh", System.Text.Encoding.UTF8.GetString(patched), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"op\":\"divide\",\"args\":[{\"value\":1},{\"value\":0}]}", "DIVIDE_BY_ZERO")]
    [InlineData("{\"op\":\"multiply\",\"args\":[{\"value\":1e308},{\"value\":1e308}]}", "NON_FINITE")]
    [InlineData("{\"op\":\"divide\",\"args\":[{\"value\":1,\"unit\":\"m\"}," +
        "{\"value\":0,\"unit\":\"s\"}]}", "DIVIDE_BY_ZERO")]
    [InlineData("{\"op\":\"divide\",\"args\":[{\"op\":\"unsupported\"}," +
        "{\"op\":\"divide\",\"args\":[{\"value\":1},{\"value\":0}]}]}", "RULE_UNSUPPORTED")]
    public void ActualOriginalAndPatchedAttributeFaultClassAndPriorityMatch(string expression, string code)
    {
        Exception Error(Assembly assembly)
        {
            var error = Assert.Throws<TargetInvocationException>(() => Evaluate(assembly, expression));
            return error.InnerException!;
        }
        var original = Error(fixture.Raw);
        var patched = Error(fixture.Patched);
        Assert.Equal("NEngine.Core.EngineException", original.GetType().FullName);
        Assert.Equal(original.GetType().FullName, patched.GetType().FullName);
        Assert.Equal(code, original.GetType().GetProperty("Code")!.GetValue(original));
        Assert.Equal(code, patched.GetType().GetProperty("Code")!.GetValue(patched));
        Assert.Equal(original.Message, patched.Message);
    }

    [Fact]
    public void ActualOriginalAndPatchedTurretConsumerAndSamplingAreCompared()
    {
        static double Chance(Assembly assembly, int index)
        {
            var settings = Activator.CreateInstance(assembly.GetType("NEngine.Core.TurretSettings")!,
                0.123, 400.0, 5000.0)!;
            var result = assembly.GetType("NEngine.Core.TurretMath")!.GetMethod("Chance")!
                .Invoke(null, [index * 1000.125, index / 63.0 * 0.4, 40.0 + index * 7, 1000.0, settings])!;
            return (double)result.GetType().GetProperty("HitChance")!.GetValue(result)!;
        }
        for (var i = 0; i < 64; i++) Ulp(Chance(fixture.Raw, i), Chance(fixture.Patched, i), $"turret {i}");
        var rawSample = fixture.Raw.GetType("NEngine.Core.TurretMath")!.GetMethod("Sample")!
            .CreateDelegate<Func<ulong, string, string, long, string, double>>();
        var patchedSample = fixture.Patched.GetType("NEngine.Core.TurretMath")!.GetMethod("Sample")!
            .CreateDelegate<Func<ulong, string, string, long, string, double>>();
        foreach (var ordinal in new[] { long.MinValue, 0L, long.MaxValue })
            Bits(rawSample(42, "中文/源", "ability\"", ordinal, "target"),
                patchedSample(42, "中文/源", "ability\"", ordinal, "target"));
    }

    private static object Evaluate(Assembly assembly, string expression)
    {
        var json = "{\"id\":\"T105\",\"objects\":[{\"id\":\"o\",\"kind\":\"ship\",\"attributes\":" +
            "{\"value\":{\"unit\":\"scalar\",\"base\":" + expression + "}}}]}";
        var documentType = assembly.GetType("NEngine.Core.AttributeDocument")!;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var document = JsonSerializer.Deserialize(json, documentType, options);
        var evaluatorType = assembly.GetType("NEngine.Core.AttributeEvaluator")!;
        var evaluator = Activator.CreateInstance(evaluatorType, document)!;
        return evaluatorType.GetMethod("Evaluate")!.Invoke(evaluator, ["o/value"])!;
    }

    private string CopyArtifact(string original, string name)
    {
        var destination = Path.Combine(fixture.Root, ".tools", "T105-rejections", name);
        Directory.CreateDirectory(destination);
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(original, "ORACLE.json")));
        foreach (var group in new[] { "source_files", "outputs" })
            foreach (var entry in manifest.RootElement.GetProperty(group).EnumerateObject())
            {
                var target = Path.Combine(destination, entry.Name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(original, entry.Name), target, overwrite: true);
            }
        File.Copy(Path.Combine(original, "ORACLE.json"), Path.Combine(destination, "ORACLE.json"), overwrite: true);
        return destination;
    }
}
