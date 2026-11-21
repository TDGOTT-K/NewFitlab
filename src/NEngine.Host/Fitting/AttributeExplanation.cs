using System.Globalization;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Host.Fitting;

public sealed record AttributeExplanationRequest(string SchemaVersion, FitEvalRequest Fit, string Target);
/// <summary>An admitted output item; index is local to this one compilation, not a persistent identity.</summary>
public sealed record AttributeExplanationItem(string Path, int Index, int TypeId, string Name);
/// <summary>A pathless skill read keeps its typed identity instead of an invented fit path.</summary>
public sealed record AttributeExplanationRead(int Slot, int ItemIndex, string? Path, int TypeId,
    string Kind, int AttributeId);
public sealed record AttributeExplanationEvent(string Kind, string? ModifierId, string? Operation,
    string? SourceKind, AttributeExplanationRead? RelatedTarget, int? NodeIndex, string? FormulaOperation,
    int? Group, int? Rank,
    double? Input, double? Operand, double? Factor, double? Penalty, double? Result, string Fault,
    string? SourceItemPath, int? SourceItemIndex, int? SourceTypeId, string? SourceTypeName, int? EffectId,
    string? EffectName, bool? SourceEligible, int? ConfiguredGroup);
public sealed record AttributeExplanationResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Target, AttributeExplanationItem? Item, string Status,
    string? UnavailableReason, double? FinalValue, int? Slot, bool? Stackable,
    IReadOnlyList<AttributeExplanationEvent> Events, double? ReplayFinal, bool? ReplayMatchesFinalBits,
    IReadOnlyList<FitIssue> Issues);

/// <summary>Public projection of the canonical cold attribute replay; it never evaluates a second formula.</summary>
/// <remarks>
/// Uses the same fit admission, compilation and initial replay as the existing check CLI explanation.
/// The selected target is a final item attribute, not a derived stat or a recursive dependency explanation.
/// Source attribution identifies the compiler edge, including pathless skill sources and formula reads.
/// Source eligibility/configured group are compiler policy, not proof that a stacking penalty was applied.
/// Group, rank and penalty fields describe actual replay events in their original order.
/// Unmodified targets retain SlotStart/SlotEnd and any bound evidence; they are not missing explanations.
/// A fault retains finite replay evidence while withholding unavailable values and the final-match claim.
/// Nonfinite event payloads cannot cross JSON; return an explicit reason without rewriting any operand.
/// A finite final mismatch is retained for diagnosis, not repaired, rounded or reported as successful.
/// No runtime guards/history, formula recomputation, source recursion or target mutation is performed here.
/// This opt-in method never changes ordinary fit evaluation, its unsupported list, or compiler allocation.
/// </remarks>
public sealed class AttributeExplanation(FittingSession session)
{
    public const string Version = "fit-explain-v1";
    // Lexical Int32 bounds keep discovery/schema and runtime admission aligned, including trailing newlines.
    private const string DecimalId = "(0|[1-9][0-9]{0,8}|1[0-9]{9}|20[0-9]{8}|21[0-3][0-9]{7}"
        + "|214[0-6][0-9]{6}|2147[0-3][0-9]{5}|21474[0-7][0-9]{4}|214748[0-2][0-9]{3}"
        + "|2147483[0-5][0-9]{2}|21474836[0-3][0-9]|214748364[0-7])";
    public const string TargetPattern = "^(ship|char|(drone|high|med|low|rig|sub):" + DecimalId
        + "):" + DecimalId + "(?![\\s\\S])";

    public AttributeExplanationResponse Explain(AttributeExplanationRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var target = ParseTarget(request.Target);
        var result = session.EvaluateFit(input, out var compiled);
        return Project(request.Target, target.Path, target.Attribute, compiled, result);
    }

    internal static AttributeExplanationResponse Project(string target, string path, int attribute,
        CompiledFit compiled, FitResult result)
    {
        var item = compiled.Items.SingleOrDefault(candidate => candidate.Path == path);
        AttributeExplanationResponse Response(string responseStatus, string? responseReason,
            double? projectedFinal = null, int? projectedSlot = null, bool? projectedStackable = null,
            IReadOnlyList<AttributeExplanationEvent>? projectedEvents = null, double? projectedReplayFinal = null,
            bool? projectedMatches = null)
            => new(Version, FitEvalContract.EngineVersion, compiled.Data.Build, compiled.Data.SourceSha256, target,
                item is null ? null : new(item.Path!, item.Index, item.TypeId, Name(compiled, item)),
                responseStatus, responseReason, projectedFinal, projectedSlot, projectedStackable,
                projectedEvents ?? [], projectedReplayFinal, projectedMatches, result.Issues);
        if (item is null)
            return Response("notAdmitted", "targetNotAdmitted");
        var final = result.Items.TryGetValue(path, out var values)
            && values.TryGetValue(attribute, out var value) ? value : (double?)null;
        if (final is { } number && !double.IsFinite(number))
            return Response("unavailable", "nonFiniteFinal");
        if (compiled.Program is not { } program)
            return Response("unavailable", "noCompiledProgram", final);
        var key = new ItemAttribute(item.Index, attribute);
        if (!compiled.Slots.TryGetValue(key, out var slot))
            return Response("unavailable", "targetHasNoCompiledSlot", final);
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
        var actions = replay.Events.Where(action => action.Slot == slot).ToArray();
        var stackable = program.Slot(slot).Stackable;
        if (actions.Any(action => !Finite(action.Input) || !Finite(action.Operand) || !Finite(action.Factor)
            || !Finite(action.Penalty) || !Finite(action.Result)))
            return Response("unavailable", "nonFiniteReplay", final, slot, stackable);
        var edges = compiled.Edges.Where(edge => edge.Target == key).ToDictionary(edge => edge.Id);
        var identities = compiled.Slots.ToDictionary(pair => pair.Value, pair => pair.Key);
        var events = actions.Select(action => Event(compiled, action, edges, identities)).ToArray();
        var end = replay.Slots[slot];
        var replayFinal = end.Fault == AttributeFault.None ? end.Value : null;
        if (end.Fault != AttributeFault.None)
            return Response("unavailable", $"replayFault:{end.Fault}", final, slot, stackable, events);
        if (!Finite(replayFinal))
            return Response("unavailable", "nonFiniteReplay", final, slot, stackable, events);
        var matches = replayFinal is { } replayValue && final is { } finalValue
            ? BitConverter.DoubleToInt64Bits(replayValue) == BitConverter.DoubleToInt64Bits(finalValue)
            : (bool?)null;
        var reason = matches is null ? "missingFinalValue" : matches == false ? "replayMismatch" : null;
        return Response(reason is null ? "available" : "unavailable", reason, final, slot, stackable,
            events, replayFinal, matches);
    }

    private static bool Finite(double? value) => value is null || double.IsFinite(value.Value);

    private static AttributeExplanationEvent Event(CompiledFit fit, AttributeReplayEvent action,
        IReadOnlyDictionary<string, Edge> edges, IReadOnlyDictionary<int, ItemAttribute> identities)
    {
        AttributeExplanationRead? related = null;
        if (action.RelatedSlot is { } relatedSlot)
        {
            var key = identities[relatedSlot];
            var read = fit.Items[key.Item];
            related = new(relatedSlot, read.Index, read.Path, read.TypeId, read.Kind.ToString(), key.Attribute);
        }
        Edge? edge = action.ModifierId is { } modifier && edges.TryGetValue(modifier, out var found) ? found : null;
        var source = edge is { } sourceEdge ? fit.Items[sourceEdge.SourceItem] : null;
        bool? eligible = null;
        int? configuredGroup = null;
        if (action.Kind == AttributeReplayKind.Source && edge is not null)
        {
            eligible = edge.Penalized ?? StackingRules.Penalized(source!, edge.Operation);
            configuredGroup = edge.PenaltyGroup ?? StackingRules.Group(edge.Operation);
        }
        return new(action.Kind.ToString(), action.ModifierId, (action.Operation ?? edge?.Operation)?.ToString(),
            action.SourceKind?.ToString(), related, action.NodeIndex, action.FormulaOperation?.ToString(),
            action.Group, action.Rank, action.Input, action.Operand, action.Factor, action.Penalty, action.Result,
            action.Fault.ToString(), source?.Path, source?.Index, source?.TypeId,
            source is null ? null : Name(fit, source), edge?.EffectId,
            edge is { } effect ? fit.Data.Name(fit.Data.Effect(effect.EffectId)) : null, eligible, configuredGroup);
    }

    private static (string Path, int Attribute) ParseTarget(string target)
    {
        var last = target.LastIndexOf(':');
        if (last <= 0 || !int.TryParse(target[(last + 1)..], NumberStyles.None,
                CultureInfo.InvariantCulture, out var attribute) || attribute < 0
            || attribute.ToString(CultureInfo.InvariantCulture) != target[(last + 1)..])
            throw RpcFault.InvalidParams("target must be an admitted path followed by a nonnegative attribute ID.");
        var path = target[..last];
        if (path is not ("ship" or "char") && !IndexedPath(path))
            throw RpcFault.InvalidParams("target path must be ship, char, drone:N or a module rack path.");
        return (path, attribute);
    }

    private static bool IndexedPath(string path)
    {
        var colon = path.IndexOf(':');
        if (colon <= 0 || colon != path.LastIndexOf(':')) return false;
        var prefix = path[..colon];
        if (prefix is not ("drone" or "high" or "med" or "low" or "rig" or "sub")) return false;
        var index = path[(colon + 1)..];
        return int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            && value >= 0 && value.ToString(CultureInfo.InvariantCulture) == index;
    }

    private static string Name(CompiledFit fit, FitItem item)
        => item.TypeId >= 0 ? fit.Data.Name(fit.Data.Type(item.TypeId)) : item.Kind.ToString();
}
