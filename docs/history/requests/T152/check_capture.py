"""Read-only independent original/derived bytes, input, source and store-carrier validation."""
import argparse
import hashlib
import importlib.util
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.dont_write_bytecode = True
spec = importlib.util.spec_from_file_location('hull_check', ROOT / 'docs/requests/T147/check_capture.py')
helper = importlib.util.module_from_spec(spec)
spec.loader.exec_module(helper)
IDS = ('hull-bad-pair', 'hull-state', 'hull-skill', 'hull-installation', 'source-pair-after',
       'source-pair-before', 'source-diagnostics', 'source-structure-after', 'source-structure-before')
FROZEN = ROOT / 'tests/NEngine.Integration.Tests/NativeFitting/HullHostReference'
FIXTURE = ROOT / 'tests/fixtures/eve-static-data'
references = 0


def read(path):
    return json.loads(path.read_bytes())


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def provenance(manifest, files):
    entries = manifest['files']
    for entry in entries:
        path = entry['path']
        if not path.endswith('provenance.json'):
            continue
        prefix = path.rsplit('/', 1)[0] + '/'
        siblings = [f for f in entries if f['path'].startswith(prefix) and f['path'].endswith('.jsonl')]
        expected = {'buildNumber': 3503375, 'originalArchiveSha256':
                    'ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2'}
        if len(siblings) == 1:
            raw = (files / siblings[0]['path']).read_text(encoding='utf-8').splitlines()
            expected.update(ids=[json.loads(line)['_key'] for line in raw if line.strip()],
                            sha256=sha(files / siblings[0]['path']))
        else:
            expected['tables'] = {Path(f['path']).stem: {
                'records': len([line for line in (files / f['path']).read_text(encoding='utf-8').splitlines()
                                if line.strip()]),
                'sha256': sha(files / f['path'])} for f in siblings}
        helper.equal(expected, read(files / path))


def request(original, name):
    value = json.loads(json.dumps(original))
    items = value['items']
    gyro = items[3]
    if name in ('hull-bad-pair', 'source-pair-before', 'source-pair-after'):
        items[0]['chargeTypeId'] = 209
    if name in ('hull-state', 'source-diagnostics'):
        gyro['active'] = gyro['overheated'] = True
    if name in ('hull-skill', 'source-diagnostics'):
        del value['skills']['3318']
    if name in ('hull-installation', 'source-diagnostics'):
        items[1]['slotIndex'] = 0
        items.append({'id': 'rig1', 'typeId': 31680, 'slotIndex': 0, 'online': False})
    if name.startswith('source-structure-'):
        items[0]['online'], items[0]['active'] = False, True
    if name in ('hull-bad-pair', 'source-pair-before', 'source-structure-before'):
        items.remove(gyro)
        items.insert(0, gyro)
    return value


def sources(value, directory):
    global references
    if isinstance(value, list):
        for entry in value:
            sources(entry, directory)
    elif isinstance(value, dict):
        if {'Table', 'Id', 'Status', 'Sources'} <= value.keys():
            assert value['Status'] == (0 if value['Table'] <= 6 else 1)
            for ref in value['Sources']:
                identity = ref['File']
                size, digest, blob, lines = helper.file_identity(directory / identity['Path'])
                assert (size, digest, blob) == (identity['Bytes'], identity['Sha256'], identity['GitBlob'])
                assert 1 <= ref['Line'] <= len(lines)
                line = lines[ref['Line'] - 1]
                raw = json.loads(line)
                assert raw['_key'] == value['Id']
                table = Path(identity['Path']).stem
                tables = ('types', 'typeDogma', 'dogmaAttributes', 'dogmaEffects', 'dogmaUnits',
                          'groups', 'categories', 'typeBonus', 'metaGroups', 'fighterAbilities',
                          'fighterAbilitiesByType', 'dynamicItemAttributes')
                assert tables[value['Table']] == ('dogmaAttributes' if table == 'attributes' else table)
                if 'RawLine' in ref:
                    assert line == ref['RawLine']
                    helper.equal(raw, ref['Raw'])
                    helper.equal(raw, value['Raw'])
                references += 1
        for entry in value.values():
            sources(entry, directory)


def check_case(capture, name, index, original, original_input, frozen):
    helper.file_identity.cache_clear()
    directory = capture / name
    actual = read(directory / 'observed.json')
    control = actual['Control']
    manifest = read(directory / 'admission-manifest.json')
    files = directory / 'admission-files'
    helper.verify_files(manifest, files)
    provenance(manifest, files)
    assert control['Label'] == 'ALTERED CONTROL'
    assert sha(directory / 'input.json') == control['InputSha256']
    helper.equal(read(directory / 'input.json'), request(original_input, name))
    helper.equal(control['OriginalInput'], original_input)
    helper.equal(control['AlteredInput'], read(directory / 'input.json'))
    helper.equal(control['Files'], manifest['files'])
    assert control['OriginalManifestSha256'] == sha(capture / 'original-manifest.json')
    assert control['OriginalInputSha256'] == sha(capture / 'original-input.json')
    assert control['DerivedManifestSha256'] == sha(directory / 'admission-manifest.json')
    assert control['SubsetSha256'] == manifest['subsetSha256']
    assert [f['path'] for f in manifest['files']] == [f['path'] for f in original['files']]
    changes = {(c['File'], c['Line']): c for c in control['Changes']}
    assert len(changes) == len(control['Changes']) and changes
    found = set()
    for entry in original['files']:
        path = entry['path']
        if path.endswith('provenance.json'):
            continue
        old = (FIXTURE / 'files' / path).read_bytes().decode().splitlines()
        new = (files / path).read_bytes().decode().splitlines()
        assert len(old) == len(new)
        for line, (before, after) in enumerate(zip(old, new), 1):
            change = changes.get((path, line))
            row = json.loads(before) if before.strip() else None
            target = path.endswith('/typeDogma.jsonl') and row and row['_key'] == 520
            assert bool(change) == bool(target)
            if not change:
                assert before == after
                continue
            found.add((path, line))
            assert before == change['OriginalRawLine'] and after == change['AlteredRawLine']
            helper.equal(row, change['OriginalRecord'])
            altered = json.loads(after)
            helper.equal(altered, change['AlteredRecord'])
            assert altered['dogmaAttributes'].pop() == {'attributeID': 1298, 'value': 26 if index < 4 else 0}
            helper.equal(row, altered)
    assert found == changes.keys()
    admission = actual['Admission']
    assert admission['PlanPresent'] == control['T114Admitted']
    assert admission['T113Succeeded'] == control['T113Admitted']
    helper.equal(admission['T114Failure'], control['T114Failure'])
    if admission['PlanPresent']:
        assert actual['StoreCarrier'] is None
        assert control['SourceManifestSha256'] == manifest['sourceManifestSha256']
        sources(actual['Sources'], files)
        sources(read(directory / 'sources-full.json'), files)
        hull = actual['Sources']['Hull']
        assert hull['Id'] == 'module.gyro1' and hull['TypeId'] == 520
        values = hull['Attributes']
        rule = next(v for v in values if v['AttributeId'] == 1298)
        assert rule['Value'] == ('403a000000000000' if index < 4 else '0000000000000000')
        assert rule['Origin'] == 'typeDogma:520:1298'
        definition = hull['Definition'][0]
        assert definition['Name'] == 'canFitShipGroup01' and definition['UnitId'] == 115
        assert actual['Sources']['Ship']['TypeId'] == 587 and actual['Sources']['Ship']['GroupId'] == 25
    else:
        assert actual['Sources'] is None and actual['Actual']['PairSources'] is None
        assert control['SourceManifestSha256'] is None
        if actual['Actual']['PublicAnalyzeExecuted']:
            assert name in IDS[-2:] and actual['Actual']['IndependentPublicObservation']
            carrier = actual['StoreCarrier']
            assert not carrier['PublicAnalyzeExecuted'] and carrier['Admission']['PlanPresent']
            helper.equal(carrier['Input'], original_input)
            helper.equal(read(directory / 'store-carrier-input.json'), original_input)
            assert carrier['InputSha256'] == sha(directory / 'store-carrier-input.json')
            assert carrier['Identity']['InputSha256'] == carrier['InputSha256']
            assert carrier['Identity']['Binding']['ManifestSha256'] == control['DerivedManifestSha256']
            assert carrier['Identity']['SubsetSha256'] == manifest['subsetSha256']
            assert carrier['Identity']['SourceManifestSha256'] == manifest['sourceManifestSha256']
            helper.equal(carrier['StoreIdentity'], actual['StoreIdentity'])
    if actual['StoreIdentity'] is not None:
        store = read(directory / 'store-manifest.json')
        helper.equal(store, manifest)
        assert actual['StoreIdentity']['ManifestSha256'] == sha(directory / 'store-manifest.json')
        assert actual['StoreIdentity']['SubsetSha256'] == manifest['subsetSha256']
        assert actual['StoreIdentity']['SourceManifestSha256'] == manifest['sourceManifestSha256']
        helper.equal(actual['StoreIdentity']['Files'], store['files'])
        inventory = read(directory / 'store-files.json')
        assert {f['Path'] for f in inventory} == {
            p.relative_to(directory / 'store').as_posix() for p in (directory / 'store').rglob('*') if p.is_file()}
        assert 'fixture.zip' in {f['Path'] for f in inventory}
        for entry in inventory:
            path = directory / 'store' / entry['Path']
            assert path.stat().st_size == entry['Bytes'] and sha(path) == entry['Sha256']
    failure = actual['Actual']['AnalyzeFailure']
    if failure is not None:
        assert actual['Actual']['Analysis'] is None
        assert set(failure) == {'Code', 'Message', 'Details', 'Issues'}
    if frozen:
        expected = FROZEN / (name + '.json')
        assert expected.read_bytes() == (directory / 'observed.json').read_bytes()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('capture', type=Path)
    parser.add_argument('--frozen', action='store_true')
    args = parser.parse_args()
    capture = args.capture
    original = read(capture / 'original-manifest.json')
    helper.verify_files(original, capture / 'original-files')
    assert (capture / 'original-manifest.json').read_bytes() == (FIXTURE / 'manifest.json').read_bytes()
    original_path = ROOT / 'tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json'
    assert (capture / 'original-input.json').read_bytes() == original_path.read_bytes()
    original_input = read(original_path)
    receipt = read(capture / 'receipt.json')
    assert tuple(c['Id'] for c in receipt['Cases']) == IDS
    for index, name in enumerate(IDS):
        check_case(capture, name, index, original, original_input, args.frozen)
    identity = read(capture / 'identity.json')
    assert identity['OriginalManifestSha256'] == sha(capture / 'original-manifest.json')
    assert identity['OriginalInputSha256'] == sha(capture / 'original-input.json')
    assert identity['SubsetSha256'] == original['subsetSha256']
    assert identity['SourceManifestSha256'] == original['sourceManifestSha256']
    helper.equal(identity['Files'], original['files'])
    assert identity['RawCoreSha256'] == identity['LoadedCoreSha256']
    assert identity['RawCoreSha256'] == sha(ROOT / 'oracle/raw/bin/NEngine.Core.dll')
    assert identity['LoadedCoreSha256'] == sha(Path(receipt['LoadedCore']))
    helper.equal(identity, receipt['Identity'])
    for source in identity['Sources']:
        assert source['Sha256'] == sha(ROOT / 'oracle/raw/src/src/NEngine.Core' / source['Path'])
        prior = read(ROOT / 'tests/NEngine.Integration.Tests/NativeFitting/SkillHostReference/identity.json')
        assert source['Sha256'] == next(s['Sha256'] for s in prior['Sources'] if s['Path'] == source['Path'])
    if args.frozen:
        assert (capture / 'identity.json').read_bytes() == (FROZEN / 'identity.json').read_bytes()
    print(f'PASS: nine complete observations, inputs/31-file identities/changes/carriers; {references} source refs')


if __name__ == '__main__':
    main()
