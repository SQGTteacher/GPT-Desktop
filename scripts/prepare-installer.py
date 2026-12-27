"""Run with the build directory containing a fresh payload/ as the argument, then run makensis setup.nsi there."""
import pathlib, shutil, sys
root = pathlib.Path(__file__).resolve().parents[1]
out = pathlib.Path(sys.argv[1]).resolve()
payload = out / 'payload'
if not (payload / 'GPTDesktop.exe').is_file():
    raise SystemExit('Missing published executable')
shutil.copy(root / 'scripts/setup.nsi', out)
shutil.copy(root / 'src/App/GPTDesktop.ico', out)
with (out / 'remove.nsh').open('w',encoding='utf-8') as f:
    for p in sorted(payload.rglob('*'),key=lambda p:-len(p.parts)):
        rel = str(pathlib.PureWindowsPath(p.relative_to(payload)))
        command = 'RMDir' if p.is_dir() else 'Delete'
        print(f'{command} "$INSTDIR\\{rel}"',file=f)
shutil.copy(root / 'scripts/install-skyline.ps1', out)
