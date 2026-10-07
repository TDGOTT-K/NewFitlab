"""Read-only independent validation of T147 captured bytes and mechanical expectations."""
import argparse
import functools
import hashlib
import json
import pathlib
import struct

ROOT = pathlib.Path(__file__).resolve().parents[3]
FIXTURE = ROOT / 'tests/fixtures/eve-static-data'
FROZEN = ROOT / 'tests/NEngine.Integration.Tests/NativeFitting/HullReference'


def read(path):
    return json.loads(path.read_bytes())


def sha(data):
    return hashlib.sha256(data).hexdigest()


def bits(value):
    return struct.pack('>d', float(value)).hex()


@functools.lru_cache(maxsize=64)
def file_identity(path):
    data = path.read_bytes()
    blob = b'blob ' + str(len(data)).encode() + b'\0' + data
    return len(data), sha(data), hashlib.sha1(blob).hexdigest(), data.decode().splitlines()


def equal(left, right):
    assert type(left) is type(right) or (
        type(left) in (int, float) and type(right) in (int, float))
    if isinstance(left, dict):
        assert left.keys() == right.keys()
        for key in left:
            equal(left[key], right[key])
    elif isinstance(left, list):
        assert len(left) == len(right)
        for a, b in zip(left, right):
            equal(a, b)
    elif type(left) in (int, float):
        assert bits(left) == bits(right)
    else:
        assert left == right


def verify_files(manifest, directory):
    entries = manifest['files']
    assert len(entries) == 31
    assert len({f['path'] for f in entries}) == 31
    for item in entries:
        size, digest, blob, _ = file_identity(directory / item['path'])
        assert size == item['bytes']
        assert digest == item['sha256']
        assert blob == item['gitBlob']
    material = ''.join(
        f"{f['path']}\0{f['bytes']}\0{f['sha256']}\n" for f in sorted(entries, key=lambda f: f['path']))
    assert sha(material.encode()) == manifest['subsetSha256']


def source_records(value, directory):
    if isinstance(value, list):
        for item in value:
            source_records(item, directory)
    elif isinstance(value, dict):
        if {'File', 'Line', 'RawLine', 'Raw'} <= value.keys():
            identity = value['File']
            size, digest, blob, lines = file_identity(directory / identity['Path'])
            assert size == identity['Bytes'] and digest == identity['Sha256']
            assert blob == identity['GitBlob']
            line = lines[value['Line'] - 1]
            assert line == value['RawLine']
            equal(json.loads(line), value['Raw'])
        for item in value.values():
            source_records(item, directory)


def verify_case(directory, original, frozen):
    control = read(directory / 'control.json')
    manifest = read(directory / 'manifest.json')
    actual = read(directory / 'actual.json')
    sources = read(directory / 'sources.json')
    verify_files(manifest, directory / 'files')
    assert [f['path'] for f in manifest['files']] == [f['path'] for f in original['files']]
    assert sha((directory / 'manifest.json').read_bytes()) == control['DerivedManifestSha256']
    assert sha((FIXTURE / 'manifest.json').read_bytes()) == control['OriginalManifestSha256']
    assert manifest['subsetSha256'] == control['SubsetSha256']
    assert manifest['sourceManifestSha256'] == control['SourceManifestSha256']
    assert sha((directory / 'input.json').read_bytes()) == control['InputSha256']
    equal(read(directory / 'input.json'), control['AlteredInput'])
    original_input = ROOT / 'tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json'
    equal(read(original_input), control['OriginalInput'])
    assert sha(original_input.read_bytes()) == control['OriginalInputSha256']
    expected_input = read(original_input)
    if directory.name == 'offline-mismatch':
        expected_input['items'][3]['online'] = False
    equal(expected_input, control['AlteredInput'])
    changes = {(c['File'], c['Line']): c for c in control['Changes']}
    assert len(changes) == len(control['Changes'])
    for item in original['files']:
        path = item['path']
        if path.endswith('provenance.json'):
            continue
        old = (FIXTURE / 'files' / path).read_bytes()
        new = (directory / 'files' / path).read_bytes()
        relevant = {line: change for (file, line), change in changes.items() if file == path}
        if not relevant:
            assert old == new
            continue
        before, after = old.decode().splitlines(), new.decode().splitlines()
        assert len(before) == len(after)
        for line, (a, b) in enumerate(zip(before, after), 1):
            if line not in relevant:
                assert a == b
            else:
                change = relevant[line]
                equal(json.loads(a), change['OriginalRecord'])
                equal(json.loads(b), change['AlteredRecord'])
                record = change['OriginalRecord']
                assert (path.endswith('/typeDogma.jsonl') and record['_key'] == 520) or (
                    path.endswith('/dogmaAttributes.jsonl') and record['_key'] in (1298, 1302))
    source_records(sources, directory / 'files')
    module = sources['Module']
    assert module['Id'] == 'module.gyro1' and module['TypeId'] == 520
    values = module['ExplicitRecord']['Raw']['dogmaAttributes']
    assert len(values) == len(module['ExplicitValues'])
    for raw, typed in zip(values, module['ExplicitValues']):
        assert raw['attributeID'] == typed['AttributeId']
        assert bits(raw['value']) == typed['Value']
        assert typed['Origin'] == f"typeDogma:520:{raw['attributeID']}"
    for definition in sources['Definitions']:
        raw = definition['Record']['Raw']
        assert definition['Name'] == raw['name'] and definition['UnitId'] == raw['unitID']
    assert sources['Ship']['TypeId'] == 587 and sources['Ship']['GroupId'] == 25
    assert control['T113Admitted'] and control['T114Admitted']
    assert actual['PublicAnalyzeExecuted']
    assert actual['T113Failure'] is None and actual['T114Failure'] is None
    if actual['AnalyzeFailure'] is not None:
        assert actual['Analysis'] is None
        assert set(actual['AnalyzeFailure']) == {'Code', 'Message', 'Details', 'Issues'}
    if frozen:
        for key, value in [('controls', control), ('expected', actual), ('sources', sources)]:
            equal(frozen[key][directory.name], value)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('capture', type=pathlib.Path)
    parser.add_argument('--frozen', action='store_true')
    args = parser.parse_args()
    original = read(FIXTURE / 'manifest.json')
    verify_files(original, FIXTURE / 'files')
    frozen = {name: read(FROZEN / f'{name}.json') for name in (
        'controls', 'expected', 'sources')} if args.frozen else None
    directories = sorted(p.parent for p in args.capture.glob('*/actual.json'))
    assert len(directories) == 18
    for directory in directories:
        file_identity.cache_clear()
        verify_case(directory, original, frozen)
    identity = read(args.capture / 'identity.json')
    assert identity['RawCoreSha256'] == identity['LoadedCoreSha256']
    assert sha((ROOT / 'oracle/raw/bin/NEngine.Core.dll').read_bytes()) == identity['RawCoreSha256']
    for source in identity['Sources']:
        assert sha((ROOT / 'oracle/raw/src/src/NEngine.Core' / source['Path']).read_bytes()) == source['Sha256']
    if frozen:
        equal(identity, read(FROZEN / 'identity.json'))
        for name in ('original', 'group-mismatch'):
            equal(read(args.capture / f'{name}-compile.json'), frozen['expected']['Compile'][name])
    print('PASS: 18 complete captures; original/derived 31 files, source records, bits and identities'
          + ('; frozen mechanical equality' if frozen else ''))


if __name__ == '__main__':
    main()
