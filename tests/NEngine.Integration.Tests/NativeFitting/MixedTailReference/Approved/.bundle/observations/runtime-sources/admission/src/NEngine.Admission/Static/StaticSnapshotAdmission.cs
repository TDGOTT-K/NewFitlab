using System;
using System.Collections.Generic;
using System.Text.Json;

namespace NEngine.Admission.Static;

public static class StaticSnapshotAdmission
{
    private const string CurrentVersion = "eve-fitting-graph-snapshot-v1";

    public static StaticAdmissionResult Compile(
        string snapshotJson,
        StaticSnapshotBinding expectedBinding,
        IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        if (snapshotJson is null) return Reject(StaticAdmissionError.InvalidDocument, "snapshotJson");
        if (expectedBinding is null || expectedBinding.Source is null)
            return Reject(StaticAdmissionError.InvalidBinding, "expectedBinding");
        if (orderedQueries is null || orderedQueries.Count is < 1 or > 256)
            return Reject(StaticAdmissionError.InvalidQueries, "queries");
        var queries = new StaticAttributeQuery[orderedQueries.Count];
        var identities = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < queries.Length; i++)
        {
            var query = orderedQueries[i];
            if (query is null || string.IsNullOrEmpty(query.ItemId) || query.AttributeId <= 0)
                return Reject(StaticAdmissionError.InvalidQueries, $"queries[{i}]");
            if (!identities.Add(query.ItemId + "/" + query.AttributeId))
                return Reject(StaticAdmissionError.InvalidQueries, $"queries[{i}]");
            queries[i] = new(query.ItemId, query.AttributeId, query.AllowDeclaredDefault);
        }

        StaticSnapshotDocument document;
        try
        {
            document = StaticSnapshotWire.Parse(snapshotJson);
        }
        catch (JsonException exception)
        {
            return Reject(StaticAdmissionError.InvalidDocument, exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            return Reject(StaticAdmissionError.InvalidDocument, exception.Message);
        }
        if (!string.Equals(document.Version, CurrentVersion, StringComparison.Ordinal))
            return Reject(StaticAdmissionError.UnsupportedVersion, "version");
        if (!string.Equals(document.GraphHash, document.ComputedGraphHash, StringComparison.Ordinal))
            return Reject(StaticAdmissionError.GraphHashMismatch, "graphHash");
        if (!Matches(document, expectedBinding))
            return Reject(StaticAdmissionError.BindingMismatch, BindingLocation(document, expectedBinding));

        return StaticQueryPlanner.Create(document, queries);
    }

    private static bool Matches(StaticSnapshotDocument document, StaticSnapshotBinding expected)
    {
        return string.Equals(document.Version, expected.Version, StringComparison.Ordinal)
            && document.Source == expected.Source
            && string.Equals(document.FitHash, expected.FitHash, StringComparison.Ordinal)
            && string.Equals(document.GraphHash, expected.GraphHash, StringComparison.Ordinal);
    }

    private static string BindingLocation(StaticSnapshotDocument document, StaticSnapshotBinding expected)
    {
        if (!string.Equals(document.Version, expected.Version, StringComparison.Ordinal)) return "version";
        if (document.Source.BuildNumber != expected.Source.BuildNumber) return "source.buildNumber";
        if (!string.Equals(document.Source.ArchiveSha256, expected.Source.ArchiveSha256,
                StringComparison.Ordinal)) return "source.archiveSha256";
        if (!string.Equals(document.Source.IndexSha256, expected.Source.IndexSha256,
                StringComparison.Ordinal)) return "source.indexSha256";
        if (!string.Equals(document.Source.RuleVersion, expected.Source.RuleVersion,
                StringComparison.Ordinal)) return "source.ruleVersion";
        if (!string.Equals(document.FitHash, expected.FitHash, StringComparison.Ordinal)) return "fitHash";
        return "graphHash";
    }

    private static StaticAdmissionResult Reject(StaticAdmissionError error, string location) =>
        new(null, error, location);
}
