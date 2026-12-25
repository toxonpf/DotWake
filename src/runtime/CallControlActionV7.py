import argparse, pathlib, sys, time, subprocess
from pywinauto import Desktop
from pywinauto.uia_defines import NoPatternInterfaceError, get_elem_interface

MUTE = ("Отключить микрофон", "Выключить микрофон", "Mute microphone", "Mute mic")
UNMUTE = ("Включить микрофон", "Включить звук микрофона", "Unmute microphone", "Unmute mic")
MIC = MUTE + UNMUTE
END = ("Завершить звонок", "End call")
START = ("Начать звонок", "Start call")
ACTIVE = ("Звонок в процессе", "Call in progress")
log = pathlib.Path(__file__).with_name("panel-action.txt")

def unique_button(w, names):
    results=[]
    for n in names:
        results.extend(w.element_info.descendants(control_type="Button",title=n))
    if len(results) != 1 or not results[0].element.CurrentIsEnabled:
        return None
    return results[0]

def pattern(button, name):
    try:
        return get_elem_interface(button.element, name)
    except NoPatternInterfaceError:
        return None

def default_action(button):
    invoke=pattern(button, "Invoke")
    if invoke is not None:
        return invoke.Invoke
    legacy=pattern(button, "LegacyIAccessible")
    return legacy.DoDefaultAction if legacy is not None else None

def mic_control(button):
    """Prefer live Toggle state; if absent, the exact action label states current mute."""
    toggle=pattern(button, "Toggle")
    if toggle is not None:
        initial=toggle.CurrentToggleState
        return (initial, toggle.Toggle) if initial in (0,1) else (None,None)
    name=button.name
    initial=0 if name in MUTE else 1 if name in UNMUTE else None
    return initial, default_action(button) if initial is not None else None

def verified_controls(w):
    mic=unique_button(w, MIC)
    end=unique_button(w, END)
    if not mic or not end or default_action(end) is None:
        return None
    state, apply=mic_control(mic)
    return state if state in (0,1) and apply is not None else None

def action(w, a):
    t0=time.perf_counter()
    def note(m):
        with log.open("a", encoding="utf-8") as f:f.write(f"{m} ({(time.perf_counter()-t0)*1000:.0f} ms)\n")
    log.write_text(f"Action: {a}\n", encoding="utf-8")
    try:
        e=unique_button(w,END)
        if e is None:raise RuntimeError("Active call not found")
        if a in ("mute","mute 0","mute 1"):
            b=unique_button(w,MIC)
            if b is None:raise RuntimeError("Mic not available")
            initial, apply=mic_control(b)
            if initial not in (0,1) or apply is None:raise RuntimeError("Mic state/action unavailable")
            target=int(a[-1]) if a in ("mute 0","mute 1") else 1-initial
            note(f"Mute before: {initial}; requested: {target}")
            if target != initial:
                apply()
                note("Mute action sent; confirmation is asynchronous")
            return f"ACCEPTED mute {target}"
        if a != "end":return "ERROR"
        apply=default_action(e)
        if apply is None:raise RuntimeError("End action unavailable")
        note("Sending end action")
        apply()
        note("End sent")
        # Windows accessibility may remain on the old call while minimized.
        # The transparent refresh checks for a ready start button, never invokes again.
        time.sleep(.15)
        try:
            rc=subprocess.run([str(log.parent/"WakeRefreshTransparentV2.exe"),"--ending"],cwd=log.parent,creationflags=0x08000000,timeout=9).returncode
            note(f"Refresh after end: {rc}")
            if rc==0:
                note("Confirmed call ended")
                return "OK end"
        except Exception:
            note("Refresh after end unavailable")
        for _ in range(12):
            time.sleep(.12)
            # A unique enabled start and no active/end markers are required.
            if unique_button(w,START) and not any(w.element_info.descendants(control_type="Button",title=n) for n in END+ACTIVE):
                note("Confirmed call ended")
                return "OK end"
        note("End action accepted, awaiting state")
        return "ACCEPTED end"
    except Exception as exc:
        note("Error: "+type(exc).__name__)
        return "ERROR"

def main():
    p=argparse.ArgumentParser()
    p.add_argument("hwnd",type=int)
    p.add_argument("pid",type=int)
    p.add_argument("action",choices=["mute","end","worker"])
    a=p.parse_args()
    w=Desktop(backend="uia").window(handle=a.hwnd).wrapper_object()
    def verify():
        return w.element_info.process_id==a.pid and w.window_text()=="ChatGPT"
    if not verify():return 1
    if a.action!="worker":
        return 0 if action(w,a.action).startswith(("OK","ACCEPTED")) else 1
    # Warm up the exact accessibility tree before enabling the panel buttons.
    for n in END+MIC:
        w.element_info.descendants(control_type="Button",title=n)
    if verified_controls(w) is None:return 1
    print("READY",flush=True)
    for line in sys.stdin:
        request=line.strip()
        if request=="exit":return 0
        if request not in ("mute 0","mute 1","end"):print("ERROR",flush=True);continue
        if not verify():print("ERROR",flush=True);return 1
        print(action(w,request),flush=True)
    return 0

if __name__=="__main__":
    try:sys.exit(main())
    except Exception as e:
        with log.open("a",encoding="utf-8") as f:f.write("Worker error: "+type(e).__name__+"\n")
        sys.exit(1)
