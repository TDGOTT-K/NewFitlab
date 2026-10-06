# Ordinary warp core stabilizer

Frozen d45 Dogma/EveFitting's category7/effect8121 branch validates before the ordinary state gate.
EveWarpStabilizer.Validate requires default effect, group315, actual required3455, no overheat,
warpCoreStabilizerActive/category1/duration73/discharge6, seven false flags, absent range/falloff,
and one complete five-field shipID/ItemModifier signature105→104/op2. Wrong metadata returns
EVE_STABILIZER_METADATA with `Exact conventional self stabilizer metadata required.`

Source gates run in original order6(unit114),73(unit101),669(unit101),105(no unit). Missing source,
definition, wrong unit or nonfinite value returns EVE_STABILIZER_ATTRIBUTE with
`Explicit source attribute and unit required.` Cost is nonnegative; duration/delay must be positive,
otherwise the same code has `Positive duration/delay and nonnegative cost required.` Strength must
be an integer in[-1000000000,0), otherwise STABILIZER_STRENGTH with
`Negative integral self stabilization required.` These are raw source checks, not fitted arithmetic.

Validated inactive sources produce InactiveState without an expansion. Validated active sources bind
one trusted edge `<module>.8121`: module105→ship104/op2/nonpenalty/default/nullFormula. Expansion
ResolvedTargets and coverage AppliedStatic/TargetCount1 retain the original InstancePlan, data/input
identity and effect source. Classify validates once; application consumes its result and preserves
ordered failures, existing state/skill/installation priority and failure without a Plan.

Natural unmodified10998/11640 have successful frozen WarpStabilizerTests public Analyze cases.
Their existing declarative penalties and graph arithmetic remain separate. Frozen Analyze also runs
a later projection; its failures may differ from the pre-state coverage failure (e.g. default-strength
evaluation after missing105). This adapter represents the original coverage/source branch, not that
entire projection or capacitor planning. Independent native differential tests are pending.

No timing, repeat payment, warp entry, immunity/tackle simulation, battle lifecycle, new input or public
API is added. Existing charge capability and unsupported families retain their boundaries.
