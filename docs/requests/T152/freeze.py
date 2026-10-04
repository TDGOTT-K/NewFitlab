"""Mechanically copy whole approved capture bytes. Tests never invoke this script."""
import argparse
import hashlib
import json
from pathlib import Path

from check_capture import IDS


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('capture', type=Path)
    parser.add_argument('--approval', type=int, required=True)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[3]
    capture = (root / args.capture).resolve()
    target = root / 'tests/NEngine.Integration.Tests/NativeFitting/HullHostReference'
    receipt = root / '.tools/T152-freeze-receipt.json'
    cases = json.loads((capture / 'receipt.json').read_bytes())['Cases']
    if tuple(c['Id'] for c in cases) != IDS:
        raise ValueError('Capture must contain the nine contract candidates in original order.')
    pairs = [(capture / name / 'observed.json', target / (name + '.json')) for name in IDS]
    pairs.append((capture / 'identity.json', target / 'identity.json'))
    if receipt.exists() or any(destination.exists() for _, destination in pairs):
        raise FileExistsError('Existing frozen output/receipt; refusing every overwrite.')
    for source, _ in pairs:
        json.loads(source.read_bytes())
    files = []
    for source, destination in pairs:
        data = source.read_bytes()
        with destination.open('xb') as stream:
            stream.write(data)
        if data != destination.read_bytes():
            raise ValueError('Frozen copy is not byte-identical.')
        files.append({'source': str(source.relative_to(root)), 'frozen': str(destination.relative_to(root)),
                      'bytes': len(data), 'sha256': hashlib.sha256(data).hexdigest()})
    with receipt.open('x', encoding='utf-8') as stream:
        json.dump({'approval': args.approval, 'capture': str(capture.relative_to(root)), 'files': files},
                  stream, ensure_ascii=False, indent=2)
    print('Mechanically froze ten complete objects with identical original bytes/SHA256.')


if __name__ == '__main__':
    main()
