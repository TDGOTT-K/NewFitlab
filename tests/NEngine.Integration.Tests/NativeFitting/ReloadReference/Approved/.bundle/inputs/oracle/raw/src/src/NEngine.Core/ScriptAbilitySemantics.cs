using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ScriptAbilityRole>))]
public enum ScriptAbilityRole { commandBurst, weapon, areaWeapon, bomb, effect, repair, energy, energyNeutralization, energyTransfer, energyNosferatu, capacitorInjection,
    remoteSensorSupport, sensorDampening, localSensorSupport, localWeaponSupport, reactiveArmor, propulsion, ecm, warpScrambling,
    moduleBlocking, interdictionEmission, interdictionNullification, fighterSupportControl, fighterInterception, shipMicroJump, fighterMicroJump, paidCycleMode, remoteWeaponSupport, phenomena, breacherPod, breachControl, autoTargetingMissile, bombInterception, burstProjector }
[JsonConverter(typeof(JsonStringEnumConverter<ScriptClassificationState>))]
public enum ScriptClassificationState { known, unknown }
public sealed record ScriptAbilitySemantics(ScriptClassificationState State,IReadOnlyList<ScriptAbilityRole> Roles,
    IReadOnlyList<EffectChannel> EffectChannels,string? EnergyOperation,string? RepairLayer,string? ReasonCode);
public sealed record ScriptAbilityOverload(ScriptSupport Support,bool? Requested,bool? Applied,string? ReasonCode);

/// <summary>Describes admitted payloads; does not infer diplomacy, strength, readiness or actual delivery.</summary>
public static class ScriptAbilityDescriptions
{
    public const string RuleVersion="admitted-ability-semantics-v5";
    public static ScriptAbilitySemantics Describe(AbilityState a){
        var roles=new HashSet<ScriptAbilityRole>();string? reason=null;
        switch(a.Mechanism){
            case "burstProjector":roles.Add(ScriptAbilityRole.burstProjector);break;
            case "reactiveArmor":roles.Add(ScriptAbilityRole.reactiveArmor);break;
            case "defender":roles.Add(ScriptAbilityRole.bombInterception);break;
            case "breacherPod":roles.Add(ScriptAbilityRole.breacherPod);break;
            case "stasisProbeLauncher":roles.Add(ScriptAbilityRole.effect);reason="STASIS_PROBE_TYPED_VIEW_REQUIRED_TASK_COMMAND_ONLY";break;
            case "warpProbeLauncher":roles.Add(ScriptAbilityRole.interdictionEmission);reason="WARP_PROBE_TYPED_VIEW_REQUIRED_TASK_COMMAND_ONLY";break;
            case "probeLauncher":reason="PROBE_TYPED_VIEW_REQUIRED_TASK_COMMANDS_ONLY";break;
            case "commandBurst":roles.Add(ScriptAbilityRole.commandBurst);break;
            case "phenomena":roles.Add(ScriptAbilityRole.phenomena);break;
            case "burstJammer":roles.Add(ScriptAbilityRole.effect);roles.Add(ScriptAbilityRole.ecm);break;
            // The mechanism identity is enough to classify the family. Runtime payload
            // observation and action readiness remain separate CycleMode fields.
            case "bastion":case "cycleMode":roles.Add(ScriptAbilityRole.paidCycleMode);break;
            case "doomsday":case "direct":case "spool":case "missile":case "fighterAttack":case "vorton":roles.Add(ScriptAbilityRole.weapon);break;
            case "transportDoomsday":reason="TRANSPORT_TYPED_VIEW_REQUIRED_NON_DAMAGE_OFFENSIVE";break;
            case "beamDoomsday":roles.Add(ScriptAbilityRole.weapon);roles.Add(ScriptAbilityRole.areaWeapon);break;
            case "pulse":roles.Add(ScriptAbilityRole.areaWeapon);break;
            case "bomb":roles.Add(ScriptAbilityRole.bomb);break;
            case "repair":roles.Add(ScriptAbilityRole.repair);if(a.Repair is null)reason="REPAIR_PAYLOAD_UNAVAILABLE";break;
            case "energy":
                roles.Add(ScriptAbilityRole.energy);
                var operation=a.Energy?.Operation switch{"neutralize"=>ScriptAbilityRole.energyNeutralization,"transmit"=>ScriptAbilityRole.energyTransfer,
                    "nosferatu"=>ScriptAbilityRole.energyNosferatu,"inject"=>ScriptAbilityRole.capacitorInjection,_=>(ScriptAbilityRole?)null};
                if(operation is {} role)roles.Add(role);else reason="ENERGY_OPERATION_UNCLASSIFIED";break;
            case "effect":case "selfEffect":roles.Add(ScriptAbilityRole.effect);break;
            case "shipMicroJump":roles.Add(ScriptAbilityRole.shipMicroJump);break;
            case "fighterJump":roles.Add(ScriptAbilityRole.fighterMicroJump);break;
            default:reason="MECHANISM_UNCLASSIFIED";break;
        }
        // Flags and channels describe the retained definition, including legitimate zero-strength channels.
        if(NativeAutoTargeting.Is(a))roles.Add(ScriptAbilityRole.autoTargetingMissile);
        foreach(var e in a.Effects){
            if(e.Channel==EffectChannel.BreacherReceived)roles.Add(ScriptAbilityRole.breachControl);
            if(e.RemoteSensorBoost)roles.Add(ScriptAbilityRole.remoteSensorSupport);
            if(e.RemoteTrackingBoost)roles.Add(ScriptAbilityRole.remoteWeaponSupport);
            if(e.SensorDampening)roles.Add(ScriptAbilityRole.sensorDampening);
            if(e.LocalSensorBoost)roles.Add(ScriptAbilityRole.localSensorSupport);
            if(e.LocalWeaponBoost)roles.Add(ScriptAbilityRole.localWeaponSupport);
            if(e.Propulsion is not null)roles.Add(ScriptAbilityRole.propulsion);
            if(e.Ecm is not null)roles.Add(ScriptAbilityRole.ecm);
            if(e.Scrambler is not null)roles.Add(ScriptAbilityRole.warpScrambling);
            if(e.ModuleBlock is not null)roles.Add(ScriptAbilityRole.moduleBlocking);
            if(e.Emitter is not null)roles.Add(ScriptAbilityRole.interdictionEmission);
            if(e.BubbleImmunity is not null)roles.Add(ScriptAbilityRole.interdictionNullification);
            if(e.FighterSupportControl)roles.Add(ScriptAbilityRole.fighterSupportControl);
            if(e.FighterInterception)roles.Add(ScriptAbilityRole.fighterInterception);
        }
        return new(reason is null?ScriptClassificationState.known:ScriptClassificationState.unknown,
            roles.Order().ToArray(),a.BurstJammer is null?a.Effects.Select(e=>e.Channel).Distinct().Order().ToArray():[EffectChannel.Ecm],a.Energy?.Operation,a.Repair?.Layer,reason);
    }
    public static ScriptAbilityOverload Overload(ShipState ship,AbilityState a)=>ship.WeaponOverload.TryGetValue(a.Id,out var state)
        ?new(ScriptSupport.supported,state.Requested,state.Applied,null)
        :new(ScriptSupport.unsupported,null,null,"OVERLOAD_NOT_REGISTERED");
}
