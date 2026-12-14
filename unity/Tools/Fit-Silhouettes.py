"""Rebuild mean shape profiles and report leave-one-out classifications."""
import argparse
from collections import Counter
import json
from pathlib import Path
from base64 import b64encode
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'engine'))
from reference_fit import closest, descriptor, subject


def profiles(rows):
    groups = {}
    for name, vector in rows:
        groups.setdefault(name, []).append(vector)
    return {name: b64encode(bytes(round(sum(t)/len(t)) for t in zip(*vectors))).decode()
            for name,vectors in groups.items()}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--write', action='store_true')
    args = parser.parse_args()
    rows = []
    paths = sorted((ROOT/'assets/starters-v1').glob('*.png'))
    for path in paths:
        image, mask, _ = subject(path.read_bytes())
        rows.append((path.stem.split('_')[0],descriptor(image,mask)))
    assert len(rows)==72 and set(Counter(k for k,v in rows).values()) == {8}
    data = profiles(rows)
    target = ROOT/'data/shape_profiles.json'
    if args.write:
        target.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8')
    else:
        assert json.loads(target.read_text(encoding='utf-8')) == data
    correct = 0
    for i,(name,vec) in enumerate(rows):
        score, result = closest(vec,profiles(rows[:i]+rows[i+1:]))
        correct += result == name
        print(paths[i].stem, round(score), result, closest(vec,data)[1])
    print('Leave-one-out species matches',correct,'/',len(rows))
