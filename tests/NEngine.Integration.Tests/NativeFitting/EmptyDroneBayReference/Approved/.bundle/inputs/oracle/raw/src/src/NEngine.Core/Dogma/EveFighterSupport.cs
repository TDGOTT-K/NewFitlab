using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFighterSupportInput(EveDataBinding Source,string FitHash,string FighterId,int TypeId,string Role,int FittedMembers,int MaximumMembers,
    double CycleSeconds,double OptimalMeters,double? FalloffMeters,double? NeutralizationGj,double? SpeedPercent,int? WarpStrength,SensorStrengths? EcmStrengths,
    int? ReceiverAttributeId,FighterAbilitySlotMetadata Ability,IReadOnlyDictionary<int,DogmaTrace> Attributes)
{
    public string RuleVersion=>EveFighterSupport.RuleVersion;
    public string Scope=>"fitted_support_source_parameters_not_squadron_aggregation_target_application_or_runtime_admission";
}

/// <summary>Shared source projection; member aggregation and target reception require separate explicit policies.</summary>
public static class EveFighterSupport
{
    public const string RuleVersion="eve-fitted-support-fighter-v1";
    public static EveFighterSupportInput Compile(SdeStore store,EveFitRequest fit,string fighterId){
        var compiled=new EveFitting(store).Compile(fit);
        var roster=fit.Fighters.SingleOrDefault(f=>f.Id==fighterId)??throw new EngineException("FIGHTER_SUPPORT_ID","Fitted squadron required.");
        if(EveFighterEntities.Validate(store,roster.TypeId)!="support")throw new EngineException("FIGHTER_SUPPORT_TYPE","Support fighter primary required.");
        var metadata=FighterAbilityMetadata.Analyze(store,roster.TypeId);var slot=metadata.Abilities.Single(a=>a.Slot==0);
        return Project(compiled.ExportGraph(),roster,metadata,store.Read("dogmaEffects",slot.Duration!.EffectId));
    }
    public static EveFighterSupportInput Project(EveFittingGraphSnapshot snapshot,EveFitFighter roster,EveFighterAbilityCatalog metadata,System.Text.Json.JsonElement effect){
        snapshot.EvaluateBase(snapshot.Source);EveFighters.ValidateInput(roster);
        var node=snapshot.Graph.Items.SingleOrDefault(n=>n.Id=="fighter."+roster.Id);
        if(node is null||node.TypeId!=roster.TypeId||node.GroupId!=1537||node.CategoryId!=87||metadata.TypeId!=roster.TypeId
            ||metadata.BuildNumber!=snapshot.Source.BuildNumber||metadata.SourceSha256!=snapshot.Source.ArchiveSha256)
            throw new EngineException("FIGHTER_SUPPORT_BINDING","Support identity and source graph must agree.");
        var primary=metadata.Abilities.Where(a=>a.Slot==0).ToArray();
        if(primary.Length!=1||primary[0].TargetMode!="itemTargeted"||primary[0].Charges is not null||primary[0].CooldownSeconds is not null
            ||primary[0].Duration is null||primary[0].UninterpretedFields.Count!=0||metadata.UninterpretedAssignmentFields.Count!=0)
            throw new EngineException("FIGHTER_SUPPORT_METADATA","One known target-based support primary without independent charges/cooldown required.");
        var slot=primary[0];
        var binding=slot.AbilityId switch{
            11=>("neutralize",6434,"fighterAbilityEnergyNeutralizer",2208,2209,(int?)2210,(int?)2045),
            2=>("web",6435,"fighterAbilityStasisWebifier",2183,2186,(int?)2187,(int?)null),
            10=>("warp_disrupt",6436,"fighterAbilityWarpDisruption",2203,2204,(int?)null,(int?)null),
            12=>("ecm",6437,"fighterAbilityECM",2220,2221,(int?)2222,(int?)2253),
            _=>throw new EngineException("FIGHTER_SUPPORT_METADATA","Unmapped primary support ability.")};
        int? Optional(string key)=>effect.TryGetProperty(key,out var value)?value.GetInt32():null;
        if(Optional("_key")!=binding.Item2||effect.GetProperty("name").GetString()!=binding.Item3||Optional("durationAttributeID")!=binding.Item4
            ||Optional("rangeAttributeID")!=binding.Item5||Optional("falloffAttributeID")!=binding.Item6||Optional("resistanceAttributeID")!=binding.Item7
            ||Optional("effectCategoryID")!=2||effect.GetProperty("rangeChance").GetBoolean()||effect.TryGetProperty("modifierInfo",out _)
            ||slot.Duration!.EffectId!=binding.Item2||slot.Duration.Source.TypeId!=roster.TypeId||slot.Duration.Source.AttributeId!=binding.Item4
            ||slot.Duration.Source.UnitId!=101||slot.Duration.Source.Value/1000!=slot.Duration.Seconds
            ||!metadata.RawAssignment.TryGetProperty("abilitySlot0",out var assignment)||Wire.Hash(assignment)!=Wire.Hash(slot.RawAssignment)
            ||SdeCompiler.Integer(assignment,"abilityID")!=slot.AbilityId||SdeCompiler.Integer(slot.RawAbility,"_key")!=slot.AbilityId||slot.RawAbility.GetProperty("targetMode").GetString()!=slot.TargetMode)
            throw new EngineException("FIGHTER_SUPPORT_METADATA","Support effect identity, timing, range, resistance and retained assignment must match.");
        var evaluator=new DogmaEvaluator(snapshot.Graph);var traces=new Dictionary<int,DogmaTrace>();
        double Read(int id,int? unit){
            if(!node.Attributes.ContainsKey(id))throw new EngineException("FIGHTER_SUPPORT_ATTRIBUTE","Explicit support attribute required: "+id);
            var t=evaluator.Evaluate(node.Id,id);
            if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("FIGHTER_SUPPORT_ATTRIBUTE","Invalid support source unit/value: "+id);
            traces.Add(id,t);return t.Value;
        }
        var maximum=Read(2215,null);var seconds=Read(binding.Item4,101)/1000;var range=Read(binding.Item5,1);double? falloff=binding.Item6 is int f?Read(f,1):null;
        if(maximum is <1 or >12||maximum!=Math.Truncate(maximum)||roster.MemberIds.Count>maximum||seconds is <.001 or >3600||range is <=0 or >1e9||falloff is <0 or >1e9)
            throw new EngineException("FIGHTER_SUPPORT_ATTRIBUTE","Bounded explicit member count, cycle and range required.");
        double? neutralization=null,speed=null;int? strength=null,receiver=binding.Item7;SensorStrengths? ecm=null;
        switch(binding.Item1){
            case "neutralize":neutralization=Read(2211,114);if(neutralization is <=0 or >1e9)throw new EngineException("FIGHTER_SUPPORT_ATTRIBUTE","Positive neutralization required.");break;
            case "web":
                speed=Read(2184,124);var receiverId=Read(2188,119);
                if(speed is <-100 or >=0||receiverId!=2115)throw new EngineException("FIGHTER_SUPPORT_ATTRIBUTE","Signed web penalty and sourced web receiver 2115 required.");
                receiver=2115;break;
            case "warp_disrupt":strength=WarpDisruption.Strength(Read(2205,null));break;
            case "ecm":ecm=new(Read(2249,null),Read(2247,null),Read(2248,null),Read(2246,null));SensorStrength.Validate(ecm);if(new[]{ecm.Radar,ecm.Ladar,ecm.Magnetometric,ecm.Gravimetric}.All(v=>v==0))throw new EngineException("FIGHTER_SUPPORT_ATTRIBUTE","Positive ECM source strength required.");break;
        }
        return new(snapshot.Source,snapshot.FitHash,roster.Id,roster.TypeId,binding.Item1,roster.MemberIds.Count,(int)maximum,seconds,range,falloff,neutralization,speed,strength,ecm,receiver,slot,traces);
    }
}
