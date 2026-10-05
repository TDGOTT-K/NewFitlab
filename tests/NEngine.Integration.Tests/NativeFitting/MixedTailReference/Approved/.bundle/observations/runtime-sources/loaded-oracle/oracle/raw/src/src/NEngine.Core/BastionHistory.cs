using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Cycle-ledger ordering and historical selection. Caller must separately authenticate receipts and payments.</summary>
public static class BastionHistory
{
    public const string RuleVersion="bastion-cycle-history-before-event-v1";
    public static void Validate(IReadOnlyList<BastionCycleState> history,long now,long lastSequence)
    {
        if(history is null||history.Count>50000||now<0||lastSequence<0)
            throw new EngineException("BASTION_HISTORY","Bounded cycle history and world clock required.");
        var positions=new Dictionary<long,long>();
        void Position(long sequence,long time){
            if(sequence<=0||sequence>lastSequence||time<0||time>now||positions.TryGetValue(sequence,out var previous)&&previous!=time)
                throw new EngineException("BASTION_HISTORY","Causal event position contradicts the world clock.");
            positions[sequence]=time;
        }
        var eventOwners=new HashSet<long>();
        var commands=new HashSet<long>();var stops=new HashSet<long>();
        var causes=new HashSet<long>();
        var commandOwners=new Dictionary<long,(string Ship,string Ability)>();
        void Unique(long sequence){if(!eventOwners.Add(sequence))throw new EngineException("BASTION_HISTORY","Distinct cycle events require distinct sequence identities.");}
        foreach(var p in history){
            BastionCycle.Validate(p);
            commands.Add(p.OriginalReceiptSequence);
            var owner=(p.SourceId,p.AbilityId);
            if(commandOwners.TryGetValue(p.OriginalReceiptSequence,out var originalOwner)&&originalOwner!=owner)
                throw new EngineException("BASTION_HISTORY","An accepted activation command cannot belong to multiple entities or abilities.");
            commandOwners[p.OriginalReceiptSequence]=owner;
            Position(p.ActivationSequence,p.StartedAtUs);Unique(p.ActivationSequence);
            if(p.StopReceiptSequence is {} stop){
                Position(stop,p.StopRequestedAtUs!.Value);
                if(!stops.Add(stop))throw new EngineException("BASTION_HISTORY","A stop receipt belongs to exactly one cycle.");
            }
            if(p.EndSequence is {} end){Position(end,p.EndedAtUs!.Value);Unique(end);}
            if(p.CauseSequence is {} cause){Position(cause,p.EndedAtUs!.Value);causes.Add(cause);}
            if(p.Status=="active"&&p.DueAtUs<=now)
                throw new EngineException("BASTION_HISTORY","Settled world cannot retain a due active cycle.");
        }
        if(stops.Overlaps(eventOwners)||commands.Overlaps(eventOwners)||stops.Overlaps(commands)
            ||causes.Overlaps(eventOwners)||causes.Overlaps(commands)||causes.Overlaps(stops))
            throw new EngineException("BASTION_HISTORY","Command receipt cannot also be a cycle activation or termination.");
        long time=-1;
        foreach(var pair in positions.OrderBy(p=>p.Key)){
            if(pair.Value<time)throw new EngineException("BASTION_HISTORY","Event sequence runs backwards in simulation time.");
            time=pair.Value;
        }
        foreach(var group in history.GroupBy(p=>(p.SourceId,p.AbilityId))){
            BastionCycleState? previous=null;
            foreach(var p in group.OrderBy(p=>p.ActivationSequence)){
                if(previous is not null){
                    if(previous.Status!="ended"||p.ActivationSequence<=previous.EndSequence||p.StartedAtUs<previous.EndedAtUs
                        ||p.Settings!=previous.Settings)
                        throw new EngineException("BASTION_HISTORY","Cycles overlap or change their registered settings.");
                }
                if(p.PreviousActivationSequence is {} parent){
                    if(previous is null||parent!=previous.ActivationSequence||previous.Reason!="CYCLE_EXPIRED"||!previous.Settings.AutoRepeat
                        ||p.StartedAtUs!=previous.DueAtUs||p.OriginalReceiptSequence!=previous.OriginalReceiptSequence)
                        throw new EngineException("BASTION_HISTORY","Renewal must link the immediately preceding eligible cycle and its original command.");
                }else if(previous is not null&&p.OriginalReceiptSequence<=previous.EndSequence){
                    throw new EngineException("BASTION_HISTORY","A fresh activation after a cycle needs a new accepted command.");
                }
                previous=p;
            }
        }
    }

    // Exclusive event cursor, matching native mode historical queries. This separates events
    // at one microsecond; a time-only lookup cannot distinguish paid renewal from its predecessor.
    public static BastionCycleState? BeforeEvent(IReadOnlyList<BastionCycleState> history,string ship,string ability,long sequence)
    {
        if(sequence<=0)throw new EngineException("BASTION_HISTORY_CURSOR","Positive exclusive event sequence required.");
        var matches=history.Where(p=>p.SourceId==ship&&p.AbilityId==ability&&p.ActivationSequence<sequence
            &&(p.EndSequence is null||p.EndSequence>=sequence)).ToArray();
        if(matches.Length>1)throw new EngineException("BASTION_HISTORY","Overlapping active cycles at historical event position.");
        return matches.SingleOrDefault();
    }

    public static DogmaGraph GraphBeforeEvent(DogmaGraph graph,EveBastionInput input,IReadOnlyList<BastionCycleState> history,
        string ship,long sequence,long now,long lastSequence)
    {
        Validate(history,now,lastSequence);
        if(sequence<=0||lastSequence==long.MaxValue||sequence>lastSequence+1)
            throw new EngineException("BASTION_HISTORY_CURSOR","Historical event position exceeds retained world sequence.");
        var active=BeforeEvent(history,ship,input.ModuleId,sequence);
        if(history.Where(p=>p.SourceId==ship&&p.AbilityId==input.ModuleId).Any(p=>p.Settings.DurationUs!=input.DurationUs
            ||p.Settings.AutoRepeat==input.DisallowAutoRepeat||p.Settings.SourcedCost!=input.CapacitorCostGJ))
            throw new EngineException("BASTION_HISTORY_BINDING","Historical cycle settings differ from the verified native source.");
        return EveBastionGraph.Apply(graph,input,active is not null);
    }
}
