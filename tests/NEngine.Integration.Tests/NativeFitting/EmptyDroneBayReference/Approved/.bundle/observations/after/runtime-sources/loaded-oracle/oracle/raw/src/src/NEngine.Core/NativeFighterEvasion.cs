using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Sourced anti-fighter evasion over existing timed self effects; explicit all-layer policy.</summary>
public static class NativeFighterEvasion
{
    public const string Policy="scripted-fitted-missile-primary-all-layer-evasion-v7";
    public static void ValidateHistory(WorldState world){
        foreach(var (id,binding) in world.NativeFighters.Where(p=>p.Value.Experiment.Policy==Policy||p.Value.Experiment.Policy==NativeFighterInterception.Policy&&p.Value.Experiment.OtherAbilities=="evasion_and_interception")){
            var ship=world.Ships.Single(s=>s.Id==id);var ability=ship.Abilities.Single(a=>a.Id=="evasion");
            var activations=world.FighterActivations.Where(a=>a.SquadronId==id&&a.AbilityId=="evasion").OrderBy(a=>a.Sequence).ToArray();
            var all=world.Effects.Where(e=>e.SourceId==id&&e.AbilityId=="evasion").ToArray();
            if(all.Length!=activations.Length*ability.Effects.Count)throw new EngineException("CHECKPOINT_FIGHTER_EVASION","Every paid evasion requires the complete set of self effects.");
            for(var i=0;i<activations.Length;i++){
                var a=activations[i];var effects=all.Where(e=>e.CauseId==a.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if(effects.Length!=ability.Effects.Count||!effects.Select(e=>e.RuleId).Order().SequenceEqual(ability.Effects.Select(e=>e.RuleId).Order())
                    ||effects.Any(e=>e.TargetId!=id||e.ActivationOrdinal!=i+1||e.StartedAtUs!=a.TimeUs||e.ExpiresAtUs!=a.BusyUntilUs))
                    throw new EngineException("CHECKPOINT_FIGHTER_EVASION","Evasion payload identities and timing differ from activation history.");
            }
        }
    }
    public static AbilityDefinition Build(NativeFighterBinding binding,Func<string,double,string,string> value){
        var metadata=binding.AbilityMetadata;
        var slots=metadata.Abilities.Where(a=>a.AbilityId==13).ToArray();
        var effect=binding.Tackle.Records.SingleOrDefault(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6439)?.Row;
        if(slots.Length!=1||slots[0].TargetMode!="untargeted"||slots[0].Charges is not null||slots[0].CooldownSeconds is null
            ||slots[0].Duration is not{EffectId:6439}||slots[0].UninterpretedFields.Count!=0||metadata.UninterpretedAssignmentFields.Count!=0||effect is null
            ||effect.Value.GetProperty("name").GetString()!="fighterAbilityEvasiveManeuvers"||SdeCompiler.Integer(effect.Value,"durationAttributeID")!=2123
            ||SdeCompiler.Integer(effect.Value,"effectCategoryID")!=1||effect.Value.TryGetProperty("modifierInfo",out _))
            throw new EngineException("NATIVE_FIGHTER_EVASION","One sourced untargeted evasion ability with known timing and effects required.");
        var slot=slots[0];
        if(!metadata.RawAssignment.TryGetProperty("abilitySlot"+slot.Slot,out var assignment)||Wire.Hash(assignment)!=Wire.Hash(slot.RawAssignment)
            ||SdeCompiler.Integer(assignment,"abilityID")!=13||assignment.GetProperty("cooldownSeconds").GetDouble()!=slot.CooldownSeconds
            ||slot.Duration!.Source.TypeId!=binding.Roster.TypeId||slot.Duration.Source.AttributeId!=2123||slot.Duration.Source.UnitId!=101
            ||slot.Duration.Source.Value/1000!=slot.Duration.Seconds||SdeCompiler.Integer(slot.RawAbility,"_key")!=13||slot.RawAbility.GetProperty("targetMode").GetString()!=slot.TargetMode)
            throw new EngineException("NATIVE_FIGHTER_EVASION","Cooldown must match the retained source assignment.");
        var node=binding.Snapshot.Graph.Items.Single(n=>n.Id=="fighter."+binding.Roster.Id);var evaluator=new DogmaEvaluator(binding.Snapshot.Graph);
        double Read(int id,int unit){
            if(!node.Attributes.ContainsKey(id))throw new EngineException("NATIVE_FIGHTER_EVASION","Explicit evasion attribute required: "+id);
            var t=evaluator.Evaluate(node.Id,id);
            if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("NATIVE_FIGHTER_EVASION","Invalid evasion unit or number: "+id);
            return t.Value;
        }
        var seconds=Read(2123,101)/1000;var cooldown=slot.CooldownSeconds.Value;
        var speed=Read(2224,124);var signature=Read(2225,105);
        if(seconds is <.001 or >3600||!double.IsFinite(cooldown)||cooldown is <0 or >3600||speed is <0 or >1000||signature is <=-100 or >0)
            throw new EngineException("NATIVE_FIGHTER_EVASION","Bounded sourced duration, cooldown, speed and signature reduction required.");
        var cycle=binding.Experiment.EvasionCooldownAnchor=="activation"?Math.Max(seconds,cooldown):seconds+cooldown;
        if(cycle>3600)throw new EngineException("NATIVE_FIGHTER_EVASION","Evasion cycle exceeds the runtime bound.");
        var effects=new List<EffectDefinition>();
        void Add(string id,EffectChannel channel,double percent)=>effects.Add(new(){Id=id,Channel=channel,DurationMode="fighter_ability",
            ChanceRef=value("evasion."+id+".chance",1,"scalar"),PercentRef=value("evasion."+id+".percent",percent,"scalar")});
        Add("speed",EffectChannel.MaxSpeed,speed);Add("signature",EffectChannel.SignatureRadius,signature);
        foreach(var (attribute,damage) in new[]{(2118,"Em"),(2121,"Explosive"),(2120,"Kinetic"),(2119,"Thermal")}){
            var resonance=Read(attribute,108);
            if(resonance is <0 or >1)throw new EngineException("NATIVE_FIGHTER_EVASION","Evasion resonance multiplier must be in [0,1].");
            foreach(var layer in new[]{"Shield","Armor","Hull"})Add(layer+damage,Enum.Parse<EffectChannel>(layer+damage),(resonance-1)*100);
        }
        return new(){Id="evasion",Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,FighterAbility=new(checked((long)Math.Round(seconds*1e6)),"evasion"),
            Stats=new(){["cycle"]=value("evasion.cycle",cycle,"s"),["range"]=value("evasion.range",0,"m"),["capacitorCost"]=value("evasion.cost",0,"gj")},Effects=effects};
    }
}
