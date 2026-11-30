"""Fail when the release DLL calls a game member whose compiled signature is absent on a supported branch.

One DLL ships for every supported STS2 branch. A member whose signature changed between branches
(an added optional parameter, a new return type) must be bound through NativeCompat instead of called
directly, or it throws MissingMethodException on the other branch the first time that code runs.
"""
import argparse,os,pathlib,subprocess,sys
root=pathlib.Path(__file__).resolve().parents[1]
steam=pathlib.Path(os.environ.get('STS2_DIR',r'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2'))
defaults=[steam,root/'private/sts2-111-regular-src']
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--game',action='append',type=pathlib.Path,help='Game install folder per supported branch (repeatable). Defaults to the Steam install and the private v0.111 snapshot.')
parser.add_argument('--dll',type=pathlib.Path,default=root/'sts2/bin/Release/net9.0/SpireLegacy.dll')
parser.add_argument('--require-all',action='store_true',help='Fail when a default branch folder is missing instead of skipping it.')
args=parser.parse_args()
if not args.dll.is_file():raise SystemExit(f'Build the release DLL first: {args.dll}')
games=args.game or defaults;checked=0;failed=False
for game in games:
    target=game/'data_sts2_windows_x86_64'/'sts2.dll'
    if not target.is_file():
        if args.game or args.require_all:raise SystemExit(f'Missing branch assembly: {target}')
        print(f'skip  {game} (no sts2.dll)');continue
    run=subprocess.run(['dotnet','run','--project',str(root/'scripts/branchcheck'),'-c','Release','--',str(args.dll),str(target)],capture_output=True,text=True)
    lines=[l for l in run.stdout.splitlines() if l.startswith('MISSING ')]
    if run.returncode not in (0,1) or (run.returncode==1 and not lines):raise SystemExit(f'branchcheck failed for {target}:\n{run.stdout}\n{run.stderr}')
    checked+=1
    if lines:failed=True;print(f'FAIL  {game}: {len(lines)} member(s) absent');print('\n'.join('      '+l[8:] for l in lines))
    else:print(f'ok    {game}')
if not checked:raise SystemExit('No branch assemblies found to check.')
if failed:raise SystemExit('Bind the members above through NativeCompat (sts2/Native/NativeCompat.cs).')
print(f'Branch compatibility clean across {checked} branch assembl{"y" if checked==1 else "ies"}.')
