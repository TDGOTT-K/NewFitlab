/// <reference path="../../../docs/script-api/nengine.d.ts" />

const own = Game.ships.Alpha;
const system = own.system;
const defaults: Ship[] = system.find();
const all: Ship[] = system.find(FIND_SHIPS);
const mine: Ship[] = system.find(FIND_MY_SHIPS);
own.approach(system.find(FIND_HOSTILE_SHIPS)[0]);
const stations: Station[] = system.find(FIND_STRUCTURES);
const overview: Ship[] = system.overview(FIND_HOSTILE_SHIPS);
const structureOverview: Station[] = system.overview(FIND_STRUCTURES);
const defaultOverview: Ship[] = system.overview();
const allOverview: Ship[] = system.overview(FIND_SHIPS);
const myOverview: Ship[] = system.overview(FIND_MY_SHIPS);
const findType: FindType = Game.time % 2 ? FIND_SHIPS : FIND_STRUCTURES;
const mixed: (Ship | Station)[] = system.find(findType);
own.dock(stations[0]);
own.resupply(100);
const lookup = Game.getObjectById('target');
if (lookup?.kind === 'ship' && lookup.state === 'alive') own.approach(lookup);
// @ts-expect-error A station is not a ship or a position.
own.pos.getRangeTo(stations[0]);
// @ts-expect-error The raw reload observation is replaced by a method.
const reload: null = own.modules![0].reload;
