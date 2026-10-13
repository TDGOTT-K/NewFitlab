using System.Text.Json;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

public sealed partial class CombatReplaySession
{
    internal ApplyResult ApplySource(string opId, long expectedRevision, string owner,
        IReadOnlyDictionary<string, string> source)
    {
        lock (gate)
        {
            if (Begin<ApplyResult>(opId, expectedRevision) is { } old) return old;
            if (!input.Teams.Any(t => t.Id == owner))
                return Fail<ApplyResult>(opId, "INVALID_INPUT", "owner");
            // Admission counts active and reserved owners before source validation or any recording/isolate work.
            if (!scripts.CanIntroduceOwner(owner, pendingScripts))
                return Fail<ApplyResult>(opId, "INVALID_INPUT", "source",
                    $"At most {ScenarioScripts.SupportedOwnerLimit} owners");
            if (!ScenarioAdmission.HasUniqueShipNames(input.Ships))
                return Fail<ApplyResult>(opId, "INVALID_INPUT", "ships/name");
            try { ScenarioScripts.ValidateSource(source, "source"); }
            catch (ScenarioFault fault) { Cache(opId, fault); throw; }
            var bundle = new Dictionary<string, string>(source, StringComparer.Ordinal);
            var hash = ReplayJson.Hash(bundle);
            var nextBundles = bundles;
            var bundleDelta = 0L;
            JsonElement? nextHeader = null;
            if (!bundles.ContainsKey(hash))
            {
                nextBundles = new(bundles, StringComparer.Ordinal) { [hash] = bundle };
                nextHeader = Header(nextBundles);
                bundleDelta = ReplayJson.Size(nextHeader.Value) - ReplayJson.Size(replayHeader);
            }
            var record = new ScriptReplacement(owner, hash);
            var reserved = ReplayJson.Size(record);
            var required = reserved + bundleDelta;
            if (recordBytes + required >= RuleSet.RecordBudgetBytes)
                return Fail<ApplyResult>(opId, "RECORD_BUDGET_EXHAUSTED", "apply",
                    new { recordBytes, recordBudgetBytes = RuleSet.RecordBudgetBytes,
                        requiredBytes = required });
            ScenarioScript replacement;
            try { replacement = scripts.PrepareReplacement(owner, bundle); }
            catch (ScenarioFault fault) { Cache(opId, fault); throw; }
            if (nextHeader is { } header)
            {
                bundles = nextBundles;
                replayHeader = header;
            }
            if (pendingScripts.Remove(owner, out var superseded)) superseded.Dispose();
            pendingScripts.Add(owner, replacement);
            pendingReplacements.Add(new(owner, hash, reserved));
            recordBytes += required;
            return Cache(opId, new ApplyResult(opId, ++revision, true, frames.Count, []));
        }
    }
}
