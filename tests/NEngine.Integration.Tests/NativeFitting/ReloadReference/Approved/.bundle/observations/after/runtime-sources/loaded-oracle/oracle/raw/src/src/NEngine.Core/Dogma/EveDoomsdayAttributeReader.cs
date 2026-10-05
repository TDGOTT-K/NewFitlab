using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>Read explicitly present fitted attributes; never substitute metadata defaults for missing sources.</summary>
internal sealed class EveDoomsdayAttributeReader(SdeStore store,DogmaGraph graph,string source,string code)
{
    readonly DogmaItem native=graph.Items.Single(i=>i.Id==source);
    public Dictionary<string,DogmaTrace> Inputs {get;}=new(StringComparer.Ordinal);
        public double Read(int id,int? unit){
            if(!native.Attributes.ContainsKey(id))throw new EngineException(code,"Explicit source attribute required: "+id);
            if(!graph.Definitions.ContainsKey(id)){
                var d=store.Read("dogmaAttributes",id);graph.Definitions[id]=new(id,d.GetProperty("name").GetString()!,d.TryGetProperty("unitID",out var u)?u.GetInt32():null,
                    d.TryGetProperty("defaultValue",out var v)?v.GetDouble():null,d.GetProperty("stackable").GetBoolean());
            }
            var t=new DogmaEvaluator(graph).Evaluate(source,id);if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException(code,"Finite source with expected unit required: "+id);
            Inputs[t.Key]=t;return t.Value;
        }
        public double Nonnegative(int id,int unit,bool positive=false){var n=Read(id,unit);if(n<0||positive&&n==0)throw new EngineException(code,"Nonnegative source required: "+id);return n;}
        public long Time(int id,bool zero=false){var n=Read(id,101)*1000;if(n<(zero?0:1)||n>3_600_000_000||n!=Math.Truncate(n))throw new EngineException(code,"Bounded integral microsecond clock required.");return (long)n;}
        public int Integer(int id,int? unit){var n=Read(id,unit);if(n<1||n>int.MaxValue||n!=Math.Truncate(n))throw new EngineException(code,"Positive integer identity required.");return (int)n;}
        public bool Flag(int id,int? unit){var n=Read(id,unit);if(n is not(0 or 1))throw new EngineException(code,"Boolean source flag required.");return n==1;}
}
