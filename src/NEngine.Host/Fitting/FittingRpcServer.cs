using System.Text.Json;
using NEngine.Host.CombatReplay;

namespace NEngine.Host.Fitting;

/// <summary>Expected transport/admission failures, distinct from unexpected engine defects.</summary>
public sealed class RpcFault(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
    public static RpcFault InvalidParams(string message) => new(-32602, message);
}

/// <summary>Shared stdio JSON-RPC: fitting on the reader, combat on dedicated session workers.</summary>
public sealed class FittingRpcServer
{
    private readonly FitEvaluator evaluator;
    private readonly AttributeExplanation explanation;
    private readonly PilotPlanAnalysis pilotPlan;
    private readonly BoosterPlanRollService boosterRolls;
    private readonly CapacitorUsage capacitorUsage;
    private readonly FighterPrimary fighterPrimary;
    private readonly CapacitorAverage capacitorAverage;
    private readonly CapacitorDiscrete capacitorDiscrete;
    private readonly CapacitorDiscreteCurve capacitorDiscreteCurve;
    private readonly TurretApplication turretApplication;
    private readonly SentryApplication sentryApplication;
    private readonly MobileDroneApplication mobileDroneApplication;
    private readonly MissileApplication missileApplication;
    private readonly FittingCatalog catalog;
    private readonly CharacterSkills skills;
    private readonly SkillPointProjection skillPoints;
    private readonly SkillAdjustment skillAdjustment;
    private readonly MarketTaxonomy market;
    private readonly TypeDescriptions descriptions;
    private readonly TypeEffects effects;
    private readonly AttributeDefinitions attributes;
    private readonly TypeTraits traits;
    private readonly TypeVariations variations;
    private readonly MutationCatalog mutations;
    private readonly MutationCatalogV2 mutationsV2;
    private readonly ScenarioRpc scenarios;
    private readonly object outputGate = new();

    public FittingRpcServer(FittingSession session, CombatRuleSet? rules = null)
    {
        evaluator = new(session); catalog = new(session.Data); skills = new(session.Data);
        explanation = new(session);
        pilotPlan = new(session.Data);
        boosterRolls = new(session.Data, pilotPlan);
        capacitorUsage = new(session);
        fighterPrimary = new(session);
        capacitorAverage = new(session);
        capacitorDiscrete = new(session);
        capacitorDiscreteCurve = new(session);
        turretApplication = new(session);
        sentryApplication = new(session);
        mobileDroneApplication = new(session);
        missileApplication = new(session);
        skillPoints = new(session.Data);
        skillAdjustment = new(session.Data);
        market = new(session.Data);
        descriptions = new(session.Data);
        effects = new(session.Data);
        attributes = new(session.Data);
        traits = new(session.Data);
        variations = new(session.Data, catalog);
        mutations = new(session.Data);
        mutationsV2 = new(session.Data);
        scenarios = new(session.Data, rules);
    }

    public async Task RunAsync(TextReader input, TextWriter output, CancellationToken cancellationToken = default)
    {
        var pending = new List<Task>();
        try
        {
            while (await input.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                pending.Add(WriteLineAsync(line, output));
                await Task.WhenAll(pending.Where(t => t.IsCompleted)).ConfigureAwait(false);
                pending.RemoveAll(t => t.IsCompletedSuccessfully);
            }
        }
        finally
        {
            await scenarios.CloseAllAsync().ConfigureAwait(false);
            await Task.WhenAll(pending).ConfigureAwait(false);
        }
    }

    /// <summary>One line may contain a request, notification or batch. Notifications have no reply.</summary>
    public string? ProcessLine(string line)
        => ProcessLineValueAsync(line, Task.CompletedTask).GetAwaiter().GetResult();

    private async Task WriteLineAsync(string line, TextWriter output)
    {
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            Task<string?> response;
            // Admission and delivery completion share a gate: a client can read the flushed line
            // before Flush returns, but its next operation must see the completed delivery slot.
            // Only synchronous admission holds the gate; worker execution and close waits do not.
            lock (outputGate) response = ProcessLineValueAsync(line, delivered.Task);
            var reply = await response.ConfigureAwait(false);
            if (reply is null) return;
            lock (outputGate)
            {
                output.WriteLine(reply);
                output.Flush();
                // Close may now proceed; it still needs this gate to publish after this response.
                delivered.SetResult();
            }
        }
        finally { delivered.TrySetResult(); }
    }

    private async Task<string?> ProcessLineValueAsync(string line, Task delivered)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(line); }
        catch (JsonException) { return Serialize(Error(null, -32700, "Parse error.")); }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array)
                return Serialize(await HandleAsync(root, delivered).ConfigureAwait(false));
            if (root.GetArrayLength() == 0) return Serialize(Error(null, -32600, "Invalid request."));
            var replies = await Task.WhenAll(root.EnumerateArray().Select(r => HandleAsync(r, delivered)))
                .ConfigureAwait(false);
            var responses = replies.Where(r => r is not null).ToArray();
            return responses.Length == 0 ? null : Serialize(responses);
        }
    }

    private async Task<object?> HandleAsync(JsonElement request, Task delivered)
    {
        if (request.ValueKind != JsonValueKind.Object) return Error(null, -32600, "Invalid request.");
        var hasId = request.TryGetProperty("id", out var id);
        if (hasId && id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null))
            return Error(null, -32600, "Invalid request id.");
        JsonElement? identity = hasId ? id.Clone() : null;
        if (!request.TryGetProperty("jsonrpc", out var version) || version.ValueKind != JsonValueKind.String
            || version.GetString() != "2.0" || !request.TryGetProperty("method", out var method)
            || method.ValueKind != JsonValueKind.String)
            return Error(identity, -32600, "Invalid request.");
        try
        {
            request.TryGetProperty("params", out var parameters);
            var name = method.GetString()!;
            var result = name.StartsWith("scenario.", StringComparison.Ordinal)
                ? await scenarios.Dispatch(name, parameters, delivered).ConfigureAwait(false)
                : Dispatch(name, parameters);
            if (!hasId) return null;
            if (!name.StartsWith("scenario.", StringComparison.Ordinal))
                result = FittingOutputJson.Element(result);
            return new { jsonrpc = "2.0", id = identity, result };
        }
        catch (ScenarioFault fault) { return hasId ? ScenarioRpc.Error(identity, fault) : null; }
        catch (RpcFault fault) { return hasId ? Error(identity, fault.Code, fault.Message) : null; }
        catch (JsonException) { return hasId ? Error(identity, -32602, "Invalid params.") : null; }
    }

    private object Dispatch(string method, JsonElement parameters) => method switch
    {
        "fit.evaluate" => evaluator.Evaluate(Read<FitEvalRequest>(parameters)),
        "fit.explainAttribute" => explanation.Explain(
            CharacterSkillContract.Read<AttributeExplanationRequest>(parameters)),
        "plan.analyze" => pilotPlan.Analyze(parameters),
        "fit.turretApplication" => TurretApplicationJson.Serialize(turretApplication.Project(
            CharacterSkillContract.Read<TurretApplicationRequest>(parameters))),
        "fit.sentryApplication" => sentryApplication.Project(
            CharacterSkillContract.Read<SentryApplicationRequest>(parameters)),
        "fit.mobileDroneApplication" => mobileDroneApplication.Project(
            CharacterSkillContract.Read<MobileDroneApplicationRequest>(parameters)),
        "fit.capacitorUsage" => capacitorUsage.Project(
            CharacterSkillContract.Read<CapacitorUsageRequest>(parameters)),
        "fit.fighterPrimary" => fighterPrimary.Project(
            CharacterSkillContract.Read<FighterPrimaryRequest>(parameters)),
        "fit.capacitorAverage" => capacitorAverage.Project(
            CharacterSkillContract.Read<CapacitorAverageRequest>(parameters)),
        "fit.capacitorDiscrete" => DiscreteCapacitor(parameters),
        "fit.missileApplication" => missileApplication.Project(
            CharacterSkillContract.Read<MissileApplicationRequest>(parameters)),
        "catalog.search" => catalog.Search(Read<CatalogSearchRequest>(parameters, optional: true)),
        "catalog.type" => catalog.Type(Read<CatalogTypeRequest>(parameters).TypeId),
        "catalog.description" => descriptions.Describe(CharacterSkillContract.Read<TypeDescriptionRequest>(parameters)),
        "catalog.effects" => effects.Describe(CharacterSkillContract.Read<TypeEffectsRequest>(parameters)),
        "catalog.attribute" => attributes.Describe(CharacterSkillContract.Read<AttributeInfoRequest>(parameters)),
        "catalog.traits" => traits.Describe(CharacterSkillContract.Read<TypeTraitsRequest>(parameters)),
        "catalog.variations" => variations.Describe(CharacterSkillContract.Read<TypeVariationsRequest>(parameters)),
        "catalog.mutations" => Mutations(parameters),
        "catalog.charges" => catalog.Charges(Read<CatalogChargesRequest>(parameters)),
        "catalog.marketGroups" => market.Groups(CharacterSkillContract.Read<MarketGroupsRequest>(parameters)),
        "catalog.marketMembership" => market.Membership(
            CharacterSkillContract.Read<MarketMembershipRequest>(parameters)),
        "skills.describe" => skills.Describe(CharacterSkillContract.Read<SkillDescribeRequest>(parameters)),
        "skills.admitSnapshot" => skills.AdmitSnapshot(CharacterSkillContract.Read<SkillSnapshotRequest>(parameters)),
        "skills.projectPoints" => skillPoints.Project(CharacterSkillContract.Read<SkillPointRequest>(parameters)),
        "skills.adjustPrerequisites" => skillAdjustment.Adjust(
            CharacterSkillContract.Read<SkillAdjustmentRequest>(parameters)),
        "plan.rollBoosters" => boosterRolls.Roll(CharacterSkillContract.Read<BoosterPlanRollRequest>(parameters)),
        "plan.verifyBoosterReceipt" => boosterRolls.Verify(
            CharacterSkillContract.Read<BoosterPlanVerifyRequest>(parameters)),
        "engine.info" => Info(parameters),
        _ => throw new RpcFault(-32601, "Method not found."),
    };

    private object DiscreteCapacitor(JsonElement parameters)
    {
        var request = CharacterSkillContract.Read<CapacitorDiscreteRequest>(parameters);
        return request.SchemaVersion == CapacitorDiscreteCurve.Version
            ? capacitorDiscreteCurve.Project(request) : capacitorDiscrete.Project(request);
    }

    private object Mutations(JsonElement parameters)
    {
        var request = CharacterSkillContract.Read<MutationCatalogRequest>(parameters);
        return request.SchemaVersion == MutationCatalogV2.Version
            ? mutationsV2.Describe(request) : mutations.Describe(request);
    }

    private EngineInfo Info(JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Undefined
            && (parameters.ValueKind != JsonValueKind.Object || parameters.EnumerateObject().Any()))
            throw RpcFault.InvalidParams("engine.info takes no parameters.");
        return catalog.Info();
    }

    private static T Read<T>(JsonElement parameters, bool optional = false)
    {
        if (optional && parameters.ValueKind == JsonValueKind.Undefined)
            return JsonSerializer.Deserialize<T>("{}", FitEvalContract.Json)!;
        if (parameters.ValueKind != JsonValueKind.Object)
            throw RpcFault.InvalidParams("Expected named parameters object.");
        return parameters.Deserialize<T>(FitEvalContract.Json)!;
    }

    private static object Error(JsonElement? id, int code, string message)
        => new { jsonrpc = "2.0", id, error = new { code, message } };

    private static string? Serialize(object? value)
        => value is null ? null : JsonSerializer.Serialize(value, FitEvalContract.Json);
}
