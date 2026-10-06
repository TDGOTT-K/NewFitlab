using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

public sealed class NullifierMetadataTests
{
    internal const string Message = "Exact conventional nullifier source metadata required.";
    internal static readonly string[] Fields = ["name", "effectCategoryID", "durationAttributeID",
        "dischargeAttributeID", "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat",
        "isAssistance", "isOffensive", "isWarpSafe", "rangeAttributeID", "falloffAttributeID"];

    public static IEnumerable<object[]> Metadata()
    {
        foreach (var field in Fields) foreach (var active in new[] { false, true }) yield return [field, active];
    }

    [Theory]
    [MemberData(nameof(Metadata))]
    public void Exact_signature_is_validated_before_inactive_and_before_bad_attributes(string field, bool active)
        => new NullifierFixture(active: active).Check(f =>
        {
            f.Edit("dogmaEffects", 8117, r =>
            {
                if (field == "name") r[field] = "wrong";
                else if (Fields.ToList().IndexOf(field) is >= 4 and <= 10)
                    r[field] = field == "isWarpSafe" ? false : true;
                else r[field] = 73;
            });
            f.Edit("typeDogma", f.Type, r => NullifierAttributeTests.Attribute(r, 6)["value"] = -1d);
            NullifierSourceReference.Failure(f, "NULLIFIER_METADATA", Message, "effects[8117]");
        });

    [Theory]
    [InlineData("domain")] [InlineData("func")] [InlineData("modifyingAttributeID")]
    [InlineData("modifiedAttributeID")] [InlineData("operation")] [InlineData("extra")]
    [InlineData("empty")] [InlineData("duplicate")]
    public void Complete_canonical_modifier_rejects_each_changed_or_extra_member(string field)
        => new NullifierFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 8117, r =>
            {
                var modifiers = r["modifierInfo"]!.AsArray(); var modifier = modifiers[0]!;
                if (field == "empty") modifiers.Clear();
                else if (field == "duplicate") modifiers.Add(modifier.DeepClone());
                else if (field is "domain" or "func") modifier[field] = "wrong";
                else modifier[field] = 1;
            });
            NullifierSourceReference.Failure(f, "NULLIFIER_METADATA", Message, "effects[8117]", true);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Nondefault_is_a_preinactive_metadata_failure(bool active)
        => new NullifierFixture(active: active).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 8117)!["isDefault"] = false);
            NullifierSourceReference.Failure(f, "NULLIFIER_METADATA", Message, "effects[8117]", true);
        });

    [Fact]
    public void Missing_direct_sourced_skill_is_a_metadata_failure()
        => new NullifierFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r =>
            {
                var values = r["dogmaAttributes"]!.AsArray();
                foreach (var a in values.Where(a => a!["attributeID"]!.GetValue<int>() == 182).ToArray())
                    values.Remove(a);
            });
            NullifierSourceReference.Failure(f, "NULLIFIER_METADATA", Message, "effects[8117]", true);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Wrong_module_group_is_not_opened_by_a_canonical_modifier(bool active)
        => new NullifierFixture(active: active).Check(f =>
        {
            f.IncludeGroup(315); f.Edit("types", f.Type, r => r["groupID"] = 315);
            NullifierSourceReference.Failure(f, "NULLIFIER_METADATA", Message, "effects[8117]", true);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Overheat_source_rejection_and_public_Project_input_failure_remain_distinct(bool active)
        => new NullifierFixture(active: active, hot: true).Check(f =>
        {
            NullifierSourceReference.Failure(f, "NULLIFIER_METADATA", Message, "effects[8117]");
            var store = f.Store(); var request = Wire.Parse<EveFitRequest>(
                System.Text.Encoding.UTF8.GetString(f.Input));
            foreach (var compile in new[] { false, true })
            {
                var error = Assert.Throws<EngineException>(() =>
                {
                    var engine = new EveFitting(store, useAnalysisCache: false);
                    if (compile) engine.Compile(request); else engine.Analyze(request);
                });
                Assert.Equal("NULLIFIER_INPUT", error.Code);
                Assert.Equal("Unscripted cold nullifier required.", error.Message);
                Assert.Null(error.Details); Assert.Null(error.Issues);
            }
        });

    [Fact]
    public void Missing_real_prerequisite_preserves_global_first_error_and_all_ordered_coverage()
        => new NullifierFixture().Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3455");
            f.Edit("dogmaEffects", 8117, r => r["name"] = "wrong");
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            NullifierComparisons.Coverage(reference.Analysis, actual);
            var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.nullifier" && c.EffectId == 8117);
            Assert.Equal("NULLIFIER_METADATA", row.Error!.Code); Assert.Equal(Message, row.Error.Declaration!.Detail);
            Assert.Same(f.Data.Effects.Single(e => e.Record.Id == 8117).Record, row.Error.Declaration.Source);
        });
}
