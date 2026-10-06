using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Core.Fitting;

namespace NEngine.Core.Persistence;

public sealed record EveLibraryQuery(string Text="",bool IncludeClosed=false,int Limit=50,string? Cursor=null);
public sealed record EveLibrarySnapshot(string FitId,string? Name,int ShipTypeId,IReadOnlyList<string> Tags,string FitHash)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? FolderId { get; init; }
}
public sealed record EveLibraryItem(string SessionId,long? Revision,string Status,bool? Dirty,EveLibrarySnapshot? Working,
    EveLibrarySnapshot? Saved,EveDataBinding? Source,bool? SourceMatches,string? ErrorCode);
public sealed record EveLibraryPage(string Version,string ViewHash,int Total,IReadOnlyList<EveLibraryItem> Items,string? NextCursor);
public sealed record EveCopyRequest(string SourceSessionId,[property:JsonRequired] long ExpectedRevision,string DestinationSessionId,string Snapshot,string RequestId,string? Name=null);
public sealed record EveCopyResult(string SessionId,long Revision,string Status,bool Replayed,string InitialFitHash,EveDataBinding Source,EveCopyOrigin Origin);

/// <summary>Directory discovery and atomic snapshot copying; all writers share session locks.</summary>
public sealed partial class EveLibrary(string directory,EveEditor editor)
{
    public const string Version="eve-library-v1";
    public const int MaximumSessionBytes=32*1024*1024;
    public const int MaximumEntries=4096;
    private readonly string root=Path.GetFullPath(directory);
    private sealed record PageCursor(string QueryHash,string ViewHash,string AfterId);
    [GeneratedRegex("\\A[a-zA-Z0-9][a-zA-Z0-9_-]{0,63}\\z",RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
    public string SessionPath(string id){
        if(id is null||!IdPattern().IsMatch(id))throw new EngineException("SESSION_ID","Use 1..64 ASCII letters, digits, underscore or hyphen, starting with a letter or digit.");
        return Path.Combine(root,"session-"+id+".json");
    }
    private static EveEditSession Read(string path){
        return EveSessionStore.Read(path);
    }
    private static EveLibrarySnapshot Snapshot(EveFitRequest fit){
        if(string.IsNullOrWhiteSpace(fit.Id)||fit.Id.Length>120||fit.ShipTypeId<=0||fit.Name?.Length>120||fit.Tags is null||fit.Tags.Count>32||fit.Tags.Any(t=>t is null||t.Length>80))
            throw new EngineException("LIBRARY_METADATA","Unbounded stored display metadata.");
        try{EveFitMetadata.Validate(fit);}catch(EngineException e){throw new EngineException("LIBRARY_METADATA",e.Message);}
        return new(fit.Id,fit.Name,fit.ShipTypeId,fit.Tags.ToArray(),Wire.Hash(fit)){FolderId=fit.FolderId};
    }
    public EveLibraryPage List(EveLibraryQuery query){
        if(query is null||query.Text is null||query.Text.Length>120||query.Limit is <1 or >100)throw new EngineException("LIBRARY_QUERY","Text up to 120 characters and limit 1..100 required.");
        var text=query.Text.Trim();var queryHash=Wire.Hash(new{Version,text,query.IncludeClosed,Source=editor.SourceBinding});
        PageCursor? cursor=null;
        if(query.Cursor is not null){
            if(query.Cursor.Length>2048)throw new EngineException("LIBRARY_CURSOR","Oversized cursor.");
            try{cursor=Wire.Parse<PageCursor>(Encoding.UTF8.GetString(Convert.FromBase64String(query.Cursor)));}
            catch(Exception e)when(e is JsonException or FormatException or EngineException){throw new EngineException("LIBRARY_CURSOR","Invalid cursor.");}
            if(cursor.QueryHash!=queryHash||cursor.AfterId is null||!IdPattern().IsMatch(cursor.AfterId))throw new EngineException("LIBRARY_CURSOR","Cursor belongs to a different query or active data source.");
        }
        var paths=Directory.Exists(root)?Directory.EnumerateFiles(root,"session-*.json",SearchOption.TopDirectoryOnly).Take(MaximumEntries+1).ToArray():[];
        if(paths.Length>MaximumEntries)throw new EngineException("LIBRARY_ENTRY_LIMIT","Library exceeds 4096 retained entries.");
        var entries=new List<(EveLibraryItem Item,string Stamp)>();
        foreach(var path in paths.Order(StringComparer.Ordinal)){
            var id=Path.GetFileName(path)[8..^5];
            if(!IdPattern().IsMatch(id))throw new EngineException("LIBRARY_FILENAME","A session filename is outside the portable ID contract.");
            try{
                entries.Add(FittingStore.Locked(path,p=>{
                    var session=Read(p);
                    if(session.Status!="open"&&!query.IncludeClosed)return (new EveLibraryItem(id,session.Revision,session.Status,false,null,null,session.Source,session.Source==editor.SourceBinding,null),SdeCompiler.FileHash(p));
                    var working=Snapshot(session.Working);var saved=session.Saved is null?null:Snapshot(session.Saved);
                    var dirty=session.Status=="open"&&(saved is null||working.FitHash!=saved.FitHash);
                    return (new EveLibraryItem(id,session.Revision,session.Status,dirty,working,saved,session.Source,session.Source==editor.SourceBinding,null),SdeCompiler.FileHash(p));
                }));
            }catch(Exception e)when(e is JsonException or EngineException or IOException or UnauthorizedAccessException){
                var error=e is EngineException engine?engine.Code:e is JsonException?"INVALID_JSON":"STORAGE_IO";
                entries.Add((new(id,null,"unavailable",null,null,null,null,null,error),error));
            }
        }
        entries=entries.OrderBy(e=>e.Item.SessionId,StringComparer.Ordinal).ToList();
        var viewHash=Wire.Hash(entries.Select(e=>new{e.Item.SessionId,e.Stamp}).ToArray());
        if(cursor is not null&&cursor.ViewHash!=viewHash)throw new EngineException("LIBRARY_STALE","Library changed while paging; restart from the first page.");
        var filtered=entries.Select(e=>e.Item).Where(i=>(query.IncludeClosed||i.Status is "open" or "unavailable")
            &&(text.Length==0||i.SessionId.Contains(text,StringComparison.OrdinalIgnoreCase)||Matches(i.Working)||Matches(i.Saved))).ToArray();
        if(cursor is not null&&!filtered.Any(i=>i.SessionId==cursor.AfterId))throw new EngineException("LIBRARY_CURSOR","Cursor item does not satisfy the query.");
        var remaining=filtered.Where(i=>cursor is null||StringComparer.Ordinal.Compare(i.SessionId,cursor.AfterId)>0).Take(query.Limit+1).ToArray();
        var page=remaining.Take(query.Limit).ToArray();var next=remaining.Length>query.Limit
            ?Convert.ToBase64String(Encoding.UTF8.GetBytes(Wire.Encode(new PageCursor(queryHash,viewHash,page[^1].SessionId)))):null;
        return new(Version,viewHash,filtered.Length,page,next);
        bool Matches(EveLibrarySnapshot? snapshot)=>snapshot is not null&&((snapshot.Name?.Contains(text,StringComparison.OrdinalIgnoreCase)??false)
            ||snapshot.Tags.Any(t=>t.Contains(text,StringComparison.OrdinalIgnoreCase))
            ||(snapshot.FolderId?.Contains(text,StringComparison.OrdinalIgnoreCase)??false));
    }
    public EveCopyResult Copy(EveCopyRequest request){
        if(request is null||request.ExpectedRevision<0||request.Snapshot is not("saved" or "working")
            ||string.IsNullOrWhiteSpace(request.RequestId)||request.RequestId.Length>120||request.Name is not null&&(string.IsNullOrWhiteSpace(request.Name)||request.Name.Length>120))
            throw new EngineException("LIBRARY_COPY","Source revision, explicit snapshot and bounded request/name required.");
        var source=SessionPath(request.SourceSessionId);var destination=SessionPath(request.DestinationSessionId);
        if(string.Equals(source,destination,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))throw new EngineException("LIBRARY_COPY","Copy needs a distinct destination.");
        var requestHash=Wire.Hash(new{Version,request});
        return FittingStore.Locked(destination,p=>{
            if(File.Exists(p)){
                var existing=Read(p);var origin=existing.CopyOrigin;
                if(origin is null||origin.RequestId!=request.RequestId)throw new EngineException("OUTPUT_EXISTS","Destination already exists.");
                if(origin.RequestHash!=requestHash)throw new EngineException("REQUEST_CONFLICT","Copy request changed.");
                if(origin.InitialFitHash!=Wire.Hash(existing.Initial)||existing.Initial.Id!=request.DestinationSessionId)throw new EngineException("LIBRARY_COPY_HASH","Copy origin differs from initial fit.");
                return Result(existing,true);
            }
            return FittingStore.Locked(source,s=>{
                var input=Read(s);RevisionKernel.CheckRevision(input,request.ExpectedRevision);
                var document=editor.Export(input,request.Snapshot);
                var fit=document.Fit with{Id=request.DestinationSessionId,Name=request.Name??document.Fit.Name};
                var created=editor.Create(fit,allowIncompleteDraft:input.AllowIncompleteDraft) with{CopyOrigin=new(request.RequestId,requestHash,request.SourceSessionId,input.Revision,
                    request.Snapshot,document.FitHash,Wire.Hash(fit))};
                EveSessionStore.Write(p,created);return Result(created,false);
            });
        });
        EveCopyResult Result(EveEditSession session,bool replayed)=>new(request.DestinationSessionId,session.Revision,session.Status,replayed,session.CopyOrigin!.InitialFitHash,session.Source,session.CopyOrigin);
    }
    public EveDeleteResult Delete(string id,long expectedRevision,string requestId)=>EveSessionStore.Delete(SessionPath(id),editor,expectedRevision,requestId);
}
