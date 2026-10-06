# Ordinary warp disruption source validation

Frozen d45 EveWarpDisruption.Validate binds39/5934 category7/group52 conventional tackle sources.
Validation runs once before inactive handling. Success is OutsideStaticProjection/null TargetCount,
with no target edge, EffectStopper execution or expansion. Existing skill/heat/resource behavior remains.

Before metadata, effect39 with no required skills reads explicit105/null-unit and allows a civilian source
only when strength is zero. An invalid105 refuses before metadata in this branch; other sources require
direct3435. Metadata requires default, exact warpDisrupt/warpScrambleBlockMWDWithNPCEffect name,
category2/duration73/discharge6/range54/distribution1. rangeChance/electronicChance/propulsionChance/
disallowAutoRepeat/isAssistance/isWarpSafe are false and isOffensive true; falloff/resistance/fittingUsage
attribute references are absent. Full ordered modifierInfo is mandatory, rejecting extra fields/rules:
39 has targetID ItemModifier105->104/op2;5934 additionally has targetID LocationRequiredSkillModifier
1350->1349/op2/skill3454, targetID ItemModifier1470->1470/op7, target EffectStopper6441 then6442.
These are metadata checks only. Failure is EVE_WARP_METADATA:
`Warp disruption activation or complete target modifier set differs from admitted metadata.`

5934 next checks existing admitted6441/6442 references.6441 requires fighterAbilityMicroWarpDrive,
category1/duration2157/absent range;6442 fighterAbilityMicroJumpDrive/category1/duration2155/range2154.
Core metadata admission already requires modifier.effectID records; no new input or loader is introduced.
Refusal is EVE_WARP_STOP_EFFECT: `Referenced fighter propulsion effect identity or timing metadata differs.`

Explicit definitions/units/raw finite/nondefault values are checked6/unit114,73/unit101,54/unit1,105/null
in order. Negative values or zero duration/scrambler105 yield EVE_WARP_VALUE:
`Positive duration/scrambler strength and nonnegative disruptor strength/cost/range required.`
105 must then be integral in[0,1e9] for39 or[1,1e9] for5934. Scrambler1350/null-unit follows with[1,1e9],
then1470/unit104 must equal1. Integral refusal is EVE_WARP_STRENGTH:
`Explicit bounded integral strength required; only disruptor source strength may be zero.` Wrong1470 is
EVE_WARP_VALUE: `Only the pinned target velocity reset to one is admitted.` Missing/invalid explicit value
or unit is EVE_WARP_ATTRIBUTE: `Explicit source attribute with admitted unit required: <module>/<attribute>`.

Application preserves exact source identities, ordered coverage, existing state/skill/installation first-error
priority and no Plan on failure. Generic declaration behavior, Models/factories and public APIs remain unchanged.
Natural3242/3244/447/448 on original Rifter with real prerequisites passed fresh frozen public Analyze/
Compile/ExportGraph/both EvaluateBase:848 bit-equal roots, no errors/warnings or39/5934 edges. Core6ffe/
PDB e153/existing official3503375 fullstore are unchanged. Receipt is
docs/requests/T191/production/public.receipt.json; independent native tests remain required.
No fitted warp DTO, target application, receiver, warp movement, paid activation, lifecycle, timing or battle.
