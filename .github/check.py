"""Finds the mistakes that break a Unity package for others: missing or doubled .meta files, broken JSON, dead links in the readmes."""
import json, os, re, subprocess, sys

files = [f for f in subprocess.run(['git', 'ls-files', '-z'], capture_output=True, text=True, check=True).stdout.split('\0') if f]
known, problems, ids = set(files), [], {}
folders = {os.path.dirname(f) for f in files}
folders |= {'/'.join(f.split('/')[:i]) for f in list(folders) for i in range(1, f.count('/')+2)}
roots = ('Assets/', 'Packages/com.pointandtell.unity/')

for item in sorted(known | folders):
    if not item.startswith(roots) or item.rstrip('/')+'/' in roots: continue
    if item.endswith('.meta'):
        if item[:-5] not in known | folders: problems.append(f'{item} belongs to nothing')
        guid = re.search(r'^guid: (\w+)', open(item, encoding='utf-8').read(), re.M).group(1)
        if guid in ids: problems.append(f'{item} has the same guid as {ids[guid]}')
        ids[guid] = item
    elif item+'.meta' not in known: problems.append(f'{item} has no .meta file')

for f in files:
    if f.endswith(('.json', '.asmdef')):
        try: json.load(open(f, encoding='utf-8'))
        except ValueError as e: problems.append(f'{f}: {e}')
    if f.endswith('.md'):
        for link in re.findall(r'\]\(([^)#\s]+)|(?:src|href)="([^"#]+)"', open(f, encoding='utf-8').read()):
            link = ''.join(link)
            if '://' not in link and not os.path.exists(os.path.join(os.path.dirname(f), link.replace('%20', ' '))): problems.append(f'{f}: {link} does not exist')

version = json.load(open('Packages/com.pointandtell.unity/package.json'))['version']
if f'## [{version}]' not in open('Packages/com.pointandtell.unity/CHANGELOG.md').read(): problems.append(f'CHANGELOG.md says nothing about {version}')
print('\n'.join(problems) or f'{len(files)} files, no problems')
sys.exit(bool(problems))
