using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFighterRocketApplication(FighterEngagement Engagement,bool InRange,MissileApplicationResult Application,double AppliedBeforeResistances);
public sealed record EveFighterRocketInput(EveDataBinding Source,string FitHash,string FighterId,int TypeId,int MaximumMembers,int FittedMembers,
    FighterAbilitySlotMetadata Ability,DamageVector PerMemberDamage,double CycleSeconds,double RangeMeters,MissileApplicationSettings Application,
    int Charges,double SourceRearmTimeSeconds,IReadOnlyDictionary<string,DogmaTrace> Inputs)
{
    public string RuleVersion=>EveFighterRockets.RuleVersion;
    public string Scope=>Ability.AbilityId is 18 or 19 or 20 or 21?"fitted_heavy_torpedo_loaded_cycle_only_no_delivery_rearming_or_runtime_admission":"fitted_heavy_rocket_inputs_no_delivery_timing_rearming_or_projectile_interception_inferred";
    public double FittedSquadronVolley=>AttributeEvaluator.Finite(PerMemberDamage.Total*FittedMembers);
    public double LoadedCycleDps=>AttributeEvaluator.Finite(FittedSquadronVolley/CycleSeconds);
}
public sealed record EveFighterRocketAnalysis(EveFighterRocketInput Input,EveFighterRocketApplication? Application);

public static class EveFighterRockets
{
    public const string RuleVersion="eve-fitted-heavy-fighter-rockets-v1";
    public static EveFighterRocketInput Compile(SdeStore store,EveFitRequest fit,string fighterId)
    {
        var roster=fit.Fighters.SingleOrDefault(f=>f.Id==fighterId)??throw new EngineException("EVE_FIGHTER_ROCKET_ID","A fitted fighter squadron is required.");
        var type=store.Read("types",roster.TypeId);
        if(SdeCompiler.Integer(type,"groupID")!=1652||!type.GetProperty("published").GetBoolean())
            throw new EngineException("EVE_FIGHTER_ROCKET_TYPE","Published light attack fighters with heavy rockets are required.");
        var metadata=FighterAbilityMetadata.Analyze(store,roster.TypeId);
        var compiled=new EveFitting(store).Compile(fit);
        return Project(compiled.ExportGraph(),roster,metadata,store.Read("dogmaEffects",6431));
    }
    public static EveFighterRocketInput Project(EveFittingGraphSnapshot snapshot,EveFitFighter roster,EveFighterAbilityCatalog metadata,System.Text.Json.JsonElement effect)
    {
        snapshot.EvaluateBase(snapshot.Source);
        return Project(snapshot,roster,metadata,effect,new DogmaEvaluator(snapshot.Graph));
    }
    // Native capability queries reuse a graph whose immutable source was verified at admission.
    internal static EveFighterRocketInput Project(EveFittingGraphSnapshot snapshot,EveFitFighter roster,EveFighterAbilityCatalog metadata,System.Text.Json.JsonElement effect,DogmaEvaluator current)
        =>Project(snapshot.Source,snapshot.FitHash,snapshot.Graph,roster,metadata,effect,current);
    // Static contribution analysis shares this projector without recursively compiling the fit.
    internal static EveFighterRocketInput Project(EveDataBinding source,string fitHash,DogmaGraph graph,EveFitFighter roster,EveFighterAbilityCatalog metadata,System.Text.Json.JsonElement effect,DogmaEvaluator current,bool staticHeavyTorpedoes=false)
    {
        EveFighters.ValidateInput(roster);
        var fighterId=roster.Id;var item="fighter."+fighterId;
        var node=graph.Items.SingleOrDefault(n=>n.Id==item);
        if(node is null||node.TypeId!=roster.TypeId||(node.GroupId!=1652&&!(staticHeavyTorpedoes&&node.GroupId==1653))||node.CategoryId!=87||metadata.TypeId!=roster.TypeId
            ||metadata.BuildNumber!=source.BuildNumber||metadata.SourceSha256!=source.ArchiveSha256)
            throw new EngineException("EVE_FIGHTER_ROCKET_BINDING","Retained fighter identity and metadata must match the fitted carrier graph.");
        var slots=metadata.Abilities.Where(a=>node.GroupId==1653?a.AbilityId is 18 or 19 or 20 or 21:a.AbilityId is 33 or 34 or 35 or 36).ToArray();
        if(slots.Length!=1||slots[0].TargetMode!="itemTargeted"||slots[0].Charges is not {} charges||charges.ChargeCount is <1 or >100000
            ||!double.IsFinite(charges.RearmTimeSeconds)||charges.RearmTimeSeconds is <=0 or >3600
            ||slots[0].CooldownSeconds is not null||slots[0].Duration is not{EffectId:6431}||slots[0].UninterpretedFields.Count!=0||metadata.UninterpretedAssignmentFields.Count!=0)
            throw new EngineException("EVE_FIGHTER_ROCKET_METADATA","One sourced charged heavy-rocket slot with explicit duration and rearm metadata required.");
        var slot=slots[0];
        if(slot.Slot is <0 or >2||!metadata.RawAssignment.TryGetProperty("abilitySlot"+slot.Slot,out var retainedSlot)
            ||Wire.Hash(retainedSlot)!=Wire.Hash(slot.RawAssignment)||!slot.RawAssignment.TryGetProperty("charges",out var rawCharges)
            ||SdeCompiler.Integer(slot.RawAssignment,"abilityID")!=slot.AbilityId||SdeCompiler.Integer(rawCharges,"chargeCount")!=charges.ChargeCount
            ||!rawCharges.TryGetProperty("rearmTimeSeconds",out var rawRearm)||rawRearm.GetDouble()!=charges.RearmTimeSeconds
            ||SdeCompiler.Integer(slot.RawAbility,"_key")!=slot.AbilityId||slot.RawAbility.GetProperty("targetMode").GetString()!=slot.TargetMode)
            throw new EngineException("EVE_FIGHTER_ROCKET_METADATA","Rocket metadata differs from its retained source assignment.");
        var parameters=Parameters(node,roster,effect,current);
        return new(source,fitHash,fighterId,roster.TypeId,parameters.MaximumMembers,roster.MemberIds.Count,slots[0],parameters.PerMemberDamage,parameters.CycleSeconds,parameters.RangeMeters,parameters.Application,
            charges.ChargeCount,charges.RearmTimeSeconds,parameters.Inputs);
    }
    // Shared sourced missile parameters. Finite rocket charges and primary weapon
    // repetition remain separate ability metadata contracts over this one projection.
    internal static EveFighterMissileStats Parameters(DogmaItem node,EveFitFighter roster,System.Text.Json.JsonElement effect,DogmaEvaluator current,bool enforceMaximum=true){
        var item=node.Id;
        if(effect.GetProperty("name").GetString()!="fighterAbilityMissiles"||SdeCompiler.Integer(effect,"durationAttributeID")!=2182
            ||SdeCompiler.Integer(effect,"rangeAttributeID")!=2149||SdeCompiler.Integer(effect,"effectCategoryID")!=2
            ||effect.GetProperty("rangeChance").GetBoolean()||effect.TryGetProperty("falloffAttributeID",out _)||effect.TryGetProperty("modifierInfo",out _))
            throw new EngineException("EVE_FIGHTER_ROCKET_METADATA","Rocket effect does not match the declared range/duration binding.");
        var evaluator=current;
        var traces=new Dictionary<string,DogmaTrace>(StringComparer.Ordinal);
        double Read(int attribute,int? unit){
            if(!node.Attributes.ContainsKey(attribute))throw new EngineException("EVE_FIGHTER_ROCKET_ATTRIBUTE","Missing explicit rocket attribute: "+attribute);
            var trace=evaluator.Evaluate(item,attribute);
            if(!node.Attributes.ContainsKey(attribute)||trace.UnitId!=unit||!double.IsFinite(trace.Value)||trace.Value<0)
                throw new EngineException("EVE_FIGHTER_ROCKET_ATTRIBUTE","Explicit finite fitted rocket attributes with source units required: "+attribute);
            traces.Add(trace.Key,trace);return trace.Value;
        }
        var maximum=Read(2215,null);if(maximum is <1 or >12||maximum!=Math.Floor(maximum)||enforceMaximum&&roster.MemberIds.Count>maximum)
            throw new EngineException("EVE_FIGHTER_ROCKET_MEMBERS","Bounded fitted member count required.");
        var multiplier=Read(2130,104);
        var damage=new DamageVector(Read(2131,113),Read(2134,113),Read(2133,113),Read(2132,113)).Scale(multiplier);damage.Validate();
        var cycle=Read(2182,101)/1000;var range=Read(2149,1);
        var application=new MissileApplicationSettings(Read(2125,1),Read(2126,10),FighterAttackMath.Exponent(Read(2127,null),Read(2128,null)));
        MissileMath.Validate(application);
        if(cycle is <.001 or >3600||range is <=0 or >1e9||damage.Total<=0)
            throw new EngineException("EVE_FIGHTER_ROCKET_ATTRIBUTE","Positive bounded cycle, range and typed damage required.");
        return new((int)maximum,damage,cycle,range,application,traces);
    }
    public static EveFighterRocketApplication Apply(EveFighterRocketInput input,FighterEngagement engagement)
    {
        if(engagement.Members is <1 or >12||engagement.Members>input.FittedMembers||!double.IsFinite(engagement.DistanceMeters)||engagement.DistanceMeters is <0 or >1e9)
            throw new EngineException("EVE_FIGHTER_ROCKET_ENGAGEMENT","Living count cannot exceed fitted members; bounded nonnegative distance required.");
        var damage=MissileMath.Apply(input.Application,engagement.TargetSignatureMeters,engagement.TargetSpeedMetersPerSecond,
            AttributeEvaluator.Finite(input.PerMemberDamage.Total*engagement.Members));
        var inRange=engagement.DistanceMeters<=input.RangeMeters;
        return new(engagement,inRange,damage,inRange?damage.AppliedBeforeResistances:0);
    }
    public static void Verify(SdeStore store,EveFitRequest fit,EveFighterRocketInput input)
    {
        if(Wire.Hash(Compile(store,fit,input.FighterId))!=Wire.Hash(input))throw new EngineException("EVE_FIGHTER_ROCKET_BINDING","Rocket projection differs from retained fit and source.");
    }
}
