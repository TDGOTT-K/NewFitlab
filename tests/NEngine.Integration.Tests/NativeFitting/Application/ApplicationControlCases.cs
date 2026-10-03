using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public enum ApplicationControl
{
    IdentityMismatch, SameIdentityObject, SameEffectDifferentSource, DuplicateReference,
    MissingDogma, EmptyEffects, AbsentPilotState, MarkerBeforeGate, SkillBeforeOperation,
    ValidateBeforeInactive, CategoryZeroOffline, CategoryTwoDefault, CategoryTwoNonDefault,
    CategoryOneDefault, CategoryOneNonDefault, HotDeclaration, UnknownCategory, UnknownMetadata,
    EmptyAdapter, LaterDeclarationFailure, ChangedLegalTuple, MissingRequiredFields,
    OwnershipAndPending, JumpPortal,
}

internal static class ApplicationControlCases
{
    internal static bool Caracal(ApplicationControl name) => name is ApplicationControl.CategoryOneDefault
        or ApplicationControl.CategoryOneNonDefault or ApplicationControl.LaterDeclarationFailure;

    internal static void Change(ApplicationControl name, StaticDataFixture files, JsonObject request)
    {
        switch (name)
        {
            case ApplicationControl.IdentityMismatch:
                ApplicationFixture.Row(files, "typeDogma", 587, row =>
                {
                    var value = row["dogmaAttributes"]!.AsArray()
                        .Single(a => a!["attributeID"]!.GetValue<int>() == 37)!;
                    value["value"] = value["value"]!.GetValue<double>() + 1;
                });
                break;
            case ApplicationControl.SameEffectDifferentSource:
                ApplicationFixture.References(files, 520, rows => rows.Add(
                    new JsonObject { ["effectID"] = 5779, ["isDefault"] = false }));
                break;
            case ApplicationControl.DuplicateReference:
                ApplicationFixture.References(files, 587, rows => rows.Add(rows[1]!.DeepClone()));
                break;
            case ApplicationControl.MissingDogma:
                ApplicationFixture.Row(files, "typeDogma", 587, _ => { }, remove: true);
                break;
            case ApplicationControl.EmptyEffects:
                ApplicationFixture.References(files, 587, rows => rows.Clear());
                break;
            case ApplicationControl.MarkerBeforeGate:
                ApplicationFixture.Modules(request, "online", false);
                ApplicationFixture.Row(files, "dogmaEffects", 16, row => row["effectCategoryID"] = 4);
                break;
            case ApplicationControl.ValidateBeforeInactive:
                ReplaceActivation(files, 2670);
                break;
            case ApplicationControl.CategoryZeroOffline:
                ApplicationFixture.Modules(request, "online", false);
                break;
            case ApplicationControl.CategoryTwoDefault:
            case ApplicationControl.CategoryOneDefault:
                ApplicationFixture.Modules(request, "active", true);
                break;
            case ApplicationControl.CategoryTwoNonDefault:
            case ApplicationControl.CategoryOneNonDefault:
                ApplicationFixture.Modules(request, "active", true);
                ApplicationFixture.References(files, Caracal(name) ? 501 : 484, rows =>
                    rows.Single(r => r!["effectID"]!.GetValue<int>() == (Caracal(name) ? 101 : 34))!
                        ["isDefault"] = false);
                break;
            case ApplicationControl.HotDeclaration:
                ApplicationFixture.Modules(request, "overheated", true);
                break;
            case ApplicationControl.UnknownCategory:
                ApplicationFixture.Row(files, "dogmaEffects", 34, row => row["effectCategoryID"] = 99);
                break;
            case ApplicationControl.UnknownMetadata:
                ApplicationFixture.Row(files, "dogmaEffects", 89, row => row["disallowAutoRepeat"] = true);
                break;
            case ApplicationControl.EmptyAdapter:
                ApplicationFixture.Row(files, "dogmaEffects", 89, row => row["modifierInfo"] = new JsonArray());
                break;
            case ApplicationControl.LaterDeclarationFailure:
                ApplicationFixture.Row(files, "dogmaEffects", 5131, row =>
                {
                    ApplicationFixture.Modifier(row, 2)["operation"] = 8;
                    ApplicationFixture.Modifier(row, 2).Remove("modifiedAttributeID");
                });
                break;
            case ApplicationControl.ChangedLegalTuple:
                ApplicationFixture.Row(files, "dogmaEffects", 89,
                    row => ApplicationFixture.Modifier(row)["operation"] = 2);
                break;
            case ApplicationControl.MissingRequiredFields:
                ApplicationFixture.Row(files, "dogmaEffects", 89, row =>
                {
                    ApplicationFixture.Modifier(row).Remove("groupID");
                    ApplicationFixture.Modifier(row).Remove("modifiedAttributeID");
                });
                break;
            case ApplicationControl.JumpPortal:
                ReplaceActivation(files, 2152);
                break;
        }
    }

    private static void ReplaceActivation(StaticDataFixture files, int effect)
    {
        // Real frozen dispatch IDs are rejection probes, never new production success signatures.
        var path = StaticDataFixture.MainPath("dogmaEffects");
        var rows = StaticDataFixture.Lines(files.Content[path])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        if (rows.All(r => r["_key"]!.GetValue<int>() != effect))
        {
            var row = rows.Single(r => r["_key"]!.GetValue<int>() == 34).DeepClone().AsObject();
            row["_key"] = effect; rows.Add(row);
            files.Set("dogmaEffects", string.Join("\n", rows.Select(r => r.ToJsonString())) + "\n");
        }
        ApplicationFixture.References(files, 484, references =>
            references.Single(r => r!["effectID"]!.GetValue<int>() == 34)!["effectID"] = effect);
    }
}
