"""Read-only audit of the three mapped raw-source public captures; never updates expectations."""
import argparse
import importlib.util
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
spec = importlib.util.spec_from_file_location('hull_capture_audit', ROOT / 'docs/requests/T147/check_capture.py')
audit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(audit)
IDS = ['mapped-match', 'mapped-mismatch', 'mapped-no-dogma']


def verify_case(directory, original, frozen):
    read, equal, sha = audit.read, audit.equal, audit.sha
    control = read(directory / 'control.json')
    manifest = read(directory / 'manifest.json')
    sources = read(directory / 'sources.json')
    actual = read(directory / 'actual.json')
    audit.verify_files(manifest, directory / 'files')
    assert [f['path'] for f in manifest['files']] == [f['path'] for f in original['files']]
    assert sha((directory / 'manifest.json').read_bytes()) == control['DerivedManifestSha256']
    assert sha((audit.FIXTURE / 'manifest.json').read_bytes()) == control['OriginalManifestSha256']
    assert manifest['subsetSha256'] == control['SubsetSha256']
    assert manifest['sourceManifestSha256'] == control['SourceManifestSha256']
    original_input = ROOT / 'tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json'
    equal(read(original_input), control['OriginalInput'])
    assert sha(original_input.read_bytes()) == control['OriginalInputSha256']
    request = read(original_input)
    request['items'] = [i for i in request['items'] if i['id'] == 'gyro1']
    assert len(request['items']) == 1
    equal(request, control['AlteredInput'])
    equal(request, read(directory / 'input.json'))
    assert sha((directory / 'input.json').read_bytes()) == control['InputSha256']
    changes = {(c['File'], c['Line']): c for c in control['Changes']}
    assert len(changes) == len(control['Changes'])
    volume = 25 if directory.name == 'mapped-match' else 26
    for item in original['files']:
        path = item['path']
        if path.endswith('provenance.json'):
            continue
        before = (audit.FIXTURE / 'files' / path).read_bytes()
        after = (directory / 'files' / path).read_bytes()
        relevant = {line: c for (file, line), c in changes.items() if file == path}
        if not relevant:
            assert before == after
            continue
        old, new = before.decode().splitlines(), after.decode().splitlines()
        assert len(old) == len(new)
        for line, (a, b) in enumerate(zip(old, new), 1):
            if line not in relevant:
                assert a == b
                continue
            change = relevant[line]
            equal(audit.json.loads(a), change['OriginalRecord'])
            old_row, row = change['OriginalRecord'], change['AlteredRecord']
            if row is None:
                assert not b and path.endswith('/typeDogma.jsonl') and old_row['_key'] == 520
                assert directory.name == 'mapped-no-dogma'
            else:
                equal(audit.json.loads(b), row)
                wanted = old_row.copy()
                if path.endswith('/types.jsonl'):
                    assert old_row['_key'] == 520
                    wanted['volume'] = volume
                else:
                    assert path.endswith('/dogmaAttributes.jsonl') and old_row['_key'] == 161
                    wanted.update(name='canFitShipGroup1', unitID=115)
                equal(wanted, row)
    audit.source_records(sources, directory / 'files')
    module = sources['Module']
    assert module['Id'] == 'module.gyro1' and module['TypeId'] == 520
    value = module['Attributes']['161']
    assert value['Value'] == audit.bits(volume) and value['Origin'] == 'types:520:volume'
    equal(value['Source'], module['TypeSource'])
    dogma_changes = [c for c in control['Changes'] if c['File'].endswith('/typeDogma.jsonl')]
    assert bool(dogma_changes) == (directory.name == 'mapped-no-dogma')
    assert sources['Definition']['Name'] == 'canFitShipGroup1' and sources['Definition']['UnitId'] == 115
    assert sources['Ship']['TypeId'] == 587 and sources['Ship']['GroupId'] == 25
    assert control['T113Admitted'] and control['T114Admitted']
    assert actual['PublicAnalyzeExecuted'] and actual['T113Failure'] is None and actual['T114Failure'] is None
    if frozen:
        target = ROOT / 'tests/NEngine.Integration.Tests/NativeFitting/HullValidation' / (directory.name + '.json')
        assert target.read_bytes() == (directory / 'actual.json').read_bytes()
        equal(read(target), actual)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('capture', type=pathlib.Path)
    parser.add_argument('--frozen', action='store_true')
    args = parser.parse_args()
    original = audit.read(audit.FIXTURE / 'manifest.json')
    audit.verify_files(original, audit.FIXTURE / 'files')
    assert sorted(p.name for p in args.capture.iterdir() if p.is_dir()) == sorted(IDS)
    for name in IDS:
        audit.file_identity.cache_clear()
        verify_case(args.capture / name, original, args.frozen)
    identity = audit.read(args.capture / 'identity.json')
    assert identity['RawCoreSha256'] == identity['LoadedCoreSha256']
    assert audit.sha((ROOT / 'oracle/raw/bin/NEngine.Core.dll').read_bytes()) == identity['RawCoreSha256']
    for source in identity['Sources']:
        path = ROOT / 'oracle/raw/src/src/NEngine.Core' / source['Path']
        assert audit.sha(path.read_bytes()) == source['Sha256']
    print('PASS: three complete public captures, original/derived 31 files, all changed rows, sources and bits'
          + ('; frozen original-byte equality' if args.frozen else ''))


if __name__ == '__main__':
    main()
