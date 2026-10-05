using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>One owned result per ship, valid only for exactly equal query inputs. Never serialized into the world.</summary>
internal sealed class CapabilityReuse
{
    private sealed record Entry(string InputJson,NativeMotionBinding? Binding,string ResultJson);
    private readonly Dictionary<string,Entry> entries=new(StringComparer.Ordinal);
    internal long Hits { get; private set; }
    internal long Misses { get; private set; }
    public void Prune(WorldState world){foreach(var id in entries.Keys.Where(id=>!world.Ships.Any(s=>s.Id==id)).ToArray())entries.Remove(id);}
    public CapabilitySnapshot Query(WorldState world,string shipId){
        if(world.NativeDrones.ContainsKey(shipId)||world.FittingGraphs.GetValueOrDefault(shipId) is {} modeBinding&&(modeBinding.ReactiveArmor.Count>0||modeBinding.Bastions.Count>0||modeBinding.CycleModes.Count>0||modeBinding.AncillaryRepairs.Count>0||modeBinding.MutadaptiveRepairs.Count>0))return EffectSystem.Query(world,shipId);
        var ship=world.Ships.Single(s=>s.Id==shipId);
        var effects=world.Effects.Where(e=>e.TargetId==shipId&&e.Status=="active").OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        var input=Wire.Encode(new{doomsdayImmobile=Doomsdays.Immobile(world,shipId),world.TimeUs,world.RemoteRepairEnvironment,ship=ship with{Capabilities=null},effects,
            rangedSources=effects.Where(e=>e.FalloffMeters is not null).Select(e=>new{e.SourceId,world.Ships.Single(s=>s.Id==e.SourceId).Position}).ToArray(),
            busy=world.FighterActivations.Where(a=>a.SquadronId==shipId&&FighterMwd.BusyUntil(world,a)>world.TimeUs).ToArray(),
            shipJumps=world.ShipJumps.Where(j=>j.SourceId==shipId&&j.Status=="preparing").ToArray(),
            preparingJumps=FighterJump.Preparing(world,shipId).ToArray(),service=FighterServiceSystem.View(world,shipId)});
        var binding=world.FittingGraphs.GetValueOrDefault(shipId);entries.TryGetValue(shipId,out var prior);
        var sameBinding=prior is not null&&BindingsEqual(binding,prior.Binding);
        if(prior is not null&&sameBinding&&prior.InputJson==input){Hits++;return Wire.Parse<CapabilitySnapshot>(prior.ResultJson);}
        var result=EffectSystem.Query(world,shipId);Misses++;
        entries[shipId]=new(input,sameBinding?prior!.Binding:binding is null?null:Wire.Clone(binding),Wire.Encode(result));
        return result;
    }
    private static bool MapEqual<K,V>(IReadOnlyDictionary<K,V> a,IReadOnlyDictionary<K,V> b) where K:notnull {
        if(a.Count!=b.Count)return false;
        foreach(var (key,value) in a)if(!b.TryGetValue(key,out var other)||!ValueEqual(value,other))return false;
        return true;
    }
    private static bool SameDouble(double? a,double? b)=>a.HasValue==b.HasValue&&(!a.HasValue||BitConverter.DoubleToInt64Bits(a.Value)==BitConverter.DoubleToInt64Bits(b!.Value));
    private static bool ValueEqual<V>(V a,V b){
        if(typeof(V)==typeof(DogmaValue)&&a is DogmaValue x&&b is DogmaValue y)return x with{Value=y.Value}==y&&SameDouble(x.Value,y.Value);
        if(typeof(V)==typeof(DogmaAttribute)&&a is DogmaAttribute p&&b is DogmaAttribute q)return p with{DefaultValue=q.DefaultValue}==q&&SameDouble(p.DefaultValue,q.DefaultValue);
        if(typeof(V)==typeof(PropulsionSettings))return Wire.Encode(a)==Wire.Encode(b);
        return EqualityComparer<V>.Default.Equals(a,b);
    }
    // Compare mutable graph containers with an owned copy, not their caller-supplied hash labels.
    // Record comparisons preserve all scalar fields and fail closed for future unhandled reference fields.
    private static bool BindingsEqual(NativeMotionBinding? a,NativeMotionBinding? b){
        if(a is null||b is null)return a is null&&b is null;
        if(a with{ShipJumps=b.ShipJumps,Cloaking=b.Cloaking,Snapshot=b.Snapshot,Propulsion=b.Propulsion,ActivationCosts=b.ActivationCosts,ChargeVariants=b.ChargeVariants,ScriptVariants=b.ScriptVariants,AmmoCargo=b.AmmoCargo,WeaponHeat=b.WeaponHeat}!=b
            ||(a.ShipJumps.Count!=0||b.ShipJumps.Count!=0)&&Wire.Encode(a.ShipJumps)!=Wire.Encode(b.ShipJumps)
            ||Wire.Encode(a.Cloaking)!=Wire.Encode(b.Cloaking)
            ||!MapEqual(a.Propulsion,b.Propulsion)||!MapEqual(a.ActivationCosts,b.ActivationCosts)
            ||(a.ChargeVariants.Count!=0||b.ChargeVariants.Count!=0)&&Wire.Encode(a.ChargeVariants)!=Wire.Encode(b.ChargeVariants)
            ||(a.ScriptVariants.Count!=0||b.ScriptVariants.Count!=0)&&Wire.Encode(a.ScriptVariants)!=Wire.Encode(b.ScriptVariants)
            ||Wire.Encode(a.AmmoCargo)!=Wire.Encode(b.AmmoCargo)||Wire.Encode(a.WeaponHeat)!=Wire.Encode(b.WeaponHeat))return false;
        var x=a.Snapshot;var y=b.Snapshot;
        if(x with{Graph=y.Graph,EvaluationKeys=y.EvaluationKeys}!=y||!x.EvaluationKeys.SequenceEqual(y.EvaluationKeys,StringComparer.Ordinal))return false;
        var g=x.Graph;var h=y.Graph;
        if(g with{Definitions=h.Definitions,Items=h.Items,Modifiers=h.Modifiers}!=h||!MapEqual(g.Definitions,h.Definitions)||g.Items.Count!=h.Items.Count||g.Modifiers.Count!=h.Modifiers.Count)return false;
        for(var i=0;i<g.Items.Count;i++){
            var p=g.Items[i];var q=h.Items[i];
            if(p with{Attributes=q.Attributes,RequiredSkills=q.RequiredSkills}!=q||!MapEqual(p.Attributes,q.Attributes)||!MapEqual(p.RequiredSkills,q.RequiredSkills))return false;
        }
        for(var i=0;i<g.Modifiers.Count;i++){
            var p=g.Modifiers[i];var q=h.Modifiers[i];
            if(p with{Formula=q.Formula}!=q||!FormulaEqual(p.Formula,q.Formula,0))return false;
        }
        return true;
    }
    private static bool FormulaEqual(DogmaFormula? a,DogmaFormula? b,int depth){
        if(a is null||b is null)return a is null&&b is null;
        if(depth>64||a with{Arguments=b.Arguments,Constant=b.Constant}!=b||!SameDouble(a.Constant,b.Constant)||a.Arguments.Count!=b.Arguments.Count)return false;
        for(var i=0;i<a.Arguments.Count;i++)if(!FormulaEqual(a.Arguments[i],b.Arguments[i],depth+1))return false;
        return true;
    }
}
