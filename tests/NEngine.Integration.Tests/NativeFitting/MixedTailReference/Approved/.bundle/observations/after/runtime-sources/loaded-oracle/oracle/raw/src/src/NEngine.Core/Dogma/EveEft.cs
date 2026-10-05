using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveEftIssue(string Code,string Message,int? Line=null,string? FieldPath=null);
public sealed record EveEftImportResult(EveDataBinding Source,EveFitRequest? Fit,List<EveEftIssue> Issues,List<EveEftIssue> Losses)
{
    public string RuleVersion=>EveEft.RuleVersion;
    public string State=>Fit is null?"rejected":"converted";
    public string Scope=>"text_translation_not_fitting_validity_or_lossless_native_document";
}
public sealed record EveEftExportResult(EveDataBinding Source,string Text,List<EveEftIssue> Losses)
{
    public string RuleVersion=>EveEft.RuleVersion;
    public string Scope=>"lossy_text_exchange_use_native_document_for_exact_identity_and_state";
}

/// <summary>Bounded text translation. Installation, skills and numerical rules remain in EveFitting.</summary>
public sealed class EveEft
{
    public const string RuleVersion="eft-text-v2";
    private readonly SdeStore store;
    private readonly EveDataBinding binding;
    private readonly Lazy<Dictionary<string,HashSet<int>>> names;
    private readonly Lazy<Dictionary<string,HashSet<int>>> englishNames;
    public EveEft(SdeStore store){
        this.store=store;binding=new EveEditor(store).SourceBinding;
        names=new(()=>BuildNames(false),LazyThreadSafetyMode.ExecutionAndPublication);
        englishNames=new(()=>BuildNames(true),LazyThreadSafetyMode.ExecutionAndPublication);
    }
    private static string Key(string s){
        try{return s.Trim().Normalize(NormalizationForm.FormKC);}
        catch(ArgumentException){throw new EngineException("EFT_TEXT","Invalid Unicode text.");}
    }
    private Dictionary<string,HashSet<int>> BuildNames(bool englishOnly){
        var result=new Dictionary<string,HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        foreach(var t in store.Records("types")){
            if(!t.TryGetProperty("published",out var published)||!published.GetBoolean())continue;
            foreach(var n in t.GetProperty("name").EnumerateObject()){
                if(englishOnly&&n.Name!="en")continue;
                var key=Key(n.Value.GetString()!);
                if(!result.TryGetValue(key,out var ids))result.Add(key,ids=[]);
                ids.Add(t.GetProperty("_key").GetInt32());
            }
        }
        return result;
    }
    private int Resolve(string name){
        if(!englishNames.Value.TryGetValue(Key(name),out var ids)&&!names.Value.TryGetValue(Key(name),out ids))throw new EngineException("EFT_UNKNOWN_NAME","Unknown published type: "+name);
        if(ids.Count!=1)throw new EngineException("EFT_AMBIGUOUS_NAME","Ambiguous published name: "+name);
        return ids.Single();
    }
    private int Category(int id)=>SdeCompiler.Integer(store.Read("groups",SdeCompiler.Integer(store.Read("types",id),"groupID")),"categoryID");
    private bool Dynamic(int id)=>store.Read("types",id).TryGetProperty("isDynamicType",out var d)&&d.GetBoolean();
    private string Rack(int id){
        var slots=SdeCompiler.Array(store.Read("typeDogma",id),"dogmaEffects")
            .Select(e=>EveFitting.SlotMarker(e.GetProperty("effectID").GetInt32())).Where(s=>s is not null).ToArray();
        if(slots.Length!=1)throw new EngineException("EFT_SLOT","Type requires exactly one supported native slot marker.");
        return slots[0]!.Value.Slot;
    }
    private (int Type,int? Charge) ItemAndCharge(string text){
        try{return(Resolve(text),null);}catch(EngineException e)when(e.Code=="EFT_UNKNOWN_NAME"){}
        var candidates=new List<(int,int?)>();
        for(var i=0;i<text.Length;i++)if(text[i]==','){
            try{candidates.Add((Resolve(text[..i]),Resolve(text[(i+1)..])));}
            catch(EngineException e)when(e.Code is "EFT_UNKNOWN_NAME" or "EFT_AMBIGUOUS_NAME"){}
        }
        if(candidates.Count!=1)throw new EngineException(candidates.Count==0?"EFT_UNKNOWN_NAME":"EFT_AMBIGUOUS_NAME","Expected a type name or an unambiguous module, charge pair: "+text);
        return candidates[0];
    }
    public EveEftImportResult Import(string id,string text){
        FittingCompiler.CheckId(id);
        if(string.IsNullOrWhiteSpace(text)||text.Length>100000)throw new EngineException("EFT_TEXT","Use 1..100000 characters.");
        var lines=text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace('\r','\n').Split('\n');
        if(lines.Length>1000)throw new EngineException("EFT_TEXT","Use at most 1000 lines.");
        var issues=new List<EveEftIssue>();var losses=ImportLosses();EveFitRequest? fit=null;
        var counters=new Dictionary<string,int>{{"low",0},{"mid",0},{"high",0},{"rig",0}};
        var cargo=new List<EveCargoStack>();bool headerSeen=false;
        for(var offset=0;offset<lines.Length;offset++){
            var line=lines[offset].Trim();var number=offset+1;if(line.Length==0)continue;
            try{
                if(line.Length>2048)throw new EngineException("EFT_LINE_LIMIT","Use at most 2048 characters per line.");
                if(!headerSeen){
                    headerSeen=true;
                    if(!line.StartsWith('[')||!line.EndsWith(']'))throw new EngineException("EFT_HEADER","First nonempty line must be [ship name, fit name].");
                    var inside=line[1..^1];var candidates=new List<(int Ship,string Name)>();
                    for(var j=0;j<inside.Length;j++)if(inside[j]==','){
                        try{var ship=Resolve(inside[..j]);if(Category(ship)==6)candidates.Add((ship,inside[(j+1)..].Trim()));}
                        catch(EngineException e)when(e.Code is "EFT_UNKNOWN_NAME" or "EFT_AMBIGUOUS_NAME"){}
                    }
                    if(candidates.Count!=1||candidates[0].Name.Length is <1 or >120)throw new EngineException("EFT_HEADER","Expected one published ship name and a fit name of 1..120 characters.");
                    fit=new(){Id=id,BuildNumber=binding.BuildNumber,ShipTypeId=candidates[0].Ship,Name=candidates[0].Name,OmittedSkills="untrained"};continue;
                }
                if(fit is null)continue;
                var empty=Regex.Match(line,@"^\[Empty (Low|Med|Mid|High|Rig|Subsystem) slot\]$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                if(empty.Success){var rack=empty.Groups[1].Value.ToLowerInvariant();if(rack=="med")rack="mid";
                    if(rack!="subsystem"&&++counters[rack]>32)throw new EngineException("EFT_LIMIT","Too many slots.");continue;}
                if(line.StartsWith('['))throw new EngineException("EFT_EXTENSION","Only one fitting is accepted; extension sections are not interpreted.");
                bool offline=line.EndsWith(" /offline",StringComparison.OrdinalIgnoreCase);
                var content=offline?line[..^9].TrimEnd():line;
                var quantity=Regex.Match(content,@"^(.+?)\s+[x×](\d+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                int count=1;int type;int? charge=null;
                if(quantity.Success){type=Resolve(quantity.Groups[1].Value);
                    if(!int.TryParse(quantity.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out count)||count is <1 or >1000000)
                        throw new EngineException("EFT_QUANTITY","Quantity must be 1..1000000.");}
                else (type,charge)=ItemAndCharge(content);
                if(Dynamic(type))throw new EngineException("EFT_MUTATION_REQUIRED","Dynamic types need a native source-bound mutation instance; EFT cannot supply one.");
                var category=Category(type);var identity="eft-"+number;
                if(charge is not null&&(category!=7||Category(charge.Value)!=8))throw new EngineException("EFT_CHARGE","A mounted charge must be a charge paired with a module.");
                if(offline&&(quantity.Success||category!=7))throw new EngineException("EFT_OFFLINE","/offline is only supported on installed modules.");
                if(category==18){
                    if(fit.Drones.Count+count>128)throw new EngineException("EFT_LIMIT","At most 128 drone identities.");
                    for(int n=0;n<count;n++)fit.Drones.Add(new(identity+"-"+n,type,false));
                }else if(category==87){
                    var attrs=store.ExplicitAttributes(type);
                    if(!attrs.TryGetValue(2215,out var max)||max is <1 or >12||max!=Math.Truncate(max))throw new EngineException("EFT_FIGHTER","A native maximum squadron size is required.");
                    if(fit.Fighters.Count+(count+(int)max-1)/(int)max>128)throw new EngineException("EFT_LIMIT","At most 128 fighter squadrons.");
                    int squad=0;while(count>0){var members=Math.Min(count,(int)max);var squadId=identity+"-"+squad++;
                        fit.Fighters.Add(new(squadId,type,Enumerable.Range(0,members).Select(n=>squadId+"-"+n).ToList(),false){Location="reserve"});count-=members;}
                }else if(quantity.Success||category==8){
                    // A physical crystal cannot be truthfully reconstructed as a pristine fungible stack.
                    _=EveStaticInventory.ReadFungibleType(store,type);
                    if(cargo.Count>=512)throw new EngineException("EFT_LIMIT","At most 512 cargo stacks.");
                    cargo.Add(new(identity,type,count));
                }else if(category==7){
                    var rack=Rack(type);int index=counters[rack]++;
                    if(index>31||fit.Items.Count>=128)throw new EngineException("EFT_LIMIT","At most 32 slots per rack and 128 modules.");
                    fit.Items.Add(new(){Id=identity,TypeId=type,ChargeTypeId=charge,SlotIndex=index,Online=!offline});
                }else if(category==32){
                    if(fit.Subsystems.Count>=4)throw new EngineException("EFT_LIMIT","At most four subsystems.");
                    fit.Subsystems.Add(new(){Id=identity,TypeId=type});
                }else if(category==20){
                    var attrs=store.ExplicitAttributes(type);
                    if(attrs.GetValueOrDefault(331)>0){if(fit.Implants.Count>=32)throw new EngineException("EFT_LIMIT","Too many implants.");fit.Implants.Add(new(){Id=identity,TypeId=type});}
                    else if(attrs.GetValueOrDefault(1087)>0){if(fit.Boosters.Count>=32)throw new EngineException("EFT_LIMIT","Too many boosters.");fit.Boosters.Add(new(){Id=identity,TypeId=type});}
                    else throw new EngineException("EFT_PILOT_TYPE","No native implant or booster slot.");
                }else throw new EngineException("EFT_TYPE","Use an installed fitting item or explicit cargo quantity.");
            }catch(EngineException e){issues.Add(new(e.Code,e.Message,number));}
        }
        if(fit is null&&issues.Count==0)issues.Add(new("EFT_HEADER","No fitting header."));
        if(fit is not null&&cargo.Count>0)fit=fit with{Inventory=new(){Cargo=cargo}};
        return new(binding,issues.Count==0?fit:null,issues,losses);
    }
    private static List<EveEftIssue> ImportLosses()=>[
        new("EFT_IDENTITIES","Native fit/item identities are new deterministic import identities; original identities are absent.",FieldPath:"/id"),
        new("EFT_SKILLS","No skill snapshot: explicit untrained policy and empty skills. Select a pilot before evaluating skill-valid fitting.",FieldPath:"/skills"),
        new("EFT_MODULE_STATE","Installed modules are online unless /offline, inactive and not overheated. EFT does not encode activation or heat.",FieldPath:"/items"),
        new("EFT_INVENTORY_STATE","Loaded magazine quantities and mounted crystal identity/wear are unknown; they are not filled or made pristine.",FieldPath:"/inventory"),
        new("EFT_DEPLOYMENT","Drones and fighters are stored, not deployed. Fighter members are grouped by native maximum size; original squadron/tube identities are absent.",FieldPath:"/fighters"),
        new("EFT_BOOSTER_STATE","Boosters are static selections with no selected side effects, not authenticated consumption outcomes.",FieldPath:"/boosters"),
        new("EFT_CONTEXT","Tactical mode, notes, tags, folder, metric/target context, prices, pilot provenance and random receipts are absent.")];

    public EveEftExportResult Export(EveFitRequest fit){
        // Reuse structural/source validation; invalid/partial analyses remain exportable diagnostic drafts.
        _=new EveFitting(store).Analyze(fit);
        var losses=ImportLosses();var lines=new List<string>();
        string Name(int type){var raw=store.Read("types",type);var name=raw.GetProperty("name").GetProperty("en").GetString()!;
            if(name.IndexOfAny(['\r','\n'])>=0||Resolve(name)!=type)throw new EngineException("EFT_NAME","Type needs an unambiguous published English name.");return name;}
        string title=fit.Name??fit.Id;var normalized=title.Replace('\r',' ').Replace('\n',' ').Replace('[','(').Replace(']',')').Trim();
        if(normalized!=title)losses.Add(new("EFT_TITLE_NORMALIZED","Header title brackets/newlines were normalized.",FieldPath:"/name"));
        lines.Add("["+Name(fit.ShipTypeId)+", "+normalized+"]");
        foreach(var rack in new[]{"low","mid","high","rig"}){
            var items=fit.Items.Where(i=>Rack(i.TypeId)==rack).ToArray();if(items.Length==0)continue;
            if(items.Select(i=>i.SlotIndex).Distinct().Count()!=items.Length)throw new EngineException("EFT_SLOT","Duplicate rack slot indices cannot be represented.");
            lines.Add("");var label=rack=="mid"?"Med":char.ToUpperInvariant(rack[0])+rack[1..];
            for(var i=0;i<=items.Max(x=>x.SlotIndex);i++){
                var item=items.SingleOrDefault(x=>x.SlotIndex==i);
                if(item is null){lines.Add("[Empty "+label+" slot]");continue;}
                if(item.Mutation is not null)throw new EngineException("EFT_MUTATION_REQUIRED","Use native export for mutation instances; a type-only EFT export would lose the instance.");
                lines.Add(Name(item.TypeId)+(item.ChargeTypeId is int charge?", "+Name(charge):"")+(item.Online?"":" /offline"));
            }
        }
        foreach(var subsystem in fit.Subsystems)lines.Add(Name(subsystem.TypeId));
        if(fit.Drones.Any(d=>d.Mutation is not null))throw new EngineException("EFT_MUTATION_REQUIRED","Use native export for mutated drones.");
        foreach(var group in fit.Drones.GroupBy(d=>d.TypeId))lines.Add(Name(group.Key)+" x"+group.Count().ToString(CultureInfo.InvariantCulture));
        foreach(var group in fit.Fighters.GroupBy(f=>f.TypeId))lines.Add(Name(group.Key)+" x"+group.Sum(f=>f.MemberIds.Count).ToString(CultureInfo.InvariantCulture));
        foreach(var implant in fit.Implants)lines.Add(Name(implant.TypeId));
        foreach(var booster in fit.Boosters)lines.Add(Name(booster.TypeId));
        if(fit.Inventory is not null){
            if(fit.Inventory.SpareModules is {Count:>0})throw new EngineException("EFT_MUTATION_STATE_REQUIRED","Spare mutated modules require native export to retain identity, source and rolled attributes.");
            foreach(var c in fit.Inventory.Cargo){
                if(Category(c.TypeId) is 18 or 87)throw new EngineException("EFT_CARGO_ROLE","EFT cannot distinguish general cargo drones/fighters from their dedicated bays; use native export.");
                lines.Add(Name(c.TypeId)+" x"+c.Quantity.ToString(CultureInfo.InvariantCulture));
            }
            // Keep exact physical state in native documents rather than inventing wear on reimport.
            if(fit.Inventory.Crystals.Any(c=>c.ModuleId is null))throw new EngineException("EFT_CRYSTAL_STATE_REQUIRED","Spare physical crystals require native export to retain identity and damage.");
        }
        var text=string.Join('\n',lines)+"\n";
        if(text.Length>100000||lines.Count>=1000)throw new EngineException("EFT_LIMIT","Export exceeds the supported EFT text budget; use native export.");
        return new(binding,text,losses);
    }
}
