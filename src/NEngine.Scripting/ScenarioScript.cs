namespace NEngine.Scripting;

/// <summary>One owner's persistent isolate; Host supplies only serialized observations and records results.</summary>
internal sealed partial class ScenarioScript : IDisposable
{
    private readonly ScriptOwner runtime;
    internal double Bucket { get; private set; }
    internal string Memory { get; private set; } = "{}";
    internal ScenarioScript(string bundleJson, uint seed, double speed)
    {
        runtime = new("", new(Speed: speed), "__scenario.run()", "__scenario.finish()");
        runtime.PrepareEntry(Bootstrap, "__contactCone", ContactCone.Includes);
        runtime.Prepare("(json, seed) => __scenario.install(JSON.parse(json), seed)", bundleJson, seed);
    }

    internal ScriptTick Tick(string observationJson, bool captureDiagnostics = false)
    {
        var quota = Math.Min(100, 20 + Bucket);
        var prepareCpuBefore = captureDiagnostics ? ScriptThreadCpu.Capture() : null;
        var prepareAllocatedBefore = captureDiagnostics ? GC.GetAllocatedBytesForCurrentThread() : 0;
        var quoteEntered = captureDiagnostics ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        var quoteReturned = captureDiagnostics ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        var formatEntered = captureDiagnostics ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        object[] arguments = [observationJson, Memory, quota, Bucket];
        var formatReturned = captureDiagnostics ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        var prepareAllocated = captureDiagnostics
            ? GC.GetAllocatedBytesForCurrentThread() - prepareAllocatedBefore : 0;
        var prepareCpuAfter = captureDiagnostics ? ScriptThreadCpu.Capture() : null;
        var thread = captureDiagnostics ? Environment.CurrentManagedThreadId : 0;
        var executionCpuBefore = captureDiagnostics ? ScriptThreadCpu.Capture() : null;
        var executionAllocatedBefore = captureDiagnostics ? GC.GetAllocatedBytesForCurrentThread() : 0;
        var entered = captureDiagnostics ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        var result = runtime.Tick(quota, arguments, captureDiagnostics);
        var returned = captureDiagnostics ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        var executionAllocated = captureDiagnostics
            ? GC.GetAllocatedBytesForCurrentThread() - executionAllocatedBefore : 0;
        var executionCpuAfter = captureDiagnostics ? ScriptThreadCpu.Capture() : null;
        Bucket = Math.Clamp(Bucket + 20 - result.UsedMs, 0, 10000);
        return captureDiagnostics ? result with
        {
            RuntimeCall = new(entered, returned, thread)
            {
                Prepare = new(quoteEntered, quoteReturned, formatEntered, formatReturned,
                    Memory.Length, observationJson.Length, 0, 0)
                {
                    Counters = new(prepareAllocated, prepareCpuBefore, prepareCpuAfter)
                },
                Counters = new(executionAllocated, executionCpuBefore, executionCpuAfter)
            }
        } : result;
    }

    internal void Commit(string memory) => Memory = memory;
    public void Dispose() => runtime.Dispose();

    private const string Bootstrap = """
        (() => {
          const clock = getUsed, stringify = JSON.stringify, parse = JSON.parse, NativeDate = Date;
          const evaluate = eval, includes = Function.call.bind(String.prototype.includes);
          let bundle, random, cache = Object.create(null), raw, parsed, touched, explicit, intents, logs, fault;
          let observation, objects, own, quota, bucket, calls;
          const freeze = value => {
            if (value && typeof value === 'object') {
              for (const key of Object.keys(value)) freeze(value[key]);
              Object.freeze(value);
            }
            return value;
          };
          const log = (...args) => logs.push(args.map(String).join(' '));
          const memory = () => { if (!touched) { parsed = parse(raw); touched = true; } return parsed; };
          Object.defineProperty(globalThis, 'Memory', {get:memory, set:v => {parsed=v; touched=true;}});
          globalThis.RawMemory = Object.freeze({get:() => raw, set:s => {
            if (typeof s !== 'string') throw new TypeError('RawMemory.set requires a string');
            raw = s; explicit = true;
          }});
          globalThis.console = Object.freeze({log, warn:log, error:log});
          Object.assign(globalThis, {OK:0, ERR_NOT_OWNER:-1, ERR_BUSY:-4, ERR_NOT_FOUND:-5, ERR_NOT_ENOUGH_RESOURCES:-6,
            ERR_INVALID_TARGET:-7, ERR_FULL:-8, ERR_NOT_IN_RANGE:-9, ERR_INVALID_ARGS:-10,
            ERR_UNSUPPORTED:-100, ERR_TARGET_NOT_LOCKED:-102, ERR_MODULE_OFFLINE:-103, ERR_MODULE_BURNED_OUT:-104,
            FIND_SHIPS:1, FIND_MY_SHIPS:2, FIND_HOSTILE_SHIPS:3,
            FIND_STRUCTURES:4});
          const resolve = (name, parent='') => {
            if (typeof name !== 'string' || name.startsWith('/')) throw new Error('Unknown module');
            let path = name.startsWith('.') ? parent.slice(0,parent.lastIndexOf('/')+1)+name : name;
            const parts=[];
            for (const part of path.split('/')) {
              if (!part || part==='.') continue;
              if (part==='..') { if (!parts.length) throw new Error('Package boundary'); parts.pop(); }
              else parts.push(part);
            }
            path=parts.join('/');
            if (!Object.hasOwn(bundle,path)) path += '.js';
            if (!Object.hasOwn(bundle,path)) throw new Error('Unknown module: '+name);
            return load(path);
          };
          const load = path => {
            if (cache[path]) return cache[path].exports;
            const module={exports:{},loading:true}; cache[path]=module;
            new Function('module','exports','require',bundle[path])(module,module.exports,n => resolve(n,path));
            module.loading=false;
            return module.exports;
          };
          const targetId = target => typeof target === 'string' ? target : target && target.id;
          const order = (ship, action, slot, initial, module=null, target=null, range=null, quantity=null,
            enabled=null) => {
            if (!ship.my) return ERR_NOT_OWNER;
            if (ship.kind!=='ship') return ERR_UNSUPPORTED;
            if (ship.state !== 'alive' && ship.state !== 'docked') return ERR_BUSY;
            if (ship.state === 'docked' && action === 'dock') return ERR_BUSY;
            intents.set(ship.id+'/'+slot,{ship:ship.id,action,module,target,range,quantity,enabled,initial,
              index:ship.index,call:calls++});
            return OK;
          };
          const targetOrder = (ship, target, action, slot, initial, module=null, range=null) => {
            if (!ship.my) return ERR_NOT_OWNER;
            if (ship.kind!=='ship') return ERR_UNSUPPORTED;
            const id=targetId(target);
            if (!objects[id] || id===ship.id || objects[id].state!=='alive') return ERR_INVALID_TARGET;
            if (slot==='maneuver' && (action==='dock' ? objects[id].kind!=='station'
              : objects[id].kind==='station')) return ERR_INVALID_TARGET;
            return order(ship,action,slot,initial,module,id,range);
          };
        """ + Commands + Drones + DirectionalContacts + """
          const makeGame = () => {
            objects=Object.create(null); own=Object.create(null); const structures=Object.create(null);
            const find=(type=FIND_SHIPS) => Object.values(objects).filter(s => s.state==='alive' &&
              (type===FIND_STRUCTURES && s.kind==='station' || s.kind==='ship' &&
              (type===FIND_SHIPS || type===FIND_MY_SHIPS && s.my ||
              type===FIND_HOSTILE_SHIPS && !s.my)));
            const system={id:'0',find,overview:find};
            for (const data of observation.stations || []) {
              const station={...data,my:false,kind:'station',state:'alive',system};
              objects[station.id]=station; structures[station.id]=station;
            }
            for (const data of observation.ships) {
              freeze(data);
              const ship={...data,my:data.owner===observation.owner,system};
              ship.pos={...data.pos,getRangeTo:target => {
                const p=target.pos || target;
                return Math.hypot(p.x-ship.pos.x,p.y-ship.pos.y,p.z-ship.pos.z);
              },findInRange:(type,range) => system.find(type).filter(s => ship.pos.getRangeTo(s)<=range)};
              ship.lockTarget=t => lockOrder(ship,t,true);
              ship.unlockTarget=t => lockOrder(ship,t,false);
              ship.approach=t => targetOrder(ship,t,'approach','maneuver',ship.maneuver);
              ship.stop=() => order(ship,'stop','maneuver',ship.maneuver);
              ship.orbit=(t,range) => {
                if (typeof range!=='number' || !Number.isFinite(range) || range<=0) return ERR_INVALID_ARGS;
                return targetOrder(ship,t,'orbit','maneuver',ship.maneuver,null,range);
              };
              ship.keepAtRange=(t,range) => {
                if (typeof range!=='number' || !Number.isFinite(range) || range<=0) return ERR_INVALID_ARGS;
                return targetOrder(ship,t,'keepAtRange','maneuver',ship.maneuver,null,range);
              };
              ship.keepRange=ship.keepAtRange;
              ship.alignTo=t => targetOrder(ship,t,'alignTo','maneuver',ship.maneuver);
              ship.warp=() => ERR_UNSUPPORTED;
              ship.warpTo=(t,distance=0) => {
                if (typeof distance!=='number' || !Number.isFinite(distance) || distance<0
                  || distance>149597870700000) return ERR_INVALID_ARGS;
                return targetOrder(ship,t,'warpTo','maneuver',ship.maneuver,null,distance);
              };
              ship.activate=(address,t) => moduleOrder(ship,address,'activate',t);
              ship.deactivate=address => moduleOrder(ship,address,'deactivate');
              ship.setAutoRepeat=(address,enabled) => moduleOrder(ship,address,'setAutoRepeat',null,enabled);
              ship.setOverload=(address,enabled) => moduleOrder(ship,address,'setOverload',null,enabled);
              ship.reload=(address,chargeType) => moduleOrder(ship,address,'reload',null,null,chargeType);
              ship.droneGroups=droneGroups(ship,data.droneGroups);
              ship.dock=station => targetOrder(ship,station,'dock','maneuver',ship.maneuver);
              ship.undock=() => order(ship,'undock','station',ship.maneuver);
              ship.resupply=quantity => {
                if (!Number.isInteger(quantity) || quantity<1) return ERR_INVALID_ARGS;
                return order(ship,'resupply','station',ship.maneuver,null,null,null,quantity);
              };
              Object.defineProperty(ship,'memory',{get:() => {
                const m=memory(); m.ships ||= {}; return m.ships[ship.name] ||= {};
              },set:v => {const m=memory(); m.ships ||= {}; m.ships[ship.name]=v;}});
              objects[ship.id]=ship;
              if (ship.my && ship.kind==='ship' && ['alive','docked','warping'].includes(ship.state))
                own[ship.name]=ship;
            }
            // Freeze snapshots without traversing the ship/system cycle or evaluating Memory getters.
            for (const station of Object.values(objects).filter(s => s.kind==='station')) Object.freeze(station);
            for (const ship of Object.values(objects)) {
              freeze(ship.pos); freeze(ship.modules); freeze(ship.locks); freeze(ship.locking); freeze(ship.maneuver);
              Object.freeze(ship);
            }
            Object.freeze(system); Object.freeze(objects); Object.freeze(own);
            globalThis.Game=Object.freeze({time:observation.time,ships:own,structures:Object.freeze(structures),
              systems:Object.freeze({'0':system}),getObjectById:id => objects[id] || null,
              directionalContacts,
              events:freeze(observation.events || []),
              cpu:Object.freeze({limit:20,tickLimit:quota,bucket,getUsed:clock})});
          };
          const begin = (snapshotJson,memoryString,tickLimit,cpuBucket) => {
            // JSON object literals treat __proto__ as a prototype setter, unlike JSON.parse.
            // Keep that pre-existing behavior for this rare input; both paths remain inside the watchdog.
            observation=includes(snapshotJson,'"__proto__":') ? evaluate('('+snapshotJson+')') : parse(snapshotJson);
            raw=memoryString; quota=tickLimit; bucket=cpuBucket;
            for (const name of Object.keys(cache)) if (cache[name].loading) delete cache[name];
            touched=false; explicit=false; parsed=undefined; intents=new Map(); logs=[]; fault=null; calls=0;
            makeGame();
          };
          Object.defineProperty(globalThis,'__scenario',{value:Object.freeze({
            install:(sources,seed) => {bundle=freeze(sources); random=seed || 1;},
            run:() => {try {
              // Admission requires this literal entry; only script imports use name resolution.
              const main=load('main.js');
              if (typeof main.loop!=='function') throw new Error('main must export loop');
              main.loop();
            } catch(e) {
              if (String(e)==='RangeError: Maximum call stack size exceeded') throw e;
              fault=String(e); log(fault);
            }},
            finish:() => {
              let next=raw;
              try {if (!explicit && touched) next=stringify(parsed);
                if (typeof next!=='string') throw new Error('Memory must serialize to a string');
              } catch(e) {
                if (String(e)==='RangeError: Maximum call stack size exceeded') throw e;
                fault=String(e); log(fault); next=null;
              }
              const commands=[...intents.values()].filter(i => !i.initial ||
                i.initial.action!==i.action || (i.initial.target ?? null)!==i.target
                || (i.initial.range ?? null)!==(i.range ?? null)
                || (i.initial.quantity ?? null)!==(i.quantity ?? null)
                || (i.initial.chargeTypeId ?? null)!==(i.chargeTypeId ?? null)
                || (i.initial.enabled ?? null)!==(i.enabled ?? null))
                .sort((a,b) => a.index-b.index || a.call-b.call)
                .map(({ship,action,module,target,range,quantity,enabled,chargeTypeId}) =>
                  ({ship,action,module,target,range,quantity,enabled,
                    ...(chargeTypeId===undefined ? {} : {chargeTypeId})}));
              return stringify({commands,memory:next,logs,fault});
            }
          })});
          Math.random=() => {random=(Math.imul(random,1664525)+1013904223)>>>0; return random/4294967296;};
          globalThis.Date=class extends NativeDate {
            constructor(...args) {super(...(args.length ? args : [observation.time*1000]));}
            static now() {return observation.time*1000;}
          };
          globalThis.performance=undefined; globalThis.Atomics=undefined; globalThis.WebAssembly=undefined;
          delete globalThis.getUsed;
          return begin;
        })();
        """;
}
