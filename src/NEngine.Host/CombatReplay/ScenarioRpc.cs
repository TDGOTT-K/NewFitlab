using System.Text.Json;
using NEngine.Data;
using NEngine.Host.Fitting;

namespace NEngine.Host.CombatReplay;

/// <summary>Cold JSON admission and session scheduling for the shared stdio transport.</summary>
internal sealed class ScenarioRpc(StaticData data, CombatRuleSet? rules = null)
{
    private readonly Dictionary<string, ScenarioWorker> sessions = new(StringComparer.Ordinal);
    private readonly object gate = new();
    private CombatRuleSet? defaultRules = rules;

    internal Task<object> Dispatch(string method, JsonElement parameters, Task delivered)
    {
        if (method == "scenario.open")
        {
            var input = Read<ScenarioInput>(parameters);
            ValidateInput(input);
            lock (gate)
            {
                if (sessions.Count >= 4) throw new ScenarioFault("SESSION_LIMIT", "sessionId");
                defaultRules ??= new(data);
                var session = CombatReplaySession.Open(data, input, defaultRules);
                sessions.Add(session.SessionId, new(session));
                return Task.FromResult<object>(new { sessionId = session.SessionId, manifest = session.Manifest,
                    tick = 0, frame = session.InitialFrame });
            }
        }
        // Read the complete shape before resolving identity, including unknown-field and null checks.
        return method switch
        {
            "scenario.step" => Step(Read<StepRequest>(parameters), delivered),
            "scenario.apply" => Apply(Read<ApplyRequest>(parameters), delivered),
            "scenario.observe" => Observe(Read<ObserveRequest>(parameters)),
            "scenario.directionalContacts" => DirectionalContacts(Read<DirectionalContactsRequest>(parameters)),
            "scenario.frames" => Frames(Read<FramesRequest>(parameters)),
            "scenario.export" => Export(Read<ExportRequest>(parameters), delivered),
            "scenario.cancel" => Cancel(Read<SessionRequest>(parameters)),
            "scenario.close" => Close(Read<SessionRequest>(parameters), delivered),
            _ => throw new RpcFault(-32601, "Method not found."),
        };
    }

    private Task<object> Step(StepRequest request, Task delivered)
    {
        Operation(request.OpId, request.ExpectedRevision);
        if (request.Ticks is < 1 or > 3600 || request.BudgetMs <= 0)
            throw RpcFault.InvalidParams("ticks must be 1-3600 and budgetMs must be positive.");
        var worker = Find(request.SessionId);
        return worker.Run(token =>
        {
            var session = worker.Session;
            var result = session.StepOnWorker(request.OpId, request.ExpectedRevision,
                request.Ticks, request.BudgetMs, token);
            // Not part of Step timing, replies, recordings or accounting. Serialize opt-in file writes
            // across this server's session workers without introducing a collector or another buffer.
            var path = defaultRules?.AdmissionDiagnosticsPath
                ?? Environment.GetEnvironmentVariable(AdmissionDiagnostics.FileVariable);
            if (path is not null)
            {
                var buffer = session.ScriptMeasurementRun;
                lock (gate) AdmissionDiagnostics.Write(path, session.SessionId, result, session.Tick,
                    session.Revision, buffer.Operation, buffer.Revision, buffer.Tick,
                    session.ScriptRunMeasurements, session.ScriptMeasurements);
            }
            return result;
        }, delivered);
    }

    private Task<object> Apply(ApplyRequest request, Task delivered)
    {
        Operation(request.OpId, request.ExpectedRevision);
        if ((request.Source is null) == (request.Commands is null) || string.IsNullOrEmpty(request.Owner)
            || request.Commands?.Any(c => c is null || string.IsNullOrEmpty(c.Ship)
                || string.IsNullOrEmpty(c.Action)) == true)
            throw RpcFault.InvalidParams("Supply owner and exactly one of source or commands.");
        var worker = Find(request.SessionId);
        return worker.Run(_ => request.Source is not null
            ? worker.Session.ApplySource(request.OpId, request.ExpectedRevision, request.Owner, request.Source)
            : worker.Session.Apply(request.OpId, request.ExpectedRevision, request.Owner, request.Commands!),
            delivered);
    }

    private Task<object> Observe(ObserveRequest request)
        => Task.FromResult<object>(Find(request.SessionId).Read(session => session.Observe(request.Owner)));

    private Task<object> DirectionalContacts(DirectionalContactsRequest request)
    {
        var worker = Find(request.SessionId);
        // Resolve the tick and owner visibility together under the session's publication lock.
        return Task.FromResult(worker.Read(session => session.DirectionalContacts(
            request.Owner, request.Tick, request.ObserverId,
            new(request.Direction.X, request.Direction.Y, request.Direction.Z),
            request.RangeMetres, request.ConeDegrees)));
    }

    private Task<object> Frames(FramesRequest request)
        => Task.FromResult(Find(request.SessionId).Read(session =>
            session.Frames(request.FromTick, request.ToTick)));

    private Task<object> Cancel(SessionRequest request)
        => Task.FromResult(Find(request.SessionId).Cancel());

    private Task<object> Export(ExportRequest request, Task delivered)
    {
        if (string.IsNullOrWhiteSpace(request.Path)) throw RpcFault.InvalidParams("path is required.");
        var worker = Find(request.SessionId);
        return worker.Run(_ =>
        {
            try { return worker.Session.Export(request.Path); }
            catch (IOException fault) { throw new ScenarioFault("EXPORT_FAILED", "path", fault.Message); }
            catch (UnauthorizedAccessException fault)
            { throw new ScenarioFault("EXPORT_FAILED", "path", fault.Message); }
            catch (ArgumentException fault) { throw new ScenarioFault("EXPORT_FAILED", "path", fault.Message); }
            catch (NotSupportedException fault) { throw new ScenarioFault("EXPORT_FAILED", "path", fault.Message); }
        }, delivered);
    }

    private async Task<object> Close(SessionRequest request, Task delivered)
    {
        var worker = Find(request.SessionId);
        var result = await worker.Close(delivered).ConfigureAwait(false);
        lock (gate) sessions.Remove(request.SessionId);
        return result;
    }

    internal async Task CloseAllAsync()
    {
        ScenarioWorker[] remaining;
        lock (gate) remaining = sessions.Values.ToArray();
        await Task.WhenAll(remaining.Select(s => s.Close(Task.CompletedTask))).ConfigureAwait(false);
        lock (gate) sessions.Clear();
    }

    private ScenarioWorker Find(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw RpcFault.InvalidParams("sessionId is required.");
        lock (gate) return sessions.TryGetValue(id, out var worker) ? worker
            : throw new ScenarioFault("SESSION_NOT_FOUND", "sessionId");
    }

    private static void Operation(string opId, long revision)
    {
        if (!Guid.TryParseExact(opId, "D", out _) || revision < 0)
            throw RpcFault.InvalidParams("opId must be a UUID and expectedRevision must be nonnegative.");
    }

    private static void ValidateInput(ScenarioInput input)
    {
        if (input.Teams.Any(t => t is null || t.Id is null || t.Name is null || t.Color is null)
            || input.Ships.Any(s => s is null || s.Id is null || s.Team is null || s.Name is null || s.Fit is null)
            || input.Commands?.Any(c => c is null || c.Owner is null || c.Command is null
                || c.Command.Ship is null || c.Command.Action is null) == true)
            throw RpcFault.InvalidParams("Scenario arrays cannot contain null.");
    }

    private static T Read<T>(JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Object)
            throw RpcFault.InvalidParams("Expected named parameters object.");
        return parameters.Deserialize<T>(FitEvalContract.Json)!;
    }

    internal static object Error(JsonElement? id, ScenarioFault fault)
    {
        var code = fault.Code switch
        {
            "REVISION_MISMATCH" => -32001, "SESSION_BUSY" => -32002,
            "RECORD_BUDGET_EXHAUSTED" => -32003, "UNSUPPORTED_MECHANISM" => -32004,
            "SESSION_NOT_FOUND" => -32005, "SESSION_CLOSING" => -32006,
            "SESSION_LIMIT" => -32007, "VERSION_MISMATCH" => -32008,
            "SESSION_FAULTED" => -32009, "EXPORT_FAILED" => -32010,
            "INVALID_SETUP" or "INVALID_INPUT" or "INVALID_FIT" => -32602,
            _ => throw new InvalidOperationException("Unmapped scenario fault: " + fault.Code),
        };
        var errorData = new Dictionary<string, object?>
            { ["code"] = fault.Code, ["path"] = fault.Path, ["message"] = fault.Message, ["details"] = fault.Details };
        if (fault.SetupLocation is { } location) errorData.Add("setupLocation", location);
        return new { jsonrpc = "2.0", id, error = new { code, message = fault.Code, data = errorData } };
    }

    private sealed record SessionRequest(string SessionId);
    private sealed record StepRequest(string SessionId, string OpId, long ExpectedRevision,
        int Ticks = 1, int BudgetMs = 2000);
    private sealed record ApplyRequest(string SessionId, string OpId, long ExpectedRevision, string Owner,
        IReadOnlyList<ReplayCommand>? Commands = null, IReadOnlyDictionary<string, string>? Source = null);
    private sealed record ObserveRequest(string SessionId, string Owner);

    private sealed record DirectionalContactsRequest(
        string SessionId,
        string Owner,
        int Tick,
        string ObserverId,
        DirectionRequest Direction,
        double RangeMetres,
        double ConeDegrees);

    // Required constructor parameters distinguish omitted coordinates from explicit zeroes.
    private sealed record DirectionRequest(double X, double Y, double Z);
    private sealed record FramesRequest(string SessionId, int FromTick, int ToTick);
    private sealed record ExportRequest(string SessionId, string Path);
}
