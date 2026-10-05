using System.Globalization;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static.Output;

/// <summary>Cold, read-only projection of an already obtained native static result.</summary>
public static class EveNativeStaticOutput
{
    public static byte[] Serialize(EveNativeStaticResult result) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        format = "native-static-output-v1",
        state = result.State.ToString(),
        instanceError = InstanceError(result.InstanceAdmission.Error),
        graphError = GraphError(result.GraphAdmission?.Error),
        instancePlan = InstancePlan(result.InstanceAdmission.Plan),
        queryPlan = QueryPlan(result.GraphAdmission?.Query),
        semanticBindings = result.GraphAdmission?.SemanticBindings.Select(SemanticBinding),
        evaluation = Evaluation(result.Evaluation, result.InstanceAdmission.Plan)
    });

    private static object? InstanceError(EveFitInstanceError? error) => error is null ? null : new
    {
        category = error.Category.ToString(), path = error.Path, detail = error.Detail, source = Record(error.Source)
    };

    private static object? GraphError(EveNativeGraphError? error) => error is null ? null : new
    {
        category = error.Category.ToString(), path = error.Path, selectionIndex = error.SelectionIndex,
        graphError = error.GraphError.ToString(), location = error.Location,
        effectError = EffectError(error.EffectError)
    };

    internal static object? EffectError(EveDeclarativeEffectError? error) => error is null ? null : new
    {
        category = error.Category.ToString(), code = error.Code, path = error.Path,
        modifierIndex = error.ModifierIndex, detail = error.Detail, source = Record(error.Source)
    };

    private static object? InstancePlan(EveFitInstancePlan? plan) => plan is null ? null : new
    {
        inputSha256 = plan.InputSha256, binding = Binding(plan.Binding), subsetSha256 = plan.SubsetSha256,
        sourceManifestSha256 = plan.SourceManifestSha256, id = plan.Id, name = plan.Name, notes = plan.Notes,
        folderId = plan.FolderId, tags = plan.Tags,
        pending = new
        {
            effects = plan.Effects.ToString(), chargeCompatibility = plan.ChargeCompatibility.ToString(),
            activationApplicability = plan.ActivationApplicability.ToString(),
            installation = plan.Installation.ToString(), resources = plan.Resources.ToString()
        },
        declaredStates = plan.DeclaredStates.Select(s => new
        { instanceId = s.InstanceId, active = s.Active, slotIndex = s.SlotIndex }),
        diagnostics = plan.Diagnostics.Select(d => new
        {
            kind = d.Kind.ToString(), path = d.Path, instanceId = d.InstanceId, skillTypeId = d.SkillTypeId,
            actualLevel = d.ActualLevel, requiredLevel = d.RequiredLevel
        }),
        instances = plan.Instances.Select(i => new
        {
            id = i.Id, typeId = i.TypeId, groupId = i.GroupId, categoryId = i.CategoryId,
            ownerId = i.OwnerId, shipId = i.ShipId, locationId = i.LocationId, otherId = i.OtherId,
            online = i.Online, overheated = i.Overheated, typeSource = Record(i.TypeSource),
            requiredSkills = i.RequiredSkills.OrderBy(p => p.Key).Select(p => new
            { skillTypeId = p.Key, level = p.Value }),
            attributes = i.Attributes.OrderBy(p => p.Key).Select(p => new
            {
                attributeId = p.Key, value = p.Value.Value, valueBits = Bits(p.Value.Value),
                origin = p.Value.Origin, source = Record(p.Value.Source)
            })
        })
    };

    private static object? QueryPlan(AdmittedEveNativeQuery? plan) => plan is null ? null : new
    {
        ruleVersion = plan.RuleVersion, inputSha256 = plan.InputSha256, binding = Binding(plan.Binding),
        subsetSha256 = plan.SubsetSha256, sourceManifestSha256 = plan.SourceManifestSha256,
        selectionSha256 = plan.SelectionSha256, graphSha256 = plan.GraphSha256,
        selections = plan.Selections.Select(Selection), queries = plan.Queries.Select(Query),
        expansions = plan.Expansions.Select(e => new
        {
            inputSha256 = e.InputSha256, binding = Binding(e.Binding), subsetSha256 = e.SubsetSha256,
            sourceManifestSha256 = e.SourceManifestSha256, sourceId = e.SourceId, effectId = e.EffectId,
            state = e.State.ToString(), effectSource = Record(e.EffectSource), edges = e.Edges.Select(Edge)
        })
    };

    internal static object SemanticBinding(EveDeclarativeSemanticBinding binding) => new
    {
        sourceId = binding.SourceId, effectId = binding.EffectId, modifierIndex = binding.ModifierIndex,
        targetAttribute = binding.TargetAttribute, bindingState = binding.BindingState.ToString(),
        targetIds = binding.TargetIds, consumerState = binding.ConsumerState.ToString(),
        executionState = binding.ExecutionState.ToString(), ruleVersion = binding.RuleVersion
    };

    private static object? Evaluation(EveNativeQueryEvaluation? evaluation, EveFitInstancePlan? plan)
        => evaluation is null ? null : new
        {
            results = evaluation.Results.Select(v => new
            {
                requestIndex = v.RequestIndex, query = Query(v.Query), status = v.Status.ToString(),
                value = v.Value, valueBits = Bits(v.Value), fault = v.Fault.ToString(), location = v.Location,
                origin = v.Origin, itemId = v.Item?.Id, definition = Definition(v.Definition),
                unit = Unit(v.Definition?.UnitId, plan!.Data),
                modifiers = v.Modifiers.Select(m => new
                {
                    selectionIndex = m.SelectionIndex, selection = Selection(m.Selection),
                    effectSource = Record(m.EffectSource), edge = Edge(m.Edge)
                })
            }),
            completedRootIndices = evaluation.CompletedRootIndices, firstFaultIndex = evaluation.FirstFaultIndex,
            unsupportedQueryIndex = evaluation.UnsupportedQueryIndex
        };

    private static object? Definition(EveAttributeMetadata? definition) => definition is null ? null : new
    {
        record = Record(definition.Record), name = definition.Name, unitId = definition.UnitId,
        defaultValue = definition.DefaultValue, defaultValueBits = Bits(definition.DefaultValue),
        stackable = definition.Stackable, minAttributeId = definition.MinAttributeId,
        maxAttributeId = definition.MaxAttributeId
    };

    private static object? Unit(int? id, AdmittedEveStaticData data)
    {
        if (id is null) return null;
        var unit = data.Units.Single(u => u.Record.Id == id);
        return new { record = Record(unit.Record), name = unit.Name };
    }

    internal static object Binding(EveStaticDataBinding binding) => new
    {
        format = binding.Format, sourceCommit = binding.SourceCommit, buildNumber = binding.BuildNumber,
        officialArchiveSha256 = binding.OfficialArchiveSha256, manifestSha256 = binding.ManifestSha256
    };

    private static object Selection(EveNativeEffectSelection selection) => new
    { sourceId = selection.SourceId, effectId = selection.EffectId };

    private static object Query(StaticAttributeQuery query) => new
    { itemId = query.ItemId, attributeId = query.AttributeId, allowDeclaredDefault = query.AllowDeclaredDefault };

    internal static object Edge(EveDeclarativeEdge edge) => new
    {
        id = edge.Id, sourceId = edge.SourceId, sourceAttribute = edge.SourceAttribute,
        targetId = edge.TargetId, targetAttribute = edge.TargetAttribute, operation = edge.Operation,
        penaltyEligible = edge.PenaltyEligible, effectId = edge.EffectId, penaltyGroup = edge.PenaltyGroup,
        formula = edge.Formula
    };

    internal static object? Record(EveStaticRecord? record) => record is null ? null : new
    {
        table = record.Table.ToString(), id = record.Id, status = record.Status.ToString(),
        sources = record.Sources.Select(s => new
        {
            file = new { path = s.File.Path, bytes = s.File.Bytes, sha256 = s.File.Sha256, gitBlob = s.File.GitBlob },
            line = s.Line
        })
    };

    private static string? Bits(double? value) => value is double number
        ? BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture) : null;
}
