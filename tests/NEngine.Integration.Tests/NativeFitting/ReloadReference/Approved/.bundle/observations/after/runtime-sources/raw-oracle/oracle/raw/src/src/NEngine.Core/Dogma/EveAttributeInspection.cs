using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveAttributeQuery(string ItemId,int AttributeId,bool AllowDeclaredDefault=false);
public sealed record EveAttributeReadout(EveAttributeQuery Query,string State,string? Reason,int? TypeId,DogmaTrace? Trace,EveAttributeMetadata? Metadata);
public sealed record EveAttributeInspection(EveDataBinding Source,string FitHash,bool StaticCoverageComplete,List<EveAttributeReadout> Items,
    IReadOnlyDictionary<string,DogmaTrace> Traces,List<FitIssue> Errors,List<FitIssue> Warnings,List<EveEffectStatus> Coverage)
{
    public string RuleVersion=>"fit-attribute-inspection-v1";
    public string Scope=>"read_only_authoritative_dogma_queries_not_installation_or_combat_admission";
}
