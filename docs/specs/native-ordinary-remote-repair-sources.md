# Ordinary conventional remote repair sources

Frozen d45 EveRepairs.Validate binds conventional category7 remote6185/group585/hull amount83/skill27902,
6186/group41/shield amount68/skill3422 and6188/group325/armor amount84/skill16069. Dispatch validates once
before inactive handling. Success is OutsideStaticProjection with null TargetCount, no expansion or HP edge.
Existing skill/heat/resource/installation behavior and local repair gates stay unchanged.

Hull6185 first requires exact shipModuleRemoteHullRepairer/effects.RemoteHullRepair name/guid, else
EVE_REPAIR_METADATA: `Hull repair effect signature differs from the reviewed source.` Shield/armor have
no extra exact-name/guid gate. The shared metadata gate requires default, group/category, real basic skill
membership through actual prerequisite skill instances, category2/duration73/discharge6, absent/empty
modifierInfo, absent fittingUsageChanceAttributeID, range54/falloff2044/resistance2116 and rangeChance=false.
No extra assistance/offensive/warp-safe/overheat flags or target resistance definition/unit check are added.
Other metadata refusal is EVE_REPAIR_METADATA:
`Repair effect metadata or module family differs from the verified binding.`

Five explicit sources are checked in order: amount83/68/84(unit113),73(unit101),6(unit114),54(unit1),
2044(unit1). Raw presence/finite/bound checks precede definition/unit. Amount/duration are positive and
cost/range/falloff nonnegative. No defaults are admitted. Refusal is EVE_REPAIR_ATTRIBUTE:
`Explicit valid <module>/<attribute> with unit <unit> required.` Prerequisite traversal qualifies the source
only; it does not expand skill modifier targeting or replace actual trained-skill diagnostics.

Application retains exact source records, complete ordered coverage, existing state/skill/installation
first-error priority and no Plan on failure. Models/factories and generic RequiresAdapter remain unchanged.
Natural3586/11355 on the original Rifter and27932 on real Raven638, with actual prerequisites, passed fresh
frozen public Analyze and Compile/ExportGraph/both EvaluateBase:696 bit-equal roots, no errors/warnings
or remote repair effect edges. Core6ffe/PDB e153 and the existing official3503375 fullstore are unchanged.
Receipt is docs/requests/T190/production/public.receipt.json; independent native tests remain required.

No ancillary6651/6652 or mutadaptive7166 source closure, spool policy, fitted repair DTO, target/receiver,
HP restoration, paid activation, completion scheduling, timing, battle, new input or public Kernel API is added.
