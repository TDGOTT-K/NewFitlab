# T175 independent test evidence

Author workspace baseline: `27983caaab2b32102a5ace00fa5d8081d68bdb15` (clean).
Role: independent tests only; no production changes or publishing.

Preflight: `python scripts/board.py prepare`, exit 0, passed. Original environment receipt and
locked-restore log are preserved under `test-preflight/`; SDK 10.0.401, unchanged locks,
raw and patched references verified. The initial packet is 285259 bytes / 300000-byte budget.

Expectations come from the Scope6 contract and bounded frozen source windows, not the producer.
Formal T174 reference approval and the T176 default entrypoint remain final acceptance requirements.

Delivered production SHA: `8c5bb3161c16637aa78185cc5e8785dc46bf638f` (producer newfitlab-5).
Validation consumes that Git object only. Tests were derived before reading any new production implementation.

Independent expectations: frozen EveFitting 913–923 and EveCharacter 1–15 in
`ordinary-empty-drone-bay-reference-sources.md`, Scope6 contract and nine prior reachable controls.
Raw/patched EveFitting full hashes both match `e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16`.
New direct raw-oracle runs are development differentials, not approved reference captures.

Additional bounded reads (same mechanism, beyond initial packet):

| Path relative to tests/NEngine.Integration.Tests unless stated | Bytes | Reason |
| --- | ---: | --- |
| NativeFitting/EmptyDroneResourceQualification/EmptyDroneResourceQualificationTests.cs | 10525 | Scope5 source/read controls |
| NativeFitting/EmptyDroneResourceQualification/EmptyDroneSessionTests.cs | 13578 | Existing depth, skip and closure contracts |
| NativeFitting/EmptyDroneResourceQualification/EmptyDroneObservation.cs | 6413 | Raw oracle image identity; not called |
| Host/Static/Ordinary/Output/OutputOwnershipTests.cs | 6178 | Existing fixed-schema corruption assertions |
| src/NEngine.Admission/NativeFitting/Graph/Qualification/EveNativeQuery.Qualification.cs | 2792 | Original source storage API |

Supplemental full-file byte upper bound: 39486; initial plus supplemental 324745.
The original initial packet remains below its 300000-byte initial bound; supplemental reads are confined to
existing direct APIs/tests. EveFitInstanceBuilder.Pilot was additionally read as a 30-line window for early
458 admission errors. No new helper family or producer source is used to generate expected values.

The independent legacy-byte checkout is
`D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab/newfitlab-4-legacy-baseline`,
detached at the specified main baseline. Only the legacy capture test is added there; its dev-test receipt
and original complete Scope0–5 output bytes are retained. Six tests passed, zero failures/skips;
receipt `artifacts/probes/8e66de95d8e94fd7ab4ab21b7308f993/result.json`, command
`python scripts/board.py dev-test tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj --filter FullyQualifiedName~EmptyDroneBayLegacyBytesTests`.
The source fingerprint records the added standalone baseline test; HEAD is the specified main Git object.
Raw command output is also copied to this author tree's `baseline-validation/`.

All 24 complete byte arrays (ordinary value/explanation and legacy v1 value/explanation for each Scope0–5)
are frozen in the test-owned `Host/Static/Ordinary/Output/EmptyDroneBay/LegacyBytes.zip`.
Archive SHA256: `65f935ac862ec009ab4f6ab8be31b56d41581796b0189cd49e67173d14142a3d`.
The tests compare every byte, plus retain the fixed original schema and full source/bit/null/order checks.

Storage: only this session's newly created baseline NuGet cache was copied to
`C:/AO-T175-newfitlab-4/nuget-baseline`, all 2150 file SHA256 values matched, and its original path is a
junction to that copy. No cache contents or evidence were discarded. The combined validation tree is on C:.
