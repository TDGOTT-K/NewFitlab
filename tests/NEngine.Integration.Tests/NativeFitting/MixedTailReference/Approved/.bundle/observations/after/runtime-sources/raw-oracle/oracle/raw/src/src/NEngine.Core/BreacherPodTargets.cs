using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NEngine.Core;

/// <summary>Complete pinned target whitelist; exclusions override every matching inclusion.</summary>
public static class BreacherPodTargets
{
    public const int TypeListId=792;
    public const string SourceSha256="a759afb3394e048fbba2b191827e0151fe551ec7d83dd89f84a558232a0fed05";
    static readonly string[] RequiredFields=["_key","name","includedCategoryIDs","excludedGroupIDs","excludedTypeIDs"];
    sealed record Filter(HashSet<int> Categories,HashSet<int> Groups,HashSet<int> Types,
        HashSet<int> ExcludedCategories,HashSet<int> ExcludedGroups,HashSet<int> ExcludedTypes);
    static readonly Lazy<Filter> Rules=new(Load);

    static Filter Load()
    {
        using var stream=typeof(BreacherPodTargets).Assembly.GetManifestResourceStream("NEngine.MiningTypeLists.jsonl")
            ??throw new EngineException("BREACHER_TARGET_SOURCE","Embedded pinned complete typeLists source is missing.");
        using var content=new MemoryStream();stream.CopyTo(content);var bytes=content.ToArray();
        if(Convert.ToHexStringLower(SHA256.HashData(bytes))!=SourceSha256)
            throw new EngineException("BREACHER_TARGET_SOURCE","Complete typeLists bytes differ from the pinned source SHA256.");
        Filter? selected=null;var identities=new HashSet<int>();
        foreach(var line in new UTF8Encoding(false,true).GetString(bytes).Split('\n',StringSplitOptions.RemoveEmptyEntries)){
            using var document=JsonDocument.Parse(line);var row=document.RootElement;
            if(row.ValueKind!=JsonValueKind.Object||!row.TryGetProperty("_key",out var key)
                ||key.ValueKind!=JsonValueKind.Number||!key.TryGetInt32(out var id)||id<=0||!identities.Add(id))
                throw new EngineException("BREACHER_TARGET_SOURCE","Positive unique native typeList identities required.");
            if(id==TypeListId)selected=Parse(row);
        }
        return selected??throw new EngineException("BREACHER_TARGET_SOURCE","Pinned Breacher target list792 is missing.");
    }

    static Filter Parse(JsonElement record)
    {
        if(record.ValueKind!=JsonValueKind.Object)
            throw new EngineException("BREACHER_TARGET_LIST","Native target list object required.");
        var fields=new HashSet<string>(StringComparer.Ordinal);
        foreach(var property in record.EnumerateObject())
            if(!fields.Add(property.Name))throw new EngineException("BREACHER_TARGET_LIST","Duplicate target list field: "+property.Name);
        if(!fields.SetEquals(RequiredFields)||record.GetProperty("_key").ValueKind!=JsonValueKind.Number
            ||!record.GetProperty("_key").TryGetInt32(out var id)||id!=TypeListId
            ||record.GetProperty("name").ValueKind!=JsonValueKind.String||record.GetProperty("name").GetString()!="BreacherPodValidTargets")
            throw new EngineException("BREACHER_TARGET_LIST","Complete reviewed list792 identity and selector fields required.");
        HashSet<int> Ids(string field){
            var array=record.GetProperty(field);var result=new HashSet<int>();
            if(array.ValueKind!=JsonValueKind.Array||array.GetArrayLength()==0||array.GetArrayLength()>100000)
                throw new EngineException("BREACHER_TARGET_LIST","Nonempty bounded native selector array required: "+field);
            foreach(var value in array.EnumerateArray())
                if(value.ValueKind!=JsonValueKind.Number||!value.TryGetInt32(out var n)||n<=0||!result.Add(n))
                    throw new EngineException("BREACHER_TARGET_LIST","Positive unique integer selector identities required: "+field);
            return result;
        }
        var categories=Ids("includedCategoryIDs");
        if(!categories.SetEquals(new[]{6,11}))throw new EngineException("BREACHER_TARGET_LIST","Pinned ship and entity category inclusions required.");
        // This exact source has no included groups/types or excluded categories. Absence is verified, not a wildcard.
        return new(categories,[],[],[],Ids("excludedGroupIDs"),Ids("excludedTypeIDs"));
    }

    public static void ValidateRecord(JsonElement record)=>_=Parse(record);

    public static void VerifySource()=>_=Rules.Value;

    public static bool Allowed(int category,int group,int type)
    {
        var rules=Rules.Value;
        return category>0&&group>0&&type>0
            &&(rules.Categories.Contains(category)||rules.Groups.Contains(group)||rules.Types.Contains(type))
            &&!rules.ExcludedCategories.Contains(category)&&!rules.ExcludedGroups.Contains(group)&&!rules.ExcludedTypes.Contains(type);
    }
}
