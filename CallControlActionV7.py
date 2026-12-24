import argparse, pathlib, sys, time, subprocess
from pywinauto import Desktop
from pywinauto.uia_defines import get_elem_interface
MIC = ("Отключить микрофон","Включить микрофон","Выключить микрофон")
END = ("Завершить звонок",)
START = ("Начать звонок",)
log = pathlib.Path(__file__).with_name("panel-action.txt")
def action(w, a):
    t0=time.perf_counter()
    def note(m):
        with log.open("a", encoding="utf-8") as f:f.write(f"{m} ({(time.perf_counter()-t0)*1000:.0f} ms)\n")
    log.write_text(f"Action: {a}\n", encoding="utf-8")
    def find(names):
        results=[]
        for n in names:
            results.extend(w.element_info.descendants(control_type="Button",title=n))
        return results[0] if len(results)==1 else None
    def enabled(e):
        return e is not None and e.element.CurrentIsEnabled
    try:
        e=find(END)
        if not enabled(e):raise RuntimeError("Active call not found")
        if a in ("mute","mute 0","mute 1"):
            b=find(MIC)
            if not enabled(b):raise RuntimeError("Mic not available")
            t=get_elem_interface(b.element,"Toggle")
            initial=t.CurrentToggleState
            if initial not in (0,1):raise RuntimeError("Mic state indeterminate")
            note(f"Toggle before: {initial}")
            t.Toggle()
            note("Toggle sent; confirmation is asynchronous")
            target=int(a[-1]) if a in ("mute 0","mute 1") else 1-initial
            return f"ACCEPTED mute {target}"
        note("Sending Invoke")
        get_elem_interface(e.element,"Invoke").Invoke()
        note("Invoke sent")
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
            if find(END) is None and enabled(find(START)):
                note("Confirmed call ended")
                return "OK end"
        note("End action accepted, awaiting state")
        return "ACCEPTED end"
    except Exception as exc:
        note("Error: "+str(exc))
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
        return 0 if action(w,a.action).startswith("OK") else 1
    # Warm up the exact accessibility tree before enabling the panel buttons.
    for n in (END[0], MIC[0], MIC[1]):
        w.element_info.descendants(control_type="Button",title=n)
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
        with log.open("a",encoding="utf-8") as f:f.write("Worker error: "+str(e)+"\n")
        sys.exit(1)
