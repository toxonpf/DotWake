"""Restore access to an existing call, never start a new call."""
import subprocess
import time
from wake_loop import ROOT, state_worker, start_official_app, wait_for, CREATE_NO_WINDOW

def main():
    state = state_worker.query()
    if state == 'missing': return 2
    elif state == 'ready': return 3
    state = wait_for(lambda x: x in ('active', 'ready'), state_worker.query, lambda: False, 6)
    if state == 'ready': return 3
    try:
        subprocess.run([str(ROOT / 'WakeRefreshTransparentV2.exe')], cwd=ROOT,
                       creationflags=CREATE_NO_WINDOW, timeout=8)
    except Exception: pass
    return 0 if state_worker.query() == 'active' else 4

if __name__ == '__main__':
    raise SystemExit(main())