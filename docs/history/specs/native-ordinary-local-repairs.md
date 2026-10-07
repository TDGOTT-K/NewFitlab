# Conventional ordinary local repair sources

Frozen d45 EveFitting validates conventional local repairs before inactive handling. The adapter is
limited to category7 effects4/26/27 and their real group40/63/62 families. It validates once and returns
OutsideStaticProjection without an expansion or repair edge; target application and HP restoration
remain outside ordinary static fitting. Existing declarative skill, heat and resource edges remain intact.

EveRepairs.Validate first checks local hull26's exact structureRepair/effects.StructureRepair signature.
The shared metadata gate then requires default effect, actual group/category, real required basic skill
(3416 for shield,3393 for hull/armor), category1/duration73/discharge6, absent or empty modifierInfo,
absent fittingUsageChanceAttributeID and absent range/falloff/resistance attributes. Specialist skill
prerequisites are followed through the original admitted skill instances. This validates membership,
not actual trained level or new skill targets; existing ordered skill diagnostics keep their priority.
Shield/armor have no additional exact-name/guid restriction. Flags/overheat are not invented gates.

Metadata refusals preserve EVE_REPAIR_METADATA and the original details:
`Hull repair effect signature differs from the reviewed source.` or
`Repair effect metadata or module family differs from the verified binding.`
Source checks run amount68/83/84(unit113), duration73(unit101), cost6(unit114), in that order.
Amount and duration are finite and positive; cost is finite and nonnegative. Missing value/definition
or wrong unit returns EVE_REPAIR_ATTRIBUTE with
`Explicit valid <module>/<attribute> with unit <unit> required.`

Classification carries the original metadata/source error into ordinary application, preserving all
ordered coverage and the existing state/skill/installation precedence; failed application publishes no
Plan. Successful coverage is OutsideStaticProjection/TargetCountnull, including inactive/offline sources
whose validation passes. No generic empty declaration or trusted empty factory is opened.

Natural399/523/524 public Analyze/Compile/ExportGraph/both EvaluateBase passed on the existing frozen
StaticHullRepairTests store (official3503375 source lock ae0c9a8...), unmodified Core6ffe/PDB e153.
All608 roots agree between both public evaluation paths; no repair edges/errors/warnings were observed.
Actual receipt: docs/requests/T184/production/full-store/public.receipt.json. The original31 attempt's
missing typeDogma524 failure remains at production/public.log and public.receipt.json; it is not a
production defect or a native differential PASS. Independent native tests are pending.

No remote, ancillary, mutadaptive or unobserved repair families, new input/API, fitted repair output DTO,
HP restoration, activation payment, cycle scheduling, combat lifecycle or runtime policy is added.
