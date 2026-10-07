# Ordinary unscripted dampener and weapon disruptor sources

Frozen d45 EveDisruption.Validate binds6422/category7/group208/direct skill3433 sensor dampeners,
6424/group291/direct3434 tracking disruptors and6423/group291/direct3434 guidance disruptors.
Ordinary dispatch validates once before inactive handling. Success is OutsideStaticProjection/null
TargetCount/no disruption expansion or edges. Existing skill/heat/resource/installation behavior remains.
Script charges retain their existing capability rejection; ValidateScript is not connected.

The first metadata group requires default, exact group/category/direct skill, exact name remoteSensorDampFalloff,
shipModuleTrackingDisruptor or shipModuleGuidanceDisruptor, category2/duration73/discharge6/range54/
falloff2044/distribution1. Dampeners next require absent resistanceAttributeID and explicit2138/unit119
equal2112. This read is in the metadata middle, before flags/modifiers: invalid2138 yields attribute error,
valid wrong2138 yields metadata error, and earlier metadata faults skip the read. Weapon disruptors
instead require metadata resistanceAttributeID2113, with no2138 read or target resistance-definition check.
Then rangeChance/electronicChance/propulsionChance/isAssistance/disallowAutoRepeat are explicitly false,
isOffensive true, modifierInfo absent or an empty array. No extra guid/warp-safe/fittingUsage/overheat gate.
Metadata refusal: EVE_DISRUPTION_METADATA, `Disruption metadata differs from admitted source rules.`

Channels are explicit in order: damp309/566(unit105), tracking767/351/349(unit105), guidance547(unit105),
596(unit121),847/848(unit105). Each definition/unit and raw finite value is required, with no default or
later Project sign/magnitude restriction. Then6/unit114,73/unit101,54/unit1,2044/unit1 are checked in order;
duration73 is positive by Validate, the others nonnegative. Each explicit read checks definition/unit
before value. Invalid explicit source gives EVE_DISRUPTION_ATTRIBUTE:
`Explicit attribute with admitted unit required: <module>/<attribute>`.
Invalid activation/range bound gives EVE_DISRUPTION_VALUE: `Invalid activation or range input.`

Application preserves exact source identity, complete ordered coverage, existing state/skill/installation
first-error priority and no Plan on failure. Models/factories and generic RequiresAdapter stay unchanged.
Natural1968/1969/2108/37543, unscripted on the original Rifter with real prerequisites, passed fresh
frozen public Analyze and Compile/ExportGraph/both EvaluateBase:836 bit-equal roots, zero errors/warnings,
no6422/6423/6424 edges. Existing Core6ffe/PDB e153 and official3503375 fullstore remain unmodified.
Receipt: docs/requests/T189/production/public.receipt.json; independent native tests remain required.

No fitted disruption DTO, scripts, receiver projection, target application/resistance, paid activation,
lifecycle, combat timing, battle, new input or public Kernel API is added.
