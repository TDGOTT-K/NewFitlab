namespace NEngine.Scripting;

internal sealed partial class ScenarioScript
{
    // These helpers only admit observable commands and arbitrate persistent intent slots.
    // Rules still owns payments, cycle boundaries, acquisition timers and execution-time rejection.
    private const string Commands = """
          const controllable = ship => {
            if (!ship.my) return ERR_NOT_OWNER;
            if (ship.kind!=='ship') return ERR_UNSUPPORTED;
            return ship.state==='alive' ? OK : ERR_BUSY;
          };
          const lockOrder = (ship,target,locking) => {
            const permission=controllable(ship);
            if (permission!==OK) return permission;
            const id=targetId(target), object=objects[id];
            if (!object || id===ship.id || object.kind!=='ship' || object.state!=='alive')
              return ERR_INVALID_TARGET;
            const held=ship.locks.includes(id) || ship.locking.some(l=>l.targetId===id);
            const slot='lock/'+id, prior=intents.get(ship.id+'/'+slot);
            if (locking && !(prior ? prior.action==='lock' : held)) {
              // Start with actual occupied slots, including references redacted by visibility.
              // Only successful calls reserve/release slots; failure cannot replace a prior success.
              let used=ship.lockSlotsUsed;
              for (const intent of intents.values()) {
                if (intent.ship!==ship.id || !intent.slot?.startsWith('lock/')) continue;
                used+=(intent.action==='lock' ? 1 : 0)-(intent.initial.action==='lock' ? 1 : 0);
              }
              if (used>=ship.maxLockedTargets) return ERR_FULL;
            }
            const result=order(ship,locking ? 'lock' : 'unlock',slot,
              {action:held ? 'lock' : 'unlock',target:id},null,id);
            if (result===OK) intents.get(ship.id+'/'+slot).slot=slot;
            return result;
          };
          const moduleOrder = (ship,address,action,target=null,enabled=null,chargeTypeId=null) => {
            if (!ship.my) return ERR_NOT_OWNER;
            if (typeof address!=='string' || !/^(?:[HML][1-8]|R[1-3]|G[1-9][0-9]*)$/.test(address))
              return ERR_INVALID_ARGS;
            if ((action==='setAutoRepeat' || action==='setOverload') && typeof enabled!=='boolean')
              return ERR_INVALID_ARGS;
            if (action==='reload' && (!Number.isInteger(chargeTypeId) || chargeTypeId<=0
              || chargeTypeId>2147483647)) return ERR_INVALID_ARGS;
            // Group calls are not expanded into member calls: no group mechanism is admitted yet.
            if (address[0]==='G') return ERR_UNSUPPORTED;
            if (!ship.modules || !Object.hasOwn(ship.modules,address)) return ERR_UNSUPPORTED;
            const module=ship.modules?.[address];
            if (!module || module.cycleUs===null) return ERR_UNSUPPORTED;
            if (action==='reload' && (!module.canReload || chargeTypeId!==module.charge))
              return ERR_UNSUPPORTED;
            if (action==='setOverload' && !module.canOverload) return ERR_UNSUPPORTED;
            if ((action==='setOverload' || action==='activate') && module.state==='offline')
              return ERR_MODULE_OFFLINE;
            const permission=controllable(ship);
            if (permission!==OK) return permission;
            const path=({H:'high',M:'med',L:'low',R:'rig'})[address[0]]+':'+(Number(address.slice(1))-1);
            if (action==='reload') {
              // A partial magazine still needs the existing same-charge reload operation. Only an
              // observed in-progress request is already satisfied; never imitate inventory/payment.
              const slot='ammo/'+address;
              const result=order(ship,action,slot,{action,chargeTypeId:module.reload?.chargeTypeId ?? null},path);
              if (result===OK) intents.get(ship.id+'/'+slot).chargeTypeId=chargeTypeId;
              return result;
            }
            if (action==='setOverload') {
              if (module.burnedOut) return ERR_MODULE_BURNED_OUT;
              return order(ship,action,'overload/'+address,{action,enabled:module.overload},
                path,null,null,null,enabled);
            }
            if (action==='activate' && module.burnedOut) return ERR_MODULE_BURNED_OUT;
            if (action==='setAutoRepeat') {
              const initial={action,enabled:module.autoRepeat};
              return order(ship,action,'repeat/'+address,initial,path,null,null,null,enabled);
            }
            // Run intent, not actual active/cycling, is the state switched by activate/deactivate.
            const initial=module.desiredActive ? {action:'activate',target:module.target}
              : {action:'deactivate',target:null};
            if (action==='deactivate') return order(ship,action,'module/'+address,initial,path);
            const supplied=targetId(target);
            if (target!==null && (typeof supplied!=='string' || !supplied)) return ERR_INVALID_TARGET;
            // Omission preserves the observed target, matching the admitted Host fallback.
            const id=supplied || module.target || null;
            // Invalid local targets must not replace an already successful run declaration.
            if (id && objects[id]?.kind!=='ship') return ERR_INVALID_TARGET;
            if (id && !ship.locks.includes(id)) return ERR_INVALID_TARGET;
            return id ? targetOrder(ship,id,action,'module/'+address,initial,path)
              : order(ship,action,'module/'+address,initial,path);
          };
        """;
}
