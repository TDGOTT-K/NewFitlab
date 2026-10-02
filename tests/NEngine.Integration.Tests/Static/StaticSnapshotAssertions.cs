using System.Globalization;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using NEngine.Admission.Static;
using Xunit;

namespace NEngine.Integration.Tests.Static;

internal static class StaticSnapshotAssertions
{
    internal static void Metadata(
        EveFittingGraphSnapshot snapshot,
        StaticQueryResult result,
        string key)
    {
        var slash = key.LastIndexOf('/');
        var itemId = key[..slash];
        var attributeId = int.Parse(key[(slash + 1)..], CultureInfo.InvariantCulture);
        var sourceItem = snapshot.Graph.Items.Single(item => item.Id == itemId);
        var sourceDefinition = snapshot.Graph.Definitions[attributeId];
        Assert.NotNull(result.Definition);
        Assert.Equal(sourceDefinition.Id, result.Definition!.Id);
        Assert.Equal(sourceDefinition.Name, result.Definition.Name);
        Assert.Equal(sourceDefinition.UnitId, result.Definition.UnitId);
        NullableBits(sourceDefinition.DefaultValue, result.Definition.DefaultValue);
        Assert.Equal(sourceDefinition.Stackable, result.Definition.Stackable);
        Assert.Equal(sourceDefinition.MinAttributeId, result.Definition.LowerBoundAttributeId);
        Assert.Equal(sourceDefinition.MaxAttributeId, result.Definition.UpperBoundAttributeId);

        Assert.NotNull(result.Item);
        Assert.Equal(sourceItem.Id, result.Item!.Id);
        Assert.Equal(sourceItem.TypeId, result.Item.TypeId);
        Assert.Equal(sourceItem.GroupId, result.Item.GroupId);
        Assert.Equal(sourceItem.CategoryId, result.Item.CategoryId);
        Assert.Equal(sourceItem.OwnerId, result.Item.OwnerId);
        Assert.Equal(sourceItem.ShipId, result.Item.ShipId);
        Assert.Equal(sourceItem.LocationId, result.Item.LocationId);
        Assert.Equal(sourceItem.OtherId, result.Item.OtherId);
        Assert.Equal(sourceItem.Online, result.Item.Online);
        Assert.Equal(sourceItem.Overheated, result.Item.Overheated);
        Assert.Equal(sourceItem.RequiredSkills.Count, result.Item.RequiredSkills.Count);
        foreach (var skill in sourceItem.RequiredSkills)
            Assert.Equal(skill.Value, result.Item.RequiredSkills[skill.Key]);
        Assert.Equal(sourceItem.Attributes.Count, result.Item.Attributes.Count);
        foreach (var attribute in sourceItem.Attributes)
        {
            var actual = result.Item.Attributes[attribute.Key];
            Assert.Equal(attribute.Value.Origin, actual.Origin);
            Assert.Equal(
                BitConverter.DoubleToInt64Bits(attribute.Value.Value),
                BitConverter.DoubleToInt64Bits(actual.Value));
        }

        if (sourceItem.Attributes.TryGetValue(attributeId, out var explicitValue))
            Assert.Equal(explicitValue.Origin, result.Origin);
        else
            Assert.Null(result.Origin);
        var sourceModifiers = snapshot.Graph.Modifiers
            .Where(modifier => modifier.TargetId == itemId
                && modifier.TargetAttribute == attributeId)
            .ToArray();
        Assert.Equal(sourceModifiers.Length, result.Modifiers.Count);
        for (var i = 0; i < sourceModifiers.Length; i++)
            Modifier(sourceModifiers[i], result.Modifiers[i]);
    }

    internal static void OracleRoots(
        DogmaGraph graph,
        IReadOnlyList<StaticAttributeQuery> queries,
        StaticQueryEvaluation actual)
    {
        Assert.Equal(queries.Count, actual.Count);
        var evaluator = new DogmaEvaluator(graph);
        var completed = new List<int>();
        var firstFault = -1;
        for (var i = 0; i < queries.Count; i++)
        {
            var row = actual[i];
            Assert.Equal(i, row.RequestIndex);
            if (firstFault >= 0)
            {
                Assert.Equal(StaticQueryStatus.NotEvaluated, row.Status);
                continue;
            }
            try
            {
                var expected = evaluator.Evaluate(queries[i].ItemId, queries[i].AttributeId).Value;
                Assert.Equal(StaticQueryStatus.Success, row.Status);
                Assert.Equal(AttributeFault.None, row.Fault);
                Assert.Equal(BitConverter.DoubleToInt64Bits(expected), row.ValueBits);
                completed.Add(i);
            }
            catch (EngineException exception)
            {
                Assert.Equal(Fault(exception.Code), row.Fault);
                Assert.Equal(Status(row.Fault), row.Status);
                firstFault = i;
            }
        }
        Assert.Equal(firstFault, actual.FirstFaultIndex);
        Assert.Equal(completed, actual.CompletedRootIndices);
    }

    private static void Modifier(DogmaModifier expected, StaticModifierMetadata actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.SourceId, actual.SourceId);
        Assert.Equal(expected.SourceAttribute, actual.SourceAttributeId);
        Assert.Equal(expected.TargetId, actual.TargetId);
        Assert.Equal(expected.TargetAttribute, actual.TargetAttributeId);
        Assert.Equal(expected.Operation, actual.Operation);
        Assert.Equal(expected.PenaltyEligible, actual.PenaltyEligible);
        Assert.Equal(expected.EffectId, actual.EffectId);
        Assert.Equal(expected.PenaltyGroup, actual.PenaltyGroup);
        Formula(expected.Formula, actual.Formula);
    }

    private static void Formula(DogmaFormula? expected, StaticFormulaMetadata? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }
        Assert.NotNull(actual);
        Assert.Equal(expected.Operation, actual!.Operation);
        NullableBits(expected.Constant, actual.Constant);
        Assert.Equal(expected.ItemId, actual.ItemId);
        Assert.Equal(expected.AttributeId, actual.AttributeId);
        Assert.Equal(expected.RequirePositive, actual.RequirePositive);
        Assert.Equal(expected.Arguments.Count, actual.Arguments.Count);
        for (var i = 0; i < expected.Arguments.Count; i++)
            Formula(expected.Arguments[i], actual.Arguments[i]);
    }

    private static void NullableBits(double? expected, double? actual)
    {
        Assert.Equal(expected.HasValue, actual.HasValue);
        if (expected is double left && actual is double right)
            Assert.Equal(BitConverter.DoubleToInt64Bits(left), BitConverter.DoubleToInt64Bits(right));
    }

    private static AttributeFault Fault(string code) => code switch
    {
        "DOGMA_DEFAULT_MISSING" => AttributeFault.DefaultMissing,
        "DOGMA_DIVIDE_BY_ZERO" => AttributeFault.DivideByZero,
        "DOGMA_ASSIGNMENT_CONFLICT" => AttributeFault.AssignmentConflict,
        "DOGMA_BOUND_RANGE" => AttributeFault.BoundRange,
        "DOGMA_FORMULA_DOMAIN" => AttributeFault.FormulaDomain,
        _ => throw new InvalidOperationException("Unexpected frozen fault: " + code),
    };

    private static StaticQueryStatus Status(AttributeFault fault) =>
        fault == AttributeFault.DefaultMissing
            ? StaticQueryStatus.MissingValue
            : StaticQueryStatus.ArithmeticFault;
}
