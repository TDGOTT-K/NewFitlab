# Ordinary scanner source validation

Frozen d45 EveStaticUtilityActivation.ValidateScanner admits conventional shipScan46/group48 and
cargoScan47/group47 source parameters. The ordinary state gate runs FIRST: category1/2 inactive or
applicable nondefault activations retain InactiveState without this validator. Existing category4/5 state
handling is preserved. This differs from preinactive EWAR
source validation. Successful active validation is OutsideStaticProjection/null TargetCount/noedges.

The utility wrapper requires category7/default and ABSENT modifierInfo, including rejection of an empty
array: STATIC_UTILITY_EFFECT, `A default module operation without static modifier metadata is required.`
Scanner group and direct3426 precede name. Missing/nonstring-nonnull name yields STATIC_UTILITY_METADATA,
`Incomplete or malformed utility effect metadata.` Wrong/null name or later signature mismatch yields
STATIC_SCANNER_METADATA, `Scanner group, skill or complete activation signature differs from verified source.`

Signature is exact shipScan/cargoScan, category2/discharge6/duration73/range125or126;
shipScan has falloff510, cargoScan has no falloff. rangeChance/electronicChance/propulsionChance/
isAssistance/isOffensive/isWarpSafe/disallowAutoRepeat are false. resistanceAttributeID,
fittingUsageChanceAttributeID and distribution are absent.

Attributes are checked in order6/unit114,73/unit101,125or126/unit1, then shipScan510/unit1.
Each must have explicit nondefault finite nonnegative source value, with duration strictly positive;
only after its value check does the validator check definition/unit. Refusal is STATIC_SCANNER_ATTRIBUTE,
`Explicit finite scanner parameter with correct unit required: <module>/<attribute>`.
Application retains source identities, ordered diagnostics/coverage, existing first-error and no Plan on failure.

All seven published natural442/443/1855/2038/6131/6135/6527 passed independent frozen public Analyze/
Compile/ExportGraph/both EvaluateBase on original Rifter with real prerequisites. Own receipt is
docs/requests/T900/scanner-family/public.receipt.json; independent native tests remain required.
No scanned contents/ship information, target rule, receiver, runtime, Models/factory or input/API change.
