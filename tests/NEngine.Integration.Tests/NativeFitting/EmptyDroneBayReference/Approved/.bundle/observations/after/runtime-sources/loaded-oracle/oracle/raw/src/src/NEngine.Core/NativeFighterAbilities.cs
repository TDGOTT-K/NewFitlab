using NEngine.Core.Data;

namespace NEngine.Core;

public static class NativeFighterAbilities
{
    public static AbilityDefinition Jump(NativeFighterBinding binding,Func<int,int?,double> read,Func<string,double,string,string> value)
    {
        var slots=binding.AbilityMetadata.Abilities.Where(a=>a.AbilityId==5).ToArray();
        var effect=binding.Tackle.Records.SingleOrDefault(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6442)?.Row;
        if(slots.Length!=1||slots[0].Duration is not{EffectId:6442}||slots[0].CooldownSeconds is null||slots[0].TargetMode!="pointTargeted"
            ||slots[0].Charges is not null||slots[0].UninterpretedFields.Count!=0||effect is null
            ||SdeCompiler.Integer(effect.Value,"durationAttributeID")!=2155||SdeCompiler.Integer(effect.Value,"rangeAttributeID")!=2154
            ||SdeCompiler.Integer(effect.Value,"effectCategoryID")!=1||effect.Value.GetProperty("name").GetString()!="fighterAbilityMicroJumpDrive"
            ||effect.Value.TryGetProperty("modifierInfo",out _))
            throw new EngineException("NATIVE_FIGHTER_JUMP","One sourced point-targeted microjump with known metadata required.");
        var slot=slots[0];
        if(!slot.RawAssignment.TryGetProperty("abilityID",out var abilityId)||abilityId.GetInt32()!=5
            ||!slot.RawAssignment.TryGetProperty("cooldownSeconds",out var rawCooldown)||rawCooldown.GetDouble()!=slot.CooldownSeconds
            ||!binding.AbilityMetadata.RawAssignment.TryGetProperty("abilitySlot"+slot.Slot,out var assignment)||Wire.Hash(assignment)!=Wire.Hash(slot.RawAssignment)
            ||slot.Duration!.Source.TypeId!=binding.Roster.TypeId||slot.Duration.Source.AttributeId!=2155||slot.Duration.Source.UnitId!=101
            ||slot.Duration.Source.Value/1000!=slot.Duration.Seconds)
            throw new EngineException("NATIVE_FIGHTER_JUMP","Microjump timing projection must agree with retained source assignment.");
        var duration=read(2155,101)/1000;var distance=read(2154,1);var cooldown=slots[0].CooldownSeconds!.Value;
        if(!binding.Snapshot.Graph.Items.Single(n=>n.Id=="fighter."+binding.Roster.Id).Attributes.ContainsKey(2156))
            throw new EngineException("NATIVE_FIGHTER_JUMP","Explicit sourced microjump signature bonus required.");
        var cycle=binding.Experiment.JumpCooldownAnchor=="activation"?Math.Max(duration,cooldown):duration+cooldown;
        if(!double.IsFinite(cooldown)||cooldown<0||duration is <.001 or >3600||distance is <=0 or >1e9||cycle is <.001 or >3600)
            throw new EngineException("NATIVE_FIGHTER_JUMP","Fitted distance/preparation and sourced cooldown must fit runtime bounds.");
        return new(){Id="microjump",Mechanism="fighterJump",Ammo=0,AmmoPerActivation=0,
            FighterAbility=new(checked((long)Math.Round(duration*1e6)),"movement"){MovementEffectId=6442},
            FighterJump=new(value("microjump.distance",distance,"m")){SignatureBonusPercentRef=value("microjump.signatureBonus",read(2156,124),"scalar")},
            Stats=new(){["cycle"]=value("microjump.cycle",cycle,"s"),["range"]=value("microjump.range",0,"m"),["capacitorCost"]=value("microjump.cost",0,"gj")}};
    }
    public static AbilityDefinition Mwd(NativeFighterBinding binding,Func<int,int?,double> read,Func<string,double,string,string> value)
    {
        var slots=binding.AbilityMetadata.Abilities.Where(a=>a.AbilityId==4).ToArray();
        var effect=binding.Tackle.Records.SingleOrDefault(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6441)?.Row;
        if(slots.Length!=1||slots[0].Duration is not{EffectId:6441}||slots[0].CooldownSeconds is null||slots[0].TargetMode!="untargeted"
            ||slots[0].Charges is not null||slots[0].UninterpretedFields.Count!=0||effect is null
            ||SdeCompiler.Integer(effect.Value,"durationAttributeID")!=2157||SdeCompiler.Integer(effect.Value,"effectCategoryID")!=1
            ||effect.Value.GetProperty("name").GetString()!="fighterAbilityMicroWarpDrive"||effect.Value.TryGetProperty("modifierInfo",out _))
            throw new EngineException("NATIVE_FIGHTER_MWD","One sourced MWD ability with known metadata required.");
        var duration=read(2157,101)/1000;var cooldown=slots[0].CooldownSeconds!.Value;
        var speed=read(2152,124);var signature=read(2153,124);
        var cycle=binding.Experiment.MwdCooldownAnchor=="activation"?Math.Max(duration,cooldown):duration+cooldown;
        if(!double.IsFinite(cooldown)||cooldown<0||duration<=0||speed is <=0 or >1000||signature is <=0 or >1000||cycle is <.001 or >3600)
            throw new EngineException("NATIVE_FIGHTER_MWD","Fitted duration/boosts and sourced cooldown must fit runtime bounds.");
        return new(){Id="mwd",Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,
            FighterAbility=new(checked((long)Math.Round(duration*1e6)),"movement"){MovementEffectId=6441},
            Stats=new(){["cycle"]=value("mwd.cycle",cycle,"s"),["range"]=value("mwd.range",0,"m"),["capacitorCost"]=value("mwd.cost",0,"gj")},
            Effects=[new(){Id="speed",Channel=EffectChannel.MaxSpeed,DurationMode="fighter_ability",ChanceRef=value("mwd.speedChance",1,"scalar"),PercentRef=value("mwd.speedBonus",speed,"scalar")},
                new(){Id="signature",Channel=EffectChannel.SignatureRadius,DurationMode="fighter_ability",ChanceRef=value("mwd.signatureChance",1,"scalar"),PercentRef=value("mwd.signatureBonus",signature,"scalar")}]};
    }
}
