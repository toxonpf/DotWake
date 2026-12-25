"""Local wake phrase and optional offline voice commands during a call."""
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
from dotwake import ROOT, PHRASE, model_path, valid_phrase, matches, get_phrase, make_recognizer, japanese_tokens, phrase_language, normalize_phrase, japanese_reading

LOG = ROOT / "wake-loop.log"
PANEL = ROOT / "CallPanelV39.exe"
START = ("Начать звонок", "Start call")
END = ("Завершить звонок", "End call")
ACTIVE = ("Звонок в процессе", "Call in progress")
STOP_EVENT = r"Local\DotWake.StopListener"
MUTEX = r"Local\DotWake.Listener"
TRAY_STATE = ROOT / "tray-status.txt"
_tray_state = None

def tray_state(value):
    global _tray_state
    if value == _tray_state:
        return
    try:
        tmp = TRAY_STATE.with_suffix(".tmp")
        tmp.write_text(value, encoding="utf-8")
        tmp.replace(TRAY_STATE)
        _tray_state = value
    except OSError:
        pass

def start_tray():
    tray = ROOT / "DotWakeTray.exe"
    if tray.is_file():
        try:
            subprocess.Popen([str(tray), "--owner", str(os.getpid())], cwd=ROOT, creationflags=CREATE_NO_WINDOW)
        except OSError:
            note("Tray icon unavailable; listener continues.")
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
    def query(self, command="state"):
        try:
            if self.process is None or self.process.poll() is not None:
                self.close()
                p=subprocess.Popen([str(ROOT/"WakeState.exe")],cwd=ROOT,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,text=True,creationflags=CREATE_NO_WINDOW,bufsize=1)
                q=queue.Queue()
                self.process=p;self.responses=q
                def reader():
                    for line in p.stdout:q.put(line.strip())
                threading.Thread(target=reader,daemon=True).start()
            self.process.stdin.write(command+"\n");self.process.stdin.flush()
            result=self.responses.get(timeout=6)
            return result if result in ("active","ready","missing","unknown","confirmed","pending","unavailable") else "unknown"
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
    return subprocess.run(["powershell.exe","-NoLogo","-NoProfile","-STA","-ExecutionPolicy","Bypass","-File",str(ROOT/"CallButton.ps1"),"-Mode","BackgroundInvoke"], cwd=ROOT, creationflags=CREATE_NO_WINDOW, timeout=15, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0

VOICE_COMMANDS = {
    "ru": ("дот выключи микрофон", "дот включи микрофон"),
    "en": ("dot microphone off", "dot microphone on"),
    "ja": ("ドット マイクをミュート", "ドット マイクをオン"),
}

def voice_enabled():
    try:
        return (ROOT / "voice-mic.txt").read_text(encoding="utf-8-sig").splitlines()[0].strip() != "0"
    except (OSError, UnicodeError, IndexError):
        return True

def voice_phrases(phrase):
    lang=phrase_language(phrase) or "en"
    try:
        lines=(ROOT/"voice-mic.txt").read_text(encoding="utf-8-sig").splitlines()
        if len(lines)==3:
            commands=tuple(normalize_phrase(x) for x in lines[1:])
            if all(phrase_language(x)==lang for x in commands) and not matches(commands[0], commands[1]):
                return commands
    except (OSError,UnicodeError):
        pass
    return VOICE_COMMANDS[lang]

def voice_recognizer(model, rate, phrases):
    import vosk
    grammar = []
    for phrase in phrases:
        if phrase_language(phrase) == "ja":
            words = japanese_tokens(model, phrase)
            if not words:
                return vosk.KaldiRecognizer(model, rate)
            grammar.append(" ".join(words))
        else:
            if any(model.vosk_model_find_word(word)<0 for word in phrase.split()):
                return vosk.KaldiRecognizer(model, rate)
            grammar.append(phrase)
    return vosk.KaldiRecognizer(model, rate, json.dumps(grammar + ["[unk]"], ensure_ascii=False))

def voice_target(text, phrases):
    if matches(text, phrases[0]): return True
    if matches(text, phrases[1]): return False
    return None

def hidden_response(command):
    try:
        result = subprocess.run([str(ROOT/"HiddenCallControl.exe"),command],cwd=ROOT,creationflags=CREATE_NO_WINDOW,stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,text=True,timeout=14)
        return result.stdout.strip()
    except Exception:
        return ""

def apply_voice_mic(muted):
    command = "mute1" if muted else "mute0"
    result = state_worker.query(command)
    if result == "confirmed": return True
    # Only fallback if direct access explicitly rejected the operation before toggling.
    if result == "unavailable":
        result = hidden_response(command)
        target = "1" if muted else "0"
        if result == "ACCEPTED mute "+target: return True
        if result == "PENDING mute "+target:
            return hidden_response("status-active") == "ACTIVE mute "+target
    return False

def voice_volume():
    try:
        return max(0,min(100,int((ROOT/"voice-volume.txt").read_text(encoding="utf-8-sig").strip())))
    except (OSError,UnicodeError,ValueError):
        return 35

def feedback_wave(muted,success,volume):
    import io, math, struct, wave
    rate=24000
    pcm=bytearray()
    frequencies=(480,350) if muted else (350,480)
    if not success: frequencies=(245,)
    for idx,hz in enumerate(frequencies):
        duration=.095 if success else .135
        n=int(rate*duration)
        for i in range(n):
            t=i/rate
            envelope=min(1,t/.017,max(0,(duration-t)/.045))
            value=(math.sin(2*math.pi*hz*t)+.08*math.sin(4*math.pi*hz*t))*envelope*.14*(volume/100)
            pcm.extend(struct.pack("<h",int(32767*value)))
        if idx+1<len(frequencies): pcm.extend(b"\0\0"*int(rate*.025))
    buffer=io.BytesIO()
    with wave.open(buffer,"wb") as wav:
        wav.setnchannels(1);wav.setsampwidth(2);wav.setframerate(rate);wav.writeframes(pcm)
    return buffer.getvalue()

def voice_feedback(muted, success):
    import winsound
    volume=voice_volume()
    if not volume:return
    try:winsound.PlaySound(feedback_wave(muted,success,volume),winsound.SND_MEMORY|winsound.SND_NODEFAULT)
    except RuntimeError:pass

class SpeechProbe:
    # A viewer explicitly opens a Windows memory map. No speech is written to disk.
    def __init__(self):
        self.map=None;self.next_check=0;self.seq=0
        self.history="";self.partial="";self.command="";self.decision=""
        self.decoder=None;self.decoder_model=None;self.decoder_rate=None
        self.decoder_failed=False;self.language=None
    def reading(self,text):
        return japanese_reading(text) if self.language=="ja" and text else text
    def reset_decoder(self):
        self.decoder=None;self.decoder_model=None;self.decoder_rate=None
        self.decoder_failed=False;self.partial=""
    def clear(self):
        self.history=self.partial=self.command=self.decision=""
        self.reset_decoder()
    def active(self):
        if time.monotonic()<self.next_check:return self.map is not None
        self.next_check=time.monotonic()+.25
        handle=kernel.OpenEventW(0x100000,False,r"Local\DotWake.SpeechDebug.Visible")
        enabled=False
        if handle:
            try:enabled=kernel.WaitForSingleObject(handle,0)==0
            finally:kernel.CloseHandle(handle)
        if enabled and self.map is None:
            try:
                import mmap
                self.map=mmap.mmap(-1,8192,tagname=r"Local\DotWake.SpeechDebug.Data")
                self.clear()
            except OSError:pass
        elif not enabled and self.map is not None:
            self.map.close();self.map=None;self.clear()
        return self.map is not None
    def analyze(self,model,rate,mode,device,data):
        if not self.active():return
        try:
            import vosk
            if self.decoder_model is not model or self.decoder_rate!=rate:
                self.reset_decoder()
                self.decoder_model=model;self.decoder_rate=rate
            if self.decoder_failed:return
            # Unrestricted vocabulary, using the already loaded model. This recognizer
            # is created only for an open diagnostics viewer and never triggers actions.
            if self.decoder is None:self.decoder=vosk.KaldiRecognizer(model,rate)
            if self.decoder.AcceptWaveform(data):
                text=json.loads(self.decoder.Result()).get("text","")
                self.partial=""
                if text:self.history=(self.history+"\n"+self.reading(text)).strip()[-1200:]
            else:
                self.partial=self.reading(json.loads(self.decoder.PartialResult()).get("partial",""))[:300]
            self.send(mode,device,data)
        except Exception:
            self.decoder=None;self.decoder_failed=True
            self.send(mode,device,data,decision="diagnostic-error")
    def send(self,mode,device="",data=None,command=None,decision=None):
        if not self.active():return
        if command is not None:self.command=self.reading(command)
        if decision is not None:self.decision=decision
        if mode=="paused":self.reset_decoder()
        try:
            import struct
            from array import array
            peak=max((abs(i) for i in array("h",data)),default=0) if data else 0
            value=json.dumps({"mode":mode,"device":str(device),"partial":self.partial[:300],"heard":self.history[-1200:],"command":self.command[:200],"decision":self.decision,"level":round(100*peak/32768),"time":time.time()},ensure_ascii=False).encode("utf-8")
            if len(value)>8184:return
            self.seq=(self.seq+2)&0x7ffffffe or 2
            struct.pack_into("<i",self.map,0,self.seq-1)
            struct.pack_into("<i",self.map,4,len(value));self.map[8:8+len(value)]=value
            struct.pack_into("<i",self.map,0,self.seq)
        except (OSError,ValueError):pass
    def close(self):
        if self.map is not None:self.map.close();self.map=None
        self.clear()

speech_probe=SpeechProbe()
atexit.register(speech_probe.close)

MIC_CONFIG = ROOT / "microphone.json"


def microphone_choice():
    if not MIC_CONFIG.exists():
        return None
    data = json.loads(MIC_CONFIG.read_text(encoding="utf-8-sig"))
    if data is None:
        return None
    if not isinstance(data, dict) or not {"name", "hostapi"} <= set(data) or set(data) - {"name", "hostapi", "fallback"} or not all(isinstance(data[key], str) and data[key] for key in ("name", "hostapi")) or not isinstance(data.get("fallback", False), bool):
        raise ValueError("Invalid microphone selection")
    return {"name": data["name"], "hostapi": data["hostapi"], "fallback": data.get("fallback", False)}


def input_rows(devices, apis):
    rows = [{"name": d["name"], "hostapi": apis[d["hostapi"]]["name"], "index": d["index"]} for d in devices if d["max_input_channels"] > 0]
    # Prefer full Windows endpoint names, not repeated legacy driver aliases.
    for api in ("Windows WASAPI", "Windows DirectSound", "MME"):
        group = [r for r in rows if r["hostapi"] == api]
        if group:
            rows = group
            break
    return [r for r in rows if sum(x["name"] == r["name"] and x["hostapi"] == r["hostapi"] for x in rows) == 1]


class UnavailableInput(RuntimeError):
    pass


def resolve_input(choice, devices, apis):
    if choice is None:
        return None
    candidates = [d["index"] for d in devices if d["max_input_channels"] > 0 and d["name"] == choice["name"] and apis[d["hostapi"]]["name"] == choice["hostapi"]]
    if len(candidates) != 1:
        raise UnavailableInput("Selected microphone unavailable or ambiguous")
    return candidates[0]


def list_inputs():
    import sounddevice as sd
    try:
        default_name = sd.query_devices(None, "input")["name"]
    except Exception:
        default_name = ""
    return {"default": default_name, "devices": input_rows(sd.query_devices(), sd.query_hostapis())}


def refresh_audio_devices():
    # sounddevice 0.5.6 caches PortAudio endpoints; refresh only after its stream is closed.
    import sounddevice as sd
    if sd._initialized:
        sd._terminate()
    sd._initialize()


def test_inputs():
    apis = [{"name": "MME"}, {"name": "Windows WASAPI"}]
    devices = [{"index": 1, "name": "Mic", "hostapi": 0, "max_input_channels": 1},
               {"index": 4, "name": "Mic", "hostapi": 1, "max_input_channels": 2},
               {"index": 6, "name": "Speaker", "hostapi": 1, "max_input_channels": 0}]
    choice = {"name": "Mic", "hostapi": "Windows WASAPI"}
    assert resolve_input(choice, devices, apis) == 4
    devices[1]["index"] = 99
    assert resolve_input(choice, devices, apis) == 99
    assert resolve_input(None, devices, apis) is None
    assert input_rows(devices, apis)[0]["index"] == 99
    for bad in (devices[:1], devices + [dict(devices[1], index=100)]):
        try:
            resolve_input(choice, bad, apis)
        except RuntimeError:
            pass
        else:
            raise AssertionError("Missing or ambiguous microphone must not open another input")
    class FakeAudio:
        class PortAudioError(Exception):
            pass
        def query_devices(self):
            return devices[:1]
        def query_hostapis(self):
            return apis
    calls, refreshed = [], []
    def receive(model, index, stopped, **options):
        calls.append((index, options.get("fallback", False)))
        return "retry-primary"
    fake = FakeAudio()
    try:
        listen_with_fallback(None,None,lambda:False,"hey dot",False,choice,fake,receive,lambda:refreshed.append(True),lambda _:None)
    except UnavailableInput:
        pass
    else:
        raise AssertionError("Fallback must be disabled by default")
    assert not calls and not refreshed
    enabled = dict(choice, fallback=True)
    result = listen_with_fallback(None,None,lambda:False,"hey dot",False,enabled,fake,receive,lambda:refreshed.append(True),lambda _:None)
    assert result == "retry-primary" and calls == [(None,True)] and refreshed == [True]
    fake.query_devices = lambda: devices
    calls.clear()
    result = listen_with_fallback(None,None,lambda:False,"hey dot",False,enabled,fake,receive,lambda:refreshed.append(True),lambda _:None)
    assert calls == [(99,False)]


def listen(model, device, stopped, state=get_call_state, phrase=None, during_call=False, choice=None, watch_device=True, fallback=False):
    import vosk
    import sounddevice as sd
    info = sd.query_devices(device, "input")
    rate = int(info["default_samplerate"])
    phrase = phrase or get_phrase()
    phrases = voice_phrases(phrase) if during_call else None
    recognizer = voice_recognizer(model, rate, phrases) if during_call else make_recognizer(model, rate, phrase)
    speech_probe.reset_decoder()
    speech_probe.language=phrase_language(phrase)
    chunks = queue.Queue(maxsize=8)
    def callback(indata, frames, time_info, status):
        if not status:
            try: chunks.put_nowait(bytes(indata))
            except queue.Full: pass
    note("Ожидание фразы. Микрофон: " + str(info["name"]) + ". Аудио не сохраняется.")
    next_check = time.monotonic() + 1.5
    retry_primary = time.monotonic() + 15 if fallback else float("inf")
    with sd.RawInputStream(samplerate=rate, blocksize=max(4000,rate//5),device=device,channels=1,dtype="int16",callback=callback) as stream:
        last_audio=time.monotonic()
        tray_state("call" if during_call else "listening")
        while not stopped():
            if time.monotonic() >= next_check:
                if not stream.active: raise UnavailableInput("Microphone stream stopped")
                if get_phrase() != phrase: return "settings-changed"
                if watch_device and microphone_choice() != choice: return "device-changed"
                if time.monotonic() >= retry_primary: return "retry-primary"
                current=state()
                if during_call:
                    if current in ("ready","missing") or not voice_enabled() or voice_phrases(phrase)!=phrases: return "suspend"
                elif current in ("active","unknown"):
                    return "suspend"
                next_check=time.monotonic()+1.5
            try: data=chunks.get(timeout=0.25)
            except queue.Empty:
                if time.monotonic()-last_audio>5: raise UnavailableInput("Microphone stopped providing frames")
                continue
            last_audio=time.monotonic()
            finished=recognizer.AcceptWaveform(data)
            result=json.loads(recognizer.Result()).get("text","") if finished else ""
            # The control recognizer is evaluated first. Free-form speech is only for the viewer.
            if finished and result:
                speech_probe.send("call" if during_call else "wake",info["name"],data,command=result,decision="ignored")
                if during_call:
                    target=voice_target(result,phrases)
                    if target is not None:
                        speech_probe.send("call",info["name"],data,command=result,decision="pending")
                        success=apply_voice_mic(target)
                        voice_feedback(target,success)
                        speech_probe.send("call",info["name"],data,command=result,decision=("mute" if target else "unmute") if success else "failed")
                        note("Voice microphone command: "+("confirmed" if success else "not confirmed"))
                        speech_probe.analyze(model,rate,"call",info["name"],data)
                        while True:
                            try:chunks.get_nowait()
                            except queue.Empty:break
                        recognizer.Reset()
                        speech_probe.reset_decoder()
                        continue
                elif matches(result,phrase):
                    speech_probe.send("wake",info["name"],data,command=result,decision="wake")
                    speech_probe.analyze(model,rate,"wake",info["name"],data)
                    return "wake"
            speech_probe.analyze(model,rate,"call" if during_call else "wake",info["name"],data)

    return "stop"

def listen_with_fallback(model, device, stopped, phrase, during_call, choice, sd, receive=listen, refresh=refresh_audio_devices, log=note):
    try:
        selected=resolve_input(choice,sd.query_devices(),sd.query_hostapis()) if device is None else device
        return receive(model,selected,stopped,phrase=phrase,during_call=during_call,choice=choice,watch_device=device is None)
    except (UnavailableInput, sd.PortAudioError):
        if not choice or not choice.get("fallback") or stopped():
            raise
        # Explicit opt-in only: fall back to the system default, then retry the preferred input.
        log("Основной микрофон недоступен. Используется резервный системный вход.")
        refresh()
        return receive(model,None,stopped,phrase=phrase,during_call=during_call,choice=choice,fallback=True)

def loop(stopped, device=None):
    import vosk
    if not (ROOT/"call-button.json").is_file() or not PANEL.is_file():
        raise RuntimeError("Не найдена калибровка или панель.")
    vosk.SetLogLevel(-1)
    model=None; loaded_path=None
    panel=None
    known_call=False
    note("Голосовой помощник запущен. Ctrl+C или StopWake.cmd — остановить.")
    while not stopped():
        s=get_call_state()
        if s in ("ready","missing"): known_call=False
        elif s=="active": known_call=True
        during_call=known_call and s in ("active","unknown")
        if s not in ("ready","missing") and (not during_call or not voice_enabled()):
            tray_state("call" if known_call else "paused")
            speech_probe.send("paused")
            time.sleep(1.2)
            continue
        try:
            phrase=get_phrase()
            target_path=model_path(phrase)
            if loaded_path!=target_path:
                model=None; loaded_path=None
                tray_state("starting")
                model=vosk.Model(str(target_path)); loaded_path=target_path
            import sounddevice as sd
            choice=microphone_choice() if device is None else None
            result=listen_with_fallback(model,device,stopped,phrase,during_call,choice,sd)
            if result in ("device-changed","retry-primary"): refresh_audio_devices()
        except Exception as exc:
            tray_state("error")
            speech_probe.send("paused")
            note("Микрофон недоступен: "+type(exc).__name__+". Повтор через 5 сек.")
            if device is None:
                try: refresh_audio_devices()
                except Exception: pass
            for _ in range(10):
                if stopped():break
                time.sleep(.5)
            continue
        if result=="stop": break
        if result!="wake": continue
        tray_state("connecting")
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
                        tray_state("call")
                        if panel is None or panel.poll() is not None:panel=subprocess.Popen([str(PANEL),"--initiated"],cwd=ROOT,creationflags=CREATE_NO_WINDOW)
                        known_call=True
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
            tray_state("call")
            note("Звонок подтверждён; голосовое управление микрофоном доступно локально.")
            known_call=True
            # Return to the local command listener once the genuine call is confirmed.
        except Exception as exc:
            note("Не удалось выполнить вызов: "+type(exc).__name__+". Повторного нажатия не будет.")
            time.sleep(2)
    note("Голосовой помощник остановлен.")

def self_test():
    test_inputs()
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
    assert valid_phrase("ねえ、ドット") and valid_phrase("こんにちは") and not valid_phrase("hey ドット")
    assert japanese_reading("日本語を話します")=="にほんごをはなします"
    assert matches("ドット マイク を ミュート","どっと まいくをみゅーと")
    assert not matches("ドット マイク を ミュート して","どっと まいくをみゅーと")
    assert matches("ねえ ドット", "ねえ、ドット") and not matches("ねえ ドット です", "ねえドット")
    assert not matches("ねえ [unk] ドット", "ねえドット")
    assert len({model_path("hey dot"), model_path("привет дот"), model_path("ねえドット")}) == 3
    for phrase in dict.fromkeys(("hey dot","привет дот","ねえドット",get_phrase())):
        model=vosk.Model(str(model_path(phrase)))
        make_recognizer(model,16000,phrase)
        commands=voice_phrases(phrase)
        voice_recognizer(model,16000,commands)
        assert voice_target(commands[0],commands) is True
        assert voice_target(commands[1],commands) is False
        assert voice_target(commands[0]+" [unk]",commands) is None
        if phrase == "ねえドット": assert japanese_tokens(model, phrase) == ["ねえ","ドット"]
        del model
    print("OK: грамматика и логика ожидания/звонка. Микрофон не открыт, вызов не запускается.")

def main():
    args=argparse.ArgumentParser()
    args.add_argument("--self-test",action="store_true")
    args.add_argument("--stop",action="store_true")
    args.add_argument("--probe",action="store_true")
    args.add_argument("--list-inputs",action="store_true")
    args.add_argument("--test-inputs",action="store_true")
    args.add_argument("--device",type=int)
    args=args.parse_args()
    if args.self_test:self_test();return 0
    if args.test_inputs:test_inputs();print("Microphone selection OK");return 0
    if args.list_inputs:print(json.dumps(list_inputs(),ensure_ascii=False));return 0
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
    tray_state("starting")
    start_tray()
    try: loop(lambda:kernel.WaitForSingleObject(stop,0)==0,args.device)
    except KeyboardInterrupt: note("Голосовой помощник остановлен.")
    finally:
        tray_state("stopped")
        kernel.CloseHandle(stop);kernel.CloseHandle(h)
    return 0

if __name__=="__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try: sys.exit(main())
    except Exception as exc:
        note("Ошибка запуска: "+str(exc));sys.exit(1)