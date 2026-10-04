using NEngine.Integration.Tests.Boundary;
using NEngine.Testing;
using Xunit;

namespace NEngine.Integration.Tests.Diff.Eve;

[Collection(FrozenBoundaryTimingCollection.Name)]
public sealed class ProjectionCoverageTests
{
    [Fact]
    public void Every_observed_source_field_rejects_omission_and_reports_its_actual_wrong_value_path()
    {
        var catalog = CatalogFixtures.Read();
        var fresh = CatalogFixtures.CaptureFresh(catalog);
        var tested = 0;
        foreach (var projection in catalog.Projections.Where(p => p.Name != "attribute"))
        {
            if (projection.Name == "repairs")
            {
                Assert.All(fresh, item => Assert.Empty(item.Value.Collections["repairs"]));
                continue; // No repair row exists; the separate test asserts the required empty collection.
            }
            foreach (var field in projection.Fields)
            {
                var nested = catalog.NestedMutations.SingleOrDefault(m =>
                    m.Collection == projection.Name && m.Field == field.Name);
                var snapshot = nested is null
                    ? fresh.First(s => projection.Name == "state" || s.Value.Collections[projection.Name].Count > 0)
                    : fresh.Single(s => s.Fixture == nested.Fixture && s.Value.TimeUs == nested.TimeUs);
                var cells = projection.Name == "state" ? snapshot.Value.State
                    : snapshot.Value.Collections[projection.Name][0].Fields;
                // Keys are used only to check the independent inventory, never to construct a schema.
                Assert.Equal(projection.Fields.Select(f => f.Name).Order(StringComparer.Ordinal).ToArray(),
                    cells.Keys.Order(StringComparer.Ordinal).ToArray());
                Assert.Equal(Enum.Parse<ScalarKind>(field.Kind), cells[field.Name].Kind);
                var missing = Mutate(snapshot.Value, projection.Name, fields => fields.Remove(field.Name));
                var error = Assert.Throws<ProjectionContractException>(() => missing.Project());
                Assert.Equal(ContractPath(projection.Name, field.Name), error.Path);
                var changedCell = nested is null ? ChangeScalar(cells[field.Name])
                    : cells[field.Name] with { Text = JsonLeafMutation.Change(cells[field.Name].Text!, nested) };
                var changed = Mutate(snapshot.Value, projection.Name, fields => fields[field.Name] = changedCell);
                AssertDifference(snapshot.Value, changed, DifferencePath(snapshot.Value, projection, field.Name));
                tested++;
            }
        }
        Assert.Equal(105, tested); // 109 boundary fields minus the four unobserved repair-row fields.
    }

    [Fact]
    public void All_thirteen_collections_remain_required_even_when_the_real_collection_is_empty()
    {
        var catalog = CatalogFixtures.Read();
        var fresh = CatalogFixtures.CaptureFresh(catalog);
        var collections = catalog.Projections.Where(p => p.Name is not "state" and not "attribute").ToArray();
        Assert.Equal(13, collections.Length);
        foreach (var projection in collections)
        {
            var snapshot = (fresh.FirstOrDefault(s => s.Value.Collections[projection.Name].Count == 0)
                ?? fresh[0]).Value;
            var missing = snapshot with
            {
                Collections = snapshot.Collections.Where(p => p.Key != projection.Name)
                    .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal)
            };
            var error = Assert.Throws<ProjectionContractException>(() => missing.Project());
            Assert.Equal(projection.Name, error.Path);
        }
    }

    [Fact]
    public void Nested_payloads_detect_a_missing_real_leaf_and_a_changed_real_bit_string_or_integer()
    {
        var catalog = CatalogFixtures.Read();
        var fresh = CatalogFixtures.CaptureFresh(catalog);
        Assert.Equal(7, catalog.NestedMutations.Length);
        foreach (var mutation in catalog.NestedMutations)
        {
            var snapshot = fresh.Single(s => s.Fixture == mutation.Fixture && s.Value.TimeUs == mutation.TimeUs).Value;
            var projection = catalog.Projections.Single(p => p.Name == mutation.Collection);
            var cell = snapshot.Collections[mutation.Collection][0].Fields[mutation.Field];
            var changed = Mutate(snapshot, mutation.Collection,
                fields => fields[mutation.Field] = cell with { Text = JsonLeafMutation.Change(cell.Text!, mutation) });
            var missing = Mutate(snapshot, mutation.Collection,
                fields => fields[mutation.Field] = cell with { Text = JsonLeafMutation.Omit(cell.Text!, mutation) });
            var path = DifferencePath(snapshot, projection, mutation.Field);
            AssertDifference(snapshot, changed, path);
            AssertDifference(snapshot, missing, path);
        }
    }

    [Fact]
    public void Actual_cumulative_events_keep_sequence_and_resource_failure_priority()
    {
        var fresh = CatalogFixtures.CaptureFresh(CatalogFixtures.Read());
        var snapshot = fresh.Single(s => s.Fixture == "paid-effect-renewal-no-ammo"
            && s.Value.TimeUs == 1_000_000).Value;
        var failure = Assert.Single(snapshot.Collections["events"],
            e => e.Fields["kind"].Text == "ActivationFailed");
        Assert.Equal("NO_AMMO", failure.Fields["reason"].Text);
        Assert.Equal(BitConverter.DoubleToInt64Bits(0),
            Assert.Single(snapshot.Collections["ships"]).Fields["capacitor"].Bits);
        Assert.Equal(0, Assert.Single(snapshot.Collections["abilities"]).Fields["ammo"].Bits);
        var reordered = snapshot.Collections["events"].ToList();
        (reordered[0], reordered[1]) = (reordered[1], reordered[0]);
        var swapped = snapshot with
        {
            Collections = snapshot.Collections.ToDictionary(p => p.Key,
                p => p.Key == "events" ? reordered : p.Value, StringComparer.Ordinal)
        };
        var difference = ExactDifference.Compare(snapshot.Project(), swapped.Project());
        Assert.False(difference.Equal);
        Assert.Equal("events[0].identity", difference.Details[0].Path);
    }

    private static SnapshotCell ChangeScalar(SnapshotCell cell) => cell.Kind switch
    {
        ScalarKind.Int64 or ScalarKind.DoubleBits => cell with { Bits = cell.Bits ^ 1 },
        ScalarKind.Boolean => cell with { Bits = cell.Bits == 0 ? 1 : 0 },
        ScalarKind.Text => cell with { Text = cell.Text + "#changed" },
        _ => throw new InvalidDataException("Unknown scalar kind in the fixed projection inventory.")
    };

    private static BoundarySnapshot Mutate(BoundarySnapshot snapshot, string collection,
        Action<Dictionary<string, SnapshotCell>> change)
    {
        if (collection == "state")
        {
            var state = new Dictionary<string, SnapshotCell>(snapshot.State, StringComparer.Ordinal);
            change(state);
            return snapshot with { State = state };
        }
        var rows = snapshot.Collections[collection].ToList();
        var fields = new Dictionary<string, SnapshotCell>(rows[0].Fields, StringComparer.Ordinal);
        change(fields);
        rows[0] = rows[0] with { Fields = fields };
        var collections = new Dictionary<string, List<SnapshotRow>>(snapshot.Collections, StringComparer.Ordinal)
        {
            [collection] = rows
        };
        return snapshot with { Collections = collections };
    }

    private static string ContractPath(string collection, string field) =>
        (collection == "state" ? "state" : collection + "[0]") + "." + field;

    private static string DifferencePath(BoundarySnapshot snapshot, CatalogProjection projection, string field)
    {
        if (projection.Name == "state") return "state." + field;
        var rows = snapshot.Collections[projection.Name];
        var index = projection.Order == "Sequence" ? 0 : Array.IndexOf(
            rows.Select(r => r.Identity).Order(StringComparer.Ordinal).ToArray(), rows[0].Identity);
        return projection.Name + "[" + index + "]." + field;
    }

    private static void AssertDifference(BoundarySnapshot expected, BoundarySnapshot actual, string path)
    {
        var difference = ExactDifference.Compare(expected.Project(), actual.Project());
        Assert.False(difference.Equal);
        Assert.Equal(1, difference.MismatchCount);
        var detail = Assert.Single(difference.Details);
        Assert.Equal(path, detail.Path);
        Assert.Equal(expected.TimeUs, detail.TimeUs);
        Assert.NotEqual(detail.Expected, detail.Actual);
    }
}
