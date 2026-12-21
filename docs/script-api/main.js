// main.js -- 已接通的槽位 API；其余 #535 能力仍按机制逐项接入。
module.exports.loop = () => {
  Memory.ticks = (Memory.ticks ?? 0) + 1;
  for (const ship of Object.values(Game.ships)) {
    const target = ship.system.find(FIND_HOSTILE_SHIPS)
      .sort((a, b) => ship.pos.getRangeTo(a) - ship.pos.getRangeTo(b))[0];
    if (!target) continue;
    ship.memory.target = target.id;
    ship.lockTarget(target);
    ship.approach(target);
    // 首次调用可能尚未锁定；后续 tick 锁定完成后才接受激活。
    for (const slot of Object.keys(ship.modules ?? {})) ship.activate(slot, target);
  }
};
