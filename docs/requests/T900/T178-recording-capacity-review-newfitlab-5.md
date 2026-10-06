# T178 native recording and capacity review

Result: the fixed53f family repair is statically sound; unchanged recording cannot fit another complete
round on either available volume. Complete per-case Data AND static-record reference recording is the
smallest justified lossless repair. This is read-only advice, not launch permission or a measured new upper
bound. No native/build/test, deletion, relocation, cleanup, capture or source change was performed.

## Fixed inputs and actual measurements

Test `53f9a82e6cf17fa7d25a3eef7165d5697f8ba5d6`, production
`34e412ef1cac74bbd6c47b1b3e1eaf16d594aeb1`, test base
`3ccbedbff2837b02625d25f5937d3890f9154d36`. Recorder bytes equal4a381 except the already reviewed
Host v1 repair. Existing round4 combo is `80f5dd9693fc9cdf3a3354321b03f3d046b05585`.

Directory-length scans of
`D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/validation/T178-newfitlab-4/validation-round4/docs/requests/T178/testing/runtime`
agree with tester4's capacity-and-observer.json:109 fixture directories,8829 files,
19,542,098,493 logical bytes (18.20GiB). Whole round4 is22,307,272,975 bytes; inherited checkout/cache/
build/probe overhead is2,765,174,482. Tester reports all13 filters finished29/30, Family failed early;
this is not a successful complete eight-row family run or a final capacity upper bound.
At the independent scan C had8,607,379,456 free bytes and D17,612,402,688; tester's adjacent observation
was C8,607,010,816/D17,673,113,600. Only C and D are distinct available filesystem drives.
Measurements are logical file lengths, not physical allocation, memory peaks or compressed Git sizes.

| Member | Count | Total bytes | Largest bytes |
| --- | ---: | ---: | ---: |
| native-application.json | 53 | 5,109,081,372 | 284,295,076 |
| native-instance-admission.json | 61 | 5,108,437,014 | 90,508,317 |
| native-data-admission.json | 109 | 4,789,355,541 | 78,520,896 |
| input-provenance.json | 109 | 2,528,635,004 | 23,199,466 |
| original/derived31 file bytes | 109 pairs | 1,353,843,498 | 12,427,996 per pair |
| direct-formula-explanation.json | 2 | 229,441,199 | 115,133,178 |

The first three account for15,006,873,927 bytes,76.79% of runtime. Largest complete current fixture
is final-values434:611,375,620 bytes. Public Host v1 outputs are about1-2MB each, already explicit
projections; further suppressing those would miss the dominant cause and remove agreed evidence.

## Direct cause and exact reusable objects

Fixed test anchors: Fixture:45-58 records all31 original/derived byte files and ordered complete raw
occurrences; :59 writes admitted Data; :62-63 writes the successful InstancePlan; :207 serializes all
public properties generically. Reference:117-118 records the entire application result;
Formula:82-98 records direct explanation including Query. All are the actual owned native objects.

Fixed production anchors: EveStaticDataModels.cs:38-47 exposes each record's Raw and complete Sources;
Sources include File/Line/RawLine/Raw. AdmittedEveStaticData:90-117 exposes Records plus all seven typed
metadata lists whose Record properties point at those same records. EveFitInstancePlan.cs:56-60 exposes
Data and a second Attributes projection through Definitions. Each instance attribute has Source;
EveOrdinaryEffectModels.cs:63-73 exposes Plan and HullValidation, and :85-95 exposes Plan.InstancePlan.
EveOrdinaryHullResult.cs:89-95 exposes another original Plan. EveNativeQueryExplanation.cs:17-21 exposes
Query/Evaluation/Events/Slots/Reads, and query result construction in EveNativeQuery.cs reuses original
definition/item/modifier objects. Consequently Data-only replacement leaves repeated record Raw/Sources
through definitions, instance values, coverage, evaluated roots, explanation slots and event edge sources.

Bounded sequential token counts over two actual final-values434 files, without loading giant JSON into
memory: explanation115,133,178 bytes has24,925 exact `"Raw":` and11,876 `"RawLine":` tokens;
instance admission89,703,873 bytes has22,905 Raw and10,866 RawLine tokens. Each has one Data token.
These are lexical counts, not unique record counts. Combined with the fixed object relationships they
demonstrate the same static-record repetition described by tester3; no infinite cycle is assumed.

## Minimal lossless recorder contract for independent testers

Keep all assertions and live objects unchanged. Use a task-local native evidence writer, not a product
API or a public-oracle observer change. Keep newly independent admitted Data/Plan/application/query/
evaluation objects for every fixture and each public Analyze/Compile invocation. Share no live objects
across cases to obtain storage savings.

Record one complete admitted Data graph per case, including every file identity, record and ordered
source occurrence, every raw field and every typed metadata field. Record each actual EveStaticRecord
once within that case's table. Repeated appearances must bind to the exact registered object using
case identity, Data identity/hash, table/id, ordered record index and complete record hash; verify reference
identity against the original per-case Data. Do not silently equate separately constructed equal objects.
Every repeated public property must remain represented by a checked reference, including metadata.Record,
instance value.Source, diagnostics, coverage, evaluation definitions/items/modifiers and explanation
sources. Preserve all other fields, ordering, nulls, formula AST, source order and numeric values/bits.

Available tester3 read snapshot, not an approved API/provider: author HEAD
`1de33a56869e5867b6b79994044e139ad4b5ef68`, physical CloakingSkillReference.cs SHA
`4bd1f38226f087b246da4cc48b82ed82188ec57ab60c55df774fc083d23ab80d`.
At :111-175 its task-local Save installs DataLink/RecordLink for native members, excludes the complete
admitted-data file, and emits Binding/SubsetSha256/SourceManifestSha256/Path/Sha256 for Data;
records retain Table/Id/Status plus CompleteRecord{Path,DataSha256,Pointer,Sha256} into
admitted-data.json#/Records/{index}. recorder_audit.py mechanically replaces old byte spans and verifies
expanded SHA equality, retaining original members and negative links; it explicitly does not claim
new C# execution or measured Host/full-run capacity. This is a useful schema example, not a ready
shared helper or authorization to consume a moving tree. The seen DataLink verifies binding/digests,
and RecordLink verifies serialized record hashes; a ReferenceEqualityComparer verification cache alone
does not prove each object is the registered original Data/Records[index]. T178 should bind its actual
case Data and original record registry and check Same before emitting links, keeping the existing typed
identity assertions. No tester3 source was edited or independently numerically approved here.

Require mechanical expansion of each stored member to the original serializer's complete logical value,
with exact property/array order, null presence and original IEEE bits. Independently verify this on all
fixture shapes, successful and refused admission/application, direct query/evaluation/explanation and
Host. A table digest alone is insufficient: every reference must resolve, all public properties must
expand, and the reconstructed value must match the unreduced object serialization. Stream this check
or hash the expanded canonical bytes without writing another enormous expanded copy; store complete
equivalence receipts and serializer/schema identity. Preserve negative checks for wrong case/Data/index/
recordSHA so a broken source binding cannot masquerade as equality. Do not use IgnoreCycles, ignore
properties, selected-record truncation, value tolerance, skipped cases or replacement expectations.

Keep original31 and every derived31 file, full occurrences, requests, mutation labels/lineage, manifests,
public raw Analyze/Compile/export/traces/failures, complete v1 output/explanation, complete graph/AST/
all roots and loaded runtime/Core/PDB/tool identities addressable and unchanged. Optional physical
sharing is only for new immutable byte objects proven completely equal, with exact hash/length/mode/blob
bindings and ordered per-case indexes; it never changes old evidence or reuses live native admission.
This is optional: eliminating reflected Data/record duplication is the primary repair. All13 original
filters,30 test cases and eight family controls still need the same new fixed source/test/combo receipts.

## Capacity gate remains unresolved

The intended source inventory is113 fixture constructions across30 test cases:84 attribute controls,
8 family,4 units,2 nonempty,6 natural reference,3 formula fixtures and6 Host. Round4 has109 because
Family stopped after its fourth row. Its22.307GB tree is therefore a lower planning basis. Allowing four
extra fixtures at the observed largest611,375,620-byte size gives24,752,775,455 bytes (23.05GiB)
before Git packaging, extra copies, transient buffers and reserve. This is an observed-envelope budget,
not a rigorous new maximum. An intentionally coarse113-times-largest existing case envelope is64.34GiB
runtime plus2.58GiB tree overhead; it also cannot certify a changed recorder's bound.

Data-once alone is not capacity closure:113 times the current largest Data78,520,896 gives8.26GiB;
current largest full provenance plus raw pair envelopes add2.44+1.31GiB; existing nonruntime overhead
adds2.58GiB, already14.59GiB before all other native repeated-record outputs, graphs, imports, public
records, packing/copies and concurrent179 demand. This is a conservative component allowance, not
an actual measured new total or guaranteed reduction.

Before allocating a new round, require a NON-NATIVE inventory/envelope for all113 planned fixture
shapes, based on mechanical expansion of existing recorded members and explicit conservative allowances
for the four unobserved family fixtures, all30/eight-family shapes and Host peaks. Bind the final writer
schema to that projection, preserve full expansion equality receipts, and include
explicit checkout/build/import/log/Git/copy/transient budgets. Sum concurrent178 and179 demand with
an explicit free-space reserve; do not use current free bytes twice. Historical24-case7.663GB179 output
is a partial result, not its full all-filter maximum. No virtual4GiB target or presumed compression ratio
is justified. If only partial recorder measurements exist, report the upper bound as unknown and keep
heavy execution queued until AO1 closes the actual capacity budget.

Tester3's available final NON-NATIVE audit was independently read as a physical evidence snapshot:
recorder-audit.json SHA `4a5b76867167f1cda61db8bebe6d0b20e1bc43352a8adfeb2869308a4f499391`,
test1de33a56869e5867b6b79994044e139ad4b5ef68/combo240152151c5dcfbd55071efa71a063a65b16b985.
Its559-member inventory sums11,305,533,590 old bytes; all replaced-member expansion hashes match
the declared originals. It reports96 rejected invalid links,24 projected fixtures1,850,315,447 bytes,
max89,195,941. This reviewer did not rerun that audit, hash11GB or execute the new C# converter.
Its final plan is32 fixtures across Main11/Boundary13/Host8. capacity-plan.md's arithmetic is sound:
32x128MiB +512MiB Host +512MiB cache +256MiB build +128MiB receipt/index +1GiB reserve =6.375GiB,
requesting a serial7GiB. This is an explicit, useful allocation proposal with unchanged original byte
retention; the plan honestly marks Host and new C# execution unproved and its total not a mathematical
guarantee. The observed24-case max does not certify the remaining eight Host cases. AO1 owns the
allocation decision; T178's new lossless projection is still missing and cannot reuse either this7GiB
budget or the same free-space balance as if already independently reserved. No heavy launch is granted
by this review. The original own633660 review pin remains preserved alongside this evidence supplement.

The exact registered-object concern in the earlier tester3 snapshot is closed by its fixed incremental
test `2701d123219913e2f04d408d0718e725db28ecb9`, parent1de, tree
`9dfb82e8efc4e0d26730d7f8598424ea79a4c81f`; actual combo
`2963e5273f09965ef807191b2aef6f0d66e31239`, tree `71696e8736c5c23e230058da5c56c16917f03baa`.
Bounded direct-object inspection confirms exactly five C# delta paths: native Save calls carry the
fixture's actual Data; DataLink checks Assert.Same(data,value); RecordLink registers actual data.Records
and checks Assert.Same(original[(Table,Id)],value) before the retained full-record SHA verification.
Complete Data/index/identity writes and the independent public observer omit the optional Data argument,
so their serializer remains unchanged; Host v1 raw serializer calls also remain unchanged. The Host
service is constructed with the same f.Data, and its native qualification recording uses that same
per-case record registry. No cross-case live-object sharing is added.

All original assertion lines in those five files are byte-identical after excluding the two newly added
Same assertions; case/fixture mutations and sample declarations are unchanged. Five changed-file
line/max bounds are Boundary149/116, Checks189/119, Fixture116/116, Host89/120, Reference185/119.
The combo's CloakingSkill directory bytes equal the fixed2701 objects. This is a narrow static repair
audit, not the independent reviewer2's complete T179 review or C# execution/numerical proof. Correct
count distinction:32 xUnit samples Main12/Boundary12/Host8;32 admitted fixture constructions
Main11/Boundary13/Host8. No old24-fixture projection is relabeled as new-combo runtime evidence.
AO1 has separately granted tester3 serial7GiB normal prepare/build/all3 filters with per-gate capacity
checks; reviewer5 launches none. Tester4's next heavy run remains held pending its independent lossless
projection and113-fixture/schema/cache/packing envelope, not T179 final acceptance.

Next narrow positional-binding increment is STATIC PASS: tester3 test
`987a241a7e57e7ffc091b7b5b69c2d5f5453b9ae`, parent2701, tree
`331ec2566653f8032d3fc41527b1de8a2f619387`; actual combo
`6be813ddfb11f888bd73ee8e2a12210d7a04f6e3`, tree `16d0463a9dc7f4b566728f9811a8ffa1ea54b0ff`.
Exactly one C# file changes by seven added lines at Reference:155-161. Removing only this exact block
recovers the entire original2701 file content. The block checks canonical index count against actual
registered records, then checks every actual data.Records[i]'s Index==i and Pointer==/Records/i via its
Table/id key. A byte-equal record at a wrong position cannot satisfy those assertions; missing keys or
duplicate keys do not silently resolve. Original Data/Record Same and full-record SHA checks remain.
No output schema, serializer, assertion, sample, fixture, filter or source identity is removed or changed.
Reference192/max119 meets400/120; other source blobs are unchanged. Fixed combo CloakingSkill bytes
equal987a. These are direct source checks, not execution of the added assertions or old expansion audit.
AO1 reports the old2963 had prepare PASS3.953s only, with no build/test; that receipt is not transplanted
to6be. Its new normal prepare/build/all3 execution remains under the separate original serial7GiB grant.
Prior2701 narrow PASS and old numerical/recording evidence retain their original pins; T178's new
recorder/projection review and heavy-run capacity hold are unchanged.

T179's narrow Coverage.Reason expectation correction is STATIC PASS at test
`5a9e427103053cc7ddc9cc39eaf26098318c2f86`, parent987, tree
`3e6fe9ce81220cb12b6a641ddb7711cc1372decf`; actual new combo
`cbe4da25b324739ab8665777002c9a93277b0f8f`, tree `84da4c5e3f5e6e42c8ca59eb2b98fe0ffd532e93`.
Only Checks changes14 additions/4 removals,199/max119. Removing the new Reason helper and the one
changed coverage projection recovers all other original file bytes. Independent expectation source is
frozen d45e7547f6daba2a9d94707ac30d85b2e60b59c8 EveFitting.cs, mode100644,
blob26e934078ff1b80c2de4f77cb3894f00c920b731,97,158 bytes/SHA
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16, matching physical bytes and
the original committed3ed frozen-source-index. The bounded original631-641 window admits category0
and exact name for empty848/category16/type11579, selects ship-location-required targets, and writes
the exact successful scope Reason at :641, rather than an Analysis.Errors entry. Test helper126-137
projects that exact constant only for matching source/effect, empty declaration and AppliedStatic or
ResolvedNoTargets. Existing ordered coverage status/count/error reasons, external-skill Reason, null
fallback, full ordered Errors/details, Compile exceptions, roots/bits/identity assertions remain unchanged.
No producer implementation supplied an expected value. New combo's CloakingSkill bytes equal5a9.

Original6be Main receipt15a444feacf243b787e19b02e6226f61 was directly read: exit1/no timeout26.328s,
2/12 passed,10 failed,zero skipped, finished slot7af85917f60c45ef9ab39a576d655496. Its raw log shows
Checks:101 expected frozen successful848 Reason versus null in the old projection. Old Boundary12 PASS
belongs only to6be, and Host was unexecuted; neither becomes new5a9/cbe runtime evidence. Reviewer5
performed no build/test/audit rerun and makes no production-defect or numerical-PASS conclusion.

Original worker HEAD0cb7 and dirty T176 composition SHA
f6568dccdcec8566928ebb2d622b706696157c1928b800acc2aea1c72e44e81d are preserved.
T179dfd/da49, all old failed trees and original raw outputs are untouched. These own review artifacts
carry no numerical PASS, source approval, capture approval, integration or product acceptance.
