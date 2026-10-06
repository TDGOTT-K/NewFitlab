Producer: f8bb71233744616339f0e9d57e9f7b697d97d839.
Test/selector source: 7596f2789cb454cede27a7f4a13e0067dd7ed05b.
Actual execution HEAD: f28724db8d57a6e26f1c2ad8a24b7229d5278076.
Recording contract: 4be611d6382c757926d480c8ca66f5083c6db42b.

Natural-A actual test-natural-a-178125bf705e4f2580a098cdf1377875 is FAIL:
4 total/executed, 3 passed, 1 failed, zero skipped/error/aborted, exit1/non-timeout,
26.141s, unchanged source hashes and exact four executed names. Slot6746f6b9 is finished.
Original result.json, output.log and TRX remain in that next-batch-runs directory.
Natural-B and Host-first were not started. No retry or additional group is authorized by this result.

The three natural theory entries (58919 inactive, 58972 active and inactive) passed their
full public/root/bit/AST/edge/source comparisons. The fourth, inactive/default-policy58919,
failed at NullifierTests.cs:38: expected no error, actual Category=Queries, Path=queries[1].
It submits two queries with the same ship/1538 key, differing only in AllowDeclaredDefault.
EveNativeGraphAdmission.cs:75-81 rejects duplicate AttributeKey independently of that flag;
StaticSnapshotAdmission.cs:22-29 likewise rejects repeated item/attribute identities.
This is a test-query contract mismatch, not evidence of a producer nullifier defect.
No source or assertions were changed after the failure. A possible future correction is
separate one-query admissions for the two policies, retaining explicit duplicate-key rejection.

Launch free26654019584B; after26604662784B. New output48613193B, conservative cumulative
89210526B, monitor peak89198091B; no budget/free/timeout guard fired. Changed build output0B.
Three success leaves contain only132B frozen-store-use each. All four cases read frozen store;
no mutated store, zip or cache key was created. Failure leaf eac9c386608d44d7b6b896357a7fa9c3
contains48598337B, maximum file records.json33430489B; all original files remain untracked KEEP.

Automatic exception capture completed without capture-error.txt or a console capture fault:
31 full raw input files, request/manifest/controls, public snapshot/analysis/traces, failure.txt,
6420 ordered records once, admitted Data once, one real InstancePlan, full successful Actual,
record index and Data/Plan/expansion identity links. Records file SHA and Data/Plan file identity
SHAs were independently checked against their saved links. Serialization ran all strict Same,
position and record-SHA assertions. No full restoration exercise was performed.
This actual failure exercises natural same-Plan capture only, not Host independent-Plan/nullPlan
failure capture or capture-error handling. All four cases executed, so configured StopOnFail
does not prove prevention of later tests. Job cancellation/guard-stop remain unexercised.
The old two capacity PASS cases remain a separate execution chain, not part of this pin's result.
