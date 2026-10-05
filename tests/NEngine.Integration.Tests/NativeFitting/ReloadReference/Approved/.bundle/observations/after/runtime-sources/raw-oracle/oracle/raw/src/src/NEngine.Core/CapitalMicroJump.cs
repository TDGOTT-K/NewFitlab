using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CapitalMicroJumpWarpRestriction(long CompletionSequence,long StartedAtUs,long ExpiresAtUs,string Policy);

public static class CapitalMicroJump
{
    public const string SinglePolicy="native-capital-ship-mjd-completion-heading-termination-cooldown-experiment-v1";
    public const string FieldPolicy="native-capital-mjfg-50-4-completion-active-blocker-override-postjump-warp-lockout-experiment-v1";
    public const string WarpRestrictionPolicy="native-mjd-5687-completed-ships-half-open-warp-only-experiment-v1";
    public static bool Type(int type)=>type is 83465 or 83485 or 88712;
    public static bool Field(ShipMicroJumpSettings? settings)=>settings?.Group?.Policy==FieldPolicy;
    public static int ParticipantLimit(EveBattleRequest request)=>request.Participants?.Any(p=>p?.ShipMicroJumpExperiment?.Policy==FieldPolicy)==true?128:32;
    public static int ParticipantLimit(Scenario scenario)=>scenario.Ships.Any(s=>s.FittingGraph?.ShipJumps.Values.Any(j=>j.TypeId==83485)==true
        &&s.Abilities.Any(a=>Field(a.ShipJump)))?128:32;
    public static bool? ReceiverCapital(WorldState world,ShipState ship,EveFittingGraphSnapshot source){
        if(!world.FittingGraphs.TryGetValue(ship.Id,out var native)||native.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="ship") is not {CategoryId:6})return null;
        var definition=source.Graph.Definitions.GetValueOrDefault(1785);
        if(source.Source.BuildNumber!=3503375||native.Snapshot.Source!=source.Source
            ||definition is not {Id:1785,Name:"isCapitalSize",UnitId:137,DefaultValue:0,Stackable:true}
            ||native.Snapshot.Graph.Definitions.TryGetValue(1785,out var existing)&&existing!=definition)
            throw new EngineException("CAPITAL_MJFG_RECEIVER","Matching pinned source and complete native capital-size definition required.");
        // Ordinary hull graphs may omit this attribute; use the generator's same-source declared default without changing the retained graph.
        var graph=DogmaGraphCopy.Copy(native.Snapshot.Graph);graph.Definitions[1785]=definition;
        var evaluator=new DogmaEvaluator(graph);var t=evaluator.Evaluate("ship",1785);
        if(t.Name!="isCapitalSize"||t.UnitId!=137||t.Value is not(0 or 1))
            throw new EngineException("CAPITAL_MJFG_RECEIVER","Source-bound category-six capital-size boolean required; mass and hull names are not classifiers.");
        return t.Value==1;
    }
    // This special source declares a warp-scrambled lifetime, not the ordinary scrambler's module/MWD bundle.
    public static CapitalMicroJumpWarpRestriction? WarpRestriction(WorldState world,string ship,long time,long sequence)=>world.ShipJumps
        .Where(j=>Field(j.Settings)&&j.Status=="completed"&&j.EndSequence<sequence&&j.EndedAtUs<=time
            &&time<j.EndedAtUs+j.Settings.Group!.PostJumpScrambleUs
            &&(j.SourceId==ship||j.GroupResult?.Receivers.Any(r=>r.EntityKind=="ship"&&r.EntityId==ship&&r.Moved)==true))
        .OrderByDescending(j=>j.EndedAtUs+j.Settings.Group!.PostJumpScrambleUs).ThenByDescending(j=>j.EndSequence)
        .Select(j=>new CapitalMicroJumpWarpRestriction(j.EndSequence!.Value,j.EndedAtUs!.Value,
            checked(j.EndedAtUs.Value+j.Settings.Group!.PostJumpScrambleUs),WarpRestrictionPolicy)).FirstOrDefault();
}
