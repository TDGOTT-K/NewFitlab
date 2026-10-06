namespace NEngine.Core.Dogma;

/// <summary>Native skill identities and minimum levels. Explicit level zero retains Dogma selector identity.</summary>
public static class EveRequiredSkills
{
    static readonly (int Skill,int Level)[] Fields=[(182,277),(183,278),(184,279),(1285,1286),(1289,1287),(1290,1288)];
    public static Dictionary<int,int> Read(IReadOnlyDictionary<int,double> values,int typeId)
    {
        var required=new Dictionary<int,int>();
        foreach(var (skillAttribute,levelAttribute) in Fields)if(values.TryGetValue(skillAttribute,out var skill)&&skill!=0){
            if(!double.IsFinite(skill)||skill<1||skill>int.MaxValue||skill!=Math.Truncate(skill)
                ||!values.TryGetValue(levelAttribute,out var level)||!double.IsFinite(level)||level is <0 or >5||level!=Math.Truncate(level)
                ||!required.TryAdd((int)skill,(int)level))
                throw new EngineException("EVE_REQUIRED_SKILL",typeId.ToString());
        }
        return required;
    }
}
