The request-directory defect is fixed at a16ddbff35e0a516be88c4bc12b591efba0b9798,
from e90bd5e2f73001bfa2b43293e2a8c32d12c01e6c. Only check_handoff.py and the new
test_handoff_request_scope.py changed in the two-commit source chain. Source writes are stopped.

The check accepts a safe declared same-task root or descendant directory. Existing case-insensitive
contains and safe_path conventions apply; a trailing slash marks a directory declaration. It rejects
missing declarations, file-only writes, sibling/other-task/T1790 paths, traversal, absolute/drive paths
and backslash paths. Enrollment does not require the future evidence directory to exist physically.
The obligation is still checked before Board construction; all later full-check assertions remain.
No task writes, packet budgets, hashes, source scope or database behavior were changed.

Actual bounded targeted probe 8a30240b4d9f470c889dba1932e9a809 ran 9 tests with zero failures/skips.
Exit 0, no timeout, 0.219 seconds; all 31 complete observed input hashes and HEAD matched pre/post.
Slot f96b58fcb2ca40fe91956302ef4add24 finished with error=null. Tests include actual enrolled T179
production/testing declarations and mocked full-check continuation/refusal with independent expected
results. No live Board/database is constructed by these targeted tests. The earlier passing probe on
7dfe3c4 and runner prelaunch import failure are retained, separately identified in delivery.json.

Original full-check observation 1a57a4d6 failed at the old assertion with exit 1 in 50.172 seconds.
The earlier original 60.032-second timeout and all original logs remain untouched. Their exact
paths/hashes, the complete old/new source mode/blob mapping and actual targeted argv/receipt hashes
are in delivery.json. The normal probe retains its original combined process log; separate stream
or SDK/native-runtime identity is not claimed for this Python-only check.

Independent fixed review, coordinator integration, full tooling600 and formal current handoff
remain required. Targeted PASS does not establish full check_handoff PASS or final acceptance.
