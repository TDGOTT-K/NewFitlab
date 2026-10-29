using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record SkillAdjustmentRequest(string SchemaVersion, int DataBuild, string DataSourceSha256,
    IReadOnlyList<int> TypeIds, SkillProfile Profile);
public sealed record RaisedSkill(int TypeId, int FromLevel, int ToLevel, bool WasExplicit);
public sealed record SkillAdjustmentUnavailable(int TypeId, int? Slot, string Reason);
public sealed record SkillAdjustmentResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Semantics, SkillProfile Profile, IReadOnlyList<RaisedSkill> RaisedSkills,
    IReadOnlyList<int> EvaluatedTypeIds, IReadOnlyList<SkillAdjustmentUnavailable> Unavailable, bool Complete);
