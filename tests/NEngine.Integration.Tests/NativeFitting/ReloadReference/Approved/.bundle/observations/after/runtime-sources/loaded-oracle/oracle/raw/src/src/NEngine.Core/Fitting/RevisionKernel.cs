namespace NEngine.Core.Fitting;

public interface IRevisionState<T> where T : class
{
    T Initial { get; }
    T Working { get; set; }
    T? Saved { get; set; }
    long Revision { get; set; }
    string Status { get; set; }
    List<T> Undo { get; }
    List<T> Redo { get; }
    Dictionary<string, EditReceipt> Receipts { get; }
}
public sealed record RevisionTransition<T>(T Session, EditReceipt Receipt, bool Replayed);

/// <summary>Shared compare-and-swap, history, save/discard and deduplication semantics for every fitting profile.</summary>
public static class RevisionKernel
{
    public static void CheckRevision<T>(IRevisionState<T> session, long expected) where T : class
    {
        if (session.Status != "open") throw new EngineException("SESSION_CLOSED", session.Status);
        if (session.Revision != expected) throw new EngineException("STALE_REVISION", $"Expected {expected}; current {session.Revision}.");
    }
    public static RevisionTransition<TState> Execute<TState,T,TCommand>(TState input,long expectedRevision,string requestId,
        string operation,List<TCommand>? commands,Func<T,List<TCommand>,T> change,Action<T> validate,bool allowDelete=false)
        where TState : IRevisionState<T> where T : class
    {
        if(input.Revision<0 || input.Status is not("open" or "discarded" or "deleted"))throw new EngineException("SESSION_SCHEMA","Invalid session state.");
        if(string.IsNullOrWhiteSpace(requestId)||requestId.Length>120)throw new EngineException("REQUEST_ID","A bounded request identity is required.");
        var hash=Wire.Hash(new{expectedRevision,operation,commands});
        if(input.Receipts.TryGetValue(requestId,out var prior))
        {
            if(prior.OperationHash!=hash)throw new EngineException("REQUEST_CONFLICT",requestId);
            return new(Wire.Clone(input),prior,true);
        }
        if(allowDelete&&operation=="delete"&&input.Status=="discarded"){
            if(input.Revision!=expectedRevision)throw new EngineException("STALE_REVISION","Discarded session revision changed.");
        }else CheckRevision(input,expectedRevision);
        if(input.Receipts.Count>=10000)throw new EngineException("RECEIPT_LIMIT","Create a new edit session.");
        if(operation!="apply"&&commands is not null)throw new EngineException("EDIT_ARGUMENTS","Only apply accepts commands.");
        var next=Wire.Clone(input);
        switch(operation)
        {
            case "apply":
                var candidate=change(Wire.Clone(next.Working),commands??throw new EngineException("EDIT_ARGUMENTS","Missing commands."));
                validate(candidate);Push(next.Undo,next.Working);next.Redo.Clear();next.Working=candidate;break;
            case "undo":
                if(next.Undo.Count==0)throw new EngineException("NO_UNDO","No previous edit.");
                validate(next.Undo[^1]);Push(next.Redo,next.Working);next.Working=Pop(next.Undo);break;
            case "redo":
                if(next.Redo.Count==0)throw new EngineException("NO_REDO","No following edit.");
                validate(next.Redo[^1]);Push(next.Undo,next.Working);next.Working=Pop(next.Redo);break;
            case "save": validate(next.Working);next.Saved=Wire.Clone(next.Working);break;
            case "delete" when allowDelete:next.Status="deleted";break;
            case "discard":
                validate(next.Saved??next.Initial);next.Working=Wire.Clone(next.Saved??next.Initial);next.Undo.Clear();next.Redo.Clear();
                if(next.Saved is null)next.Status="discarded";break;
            default:throw new EngineException("EDIT_OPERATION",operation);
        }
        next.Revision=checked(next.Revision+1);
        var receipt=new EditReceipt(hash,next.Revision,Wire.Hash(next.Working));next.Receipts.Add(requestId,receipt);
        return new(next,receipt,false);
    }
    private static void Push<T>(List<T> history,T value)
    {if(history.Count>=1000)throw new EngineException("HISTORY_LIMIT","Create a new edit session.");history.Add(Wire.Clone(value));}
    private static T Pop<T>(List<T> history){var value=history[^1];history.RemoveAt(history.Count-1);return value;}
}
