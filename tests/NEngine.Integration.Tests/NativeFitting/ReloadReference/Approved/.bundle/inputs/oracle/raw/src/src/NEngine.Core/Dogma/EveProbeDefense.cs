namespace NEngine.Core.Dogma;

public sealed record EveProbeDefenseInput(LayeredDefense Defense,double SignatureRadiusMeters);

/// <summary>Identical native layer and signature provenance for deployed probe families.</summary>
public static class EveProbeDefense
{
    public static EveProbeDefenseInput Read(Func<int,int,bool,double> read,string diagnostic){
        var defense=new LayeredDefense(LayeredDamage.RuleVersion,ShipMetrics.DefenseAttributes.Select(row=>{
            var hp=read(row.Hp,113,row.Name!="hull");
            return new DefenseLayer(row.Name,hp,hp,new(read(row.Em,108,true),read(row.Explosive,108,true),read(row.Kinetic,108,true),read(row.Thermal,108,true)));
        }).ToList());LayeredDamage.Validate(defense);
        var signature=read(552,1,false);if(signature<=0)throw new EngineException(diagnostic,"Positive sourced probe signature required.");
        return new(defense,signature);
    }
}
