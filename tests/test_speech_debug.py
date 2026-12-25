"""Windows speech diagnostics: isolated fake audio, no microphone or named events."""
import json
import pathlib
import struct
import sys
import types
import unittest
from unittest.mock import patch

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "src" / "runtime"))
import wake_loop as wake

class Decoder:
    def __init__(self, model, rate):
        self.calls = 0
    def AcceptWaveform(self, data):
        self.calls += 1
        return self.calls == 2
    def PartialResult(self):
        return json.dumps({"partial": "ordinary"})
    def Result(self):
        return json.dumps({"text": "ordinary speech about weather"})

class TestSpeechDiagnostics(unittest.TestCase):
    def test_unrestricted_decoder_is_not_started_when_closed(self):
        probe = wake.SpeechProbe()
        probe.active = lambda: False
        def forbidden(*args): self.fail("Decoder started without viewer")
        with patch.dict(sys.modules, {"vosk": types.SimpleNamespace(KaldiRecognizer=forbidden)}):
            probe.analyze(object(), 16000, "wake", "synthetic", bytes(16))
        self.assertIsNone(probe.decoder)

    def test_full_speech_and_command_are_distinct(self):
        probe = wake.SpeechProbe()
        probe.map = bytearray(8192)
        probe.active = lambda: True
        decoder = types.SimpleNamespace(KaldiRecognizer=Decoder)
        model = object()
        with patch.dict(sys.modules, {"vosk": decoder}):
            probe.analyze(model, 16000, "wake", "synthetic", bytes(16))
            self.assertEqual(probe.partial, "ordinary")
            probe.analyze(model, 16000, "wake", "synthetic", bytes(16))
            self.assertEqual(probe.history, "ordinary speech about weather")
        probe.send("wake", "synthetic", command="[unk]", decision="ignored")
        seq, length = struct.unpack_from("<ii", probe.map, 0)
        frame = json.loads(bytes(probe.map[8:8 + length]))
        self.assertFalse(seq % 2)
        self.assertEqual(frame["heard"], "ordinary speech about weather")
        self.assertEqual(frame["command"], "[unk]")
        self.assertEqual(frame["decision"], "ignored")
        probe.map = None
        probe.clear()
        self.assertEqual(probe.history, "")
        self.assertIsNone(probe.decoder)

if __name__ == "__main__":
    unittest.main()
