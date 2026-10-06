using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class FighterTackle
{
    public static void ValidateDefinition(WorldState w,ShipState ship){
        if(ship.Fighter?.Settings.TackleReceiver is not {} b)return;
        EveFighterTackle.Validate(b);
        if(w.FittingGraphs.ContainsKey(ship.Id)||ship.EffectResistances.GetValueOrDefault(EffectChannel.WarpScrambleStatus)!=0
            ||ship.EffectResistances.GetValueOrDefault(EffectChannel.ModuleActivationBlock)!=0
            ||ship.EffectImmunities.Contains(EffectChannel.WarpScrambleStatus)||ship.EffectImmunities.Contains(EffectChannel.ModuleActivationBlock)
            ||ship.Abilities.Any(a=>a.FighterAbility?.MovementEffectId is int id&&!EveFighterTackle.MovementEffects(b).Contains(id)))
            throw new EngineException("FIGHTER_TACKLE_BINDING","Bare fighter receiver cannot borrow ship fitting graphs, invented tackle resistance/immunity or another type's movement ability.");
    }
    public static string? TargetFailure(ShipState ship)=>ship.Fighter?.Settings.TackleReceiver is null?"WARP_NATIVE_RECEIVER_REQUIRED":
        ship.EffectResistances.GetValueOrDefault(EffectChannel.WarpScrambleStatus)!=0||ship.EffectResistances.GetValueOrDefault(EffectChannel.ModuleActivationBlock)!=0?"WARP_PERCENT_RESISTANCE_UNSUPPORTED":null;
    public static IReadOnlyDictionary<string,DogmaTrace>? Query(ShipState ship,IReadOnlyList<EffectState> effects){
        if(ship.Fighter?.Settings.TackleReceiver is not {} b)return null;
        var graph=DogmaGraphCopy.Copy(b.Graph);WarpDisruption.Overlay(graph,effects);ModuleActivationBlocks.Overlay(graph,effects);WarpScrambler.Overlay(graph,effects);
        var evaluator=new DogmaEvaluator(graph);evaluator.Evaluate("ship",104);evaluator.Evaluate("ship",1470);VortonReceiver.Evaluate(evaluator,"ship");FighterMissileReceiver.Evaluate(evaluator,"ship");return evaluator.Traces();
    }
}
