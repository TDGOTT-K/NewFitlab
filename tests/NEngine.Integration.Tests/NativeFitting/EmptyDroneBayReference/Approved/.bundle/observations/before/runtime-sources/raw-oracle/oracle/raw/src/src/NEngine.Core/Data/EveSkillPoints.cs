using NEngine.Core;

namespace NEngine.Core.Data;

public sealed record EveSkillPointQuery(int BuildNumber, Dictionary<int,int> Skills);
public sealed record EveSkillPointItem(int TypeId,int Level,long? Value,string State,string? Reason,SdeValue? Rank);
public sealed record EveSkillPointResult(CatalogSource Source,string EngineVersion,string RuleVersion,string Basis,string Unit,string RuleSource,
    bool Complete,long? Total,long KnownSubtotal,List<EveSkillPointItem> Items,List<int> ExcludedTypeIds);

public static class EveSkillPoints
{
    public static EveSkillPointResult Analyze(SdeStore store,EveSkillPointQuery query){
        if(query is null||query.Skills is null||query.Skills.Count>2000||query.BuildNumber!=store.Manifest.Source.BuildNumber)
            throw new EngineException("EVE_SKILL_POINTS_INPUT","Pinned build and at most 2000 explicit skill levels are required.");
        var items=new List<EveSkillPointItem>();
        foreach(var (id,level) in query.Skills.OrderBy(x=>x.Key)){
            if(id<=0||level is <0 or >5)throw new EngineException("EVE_SKILL_POINTS_INPUT","Skill IDs must be positive and levels must be 0..5.");
            if(!store.Contains("types",id)){items.Add(new(id,level,null,"unavailable","UNKNOWN_SKILL_TYPE",null));continue;}
            var type=store.Read("types",id);var group=store.Read("groups",SdeCompiler.Integer(type,"groupID"));
            if(SdeCompiler.Integer(group,"categoryID")!=16){items.Add(new(id,level,null,"unavailable","NOT_A_SKILL",null));continue;}
            if(level==0){items.Add(new(id,level,0,"available",null,null));continue;}
            SdeValue rank;
            try{rank=store.Attribute(id,275);}catch(EngineException e) when(e.Code=="SDE_ATTRIBUTE_MISSING"){items.Add(new(id,level,null,"unavailable","MISSING_SKILL_TIME_CONSTANT",null));continue;}
            if(!double.IsFinite(rank.Value)||rank.Value<=0||rank.Value>1000){items.Add(new(id,level,null,"unavailable","INVALID_SKILL_TIME_CONSTANT",rank));continue;}
            // Round the full rank-scaled threshold, not the rank-one intermediate.
            var value=checked((long)Math.Round(250*rank.Value*Math.Pow(2,2.5*(level-1)),MidpointRounding.AwayFromZero));
            items.Add(new(id,level,value,"available",null,rank));
        }
        var excluded=items.Where(i=>i.Value is null).Select(i=>i.TypeId).ToList();var sum=items.Sum(i=>i.Value??0);
        var source=store.Manifest;
        return new(new(source.Source.BuildNumber,source.Source.Sha256,source.IndexSha256),Simulation.EngineVersion,"skill-level-sp-v1",
            "minimum_sp_at_declared_levels_omitted_untrained_not_account_progress","SP","https://wiki.eveuniversity.org/Skills_and_learning",
            excluded.Count==0,excluded.Count==0?sum:null,sum,items,excluded);
    }
}
