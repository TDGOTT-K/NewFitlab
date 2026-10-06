using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeFighterBombExperiment(string Policy,[property:JsonRequired] int LoadedCharges,[property:JsonRequired] int ReserveCharges,
    string Space,Vec3 InitialDirection);
public sealed record NativeFighterBombSource(EveFighterBombResult Source,JsonElement BombType,SdeRecordSource TypeSource);

public static class NativeFighterBombs
{
    public const string Policy="per_member_bomb_squadron_charge_fixed_direction_finite_rearm_nullsec_experiment_v1";
    public static bool Valid(NativeFighterBombExperiment? p)=>p is not null&&p.Policy==Policy&&p.Space=="nullsec"
        &&p.LoadedCharges is >=0 and <=100000&&p.ReserveCharges is >=0 and <=100000&&p.InitialDirection is not null;
    public static EveFighterBombProjection Project(NativeFighterBinding binding,DogmaEvaluator evaluator){
        var retained=binding.BombSource??throw new EngineException("NATIVE_FIGHTER_BOMB_BINDING","Retained bomb source required.");
        var source=retained.Source;var snapshot=binding.Snapshot;var id=binding.Roster.Id;
        var fighter=snapshot.Graph.Items.Single(i=>i.Id=="fighter."+id);
        var bomb=snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="fighterBomb."+id)
            ??throw new EngineException("NATIVE_FIGHTER_BOMB_BINDING","Linked fitted payload required.");
        var slots=binding.AbilityMetadata.Abilities.Where(a=>a.AbilityId==7).ToArray();
        if(fighter.GroupId!=1653||slots.Length!=1||slots[0].Duration is not{EffectId:6485}||slots[0].Charges is null
            ||slots[0].TargetMode!="pointTargeted"||!slots[0].DisallowInHighSec||!slots[0].DisallowInLowSec||slots[0].CooldownSeconds is not null
            ||slots[0].UninterpretedFields.Count!=0||source.FighterTypeId!=fighter.TypeId||source.BombTypeId!=bomb.TypeId
            ||source.BuildNumber!=snapshot.Source.BuildNumber||source.SourceSha256!=snapshot.Source.ArchiveSha256
            ||Wire.Hash(source.Metadata)!=Wire.Hash(slots[0])||retained.TypeSource.Table!="types"||retained.TypeSource.Id!=bomb.TypeId
            ||retained.TypeSource.BuildNumber!=snapshot.Source.BuildNumber||retained.TypeSource.SourceSha256!=snapshot.Source.ArchiveSha256
            ||retained.BombType.GetProperty("_key").GetInt32()!=bomb.TypeId||retained.BombType.GetProperty("groupID").GetInt32()!=90)
            throw new EngineException("NATIVE_FIGHTER_BOMB_BINDING","Bomb metadata and linked payload must agree with the fitted source.");
        var slot=slots[0];var raw=slot.RawAssignment.GetProperty("charges");
        var effect=binding.Tackle.Records.SingleOrDefault(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6485)?.Row;
        if(effect is null||effect.Value.GetProperty("name").GetString()!="fighterAbilityLaunchBomb"
            ||effect.Value.GetProperty("effectCategoryID").GetInt32()!=1||effect.Value.GetProperty("durationAttributeID").GetInt32()!=2349||effect.Value.TryGetProperty("modifierInfo",out _)
            ||slot.Duration!.Source.TypeId!=fighter.TypeId||slot.Duration.Source.AttributeId!=2349||slot.Duration.Source.UnitId!=101
            ||slot.Duration.Seconds!=slot.Duration.Source.Value/1000||slot.RawAbility.GetProperty("_key").GetInt32()!=7)
            throw new EngineException("NATIVE_FIGHTER_BOMB_BINDING","Known retained bomb effect and timing source required.");
        if(raw.GetProperty("chargeCount").GetInt32()!=source.SourceChargeCount||raw.GetProperty("rearmTimeSeconds").GetDouble()!=source.SourceRearmSeconds
            ||slot.Charges!.ChargeCount!=source.SourceChargeCount||slot.Charges.RearmTimeSeconds!=source.SourceRearmSeconds
            ||slot.RawAssignment.GetProperty("abilityID").GetInt32()!=7||slot.RawAbility.GetProperty("targetMode").GetString()!=slot.TargetMode
            ||Wire.Hash(binding.AbilityMetadata.RawAssignment.GetProperty("abilitySlot"+slot.Slot))!=Wire.Hash(slot.RawAssignment)
            ||source.SourceChargeCount is <1 or >100000||!double.IsFinite(source.SourceRearmSeconds)||source.SourceRearmSeconds is <.001 or >3600)
            throw new EngineException("NATIVE_FIGHTER_BOMB_BINDING","Charge and rearm values must match the retained raw assignment.");
        return EveFighterBombs.Project(evaluator,fighter,bomb,id,source,retained.BombType.GetProperty("radius").GetDouble(),retained.TypeSource);
    }
    public static (AbilityDefinition Ability,FighterRearmSettings Rearm) Build(NativeFighterBinding binding,Func<string,double,string,string> value){
        var policy=binding.Experiment.Bombs;
        if(!Valid(policy))throw new EngineException("NATIVE_FIGHTER_BOMB_POLICY","Explicit bomb experiment required.");
        var p=Project(binding,new DogmaEvaluator(binding.Snapshot.Graph));var b=p.Payload;
        if(policy!.LoadedCharges>p.SourceChargeCount)throw new EngineException("NATIVE_FIGHTER_BOMB_CHARGES","Loaded charges exceed sourced squadron capacity.");
        var direction=BombSystem.Direction(policy.InitialDirection);
        return(new(){Id="bombs",Mechanism="bomb",Ammo=policy.LoadedCharges,AmmoPerActivation=1,FighterAbility=new(0),
            DamageProfile=new(b.Components.Em,b.Components.Explosive,b.Components.Kinetic,b.Components.Thermal),
            Stats=new(){["damage"]=value("bombs.damage",b.VolleyDamage,"hp"),["cycle"]=value("bombs.cycle",p.AbilityCycleSeconds,"s"),
                ["range"]=value("bombs.radius",b.BlastRadiusMeters,"m"),["capacitorCost"]=value("bombs.cost",0,"gj")},
            Bomb=new(value("bombs.speed",b.SpeedMetersPerSecond,"m/s"),value("bombs.fuse",b.FlightSeconds,"s"),value("bombs.hp",b.Defense.TotalHitpoints,"hp"),
                new(1,1,1,1),direction){Body=NativeBomb.Body(b)}},new(p.SourceChargeCount,policy.ReserveCharges,checked((long)Math.Round(p.SourceRearmSeconds*1e6))));
    }
    public static void ValidateCurrent(NativeFighterBinding binding,DogmaEvaluator before,DogmaEvaluator after){
        if(binding.BombSource is null)return;
        if(Wire.Hash(Project(binding,before))!=Wire.Hash(Project(binding,after)))
            throw new EngineException("NATIVE_FIGHTER_TRANSITION_UNSUPPORTED","Fixed bomb payload changed with the carrier graph.");
    }
}
