using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveTacticalModeProjection(int TypeId,string Mode,int HullTypeId,double SwitchCooldownSeconds)
{
    public string MappingPolicy => EveTacticalModes.MappingPolicy;
    public string Scope => "static_fitting_only";
}

public static class EveTacticalModes
{
    // Curated identities, not an SDE relationship table. In particular, mode raceID is not reliable.
    public const string MappingPolicy="curated-tactical-modes-3503375-v2";
    private static readonly Dictionary<int,int[]> HullModes=new(){
        [34317]=[34319,34323,34321], [34562]=[34564,34566,34570],
        [34828]=[35676,35677,35678], [35683]=[35686,35687,35688],
        [89808]=[90060,90062,90064]};
    public static IReadOnlyList<int> Types(int hull)=>HullModes.TryGetValue(hull,out var modes)?modes.ToArray():[];
    public static void Validate(SdeStore store,DogmaItem hull,int? mode)
    {
        if(hull.GroupId!=1305){
            if(mode is not null)throw new EngineException("EVE_MODE_HULL","Only admitted tactical destroyers accept a mode.");
            return;
        }
        if(store.Manifest.Source.BuildNumber!=3503375||!HullModes.TryGetValue(hull.TypeId,out var modes))
            throw new EngineException("EVE_MODE_MAPPING","No verified mode mapping for this hull/build.");
        if(mode is null)throw new EngineException("EVE_MODE_REQUIRED","Select an explicit tactical mode; there is no neutral fitting mode.");
        if(!modes.Contains(mode.Value))throw new EngineException("EVE_MODE_HULL","Mode does not belong to this hull.");
        var type=store.Read("types",mode.Value);
        if(SdeCompiler.Integer(type,"groupID")!=1306||SdeCompiler.Integer(store.Read("groups",1306),"categoryID")!=7)
            throw new EngineException("EVE_MODE_METADATA","Expected an official ship modifier type.");
    }
    public static EveTacticalModeProjection Project(DogmaEvaluator evaluator,int hull,int mode)
    {
        var cooldown=evaluator.Evaluate("ship",1985);
        if(cooldown.UnitId!=101||!double.IsFinite(cooldown.Value)||cooldown.Value<=0)
            throw new EngineException("EVE_MODE_COOLDOWN","Positive millisecond stanceSwitchTime required.");
        return new(mode,new[]{"defense","propulsion","sharpshooter"}[Array.IndexOf(HullModes[hull],mode)],hull,cooldown.Value/1000);
    }
}
