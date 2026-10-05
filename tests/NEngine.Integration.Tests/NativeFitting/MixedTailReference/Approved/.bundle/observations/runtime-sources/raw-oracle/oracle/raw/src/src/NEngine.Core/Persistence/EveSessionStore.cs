using NEngine.Core.Dogma;
namespace NEngine.Core.Persistence;

public sealed record EveInspection(EveEditSession Session,EveFitAnalysis Analysis);

public static class EveSessionStore
{
    // Called only while the caller owns the common session lock.
    internal static EveEditSession Read(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new EngineException("LIBRARY_LINK","Linked sessions are not supported.");
        if(new FileInfo(path).Length>EveLibrary.MaximumSessionBytes)throw new EngineException("LIBRARY_DOCUMENT_LIMIT","Session exceeds the library document budget.");
        var session=Wire.Read<EveEditSession>(path);EveEditor.ValidateHeader(session);return session;
    }
    internal static void Write(string path,EveEditSession session){
        if(System.Text.Encoding.UTF8.GetByteCount(Wire.Encode(session))>EveLibrary.MaximumSessionBytes)
            throw new EngineException("LIBRARY_DOCUMENT_LIMIT","Resulting session exceeds the library document budget; original state is retained.");
        Wire.Write(path,session);
    }
    public static EveDeleteResult Delete(string path,EveEditor editor,long revision,string request)=>FittingStore.Locked(path,p=>{
        var transition=editor.Delete(Read(p),revision,request);
        if(!transition.Result.Replayed)Write(p,transition.Session);
        return transition.Result;
    });
    public static EveEditSession Import(string path, EveEditor editor, EveFitDocument document,string? requestId=null,string? sessionId=null) => FittingStore.Locked(path, p => {
        if(requestId is not null&&(string.IsNullOrWhiteSpace(requestId)||requestId.Length>120))
            throw new EngineException("REQUEST_ID","Use a bounded request identity.");
        var requestHash=requestId is null?null:Wire.Hash(new{Operation="fit_import",SessionId=sessionId??Path.GetFileName(p),Document=document});
        if(File.Exists(p)){
            if(requestId is null)throw new EngineException("OUTPUT_EXISTS",p);
            var existing=Read(p);var origin=existing.ImportOrigin;
            if(origin is null||origin.RequestId!=requestId)throw new EngineException("OUTPUT_EXISTS",p);
            if(origin.RequestHash!=requestHash)throw new EngineException("REQUEST_CONFLICT","Import request changed.");
            if(origin.InitialFitHash!=Wire.Hash(existing.Initial))throw new EngineException("SESSION_IMPORT_HASH","Import origin differs from initial fit.");
            return existing;
        }
        var session=editor.Import(document);
        if(requestId is not null)session=session with{ImportOrigin=new(requestId,requestHash!,Wire.Hash(session.Initial))};
        Write(p,session);return session;
    });
    public static EveInspection Inspect(string path, EveEditor editor, EveMetricContext? context = null) => FittingStore.Locked(path, p => {
        var session = Read(p); return new EveInspection(session,editor.Inspect(session, context));
    });
    public static EveEditPreview Preview(string path, EveEditor editor, long revision, List<EveEditCommand> commands, EveMetricContext? context = null)
        => FittingStore.Locked(path, p => editor.Preview(Read(p), revision, commands, context));
    public static EveFitDocument Export(string path, EveEditor editor, string snapshot)
        => FittingStore.Locked(path, p => editor.Export(Read(p), snapshot));
    public static EveEditSession Create(string path,EveEditor editor,EveFitRequest fit,bool allowIncompleteDraft=false,string? requestId=null,string? sessionId=null)=>FittingStore.Locked(path,p=>{
        if(requestId is not null&&(string.IsNullOrWhiteSpace(requestId)||requestId.Length>120))
            throw new EngineException("REQUEST_ID","Use a bounded request identity.");
        var requestHash=requestId is null?null:Wire.Hash(new{Operation="fit_create",SessionId=sessionId??Path.GetFileName(p),Fit=fit,allowIncompleteDraft});
        if(File.Exists(p)){
            if(requestId is null)throw new EngineException("OUTPUT_EXISTS",p);
            var existing=Read(p);var origin=existing.CreateOrigin;
            if(origin is null||origin.RequestId!=requestId)throw new EngineException("OUTPUT_EXISTS",p);
            if(origin.RequestHash!=requestHash)throw new EngineException("REQUEST_CONFLICT","Create request changed.");
            if(origin.InitialFitHash!=Wire.Hash(existing.Initial))throw new EngineException("SESSION_CREATE_HASH","Create origin differs from initial fit.");
            return existing;
        }
        var session=editor.Create(fit,allowIncompleteDraft:allowIncompleteDraft);
        if(requestId is not null)session=session with{CreateOrigin=new(requestId,requestHash!,Wire.Hash(session.Initial))};
        Write(p,session);return session;});
    public static EveEditResult Execute(string path,EveEditor editor,long revision,string request,string operation,
        List<EveEditCommand>? commands=null,EveMetricContext? context=null)=>FittingStore.Locked(path,p=>{
            var transition=editor.Execute(Read(p),revision,request,operation,commands,context);
            if(!transition.Result.Replayed)Write(p,transition.Session);return transition.Result;});
}
