# Ordinary local sensor booster

Frozen d45 EveFitting's2670 branch calls EveLocalSensorBoost.Validate before inactive handling for
category7 sources. Native ordinary dispatch follows that order and classifies once. Metadata failure
uses EVE_LOCAL_SENSOR_METADATA with the frozen message; source attribute failure uses
EVE_LOCAL_SENSOR_ATTRIBUTE, "Explicit sensor strength and activation inputs required."
Failed effects retain ordered coverage and source identity; application failure has no Plan.

Validation requires default effect2670/name sensorBoosterActivePercentage/category1, group212,
required skill3428, durationAttributeID73/dischargeAttributeID6, the six frozen false flags and absent
rangeAttributeID/falloffAttributeID/resistanceAttributeID. Then validate six source percent attributes in
the order566/309/1027/1029/1030/1028, unit105, followed by6 unit114 and73 unit101. Explicit finite
nonnegative values are required, duration nonzero. Last validate exactly six modifier mappings, in order.
No new exact guid or extra modifier-property prohibition is invented.

Valid inactive effects produce InactiveState without edges. Valid active effects produce six trusted
ordered edges to module.ShipId:566->564,309->76,1027->211,1029->210,1030->208,1028->209.
IDs are <module>.2670.<ordinal>.<ship>; operation6, penalty eligible, default group, null Formula.
The original InstancePlan/data/input/source identities remain bound; Application consumes the same
classified expansion. Existing graph evaluation reads final attributes and applies stacking; this adapter
performs no percentage or heat arithmetic and does not repeat the declarative modifiers.

Natural original31 includes1973 and1952 Sensor Booster I/II and their real prerequisites. Reliable oracle
sources are d45e7547f6daba2a9d94707ac30d85b2e60b59c8:src/NEngine.Core/Dogma/EveLocalSensorBoost.cs
and tests/NEngine.Tests/LocalSensorTests.cs. Independent new-engine bitwise validation remains required.
Loaded script Sensor charge pairs retain ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED; no charge-family,
input, API or combat lifecycle expansion is included. Existing qualification, first-error priority,
generic public declarations and instance-stage Pending fields remain unchanged.
