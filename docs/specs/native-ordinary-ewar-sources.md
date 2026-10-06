# Ordinary web, painter and grappler source validation

Frozen d45 EveEwar.Validate binds effect6426/group65 webifier/direct required skill3435,
effect6425/group379 target painter/direct19921 and effect6426/group1672 grappler/direct3453.
Ordinary category7 dispatch validates once before inactive handling. Successful coverage remains
OutsideStaticProjection with null TargetCount and no EWAR expansion/edges. No target is selected.
Existing skill/heat/resource modifiers and installation restrictions remain unchanged.

Metadata requires the default effect, exact group/category7/direct skill, exact name remoteWebifierFalloff
or remoteTargetPaintFalloff, category2/duration73/discharge6/range54/falloff2044/distribution1.
rangeChance/electronicChance/propulsionChance/isAssistance are explicitly false and isOffensive is true.
modifierInfo is absent or an empty array; resistanceAttributeID and fittingUsageChanceAttributeID are absent.
There is no invented guid/isWarpSafe/disallowAutoRepeat/overheat gate or prerequisite ancestor search.
Refusal is EVE_EWAR_METADATA: `Targeted effect metadata differs from the current verified source binding.`

Six explicit source checks run in order: strength20(web/grappler) or554(painter)/unit124,6/unit114,
73/unit101,54/unit1,2044/unit1,2138/unit119. Raw value presence/finite/bound checks precede definition/unit.
Strength need only be finite at this source-validation layer; no later Project percentage bound is imported.
Duration and resistance-reference are positive; cost/range/falloff are nonnegative. No default is admitted.
Missing/invalid value or unit gives EVE_EWAR_ATTRIBUTE: `Explicit <module>/<attribute> with unit <unit> required.`
Then2138 must name2115(web/grappler) or2114(painter), with that resistance definition/unit108; refusal is
EVE_EWAR_RESISTANCE: `Module must name the verified target resistance attribute via remoteResistanceID.`

Application preserves ordered coverage, exact source records, existing state/skill/installation first-error
priority and no Plan on failure. Generic empty RequiresAdapter declarations and Models/factories are unchanged.
Grappler hull/quantity restrictions continue through existing installation diagnostics; its required3453
is never replaced with ordinary web3435, nor does this source binding extend skill modifier selectors.

Natural526/527/12709/19806 on the original Rifter input and41040 on actual hull638 passed fresh public
Analyze and Compile/ExportGraph/both EvaluateBase using unmodified frozen Core6ffe/PDB e153 and the
existing official3503375 full store. All1108 roots agree bitwise; no errors/warnings or6425/6426 edges.
Requests train real SDE prerequisites. Receipt: docs/requests/T186/production/public.receipt.json.
These observations establish reference feasibility; independent native tests remain required.

No fitted EWAR DTO, receiver/immunity projection, target policy, target application/resistance/stacking,
paid activation, lifecycle, timing, battle, new input or public Kernel API is added.
