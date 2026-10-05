using System.Text.Json;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record MiningCrystalBinding(InstalledCrystal Crystal,int TargetTypeListId,IReadOnlyList<int> TargetTypeIds);
public sealed record MiningCrystalCycle(string CrystalId,CrystalWearSettings SampledSettings,CrystalWearSample Wear);
public sealed record MiningCrystalView(string Id,int TypeId,decimal Damage,decimal Hitpoints,bool Destroyed,long PaidCycles,int TargetTypeListId,IReadOnlyList<int> TargetTypeIds);

/// <summary>Fixed loaded crystal, matching target only, wear at paid-cycle start experiment.</summary>
public static class MiningCrystals
{
    public const string Policy="native-loaded-mining-crystal-matching-type-paid-start-wear-experiment-v1";
    public const string TypeListsSha256="a759afb3394e048fbba2b191827e0151fe551ec7d83dd89f84a558232a0fed05";
    static readonly Lazy<Dictionary<int,int[]>> Lists=new(()=>{
        using var stream=typeof(MiningCrystals).Assembly.GetManifestResourceStream("NEngine.MiningTypeLists.jsonl")!;using var reader=new StreamReader(stream);var bytes=System.Text.Encoding.UTF8.GetBytes(reader.ReadToEnd());
        if(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes))!=TypeListsSha256)throw new EngineException("MINING_CRYSTAL_TYPELIST_SOURCE","Pinned complete typeLists bytes required.");
        return System.Text.Encoding.UTF8.GetString(bytes).Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(l=>JsonDocument.Parse(l).RootElement.Clone()).Where(r=>r.TryGetProperty("includedTypeIDs",out _)).ToDictionary(r=>r.GetProperty("_key").GetInt32(),r=>r.GetProperty("includedTypeIDs").EnumerateArray().Select(x=>x.GetInt32()).Order().ToArray());
    });
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        if(store.Manifest.Source.BuildNumber!=3503375||module.GroupId!=483||module.CategoryId!=7||charge.CategoryId!=8||charge.GroupId is not(482 or 663)
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(a=>module.Attributes.TryGetValue(a,out var value)&&value.Value==charge.GroupId)
            ||module.OtherId!=charge.Id||charge.OtherId!=module.Id||module.Attributes[128].Value!=charge.Attributes[128].Value)
            throw new EngineException("MINING_CRYSTAL_PAIR","Native modulated miner, compatible crystal group/size and reciprocal binding required.");
        if(!store.Read("types",module.TypeId).GetProperty("published").GetBoolean()||!store.Read("types",charge.TypeId).GetProperty("published").GetBoolean())throw new EngineException("MINING_CRYSTAL_SOURCE","Published source required.");
        var effects=SdeCompiler.Array(store.Read("typeDogma",charge.TypeId),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).Order();
        if(!effects.SequenceEqual(new[]{804,1200,8206}))throw new EngineException("MINING_CRYSTAL_SOURCE","Complete reviewed crystal effect package required.");
    }
    public static MiningCrystalBinding Compile(DogmaGraph graph,string module,EveCrystalInstance instance){
        var charge=graph.Items.Single(i=>i.Id=="charge."+module);var eval=new DogmaEvaluator(graph);
        double R(int a,int? unit){var t=eval.Evaluate(charge.Id,a);if(!charge.Attributes.ContainsKey(a)||t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("MINING_CRYSTAL_ATTRIBUTE","Explicit native crystal attribute required: "+a);return t.Value;}
        var flag=R(786,137);var list=R(3148,null);if(flag is not(0 or 1)||list!=Math.Truncate(list)||!Lists.Value.ContainsKey((int)list))throw new EngineException("MINING_CRYSTAL_ATTRIBUTE","Native damage flag and pinned explicit target list required.");
        var settings=new CrystalWearSettings(flag==1,(decimal)R(9,113),R(783,127),(decimal)R(784,113));_=CrystalWear.Create(settings,instance.Id,instance.InitialDamage);
        return new(new(instance.Id,charge.TypeId,settings,instance.InitialDamage,Policy),(int)list,Lists.Value[(int)list].ToArray());
    }
    static MiningCrystalBinding? Binding(WorldState w,string ship,string module)=>w.MiningModules.GetValueOrDefault(ship)?.SingleOrDefault(m=>m.ModuleId==module)?.Crystal;
    static CollectionCycle[] History(WorldState w,string ship,string module)=>w.CollectionCycles.Where(c=>c.DroneId==ship&&c.ModuleId==module&&c.MiningCrystal is not null).ToArray();
    public static CrystalWearState State(WorldState w,string ship,string module,MiningCrystalBinding b){
        var history=History(w,ship,module);return new(b.Crystal.Id,b.Crystal.InitialDamage,history.LongLength,history.LongCount(c=>c.MiningCrystal!.Wear.Damaged));
    }
    public static string? Failure(WorldState w,ShipState ship,string module,CollectionSiteState site){
        if(Binding(w,ship.Id,module) is not {} b)return null;
        if(!b.TargetTypeIds.Contains(site.Remaining.Single().Key))return "MINING_CRYSTAL_TARGET_UNVERIFIED";
        var state=State(w,ship.Id,module,b);var paid=w.CollectionCycles.Any(c=>c.DroneId==ship.Id&&c.ModuleId==module&&c.Status=="pending");
        return !paid&&CrystalWear.Destroyed(b.Crystal.Settings,state)?"MINING_CRYSTAL_DESTROYED":!paid&&state.Cycles>=CrystalWear.MaximumCycles?"CRYSTAL_CYCLE_BUDGET":null;
    }
    public static MiningCrystalCycle? Pay(WorldState w,ShipState ship,string module){
        if(Binding(w,ship.Id,module) is not {} b)return null;
        var graph=NativeModeRuntime.Graph(w,ship,w.FittingGraphs[ship.Id]);
        CommandBursts.Overlay(graph,w.Effects.Where(e=>e.TargetId==ship.Id&&e.Status=="active"&&e.CommandBurst is not null).ToArray());
        var baseChance=new DogmaEvaluator(graph).Evaluate("charge."+module,783).Value;
        var settings=b.Crystal.Settings with{Probability=baseChance};CrystalWear.Validate(settings);
        var state=State(w,ship.Id,module,b);var transition=CrystalWear.AdvanceWithProbability(b.Crystal.Settings,state,w.Seed,baseChance);
        return new(b.Crystal.Id,settings,transition.Sample);
    }
    public static MiningCrystalView? Observe(WorldState w,string ship,string module){
        if(Binding(w,ship,module) is not {} b)return null;var state=State(w,ship,module,b);
        return new(b.Crystal.Id,b.Crystal.TypeId,CrystalWear.Damage(b.Crystal.Settings,state),b.Crystal.Settings.Hitpoints,CrystalWear.Destroyed(b.Crystal.Settings,state),state.Cycles,b.TargetTypeListId,b.TargetTypeIds.ToArray());
    }
}
