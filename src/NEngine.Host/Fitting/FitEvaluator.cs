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
            result.Items, result.Stats, result.Issues, FitEvalContract.Unsupported);
    }

    private FitInput Admit(FitEvalRequest request)
    {
        if (request.SchemaVersion != FitEvalContract.Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion {FitEvalContract.Version}.");
        var hull = Type(request.HullTypeId);
        if (hull.CategoryId is not (6 or 65))
            throw RpcFault.InvalidParams("hullTypeId must identify a ship or structure.");
        var modules = new FitModule[request.Modules.Count];
        for (var i = 0; i < modules.Length; i++)
        {
            var module = request.Modules[i];
            if (module is null) throw RpcFault.InvalidParams("modules cannot contain null.");
            Type(module.TypeId);
            if (module.ChargeTypeId is { } charge) Type(charge);
            modules[i] = new(module.Rack, module.Index, module.TypeId, module.State, module.ChargeTypeId);
        }
        var drones = new FitDrone[request.Drones.Count];
        for (var i = 0; i < drones.Length; i++)
        {
            var drone = request.Drones[i];
            if (drone is null) throw RpcFault.InvalidParams("drones cannot contain null.");
            Type(drone.TypeId);
            drones[i] = new(drone.Index, drone.TypeId, drone.Count, drone.Active);
        }
        foreach (var id in request.Implants) Type(id);
        foreach (var id in request.Boosters) Type(id);
        CheckLevel(request.Skills.DefaultLevel);
        foreach (var (id, level) in request.Skills.Levels)
        {
            if (Type(id).CategoryId != 16) throw RpcFault.InvalidParams($"Type {id} is not a skill.");
            CheckLevel(level);
        }
        if (request.Cargo is not null)
            foreach (var cargo in request.Cargo)
            {
                if (cargo is null) throw RpcFault.InvalidParams("cargo cannot contain null.");
                Type(cargo.TypeId);
                if (cargo.Quantity <= 0) throw RpcFault.InvalidParams("Cargo quantity must be positive.");
            }
        // Reserved for #318: cargo round-trips in the v1 DTO but never enters Dogma or affects stats.
        return new(request.HullTypeId, modules, drones, request.Implants, request.Boosters, request.Skills);
    }

    private TypeRow Type(int id)
        => session.Data.TryGetType(id, out var type) ? type
            : throw RpcFault.InvalidParams($"Unknown typeId {id}.");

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
