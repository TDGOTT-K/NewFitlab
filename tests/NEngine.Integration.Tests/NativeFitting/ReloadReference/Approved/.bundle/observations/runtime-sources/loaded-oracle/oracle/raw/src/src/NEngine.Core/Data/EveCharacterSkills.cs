using System.Globalization;

namespace NEngine.Core.Data;

public sealed record EveCharacterSkillRow(int SkillTypeId,int ActiveLevel,int TrainedLevel,long? SkillPoints);
public sealed record EveCharacterSkillSource(string Provider,string Url,string FetchedAt,string ContentSha256,string? ProviderDate,string? ExpiresAt);
public sealed record EveCharacterSkillSnapshot(long CharacterId,string Name,EveCharacterSkillSource Source,List<EveCharacterSkillRow> Skills,long? TotalSp,long? UnallocatedSp);
public sealed record EveCharacterSkillQuery(int BuildNumber,EveCharacterSkillSnapshot Snapshot);
public sealed record EveCharacterSpReadout(long? Value,string Unit,string State,string? Reason,string Basis);
public sealed record EveCharacterSkillAnalysis(string EngineVersion,string RuleVersion,string SnapshotHash,EveCharacterSkillSnapshot Snapshot,
    Dictionary<int,int> ActiveSkills,EveCharacterSpReadout TotalSp,EveCharacterSpReadout RecordedSkillSp,EveCharacterSpReadout UnallocatedSp,
    bool? TotalMatchesRecordedSkills,EveSkillPointResult ActiveLevelMinimum,EveSkillPointResult TrainedLevelMinimum);

public static class EveCharacterSkills
{
    public static EveCharacterSkillAnalysis Analyze(SdeStore store,EveCharacterSkillQuery query){
        var s=query?.Snapshot;
        if(s is null||s.Source is null||s.Skills is null||s.Skills.Count>2000||s.CharacterId<=0||string.IsNullOrWhiteSpace(s.Name)||s.Name.Length>200)
            throw new EngineException("EVE_CHARACTER_SKILLS_INPUT","A named character and bounded source-bound skill snapshot are required.");
        if(s.Source.Provider!="ESI Tranquility"||s.Source.Url!=$"https://esi.evetech.net/latest/characters/{s.CharacterId}/skills/?datasource=tranquility"
            ||!DateTimeOffset.TryParse(s.Source.FetchedAt,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out _)
            ||s.Source.ContentSha256 is null||s.Source.ContentSha256.Length!=64||s.Source.ContentSha256.Any(c=>!Uri.IsHexDigit(c)))
            throw new EngineException("EVE_CHARACTER_SKILLS_SOURCE","Expected ESI source URL, retrieval time and SHA256. Caller-supplied provenance is not authentication.");
        if(s.TotalSp is <0 or >1_000_000_000_000||s.UnallocatedSp is <0 or >1_000_000_000_000
            ||s.Skills.Any(r=>r is null||r.SkillTypeId<=0||r.ActiveLevel is <0 or >5||r.TrainedLevel is <0 or >5||r.ActiveLevel>r.TrainedLevel||r.SkillPoints is <0 or >1_000_000_000_000)
            ||s.Skills.Select(r=>r.SkillTypeId).Distinct().Count()!=s.Skills.Count)
            throw new EngineException("EVE_CHARACTER_SKILLS_INPUT","Invalid or duplicate skills, active/trained levels or SP.");
        var active=s.Skills.ToDictionary(r=>r.SkillTypeId,r=>r.ActiveLevel);
        var trained=s.Skills.ToDictionary(r=>r.SkillTypeId,r=>r.TrainedLevel);
        var a=EveSkillPoints.Analyze(store,new(query!.BuildNumber,active));
        var t=EveSkillPoints.Analyze(store,new(query.BuildNumber,trained));
        long? recorded=s.Skills.All(r=>r.SkillPoints is not null)?s.Skills.Sum(r=>r.SkillPoints!.Value):null;
        EveCharacterSpReadout Read(long? value,string basis)=>new(value,"SP",value is null?"unavailable":"available",value is null?"NOT_PROVIDED_BY_SNAPSHOT":null,basis);
        return new(Simulation.EngineVersion,"esi-character-skill-snapshot-v1",Wire.Hash(s),s,active,
            Read(s.TotalSp,"esi_reported_total_sp"),Read(recorded,"sum_of_reported_skill_points"),
            Read(s.UnallocatedSp,"esi_reported_unallocated_sp_not_added_to_total"),
            s.TotalSp is not null&&recorded is not null?s.TotalSp==recorded:null,a,t);
    }
}
