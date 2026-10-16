// main.js -- 当前兼容 API；#535 接通 HUD API 后按 Ship.md 迁移。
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
    for (const module of ship.modules ?? []) module.activate(target);
  }
};
