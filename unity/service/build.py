"""Build the standalone service, with its runtime next to the executable."""
import argparse
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    here = Path(__file__).resolve().parent
    repo = here.parents[1]
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='buddy-freeze-') as scratch:
        dist = Path(scratch) / 'dist'
        cmd = [sys.executable, '-m', 'PyInstaller', '--noconfirm', '--clean', '--onedir',
               '--name', 'BuddyService', '--contents-directory', 'BuddyRuntime',
               '--distpath', str(dist), '--specpath', scratch,
               '--workpath', str(Path(scratch) / 'work'), '--paths', str(repo / 'engine'),
               '--paths', str(repo), '--exclude-module', 'tkinter', '--log-level', 'WARN']
        for source in ('game_data.json', 'image_prompts.json', 'offline_dialogue.json', 'offline_work.json', 'shape_profiles.json'):
            cmd += ['--add-data', f'{repo / "data" / source}:data']
        cmd += ['--add-data', f'{repo / "unity/Assets/Resources/ModularBuddyCatalog.json"}:.',
                '--add-data', f'{here / "catalog_ko.json"}:.',
                '--add-data', f'{here / "catalog_en.json"}:.',
                '--add-data', f'{here / "SpecForge-LICENSE.txt"}:.',
                '--add-data', f'{repo / "unity/Assets/Resources/Hideout/HousingGrid.json"}:.']
        subprocess.run([*cmd, str(here / 'buddy_service.py')], check=True, cwd=scratch)
        shutil.copytree(dist / 'BuddyService', output, dirs_exist_ok=True)


if __name__ == '__main__':
    main()
