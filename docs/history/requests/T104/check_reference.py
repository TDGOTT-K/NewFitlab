"""Reproduce T104's bit fixtures from hash-pinned, unmodified Netlib fdlibm C sources.

Requires Python 3.9+ and an x64 GCC on Windows. Generated files stay under .tools/;
this is a numerical reference check, not a replacement for the board suites.
"""

import argparse
import ctypes
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess
import urllib.request
from decimal import Decimal, localcontext


ROOT = Path(__file__).resolve().parents[3]
WORK = ROOT / ".tools" / "T104-fdlibm-reference"
SOURCES = {
    "e_rem_pio2.c": "3a08dd4a38f9f9fc9478a33ca05cb81a6566f1010ab14412e97cae091bede16b",
    "k_rem_pio2.c": "5796209ea3fe1af88e22badeaed0f6a6aa923914e097e227c410527cb5815740",
    "fdlibm.h": "64113c472c2676499288bc35a821b0867916552930bc52c7445d2c50dddf0e71",
    "s_scalbn.c": "9ad1bb374fc2951ec086474c82373b45bccfdecd34d631974dccf8633f40d99e",
    "s_floor.c": "fbe8779a58d46879222ba6b390931b13118037c5123b8e89a73cf0231f643b4a",
    "s_fabs.c": "c6389f3e0472ec0157d648b3e4e80b405038acfaf3e85b961363ea483e3259f1",
    "s_copysign.c": "459c18858c944a4e7062d38ab4dfb596edbe76706d24029c2dac766dcd2be3fd",
}
MANTISSAS = (0, 0x123456789ABC0, 0x123456789ABCD, 0xFFFFFFFFFFFFF)
SIGN = 1 << 63
RUNNER = """using System;
using System.IO;
using NEngine.Kernel.Determinism.Reduction;
internal static class Program
{
    private static void Main(string[] args)
    {
        using var input = new BinaryReader(File.OpenRead(args[0]));
        using var output = new BinaryWriter(File.Create(args[1]));
        while (input.BaseStream.Position < input.BaseStream.Length)
        {
            var bits = input.ReadUInt64();
            var n = ArgumentReduction.Reduce(BitConverter.UInt64BitsToDouble(bits), out var high, out var low);
            output.Write(bits);
            output.Write(n);
            output.Write(BitConverter.DoubleToUInt64Bits(high));
            output.Write(BitConverter.DoubleToUInt64Bits(low));
        }
    }
}
"""


def as_double(bits):
    return struct.unpack("<d", struct.pack("<Q", bits))[0]


def as_bits(value):
    return struct.unpack("<Q", struct.pack("<d", value))[0]


def build_reference(compiler):
    WORK.mkdir(parents=True, exist_ok=True)
    for name, expected in SOURCES.items():
        path = WORK / name
        data = path.read_bytes() if path.exists() else urllib.request.urlopen(
            "https://netlib.org/fdlibm/" + name, timeout=30).read()
        assert hashlib.sha256(data).hexdigest() == expected, name
        if not path.exists():
            path.write_bytes(data)
    flags = ["-std=c99", "-O0", "-shared", "-fno-strict-aliasing", "-fno-builtin",
             "-ffp-contract=off", "-D__LITTLE_ENDIAN", "-Dfloor=t104_floor",
             "-Dscalbn=t104_scalbn", "-Dfabs=t104_fabs", "-Dcopysign=t104_copysign"]
    output = WORK / "reference.dll"
    command = [compiler] + flags + [str(WORK / n) for n in SOURCES if n.endswith(".c")]
    command += ["-o", str(output)]
    subprocess.run(command, check=True, capture_output=True, text=True)
    lib = ctypes.CDLL(str(output))
    reduce = lib.__ieee754_rem_pio2
    reduce.argtypes = [ctypes.c_double, ctypes.POINTER(ctypes.c_double)]
    reduce.restype = ctypes.c_int
    version = subprocess.check_output([compiler, "--version"], text=True).splitlines()[0]
    return reduce, {"source_sha256": SOURCES, "compiler": version, "command": command}


def reference(reduce, bits):
    pair = (ctypes.c_double * 2)()
    n = reduce(as_double(bits), pair)
    return bits, n, as_bits(pair[0]), as_bits(pair[1])


def fixture_inputs():
    positive = [0, 1, 0x000FFFFFFFFFFFFF, 0x0010000000000000, 0x3FD0000000000000]
    centers = [0x3FE921FB54442D18, 0x3FE921FC00000000, 0x3FF921FB54442D18,
               0x4002D97C00000000, 0x4002D97C7F3321D2,
               0x413921FC00000000, 0x7FEFFFFFFFFFFFFE]
    for center in centers:
        positive.extend((center - 1, center, center + 1))
    positive.extend((0x3FF0000000000000, 0x4000000000000000, 0x4024000000000000,
                     0x4415AF1D78B58C40, 0x54B249AD2594C37D, 0x7E37E43C8800759C,
                     0x42D0000000000000, 0x42E0000000000000, 0x42F0000000000000))
    half_pi = as_double(0x3FF921FB54442D18)
    for multiple in (2, 3, 7, 31, 32, 33, 32768, 524288):
        center = as_bits(multiple * half_pi)
        positive.extend((center - 1, center, center + 1))
    return sorted(set(positive))


def sweep_inputs():
    for exponent in range(20, 1024):
        for mantissa in MANTISSAS:
            positive = ((exponent + 1023) << 52) | mantissa
            yield positive
            yield positive | SIGN


def arctan_inverse(n):
    squared = Decimal(1) / (n * n)
    term = Decimal(1) / n
    total = term
    divisor = 3
    while True:
        term *= -squared
        updated = total + term / divisor
        if updated == total:
            return updated
        total = updated
        divisor += 2


def check_high_precision(rows):
    # 450 decimal digits leave >140 guard digits at the largest binary64 exponent.
    with localcontext() as context:
        context.prec = 450
        half_pi = 8 * arctan_inverse(5) - 2 * arctan_inverse(239)
        for bits, n, high, low in rows:
            x = Decimal.from_float(as_double(bits))
            positive_n = int(abs(x) / half_pi + Decimal("0.5"))
            nearest = -positive_n if x < 0 else positive_n
            remainder = x - nearest * half_pi
            pair = Decimal.from_float(as_double(high)) + Decimal.from_float(as_double(low))
            assert (nearest & 3) == (n & 3), f"quadrant {bits:016X}"
            assert (remainder > 0) == (pair > 0), f"sign {bits:016X}"
            assert abs(pair) < half_pi / 2, f"interval {bits:016X}"


def digest(rows):
    return hashlib.sha256(b"".join(struct.pack("<QiQQ", *row) for row in rows)).hexdigest().upper()


def check_managed(dotnet_root, reduce, receipt):
    # Isolated numerical diagnostic: no restore or third-party dependencies. Board suites remain mandatory.
    sdk = dotnet_root / "sdk" / "10.0.401"
    assert sdk.is_dir(), "fixed SDK 10.0.401 is required"
    pack = dotnet_root / "packs" / "Microsoft.NETCore.App.Ref"
    references = sorted(pack.glob("10.0.*/ref/net10.0/System*.dll"))
    assert references, "net10 reference assemblies are required"
    assert len({p.parent for p in references}) == 1, "choose one fixed reference pack"
    source = WORK / "Runner.cs"
    source.write_text(RUNNER)
    assembly = WORK / "managed.dll"
    flags = ["-nologo", "-target:exe", "-langversion:latest", "-nullable:enable",
             "-warnaserror+", "-optimize+", "-out:" + str(assembly)]
    flags += ["-r:" + str(p) for p in references]
    math = ROOT / "src/NEngine.Kernel/Determinism"
    sources = [source, math / "DetMath.cs", math / "DetMath.Log.cs"]
    sources += sorted((math / "Reduction").glob("*.cs"))
    # Production uses implicit System imports; supply the same import in this standalone compilation.
    imports = WORK / "Imports.cs"
    imports.write_text("global using System;\n")
    sources.append(imports)
    command = [str(dotnet_root / "dotnet.exe"), str(sdk / "Roslyn/bincore/csc.dll")]
    command += flags + [str(p) for p in sources]
    result = subprocess.run(command, capture_output=True, text=True)
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)
    assert not result.stdout.strip() and not result.stderr.strip(), "unexpected compiler diagnostics"
    config = {"runtimeOptions": {"tfm": "net10.0", "framework": {
        "name": "Microsoft.NETCore.App", "version": "10.0.0"}}}
    (WORK / "managed.runtimeconfig.json").write_text(json.dumps(config))
    finite = fixture_inputs()
    inputs = finite + [bits | SIGN for bits in finite] + list(sweep_inputs())
    inputs += [0x7FF0000000000000, 0xFFF0000000000000, 0x7FF8000000000001,
               0xFFF8000000001234, 0x7FF0000000000001, 0xFFF0000000001234]
    (WORK / "inputs.bin").write_bytes(b"".join(struct.pack("<Q", bits) for bits in inputs))
    run = [str(dotnet_root / "dotnet.exe"), str(assembly), str(WORK / "inputs.bin"), str(WORK / "managed.bin")]
    subprocess.run(run, check=True, capture_output=True, text=True)
    data = (WORK / "managed.bin").read_bytes()
    expected = b"".join(struct.pack("<QiQQ", *reference(reduce, bits)) for bits in inputs)
    assert len(data) == len(expected)
    for index, bits in enumerate(inputs):
        actual = data[index * 28:(index + 1) * 28]
        reference_row = expected[index * 28:(index + 1) * 28]
        assert actual == reference_row, f"managed mismatch x={bits:016X}: {actual.hex()} != {reference_row.hex()}"
    hashes = {str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
              for p in sources if p.is_relative_to(ROOT / "src")}
    receipt.update(managed_count=len(inputs), managed_sha256=hashlib.sha256(data).hexdigest(),
                   sdk="10.0.401", managed_source_sha256=hashes)
    (WORK / "managed-receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--compiler", default="gcc")
    parser.add_argument("--emit", action="store_true", help="print positive finite fixture rows")
    parser.add_argument("--dotnet-root", type=Path, help="also run an isolated fixed-SDK managed bit comparison")
    args = parser.parse_args()
    reduce, receipt = build_reference(args.compiler)
    fixtures = [reference(reduce, bits) for bits in fixture_inputs()]
    for bits, n, high, low in fixtures:
        negative_low = low if bits <= 0x3FE921FBFFFFFFFF else low ^ SIGN
        assert reference(reduce, bits | SIGN) == (bits | SIGN, -n, high ^ SIGN, negative_low)
    for bits in (0x7FF0000000000000, 0xFFF0000000000000):
        assert reference(reduce, bits) == (bits, 0, 0xFFF8000000000000, 0xFFF8000000000000)
    for bits in (0x7FF8000000000001, 0xFFF8000000001234, 0x7FF0000000000001, 0xFFF0000000001234):
        quiet = bits | 0x0008000000000000
        assert reference(reduce, bits) == (bits, 0, quiet, quiet)
    sweep = [reference(reduce, bits) for bits in sweep_inputs()]
    check_high_precision(sweep)
    receipt.update(sweep_count=len(sweep), sweep_sha256=digest(sweep),
                   fixture_count=len(fixtures), fixture_sha256=digest(fixtures))
    if args.emit:
        for bits, n, high, low in fixtures:
            print(f"        (0x{bits:016X}UL, {n}, 0x{high:016X}UL, 0x{low:016X}UL),")
    else:
        tests = (ROOT / "tests/NEngine.Kernel.Tests/Determinism/ReductionTests.cs").read_text()
        pattern = r"\(0x([0-9A-F]+)UL, (-?\d+), 0x([0-9A-F]+)UL, 0x([0-9A-F]+)UL\)"
        stored = [(int(x, 16), int(n), int(h, 16), int(l, 16)) for x, n, h, l in re.findall(pattern, tests)]
        assert stored == fixtures, "frozen fixture rows differ from original fdlibm"
        assert receipt["sweep_sha256"] in tests, "exponent sweep digest differs from original fdlibm"
    if args.dotnet_root:
        check_managed(args.dotnet_root, reduce, receipt)
    (WORK / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")
    print(json.dumps(receipt, indent=2))


if __name__ == "__main__":
    main()
