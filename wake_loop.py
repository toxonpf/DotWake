"""Repeated local wake phrase; the recognizer releases the microphone during a call."""
import argparse
import ctypes
import ctypes.wintypes as wt
import json
import os
import pathlib
import queue
import subprocess
import sys
import time
import threading
import atexit
from datetime import datetime
from dotwake import ROOT, PHRASE, model_path, valid_phrase, matches, get_phrase

LOG = ROOT / "wake-loop.log"
PANEL = ROOT / "CallPanelV39.exe"
START = ("Начать звонок", "Start call")
END = ("Завершить звонок", "End call")
ACTIVE = ("Звонок в процессе", "Call in progress")
STOP_EVENT = r"Local\DotWake.StopListener"
MUTEX = r"Local\DotWake.Listener"
CREATE_NO_WINDOW = 0x08000000

kernel = ctypes.WinDLL("kernel32", use_last_error=True)
kernel.OpenProcess.argtypes = [wt.DWORD, wt.BOOL, wt.DWORD]
kernel.OpenProcess.restype = wt.HANDLE
kernel.QueryFullProcessImageNameW.argtypes = [wt.HANDLE, wt.DWORD, wt.LPWSTR, ctypes.POINTER(wt.DWORD)]
kernel.QueryFullProcessImageNameW.restype = wt.BOOL
kernel.CloseHandle.argtypes = [wt.HANDLE]
kernel.CreateMutexW.argtypes = [ctypes.c_void_p, wt.BOOL, wt.LPCWSTR]
kernel.CreateMutexW.restype = wt.HANDLE
kernel.CreateEventW.argtypes = [ctypes.c_void_p, wt.BOOL, wt.BOOL, wt.LPCWSTR]
kernel.CreateEventW.restype = wt.HANDLE
kernel.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
kernel.OpenEventW.restype = wt.HANDLE
kernel.SetEvent.argtypes = [wt.HANDLE]
kernel.WaitForSingleObject.argtypes = [wt.HANDLE, wt.DWORD]
kernel.WaitForSingleObject.restype = wt.DWORD

def note(text):
    line = f"{datetime.now():%Y-%m-%d %H:%M:%S} {text}"
    print(line, flush=True)
    with LOG.open("a", encoding="utf-8") as f:
        f.write(line + "\n")

def image_name(pid):
    h = kernel.OpenProcess(0x1000, False, pid) # query limited information
    if not h:
        return ""
    try:
        size = wt.DWORD(32768)
        buf = ctypes.create_unicode_buffer(size.value)
        if kernel.QueryFullProcessImageNameW(h, 0, buf, ctypes.byref(size)):
            return pathlib.Path(buf.value).name.casefold()
        return ""
    finally:
        kernel.CloseHandle(h)

class StateWorker:
    def __init__(self):
        self.process=None
        self.responses=None
    def close(self):
        p=self.process;self.process=None
        if p is not None:
            try:
                if p.stdin:p.stdin.close()
                p.wait(timeout=0.5)
            except Exception:
                try:p.terminate();p.wait(timeout=1)
                except Exception:pass
    def query(self):
        try:
            if self.process is None or self.process.poll() is not None:
                self.close()
                p=subprocess.Popen([str(ROOT/"WakeState.exe")],cwd=ROOT,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,text=True,creationflags=CREATE_NO_WINDOW,bufsize=1)
                q=queue.Queue()
                self.process=p;self.responses=q
                def reader():
                    for line in p.stdout:q.put(line.strip())
                threading.Thread(target=reader,daemon=True).start()
            self.process.stdin.write("state\n");self.process.stdin.flush()
            result=self.responses.get(timeout=6)
            return result if result in ("active","ready","missing","unknown") else "unknown"
        except Exception:
            self.close();return "unknown"

state_worker=StateWorker()
atexit.register(state_worker.close)
def get_call_state():
    state=state_worker.query()
    if state in ('missing','ready'):
        # A call panel may still be attached to a live call after the main window closes.
        kernel.OpenMutexW.argtypes=[wt.DWORD,wt.BOOL,wt.LPCWSTR]
        kernel.OpenMutexW.restype=wt.HANDLE
        handle=kernel.OpenMutexW(0x100000,False,r"Local\DotWake.CallPanel")
        if handle:
            kernel.CloseHandle(handle)
            return 'unknown'
    return state

def wait_for(pred, state, stopped, timeout=None, interval=0.6):
    end = None if timeout is None else time.monotonic() + timeout
    while not stopped():
        current = state()
        if pred(current):
            return current
        if end is not None and time.monotonic() >= end:
            break
        time.sleep(interval)
    return None

def cold_main_window():
    """Only the unique top-level official ChatGPT window; never other apps."""
    user = ctypes.WinDLL("user32", use_last_error=True)
    callback_type = ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)
    user.EnumWindows.argtypes = [callback_type, wt.LPARAM]
    user.GetWindowTextW.argtypes = [wt.HWND, wt.LPWSTR, ctypes.c_int]
    user.GetWindowThreadProcessId.argtypes = [wt.HWND, ctypes.POINTER(wt.DWORD)]
    user.IsWindowVisible.argtypes = [wt.HWND]
    windows = []
    @callback_type
    def visit(hwnd, _):
        title = ctypes.create_unicode_buffer(256)
        user.GetWindowTextW(hwnd, title, len(title))
        if title.value == "ChatGPT" and user.IsWindowVisible(hwnd):
            pid = wt.DWORD(); user.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
            if image_name(pid.value) == "chatgpt.exe": windows.append(hwnd)
        return True
    user.EnumWindows(visit, 0)
    return windows[0] if len(windows) == 1 else None


def start_official_app(stopped=lambda: False):
    # Shell minimize request plus out-of-process window events; no client modification.
    script = "$a=Get-StartApps|Where-Object {$_.Name -eq 'ChatGPT' -and $_.AppID -like 'OpenAI.Codex_*!App'}|Select-Object -First 1;if(-not $a){exit 2};$shell=New-Object -ComObject Shell.Application;$shell.ShellExecute(('shell:AppsFolder\\'+$a.AppID),'','','open',7)"
    user=ctypes.WinDLL("user32",use_last_error=True)
    user.IsIconic.argtypes=[wt.HWND]
    user.ShowWindowAsync.argtypes=[wt.HWND,ctypes.c_int]
    user.GetWindowTextW.argtypes=[wt.HWND,wt.LPWSTR,ctypes.c_int]
    user.GetWindowThreadProcessId.argtypes=[wt.HWND,ctypes.POINTER(wt.DWORD)]
    user.GetAncestor.argtypes=[wt.HWND,wt.UINT]; user.GetAncestor.restype=wt.HWND
    user.GetWindow.argtypes=[wt.HWND,wt.UINT]; user.GetWindow.restype=wt.HWND
    event_type=ctypes.WINFUNCTYPE(None,wt.HANDLE,wt.DWORD,wt.HWND,wt.LONG,wt.LONG,wt.DWORD,wt.DWORD)
    user.SetWinEventHook.argtypes=[wt.DWORD,wt.DWORD,wt.HMODULE,event_type,wt.DWORD,wt.DWORD,wt.DWORD]
    user.SetWinEventHook.restype=wt.HANDLE
    user.UnhookWinEvent.argtypes=[wt.HANDLE]
    user.PeekMessageW.argtypes=[ctypes.POINTER(wt.MSG),wt.HWND,wt.UINT,wt.UINT,wt.UINT]
    user.DispatchMessageW.argtypes=[ctypes.POINTER(wt.MSG)]
    visible_seen=False; event_hits=0
    @event_type
    def on_window_event(hook,event,hwnd,object_id,child_id,thread_id,event_time):
        nonlocal visible_seen,event_hits
        if not hwnd or object_id!=0 or child_id!=0: return
        try:
            if user.GetAncestor(hwnd,2)!=hwnd or user.GetWindow(hwnd,4): return
            title=ctypes.create_unicode_buffer(256);user.GetWindowTextW(hwnd,title,len(title))
            if title.value!="ChatGPT": return
            pid=wt.DWORD();user.GetWindowThreadProcessId(hwnd,ctypes.byref(pid))
            if image_name(pid.value)!="chatgpt.exe":return
            event_hits+=1
            if event==0x8002:visible_seen=True
            if not user.IsIconic(hwnd):user.ShowWindowAsync(hwnd,7)
        except Exception:pass
    # Events arrive on this thread only while its message pump is active.
    hooks=[user.SetWinEventHook(e,e,None,on_window_event,0,0,2) for e in (0x8000,0x8002,0x800C)]
    msg=wt.MSG();user.PeekMessageW(ctypes.byref(msg),None,0,0,0)
    try:
        process=subprocess.Popen(["powershell.exe","-NoLogo","-NoProfile","-Command",script],cwd=ROOT,creationflags=CREATE_NO_WINDOW,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
        deadline=time.monotonic()+15; next_probe=0
        while time.monotonic()<deadline and not stopped():
            while user.PeekMessageW(ctypes.byref(msg),None,0,0,1):user.DispatchMessageW(ctypes.byref(msg))
            if process.poll() not in (None,0):return False
            if time.monotonic()>=next_probe:
                hwnd=cold_main_window();next_probe=time.monotonic()+.05
                if hwnd:
                    if user.IsIconic(hwnd):
                        note("Cold start: minimized; visible before minimize="+str(visible_seen)+"; window events="+str(event_hits))
                        return True
                    visible_seen=True;user.ShowWindowAsync(hwnd,7)
            time.sleep(.005)
        note("Cold start: minimized window not confirmed; window events="+str(event_hits))
        return False
    finally:
        for hook in hooks:
            if hook:user.UnhookWinEvent(hook)


def invoke():
    return subprocess.run(["powershell.exe","-NoLogo","-NoProfile","-STA","-File",str(ROOT/"CallButton.ps1"),"-Mode","BackgroundInvoke"], cwd=ROOT, creationflags=CREATE_NO_WINDOW, timeout=15, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0

def listen(model, device, stopped, state=get_call_state, phrase=None):
    import vosk
    import sounddevice as sd
    info = sd.query_devices(device, "input")
    rate = int(info["default_samplerate"])
    phrase = phrase or get_phrase()
    recognizer = vosk.KaldiRecognizer(model, rate, json.dumps([phrase,"[unk]"],ensure_ascii=False))
    chunks = queue.Queue(maxsize=8)
    def callback(indata, frames, time_info, status):
        if not status:
            try: chunks.put_nowait(bytes(indata))
            except queue.Full: pass
    note("Ожидание фразы. Микрофон: " + str(info["name"]) + ". Аудио не сохраняется.")
    next_check = time.monotonic() + 1.5
    with sd.RawInputStream(samplerate=rate, blocksize=max(4000,rate//5),device=device,channels=1,dtype="int16",callback=callback):
        while not stopped():
            if time.monotonic() >= next_check:
                if get_phrase() != phrase: return "settings-changed"
                current=state()
                if current in ("active","unknown"):
                    return "suspend"
                next_check=time.monotonic()+1.5
            try: data=chunks.get(timeout=0.25)
            except queue.Empty: continue
            if recognizer.AcceptWaveform(data):
                result=json.loads(recognizer.Result()).get("text","")
                if matches(result, phrase):
                    return "wake"
    return "stop"

def loop(stopped, device=None):
    import vosk
    if not (ROOT/"call-button.json").is_file() or not PANEL.is_file():
        raise RuntimeError("Не найдена калибровка или панель.")
    vosk.SetLogLevel(-1)
    model=None; loaded_path=None
    panel=None
    note("Голосовой помощник запущен. Ctrl+C или StopWake.cmd — остановить.")
    while not stopped():
        s=get_call_state()
        if s not in ("ready","missing"):
            note("Звонок активен или не подтверждена готовность. Микрофон помощника отключён.")
            s=wait_for(lambda x:x in ("ready","missing"),get_call_state,stopped,interval=1.2)
            if s is None: break
        try:
            phrase=get_phrase()
            target_path=model_path(phrase)
            if loaded_path!=target_path:
                model=None; loaded_path=None
                model=vosk.Model(str(target_path)); loaded_path=target_path
            result=listen(model,device,stopped,phrase=phrase)
        except Exception as exc:
            note("Микрофон недоступен: "+type(exc).__name__+". Повтор через 5 сек.")
            for _ in range(10):
                if stopped():break
                time.sleep(.5)
            continue
        if result=="stop": break
        if result!="wake": continue
        note("Фраза распознана. Микрофон освобождён.")
        try:
            s=get_call_state()
            if s=="missing":
                try:
                    park_rc=subprocess.run([str(ROOT/"ParkChatWindow.exe"),"park"],cwd=ROOT,creationflags=CREATE_NO_WINDOW,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,timeout=9).returncode
                    parked={0:"PARKED",3:"NO WINDOW"}.get(park_rc,"ERROR")
                except Exception:
                    parked="ERROR"
                note("Hidden park: "+parked)
                if parked=="PARKED":
                    try: subprocess.run([str(ROOT/"WakeRefreshTransparentV2.exe"),"--ending"],cwd=ROOT,creationflags=CREATE_NO_WINDOW,timeout=8)
                    except Exception: pass
                    s=wait_for(lambda value:value in ("ready","active"),get_call_state,stopped,12)
                    if s=="active":
                        if panel is None or panel.poll() is not None:panel=subprocess.Popen([str(PANEL),"--initiated"],cwd=ROOT,creationflags=CREATE_NO_WINDOW)
                        wait_for(lambda value:value in ("ready","missing"),get_call_state,stopped,interval=1.2)
                        continue
                    if s!="ready":note("Parked window not ready; no duplicate call.");continue
                elif parked!="NO WINDOW":
                    note("Could not invisibly park ChatGPT; no visible fallback.");continue
            if s=="missing":
                note("Открываю официальный ChatGPT, если он закрыт.")
                if not start_official_app(stopped):
                    note("Не удалось открыть ChatGPT.");continue
                s=wait_for(lambda value:value in ("ready","active"),get_call_state,stopped,4)
                if s is None and not stopped():
                    try:
                        rc=subprocess.run([str(ROOT/"WakeRefreshTransparentV2.exe"),"--ending"],cwd=ROOT,creationflags=CREATE_NO_WINDOW,timeout=8).returncode
                        note("Cold start: ready refresh="+str(rc))
                    except Exception: pass
                    s=wait_for(lambda value:value in ("ready","active"),get_call_state,stopped,21)
            if s!="ready":
                note("Кнопка вызова не готова. Ничего не нажимаю.");continue
            if not invoke():
                note("Фоновый вызов не удался. Повторного нажатия не будет.");time.sleep(2);continue
            started_ms=str(time.time_ns()//1_000_000)
            # The panel measures from accepted invocation, not from delayed accessibility confirmation.
            if panel is None or panel.poll() is not None:
                panel=subprocess.Popen([str(PANEL),"--initiated","--started-ms",started_ms],cwd=ROOT,creationflags=CREATE_NO_WINDOW)
                note("Панель открыта.")
            if not stopped():
                try:
                    time.sleep(.25)
                    rc=subprocess.run([str(ROOT/"WakeRefreshTransparentV2.exe")],cwd=ROOT,creationflags=CREATE_NO_WINDOW,timeout=8).returncode
                    note("Фоновое обновление кнопок: код "+str(rc)+".")
                except Exception:
                    note("Фоновое обновление не подтверждено; повторно окно не трогаю.")
            s=wait_for(lambda value:value=="active",get_call_state,stopped,35)
            if s!="active":
                note("Подтверждение звонка задерживается. Микрофон помощника остаётся отключён.")
                s=wait_for(lambda value:value in ("active","missing"),get_call_state,stopped,interval=1.2)
                if stopped():break
                if s=="missing":continue
            note("Звонок подтверждён, прослушивание отключено.")
            # Confirm the call ended through the genuine button state, not panel visibility.
            wait_for(lambda value:value in ("ready","missing"),get_call_state,stopped,interval=1.2)
            if not stopped(): note("Звонок завершён. Возобновляю ожидание фразы.")
        except Exception as exc:
            note("Не удалось выполнить вызов: "+type(exc).__name__+". Повторного нажатия не будет.")
            time.sleep(2)
    note("Голосовой помощник остановлен.")

def self_test():
    assert matches("Hey dot", PHRASE)
    assert not matches("Hey", PHRASE)
    a=iter(["active","unknown","ready"])
    assert wait_for(lambda x:x=="ready",lambda:next(a),lambda:False,1,0)=="ready"
    b=iter(["unknown","active"])
    assert wait_for(lambda x:x=="active",lambda:next(b),lambda:False,1,0)=="active"
    assert wait_for(lambda x:True,lambda:"ready",lambda:True,1,0) is None
    import vosk
    vosk.SetLogLevel(-1)
    assert valid_phrase("hey dot") and valid_phrase("привет дот") and not valid_phrase("hey дот")
    assert model_path("hey dot") != model_path("привет дот")
    for phrase in ("hey dot","привет дот",get_phrase()):
        model=vosk.Model(str(model_path(phrase)))
        vosk.KaldiRecognizer(model,16000,json.dumps([phrase,"[unk]"],ensure_ascii=False))
        del model
    print("OK: грамматика и логика ожидания/звонка. Микрофон не открыт, вызов не запускается.")

def main():
    args=argparse.ArgumentParser()
    args.add_argument("--self-test",action="store_true")
    args.add_argument("--stop",action="store_true")
    args.add_argument("--probe",action="store_true")
    args.add_argument("--device",type=int)
    args=args.parse_args()
    if args.self_test:self_test();return 0
    if args.probe:print(get_call_state());return 0
    if args.stop:
        h=kernel.OpenEventW(0x2,False,STOP_EVENT)
        if h:
            kernel.SetEvent(h);kernel.CloseHandle(h)
            print("Остановка запрошена.")
        else:print("Помощник не запущен.")
        return 0
    h=kernel.CreateMutexW(None,False,MUTEX)
    error=ctypes.get_last_error()
    if not h or error==183:
        if h:kernel.CloseHandle(h)
        print("Голосовой помощник уже запущен.");return 1
    stop=kernel.CreateEventW(None,True,False,STOP_EVENT)
    if not stop:kernel.CloseHandle(h);raise ctypes.WinError(ctypes.get_last_error())
    try: loop(lambda:kernel.WaitForSingleObject(stop,0)==0,args.device)
    except KeyboardInterrupt: note("Голосовой помощник остановлен.")
    finally:
        kernel.CloseHandle(stop);kernel.CloseHandle(h)
    return 0

if __name__=="__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try: sys.exit(main())
    except Exception as exc:
        note("Ошибка запуска: "+str(exc));sys.exit(1)