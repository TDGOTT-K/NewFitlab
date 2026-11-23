/** Admitted script surface; unavailable #535 mechanisms are not implied. Use lib: ["ES2022"]. */
export {};

declare global {
  const OK: 0;
  const ERR_NOT_OWNER: -1;
  const ERR_BUSY: -4;
  const ERR_NOT_FOUND: -5;
  const ERR_NOT_ENOUGH_RESOURCES: -6;
  const ERR_INVALID_TARGET: -7;
  const ERR_FULL: -8;
  const ERR_NOT_IN_RANGE: -9;
  const ERR_INVALID_ARGS: -10;
  const ERR_UNSUPPORTED: -100;
  const ERR_TARGET_NOT_LOCKED: -102;
  const ERR_MODULE_OFFLINE: -103;
  const ERR_MODULE_BURNED_OUT: -104;
  const FIND_SHIPS: 1;
  const FIND_MY_SHIPS: 2;
  const FIND_HOSTILE_SHIPS: 3;
  const FIND_STRUCTURES: 4;

  const Game: Game;
  let Memory: Memory;
  const RawMemory: RawMemory;
  const console: Console;
  const performance: undefined;

  interface Memory {
    ships?: Record<string, Record<string, unknown>>;
    [key: string]: unknown;
  }

  interface RawMemory {
    get(): string;
    set(value: string): void;
  }

  interface Console {
    log(...args: unknown[]): void;
    warn(...args: unknown[]): void;
    error(...args: unknown[]): void;
  }

  interface Cpu {
    readonly limit: number;
    readonly tickLimit: number;
    readonly bucket: number;
    getUsed(): number;
  }

  interface Game {
    readonly time: number;
    readonly ships: Record<string, Ship>;
    readonly structures: Record<string, Station>;
    readonly systems: Record<string, System>;
    readonly events: readonly ScriptEvent[];
    readonly cpu: Cpu;
    getObjectById(id: string): Ship | Station | null;
    directionalContacts(observerId: string, direction: Vector3, rangeMetres: number, coneDegrees: number): string[] | typeof ERR_INVALID_ARGS | typeof ERR_INVALID_TARGET;
  }

  interface ScriptEvent {
    readonly timeUs: number;
    readonly kind: string;
    readonly sourceId: string | null;
    readonly targetId: string | null;
    readonly code?: number;
    readonly module?: string;
    readonly memberId?: string;
    readonly reason?: string;
  }

  interface System {
    readonly id: string;
    find(type: typeof FIND_STRUCTURES): Station[];
    find(type?: ShipFindType): Ship[];
    find(type: FindType): (Ship | Station)[];
    overview(type: typeof FIND_STRUCTURES): Station[];
    overview(type?: ShipFindType): Ship[];
    overview(type: FindType): (Ship | Station)[];
  }

  type ShipFindType = typeof FIND_SHIPS | typeof FIND_MY_SHIPS | typeof FIND_HOSTILE_SHIPS;
  type FindType = ShipFindType | typeof FIND_STRUCTURES;

  interface Station {
    readonly id: string;
    readonly name: string;
    readonly kind: "station";
    readonly state: string;
    readonly my: boolean;
    readonly system: System;
  }

  interface RoomPosition {
    readonly x: number;
    readonly y: number;
    readonly z: number;
    getRangeTo(target: Vector3 | Ship): number;
    findInRange(type: FindType, range: number): Ship[];
  }

  interface RelativeObservation {
    readonly distance: number;
    readonly transversal: number | null;
    readonly angular: number | null;
    readonly availability: RelativeAvailability | null;
  }

  interface RelativeAvailability {
    readonly transversal: string;
    readonly angular: string;
  }

  interface Vector3 {
    readonly x: number;
    readonly y: number;
    readonly z: number;
  }

  interface Maneuver {
    readonly action: string;
    readonly target: string | null;
    readonly range: number | null;
  }

  interface Ship {
    readonly id: string;
    readonly name: string;
    readonly owner: string;
    readonly typeId: number;
    readonly kind: string;
    readonly index: number;
    readonly state: string;
    readonly my: boolean;
    readonly system: System;
    readonly pos: RoomPosition;
    readonly vel: Vector3;
    readonly relative: Record<string, RelativeObservation>;
    readonly hp: readonly number[] | null;
    readonly hpPercent: readonly (number | null)[] | null;
    readonly cap: number | null;
    readonly signatureRadius: number | null;
    readonly attributes: Record<string, number | null> | null;
    readonly maneuver: Maneuver | null;
    readonly locks: readonly string[] | null;
    readonly locking: readonly PendingLock[] | null;
    readonly maxLockedTargets: number | null;
    readonly lockSlotsUsed: number | null;
    readonly modules: Record<string, Module> | null;
    readonly heat: RackHeat | null;
    readonly weaponGroups: null;
    readonly drones: readonly string[];
    readonly droneGroups: Record<string, DroneGroup> | null;
    readonly availability: Record<string, string>;
    memory: Record<string, unknown>;
    lockTarget(target: Ship | string): 0 | -1 | -4 | -7 | -8 | -100;
    unlockTarget(target: Ship | string): 0 | -1 | -4 | -7 | -100;
    approach(target: Ship | string): 0 | -1 | -4 | -7 | -100;
    stop(): 0 | -1 | -4 | -100;
    orbit(target: Ship | string, range: number): 0 | -1 | -4 | -7 | -10 | -100;
    keepAtRange(target: Ship | string, range: number): 0 | -1 | -4 | -7 | -10 | -100;
    keepRange(target: Ship | string, range: number): 0 | -1 | -4 | -7 | -10 | -100;
    alignTo(target: Ship | string): 0 | -1 | -4 | -7 | -100;
    warpTo(target: Ship | string, distance?: number): 0 | -1 | -4 | -7 | -10 | -100;
    warp(target?: Ship | string): -100;
    activate(address: string, target?: Ship | string): 0 | -1 | -4 | -7 | -10 | -100 | -104;
    deactivate(address: string): 0 | -1 | -4 | -10 | -100;
    setAutoRepeat(address: string, enabled: boolean): 0 | -1 | -4 | -10 | -100;
    setOverload(address: string, enabled: boolean): 0 | -1 | -4 | -10 | -100 | -104;
    reload(address: string, chargeType: number): 0 | -1 | -4 | -10 | -100;
    dock(target: Station | string): 0 | -1 | -4 | -7 | -100;
    undock(): 0 | -1 | -4 | -100;
    resupply(quantity: number): 0 | -1 | -4 | -10 | -100;
  }

  interface PendingLock {
    readonly targetId: string;
    readonly startUs: number;
    readonly completeUs: number;
  }

  interface DroneMember {
    readonly id: string;
    readonly status: string;
    readonly target: string | null;
    readonly availability: Record<string, string>;
  }

  interface DroneGroup {
    readonly path: string;
    readonly status: string;
    readonly order: string | null;
    readonly target: string | null;
    readonly availability: Record<string, string>;
    readonly members: readonly DroneMember[];
    readonly occupiedActive: number;
    readonly occupiedBandwidth: number;
    readonly activeLimit: number;
    readonly bandwidthLimit: number;
    readonly controlRange: number;
    readonly memberBandwidth: number;
    launch(): 0 | -1 | -4 | -6 | -8 | -100;
    engage(target: Ship | string): 0 | -1 | -4 | -7 | -9 | -100 | -102;
    returnToBay(): 0 | -1 | -4 | -100;
    returnAndOrbit(): 0 | -1 | -4 | -9 | -100;
  }

  interface RackHeat {
    readonly high: number | null;
    readonly mid: number | null;
    readonly low: number | null;
  }

  interface Reload {
    readonly startUs: number;
    readonly endUs: number;
    readonly chargeTypeId: number;
  }

  interface Module {
    readonly slot: string;
    readonly typeId: number;
    readonly state: string;
    readonly active: boolean;
    readonly desiredActive: boolean;
    readonly autoRepeat: boolean;
    readonly cycling: boolean;
    readonly deactivating: boolean;
    readonly target: string | null;
    readonly overload: boolean | null;
    readonly overloadApplied: boolean | null;
    readonly burnedOut: boolean | null;
    readonly hitpoints: number | null;
    readonly capacity: number | null;
    readonly canOverload: boolean;
    readonly canReload: boolean;
    readonly charge: number | null;
    readonly charges: number | null;
    readonly cycleStartUs: number | null;
    readonly cycleUs: number | null;
    readonly heat: number | null;
    readonly damaged: number | null;
    readonly blocked: string | null;
    readonly reload: Reload | null;
  }
}
