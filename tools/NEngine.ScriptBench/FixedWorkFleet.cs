using NEngine.Data;
using NEngine.Host.CombatReplay;

// Same combat input and owner/isolate count as the saturating gate; only the player workload changes.
internal static class FixedWorkFleet
{
    internal static readonly string[] Workloads = ["no-commands", "fixed-queries-commands", "piloting"];

    internal static ScenarioInput Input(StaticData data, string workload)
    {
        var fleet = ScenarioTickFleet.Input(data, false);
        var source = Source(workload);
        return fleet with { Scripts = fleet.Teams.ToDictionary(t => t.Id,
            _ => (IReadOnlyDictionary<string, string>)new Dictionary<string, string> { ["main.js"] = source }) };
    }

    internal static string Source(string workload) => workload switch
    {
        "no-commands" => "module.exports.loop=()=>{};",
        "fixed-queries-commands" => """
            module.exports.loop=()=>{
              const ships=Object.values(Game.ships);
              if(ships.length!==10)throw Error('owned count');
              let checksum=0;
              for(const ship of ships){
                const same=Game.getObjectById(ship.id);
                if(same!==ship)throw Error('lookup identity');
                checksum+=ship.system.find(FIND_SHIPS).length;
                if(ship.stop()!==OK)throw Error('stop result');
              }
              Memory.result={tick:Game.time,checksum,queries:20,commands:10};
            };
            """,
        "piloting" => """
            module.exports.loop=()=>{
              let checksum=0,commands=0;
              for(const ship of Object.values(Game.ships)){
                const nearby=ship.pos.findInRange(FIND_HOSTILE_SHIPS,50000);
                const target=nearby.sort((a,b)=>ship.pos.getRangeTo(a)-ship.pos.getRangeTo(b)
                  || (a.id<b.id?-1:a.id>b.id?1:0))[0];
                if(!target)throw Error('missing opponent');
                checksum+=ship.pos.getRangeTo(target);
                if(ship.lockTarget(target)!==OK)throw Error('lock result');
                if(ship.orbit(target,15000)!==OK)throw Error('orbit result');
                for(const module of Object.values(ship.modules)){
                  if(module.slot[0]==='H'){
                    if(ship.activate(module.slot,target)!==OK)throw Error('activate result');
                    commands++;
                  }
                }
                commands+=2;
              }
              Memory.result={tick:Game.time,checksum,commands};
            };
            """,
        _ => throw new ArgumentException("Unknown fixed workload: " + workload),
    };
}
