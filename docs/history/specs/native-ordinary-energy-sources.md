# Ordinary energy source validation

Frozen d45 EveEnergy.Validate recognizes category7 effects6184/group67 transmitter,6187/group71
neutralizer and6197/group68 NOS. Validation runs once before inactive handling; successful coverage is
OutsideStaticProjection with null TargetCount and no energy expansion or edges. Existing declarative
skill, heat and resource edges remain unchanged. No energy projection DTO or runtime operation is added.

Metadata requires a default effect, exact group, direct required skill3423, category2/duration73/discharge6/
range54/falloff2044 and absent fittingUsageChanceAttributeID. modifierInfo is absent or an empty array.
The exact names are shipModuleRemoteCapacitorTransmitter, energyNeutralizerFalloff and energyNosferatuFalloff.
Resistance is2116 for transmitter and2045 for neutralizer/NOS. Transmitter alone isAssistance=true and
isOffensive=false; the others reverse these flags. rangeChance/electronicChance/propulsionChance/
disallowAutoRepeat are explicitly false. No extra guid, warp-safe, overheat or prerequisite-ancestor gate exists.
Refusal is EVE_ENERGY_METADATA: `Energy effect differs from the admitted source binding.`

Source checks run in order: amount90/unit120 (transmitter/NOS) or97/unit114 (neutralizer),73/unit101,
6/unit114,54/unit1,2044/unit1. Each definition/unit is checked before its raw value; refusal is
EVE_ENERGY_ATTRIBUTE: `Invalid energy attribute unit.` Values are finite; amount/duration are positive,
cost/range/falloff nonnegative. Missing raw2044 alone is allowed when its official definition default is0;
the graph retains its existing declared_dogma_default trace. Other missing or invalid values refuse with
`Missing or invalid energy input: <module>/<attribute>`; no fallback, source mutation or edge is introduced.

Transmitter/NOS then require raw2138 equal to the exact resistance and definition2138/unit119, else
EVE_ENERGY_RESISTANCE: `Energy module must name its admitted target resistance.` All three require the
target resistance definition/unit108, else `Invalid target resistance definition.` Existing application
preserves complete ordered coverage, source records, state/skill/installation precedence and no Plan on failure.
No trusted empty factory or generic RequiresAdapter behavior changes.

Natural529/533/530 on unmodified official3503375 SDE and frozen Core6ffe/PDB e153 passed independent
public Analyze and Compile/ExportGraph/both EvaluateBase:642 bit-equal roots, no errors/warnings or energy
effect edges. Actual receipt is docs/requests/T185/production/public.receipt.json. This is reference
feasibility; independent native tests remain required. Energy delivery, target conditions/resistance
application, NOS condition/override behavior, timing, battle, new input and Kernel APIs remain out of scope.
