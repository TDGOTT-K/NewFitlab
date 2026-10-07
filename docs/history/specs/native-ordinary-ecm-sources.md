# Ordinary racial and multispectral ECM source validation

Frozen d45 EveEcm.Validate recognizes6470/group201/category7 sources with direct required skill3427.
Ordinary dispatch validates once before inactive handling. Successful coverage is OutsideStaticProjection
with null TargetCount and no6470 expansion or edges. Existing skill/heat/resource graph edges stay intact.

Metadata requires a default effect, exact_key6470/name remoteECMFalloff, category2/discharge6/duration73/
range54/falloff2044/distribution1/resistance2253. isOffensive is explicitly true; rangeChance/electronicChance/
propulsionChance/isAssistance/disallowAutoRepeat are explicitly false. modifierInfo is absent or an empty
array. No extra guid/isWarpSafe/fittingUsageChanceAttributeID/overheat restriction is invented.
Refusal is EVE_ECM_METADATA: `ECM source metadata differs from admitted rules.`

Only after these metadata checks, its final operand reads explicit2138/unit119. Missing/invalid value or
definition/unit yields EVE_ECM_ATTRIBUTE before the metadata mismatch check; valid2138 differing from2253
yields EVE_ECM_METADATA. Earlier metadata errors continue to win over2138 source faults.
Next explicit strengths238/239/240/241 with null units are checked in that exact order, then6/unit114,
73/unit101,54/unit1,2044/unit1. Each source requires its definition/unit and raw finite value; no default.
Refusal is EVE_ECM_ATTRIBUTE: `Explicit ECM attribute required: <module>/<attribute>`.
Negative strengths yield EVE_ECM_VALUE: `Negative ECM strength.` Negative activation inputs yield
EVE_ECM_VALUE: `Negative ECM activation input.` Zero is allowed by Validate, including duration73.
No target2253 definition/unit check or later Project positive-cycle/probability bound is imported.

Errors preserve their source records and ordered coverage; existing state/skill/installation first-error
priority and failure no Plan stay unchanged. Models, trusted factories and generic RequiresAdapter are unchanged.

The ten natural frozen EcmTests sources1948/1955/1956/1958/2563/2571/2575/2559/1957/2567 passed fresh
public Analyze and Compile/ExportGraph/both EvaluateBase on the original Rifter hull with real prerequisites.
Unmodified Core6ffe/PDB e153 and the existing official3503375 full store produced2070 bit-equal roots,
zero errors/warnings and no6470 edges. Receipt: docs/requests/T187/production/public.receipt.json.
Reference feasibility does not replace independent native tests.

No fitted ECM output DTO, sensor receiver, probability/roll/lock exception, target, paid activation,
effect lifetime, combat timing, battle, new input or public Kernel API is added.
