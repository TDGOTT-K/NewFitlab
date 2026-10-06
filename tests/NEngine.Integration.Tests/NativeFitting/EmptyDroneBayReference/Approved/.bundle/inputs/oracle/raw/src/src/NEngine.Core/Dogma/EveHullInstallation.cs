using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

/// <summary>Source-declared installation allowlist, independent of module state.</summary>
internal static class EveHullInstallation
{
    internal sealed record Rule(int AttributeId,bool Group,int Value);
    internal static Rule[] Rules(IEnumerable<(int Id,string Name,int? Unit,double Value)> values){
        var rules=new List<Rule>();
        foreach(var value in values){
            var group=value.Name.StartsWith("canFitShipGroup",StringComparison.Ordinal);
            var type=value.Name.StartsWith("canFitShipType",StringComparison.Ordinal)||value.Name=="fitsToShipType";
            if(!group&&!type)continue;
            if(value.Unit!=(group?115:116)||!double.IsFinite(value.Value)||value.Value<=0||value.Value>int.MaxValue||value.Value!=Math.Truncate(value.Value))
                throw new EngineException("HULL_RESTRICTION_SOURCE","Explicit positive group/type identifiers with matching source units required.");
            rules.Add(new(value.Id,group,(int)value.Value));
        }
        return rules.ToArray();
    }
    internal static bool Allows(int hull,int group,IReadOnlyList<Rule> rules)=>rules.Count==0||rules.Any(r=>r.Value==(r.Group?group:hull));
    public static FitIssue? Check(DogmaGraph graph,DogmaItem ship,DogmaItem module,string instanceId,int index){
        var rules=Rules(module.Attributes.Select(p=>(p.Key,graph.Definitions[p.Key].Name,graph.Definitions[p.Key].UnitId,p.Value.Value)));
        return Allows(ship.TypeId,ship.GroupId,rules)?null:new("HULL_RESTRICTION","Module requires one of its source-declared hull groups or types.",instanceId){
            Details=new("/items/"+index+"/typeId",module.TypeId,instanceId,Dependencies:rules.Select(r=>module.Id+"/"+r.AttributeId).Order(StringComparer.Ordinal).ToArray())};
    }
}
