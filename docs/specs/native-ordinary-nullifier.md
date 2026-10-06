# Ordinary nullifier static fitting

The conventional effect8117 branch follows frozen d45e7547 EveNullifier.Validate and
EveFitting dispatch. It validates before inactive handling: default effect, category7,
group4117, direct3455, cold state, exact activation metadata and complete single modifier.
Name is interdictionNullifierBonus, category1, duration3115, discharge6, isWarpSafe=true;
the six remaining flags are false and range/falloff are absent.

Definitions/units and finite values are checked in order6/114,3115/101,669/101,3120/null.
Cost is nonnegative, duration/delay positive, immunity exactly1. No Project-only origin,
upper bound, timing or cooldown restriction is added. Failures are NULLIFIER_METADATA or
NULLIFIER_ATTRIBUTE. Fitting restrictions are read in admitted module attribute order:
canFitShipGroup* uses unit115 and canFitShipType* unit116, each positive integral int32.
Malformed restrictions precede the final hull-match check; both use NULLIFIER_HULL.

After validation, inactive emits no edge. Active uses an internal trusted factory producing
exactly module.id.8117,3120 to ship1538,operation-1,nonpenalty,default group,null formula.
The factory retains original InstancePlan, input/data/source identities. Application retains
ordered coverage and first-error priority and publishes no plan on failure. Public generic
declaration behavior is unchanged; unrelated declarations and resource edges are retained.

Natural58919/58972 on hull652, with real prerequisite closure, passed frozen public Analyze,
Compile, ExportGraph and both EvaluateBase paths in active/inactive states. Runtime immunity,
bubble behavior, activation costs, transit, cooldown and battle remain outside this adapter.
