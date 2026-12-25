"""Regression tests for call-controls UIA labels and safe dispatch, with no real UI."""
import pathlib
import sys
import tempfile
import types
import unittest

class NoPatternInterfaceError(Exception):
    pass

# Inject a tiny fake UIA provider before importing the production helpers.
uia=types.ModuleType("pywinauto.uia_defines")
uia.NoPatternInterfaceError=NoPatternInterfaceError
def get_pattern(e,name):
    if name not in e.patterns: raise NoPatternInterfaceError(name)
    return e.patterns[name]
uia.get_elem_interface=get_pattern
package=types.ModuleType("pywinauto")
package.Desktop=lambda backend: None
sys.modules["pywinauto"]=package
sys.modules["pywinauto.uia_defines"]=uia
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parents[1]/"src"/"runtime"))
import CallControlActionV7 as control

class Button:
    def __init__(self,name,toggle=None,invoke=False,legacy=False,enabled=True):
        self.name=name
        self.calls=0
        self.element=types.SimpleNamespace(CurrentIsEnabled=enabled,patterns={})
        if toggle is not None:self.element.patterns["Toggle"]=types.SimpleNamespace(CurrentToggleState=toggle,Toggle=self.run)
        if invoke:self.element.patterns["Invoke"]=types.SimpleNamespace(Invoke=self.run)
        if legacy:self.element.patterns["LegacyIAccessible"]=types.SimpleNamespace(DoDefaultAction=self.run)
    def run(self):self.calls+=1

class Window:
    def __init__(self,buttons,title="ChatGPT"):
        self.buttons=buttons
        self.element_info=self
        self.title=title
    def descendants(self,control_type,title):
        assert control_type=="Button"
        return [b for b in self.buttons if b.name==title]
    def window_text(self):return self.title

class TestCallControls(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.previous_log=control.log
        control.log=pathlib.Path(self.temp.name)/"actions.log"
    def tearDown(self):
        control.log=self.previous_log
        self.temp.cleanup()
    def test_english_and_russian_toggle(self):
        for mic,end in (("Mute microphone","End call"),("Отключить микрофон","Завершить звонок")):
            b=Button(mic,toggle=0);e=Button(end,invoke=True)
            self.assertEqual(control.verified_controls(Window([b,e])),0)
            self.assertEqual(control.action(Window([b,e]),"mute 1"),"ACCEPTED mute 1")
            self.assertEqual(b.calls,1)
    def test_invoke_only_microphone(self):
        for name,state in (("Mute microphone",0),("Unmute microphone",1),("Выключить микрофон",0),("Включить звук микрофона",1)):
            b=Button(name,invoke=True);e=Button("End call",invoke=True)
            self.assertEqual(control.verified_controls(Window([b,e])),state)
            self.assertEqual(control.action(Window([b,e]),"mute "+str(1-state)),"ACCEPTED mute "+str(1-state))
            self.assertEqual(b.calls,1)
    def test_idempotent_request(self):
        for b in (Button("Mute microphone",toggle=0),Button("Mute microphone",invoke=True)):
            w=Window([b,Button("End call",invoke=True)])
            self.assertEqual(control.action(w,"mute 0"),"ACCEPTED mute 0")
            self.assertEqual(b.calls,0)
    def test_duplicate_or_unavailable_never_invoked(self):
        x=Button("Mute microphone",toggle=0);y=Button("Mute microphone",toggle=0)
        e=Button("End call",invoke=True)
        for buttons in ([x,y,e],[x],[x,Button("End call",enabled=False,invoke=True)]):
            w=Window(buttons);self.assertIsNone(control.verified_controls(w));self.assertEqual(control.action(w,"mute 1"),"ERROR")
        self.assertEqual(x.calls+y.calls+e.calls,0)
    def test_legacy_and_indeterminate(self):
        b=Button("Unmute mic",legacy=True);e=Button("End call",legacy=True)
        self.assertEqual(control.verified_controls(Window([b,e])),1)
        self.assertEqual(control.action(Window([b,e]),"mute 0"),"ACCEPTED mute 0")
        self.assertEqual(b.calls,1)
        b=Button("Mute microphone",toggle=2,invoke=True)
        self.assertIsNone(control.verified_controls(Window([b,e])))
        self.assertEqual(control.action(Window([b,e]),"mute 1"),"ERROR")
        self.assertEqual(b.calls,0)
    def test_recovery_uses_same_aliases(self):
        fake=types.ModuleType("wake_loop")
        fake.ROOT=pathlib.Path(self.temp.name)
        fake.cold_main_window=lambda:1
        fake.CREATE_NO_WINDOW=0
        sys.modules["wake_loop"]=fake
        import ReconnectBackground as reconnect
        b=Button("Unmute microphone",invoke=True);e=Button("End call",invoke=True)
        w=Window([b,e])
        reconnect.Desktop=lambda backend: types.SimpleNamespace(window=lambda handle:types.SimpleNamespace(wrapper_object=lambda:w))
        self.assertEqual(reconnect.checked_controls(1),1)
        w.title="Other app"
        self.assertIsNone(reconnect.checked_controls(1))

if __name__=="__main__":unittest.main(verbosity=2)
