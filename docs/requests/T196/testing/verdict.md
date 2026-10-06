# T196 prepared tests

Test/source execution pin: `36ba6fd4039ced53e5b3509ca483afe3a93f740f`.
Read-only producer: `14f47e0039ab96afe0b958cd202274b4b645b55b`.
Helper mode100644/blob131a5ac434f220d3d5426f981ae5f024f1f52d6b and spec
mode100644/blob4bc98424f1e73b971936d93c0f7278c239c8e5e7 match producer exactly.
Current Application/Dispatch add only later T197 Nullifier hooks relative to producer; no worker src edit.

Five dedicated mode100644 test blobs:

| File | Git blob |
| --- | --- |
| BurstJammerBoundaryTests.cs | c9d5059a8179e165c2dbd0124bb506d21b90b90e |
| BurstJammerComparisons.cs | d3ed40944aca7c1bc14b3eae8043b8521a8f1ea1 |
| BurstJammerFixture.cs | c44490a8315f2c9d0448fba90e7e147e3aabbf5f |
| BurstJammerHostTests.cs | acdb593fcecb0ca18c0c82c0786b553f3a3db180 |
| BurstJammerTests.cs | 224d6a8291333ee13a9502eda2e7bc8de79739f9 |

Original receipts/logs are under `runs/`; every source-before/source-after map is identical.
All commands used the ordinary heavy queue, Windows Job, <=120s timeout and livefree>=1GiB.

| Receipt directory | Actual result |
| --- | --- |
| build-natural-one-97851909bd4d40029a6c6f6c21af68fb | build exit0, 7.203s, zero warnings/errors |
| discover-natural-9cdb246407a643278c802cd17833d9e2 | nonexecuting discovery50, 5.375s |
| discover-boundary-46cc65bb494645ddba4b5728a1506f71 | nonexecuting discovery66, 2.750s |
| discover-host-f4a15892b81e4b6591917c3bce7f458f | nonexecuting discovery14, 2.734s |
| discover-natural-one-9f0b34f9332b4eca9fd187fdd5f051ba | exact single-case discovery1, 2.672s |

Initial pin15c22d8 build-de7b9ea796794a4db001760519e1594b failed6.984s with two compiler
errors from a nonexistent query method and dependent overload resolution. Its original log/receipt remains.
The corrected build uses the existing Evaluate method and executes the original one-bit negative assertion.

No native test ran, no TRX test count or product PASS is claimed, and no controlled store was created.
The preparation ledger after all receipts is 9,747,592B: task files91,354B plus both changed-build charges
9,656,238B. This snapshot precedes this verdict's own bytes, which remain part of subsequent accounting.
Successful discovery did not exercise failure serialization, shared quota, automatic exception capture,
Host multiPlan capture or Job cancellation. Polling is a sampled guard, not a mathematical write bound.
Git may normalize CRLF logs/JSON; their physical originals remain at the recorded paths.

Proposed first native scope, not yet granted: existing Natural method, type580/activeTrue/hotFalse/onlineTrue,
original hull638, expected1. The precise selector already discovers only that case; unmodified fullstore is
read-only and estimated new success store count0. A task-specific execution runner and budget review are
still required before native. Proposed run output monitor64MiB, capture allocation64MiB shared process,
stop/receipt reserve64MiB and total task ceiling256MiB; failure capture may be partial on quota/IO failure.
Controlled/Host scope needs measured union-store accounting and separate authorization.
T197 B4/affected1/original failure/two capacity cases are preserved; Host/Metadata/Attribute stay held.
