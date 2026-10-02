using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.EveStaticData;

public sealed class EveStaticDataSchemaTests
{
    [Theory]
    [InlineData("[]", EveStaticDataFailure.Schema)]
    [InlineData("null", EveStaticDataFailure.Schema)]
    [InlineData("{", EveStaticDataFailure.Json)]
    [InlineData("{\"_key\":-1}", EveStaticDataFailure.Schema)]
    [InlineData("{\"_key\":0.5}", EveStaticDataFailure.Schema)]
    [InlineData("{\"_key\":2147483648}", EveStaticDataFailure.Schema)]
    [InlineData("{\"_key\":\"0\"}", EveStaticDataFailure.Schema)]
    [InlineData("{\"_key\":0,\"_key\":0}", EveStaticDataFailure.DuplicateField)]
    [InlineData("{\"_key\":0,\"extra\":{\"x\":1,\"x\":1}}", EveStaticDataFailure.DuplicateField)]
    [InlineData("{\"_key\":0,\"extra\":1e400}", EveStaticDataFailure.NonFinite)]
    public void InvalidRecordJsonHasLocatedRejection(string raw, EveStaticDataFailure category)
    {
        var f = new StaticDataFixture(true); f.Set("types", "\n \t\r\n" + raw + "\n"); f.Seal();
        var error = EveStaticDataRejectionTests.Reject(f.Compile(), category);
        Assert.Equal(StaticDataFixture.MainPath("types"), error.Path); Assert.Equal(3, error.Line);
    }

    [Theory]
    [InlineData("types", "name", "null")]
    [InlineData("types", "name", "{\"en\":null}")]
    [InlineData("types", "published", "1")]
    [InlineData("types", "mass", "null")]
    [InlineData("types", "groupID", "-1")]
    [InlineData("groups", "categoryID", "0.5")]
    [InlineData("dogmaAttributes", "name", "null")]
    [InlineData("dogmaAttributes", "stackable", "null")]
    [InlineData("dogmaAttributes", "unitID", "null")]
    [InlineData("dogmaAttributes", "defaultValue", "null")]
    [InlineData("dogmaAttributes", "minAttributeID", "null")]
    [InlineData("dogmaAttributes", "maxAttributeID", "0.5")]
    [InlineData("dogmaEffects", "modifierInfo", "null")]
    [InlineData("dogmaEffects", "modifierInfo", "[null]")]
    [InlineData("dogmaEffects", "effectCategoryID", "-1")]
    [InlineData("typeDogma", "dogmaAttributes", "null")]
    [InlineData("typeDogma", "dogmaEffects", "{}")]
    [InlineData("typeDogma", "dogmaAttributes", "[1]")]
    [InlineData("typeDogma", "dogmaAttributes", "[{\"attributeID\":0,\"value\":null}]")]
    [InlineData("typeDogma", "dogmaEffects", "[{\"effectID\":0,\"isDefault\":null}]")]
    public void WrongKindsAndExplicitNullAreNotMissingFields(string table, string field, string value)
    {
        var f = new StaticDataFixture(true); var row = f.Row(table); row[field] = JsonNode.Parse(value);
        f.Row(table, row); f.Seal();
        var error = EveStaticDataRejectionTests.Reject(f.Compile(), EveStaticDataFailure.Schema);
        Assert.Equal(StaticDataFixture.MainPath(table), error.Path); Assert.Equal(0, error.Id);
        Assert.StartsWith(field, error.Field, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("stackable")]
    [InlineData("name")]
    public void RequiredAttributeFieldsCannotBeOmitted(string field)
    {
        var f = new StaticDataFixture(true); var row = f.Row("dogmaAttributes"); row.Remove(field);
        f.Row("dogmaAttributes", row); f.Seal();
        Assert.Equal(field, EveStaticDataRejectionTests.Reject(f.Compile(), EveStaticDataFailure.Schema).Field);
    }

    [Theory]
    [InlineData("operation", "null")]
    [InlineData("operation", "0.5")]
    [InlineData("operation", "2147483648")]
    [InlineData("func", "null")]
    [InlineData("domain", "1")]
    [InlineData("modifiedAttributeID", "null")]
    public void DeclaredModifierFieldsHaveExactSchema(string field, string value)
    {
        var f = new StaticDataFixture(true); var row = f.Row("dogmaEffects");
        row["modifierInfo"]![1]![field] = JsonNode.Parse(value); f.Row("dogmaEffects", row); f.Seal();
        Assert.Equal("modifierInfo[1]." + field,
            EveStaticDataRejectionTests.Reject(f.Compile(), EveStaticDataFailure.Schema).Field);
    }

    [Fact]
    public void BadUtf8AndDuplicateManifestFieldsAreRejected()
    {
        var f = new StaticDataFixture(true); f.Content[StaticDataFixture.MainPath("types")] = [0xff]; f.Seal();
        Assert.Equal("utf8", EveStaticDataRejectionTests.Reject(f.Compile(), EveStaticDataFailure.Json).Field);
        f = new(true);
        var json = Encoding.UTF8.GetBytes("{\"format\":\"duplicate\"," + Encoding.UTF8.GetString(f.ManifestBytes)[1..]);
        var binding = StaticDataFixture.Expected(json);
        var result = EveStaticDataAdmission.Compile(json, f.Files, binding);
        Assert.Equal("format", EveStaticDataRejectionTests.Reject(result, EveStaticDataFailure.DuplicateField).Field);
    }
}
