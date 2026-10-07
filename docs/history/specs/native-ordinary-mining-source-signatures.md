# Ordinary unloaded mining source signatures

Frozen d45 utility wrapper invokes MiningModules.ValidateEffect and Role for effect67/2726 AFTER the
ordinary state gate. Applicable inactive/nondefault category1/2 activations retain InactiveState without
these checks. Successful source validation is OutsideStaticProjection/null TargetCount/noedges.

The wrapper requires category7/default/ABSENT modifierInfo, including refusal of an empty array:
STATIC_UTILITY_EFFECT, `A default module operation without static modifier metadata is required.`
ValidateEffect reads guid first (effects.Laser for67, effects.CloudMining for2726), then category2,
duration73, range54, discharge6, then ordered isOffensive/isAssistance/isWarpSafe/rangeChance/
electronicChance/propulsionChance/disallowAutoRepeat false flags. Successfully read wrong values refuse
MINING_MODULE_EFFECT, `Pinned native mining laser metadata required.` Missing/malformed reads refuse
STATIC_UTILITY_METADATA, `Incomplete or malformed utility effect metadata.` Earlier mismatch wins over
later malformed fields. Null guid is a successfully read wrong value. No exact name or additional flags
or source-attribute/value/unit checks are invented.

Only after the effect signature does Role inspect direct required skills. First25544+group737/4138 is gas;
otherwise16281 is ice, otherwise3386 is ore; otherwise MINING_MODULE_ROLE,
`A sourced mining, ice or eligible gas harvesting skill is required.` Gas role must correspond exactly
to2726; non-gas must correspond to67, else STATIC_UTILITY_ROLE,
`Mining effect and required skill role differ.` There are no additional ore/ice group restrictions.
Existing state/skill/installation first-error, source identities, ordered coverage and no Plan on failure remain.

Natural483/17482/25266 on original test hulls587/17478/587 with actual prerequisite closure passed fresh
unmodified public Analyze/Compile/ExportGraph/both EvaluateBase. Receipt is own
docs/requests/T900/mining-sources/round2/public.receipt.json. Initial17482/Rifter Compile refusal remains
in the original mining-sources directory; it is not a successful mechanism result or proven resource cause.
Independent native tests remain required. Runtime Sample, yield/residue/critical checks, mining crystals,
new charge admission, extraction/collection/storage, target, receiver, Models/factory, input/API are excluded.
