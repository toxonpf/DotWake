"""Check/recover call controls without activating a visible application window."""
import subprocess,sys,time,ctypes,ctypes.wintypes as wt
from wake_loop import ROOT,cold_main_window,CREATE_NO_WINDOW
from pywinauto import Desktop

from CallControlActionV7 import verified_controls
START_PROBE='--probe-only' in sys.argv

def checked_controls(h):
    try:
        w=Desktop(backend='uia').window(handle=h).wrapper_object()
        if w.window_text()!='ChatGPT':return None
        return verified_controls(w)
    except Exception:return None

def hidden_status():
    try:return subprocess.run([str(ROOT/'HiddenCallControl.exe'),'status-active'],cwd=ROOT,creationflags=CREATE_NO_WINDOW,stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,text=True,timeout=9).stdout.strip()
    except Exception:return 'ERROR'

def open_then_minimize():
    # Explicit fallback button: same normal activation as Open ChatGPT.
    u=ctypes.WinDLL('user32',use_last_error=True)
    u.ShowWindowAsync.argtypes=[wt.HWND,ctypes.c_int]
    subprocess.Popen(['explorer.exe',r'shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App'],cwd=ROOT,creationflags=CREATE_NO_WINDOW,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    deadline=time.monotonic()+12
    while time.monotonic()<deadline:
        h=cold_main_window()
        if h:
            state=checked_controls(h)
            if state is not None:
                u.ShowWindowAsync(h,7)
                time.sleep(.2)
                print('ACTIVE mute '+str(state),flush=True)
                return 0
        time.sleep(.12)
    # Do not minimize an unconnected window: let the user recover manually.
    return 3

def main():
    if not START_PROBE:return open_then_minimize()
    h=cold_main_window()
    if h is None:
        status=hidden_status()
        if status in ('ACTIVE mute 0','ACTIVE mute 1'):
            print(status,flush=True);return 0
        if START_PROBE:return 3
        try:rc=subprocess.run([str(ROOT/'ParkChatWindow.exe'),'park'],cwd=ROOT,creationflags=CREATE_NO_WINDOW,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,timeout=9).returncode
        except Exception:return 4
        if rc!=0:return 4
        h=cold_main_window()
    if h is None:return 2
    state=checked_controls(h)
    if state is None:
        try:subprocess.run([str(ROOT/'WakeRefreshTransparentV2.exe')],cwd=ROOT,creationflags=CREATE_NO_WINDOW,timeout=8,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
        except Exception:pass
        state=checked_controls(h)
    if state is None:return 3
    print('ACTIVE mute '+str(state),flush=True);return 0

if __name__=='__main__':raise SystemExit(main())