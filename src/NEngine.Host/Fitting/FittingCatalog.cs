using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Host.Fitting;

public sealed record CatalogSearchRequest(string Query = "", bool Prefix = true,
    int? GroupId = null, int? CategoryId = null, bool PublishedOnly = true, int Offset = 0, int Limit = 50);
public sealed record CatalogTypeRequest(int TypeId);
public sealed record CatalogChargesRequest(int ModuleTypeId, bool PublishedOnly = true,
    int Offset = 0, int Limit = 50);
public sealed record CatalogTypeSummary(int TypeId, string Name, int GroupId, int CategoryId, bool Published,
    IReadOnlyDictionary<string, string> Names, IReadOnlyDictionary<string, string> GroupNames,
    IReadOnlyDictionary<string, string> CategoryNames);
public sealed record CatalogPage(int Total, int Offset, IReadOnlyList<CatalogTypeSummary> Types);
public sealed record CatalogTypeInfo(CatalogTypeSummary Type, string GroupName, Rack? Rack,
    IReadOnlyDictionary<int, double> Attributes, IReadOnlyList<SkillRequirement> RequiredSkills,
    IReadOnlyDictionary<int, CatalogAttributeInfo> AttributeInfo,
    CatalogSlots? Slots, CatalogHardpoints? Hardpoints,
    IReadOnlyList<ModuleState>? MetadataStates, IReadOnlyList<ModuleState>? AcceptedStates,
    IReadOnlyList<string> Unsupported);
public sealed record CatalogSlots(double? High, double? Med, double? Low, double? Rig, double? Sub);
public sealed record CatalogHardpoints(double? Turret, double? Launcher);
public sealed record CatalogAttributeInfo(string Name, IReadOnlyDictionary<string, string> DisplayName,
    int? UnitId, CatalogUnitInfo? Unit);
public sealed record CatalogUnitInfo(IReadOnlyDictionary<string, string> DisplayName);
public sealed record CatalogGroup(int GroupId, string Name, bool Published);
public sealed record CatalogCategory(int CategoryId, IReadOnlyList<CatalogGroup> Groups);
public sealed record EngineInfo(string SchemaVersion, string EngineVersion, int DataBuild, string DataSourceSha256,
    IReadOnlyList<string> Unsupported, IReadOnlyList<CatalogCategory> Categories);

/// <summary>Read-only discovery over the existing complete static library; no inferred game rules.</summary>
public sealed class FittingCatalog
{
    private readonly StaticData data;
    private readonly CatalogNames names;
    private readonly CatalogTypeSummary[] types;
    private readonly Dictionary<int, string> traditionalAliases = [];

    public FittingCatalog(StaticData data)
    {
        this.data = data;
        names = new(data);
        types = BuildTypes();
        foreach (var type in types)
            if (type.Names.TryGetValue("zh", out var chinese))
                traditionalAliases.Add(type.TypeId, OpenCcConverter.Traditional.Convert(chinese));
    }

    public CatalogPage Search(CatalogSearchRequest request)
    {
        CheckPage(request.Offset, request.Limit);
        var matches = types.Where(t => (!request.PublishedOnly || t.Published)
            && (request.GroupId is null || t.GroupId == request.GroupId)
            && (request.CategoryId is null || t.CategoryId == request.CategoryId)
            && (t.Names.Values.Any(name => Matches(name, request))
                || (traditionalAliases.TryGetValue(t.TypeId, out var alias) && Matches(alias, request))));
        return Page(matches, request.Offset, request.Limit);
    }

    private static bool Matches(string name, CatalogSearchRequest request) => request.Prefix
        ? name.StartsWith(request.Query, StringComparison.OrdinalIgnoreCase)
        : name.Contains(request.Query, StringComparison.OrdinalIgnoreCase);

    public CatalogTypeInfo Type(int id)
    {
        var type = RequireType(id);
        var found = data.TryGetGroup(type.GroupId, out var group);
        Invariant.Check(found, "Imported type references an existing SDE group.");
        var attributes = new Dictionary<int, double>();
        var attributeInfo = new Dictionary<int, CatalogAttributeInfo>();
        foreach (var attribute in data.TypeAttributes(type))
        {
            attributes.Add(attribute.AttributeId, attribute.Value);
            var definition = data.Attribute(attribute.AttributeId);
            var unit = definition.UnitId >= 0 ? new CatalogUnitInfo(names.Get(SdeNameKind.Unit, definition.UnitId))
                : null;
            attributeInfo.Add(attribute.AttributeId, new(data.Name(definition),
                names.Get(SdeNameKind.Attribute, attribute.AttributeId),
                definition.UnitId >= 0 ? definition.UnitId : null, unit));
        }
        var hull = type.CategoryId is 6 or 65;
        var module = type.CategoryId is 7 or 32 or 66;
        return new(Summary(type), data.Name(group.NameStart, group.NameLength),
            FitModuleRacks.Declared(data, type), attributes, data.RequiredSkills(type).ToArray(), attributeInfo,
            hull ? new(FitHullLayout.Slot(data, type, Rack.High), FitHullLayout.Slot(data, type, Rack.Med),
                FitHullLayout.Slot(data, type, Rack.Low), FitHullLayout.Slot(data, type, Rack.Rig),
                FitHullLayout.Slot(data, type, Rack.Sub)) : null,
            hull ? new(FitHullLayout.Turret(data, type), FitHullLayout.Launcher(data, type)) : null,
            module ? FitModuleStates.MetadataStates(data, type) : null,
            module ? FitModuleStates.AcceptedStates(data, type) : null,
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

    private CatalogTypeSummary[] BuildTypes()
    {
        var summaries = new CatalogTypeSummary[data.Types.Length];
        for (var i = 0; i < summaries.Length; i++) summaries[i] = Summary(data.Types[i]);
        return summaries.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.TypeId).ToArray();
    }

    internal CatalogTypeSummary Summary(in TypeRow type)
        => new(type.TypeId, data.Name(type), type.GroupId, type.CategoryId, type.Published,
            names.Get(SdeNameKind.Type, type.TypeId), names.Get(SdeNameKind.Group, type.GroupId),
            names.Get(SdeNameKind.Category, type.CategoryId));
}
