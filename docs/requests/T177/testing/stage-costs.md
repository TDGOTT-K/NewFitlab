# Preserved timeout stage observations

Observed files belong to stopped round3 b577610128660b03cf906abc224e505b47bdb605 in
C:/AO-T177-newfitlab-4/validation-round3/docs/requests/T177/testing/runtime/.
Probe e3773c8eb7e2435eaae7fca47ab51595 timed out120.016s with no complete TRX. Directory counts are not PASS.

The existing file modification times give write-completion intervals, not individual method profiler timings.
The public interval includes both public calls, ExportGraph, both EvaluateBase paths and observation writes.
The native tail includes complete instance/coverage/source checks, all-root queries, explanation and assertions,
plus preparation before the next case directory. It is not an isolated Explain benchmark.

| Actual case directory | Provenance to Store record | Runtime identity to public error record | Native result to next case |
| --- | ---: | ---: | ---: |
| six-20211-5-fa0d41ec28214e36aa99798d02c794cb | 1.351s | 1.008s | 3.524s |
| six-20211-1-bdb965ab38ff47d4b3eec6ad1d363fba | 0.172s | 0.181s | 2.860s |

First case write timestamps (Unix seconds): input-provenance162.904695, store-import164.255929,
runtime-identity164.438284, public-errors165.446026, native-application166.650612,
next case creation170.174999; all use common prefix1791270.
Warm case timestamps: input-provenance200.216384, store-import200.388099, runtime-identity200.522973,
public-errors200.703999, native-application201.061002, next case203.921073, same prefix.
Each native-application observation has94452981 bytes; provenance has23199370 bytes.

The cache reduces identical-import work but cannot remove the larger complete comparison/explanation tail.
Only SHA256-identical immutable archives share the imported directory, with its original archive rehashed.
Every case has a new SdeStore, admitted Data/Plan, request, GUID and two new public EveFitting instances.
The schedule repair retains all29 cases and the original filter, using two ordinary independent xUnit
collections inside one bounded resource Job. No running checkout was edited for this analysis.
