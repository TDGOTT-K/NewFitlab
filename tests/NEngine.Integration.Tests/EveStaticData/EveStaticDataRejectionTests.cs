using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.EveStaticData;

public sealed class EveStaticDataRejectionTests
{
    [Theory]
    [InlineData("format")]
    [InlineData("commit")]
    [InlineData("build")]
    [InlineData("archive")]
    [InlineData("manifest")]
    public void EveryExpectedBindingComponentIsEnforced(string field)
    {
        var f = new StaticDataFixture(true);
        var binding = field switch
        {
            "format" => f.Binding with { Format = "other" },
            "commit" => f.Binding with { SourceCommit = new('0', 40) },
            "build" => f.Binding with { BuildNumber = 1 },
            "archive" => f.Binding with { OfficialArchiveSha256 = new('0', 64) },
            _ => f.Binding with { ManifestSha256 = new('0', 64) },
        };
        Reject(EveStaticDataAdmission.Compile(f.ManifestBytes, f.Files, binding), EveStaticDataFailure.Identity);
    }

    [Theory]
    [InlineData("format")]
    [InlineData("sourceCommit")]
    [InlineData("officialArchiveSha256")]
    [InlineData("sourceManifestSha256")]
    [InlineData("subsetSha256")]
    public void ManifestIdentityCannotBeSubstituted(string field)
    {
        var f = new StaticDataFixture(true); f.Manifest[field] = "wrong"; f.RehashManifest(false);
        Reject(f.Compile(), EveStaticDataFailure.Identity);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("duplicate")]
    [InlineData("manifest-missing")]
    [InlineData("manifest-duplicate")]
    [InlineData("manifest-unknown")]
    public void ExactUniqueFileSetIsRequired(string change)
    {
        var f = new StaticDataFixture(true); var files = f.Files; var entries = f.Manifest["files"]!.AsArray();
        switch (change)
        {
            case "missing": files.RemoveAt(0); break;
            case "extra": files.Add(new("unknown.jsonl", new byte[0])); break;
            case "duplicate": files[^1] = files[0]; break;
            case "manifest-missing": entries.RemoveAt(0); break;
            case "manifest-duplicate": entries[^1] = entries[0]!.DeepClone(); break;
            case "manifest-unknown": entries[0]!["path"] = "../other/provenance.json"; break;
        }
        f.RehashManifest();
        Reject(EveStaticDataAdmission.Compile(f.ManifestBytes, files, f.Binding), EveStaticDataFailure.FileSet);
    }

    [Theory]
    [InlineData("bytes")]
    [InlineData("sha256")]
    [InlineData("gitBlob")]
    [InlineData("actual-bytes")]
    public void EachOriginalFileIdentityIsChecked(string change)
    {
        var f = new StaticDataFixture(true); var file = f.Manifest["files"]![1]!;
        if (change == "actual-bytes") f.Content[StaticDataFixture.MainPath("types")][0] ^= 1;
        else
        {
            file[change] = change == "bytes" ? JsonValue.Create(1) : JsonValue.Create("wrong");
            f.RehashManifest();
        }
        var error = Reject(f.Compile(), EveStaticDataFailure.FileIntegrity);
        Assert.Equal(StaticDataFixture.MainPath("types"), error.Path);
    }

    [Theory]
    [InlineData("buildNumber")]
    [InlineData("originalArchiveSha256")]
    [InlineData("records")]
    [InlineData("sha256")]
    [InlineData("tables")]
    [InlineData("ids")]
    [InlineData("table")]
    public void ProvenanceIsCheckedBeyondManifestHashes(string field)
    {
        var f = new StaticDataFixture(true);
        var family = field == "ids" ? "dogma-bounds-3503375"
            : field == "table" ? "online-limit-3503375" : "eve-static-3503375";
        var path = "tests/fixtures/" + family + "/provenance.json";
        var prov = JsonNode.Parse(f.Content[path])!;
        switch (field)
        {
            case "buildNumber": prov[field] = 1; break;
            case "originalArchiveSha256": prov[field] = "wrong"; break;
            case "records": prov["tables"]!["types"]![field] = 999; break;
            case "sha256": prov["tables"]!["types"]![field] = "wrong"; break;
            case "tables": prov[field]!.AsObject().Remove("types"); break;
            case "ids": prov[field]!.AsArray().Add(0); break;
            case "table": prov[field] = "groups"; break;
        }
        f.Content[path] = Encoding.UTF8.GetBytes(prov.ToJsonString()); f.Seal(false);
        Assert.Equal(path, Reject(f.Compile(), EveStaticDataFailure.Provenance).Path);
    }

    [Theory]
    [InlineData("types", "groupID")]
    [InlineData("groups", "categoryID")]
    [InlineData("dogmaAttributes", "unitID")]
    [InlineData("dogmaAttributes", "minAttributeID")]
    [InlineData("dogmaAttributes", "maxAttributeID")]
    [InlineData("dogmaEffects", "dischargeAttributeID")]
    [InlineData("dogmaEffects", "durationAttributeID")]
    [InlineData("dogmaEffects", "rangeAttributeID")]
    [InlineData("dogmaEffects", "falloffAttributeID")]
    [InlineData("dogmaEffects", "trackingSpeedAttributeID")]
    public void EveryCoreTopLevelReferenceMustExist(string table, string field)
    {
        var f = new StaticDataFixture(true); var row = f.Row(table); row[field] = 999999;
        f.Row(table, row); f.Seal();
        var error = Reject(f.Compile(), EveStaticDataFailure.MissingReference);
        Assert.Equal(StaticDataFixture.MainPath(table), error.Path);
        Assert.Equal(1, error.Line); Assert.Equal(0, error.Id); Assert.Equal(field, error.Field);
    }

    [Theory]
    [InlineData("modifiedAttributeID")]
    [InlineData("modifyingAttributeID")]
    [InlineData("skillTypeID")]
    [InlineData("groupID")]
    [InlineData("effectID")]
    public void EveryDeclaredModifierReferenceMustExist(string field)
    {
        var f = new StaticDataFixture(true); var row = f.Row("dogmaEffects");
        row["modifierInfo"]![1]![field] = 999999; f.Row("dogmaEffects", row); f.Seal();
        var error = Reject(f.Compile(), EveStaticDataFailure.MissingReference);
        Assert.Equal("modifierInfo[1]." + field, error.Field);
        Assert.Equal(StaticDataFixture.MainPath("dogmaEffects"), error.Path); Assert.Equal(0, error.Id);
    }

    [Theory]
    [InlineData("type")]
    [InlineData("attribute")]
    [InlineData("effect")]
    public void TypeDogmaReferencesMustExist(string field)
    {
        var f = new StaticDataFixture(true); var row = f.Row("typeDogma");
        if (field == "type") row["_key"] = 999999;
        else row[field == "attribute" ? "dogmaAttributes" : "dogmaEffects"]![0]!
            [field == "attribute" ? "attributeID" : "effectID"] = 999999;
        f.Row("typeDogma", row); f.Seal();
        var error = Reject(f.Compile(), EveStaticDataFailure.MissingReference);
        Assert.Equal(StaticDataFixture.MainPath("typeDogma"), error.Path); Assert.Equal(1, error.Line);
    }

    [Theory]
    [InlineData("dogmaAttributes")]
    [InlineData("dogmaEffects")]
    public void DuplicateAssignmentsAreRejectedEvenWhenEqual(string array)
    {
        var f = new StaticDataFixture(true); var row = f.Row("typeDogma");
        row[array]!.AsArray().Add(row[array]![0]!.DeepClone()); f.Row("typeDogma", row); f.Seal();
        Assert.Contains("[1]", Reject(f.Compile(), EveStaticDataFailure.DuplicateAssignment).Field);
    }

    internal static EveStaticDataError Reject(EveStaticDataResult result, EveStaticDataFailure expected)
    {
        Assert.False(result.Succeeded); Assert.Null(result.Data);
        var error = Assert.IsType<EveStaticDataError>(result.Error); Assert.Equal(expected, error.Category);
        Assert.NotEmpty(error.Path); Assert.NotEmpty(error.Detail); return error;
    }
}
