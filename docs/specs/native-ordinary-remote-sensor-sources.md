# Ordinary unscripted remote sensor source validation

Frozen d45 EveSensorBoost.Validate binds6427/category7/group290 with direct required skill3433.
Ordinary dispatch validates once before inactive handling, returning OutsideStaticProjection with null
TargetCount and no receiver expansion/edges. Existing skill/heat/resource edges stay unchanged.
Sensor charges continue to return ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED; ValidateScript is not wired.

Metadata requires the default effect, exact_key6427/name remoteSensorBoostFalloff, category2/discharge6/
duration73/range54/falloff2044/distribution1 and isAssistance=true. rangeChance/electronicChance/
propulsionChance/isOffensive/disallowAutoRepeat are explicitly false. resistanceAttributeID is absent;
modifierInfo is absent or an empty array. No extra guid/isWarpSafe/fittingUsage/overheat restriction exists.
Refusal is EVE_SENSOR_BOOST_METADATA: `Remote sensor source metadata differs from admitted rules.`

The final metadata operands read explicit2138/unit119 and require2135, then explicit1798/unit137 and
require1, preserving short-circuit order. An invalid explicit source returns EVE_SENSOR_BOOST_ATTRIBUTE;
a valid but wrong value returns metadata failure without reading the next operand. Earlier metadata
failures win over both source faults. No receiver2135 definition/unit check is imported.

Then channels309/566/1030/1028/1029/1027 are read in that exact order with unit105; each is raw finite,
without the later Project0..1000 bound. Activation6/unit114,73/unit101,54/unit1,2044/unit1 follow in order;
each is raw finite/nonnegative, including zero duration. No defaults or positive-cycle gate are added.
Each explicit read checks definition/unit before raw value. Attribute refusal is EVE_SENSOR_BOOST_ATTRIBUTE:
`Explicit sensor boost attribute required: <module>/<attribute>`. Negative activation yields
EVE_SENSOR_BOOST_VALUE: `Negative sensor boost activation input.`

Application preserves exact source records, all ordered coverage, existing state/skill/installation
first-error priority and no Plan on failure. Models/factories and generic empty RequiresAdapter stay unchanged.
Natural1963/1964, unscripted on the original Rifter with real prerequisites, passed fresh frozen public
Analyze/Compile/ExportGraph/both EvaluateBase:428 bit-equal roots, zero errors/warnings and no6427 edges.
Existing official3503375 fullstore/Core6ffe/PDB e153 are unmodified. Receipt is
docs/requests/T188/production/public.receipt.json; independent native tests remain required.

No fitted remote sensor DTO, script admission, receiver/immunity model, target application, resistance,
paid activation, lifecycle, combat timing, battle, new input or public Kernel API is added.
