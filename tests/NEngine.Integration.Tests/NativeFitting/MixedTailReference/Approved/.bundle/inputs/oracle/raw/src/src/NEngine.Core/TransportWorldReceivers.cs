using NEngine.Core.Dogma;

namespace NEngine.Core;

internal sealed record TransportWorldReceiver(string EntityId,string EntityKind,Vec3 PositionMeters,Vec3 VelocityMetersPerSecond,
    bool InSpace,string? AvailabilityReason,TransportExperimentalClass Classification,string ClassificationReason,DogmaTrace? CapitalTrace);
internal sealed record TransportWorldSnapshot(string Policy,long TimeUs,long BeforeEventSequence,EveDataBinding Source,
    DogmaAttribute CapitalDefinition,IReadOnlyList<TransportWorldReceiver> Receivers)
{
    public bool NativeReceiverRulesVerified=>false;
    public string Scope=>"operator_world_ship_roster_fixed_hull_classification_not_transport_permission";
}

/// <summary>Trusted native world adapter; declared default provenance stays distinct from unknown source.</summary>
internal static class TransportWorldReceivers
{
    public const string Policy="transport-fixed-native-hull-capital-flag-pinned-default-snapshot-v1";
    public static TransportWorldSnapshot Capture(WorldState world,EveTransportDoomsdayInput source){
        // The external source boundary must call EveTransportDoomsdayInputs.Verify before admitting the binding.
        var definition=source.Inactive.Graph.Definitions.GetValueOrDefault(1785);
        if(source.Source.BuildNumber!=3503375||source.Inactive.Source!=source.Source||definition is not{Id:1785,Name:"isCapitalSize",UnitId:137,DefaultValue:0,Stackable:true})
            throw new EngineException("TRANSPORT_CLASS_SOURCE","Pinned capital-size definition and explicitly declared zero default required.");
        var rows=world.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal).Select(ship=>{
            var inSpace=DroneSystem.InSpace(ship);
            var available=!inSpace?"NOT_IN_SPACE":NativeJumpCloaking.Protected(ship,world.TimeUs)?"TARGET_PROTECTED":
                NativeCloaking.Hidden(ship)?"CLOAKED_RECEIVER_RULE_UNVERIFIED":null;
            var (classification,reason,trace)=Classify(world,ship,source.Source,definition);
            return new TransportWorldReceiver(ship.Id,GroupMicroJump.Kind(ship),ship.Position with{},ship.Velocity with{},inSpace,available,classification,reason,trace);
        }).ToArray();
        return new(Policy,world.TimeUs,checked(world.EventSequence+1),source.Source,definition,rows);
    }
    static (TransportExperimentalClass,string,DogmaTrace?) Classify(WorldState world,ShipState ship,EveDataBinding source,DogmaAttribute definition){
        if(ship.Drone is not null||ship.Fighter is not null)return(TransportExperimentalClass.unknown,"TRANSPORT_NONSHIP_RECEIVER_UNREVIEWED",null);
        var snapshot=world.FittingGraphs.GetValueOrDefault(ship.Id)?.Snapshot;
        if(snapshot is null)return(TransportExperimentalClass.unknown,"TRANSPORT_NATIVE_RECEIVER_SOURCE_REQUIRED",null);
        if(snapshot.Source!=source)return(TransportExperimentalClass.unknown,"TRANSPORT_RECEIVER_SOURCE_MISMATCH",null);
        var native=snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="ship");
        if(native?.CategoryId!=6)return(TransportExperimentalClass.unknown,"TRANSPORT_NATIVE_SHIP_CATEGORY_REQUIRED",null);
        if(snapshot.Graph.Definitions.TryGetValue(1785,out var existing)&&existing!=definition)
            return(TransportExperimentalClass.unknown,"TRANSPORT_CAPITAL_DEFINITION_MISMATCH",null);
        var graph=DogmaGraphCopy.Copy(snapshot.Graph);graph.Definitions[1785]=definition;
        var trace=new DogmaEvaluator(graph).Evaluate("ship",1785);
        if(trace.Value is not(0 or 1))return(TransportExperimentalClass.unknown,"TRANSPORT_CAPITAL_FLAG_INVALID",trace);
        return(trace.Value==1?TransportExperimentalClass.capitalShip:TransportExperimentalClass.ordinaryShip,
            trace.Origin=="declared_dogma_default"?"PINNED_DECLARED_CAPITAL_DEFAULT":"FITTED_CAPITAL_FLAG",trace);
    }
}
