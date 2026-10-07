using NEngine.Testing;
using Xunit;

namespace NEngine.Integration.Tests.Diff;

public sealed class ProjectionTests
{
    private static readonly RecordSchema Fields = new(new FieldDefinition("value", ScalarKind.DoubleBits));
    private static readonly ProjectionSchema Schema = new("probe-v1",
        new(new FieldDefinition("count", ScalarKind.Int64)),
        new("entities", Fields, CollectionOrder.ByIdentity), new("events", Fields, CollectionOrder.Sequence));

    [Fact]
    public void EqualBitsWithDifferentObjectAndEntityEnumerationOrderMatch()
    {
        var a = Boundary(0, [Row("b", 2), Row("a", 1)]);
        var b = Boundary(0, [Row("a", 1), Row("b", 2)]);
        Assert.True(ExactDifference.Compare(a, b).Equal);
    }

    [Fact]
    public void PositiveAndNegativeZeroAreDifferent()
    {
        var result = ExactDifference.Compare(Boundary(0, [Row("a", 0)]), Boundary(0, [Row("a", -0.0)]));
        var item = Assert.Single(result.Details);
        Assert.Equal("entities[0].value", item.Path);
        Assert.Equal("0x0000000000000000", item.Expected);
        Assert.Equal("0x8000000000000000", item.Actual);
    }

    [Fact]
    public void NaNPayloadsAreComparedByBits()
    {
        var a = BitConverter.Int64BitsToDouble(0x7ff8000000000001);
        var b = BitConverter.Int64BitsToDouble(0x7ff8000000000002);
        Assert.False(ExactDifference.Compare(Boundary(0, [Row("a", a)]), Boundary(0, [Row("a", b)])).Equal);
    }

    [Fact]
    public void BothAdaptersOmittingTheSameFieldCannotPass()
    {
        var error = Assert.Throws<ProjectionContractException>(() =>
            Boundary(0, [new("a", new RecordProjection())]));
        Assert.Equal("entities[0].value", error.Path);
    }

    [Fact]
    public void UnknownFieldWrongKindAndDuplicateIdentityAreContractErrors()
    {
        Assert.Throws<ProjectionContractException>(() => Boundary(0,
            [new("a", new(("value", Scalar.Number(1)), ("unknown", Scalar.Integer(2))))]));
        Assert.Throws<ProjectionContractException>(() => Boundary(0,
            [new("a", new(("value", Scalar.Integer(1))))]));
        Assert.Throws<ProjectionContractException>(() => Boundary(0, [Row("a", 1), Row("a", 2)]));
    }

    [Fact]
    public void EmptyCollectionMustStillBeExplicitAndSchemaMustMatch()
    {
        Assert.Throws<ProjectionContractException>(() =>
            new BoundaryProjection(0, Schema, new(("count", Scalar.Integer(0))),
                new ProjectedCollection("entities", [])));
        var other = new ProjectionSchema("probe-v2", new(new FieldDefinition("count", ScalarKind.Int64)),
            new("entities", Fields, CollectionOrder.ByIdentity), new("events", Fields, CollectionOrder.Sequence));
        var result = ExactDifference.Compare(Boundary(0, []),
            new BoundaryProjection(0, other, new(("count", Scalar.Integer(0))),
                new("entities", []), new("events", [])));
        Assert.Equal("schema", Assert.Single(result.Details).Path);
    }

    [Fact]
    public void EventSwapFailsEvenWhenMultisetMatches()
    {
        var a = Boundary(0, [], [Row("damage", 1), Row("death", 2)]);
        var b = Boundary(0, [], [Row("death", 2), Row("damage", 1)]);
        Assert.False(ExactDifference.Compare(a, b).Equal);
        Assert.Equal("events[0].identity", ExactDifference.Compare(a, b).Details[0].Path);
    }

    [Fact]
    public void MissingRecordAndExtraRecordFail()
    {
        Assert.False(ExactDifference.Compare(Boundary(0, [Row("a", 1)]), Boundary(0, [])).Equal);
        Assert.False(ExactDifference.Compare(Boundary(0, []), Boundary(0, [Row("a", 1)])).Equal);
    }

    [Fact]
    public void DiagnosticsAreBoundedWithoutLosingMismatchCount()
    {
        var a = Enumerable.Range(0, 64).Select(i => Row(i.ToString(), i)).ToArray();
        var b = Enumerable.Range(0, 64).Select(i => Row(i.ToString(), -i - 1)).ToArray();
        var result = ExactDifference.Compare(Boundary(0, a), Boundary(0, b), limit: 3);
        Assert.Equal(64, result.MismatchCount);
        Assert.Equal(3, result.Details.Count);
        Assert.True(result.Truncated);
        Assert.False(result.Equal);
    }

    [Fact]
    public void RunStopsAtFirstBadBoundaryAndRejectsEmptySchedule()
    {
        var oracle = new Adapter(t => Boundary(t, [Row("a", t)]));
        var candidate = new Adapter(t => Boundary(t, [Row("a", t == 2 ? 99 : t)]));
        var result = DifferentialRun.Compare("fixed-probe", "frozen", oracle, candidate,
            [1, 2, 3], TimeSpan.FromSeconds(2));
        Assert.Equal(2, result.ComparedBoundaries);
        Assert.Equal(2, result.FirstFailedBoundary);
        Assert.Equal(2, candidate.Calls);
        Assert.Throws<ArgumentException>(() => DifferentialRun.Compare("empty", "frozen", oracle, candidate,
            [], TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void AdapterCannotReturnWrongTimeEvenIfBothSidesAgree()
    {
        var adapter = new Adapter(_ => Boundary(0, []));
        Assert.Throws<ProjectionContractException>(() => DifferentialRun.Compare("wrong-time", "frozen", adapter,
            adapter, [1], TimeSpan.FromSeconds(2)));
    }

    private static ProjectedRecord Row(string identity, double value) =>
        new(identity, new(("value", Scalar.Number(value))));
    private static BoundaryProjection Boundary(long time, ProjectedRecord[] entities,
        ProjectedRecord[]? events = null) =>
        new(time, Schema, new(("count", Scalar.Integer(entities.Length))), new("entities", entities),
            new("events", events ?? []));

    private sealed class Adapter(Func<long, BoundaryProjection> project) : IBoundaryAdapter
    {
        public int Calls { get; private set; }
        public BoundaryProjection AdvanceAndProject(long timeUs) { Calls++; return project(timeUs); }
    }
}
