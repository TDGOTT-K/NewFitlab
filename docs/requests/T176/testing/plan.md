# T176 independent test boundaries

Final governance: `471793b920fa02680f692262c615c3f783d7b538:docs/tasks/T176.md` and mandatory
`docs/requests/T176/execution-contract.md`. Original coding card: `7926d2aaaccb5ca5f74c302ca34e20bd5dd355fc`.
Production under test: `0cb7c8694cbf6144abeaf984d86b8b269d02c574`.
Fixed T173: `5d959a1ffd8bf39cca044b51d6210ad0c781342c`.
Fixed T175 production: `8c5bb3161c16637aa78185cc5e8785dc46bf638f`.
Imported independent T175 test commits: `165a820ac4cd802275182daaa066c7e24f5fb6f4` and
test-only repair `1a538db42234c60dac92c734086df06dc3fc3845`, mapped by cherry-pick to
`1d7c71b0c02ce307db61d0ac11886aefb26a4884` and `adc6003df1c3220d3b5811846b8058e1cb7c8681`
in the separate author checkout.
The T175 fixed checkout, all receipts and original author branch remain untouched.

Implementation plan:

1. Read fixed contracts, frozen oracle window, allowed legacy methods and existing direct helpers.
2. Migrate only default Scope5 expectations to literal Scope6/six suffix roots; preserve substantive assertions.
3. Add independent default Host semantics, full JSON/source/identity, boundary and compatibility assertions.
4. Add actual Files and CLI byte/error/read-only checks, with an own bounded CLI overflow observer.
5. Commit test-only delta; construct separate fixed validation checkout; queue prepare and targeted execution
   through AO after the producer minimum compilation handoff. Preserve production/test/combination identities.

Expectations derive from the Scope6 contract, frozen EveFitting 913–923 and EveCharacter 1–15,
and T175's fixed independent literal/byte assertions. No new production implementation supplies expected values.
The nine controls are development checks only; formal T174 bundle approval/acceptance remains missing.
No new reference captures, shared Process/schema changes, production edits or full-suite execution.
