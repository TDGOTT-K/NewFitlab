using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFighterInterceptionInput(EveDataBinding Source,string FitHash,string FighterId,int TypeId,int FittedMembers,int MaximumMembers,
    double CycleSeconds,double RangeMeters,double PerMemberSpeedPercent,int WarpDisruptionStrength,FighterAbilitySlotMetadata Ability,
    IReadOnlyDictionary<int,DogmaTrace> Attributes)
{
    public string RuleVersion=>EveFighterInterception.RuleVersion;
    public string TargetScope=>"fighters_and_drones_only";
    public string Scope=>"sourced_interception_parameters_no_target_application_or_runtime_admission";
}

/// <summary>Sourced parameters shared by static explanation and future runtime interception adapters.</summary>
public static class EveFighterInterception
{
    public const string RuleVersion="eve-fitted-fighter-interception-v1";
    public static EveFighterInterceptionInput Compile(SdeStore store,EveFitRequest fit,string fighterId){
        var compiled=new EveFitting(store).Compile(fit);
        var roster=fit.Fighters.SingleOrDefault(f=>f.Id==fighterId)??throw new EngineException("FIGHTER_INTERCEPTION_ID","Fitted squadron required.");
        return Project(compiled.ExportGraph(),roster,FighterAbilityMetadata.Analyze(store,roster.TypeId),store.Read("dogmaEffects",6464));
    }
    public static EveFighterInterceptionInput Project(EveFittingGraphSnapshot snapshot,EveFitFighter roster,EveFighterAbilityCatalog metadata,System.Text.Json.JsonElement effect){
        snapshot.EvaluateBase(snapshot.Source);EveFighters.ValidateInput(roster);
        var node=snapshot.Graph.Items.SingleOrDefault(n=>n.Id=="fighter."+roster.Id);
        if(node is null||node.TypeId!=roster.TypeId||node.GroupId!=1652||node.CategoryId!=87||metadata.TypeId!=roster.TypeId
            ||metadata.BuildNumber!=snapshot.Source.BuildNumber||metadata.SourceSha256!=snapshot.Source.ArchiveSha256)
            throw new EngineException("FIGHTER_INTERCEPTION_BINDING","Fighter identity and source graph must agree.");
        var slots=metadata.Abilities.Where(a=>a.AbilityId==16).ToArray();
        if(slots.Length!=1||slots[0].TargetMode!="itemTargeted"||slots[0].Charges is not null||slots[0].CooldownSeconds is not null
            ||slots[0].Duration is not{EffectId:6464}||slots[0].UninterpretedFields.Count!=0||metadata.UninterpretedAssignmentFields.Count!=0
            ||effect.GetProperty("name").GetString()!="fighterAbilityTackle"||SdeCompiler.Integer(effect,"_key")!=6464
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=2238||SdeCompiler.Integer(effect,"rangeAttributeID")!=2239
            ||SdeCompiler.Integer(effect,"effectCategoryID")!=2||effect.TryGetProperty("modifierInfo",out _)
            ||effect.GetProperty("rangeChance").GetBoolean()||effect.TryGetProperty("falloffAttributeID",out _))
            throw new EngineException("FIGHTER_INTERCEPTION_METADATA","Known target-based tackle duration, range and unlimited cycle metadata required.");
        var slot=slots[0];
        if(!metadata.RawAssignment.TryGetProperty("abilitySlot"+slot.Slot,out var assignment)||Wire.Hash(assignment)!=Wire.Hash(slot.RawAssignment)
            ||SdeCompiler.Integer(assignment,"abilityID")!=16||SdeCompiler.Integer(slot.RawAbility,"_key")!=16
            ||slot.RawAbility.GetProperty("targetMode").GetString()!=slot.TargetMode||slot.Duration!.Source.TypeId!=roster.TypeId
            ||slot.Duration.Source.AttributeId!=2238||slot.Duration.Source.UnitId!=101||slot.Duration.Source.Value/1000!=slot.Duration.Seconds)
            throw new EngineException("FIGHTER_INTERCEPTION_METADATA","Retained ability identity and timing projection disagree.");
        var evaluator=new DogmaEvaluator(snapshot.Graph);var traces=new Dictionary<int,DogmaTrace>();
        double Read(int id,int? unit){
            if(!node.Attributes.ContainsKey(id))throw new EngineException("FIGHTER_INTERCEPTION_ATTRIBUTE","Explicit attribute required: "+id);
            var t=evaluator.Evaluate(node.Id,id);if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("FIGHTER_INTERCEPTION_ATTRIBUTE","Invalid source unit or value: "+id);
            traces.Add(id,t);return t.Value;
        }
        var seconds=Read(2238,101)/1000;var range=Read(2239,1);var speed=Read(2242,124);var strength=Read(2425,null);var maximum=Read(2215,null);
        if(seconds is <.001 or >3600||range is <=0 or >1e9||speed is <-100 or >=0||maximum is <1 or >12||maximum!=Math.Truncate(maximum)
            ||roster.MemberIds.Count>maximum||strength is <1 or >1e9||strength!=Math.Truncate(strength))
            throw new EngineException("FIGHTER_INTERCEPTION_ATTRIBUTE","Bounded duration, range, negative member speed modifier and integral strength/member count required.");
        return new(snapshot.Source,snapshot.FitHash,roster.Id,roster.TypeId,roster.MemberIds.Count,(int)maximum,seconds,range,speed,(int)strength,slot,traces);
    }
}
