"""Start DotWake without a console; no extra resident launcher process."""
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parent
listener = ROOT / 'DotWakeListener.exe'
log = ROOT / 'diagnostics' / 'background-launch.log'
with log.open('ab') as output:
    child = subprocess.Popen([str(listener), *sys.argv[1:]],
                             cwd=ROOT, stdin=subprocess.DEVNULL, stdout=output,
                             stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW)
    if '--self-test' in sys.argv:
        code = child.wait()
        output.write(f'\nSelf-test exit: {code}\n'.encode('utf-8'))
        sys.exit(code)