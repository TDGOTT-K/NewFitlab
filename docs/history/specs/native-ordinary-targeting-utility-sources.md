# Ordinary targeting utility source validation

Frozen d45 EveStaticUtilityActivation wrapper/EveTargetingUtility.Validate bind54/group82/targetPassively,
55/group96/targetHostiles and2255/group650/tractorBeamCan. Validation follows the ordinary state gate:
applicable category1/2 inactive or nondefault activations stay InactiveState without source validation.
Existing category4/5 handling is unchanged. SuccessOutsideStaticProjection/null TargetCount/noedges.

First require category7/default/ABSENT modifierInfo (even an empty array refuses): STATIC_UTILITY_EFFECT,
`A default module operation without static modifier metadata is required.` Group precedes name,
then direct3429 for54/55 or direct3402-or11446 for2255. A missing/nonstring-nonnull name is
STATIC_UTILITY_METADATA, `Incomplete or malformed utility effect metadata.` Null/wrong name or other
signature mismatch is TARGETING_UTILITY_METADATA,
`Reviewed fitted module group, skill and complete source activation signature required.`

Signature requires category1 for55, category2 for54/2255; duration73/discharge6. Only2255 has range54;
others have absent rangeAttributeID. rangeChance/electronicChance/propulsionChance/isAssistance/
isOffensive/isWarpSafe/disallowAutoRepeat are false. modifierInfo/falloffAttributeID/resistanceAttributeID/
distribution/fittingUsageChanceAttributeID are absent.

Source checks are ordered6/unit114,73/unit101;55 adds143/unit1 then235/unit139;2255 adds54/unit1 then
1045/unit10. Each source must be explicit/nondefault/finite/nonnegative;73 strictly positive;
235 integral and at most100000. Each value check precedes its definition/unit check. Refusal is
TARGETING_UTILITY_ATTRIBUTE: `Explicit finite source parameter with correct unit required: <module>/<attribute>`.
Error sources, existing state/skill/installation priority, ordered coverage and no Plan on failure remain.
Existing unrelated declarative online effects, including auto-targeter118, keep their original graph behavior.

Natural581/1182/4250 passed independent unmodified frozen Analyze/Compile/ExportGraph/both EvaluateBase
on original Rifter with real prerequisites. Receipt is docs/requests/T900/targeting-utility/public.receipt.json;
independent native tests remain required. No target acquisition, tractor displacement, receiver, lifecycle,
runtime, Models/factory, input or public API extension.
