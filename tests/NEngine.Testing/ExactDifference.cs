namespace NEngine.Testing;

public sealed record Difference(long TimeUs, string Path, string Expected, string Actual);
public sealed record DifferenceResult(long MismatchCount, IReadOnlyList<Difference> Details)
{
    public bool Equal => MismatchCount == 0;
    public bool Truncated => MismatchCount > Details.Count;
}

public static class ExactDifference
{
    public static DifferenceResult Compare(BoundaryProjection expected, BoundaryProjection actual, int limit = 16)
    {
        if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit));
        var details = new List<Difference>();
        long count = 0;
        void Add(string path, string before, string after)
        {
            count++;
            if (details.Count < limit) details.Add(new(expected.TimeUs, path, before, after));
        }
        if (expected.Schema.Identity != actual.Schema.Identity)
        {
            Add("schema", expected.Schema.Identity, actual.Schema.Identity);
            return new(count, details.AsReadOnly());
        }
        if (expected.TimeUs != actual.TimeUs) Add("timeUs", expected.TimeUs.ToString(), actual.TimeUs.ToString());
        void Record(string path, RecordProjection before, RecordProjection after)
        {
            foreach (var field in before.Values)
                if (field.Value != after.Values[field.Key])
                    Add(path + "." + field.Key, field.Value.ToString(), after.Values[field.Key].ToString());
        }
        Record("state", expected.State, actual.State);
        foreach (var collection in expected.Collections)
        {
            var before = collection.Value;
            var after = actual.Collections[collection.Key];
            if (before.Length != after.Length)
                Add(collection.Key + ".count", before.Length.ToString(), after.Length.ToString());
            for (var i = 0; i < Math.Min(before.Length, after.Length); i++)
            {
                var path = collection.Key + "[" + i + "]";
                if (before[i].Identity != after[i].Identity)
                    Add(path + ".identity", before[i].Identity, after[i].Identity);
                Record(path, before[i].Value, after[i].Value);
            }
        }
        return new(count, details.AsReadOnly());
    }
}
