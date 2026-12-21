using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Host.Fitting;

public sealed record CatalogSearchRequest(string Query = "", bool Prefix = true,
    int? GroupId = null, int? CategoryId = null, bool PublishedOnly = true, int Offset = 0, int Limit = 50);
public sealed record CatalogTypeRequest(int TypeId);
public sealed record CatalogChargesRequest(int ModuleTypeId, bool PublishedOnly = true,
    int Offset = 0, int Limit = 50);
public sealed record CatalogTypeSummary(int TypeId, string Name, int GroupId, int CategoryId, bool Published);
public sealed record CatalogPage(int Total, int Offset, IReadOnlyList<CatalogTypeSummary> Types);
public sealed record CatalogTypeInfo(CatalogTypeSummary Type, string GroupName, Rack? Rack,
    IReadOnlyDictionary<int, double> Attributes, IReadOnlyList<SkillRequirement> RequiredSkills,
    CatalogSlots? Slots, CatalogHardpoints? Hardpoints, IReadOnlyList<ModuleState>? States,
    IReadOnlyList<ModuleState>? AcceptedStates, IReadOnlyList<string> Unsupported);
public sealed record CatalogSlots(double? High, double? Med, double? Low, double? Rig, double? Sub);
public sealed record CatalogHardpoints(double? Turret, double? Launcher);
public sealed record CatalogGroup(int GroupId, string Name, bool Published);
public sealed record CatalogCategory(int CategoryId, IReadOnlyList<CatalogGroup> Groups);
public sealed record EngineInfo(string SchemaVersion, string EngineVersion, int DataBuild, string DataSourceSha256,
    IReadOnlyList<string> Unsupported, IReadOnlyList<CatalogCategory> Categories);

/// <summary>Read-only discovery over the existing complete static library; no inferred game rules.</summary>
public sealed class FittingCatalog(StaticData data)
{
    private readonly CatalogTypeSummary[] types = BuildTypes(data);

    public CatalogPage Search(CatalogSearchRequest request)
    {
        CheckPage(request.Offset, request.Limit);
        var matches = types.Where(t => (!request.PublishedOnly || t.Published)
            && (request.GroupId is null || t.GroupId == request.GroupId)
            && (request.CategoryId is null || t.CategoryId == request.CategoryId)
            && (request.Prefix ? t.Name.StartsWith(request.Query, StringComparison.OrdinalIgnoreCase)
                : t.Name.Contains(request.Query, StringComparison.OrdinalIgnoreCase)));
        return Page(matches, request.Offset, request.Limit);
    }

    public CatalogTypeInfo Type(int id)
    {
        var type = RequireType(id);
        var found = data.TryGetGroup(type.GroupId, out var group);
        Invariant.Check(found, "Imported type references an existing SDE group.");
        var attributes = new Dictionary<int, double>();
        foreach (var attribute in data.TypeAttributes(type)) attributes.Add(attribute.AttributeId, attribute.Value);
        var hull = FitInputRoles.Matches(data, type, ItemKind.Hull);
        var module = FitInputRoles.Matches(data, type, ItemKind.Module);
        var slots = hull ? new CatalogSlots(FitHullLayout.Slots(data, type, Rack.High),
            FitHullLayout.Slots(data, type, Rack.Med), FitHullLayout.Slots(data, type, Rack.Low),
            FitHullLayout.Slots(data, type, Rack.Rig), FitHullLayout.Slots(data, type, Rack.Sub)) : null;
        var hardpoints = hull ? new CatalogHardpoints(FitHullLayout.Turrets(data, type),
            FitHullLayout.Launchers(data, type)) : null;
        return new(Summary(data, type), data.Name(group.NameStart, group.NameLength),
            FitModuleRacks.Declared(data, type), attributes, data.RequiredSkills(type).ToArray(), slots, hardpoints,
            module ? FitModuleStates.Declared(data, type) : null, module ? FitModuleStates.Accepted() : null,
            hull || type.CategoryId == 32 ? ["subsystem.contributions"] : []);
    }

    public CatalogPage Charges(CatalogChargesRequest request)
    {
        CheckPage(request.Offset, request.Limit);
        var module = RequireType(request.ModuleTypeId);
        var matches = types.Where(t => t.CategoryId == 8 && (!request.PublishedOnly || t.Published)
            && FitCharges.DeclaredCompatible(data, module, data.Type(t.TypeId)));
        return Page(matches, request.Offset, request.Limit);
    }

    public EngineInfo Info()
    {
        var categories = new SortedDictionary<int, List<CatalogGroup>>();
        foreach (var group in data.Groups)
        {
            if (!categories.TryGetValue(group.CategoryId, out var groups))
                categories.Add(group.CategoryId, groups = []);
            groups.Add(new(group.GroupId, data.Name(group.NameStart, group.NameLength), group.Published));
        }
        var tree = categories.Select(c => new CatalogCategory(c.Key, c.Value.OrderBy(g => g.GroupId).ToArray()));
        return new(FitEvalContract.Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256,
            FitEvalContract.Unsupported, tree.ToArray());
    }

    private TypeRow RequireType(int id)
        => data.TryGetType(id, out var type) ? type : throw RpcFault.InvalidParams($"Unknown typeId {id}.");

    private static void CheckPage(int offset, int limit)
    {
        if (offset < 0 || limit is < 1 or > 500)
            throw RpcFault.InvalidParams("offset must be nonnegative; limit must be between 1 and 500.");
    }

    private static CatalogPage Page(IEnumerable<CatalogTypeSummary> matches, int offset, int limit)
    {
        var all = matches.ToArray();
        return new(all.Length, offset, all.Skip(offset).Take(limit).ToArray());
    }

    private static CatalogTypeSummary[] BuildTypes(StaticData data)
    {
        var summaries = new CatalogTypeSummary[data.Types.Length];
        for (var i = 0; i < summaries.Length; i++) summaries[i] = Summary(data, data.Types[i]);
        return summaries.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.TypeId).ToArray();
    }

    private static CatalogTypeSummary Summary(StaticData data, in TypeRow type)
        => new(type.TypeId, data.Name(type), type.GroupId, type.CategoryId, type.Published);
}
