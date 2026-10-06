using System.Text.Json;
using NEngine.Core.Dogma;
using NEngine.Core.Fitting;

namespace NEngine.Core.Data;

public sealed record BombGeometryTarget(string Id,int TypeId,Vec3 Position);
public sealed record BombGeometryRequest(int BombTypeId,Vec3 Position,List<BombGeometryTarget> Targets);
public sealed record GeometrySourceRecord(SdeRecordSource Source,JsonElement Row);
public sealed record SourcedTypeRadius(int TypeId,int CategoryId,double Meters,SdeRecordSource Source)
{
    public string Field { get; init; }="types.radius";
    public string UnitBinding { get; init; }="explicit_type_radius_meters_not_signature_radius";
}
public sealed record BombGeometryComparison(string Id,SourcedTypeRadius Target,Vec3 Position,IReadOnlyList<SphereRangeResult> Models);
public sealed record EveBombGeometryInput(EveDataBinding Source,BombGeometryRequest Request,SourcedTypeRadius Bomb,
    double EffectRadiusMeters,double NeutralizationGj,IReadOnlyList<BombGeometryComparison> Targets,IReadOnlyList<GeometrySourceRecord> Records)
{
    public string RuleVersion { get; init; }=EveBombGeometry.RuleVersion;
    public string GeometryRuleVersion { get; init; }=SphereGeometry.RuleVersion;
    public bool RuntimeAdmission { get; init; }
    public string Scope { get; init; }="sourced_geometry_hypotheses_no_selected_server_rule_no_damage_or_capacitor_mutation";
}

public static class EveBombGeometry
{
    public const string RuleVersion="native-void-geometry-comparison-v1";
    public static EveBombGeometryInput Compile(SdeStore store,BombGeometryRequest input)
    {
        if(input is null||input.Position is null||input.BombTypeId<=0||input.Targets is null||input.Targets.Count is <1 or >32
            ||input.Targets.Any(t=>t is null||string.IsNullOrWhiteSpace(t.Id)||t.Position is null||t.TypeId<=0)||input.Targets.Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()!=input.Targets.Count)
            throw new EngineException("BOMB_GEOMETRY_INPUT","Explicit bomb and bounded unique targets required.");
        var request=Wire.Clone(input);WorldFactory.CheckVector(request.Position);
        var records=new Dictionary<(string,int),GeometrySourceRecord>();
        JsonElement Read(string table,int id){
            if(!records.TryGetValue((table,id),out var row)){row=new(store.Source(table,id),store.Read(table,id));records.Add((table,id),row);}
            return row.Row;
        }
        SourcedTypeRadius Radius(int id,bool bomb){
            var row=Read("types",id);var group=SdeCompiler.Integer(row,"groupID");var category=SdeCompiler.Integer(Read("groups",group),"categoryID");
            if(!row.TryGetProperty("published",out var published)||!published.GetBoolean()||(bomb?group!=864:category is not (6 or 18 or 87)))
                throw new EngineException("BOMB_GEOMETRY_TYPE","Published Void bomb and ship, drone or fighter targets required.");
            if(!row.TryGetProperty("radius",out var r)||r.ValueKind!=JsonValueKind.Number||!r.TryGetDouble(out var radius)||!double.IsFinite(radius)||radius<=0||radius>1e9)
                throw new EngineException("BOMB_GEOMETRY_RADIUS","Explicit positive type radius required; no signature/default substitution.");
            return new(id,category,radius,records[("types",id)].Source);
        }
        var source=Radius(request.BombTypeId,true);var dogma=Read("typeDogma",request.BombTypeId);
        var attributes=SdeCompiler.Array(dogma,"dogmaAttributes").ToDictionary(a=>SdeCompiler.Integer(a,"attributeID"),a=>a.GetProperty("value").GetDouble());
        double Attribute(int id,int unit,string name){
            var d=Read("dogmaAttributes",id);
            if(d.GetProperty("name").GetString()!=name||SdeCompiler.Integer(d,"unitID")!=unit||!attributes.TryGetValue(id,out var value)||!double.IsFinite(value)||value<=0||value>1e9)
                throw new EngineException("BOMB_GEOMETRY_ATTRIBUTE","Exact explicit radius/neutralization metadata required.");
            return value;
        }
        var radius=Attribute(99,1,"empFieldRange");
        if(radius!=Attribute(107,1,"explosionRange"))throw new EngineException("BOMB_GEOMETRY_ATTRIBUTE","Conflicting area radius fields.");
        var amount=Attribute(97,114,"energyNeutralizerAmount");
        var targets=new List<BombGeometryComparison>();
        foreach(var target in request.Targets){
            FittingCompiler.CheckId(target.Id);var body=Radius(target.TypeId,false);
            targets.Add(new(target.Id,body,target.Position,SphereGeometry.Compare(request.Position,source.Meters,target.Position,body.Meters,radius)));
        }
        var m=store.Manifest;
        return new(new(m.Source.BuildNumber,m.Source.Sha256,m.IndexSha256,RuleVersion),request,source,radius,amount,targets,
            records.OrderBy(p=>p.Key.Item1,StringComparer.Ordinal).ThenBy(p=>p.Key.Item2).Select(p=>p.Value).ToArray());
    }
    public static void Verify(SdeStore store,EveBombGeometryInput input){
        if(input is null||Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))throw new EngineException("BOMB_GEOMETRY_BINDING","Geometry comparison differs from pinned source and requested positions.");
    }
}
