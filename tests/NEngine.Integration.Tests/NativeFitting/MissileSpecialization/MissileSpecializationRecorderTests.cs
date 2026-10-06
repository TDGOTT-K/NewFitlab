using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

public sealed class MissileSpecializationRecorderTests
{
    [Fact]
    public void Completed_case_does_not_persist_repeated_snapshots()
    {
        using var fixture = new MissileSpecializationFixture("recording-success", InstanceFixture.Control(),
            InstanceFixture.BasicRequest());
        fixture.Write("native-plan.json", fixture.Plan);
        fixture.WriteReference("public-result.json", new { absent = (string?)null, bits = -0.0 });
        fixture.Complete();
        fixture.Dispose();
        Assert.False(File.Exists(Path.Combine(fixture.DirectoryPath, "native-data.json")));
        Assert.False(File.Exists(Path.Combine(fixture.DirectoryPath, "native-records.json")));
        Assert.False(File.Exists(Path.Combine(fixture.DirectoryPath, "public-result.json")));
        Assert.False(Directory.Exists(Path.Combine(fixture.DirectoryPath, "original")));
        Assert.False(Directory.Exists(Path.Combine(fixture.DirectoryPath, "derived")));
    }

    [Fact]
    public void Assertion_failure_retains_exact_inputs_and_losslessly_restorable_native_output()
    {
        var fixture = new MissileSpecializationFixture("recording-failure", InstanceFixture.Control(),
            InstanceFixture.BasicRequest());
        var original = MissileSpecializationReference.Serialize(fixture.Plan);
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
        {
            using (fixture)
            {
                fixture.Write("native-plan.json", fixture.Plan);
                fixture.WriteReference("public-result.json", new { bits = -0.0 });
                Assert.Fail("Synthetic assertion failure exercises the complete failure recorder.");
                fixture.Complete();
            }
        });
        byte[] Load(string name) => File.ReadAllBytes(Path.Combine(fixture.DirectoryPath, name));
        Assert.Equal(fixture.Input, Load("derived-request.json"));
        Assert.Equal(fixture.Files.ManifestBytes, Load("derived-manifest.json"));
        foreach (var (path, bytes) in fixture.Files.Content) Assert.Equal(bytes, Load("derived/files/" + path));
        Assert.Equal(original, MissileSpecializationNativeEvidence.Restore(Load("native-plan.json"),
            Path.GetFileName(fixture.DirectoryPath), Load));
        Assert.Equal(MissileSpecializationReference.Serialize(new { bits = -0.0 }), Load("public-result.json"));
    }

    [Fact]
    public void Identity_checks_run_without_materializing_data_and_record_snapshots()
    {
        var files = InstanceFixture.Control();
        var data = files.Admit();
        var saved = new Dictionary<string, byte[]>();
        var evidence = new MissileSpecializationNativeEvidence(data, "identity", saved.Add);
        evidence.Validate(new { Data = data, Record = data.Records[0] });
        Assert.Empty(saved);
        var other = files.Admit();
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => evidence.Validate(other));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => evidence.Validate(other.Records[0]));
        Assert.Empty(saved);
    }
}
