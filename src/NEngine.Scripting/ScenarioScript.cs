namespace NEngine.Scripting;

/// <summary>One owner's persistent isolate; Host supplies only serialized observations and records results.</summary>
internal sealed class ScenarioScript : IDisposable
{
    private readonly ScriptOwner runtime;
    internal double Bucket { get; private set; }
    internal string Memory { get; private set; } = "{}";
    internal ScenarioScript(string bundleJson, uint seed, double speed)
    {
        runtime = new("", new(Speed: speed), "__scenario.run()", "__scenario.finish()");
        runtime.Prepare(Bootstrap);
        runtime.Prepare($"__scenario.install({bundleJson}, {seed});");
    }

    internal ScriptTick Tick(string observationJson)
    {
        var quota = Math.Min(100, 20 + Bucket);
        var prepare = FormattableString.Invariant(
            $"__scenario.begin({observationJson}, {Quote(Memory)}, {quota}, {Bucket});");
        var result = runtime.Tick(quota, prepare);
        Bucket = Math.Clamp(Bucket + 20 - result.UsedMs, 0, 10000);
        return result;
    }

    internal void Commit(string memory) => Memory = memory;
    public void Dispose() => runtime.Dispose();

    // RawMemory is a string, not JSON; escape it without parsing or exposing a host object to player code.
    private static string Quote(string value)
    {
        var result = new System.Text.StringBuilder("\"");
        foreach (var c in value)
            if (c is '"' or '\\') result.Append('\\').Append(c);
            else if (c < 32) result.Append("\\u").Append(((int)c).ToString("x4"));
            else result.Append(c);
        return result.Append('"').ToString();
    }

    private const string Bootstrap = """
        (() => {
          const clock = getUsed, stringify = JSON.stringify, parse = JSON.parse, NativeDate = Date;
          let bundle, random, cache = Object.create(null), raw, parsed, touched, explicit, intents, logs, fault;
          let observation, objects, own, quota, bucket, calls, byId;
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
          Object.assign(globalThis, {OK:0, ERR_NOT_OWNER:-1, ERR_BUSY:-4, ERR_NOT_FOUND:-5,
            ERR_NAME_EXISTS:-3, ERR_NOT_ENOUGH_RESOURCES:-6, ERR_INVALID_TARGET:-7, ERR_FULL:-8,
            ERR_NOT_IN_RANGE:-9, ERR_INVALID_ARGS:-10, ERR_TIRED:-11,
            ERR_UNSUPPORTED:-100, FIND_SHIPS:1, FIND_MY_SHIPS:2, FIND_HOSTILE_SHIPS:3});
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
            if (cache[path]) return cache[path].exports;
            const module={exports:{},loading:true}; cache[path]=module;
            new Function('module','exports','require',bundle[path])(module,module.exports,n => resolve(n,path));
            module.loading=false;
            return module.exports;
          };
          const targetId = target => typeof target === 'string' ? target : target && target.id;
          const order = (ship, action, slot, initial, module=null, target=null, chargeType=undefined) => {
            if (!ship.my) return ERR_NOT_OWNER;
            if (ship.state !== 'alive') return ERR_BUSY;
            intents.set(ship.id+'/'+slot,{ship:ship.id,action,module,target,chargeType,initial,index:ship.index,
              call:calls++});
            return OK;
          };
          const targetOrder = (ship, target, action, slot, initial, module=null) => {
            if (!ship.my) return ERR_NOT_OWNER;
            const id=targetId(target);
            if (!objects[id] || id===ship.id || objects[id].state!=='alive') return ERR_INVALID_TARGET;
            return order(ship,action,slot,initial,module,id);
          };
          const objectMemory = (object, collection, key) => Object.defineProperty(object,'memory',{
            get:() => {const m=memory(); m[collection] ||= {}; return m[collection][key] ||= {};},
            set:v => {const m=memory(); m[collection] ||= {}; m[collection][key]=v;}
          });
          const reload = (ship, m, chargeType) => {
            if (!ship.my) return ERR_NOT_OWNER;
            if (!Number.isInteger(chargeType) || chargeType<=0 || chargeType>2147483647) return ERR_INVALID_ARGS;
            if (!m.canReload || chargeType!==m.charge) return ERR_UNSUPPORTED;
            const unchanged=m.reloadState?.chargeTypeId===chargeType || m.charges===m.capacity;
            if (!unchanged && m.readyAtUs>observation.time*1000000) return ERR_BUSY;
            if (!unchanged && m.reserve===0) return ERR_NOT_ENOUGH_RESOURCES;
            return order(ship,'reload','ammo/'+m.path,
              unchanged ? {action:'reload',target:null,chargeType} : null,m.path,null,chargeType);
          };
          const makeGame = () => {
            objects=Object.create(null); own=Object.create(null); byId=Object.create(null);
            const system={id:'0',find:type => Object.values(objects).filter(s => s.state==='alive' &&
              (type===FIND_SHIPS || type===FIND_MY_SHIPS && s.my || type===FIND_HOSTILE_SHIPS && !s.my))};
            for (const data of observation.ships) {
              const ship={...data,my:data.owner===observation.owner,system};
              ship.velocity=ship.vel;
              ship.capacitor=ship.cap;
              [ship.shield,ship.armor,ship.hull]=ship.hp;
              ship.signatureRadius=ship.attributes.signatureRadius;
              ship.lockRange=ship.attributes.lockRange;
              ship.maxSpeed=ship.attributes.maxSpeed;
              ship.scanResolution=ship.attributes.scanResolution;
              ship.pos={...data.pos,getRangeTo:target => {
                const p=target.pos || target;
                return Math.hypot(p.x-ship.pos.x,p.y-ship.pos.y,p.z-ship.pos.z);
              },findInRange:(type,range) => system.find(type).filter(s => ship.pos.getRangeTo(s)<=range)};
              ship.lockTarget=t => targetOrder(ship,t,'lock','lock/'+targetId(t),
                ship.locks.includes(targetId(t)) || ship.locking.includes(targetId(t))
                  ? {action:'lock',target:targetId(t)} : null);
              ship.unlockTarget=t => targetOrder(ship,t,'unlock','lock/'+targetId(t),
              ship.locks.includes(targetId(t)) || ship.locking.includes(targetId(t))
                ? null : {action:'unlock',target:targetId(t)});
              ship.approach=t => targetOrder(ship,t,'approach','maneuver',ship.maneuver);
              ship.stop=() => order(ship,'stop','maneuver',ship.maneuver);
              ship.orbit=ship.keepRange=ship.warp=ship.dock=ship.undock=() => ERR_UNSUPPORTED;
              objectMemory(ship,'ships',ship.name);
              ship.modules=data.modules.map(m => objectMemory({...m,
                setOverload:() => ERR_UNSUPPORTED, reload:type => reload(ship,m,type),
                activate:t => {
                  if (!ship.my) return ERR_NOT_OWNER;
                  const id=targetId(t) || null;
                  if (id && !ship.locks.includes(id)) return ERR_INVALID_TARGET;
                  return id ? targetOrder(ship,t,'activate','module/'+m.path,
                    m.active ? {action:'activate',target:m.target} : null,m.path)
                    : order(ship,'activate','module/'+m.path,m.active ? {action:'activate',target:null}
                      : null,m.path);
                },
                deactivate:() => order(ship,'deactivate','module/'+m.path,
                  m.active ? null : {action:'deactivate',target:null},m.path)
              },'modules',m.id));
              ship.drones=data.drones.map(d => objectMemory({...d,
                launch:() => ERR_UNSUPPORTED, attack:() => ERR_UNSUPPORTED,
                recall:() => order(ship,'deactivate','drone/'+d.path,
                  d.deployed===0 ? {action:'deactivate',target:null} : null,d.path)
              },'drones',d.id));
              objects[ship.id]=ship; byId[ship.id]=ship;
              for (const m of ship.modules) byId[m.id]=m;
              for (const d of ship.drones) {byId[d.id]=d; for (const member of d.members) byId[member.id]=member;}
              if (ship.my && ship.state==='alive') own[ship.name]=ship;
            }
            // Freeze snapshots without traversing the ship/system cycle or evaluating Memory getters.
            for (const ship of Object.values(objects)) {
              freeze(ship.pos); freeze(ship.modules); freeze(ship.locks); freeze(ship.locking); freeze(ship.maneuver);
              freeze(ship.drones); freeze(ship.vel); freeze(ship.hp); freeze(ship.heading); freeze(ship.attributes);
              freeze(ship.effects); freeze(ship.heat); freeze(ship.lockDetails);
              Object.freeze(ship);
            }
            Object.freeze(system); Object.freeze(objects); Object.freeze(own); Object.freeze(byId);
            globalThis.Game=Object.freeze({time:observation.time,ships:own,structures:Object.freeze({}),
              systems:Object.freeze({'0':system}),getObjectById:id => byId[id] || null,
              cpu:Object.freeze({limit:20,tickLimit:quota,bucket,getUsed:clock})});
          };
          Object.defineProperty(globalThis,'__scenario',{value:Object.freeze({
            install:(sources,seed) => {bundle=freeze(sources); random=seed || 1;},
            begin:(snapshot,memoryString,tickLimit,cpuBucket) => {
              observation=snapshot; raw=memoryString; quota=tickLimit; bucket=cpuBucket;
              for (const name of Object.keys(cache)) if (cache[name].loading) delete cache[name];
              touched=false; explicit=false; parsed=undefined; intents=new Map(); logs=[]; fault=null; calls=0;
              makeGame();
            },
            run:() => {try {
              const main=resolve('main');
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
                i.initial.action!==i.action || i.initial.target!==i.target || i.initial.chargeType!==i.chargeType)
                .sort((a,b) => a.index-b.index || a.call-b.call)
                .map(({ship,action,module,target,chargeType}) => ({ship,action,module,target,chargeType}));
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
        })();
        """;
}
