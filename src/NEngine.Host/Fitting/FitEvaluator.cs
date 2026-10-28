using System.Globalization;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

/// <summary>Admit an external full-fit request, then project one normal FittingSession evaluation.</summary>
public sealed class FitEvaluator(FittingSession session)
{
    public FitEvalResponse Evaluate(FitEvalRequest request)
    {
        var input = Admit(request);
        var result = session.EvaluateFit(input);
        foreach (var (path, attributes) in result.Items)
            foreach (var (id, value) in attributes)
                RequireFinite(value, path, id);
        foreach (var (name, value) in result.Stats) RequireFinite(value, name);
        return new(FitEvalContract.Version, FitEvalContract.EngineVersion, session.Data.Build,
            result.Items, result.Stats, result.Issues, FitEvalContract.Unsupported,
            request.IncludeStatInfo ? new FitStatMetadata(session.Data).Describe(result.Stats.Keys) : null);
    }

    internal FitInput Admit(FitEvalRequest request)
    {
        if (request.SchemaVersion != FitEvalContract.Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion {FitEvalContract.Version}.");
        RequireRole(request.HullTypeId, ItemKind.Hull);
        var modules = new FitModule[request.Modules.Count];
        for (var i = 0; i < modules.Length; i++)
        {
            var module = request.Modules[i];
            if (module is null) throw RpcFault.InvalidParams("modules cannot contain null.");
            RequireRole(module.TypeId, ItemKind.Module);
            if (module.ChargeTypeId is { } charge) RequireRole(charge, ItemKind.Charge);
            modules[i] = new(module.Rack, module.Index, module.TypeId, module.State, module.ChargeTypeId)
            {
                Mutation = AdmitMutation(module.TypeId, module.Mutation),
            };
        }
        var drones = new FitDrone[request.Drones.Count];
        for (var i = 0; i < drones.Length; i++)
        {
            var drone = request.Drones[i];
            if (drone is null) throw RpcFault.InvalidParams("drones cannot contain null.");
            RequireRole(drone.TypeId, ItemKind.Drone);
            drones[i] = new(drone.Index, drone.TypeId, drone.Count, drone.Active)
            {
                Mutation = AdmitMutation(drone.TypeId, drone.Mutation),
            };
        }
        foreach (var id in request.Implants) RequireRole(id, ItemKind.Implant);
        foreach (var id in request.Boosters) RequireRole(id, ItemKind.Booster);
        CheckLevel(request.Skills.DefaultLevel);
        foreach (var (id, level) in request.Skills.Levels)
        {
            RequireRole(id, ItemKind.Skill);
            CheckLevel(level);
        }
        var cargoStacks = request.Cargo is null ? Array.Empty<FitCargo>() : new FitCargo[request.Cargo.Count];
        if (request.Cargo is not null)
            for (var i = 0; i < request.Cargo.Count; i++)
            {
                var cargo = request.Cargo[i];
                if (cargo is null) throw RpcFault.InvalidParams("cargo cannot contain null.");
                Type(cargo.TypeId);
                if (cargo.Quantity <= 0) throw RpcFault.InvalidParams("Cargo quantity must be positive.");
                cargoStacks[i] = new(cargo.TypeId, cargo.Quantity);
            }
        return new(request.HullTypeId, modules, drones, request.Implants, request.Boosters, request.Skills)
        {
            Cargo = cargoStacks,
        };
    }

    internal static void RequireSelectedInputModule(FitInput input, string modulePath)
    {
        foreach (var module in input.Modules)
            if (module.Index >= 0 && modulePath == module.Rack.ToString().ToLowerInvariant() + ":"
                + module.Index.ToString(CultureInfo.InvariantCulture)) return;
        throw RpcFault.InvalidParams("modulePath must select a module in fit.modules.");
    }

    // Shared by fitting, capacitor usage and scenario admission; cargo remains a type-only stack.
    private FitMutation? AdmitMutation(int typeId, FitMutationRequest? request)
    {
        if (request is not null) return request.Admit(session.Data, typeId);
        // A mapped result cannot identify its inherited base or the player's complete rolls,
        // even when offline or in the drone bay. Do not evaluate an incomplete instance.
        if (session.Data.IsMutationResultType(typeId))
            throw RpcFault.InvalidParams($"MUTATION_REQUIRED: typeId {typeId} requires a complete mutation.");
        return null;
    }

    private TypeRow Type(int id)
        => session.Data.TryGetType(id, out var type) ? type
            : throw RpcFault.InvalidParams($"Unknown typeId {id}.");

    private void RequireRole(int id, ItemKind kind)
    {
        var type = Type(id);
        var matches = kind switch
        {
            ItemKind.Hull => type.CategoryId is 6 or 65,
            ItemKind.Module => type.CategoryId is 7 or 32 or 66,
            ItemKind.Charge => type.CategoryId == 8,
            ItemKind.Drone => type.CategoryId is 18 or 87,
            ItemKind.Skill => type.CategoryId == 16,
            ItemKind.Implant => type.CategoryId == 20
                && !session.Data.TryGetTypeAttribute(type, 1087, out _),
            ItemKind.Booster => type.CategoryId == 20
                && session.Data.TryGetTypeAttribute(type, 1087, out _),
            _ => throw new InvalidOperationException($"No external input role for {kind}."),
        };
        if (!matches) throw RpcFault.InvalidParams($"Type {id} is not a {kind} input.");
    }

    private static void CheckLevel(int level)
    {
        if (level is < 0 or > 5) throw RpcFault.InvalidParams("Skill levels must be between 0 and 5.");
    }

    private static void RequireFinite(double value, string path, int? attribute = null)
    {
        if (!double.IsFinite(value))
        {
            var location = attribute is { } id ? $"{path}/{id}" : path;
            throw new RpcFault(-32000, $"Non-finite evaluation value at {location}.");
        }
    }
}
