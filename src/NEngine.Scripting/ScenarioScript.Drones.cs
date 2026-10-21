namespace NEngine.Scripting;

internal sealed partial class ScenarioScript
{
    private const string Drones = """
          const droneGroups = (ship,groups) => {
            if (groups===null || groups===undefined) return null;
            const result=Object.create(null);
            for (const [path,data] of Object.entries(groups)) {
              const group={...data};
              group.launch=() => droneOrder(ship,group,'droneLaunch');
              group.engage=t => droneOrder(ship,group,'droneEngage',t);
              group.returnToBay=() => droneOrder(ship,group,'droneReturnToBay');
              group.returnAndOrbit=() => droneOrder(ship,group,'droneReturnAndOrbit');
              result[path]=Object.freeze(group);
            }
            return Object.freeze(result);
          };
          const droneOrder = (ship,group,action,target=null) => {
            if (!ship.my) return ERR_NOT_OWNER;
            let id=null;
            if (action==='droneEngage') {
              id=targetId(target);
              if (typeof id!=='string' || !id) return ERR_INVALID_TARGET;
            }
            const permission=controllable(ship);
            if (permission!==OK) return permission;
            const initial={action:({launch:'droneLaunch',engage:'droneEngage',
              returnToBay:'droneReturnToBay',returnAndOrbit:'droneReturnAndOrbit'})[group.order] || null,
              target:group.target};
            const deployed=group.members.filter(m=>m.status==='deployed');
            const returning=group.members.some(m=>m.status==='returning');
            if (action==='droneEngage' || action==='droneReturnAndOrbit') {
              // Both tasks require deployed members. Returning-to-bay is not an orbit-ready state.
              if (action==='droneEngage') {
                const object=objects[id];
                if (!object || object.kind!=='ship' || object.state!=='alive' || id===ship.id)
                  return ERR_INVALID_TARGET;
                if (!deployed.length) return ERR_BUSY;
                if (!ship.locks.includes(id)) return ERR_TARGET_NOT_LOCKED;
                if (ship.pos.getRangeTo(object)>group.controlRange) return ERR_NOT_IN_RANGE;
              } else if (!deployed.length) return ERR_BUSY;
              // A non-observed member position cannot be used for a local range assertion.
              if (deployed.every(m=>objects[m.id] &&
                ship.pos.getRangeTo(objects[m.id])>group.controlRange)) return ERR_NOT_IN_RANGE;
            } else if (action==='droneLaunch') {
              // An unchanged declaration is OK even though its members are already in space.
              if (initial.action!=='droneLaunch') {
                if (!group.members.some(m=>m.status==='inBay'))
                  return deployed.length || returning ? ERR_BUSY : ERR_NOT_ENOUGH_RESOURCES;
                const all=Object.values(ship.droneGroups);
                if (all.reduce((sum,g)=>sum+g.occupiedActive,0)>=group.activeLimit
                  || all.reduce((sum,g)=>sum+g.occupiedBandwidth,0)+group.memberBandwidth>group.bandwidthLimit)
                  return ERR_FULL;
              }
            } else if (!deployed.length && !returning) return ERR_BUSY;
            // No script-side count/bandwidth reservation or per-member command expansion.
            // Other groups may race for resources; Rules records each actual member outcome.
            return order(ship,action,'drone/'+group.path,initial,group.path,id);
          };
        """;
}
