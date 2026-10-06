# T174 source-proof subprocess boundary

The fixed delta over 5784d925 routes all actual commands in the current T174 source-proof flow through
one task-local binary capture helper. Separate original stdout/stderr files, sizes/SHA and actual
exit/timeout are saved before parsing or success assertions. SDK/compiler argv, inherited locale,
runtime selection, packages, numeric behavior and provenance gates remain unchanged.

Round15 remains failed before build. Its three native probes recorded exit0 and actual framework
10.0.12, six declaration graphs and 1,159 retained files were checkpointed. Version collection then
lost stdout in a UTF8 reader failure (byte0xba/36); its underlying exit and original output are unknown.
No missing round14/15 stream is reconstructed. The old round11 closure is not a new successful proof.

Preserved round15 exact receipts:

- `investigation/round15/identity-build.json`, exit1/no timeout, SHA
  `bf2329da58a49831cf6e6e6c5aeb84b10d51646c9d0819d121ae787af2480df8`.
- `investigation/round15/identity-build.log`, SHA
  `1d2d476beccbb958cdc4b48c5e0566ff35779b34778723394debb662883ba6a4`.
- `investigation/round15/resource-slot.json`, shared ad8499ca835c49478da6d543a5fe02cc finished, SHA
  `24926a85fa0e7fca27387beb7fb7fe07d579a894cb4546957cfc1119f8dbd37e`.
- `generated/round15/compiler-tools-before.json`, SHA
  `0ad0c20802e46966073856f83b07b013598f132e2822698dfec1dc661950368a`.
- `generated/round15/task-declarations-before.json`, SHA
  `c6ccda3b9a7575f0d8f0b18a555123c97d222fb2d6577cc54acc17066e163e11`.
- Old-tree 2,820-file inventory remains `aa44839858eab41c241a15aa715853641b48c804ab5b28ef01c7e790823445dc`.

The bounded call-site inventory includes the six direct boundaries identified at 5784d925 and delegated
preparation. `compiler_tasks.prepare` and `compiler_tools.prepare` share the SDK command boundary.

| Actual command boundary | Receipt location in a fresh generation | Strict output interpretation |
| --- | --- | --- |
| Native CLI/MSBuild query and Csc help | generated/round16/native-{cli,msbuild,csc-0}.json | Help stdout unparsed; native trace UTF8, actual FX/fxr/CoreCLR required |
| SDK property/ReferencePath queries | generated/round16/sdk-command-NNN.json | stdout UTF8-sig, then existing JSON parsing/assertions |
| SDK preprocess commands | same numbered SDK receipts | stdout unparsed; actual XML file UTF8-sig |
| Git source HEAD | generated/round16/source-head.json | stdout ASCII |
| Before/after version collector | generated/round16/compiler-tool-versions-{before,after}-run.json | stdout UTF8-sig then JSON; raw invalid/nonzero diagnostics retained |
| Actual native build | generated/round16/build.json | recorded raw combined build.log strictly UTF8 before task/Csc binding |
| Identity-generation child | investigation/round16/identity-build.json | command stdout/stderr unparsed; exit and saved command envelope required |
| Runtime provenance child | investigation/round16/proof-run.json | stdout/stderr unparsed; runtime artifacts and existing exit gates required |
| Delegated SDK --version | investigation/round16/environment-boundaries/environment-command-NNN.json | stdout ASCII, exact pinned version |
| Delegated prepare Git and resource common-dir Git | same numbered environment receipts | stdout UTF8, existing lock/common-directory consumers |
| Delegated locked restore | investigation/round16/prepare/restore.json | stdout/stderr unparsed; exit, timeout, locked-package and reference checks unchanged |

Every table entry writes corresponding `.stdout.bin`, `.stderr.bin` and an explicitly ordered raw
`.log`. A missing stream records available=false and null path/size/SHA;
captured empty bytes are real zero-length files. Timeout retains available partial bytes with null
exit, then rethrows. Launch errors record unknown exit/unavailable streams and the original error.
Completed missing streams, nonzero commands and invalid machine decoding fail after durable receipts.
Existing receipts/logs/streams are refused before another launch. No ignore/replace decoding is used.

The collector is the only task-owned machine-output producer changed: it serializes the same version
records to explicit strict UTF8 bytes through OpenStandardOutput. It does not change Console.OutputEncoding,
locale, argv or any SDK/compiler output. Native DLL HasMetadata=false/AssemblyVersion=null, file/product
versions, size/SHA and all pre/post comparisons remain intact.

The existing shared Windows Job runner still owns restore and both proof-child process trees. Its
worker invokes the same actual argv and writes the distinct command streams/receipt. The Job runner's
own interpreter diagnostics remain an explicitly combined `.supervisor.log`, with size/SHA and separate
supervisor exit/timeout in `.supervisor.json`; this is never presented as separated native output.
Missing target receipt, supervisor timeout or inconsistent actual/supervisor completion fails.
An actual-command 180-second timeout has a 190-second supervisor bound to retain its timeout receipt
before tree cleanup. No shared process tooling is edited or resource lock bypassed.

Task-local scoped bindings intercept environment SDK selection, Git and locked restore while the
unchanged preparation implementation runs. Candidate order, checks, restore argv, light resource gate,
reference validation and lock seals are retained; bindings restore in finally. Their completed receipt
trees and prepare tree join capture identity alongside the generated tree. New task-local helper sources
are explicit capture source dependencies. Initial AO scheduling/preflight commands remain coordination,
outside this source-proof command flow. Reference asset and bundle helpers execute no subprocesses.

Exact non-launch evidence is `investigation/round16-boundary-preparation3/checks.json`, SHA
`1c41976b2e666f2e908e96c1e6b7615328fc937a413b593bb3fa571f3563392b`.
`call-sites.json` in that directory contains exact source hashes and AST line mappings. Only one direct
subprocess.run remains across the seven inventoried flow modules, in source_process.capture.
Fifteen grouped checks cover localized/all256 bytes, empty, nonzero, partial timeout, unavailable output,
invalid encoding/JSON after truthful exit receipt, missing selection, missing executable, SDK query/
preprocess dispatch, scoped delegated SDK/Git/restore, identity/runtime children, supervisor nonzero/
partial-timeout rejection and no overwrite. All subprocesses and the Job runner are mocked.
Three original round14 native trace hashes are only read; synthetic fixtures do not prove fresh selection.
The earlier preparation and preparation2 passing evidence remains intact. No native tool, collector,
build or proof ran.

All writes are T174-owned. Round11–15 and prior failed preparations are unchanged. Independent fixed
review plus a new AO grant must precede fresh generated/round16 and investigation/round16 source proof.
The supervisor should keep the existing prepare/slot wrapper, set source_probe.SLOT after acquisition,
and leave the reviewed source_probe.run intact so its real-command stream receipts are not bypassed.
Fresh selection/retention/all-task loads/six Csc/raw Core/pre-post/PE-PDB/runtime proof remain unproved.
Nine-case capture/seal, reference approval and final acceptance still require their separate gates.
