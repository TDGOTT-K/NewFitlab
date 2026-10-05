using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryHullScope { RawSourceHullAllowlist }
public enum EveOrdinaryHullStatus { LimitedComplete, Rejected, SourceFault }
public enum EveOrdinaryHullRuleKind { Group, Type }

public sealed class EveOrdinaryHullRule
{
    internal EveOrdinaryHullRule(int attributeId, EveOrdinaryHullRuleKind kind, int identifier,
        EveFitInstanceValue value, EveAttributeMetadata definition)
    { AttributeId = attributeId; Kind = kind; Identifier = identifier; Value = value; Definition = definition; }

    public int AttributeId { get; }
    public EveOrdinaryHullRuleKind Kind { get; }
    public int Identifier { get; }
    public EveFitInstanceValue Value { get; }
    public EveAttributeMetadata Definition { get; }
}

public sealed class EveOrdinaryHullModule
{
    internal EveOrdinaryHullModule(EveFitInstance module, int moduleIndex, int instanceIndex,
        EveTypeDogmaMetadata? typeDogma, List<EveOrdinaryHullRule> rules)
    {
        Module = module; ModuleIndex = moduleIndex; InstanceIndex = instanceIndex; TypeDogma = typeDogma;
        Rules = rules.AsReadOnly();
    }
    public EveFitInstance Module { get; }
    public int ModuleIndex { get; }
    public int InstanceIndex { get; }
    public string InstanceId => Module.Id["module.".Length..];
    public EveTypeDogmaMetadata? TypeDogma { get; }
    public IReadOnlyList<EveOrdinaryHullRule> Rules { get; }
}

public sealed class EveOrdinaryHullDetails
{
    internal EveOrdinaryHullDetails(EveOrdinaryHullModule origin, List<string> dependencies)
    {
        FieldPath = $"/items/{origin.ModuleIndex}/typeId"; TypeId = origin.Module.TypeId;
        InstanceId = origin.InstanceId; Dependencies = dependencies.AsReadOnly();
    }
    public string FieldPath { get; }
    public int TypeId { get; }
    public string InstanceId { get; }
    public string? ResourceId => null;
    public double? Used => null;
    public double? Limit => null;
    public int? SkillTypeId => null;
    public IReadOnlyList<string> Dependencies { get; }
}

public sealed class EveOrdinaryHullDiagnostic
{
    internal EveOrdinaryHullDiagnostic(EveOrdinaryHullModule origin, EveOrdinaryHullDetails details)
    { Origin = origin; Details = details; }
    public string Code => "HULL_RESTRICTION";
    public string Message => "Module requires one of its source-declared hull groups or types.";
    public string InstanceId => Origin.InstanceId;
    public EveOrdinaryHullDetails Details { get; }
    public EveOrdinaryHullModule Origin { get; }
}

public sealed class EveOrdinaryHullSourceFault
{
    internal EveOrdinaryHullSourceFault(EveFitInstance module, int moduleIndex, int instanceIndex,
        int attributeId, EveFitInstanceValue value, EveAttributeMetadata definition)
    {
        Module = module; ModuleIndex = moduleIndex; InstanceIndex = instanceIndex;
        AttributeId = attributeId; Value = value; Definition = definition;
    }
    public string Code => "HULL_RESTRICTION_SOURCE";
    public string Message => "Explicit positive group/type identifiers with matching source units required.";
    public EveOrdinaryHullDetails? Details => null;
    public IReadOnlyList<EveOrdinaryHullDiagnostic>? Issues => null;
    public EveFitInstance Module { get; }
    public int ModuleIndex { get; }
    public int InstanceIndex { get; }
    public string InstanceId => Module.Id["module.".Length..];
    public int AttributeId { get; }
    public EveFitInstanceValue Value { get; }
    public EveAttributeMetadata Definition { get; }
}

public sealed class EveOrdinaryHullResult
{
    internal EveOrdinaryHullResult(EveFitInstancePlan plan, List<EveOrdinaryHullModule> modules,
        List<EveOrdinaryHullDiagnostic> diagnostics, EveOrdinaryHullSourceFault? fault)
    { Plan = plan; CheckedModules = modules.AsReadOnly(); Diagnostics = diagnostics.AsReadOnly(); SourceFault = fault; }
    public EveFitInstancePlan Plan { get; }
    public EveOrdinaryHullScope Scope => EveOrdinaryHullScope.RawSourceHullAllowlist;
    public EveOrdinaryHullStatus Status => SourceFault is not null ? EveOrdinaryHullStatus.SourceFault
        : Diagnostics.Count != 0 ? EveOrdinaryHullStatus.Rejected : EveOrdinaryHullStatus.LimitedComplete;
    public IReadOnlyList<EveOrdinaryHullModule> CheckedModules { get; }
    public IReadOnlyList<EveOrdinaryHullDiagnostic> Diagnostics { get; }
    public EveOrdinaryHullSourceFault? SourceFault { get; }
}
