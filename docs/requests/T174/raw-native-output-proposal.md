# T174 native probe output retention

Round14 source identity failed before retention/build. Its Python3.9 subprocess text reader rejected
localized Csc `/help` stdout as UTF8 (byte 0xb1 at offset23), then compiler_runtime.probe received
stdout=None and raised TypeError. The native host trace records managed exit0 and actual framework
10.0.12, but does not establish successful source identity or recover the discarded stdout.

Preserved failure under `investigation/round14/`:

- `identity-build.json`: exit1, no timeout; SHA
  `a98a8b6f02e9eb738c9a076579e0e507d2aff4e683133fd21212633d5d4c2daf`.
- `identity-build.log`: original reader failure; SHA
  `65a22dee3937355a76f5c2b15e869ab2c6e48b2a7d48406f9ad711767d5ba1a5`.
- `resource-slot.json`: shared receipt ecedd2919fae43bcb50c1d906b16ed87, finished/released; SHA
  `edf49e5dbb5c4acd25c9e1708839bdce2d792b2b437d6ea81fe396a4a78b12a0`.
- `prior-preservation.json`: 2,820 old-tree files unchanged, before/after inventory SHA
  `aa44839858eab41c241a15aa715853641b48c804ab5b28ef01c7e790823445dc`.

The narrow patch runs native probes in binary capture mode without changing argv, environment,
compiler locale, SDK or resolution. It saves original `.stdout.bin` and `.stderr.bin` separately,
records each size/SHA, and saves actual exit/timeout before trace parsing or success assertions.
The `.log` is the original concatenation with explicit stdout/stderr order and unspecified encoding.
No help-output decoding, ignored bytes or replacement characters are introduced.

Timeout partial streams are retained; an unavailable stream is explicitly available=false with null
path/size/SHA, distinct from a genuinely captured zero-length stream. A completed probe with unavailable
output saves its actual receipt then fails. Native trace selection remains strict: absent or ambiguous
required fields fail after raw output and exit have been saved. Existing complete closure/task/runtime,
six full Csc/output, pre/post version/hash and physical raw Core gates are unchanged.

`probe_output_check.py` executes no process: subprocess.run is mocked for binary/exit/timeout fixtures.
The fixed checks cover localized GBK plus all256 byte values, arbitrary stderr, empty streams, nonzero
exit23, timeout with partial stdout and unavailable stderr, lost output with exit0, missing selection
after a durable exit receipt, and refusing existing output overwrite. The seven grouped assertions pass.

Exact check evidence: `investigation/round15-probe-preparation4/checks.json`, SHA
`e92856bcf76298e4ace4ad5ec39099a29ebe68dbb94afffa369d3951ec872fe3`.
Synthetic mocked traces are explicitly fixtures. Read-only parsing of three original round14 traces
confirms their recorded native selections agree; this does not turn the failed generation into proof.
Two failed fixture preparations and the earlier passing check remain preserved in preparation1–3
(the first directory is named round15-probe-preparation, without the numeric suffix).

Only compiler_runtime.py, probe_output_check.py and this proposal are changed. No new packages, SDK
byte copies, build, source-proof retry or capture occurred. Round11/12/13/14 originals remain intact.
Independent fixed review and a separate AO grant precede any fresh generated/round15 and
investigation/round15 source proof. There is no new successful closure/plan/identity/PE-PDB/runtime proof.
Nine-case capture/seal remains separately gated after successful independent exact source review.
