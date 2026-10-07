"""Check Sin/Cos against hash-pinned original fdlibm and an independent Decimal reference.

Requires Python 3.9+ and x64 GCC. Generated reference assets stay under .tools/;
the original C bodies are unchanged. This diagnostic does not replace board suites.
"""

import argparse
import ctypes
from decimal import Decimal, localcontext
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import struct
import subprocess
import urllib.request


ROOT = Path(__file__).resolve().parents[3]
WORK = ROOT / ".tools" / "T108-fdlibm-reference"
SPEC = importlib.util.spec_from_file_location("t104", ROOT / "docs/requests/T104/check_reference.py")
T104 = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(T104)
TRIG_SOURCES = {
    "k_sin.c": "75d391f3c124806ce14893cd038ae5dd10663e40430ffa174d5fddcb33012167",
    "k_cos.c": "841086c75288f3f9fef03bae2a9dc24e99c3cdb2035e170c69452013a7b5befc",
    "s_sin.c": "4d5edb75368e4f8e0ac18682d3ae4b6944ba06801637cf0df6f378d6211f4c81",
    "s_cos.c": "bdcbea3c83b2d4aa521b9a5341f3e58b8cb9c8d326fcc4abb715f3704cf17799",
}
SIGN = 1 << 63
RUNNER = """using System;
using System.IO;
using NEngine.Kernel.Determinism;
internal static class Program
{
    private static void Main(string[] args)
    {
        using var input = new BinaryReader(File.OpenRead(args[0]));
        using var output = new BinaryWriter(File.Create(args[1]));
        while (input.BaseStream.Position < input.BaseStream.Length)
        {
            var bits = input.ReadUInt64();
            var x = BitConverter.UInt64BitsToDouble(bits);
            output.Write(bits);
            output.Write(BitConverter.DoubleToUInt64Bits(DetMath.Sin(x)));
            output.Write(BitConverter.DoubleToUInt64Bits(DetMath.Cos(x)));
        }
    }
}
"""


def build_reference(compiler):
    WORK.mkdir(parents=True, exist_ok=True)
    sources = dict(T104.SOURCES, **TRIG_SOURCES)
    sizes = {}
    for name, expected in sources.items():
        path = WORK / name
        data = path.read_bytes() if path.exists() else urllib.request.urlopen(
            "https://netlib.org/fdlibm/" + name, timeout=30).read()
        assert hashlib.sha256(data).hexdigest() == expected, name
        sizes[name] = len(data)
        if not path.exists():
            path.write_bytes(data)
    assert sum(sizes[n] for n in TRIG_SOURCES) <= 20000
    assert sum(sizes[n] for n in T104.SOURCES) <= 30000
    assert (ROOT / "docs/requests/T104/check_reference.py").stat().st_size <= 12000
    flags = ["-std=c99", "-O0", "-shared", "-msse2", "-mfpmath=sse", "-fno-strict-aliasing",
             "-fno-builtin", "-ffp-contract=off", "-D__LITTLE_ENDIAN", "-Dfloor=t108_floor",
             "-Dscalbn=t108_scalbn", "-Dfabs=t108_fabs", "-Dcopysign=t108_copysign",
             "-Dsin=t108_sin", "-Dcos=t108_cos"]
    output = WORK / "reference.dll"
    command = [compiler] + flags + [str(WORK / n) for n in sources if n.endswith(".c")]
    command += ["-o", str(output)]
    result = subprocess.run(command, check=True, capture_output=True, text=True)
    assert not result.stdout.strip() and not result.stderr.strip(), "unexpected C compiler diagnostics"
    lib = ctypes.CDLL(str(output))
    sin, cos = lib.t108_sin, lib.t108_cos
    for function in (sin, cos):
        function.argtypes = [ctypes.c_double]
        function.restype = ctypes.c_double
    version = subprocess.check_output([compiler, "--version"], text=True).splitlines()[0]
    return sin, cos, {"source_sha256": sources, "source_bytes": sizes,
                      "compiler": version, "command": command}


def reference(sin, cos, bits):
    x = T104.as_double(bits)
    return bits, T104.as_bits(sin(x)), T104.as_bits(cos(x))


def fixture_inputs():
    positive = T104.fixture_inputs()
    for center in (0x3E40000000000000, 0x3FD3333300000000, 0x3FE9000100000000):
        positive.extend((center - 1, center, center + 1))
    return sorted(set(positive))


def sweep_inputs():
    for index in range(512):
        exponent = index * 2046 // 511
        for mantissa in T104.MANTISSAS:
            positive = (exponent << 52) | mantissa
            yield positive
            yield positive | SIGN


def digest(rows):
    return hashlib.sha256(b"".join(struct.pack("<QQQ", *row) for row in rows)).hexdigest().upper()


def series(remainder):
    with localcontext() as context:
        context.prec = 120
        square = remainder * remainder
        sin_term, cos_term = remainder, Decimal(1)
        sin_sum, cos_sum = sin_term, cos_term
        for index in range(1, 100):
            sin_term = -sin_term * square / ((2 * index) * (2 * index + 1))
            cos_term = -cos_term * square / ((2 * index - 1) * (2 * index))
            sin_next, cos_next = sin_sum + sin_term, cos_sum + cos_term
            if sin_next == sin_sum and cos_next == cos_sum:
                return sin_sum, cos_sum
            sin_sum, cos_sum = sin_next, cos_next
        raise AssertionError("fixed Taylor budget exhausted")


def ordered(bits):
    return (~bits & ((1 << 64) - 1)) if bits & SIGN else bits | SIGN


def check_high_precision(rows):
    nearest_rows = []
    maxima = [0, 0]
    with localcontext() as context:
        context.prec = 450
        half_pi = 8 * T104.arctan_inverse(5) - 2 * T104.arctan_inverse(239)
        for bits, actual_sin, actual_cos in rows:
            x = Decimal.from_float(T104.as_double(bits))
            positive_n = int(abs(x) / half_pi + Decimal("0.5"))
            n = -positive_n if x < 0 else positive_n
            remainder = x - n * half_pi
            sin, cos = series(remainder)
            sin, cos = ((sin, cos), (cos, -sin), (-sin, -cos), (-cos, sin))[n & 3]
            sin_bits, cos_bits = T104.as_bits(float(sin)), T104.as_bits(float(cos))
            if bits == SIGN:
                sin_bits = SIGN
            nearest_rows.append((bits, sin_bits, cos_bits))
            for index, (actual, expected) in enumerate(((actual_sin, sin_bits), (actual_cos, cos_bits))):
                distance = abs(ordered(actual) - ordered(expected))
                assert distance <= 1, f"Decimal ULP {bits:016X}: {actual:016X} != {expected:016X}"
                maxima[index] = max(maxima[index], distance)
    return {"decimal_precision": 450, "series_precision": 120, "maximum_ulp": maxima,
            "nearest_sha256": digest(nearest_rows)}


def check_managed(dotnet_root, rows, receipt):
    sdk = dotnet_root / "sdk" / "10.0.401"
    assert sdk.is_dir(), "fixed SDK 10.0.401 is required"
    pack = dotnet_root / "packs" / "Microsoft.NETCore.App.Ref"
    references = sorted(pack.glob("10.0.*/ref/net10.0/System*.dll"))
    assert references and len({p.parent for p in references}) == 1, "one fixed net10 reference pack is required"
    runner = WORK / "Runner.cs"
    runner.write_text(RUNNER)
    imports = WORK / "Imports.cs"
    imports.write_text("global using System;\n")
    assembly = WORK / "managed.dll"
    math = ROOT / "src/NEngine.Kernel/Determinism"
    sources = [runner, imports, math / "DetMath.cs", math / "DetMath.Log.cs"]
    sources += sorted((math / "Reduction").glob("*.cs"))
    sources += [math / "Trigonometry/DetMath.Trig.cs"]
    flags = ["-nologo", "-target:exe", "-langversion:latest", "-nullable:enable",
             "-warnaserror+", "-optimize+", "-out:" + str(assembly)]
    flags += ["-r:" + str(p) for p in references]
    command = [str(dotnet_root / "dotnet.exe"), str(sdk / "Roslyn/bincore/csc.dll")]
    command += flags + [str(p) for p in sources]
    result = subprocess.run(command, capture_output=True, text=True)
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)
    assert not result.stdout.strip() and not result.stderr.strip(), "unexpected managed compiler diagnostics"
    config = {"runtimeOptions": {"tfm": "net10.0", "framework": {
        "name": "Microsoft.NETCore.App", "version": "10.0.0"}}}
    (WORK / "managed.runtimeconfig.json").write_text(json.dumps(config))
    (WORK / "inputs.bin").write_bytes(b"".join(struct.pack("<Q", row[0]) for row in rows))
    run = [str(dotnet_root / "dotnet.exe"), str(assembly), str(WORK / "inputs.bin"), str(WORK / "managed.bin")]
    subprocess.run(run, check=True, capture_output=True, text=True)
    data = (WORK / "managed.bin").read_bytes()
    expected = b"".join(struct.pack("<QQQ", *row) for row in rows)
    assert len(data) == len(expected)
    for index, (bits, _, _) in enumerate(rows):
        actual = data[index * 24:(index + 1) * 24]
        reference_row = expected[index * 24:(index + 1) * 24]
        assert actual == reference_row, f"managed x={bits:016X}: {actual.hex()} != {reference_row.hex()}"
    hashes = {str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
              for p in sources if p.is_relative_to(ROOT / "src")}
    receipt.update(managed_count=len(rows), managed_sha256=hashlib.sha256(data).hexdigest(),
                   sdk="10.0.401", managed_source_sha256=hashes, managed_command=command)
    (WORK / "managed-receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--compiler", default="gcc")
    parser.add_argument("--emit", action="store_true", help="print positive finite fixture rows")
    parser.add_argument("--dotnet-root", type=Path, help="also compare the actual managed source bit for bit")
    args = parser.parse_args()
    sin, cos, receipt = build_reference(args.compiler)
    fixtures = [reference(sin, cos, bits) for bits in fixture_inputs()]
    negatives = [reference(sin, cos, bits | SIGN) for bits in fixture_inputs()]
    for positive, negative in zip(fixtures, negatives):
        bits, s, c = positive
        assert negative == (bits | SIGN, s ^ SIGN, c), f"C parity {bits:016X}"
    special = [reference(sin, cos, bits) for bits in (
        0x7FF0000000000000, 0xFFF0000000000000, 0x7FF8000000000001,
        0xFFF8000000001234, 0x7FF0000000000001, 0xFFF0000000001234)]
    for bits, s, c in special:
        expected = 0xFFF8000000000000 if bits & ~SIGN == 0x7FF0000000000000 else bits | 0x0008000000000000
        assert s == expected and c == expected, f"C nonfinite {bits:016X}"
    sweep = [reference(sin, cos, bits) for bits in sweep_inputs()]
    assert len(sweep) == 4096
    receipt.update(sweep_count=len(sweep), sweep_sha256=digest(sweep), fixture_count=len(fixtures),
                   fixture_sha256=digest(fixtures), high_precision=check_high_precision(sweep + fixtures + negatives))
    if args.emit:
        for bits, s, c in fixtures:
            print(f"        (0x{bits:016X}UL, 0x{s:016X}UL, 0x{c:016X}UL),")
    else:
        tests = (ROOT / "tests/NEngine.Kernel.Tests/Determinism/TrigTests.cs").read_text()
        pattern = r"\(0x([0-9A-F]+)UL, 0x([0-9A-F]+)UL, 0x([0-9A-F]+)UL\)"
        stored = [(int(x, 16), int(s, 16), int(c, 16)) for x, s, c in re.findall(pattern, tests)]
        assert stored == fixtures, "frozen fixture rows differ from original fdlibm"
        assert receipt["sweep_sha256"] in tests, "fixed input digest differs from original fdlibm"
    if args.dotnet_root:
        check_managed(args.dotnet_root, fixtures + negatives + special + sweep, receipt)
    (WORK / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")
    print(json.dumps(receipt, indent=2))


if __name__ == "__main__":
    main()
