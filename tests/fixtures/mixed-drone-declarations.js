module.exports.loop = () => {
  const s = Game.ships.A, g = s.droneGroups['drone:1'], t = Game.time;
  const check = (condition, message) => { if (!condition) throw Error(message); };
  Memory.checks = 'ok';
  for (const e of Game.events) {
    if (!e.memberId) continue;
    if (e.reason === 'DRONE_ACTIVE_LIMIT') Memory.partialLaunch = true;
    if (e.reason === 'DRONE_NOT_DEPLOYED') Memory.partialOrder = true;
    if (e.reason === 'DRONE_OWNER_LOCK_REQUIRED') Memory.lateOwner = true;
  }
  if (t === 1) {
    check(s.droneGroups['drone:0'].launch() === OK, 'first launch');
    check(g.launch() === OK, 'second launch is admitted without speculative reservation');
  }
  ORDERS;
  if (t >= 3 && t < 18) {
    check(g.members[0].status === 'deployed' && g.members[1].status === 'inBay', 'mixed roster');
    check(g.status === 'mixed' && g.order === null && g.target === null, 'no fabricated group success');
    check(g.occupiedActive === 1 && g.occupiedBandwidth === 5, 'member resources');
    check(Memory.partialLaunch && Memory.partialOrder, 'partial member outcomes retained');
    check(s.droneGroups['drone:0'].members.every(m => m.target === null), 'unrelated group unchanged');
  }
};
